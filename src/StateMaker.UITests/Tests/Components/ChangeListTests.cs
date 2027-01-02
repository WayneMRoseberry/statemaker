using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Tests.Components;

public class ChangeListTests : ComponentTest
{
    private const string AllChanges = """
        [{ variable: 'ui', action: 'Set', value: { kind: 'Text', content: " it's " } },
         { variable: 'step', action: 'Calculate', source: 'limit', operation: 'DividedBy', operand: { value: { kind: 'Number', content: '5.0' }, variable: null } },
         { variable: 'vha', action: 'Copy', source: 'ui' },
         { variable: 'limit', action: 'Advanced', advancedText: '(a + 1) * 2' }]
        """;

    protected override IReadOnlyList<string> Scripts =>
        ["editor-tools", "value-editor", "variable-list", "new-variable", "condition-editor", "change-list"];

    private Task MountListAsync(string changes) => MountAsync($$"""
        editors.changeList({ changes: {{changes}}, onChange: changed,
          store: editors.tools.variableStore([{ name: 'ui', kind: 'Text' }, { name: 'step', kind: 'Number' },
            { name: 'vha', kind: 'TrueFalse' }, { name: 'limit', kind: 'Number' }]),
          newVariable: { check: async () => ({ warnings: [] }) },
          writeAsText: async (text, name) => ({ expression: text.replace(name, `'${name}'`) }) })
        """);

    private ILocator Part(string name) => Page.GetByRole(AriaRole.Group, new() { Name = name, Exact = true });

    private ILocator In(string part, string label) => Part(part).GetByLabel(label, new() { Exact = true });

    private ILocator Options(string part, string label) => In(part, label).Locator("option");

    [Fact]
    public async Task NoChanges_IsAllowedAndExplained()
    {
        await MountListAsync("[]");

        await Expect(Page.GetByText("This rule changes nothing.")).ToBeVisibleAsync();
        await Expect(Page.GetByText("All changes use the values from before the rule runs.")).ToBeVisibleAsync();
        await AssertReadsAsync("[]");
    }

    [Fact]
    public async Task LoadedChanges_AreReadUnchanged()
    {
        await MountListAsync(AllChanges);

        await AssertReadsAsync("""
            [{"variable":"ui","action":"Set","value":{"kind":"Text","content":" it's "}},
             {"variable":"step","action":"Calculate","source":"limit","operation":"DividedBy","operand":{"value":{"kind":"Number","content":"5.0"},"variable":null}},
             {"variable":"vha","action":"Copy","source":"ui"},
             {"variable":"limit","action":"Advanced","advancedText":"(a + 1) * 2"}]
            """);
        await Expect(Page.GetByText("This rule changes nothing.")).ToBeHiddenAsync();
        await AssertEveryInputHasALabelAsync();
    }

    [Fact]
    public async Task SetAction_TakesTheTypeOfTheVariable()
    {
        await MountListAsync("[]");

        await Button("Add change").ClickAsync();
        await Expect(In("Change 1", "Variable")).ToBeFocusedAsync();
        await In("Change 1", "Variable").SelectOptionAsync("vha");
        await In("Change 1", "Value").SelectOptionAsync("false");

        await AssertReadsAsync("""[{"variable":"vha","action":"Set","value":{"kind":"TrueFalse","content":"false"}}]""");
        // Another variable is an action of its own.
        await Expect(Options("Change 1", "Type")).ToHaveTextAsync(["Text", "Number", "True/False"]);
    }

    [Fact]
    public async Task CopyAction_HasAVariable()
    {
        await MountListAsync("[{ variable: 'step', action: 'Set', value: { kind: 'Number', content: '1' } }]");

        await In("Change 1", "Action").SelectOptionAsync("copy a variable");
        await In("Change 1", "From").SelectOptionAsync("limit");

        await AssertReadsAsync("""[{"variable":"step","action":"Copy","source":"limit"}]""");
        await Expect(In("Change 1", "Value")).ToHaveCountAsync(0);
    }

    [Theory]
    [InlineData("plus", "Plus")]
    [InlineData("minus", "Minus")]
    [InlineData("times", "Times")]
    [InlineData("divided by", "DividedBy")]
    [InlineData("remainder of division by", "Remainder")]
    public async Task CalculateAction_StartsWithTheVariableItself(string shown, string operation)
    {
        await MountListAsync("[]");
        await Button("Add change").ClickAsync();
        await In("Change 1", "Variable").SelectOptionAsync("step");

        await In("Change 1", "Action").SelectOptionAsync("calculate");
        await In("Change 1", "Operation").SelectOptionAsync(shown);
        await In("Change 1", "Value").FillAsync("2");

        await AssertReadsAsync($$"""
            [{"variable":"step","action":"Calculate","source":"step","operation":"{{operation}}","operand":{"value":{"kind":"Number","content":"2"},"variable":null} }]
            """);
        await Expect(Options("Change 1", "Type")).ToHaveTextAsync(["Number", "Variable"]);
    }

    [Fact]
    public async Task CalculateAction_CanUseAnotherVariable()
    {
        await MountListAsync("[{ variable: 'step', action: 'Calculate', source: 'step', operation: 'Plus', operand: { value: null, variable: 'limit' } }]");

        await In("Change 1", "Value").SelectOptionAsync("step");

        await AssertReadsAsync("""
            [{"variable":"step","action":"Calculate","source":"step","operation":"Plus","operand":{"value":null,"variable":"step"}}]
            """);
    }

    [Fact]
    public async Task AdvancedAction_IsReadAsTyped()
    {
        await MountListAsync("[{ variable: 'step', action: 'Set', value: { kind: 'Number', content: '1' } }]");

        await In("Change 1", "Action").SelectOptionAsync("advanced text");
        await In("Change 1", "Advanced text").FillAsync(" if(a, 1, 2) ");
        await AssertReadsAsync("""[{"variable":"step","action":"Advanced","advancedText":" if(a, 1, 2) "}]""");

        // What was entered for an action comes back with it.
        await In("Change 1", "Action").SelectOptionAsync("set to a value");
        await Expect(In("Change 1", "Value")).ToHaveValueAsync("1");
    }

    [Fact]
    public async Task VariablesThatAreAlreadyChanged_AreLeftOut()
    {
        await MountListAsync("[{ variable: 'ui', action: 'Copy', source: 'vha' }, { variable: 'step', action: 'Copy', source: 'limit' }]");

        await Expect(Options("Change 1", "Variable")).ToHaveTextAsync(["ui", "vha", "limit", "New variable…"]);
        await Expect(Options("Change 2", "Variable")).ToHaveTextAsync(["step", "vha", "limit", "New variable…"]);
        await Expect(Options("Change 2", "From")).ToHaveTextAsync(["ui", "step", "vha", "limit", "New variable…"]);

        await In("Change 1", "Variable").SelectOptionAsync("vha");
        await Expect(Options("Change 2", "Variable")).ToHaveTextAsync(["ui", "step", "limit", "New variable…"]);
        await Button("Delete change 1").ClickAsync();
        await Expect(Options("Change 1", "Variable")).ToHaveTextAsync(["ui", "step", "vha", "limit", "New variable…"]);
    }

    [Fact]
    public async Task NewVariable_CanHaveNoStartingValueOnlyWhereAChangeSetsIt()
    {
        await MountListAsync("[{ variable: 'ui', action: 'Copy', source: 'vha' }]");

        await In("Change 1", "From").SelectOptionAsync("New variable…");
        await Expect(Label("No starting value")).ToHaveCountAsync(0);
        await Button("Cancel").ClickAsync();

        await In("Change 1", "Variable").SelectOptionAsync("New variable…");
        await Label("Name").FillAsync("late");
        await Label("No starting value").CheckAsync();
        await Button("Add variable").ClickAsync();
        await AssertReadsAsync("""[{"variable":"late","action":"Copy","source":"vha"}]""");

        await Button("Add change").ClickAsync();
        await Expect(Options("Change 2", "Variable")).ToHaveTextAsync(
            ["Choose a variable…", "ui", "step", "vha", "limit", "New variable…"]);
    }

    [Fact]
    public async Task DeletedChange_MovesTheFocus()
    {
        await MountListAsync("[]");
        for (var i = 0; i < 3; i++)
            await Button("Add change").PressAsync("Enter");

        await Button("Delete change 2").PressAsync("Enter");
        await Expect(In("Change 2", "Variable")).ToBeFocusedAsync();
        await Button("Delete change 2").PressAsync("Enter");
        await Expect(In("Change 1", "Variable")).ToBeFocusedAsync();
        await Button("Delete change 1").PressAsync("Enter");
        await Expect(Button("Add change")).ToBeFocusedAsync();
        await AssertReadsAsync("[]");
        Assert.Equal(6, await Page.EvaluateAsync<int>("() => window.changes"));
    }

    [Fact]
    public async Task Errors_AreShownAtTheirInputs()
    {
        await MountListAsync(AllChanges);

        await ShowErrorsAsync("""
            [{ message: 'E1', input: '[0].value' }, { message: 'E2', input: '[1].source' }, { message: 'E3', input: '[1].operand' },
             { message: 'E4', input: '[2].variable' }, { message: 'E5', input: '[3].advancedText' }, { message: 'E6', input: '[1].operation' },
             { message: 'E7', input: '[2]' }, { message: 'E8', input: null }]
            """);

        await Expect(In("Change 1", "Value")).ToHaveAccessibleDescriptionAsync("E1");
        await Expect(In("Change 2", "From")).ToHaveAccessibleDescriptionAsync("E2");
        await Expect(In("Change 2", "Value")).ToHaveAccessibleDescriptionAsync("E3");
        await Expect(In("Change 3", "Variable")).ToHaveAccessibleDescriptionAsync("E4");
        await Expect(In("Change 4", "Advanced text")).ToHaveAccessibleDescriptionAsync("E5");
        await Expect(In("Change 2", "Operation")).ToHaveAccessibleDescriptionAsync("E6");
        await Expect(Part("Change 3").GetByText("E7")).ToBeVisibleAsync();
        await Expect(Page.GetByText("E8")).ToBeVisibleAsync();

        await In("Change 1", "Value").FillAsync("x");
        await Expect(Page.GetByText("E1", new() { Exact = true })).ToBeHiddenAsync();
        await ShowErrorsAsync("[]");
        await Expect(Page.GetByRole(AriaRole.Alert).Filter(new() { Visible = true })).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task UnknownVariables_CanBeCorrected()
    {
        await MountListAsync("""
            [{ variable: 'ui', action: 'Advanced', advancedText: 'blue' },
             { variable: 'step', action: 'Calculate', source: 'step', operation: 'Plus', operand: { value: null, variable: 'who' } }]
            """);
        await ShowErrorsAsync("""
            [{ message: 'No blue.', input: '[0].advancedText', unknownVariable: 'blue' }, { message: 'No who.', input: '[1].operand', unknownVariable: 'who' }]
            """);

        // A calculation has no text.
        await Expect(Button("Write 'who' as text")).ToHaveCountAsync(0);
        await Button("Write 'blue' as text").ClickAsync();
        await Expect(In("Change 1", "Advanced text")).ToHaveValueAsync("'blue'");
        await Button("Add 'who' as a new variable").ClickAsync();
        await Button("Add variable").ClickAsync();
        await Expect(Page.GetByText("No who.")).ToBeHiddenAsync();
    }

    [Fact]
    public async Task Keyboard_MakesAChange()
    {
        await MountListAsync("[]");
        await Button("Add change").PressAsync("Enter");

        await Page.Keyboard.PressAsync("s"); // step
        await Page.Keyboard.PressAsync("Tab");
        await Page.Keyboard.TypeAsync("cal"); // calculate
        foreach (var _ in Enumerable.Range(0, 4)) // From, Operation, Type, Value
            await Page.Keyboard.PressAsync("Tab");
        await Page.Keyboard.TypeAsync("1");

        await AssertReadsAsync("""
            [{"variable":"step","action":"Calculate","source":"step","operation":"Plus","operand":{"value":{"kind":"Number","content":"1"},"variable":null}}]
            """);
    }
}
