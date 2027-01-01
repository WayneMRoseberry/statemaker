using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Tests.Components;

public class RuleEditorTests : ComponentTest
{
    private const string Rule = """
        { name: 'Go', condition: { group: { match: 'All', isNegated: false, items: [
            { type: 'row', variable: 'ui', comparison: 'Equals', value: { value: { kind: 'Text', content: 'a' }, variable: null } }] }, advancedText: null },
          changes: [{ variable: 'ui', action: 'Set', value: { kind: 'Text', content: 'b' } }] }
        """;

    private const string RuleJson = """
        {"name":"Go","condition":{"group":{"type":"group","match":"All","isNegated":false,"items":[
            {"type":"row","variable":"ui","comparison":"Equals","value":{"value":{"kind":"Text","content":"a"},"variable":null}}]},"advancedText":null},
          "changes":[{"variable":"ui","action":"Set","value":{"kind":"Text","content":"b"}}]}
        """;

    protected override IReadOnlyList<string> Scripts =>
        ["editor-tools", "value-editor", "variable-list", "new-variable", "condition-editor", "change-list", "editor-dialog", "rule-editor"];

    private ILocator Dialog => Page.GetByRole(AriaRole.Dialog);

    /// <summary>Opens the editor with a server that refuses a rule without a name, or named "bad",
    /// and warns about "Twice". <c>calls</c> has what was checked and saved.</summary>
    private async Task OpenAsync(string rule = Rule, string more = "") => await Page.EvaluateAsync($$"""
        () => {
          const check = (request) => {
            window.calls.push(['check', request]);
            const name = request.rule.name;
            if (!name) return { errors: [{ message: 'Enter a name.', input: 'name' }] };
            if (name === 'bad') return { errors: [{ message: 'E1', input: 'condition.group.items[0].value' }, { message: 'E2', input: 'changes[0].value' },
              { message: 'E3', input: 'newVariables[0].name' }] };
            return { warnings: name === 'Twice' ? [{ message: 'Another rule is also named Twice.', input: 'name' }] : [] };
          };
          window.component = window.editors.openRuleEditor({
            title: 'Change rule', rule: {{rule}}, knownVariables: [{ name: 'ui', kind: 'Text' }],
            checkRule: async (request) => check(request),
            saveRule: async (request) => { window.calls.push(['save', request]); return window.saveResult ?? {}; },
            checkVariable: async () => ({ warnings: [] }),
            writeExpression: async () => ({ description: 'words' }),
            readExpression: async () => ({ reason: 'No.' }),
            writeAsText: async (text) => ({ expression: text }),
            onClosed: () => window.calls.push(['closed']){{more}},
          });
        }
        """);

    private Task<string> CallsAsync() => Page.EvaluateAsync<string>("() => window.calls.map(([name]) => name).join()");

    private async Task AssertSavedAsync(string expectedJson)
    {
        var saved = await Page.EvaluateAsync<string>("() => JSON.stringify(window.calls.find(([name]) => name === 'save')[1])");
        Assert.Equal(System.Text.Json.Nodes.JsonNode.Parse(expectedJson)!.ToJsonString(), System.Text.Json.Nodes.JsonNode.Parse(saved)!.ToJsonString());
    }

    [Fact]
    public async Task Ok_ChecksSavesAndCloses()
    {
        await OpenAsync();
        await Expect(Page.GetByRole(AriaRole.Dialog, new() { Name = "Change rule" })).ToBeVisibleAsync();
        await Expect(Label("Name")).ToBeFocusedAsync();
        await Expect(Label("Name")).ToHaveValueAsync("Go");
        await AssertEveryInputHasALabelAsync();

        await Button("OK").ClickAsync();

        await Expect(Dialog).ToHaveCountAsync(0);
        Assert.Equal("check,save,closed", await CallsAsync());
        await AssertSavedAsync($$"""{"rule":{{RuleJson}},"newVariables":[]}""");
    }

    [Fact]
    public async Task NewRule_StartsEmpty()
    {
        await OpenAsync("null");

        await Expect(Label("Name")).ToHaveValueAsync("");
        await Expect(Page.GetByText("Always", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Page.GetByText("This rule changes nothing.")).ToBeVisibleAsync();
        await Label("Name").FillAsync("First");
        await Button("OK").ClickAsync();

        await Expect(Dialog).ToHaveCountAsync(0);
        await AssertSavedAsync("""
            {"rule":{"name":"First","condition":{"group":{"type":"group","match":"All","isNegated":false,"items":[]},"advancedText":null},"changes":[]},"newVariables":[]}
            """);
    }

    [Theory]
    [InlineData("Cancel")]
    [InlineData("Escape")]
    public async Task Cancel_SavesNothing(string way)
    {
        await OpenAsync();
        await Label("Name").FillAsync("Other");

        if (way == "Escape")
            await Page.Keyboard.PressAsync("Escape");
        else
            await Button("Cancel").ClickAsync();

        await Expect(Dialog).ToHaveCountAsync(0);
        Assert.Equal("closed", await CallsAsync());
    }

    [Fact]
    public async Task Errors_KeepItOpenAndAreShownAtTheirInputs()
    {
        await OpenAsync();
        await Label("Name").FillAsync("");
        await Button("OK").ClickAsync();

        await Expect(Label("Name")).ToHaveAccessibleDescriptionAsync("Enter a name.");
        await Label("Name").FillAsync("bad");
        await Expect(Page.GetByText("Enter a name.")).ToBeHiddenAsync();
        await Button("OK").ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Group, new() { Name = "Condition 1" }).GetByLabel("Value")).ToHaveAccessibleDescriptionAsync("E1");
        await Expect(Page.GetByRole(AriaRole.Group, new() { Name = "Change 1" }).GetByLabel("Value")).ToHaveAccessibleDescriptionAsync("E2");
        await Expect(Page.GetByText("E3")).ToBeVisibleAsync();
        Assert.Equal("check,check", await CallsAsync());

        await Label("Name").FillAsync("good");
        await Button("OK").ClickAsync();
        await Expect(Dialog).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task RepeatedName_IsWarnedAboutOnce()
    {
        await OpenAsync();
        await Label("Name").FillAsync("Twice");
        await Button("OK").ClickAsync();

        await Expect(Page.GetByText("Another rule is also named Twice.")).ToBeVisibleAsync();
        Assert.Equal("check", await CallsAsync());

        await Button("OK").ClickAsync();
        await Expect(Dialog).ToHaveCountAsync(0);
        Assert.Equal("check,check,save,closed", await CallsAsync());
    }

    [Fact]
    public async Task RepeatedName_OfALoadedRule_IsShownAtOnceAndDoesNotStopOk()
    {
        await OpenAsync("{ name: 'Twice' }", ", warnings: ['Another rule is also named Twice.']");
        await Expect(Page.GetByText("Another rule is also named Twice.")).ToBeVisibleAsync();

        await Button("OK").ClickAsync();

        await Expect(Dialog).ToHaveCountAsync(0);
        Assert.Equal("check,save,closed", await CallsAsync());
    }

    [Fact]
    public async Task RefusedSave_KeepsItOpen()
    {
        await OpenAsync();
        await Page.EvaluateAsync("() => { window.saveResult = { errors: [{ message: 'Could not reach the server.', input: null }] }; }");

        await Button("OK").ClickAsync();

        await Expect(Page.GetByText("Could not reach the server.")).ToBeVisibleAsync();
        Assert.Equal("check,save", await CallsAsync());
    }

    [Fact]
    public async Task FailedCheck_IsReported()
    {
        await OpenAsync(more: ", checkRule: async () => { throw new Error('No connection.'); }");

        await Button("OK").ClickAsync();

        await Expect(Page.GetByText("No connection.")).ToBeVisibleAsync();
        await Expect(Dialog).ToBeVisibleAsync();
    }

    [Fact]
    public async Task NewVariables_AreOfferedInEveryListAndSentWithTheRule()
    {
        await OpenAsync();
        await Page.GetByRole(AriaRole.Group, new() { Name = "Condition 1" }).GetByLabel("Variable").SelectOptionAsync("New variable…");
        var form = Page.GetByRole(AriaRole.Group, new() { Name = "New variable" });
        await form.GetByLabel("Name").FillAsync("fresh");
        await Button("Add variable").ClickAsync();

        await Button("Add change").ClickAsync();
        await Page.GetByRole(AriaRole.Group, new() { Name = "Change 2" }).GetByLabel("Variable").SelectOptionAsync("fresh");
        Assert.Equal("", await CallsAsync()); // Nothing is saved before OK.
        await Button("OK").ClickAsync();

        await Expect(Dialog).ToHaveCountAsync(0);
        Assert.Equal("""[{"name":"fresh","value":{"kind":"Text","content":""}}]""", await Page.EvaluateAsync<string>(
            "() => JSON.stringify(window.calls.find(([name]) => name === 'save')[1].newVariables)"));
    }

    [Fact]
    public async Task VariableWithoutItsChange_CanBeAddedAgain()
    {
        await OpenAsync();
        await Button("Add change").ClickAsync();
        await Page.GetByRole(AriaRole.Group, new() { Name = "Change 2" }).GetByLabel("Variable").SelectOptionAsync("New variable…");
        var form = Page.GetByRole(AriaRole.Group, new() { Name = "New variable" });
        await form.GetByLabel("Name").FillAsync("late");
        await Label("No starting value").CheckAsync();
        await Button("Add variable").ClickAsync();
        await Page.GetByRole(AriaRole.Group, new() { Name = "Condition 1" }).GetByLabel("Variable").SelectOptionAsync("late");
        await Button("Delete change 2").ClickAsync();

        // As the server would answer now.
        await Page.EvaluateAsync("""
            () => window.component.showErrors([{ message: 'No late.', input: 'condition.group.items[0].variable', unknownVariable: 'late' }])
            """);
        await Button("Add 'late' as a new variable").ClickAsync();
        await Button("Add variable").ClickAsync();
        await Button("OK").ClickAsync();

        await Expect(Dialog).ToHaveCountAsync(0);
        Assert.Equal("""[{"name":"late","value":{"kind":"Text","content":""}}]""", await Page.EvaluateAsync<string>(
            "() => JSON.stringify(window.calls.find(([name]) => name === 'save')[1].newVariables)"));
    }

    private async Task<ILocator> StartNewVariableAsync(string group, string name)
    {
        await Page.GetByRole(AriaRole.Group, new() { Name = group }).GetByLabel("Variable").SelectOptionAsync("New variable…");
        var form = Page.GetByRole(AriaRole.Group, new() { Name = "New variable" });
        await form.GetByLabel("Name").FillAsync(name);
        return form;
    }

    [Fact]
    public async Task Ok_AddsAVariableWhoseFormIsStillOpen()
    {
        await OpenAsync();
        await StartNewVariableAsync("Condition 1", "fresh");

        await Button("OK").ClickAsync();

        await Expect(Dialog).ToHaveCountAsync(0);
        await AssertSavedAsync($$"""
            {"rule":{{RuleJson.Replace("\"variable\":\"ui\",\"comparison\"", "\"variable\":\"fresh\",\"comparison\"", StringComparison.Ordinal)}},
             "newVariables":[{"name":"fresh","value":{"kind":"Text","content":""} }]}
            """);
    }

    [Fact]
    public async Task Ok_WithARefusedNewVariable_KeepsItOpen()
    {
        await OpenAsync(more: ", checkVariable: async () => ({ errors: [{ message: 'Bad name.', input: 'name' }] })");
        var form = await StartNewVariableAsync("Condition 1", "fresh");

        await Button("OK").ClickAsync();

        await Expect(form.GetByLabel("Name")).ToHaveAccessibleDescriptionAsync("Bad name.");
        Assert.Equal("", await CallsAsync());

        // It is not stuck: without the form, OK works.
        await form.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Button("OK").ClickAsync();
        await Expect(Dialog).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Ok_IgnoresAFormThatIsNoLongerShown()
    {
        await OpenAsync();
        await Button("Add change").ClickAsync();
        await StartNewVariableAsync("Change 2", "fresh");
        await Button("Delete change 2").ClickAsync();

        await Button("OK").ClickAsync();

        await Expect(Dialog).ToHaveCountAsync(0);
        await AssertSavedAsync($$"""{"rule":{{RuleJson}},"newVariables":[]}""");
    }

    [Fact]
    public async Task EditWhileANewVariableIsChecked_DoesNotBlockOk()
    {
        await OpenAsync(more: ", checkVariable: () => window.answered ? { warnings: [] } : new Promise(() => {})");
        var form = await StartNewVariableAsync("Condition 1", "fresh");
        await Button("OK").ClickAsync();
        await form.GetByLabel("Name").FillAsync("other");
        await Page.EvaluateAsync("() => { window.answered = true; }");

        await Button("OK").ClickAsync();

        await Expect(Dialog).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task SecondOk_WhileTheFirstIsRunning_IsIgnored()
    {
        await OpenAsync(more: ", checkRule: () => new Promise((resolve) => { window.calls.push(['check']); window.answer = () => resolve({ warnings: [] }); })");

        await Button("OK").ClickAsync();
        await Button("OK").ClickAsync();
        await Page.EvaluateAsync("() => window.answer()");

        await Expect(Dialog).ToHaveCountAsync(0);
        Assert.Equal("check,save,closed", await CallsAsync());
    }

    [Fact]
    public async Task EditDuringTheCheck_IsNotSaved()
    {
        await OpenAsync(more: ", checkRule: () => new Promise((resolve) => { window.calls.push(['check']); window.answer = () => resolve({ warnings: [] }); })");

        await Button("OK").ClickAsync();
        await Label("Name").FillAsync("newer");
        await Page.EvaluateAsync("async () => { window.answer(); await new Promise((resolve) => setTimeout(resolve, 20)); }");

        await Expect(Dialog).ToBeVisibleAsync();
        Assert.Equal("check", await CallsAsync());
    }
}
