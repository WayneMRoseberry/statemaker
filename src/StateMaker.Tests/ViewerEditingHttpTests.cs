using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;
using StateMaker.Tests.Editing;
using StateMaker.Viewer;
using StateMaker.Viewer.Editing;
using Level = Microsoft.Extensions.Logging.LogLevel;

namespace StateMaker.Tests;

/// <summary>Tests for the endpoints that edit, and for what they log.</summary>
[Collection(EditingTestGroup.Name)]
public sealed class ViewerEditingHttpTests : IAsyncLifetime
{
    // Appears in values and expressions, and must never appear in the log.
    private const string Secret = "tops3cret";

    private const string BuildJson = $$"""
        {
          "initialState": { "step": 0, "text": "{{Secret}}" },
          "rules": [
            { "name": "One", "condition": "step < 2", "transformations": { "step": "step + 1" } },
            { "name": "Two", "condition": "text == '{{Secret}}'" }
          ]
        }
        """;

    private const string Rule = $$"""
        {"name":"New","condition":{"group":{"match":"Any","isNegated":false,"items":[
          {"type":"row","variable":"text","comparison":"DoesNotEqual","value":{"value":{"kind":"Text","content":"{{Secret}}"} } },
          {"type":"group","match":"All","isNegated":true,"items":[{"type":"row","variable":"step","comparison":"Equals","value":{"variable":"fresh"} }]}]} },
         "changes":[{"variable":"step","action":"Calculate","source":"step","operation":"Plus","operand":{"value":{"kind":"Number","content":"1"} } }]}
        """;

    private const string Fresh = """[{"name":"fresh","value":{"kind":"Number","content":"5"}}]""";

    private readonly ConcurrentQueue<(Level Level, string Message)> _log = new();
    private readonly ViewerSession _session = new();
    private WebApplication? _app;
    private HttpClient? _client;

    public async Task InitializeAsync()
    {
        _session.LoadBuildFile("build.json", BuildJson);
        _app = Program.CreateApp(_session, "http://localhost", b =>
        {
            b.WebHost.UseTestServer();
            b.Logging.AddProvider(new Provider(_log));
        });
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_app is not null)
            await _app.DisposeAsync();
    }

    private async Task<(HttpStatusCode Status, string Body)> Post(string path, string json = "{}")
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await _client!.PostAsync(new Uri("/api/" + path, UriKind.Relative), content);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private async Task<GraphDto> Succeeds(string path, string json = "{}")
    {
        var (status, body) = await Post(path, json);
        Assert.True(status == HttpStatusCode.OK, $"{path}: {status} {body}");
        return JsonSerializer.Deserialize<GraphDto>(body, JsonSerializerOptions.Web)!;
    }

    private async Task<ErrorResponse> IsRefused(string path, string json)
    {
        var before = JsonSerializer.Serialize(_session.GetGraph());
        var (status, body) = await Post(path, json);
        Assert.True(status == HttpStatusCode.BadRequest, $"{path}: {status} {body}");
        Assert.Equal(before, JsonSerializer.Serialize(_session.GetGraph()));
        var error = JsonSerializer.Deserialize<ErrorResponse>(body, JsonSerializerOptions.Web)!;
        Assert.NotEmpty(error.Error);
        return error;
    }

    [Fact]
    public async Task EveryEdit_ReturnsTheWholeGraph()
    {
        var graph = await Succeeds("build-file/rules/add", $$"""{"rule":{{Rule}},"newVariables":{{Fresh}}}""");
        Assert.Equal($"text != '{Secret}' || !(step == fresh)", graph.BuildFile!.Rules[2].Condition);
        Assert.Equal("fresh", graph.BuildFile.Editing!.InitialState[2].Name);

        graph = await Succeeds("build-file/rules/change", $$"""{"position":0,"rule":{{Rule}}}""");
        Assert.Equal("New", graph.BuildFile!.Rules[0].Name);

        graph = await Succeeds("build-file/rules/duplicate", """{"position":1}""");
        Assert.Equal(["New", "Two", "Two copy", "New"], graph.BuildFile!.Rules.Select(r => r.Name));

        graph = await Succeeds("build-file/rules/move", """{"position":2,"newPosition":0}""");
        Assert.Equal(["Two copy", "New", "Two", "New"], graph.BuildFile!.Rules.Select(r => r.Name));

        graph = await Succeeds("build-file/rules/delete", """{"position":0}""");
        Assert.Equal(["New", "Two", "New"], graph.BuildFile!.Rules.Select(r => r.Name));

        graph = await Succeeds("build-file/variables/add", """{"name":"on","value":{"kind":"TrueFalse","content":"true"}}""");
        Assert.Equal("on", graph.BuildFile!.Editing!.InitialState[3].Name);

        graph = await Succeeds("build-file/variables/change", """{"name":"on","value":{"kind":"Text","content":""}}""");
        Assert.Equal(EditorValueKind.Text, graph.BuildFile!.Editing!.InitialState[3].Value!.Kind);

        graph = await Succeeds("build-file/variables/rename", """{"name":"fresh","newName":"old one"}""");
        Assert.Contains("[old one]", graph.BuildFile!.Rules[0].Condition, StringComparison.Ordinal);

        graph = await Succeeds("build-file/variables/delete", """{"name":"on"}""");
        Assert.Equal(3, graph.BuildFile!.Editing!.InitialState.Count);

        graph = await Succeeds("build-file/configuration", """{"maxStates":"5","explorationStrategy":"DepthFirstSearch"}""");
        Assert.Equal(new LimitDto(5, IsDefault: false), graph.BuildFile!.MaxStates);

        await Succeeds("build");
        graph = await Succeeds("build-file/rules/delete", """{"position":0}""");
        Assert.True(graph.IsOutOfDate);

        graph = await Succeeds("build-file/new");
        Assert.Equal("new-build.json", graph.BuildFile!.FileName);
    }

    [Theory]
    [InlineData("rules/add", "{}", null)]
    [InlineData("rules/add", """{"rule":{}}""", "name")]
    [InlineData("rules/add", $$"""{"rule":{{Rule}}}""", "condition.group.items[1].items[0].value")]
    [InlineData("rules/change", $$"""{"rule":{{Rule}}}""", null)]
    [InlineData("rules/change", """{"position":0}""", null)]
    [InlineData("rules/change", $$"""{"position":9,"rule":{{Rule}},"newVariables":{{Fresh}}}""", null)]
    [InlineData("rules/change", """{"position":"x"}""", null)]
    [InlineData("rules/add", """{"rule":{"name":"x","condition":{"group":{"match":"Most"}}}}""", null)]
    [InlineData("rules/duplicate", "{}", null)]
    [InlineData("rules/duplicate", """{"position":-1}""", null)]
    [InlineData("rules/delete", "{}", null)]
    [InlineData("rules/delete", """{"position":2}""", null)]
    [InlineData("rules/move", """{"position":0}""", null)]
    [InlineData("rules/move", """{"newPosition":0}""", null)]
    [InlineData("rules/move", """{"position":1,"newPosition":2}""", null)]
    [InlineData("variables/add", "{}", "name")]
    [InlineData("variables/add", """{"name":"x"}""", "value")]
    [InlineData("variables/add", """{"name":"step","value":{"kind":"Number","content":"1"}}""", "name")]
    [InlineData("variables/change", "{}", null)]
    [InlineData("variables/change", """{"name":"step","value":{"kind":"Number","content":"1,5"}}""", "value")]
    [InlineData("variables/rename", """{"newName":"x"}""", null)]
    [InlineData("variables/rename", """{"name":"step"}""", "name")]
    [InlineData("variables/delete", "{}", null)]
    [InlineData("variables/delete", """{"name":"text"}""", null)]
    [InlineData("configuration", """{"maxStates":"0"}""", "maxStates")]
    public async Task RefusedEdit_GivesStatus400AndChangesNothing(string path, string json, string? input)
    {
        var error = await IsRefused("build-file/" + path, json);

        Assert.Equal(input, error.Errors?[0].Input);
    }

    [Fact]
    public async Task Edit_WithoutABuildFile_IsRefused()
    {
        _session.LoadModelFromJson("m.json", """{ "startingStateId": "S0", "states": { "S0": { "x": 1 } } }""");

        await IsRefused("build-file/rules/delete", """{"position":0}""");
        await IsRefused("build-file/rules/check", $$"""{"rule":{{Rule}}}""");
        await IsRefused("build-file/variables/check", """{"name":"x"}""");
    }

    [Fact]
    public async Task UnknownVariable_IsNamedInTheError()
    {
        var error = await IsRefused("build-file/rules/add",
            """{"rule":{"name":"x","condition":{"advancedText":"alerts == text"}}}""");

        Assert.Equal(("condition.advancedText", "alerts"), (error.Errors![0].Input, error.Errors[0].UnknownVariable));
    }

    // Checks that change nothing

    private async Task<string?[]> Warnings(string path, string json)
    {
        var before = JsonSerializer.Serialize(_session.GetGraph());
        var (status, body) = await Post(path, json);
        Assert.True(status == HttpStatusCode.OK, $"{path}: {status} {body}");
        Assert.Equal(before, JsonSerializer.Serialize(_session.GetGraph()));
        return JsonSerializer.Deserialize<CheckResponse>(body, JsonSerializerOptions.Web)!.Warnings.Select(w => w.Input).ToArray();
    }

    [Fact]
    public async Task CheckRule_GivesWarningsOrErrors()
    {
        const string repeated = """{"name":"Two","condition":{"group":{"match":"All","items":[]}}}""";

        Assert.Equal(["name"], await Warnings("build-file/rules/check", $$"""{"rule":{{repeated}}}"""));
        Assert.Empty(await Warnings("build-file/rules/check", $$"""{"position":1,"rule":{{repeated}}}"""));
        Assert.Equal("name", (await IsRefused("build-file/rules/check", """{"rule":{"name":""}}""")).Errors![0].Input);
        await IsRefused("build-file/rules/check", "{}");
    }

    [Fact]
    public async Task CheckVariable_GivesWarningsOrErrors()
    {
        Assert.Empty(await Warnings("build-file/variables/check", """{"name":"x"}"""));
        Assert.Equal(["name"], await Warnings("build-file/variables/check", """{"name":"Step","value":{"kind":"Number","content":"1"}}"""));
        Assert.Equal("name", (await IsRefused("build-file/variables/check", """{"name":"step"}""")).Errors![0].Input);
        Assert.Equal("value", (await IsRefused("build-file/variables/check", """{"name":"x","value":{"kind":"Number","content":""}}""")).Errors![0].Input);
    }

    [Fact]
    public async Task Expressions_AreTurnedIntoRowsAndBack()
    {
        var (status, body) = await Post("expressions/read", """{"text":"step = 1 and text <> 'a'"}""");
        Assert.Equal(HttpStatusCode.OK, status);
        var read = JsonSerializer.Deserialize<ExpressionResponse>(body, JsonSerializerOptions.Web)!;
        Assert.Equal(2, read.Condition.Group!.Items!.Count);
        Assert.Equal("step equals 1 and text does not equal a", read.Description);
        Assert.Null(read.Reason);

        (status, body) = await Post("expressions/write",
            JsonSerializer.Serialize(new { condition = read.Condition }, JsonSerializerOptions.Web));
        Assert.Equal(HttpStatusCode.OK, status);
        var written = JsonSerializer.Deserialize<ExpressionResponse>(body, JsonSerializerOptions.Web)!;
        Assert.Equal("step == 1 && text != 'a'", written.Expression);
        Assert.Equal(read.Description, written.Description);
    }

    [Theory]
    [InlineData("step % 2 == 0", "calculation")]
    [InlineData("step >=", "not a valid expression")]
    public async Task ReadExpression_ThatRowsCannotShow_GivesTheReason(string text, string reason)
    {
        var (status, body) = await Post("expressions/read", JsonSerializer.Serialize(new { text }));

        Assert.Equal(HttpStatusCode.OK, status);
        var read = JsonSerializer.Deserialize<ExpressionResponse>(body, JsonSerializerOptions.Web)!;
        Assert.Equal(text, read.Condition.AdvancedText);
        Assert.Contains(reason, read.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Expressions_WithMissingOrIncompleteInput_AreRefused()
    {
        await IsRefused("expressions/read", "{}");
        await IsRefused("expressions/write", "{}");
        var error = await IsRefused("expressions/write",
            """{"condition":{"group":{"match":"All","items":[{"type":"row","variable":"","comparison":"Equals"}]}}}""");
        Assert.Equal(["group.items[0].variable", "group.items[0].value"], error.Errors!.Select(e => e.Input));
    }

    [Fact]
    public async Task ChangeVariable_CanAlsoRenameIt()
    {
        var graph = await Succeeds("build-file/variables/change", """{"name":"step","newName":"count","value":{"kind":"Number","content":"7"}}""");
        Assert.Contains(graph.BuildFile!.Editing!.InitialState, v => v is { Name: "count", Value.Content: "7" });

        await IsRefused("build-file/variables/change", """{"name":"count","newName":"text","value":{"kind":"Number","content":"8"}}""");
        Assert.Contains(_session.GetGraph().BuildFile!.Editing!.InitialState, v => v is { Name: "count", Value.Content: "7" });
    }

    [Fact]
    public async Task ConditionInTheFormOfThePage_IsAccepted()
    {
        var (status, body) = await Post("expressions/write", """
            {"condition":{"group":{"type":"group","match":"All","isNegated":false,"items":[
              {"type":"row","variable":"ui","comparison":"Equals","value":{"value":{"kind":"Text","content":"it's"},"variable":null}},
              {"type":"group","match":"Any","isNegated":true,"items":[
                {"type":"row","variable":"step","comparison":"IsLessThan","value":{"value":null,"variable":"limit"}}]}]},"advancedText":null}}
            """);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("ui == 'it\\'s' && !(step < limit)", JsonSerializer.Deserialize<ExpressionResponse>(body, JsonSerializerOptions.Web)!.Expression);

        // A row that was just added.
        var error = await IsRefused("expressions/write", """
            {"condition":{"group":{"type":"group","match":"All","isNegated":false,"items":[
              {"type":"row","variable":null,"comparison":"Equals","value":{"value":null,"variable":null}}]},"advancedText":null}}
            """);
        Assert.Equal(["group.items[0].variable", "group.items[0].value"], error.Errors!.Select(e => e.Input));
    }

    [Fact]
    public async Task UnknownVariable_CanBeWrittenAsText()
    {
        var (status, body) = await Post("expressions/write-variable-as-text", """{"text":"ui == alerts","name":"alerts"}""");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("ui == 'alerts'", JsonSerializer.Deserialize<VariableAsTextResponse>(body, JsonSerializerOptions.Web)!.Expression);

        await IsRefused("expressions/write-variable-as-text", """{"text":"ui == alerts"}""");
        await IsRefused("expressions/write-variable-as-text", """{"name":"alerts"}""");
        var error = await IsRefused("expressions/write-variable-as-text", """{"text":"ui == 1","name":"alerts"}""");
        Assert.Equal("text", error.Errors![0].Input);
    }

    [Fact]
    public async Task DeeplyNestedCondition_CanBeSent()
    {
        var condition = "step == 1";
        for (var i = 0; i < 100; i++)
            condition = i % 2 == 0 ? $"(step == 2 || {condition})" : $"(step == 3 && {condition})";
        _session.LoadBuildFile("deep.json", $$"""{"initialState":{"step":0},"rules":[{"name":"x","condition":"{{condition}}"}]}""");

        using var response = await _client!.GetAsync(new Uri("/api/graph", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var (_, read) = await Post("expressions/read", JsonSerializer.Serialize(new { text = condition }));
        using var document = JsonDocument.Parse(read, new JsonDocumentOptions { MaxDepth = 1000 });
        var (status, body) = await Post("expressions/write", $$"""{"condition":{{document.RootElement.GetProperty("condition").GetRawText()}}}""");
        Assert.True(status == HttpStatusCode.OK, body);
    }

    // The log

    [Fact]
    public async Task Edits_AreLoggedWithNamesAndCountsOnly()
    {
        await Succeeds("build-file/rules/add", $$"""{"rule":{{Rule}},"newVariables":{{Fresh}}}""");
        await IsRefused("build-file/variables/change", $$"""{"name":"step","value":{"kind":"Number","content":"{{Secret}}"} }""");
        await IsRefused("build-file/variables/delete", """{"name":"text"}""");
        await IsRefused("build-file/rules/delete", "{}");
        await Warnings("build-file/rules/check", """{"rule":{"name":"x","condition":{"group":{"match":"All","items":[]}}}}""");
        await IsRefused("build-file/rules/check", """{"rule":{"name":""}}""");
        await Post("expressions/read", $$"""{"text":"{{Secret}}"}""");
        await Succeeds("build-file/new");

        Assert.Equal(
            [
                (Level.Information, "Edited build file 'build.json': add rule. It has 3 rules and 3 variables."),
                (Level.Warning, "Refused: change variable in 'build.json'. Problems found: 1."),
                (Level.Warning, "Refused: delete variable in 'build.json'. Problems found: 1."),
                (Level.Warning, "Refused: delete rule. The request must include a position."),
                (Level.Information, "Created build file 'new-build.json'."),
            ],
            _log.ToArray());
    }

    // Filters

    private const string FilterRule = $$"""
        {"condition":{"group":{"match":"All","items":[{"type":"row","variable":"text","comparison":"Equals","value":{"value":{"kind":"Text","content":"{{Secret}}"} } }]} },
         "attributes":[{"name":"mark","value":{"kind":"TrueFalse","content":"true"} }]}
        """;

    private const string MissingVariableRule = """
        {"condition":{"group":{"match":"All","items":[{"type":"row","variable":"late","comparison":"Equals","value":{"value":{"kind":"Number","content":"1"}}}]}}}
        """;

    [Fact]
    public async Task ApplyFilter_ReturnsTheWholeGraph()
    {
        await Succeeds("build");

        var graph = await Succeeds("filter/apply", $$"""{"isNew":true,"rules":[{{FilterRule}}],"mode":"Hide"}""");
        Assert.Equal(("new-filter.json", "Hide", 0, 3), (graph.FilterFileName, graph.Mode, graph.VisibleStateCount, graph.MatchedCount));
        Assert.Equal($"text equals {Secret}", graph.FilterRules![0].Editing!.ConditionText);

        var rule = JsonSerializer.Serialize(graph.FilterRules[0].Editing!.Rule, JsonSerializerOptions.Web);
        graph = await Succeeds("filter/apply", $$"""{"rules":[{{rule}},{{rule}}]}""");
        Assert.Equal(2, graph.FilterRules!.Count);
        Assert.Equal("Hide", graph.Mode);
    }

    [Theory]
    [InlineData("filter/apply", "{}", null)]
    [InlineData("filter/apply", """{"rules":[]}""", null)]
    [InlineData("filter/apply", """{"isNew":true,"rules":[],"mode":"Blink"}""", null)]
    [InlineData("filter/apply", """{"isNew":true,"rules":[],"mode":"99"}""", null)]
    [InlineData("filter/apply", """{"isNew":true,"rules":[{}]}""", "rules[0].condition")]
    [InlineData("filter/apply", $$"""{"isNew":true,"rules":[{{MissingVariableRule}}]}""", "rules[0].condition")]
    [InlineData("filter/check", "{}", null)]
    [InlineData("filter/check", """{"isNew":true,"rules":[{}]}""", "rules[0].condition")]
    [InlineData("filter/json", "{}", null)]
    [InlineData("filter/json", """{"isNew":true,"rules":[{}]}""", "rules[0].condition")]
    [InlineData("filter/keep", "{}", null)]
    public async Task RefusedFilterRequest_GivesStatus400AndChangesNothing(string path, string json, string? input)
    {
        await Succeeds("build");

        var error = await IsRefused(path, json);

        Assert.Equal(input, error.Errors?[0].Input);
    }

    [Fact]
    public async Task CheckFilter_GivesWarnings()
    {
        await Succeeds("build");

        Assert.Empty(await Warnings("filter/check", $$"""{"isNew":true,"rules":[{{FilterRule}}]}"""));
        Assert.Equal(["rules[0].condition.group.items[0].variable"],
            await Warnings("filter/check", $$"""{"isNew":true,"rules":[{{MissingVariableRule}}]}"""));
    }

    [Fact]
    public async Task FilterJson_IsAFileOfRulesThatWereNotApplied()
    {
        await Succeeds("build");
        using var content = new StringContent($$"""{"isNew":true,"rules":[{{FilterRule}}]}""", Encoding.UTF8, "application/json");

        using var response = await _client!.PostAsync(new Uri("/api/filter/json", UriKind.Relative), content);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("new-filter.json", response.Content.Headers.ContentDisposition!.FileNameStar);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal((byte)'{', bytes[0]); // No byte order mark.
        DocumentTestHelpers.AssertContent(
            $$"""{"filters":[{"condition":"text == '{{Secret}}'","attributes":{"mark":true} }]}""", Encoding.UTF8.GetString(bytes));
        Assert.Null(_session.FilterFileName);
    }

    [Fact]
    public async Task KeptFilter_ThatIsNotApplied_RefusesDisplayModesWithTheReason()
    {
        await Succeeds("build");
        await Succeeds("filter/apply", $$"""{"isNew":true,"rules":[{{FilterRule}}]}""");
        Assert.True((await Succeeds("filter/keep", """{"keep":true}""")).KeepFilter);
        _session.EditBuildFile(d => d.RenameVariable("text", "other"));

        var graph = await Succeeds("build");

        Assert.NotNull(graph.FilterNotAppliedReason);
        Assert.Equal(graph.FilterNotAppliedReason, (await IsRefused("mode", """{"mode":"Hide"}""")).Error);
        Assert.False((await Succeeds("filter/keep", """{"keep":false}""")).KeepFilter);
    }

    [Fact]
    public async Task FilterEdits_AreLoggedWithNamesAndCountsOnly()
    {
        await Succeeds("build");
        _log.Clear();

        await Succeeds("filter/apply", $$"""{"isNew":true,"rules":[{{FilterRule}}],"mode":"Hide"}""");
        await IsRefused("filter/apply", $$"""{"rules":[{{MissingVariableRule}}]}""");
        await Warnings("filter/check", $$"""{"isNew":true,"rules":[{{FilterRule}}]}""");
        await Post("filter/json", $$"""{"isNew":true,"rules":[{{FilterRule}}]}""");
        await IsRefused("filter/json", """{"isNew":true,"rules":[{}]}""");
        await Succeeds("filter/keep", """{"keep":true}""");
        _session.EditBuildFile(d => d.RenameVariable("text", "other"));
        await Succeeds("build");

        var log = _log.ToList();
        Assert.Equal(
            [
                (Level.Information, "Applied edited filter 'new-filter.json' with 1 rules. Display mode set to Hide."),
                (Level.Warning, "Refused: apply filter in 'new-filter.json'. Problems found: 1."),
                (Level.Information, "Created filter file 'new-filter.json' with 1 rules."),
                (Level.Warning, "Refused: create filter file in 'new-filter.json'. Problems found: 1."),
                (Level.Information, "Keep the filter after a build: True."),
            ],
            log.Take(5));
        Assert.StartsWith("Built 'build.json'", log[5].Message, StringComparison.Ordinal);
        Assert.Equal((Level.Warning, "The filter 'new-filter.json' was kept after the build, but does not work on the new machine."), log[6]);
        Assert.Equal(7, log.Count);
        Assert.DoesNotContain(log, entry => entry.Message.Contains(Secret, StringComparison.Ordinal));
    }

    // Saving

    private async Task<string> BuildFileJson()
    {
        using var response = await _client!.GetAsync(new Uri("/api/build-file/json", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal((byte)'{', bytes[0]); // No byte order mark.
        return Encoding.UTF8.GetString(bytes);
    }

    private static string Saved(string name, string content) =>
        JsonSerializer.Serialize(new { fileName = name, content });

    [Fact]
    public async Task SavedBuildFile_IsRecordedWithItsNameAndContent()
    {
        DocumentTestHelpers.AssertContent(BuildJson, await BuildFileJson());
        Assert.True((await Succeeds("build-file/rules/delete", """{"position":0}""")).HasUnsavedBuildChanges);
        var content = await BuildFileJson();

        var graph = await Succeeds("build-file/saved", Saved("mine.json", content));

        Assert.Equal("mine.json", graph.BuildFile!.FileName);
        Assert.False(graph.HasUnsavedBuildChanges);
    }

    [Fact]
    public async Task BuildFileJson_WithoutABuildFile_IsRefused()
    {
        _session.LoadModelFromJson("m.json", """{"startingStateId":"S0","states":{"S0":{}},"transitions":[]}""");

        using var response = await _client!.GetAsync(new Uri("/api/build-file/json", UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await IsRefused("build-file/saved", Saved("mine.json", "{}"));
    }

    [Fact]
    public async Task SavedFilter_IsRecordedAtOnceOrWhenItIsApplied()
    {
        await Succeeds("build");
        await IsRefused("filter/saved", Saved("mine.json", "{}"));
        var request = $$"""{"isNew":true,"rules":[{{FilterRule}}]}""";
        Assert.True((await Succeeds("filter/apply", request)).HasUnsavedFilterChanges);
        var (_, content) = await Post("filter/json", request);

        var graph = await Succeeds("filter/saved", Saved("mine.json", content));
        Assert.Equal(("mine.json", false), (graph.FilterFileName, graph.HasUnsavedFilterChanges));

        graph = await Succeeds("filter/apply", $$"""{"isNew":true,"rules":[{{FilterRule}}],"saved":{{Saved("new.json", content)}}}""");
        Assert.Equal(("new.json", false), (graph.FilterFileName, graph.HasUnsavedFilterChanges));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"fileName":"mine.json"}""")]
    [InlineData("""{"fileName":"","content":"{}"}""")]
    public async Task IncompleteSave_IsRefused(string json)
    {
        await Succeeds("build");
        await Succeeds("filter/apply", """{"isNew":true,"rules":[]}""");

        await IsRefused("build-file/saved", json);
        await IsRefused("filter/saved", json);
        await IsRefused("filter/apply", $$"""{"rules":[],"saved":{{json}}}""");
    }

    [Fact]
    public async Task Saves_AreLoggedWithNamesAndCountsOnly()
    {
        await Succeeds("build");
        await Succeeds("filter/apply", $$"""{"isNew":true,"rules":[{{FilterRule}}]}""");
        _log.Clear();

        await Succeeds("build-file/saved", Saved("mine.json", await BuildFileJson()));
        await Succeeds("filter/saved", Saved("f.json", Secret));

        Assert.Equal(
            [
                (Level.Information, "Saved build file 'mine.json' with 2 rules."),
                (Level.Information, "Saved filter 'f.json' with 1 rules."),
            ],
            _log);
    }

    private sealed class Provider(ConcurrentQueue<(Level, string)> log) : ILoggerProvider, ILogger
    {
        public ILogger CreateLogger(string categoryName) => this;
        public void Dispose() { }
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Level logLevel) => true;

        public void Log<TState>(Level logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => log.Enqueue((logLevel, formatter(state, exception)));
    }
}
