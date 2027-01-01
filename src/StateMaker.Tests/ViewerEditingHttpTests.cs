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
