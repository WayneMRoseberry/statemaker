using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Tests.Components;

public class ConditionEditorTests : ComponentTest
{
    private const string Always = """{ group: { match: 'All', isNegated: false, items: [] }, advancedText: null }""";

    private const string Nested = """
        { group: { match: 'All', isNegated: false, items: [
          { type: 'row', variable: 'ui', comparison: 'Equals', value: { value: { kind: 'Text', content: 'alerts' }, variable: null } },
          { type: 'group', match: 'Any', isNegated: true, items: [
            { type: 'row', variable: 'step', comparison: 'IsLessThan', value: { value: null, variable: 'limit' } },
            { type: 'group', match: 'All', isNegated: false, items: [
              { type: 'row', variable: 'vha', comparison: 'DoesNotEqual', value: { value: { kind: 'TrueFalse', content: 'true' }, variable: null } }] }] }] }, advancedText: null }
        """;

    private static readonly string[] AllComparisons =
        ["equals", "does not equal", "is less than", "is at most", "is greater than", "is at least"];

    protected override IReadOnlyList<string> Scripts =>
        ["editor-tools", "value-editor", "variable-list", "new-variable", "condition-editor"];

    /// <summary>
    /// The editor with a server whose answers say what it was asked. The text "rows" can be shown
    /// as rows, and others cannot. With <c>window.hold</c> set, answers wait in <c>window.held</c>.
    /// </summary>
    private async Task MountEditorAsync(string condition, string more = "")
    {
        await Page.EvaluateAsync("""
            () => {
              window.held = [];
              const answer = (result) => window.hold ? new Promise((resolve) => window.held.push(() => resolve(result))) : Promise.resolve(result);
              const incomplete = (group) => group.items.some((i) => i.type === 'row' ? !i.variable : incomplete(i));
              window.server = {
                writeExpression: (condition) => {
                  window.calls.push(['write', condition]);
                  return answer(condition.group && incomplete(condition.group)
                    ? { errors: [{ message: 'Choose a variable.', input: 'group.items[0].variable' }] }
                    : { expression: `text ${condition.group.items.length}`, description: `words ${condition.group.items.length}` });
                },
                readExpression: (text) => {
                  window.calls.push(['read', text]);
                  return answer(text.startsWith('rows')
                    ? { description: text, reason: null, condition: { group: { match: 'Any', isNegated: false, items: [
                        { type: 'row', variable: 'step', comparison: 'Equals', value: { value: { kind: 'Number', content: '1' }, variable: null } }] }, advancedText: null } }
                    : { description: text, reason: `Rows cannot show ${text}.`, condition: { group: null, advancedText: text } });
                },
                writeAsText: (text, name) => answer({ expression: text.replace(name, `'${name}'`) }),
              };
            }
            """);
        await MountAsync($$"""
            editors.conditionEditor({ condition: {{condition}}, ...window.server, delay: 50, onChange: changed,
              store: editors.tools.variableStore([{ name: 'ui', kind: 'Text' }, { name: 'step', kind: 'Number' }, { name: 'vha', kind: 'TrueFalse' },
                { name: 'limit', kind: 'Number' }, { name: 'any', kind: null }]){{more}} })
            """);
    }

    private ILocator Part(string name) => Page.GetByRole(AriaRole.Group, new() { Name = name, Exact = true });

    private ILocator In(string part, string label) => Part(part).GetByLabel(label, new() { Exact = true });

    private ILocator Sentence => Page.Locator(".condition-sentence");

    private async Task AssertLabelsAsync(ILocator select, params string[] expected) =>
        await Expect(select.Locator("option")).ToHaveTextAsync(expected);

    // Rows

    [Fact]
    public async Task NoRows_IsShownAsAlways()
    {
        await MountEditorAsync(Always);

        await Expect(Page.GetByText("Always", new() { Exact = true })).ToBeVisibleAsync();
        await AssertReadsAsync("""{"group":{"type":"group","match":"All","isNegated":false,"items":[]},"advancedText":null}""");
    }

    [Fact]
    public async Task Rows_CanBeAddedFilledAndDeleted()
    {
        await MountEditorAsync(Always);

        await Button("Add condition").ClickAsync();
        await Expect(In("Condition 1", "Variable")).ToBeFocusedAsync();
        await Expect(Page.GetByText("Always", new() { Exact = true })).ToBeHiddenAsync();
        await In("Condition 1", "Variable").SelectOptionAsync("step");
        await In("Condition 1", "Comparison").SelectOptionAsync("is at least");
        await In("Condition 1", "Value").FillAsync("5");
        await Button("Add condition").ClickAsync();
        await In("Condition 2", "Variable").SelectOptionAsync("ui");
        await In("Condition 2", "Value").FillAsync("it's");

        await AssertReadsAsync("""
            {"group":{"type":"group","match":"All","isNegated":false,"items":[
              {"type":"row","variable":"step","comparison":"IsAtLeast","value":{"value":{"kind":"Number","content":"5"},"variable":null}},
              {"type":"row","variable":"ui","comparison":"Equals","value":{"value":{"kind":"Text","content":"it's"},"variable":null}}]},"advancedText":null}
            """);

        await Button("Delete condition 1").ClickAsync();
        await Expect(In("Condition 1", "Variable")).ToHaveValueAsync("ui");
        await Expect(Part("Condition 2")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task LoadedCondition_IsReadUnchanged()
    {
        await MountEditorAsync(Nested);

        await AssertReadsAsync("""
            {"group":{"type":"group","match":"All","isNegated":false,"items":[
              {"type":"row","variable":"ui","comparison":"Equals","value":{"value":{"kind":"Text","content":"alerts"},"variable":null}},
              {"type":"group","match":"Any","isNegated":true,"items":[
                {"type":"row","variable":"step","comparison":"IsLessThan","value":{"value":null,"variable":"limit"}},
                {"type":"group","match":"All","isNegated":false,"items":[
                  {"type":"row","variable":"vha","comparison":"DoesNotEqual","value":{"value":{"kind":"TrueFalse","content":"true"},"variable":null}}]}]}]},"advancedText":null}
            """);
    }

    [Fact]
    public async Task Comparisons_FollowTheTypeOfTheVariable()
    {
        await MountEditorAsync(Always);
        await Button("Add condition").ClickAsync();
        var variable = In("Condition 1", "Variable");
        var comparison = In("Condition 1", "Comparison");

        await variable.SelectOptionAsync("any");
        await AssertLabelsAsync(comparison, AllComparisons);
        await variable.SelectOptionAsync("step");
        await AssertLabelsAsync(comparison, AllComparisons);
        await comparison.SelectOptionAsync("is less than");
        await variable.SelectOptionAsync("ui");
        await AssertLabelsAsync(comparison, "equals", "does not equal");
        await Expect(comparison).ToHaveValueAsync("Equals");
        await comparison.SelectOptionAsync("does not equal");
        await variable.SelectOptionAsync("vha");
        await AssertLabelsAsync(comparison, "equals", "does not equal");
        await Expect(comparison).ToHaveValueAsync("DoesNotEqual");
    }

    [Fact]
    public async Task LoadedComparison_ThatIsNotOffered_IsKept()
    {
        await MountEditorAsync("""
            { group: { match: 'All', isNegated: false, items: [{ type: 'row', variable: 'ui', comparison: 'IsGreaterThan', value: { value: { kind: 'Text', content: 'a' } } }] } }
            """);

        await AssertLabelsAsync(In("Condition 1", "Comparison"), "equals", "does not equal", "is greater than");
        await Expect(In("Condition 1", "Comparison")).ToHaveValueAsync("IsGreaterThan");
    }

    [Fact]
    public async Task Type_FollowsTheVariableUntilTheUserChangesIt()
    {
        await MountEditorAsync(Always);
        await Button("Add condition").ClickAsync();

        foreach (var (name, kind) in new[] { ("step", "Number"), ("vha", "TrueFalse"), ("ui", "Text"), ("any", "Text") })
        {
            await In("Condition 1", "Variable").SelectOptionAsync(name);
            await Expect(In("Condition 1", "Type")).ToHaveValueAsync(kind);
        }

        await In("Condition 1", "Type").SelectOptionAsync("Number");
        await In("Condition 1", "Comparison").SelectOptionAsync("does not equal");
        await Expect(In("Condition 1", "Type")).ToHaveValueAsync("Number");
    }

    // Groups

    [Fact]
    public async Task Groups_CanBeNestedChangedAndDeleted()
    {
        await MountEditorAsync(Always);

        await Button("Add group").ClickAsync();
        await Expect(In("Condition 1.1", "Variable")).ToBeFocusedAsync();
        await Part("Group 1").GetByRole(AriaRole.Button, new() { Name = "Add group" }).ClickAsync();
        await Part("Group 1.2").GetByRole(AriaRole.Button, new() { Name = "Add group" }).ClickAsync();
        await Expect(Part("Condition 1.2.2.1")).ToBeVisibleAsync();

        await Part("Group 1.2.2").GetByLabel("Match").SelectOptionAsync("any");
        await Part("Group 1.2.2").GetByLabel("not").CheckAsync();
        await Part("Group 1").GetByLabel("Match").First.SelectOptionAsync("any");
        const string row = """{"type":"row","variable":null,"comparison":"Equals","value":{"value":{"kind":"Text","content":""},"variable":null}}""";
        await AssertReadsAsync($$"""
            {"group":{"type":"group","match":"All","isNegated":false,"items":[{"type":"group","match":"Any","isNegated":false,"items":[{{row}},
              {"type":"group","match":"All","isNegated":false,"items":[{{row}},
                {"type":"group","match":"Any","isNegated":true,"items":[{{row}}]}]}]}]},"advancedText":null}
            """);

        await Button("Delete group 1.2").ClickAsync();
        await Expect(Part("Group 1.2")).ToHaveCountAsync(0);
        await Expect(Part("Condition 1.1")).ToBeVisibleAsync();
        await Expect(In("Condition 1.1", "Variable")).ToBeFocusedAsync();
    }

    [Fact]
    public async Task OuterGroup_HasMatchAndNotButNoDelete()
    {
        await MountEditorAsync(Always);

        await Label("Match").SelectOptionAsync("any");
        await Label("not").CheckAsync();

        await AssertReadsAsync("""{"group":{"type":"group","match":"Any","isNegated":true,"items":[]},"advancedText":null}""");
        await Expect(Page.GetByRole(AriaRole.Button, new() { NameRegex = new("^Delete") })).ToHaveCountAsync(0);
    }

    // The sentence

    [Fact]
    public async Task Sentence_FollowsTheRowsAfterAPause()
    {
        await MountEditorAsync(Nested);
        await Expect(Sentence).ToHaveTextAsync("words 2");

        await Page.EvaluateAsync("() => { window.calls.length = 0; }");
        await In("Condition 1", "Value").PressSequentiallyAsync("abcdef", new() { Delay = 1 });
        await Button("Delete group 2").ClickAsync();
        await Expect(Sentence).ToHaveTextAsync("words 1");
        Assert.InRange(await Page.EvaluateAsync<int>("() => window.calls.length"), 1, 3); // Not one for each key.

        await Button("Add condition").ClickAsync();
        await Button("Delete condition 1").ClickAsync();
        await Expect(Sentence).ToHaveTextAsync("Complete every condition to see it in words.");
        await Expect(Page.GetByText("Choose a variable.", new() { Exact = true })).ToBeHiddenAsync(); // Only when the user is done.
    }

    [Fact]
    public async Task SlowAnswer_DoesNotReplaceANewerOne()
    {
        await MountEditorAsync(Nested);
        await Expect(Sentence).ToHaveTextAsync("words 2");
        await Page.EvaluateAsync("() => { window.hold = true; }");

        await Button("Delete group 2").ClickAsync();
        await Page.WaitForFunctionAsync("() => window.held.length === 1");
        await Button("Delete condition 1").ClickAsync();
        await Page.WaitForFunctionAsync("() => window.held.length === 2");
        await Page.EvaluateAsync("() => { window.held[1](); window.held[0](); }");

        await Expect(Sentence).ToHaveTextAsync("words 0");
        await Page.EvaluateAsync("() => new Promise((resolve) => setTimeout(resolve, 50))");
        await Expect(Sentence).ToHaveTextAsync("words 0");
    }

    // Advanced text

    private ILocator Text => Label("Advanced text");

    [Fact]
    public async Task AdvancedText_StartsWithTheCurrentExpression()
    {
        await MountEditorAsync(Nested);

        await Button("Use advanced text").ClickAsync();

        await Expect(Text).ToHaveValueAsync("text 2");
        await Expect(Text).ToBeFocusedAsync();
        await AssertReadsAsync("""{"group":null,"advancedText":"text 2"}""");
        await Expect(Sentence).ToBeHiddenAsync();
        await Expect(Button("Use rows")).ToBeDisabledAsync();
        await Expect(Page.GetByText("Rows cannot show text 2.")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task AdvancedText_NeedsCompleteRows()
    {
        await MountEditorAsync(Always);
        await Button("Add condition").ClickAsync();

        await Button("Use advanced text").ClickAsync();

        await Expect(Page.GetByText("Choose a variable.", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Text).ToBeHiddenAsync();
    }

    [Fact]
    public async Task AdvancedText_CanBecomeRowsIfTheyCanShowIt()
    {
        await MountEditorAsync("{ group: null, advancedText: 'a + 1' }");
        await Expect(Text).ToHaveValueAsync("a + 1");
        await Expect(Button("Use rows")).ToBeDisabledAsync();
        await Expect(Button("Use rows")).ToHaveAccessibleDescriptionAsync("Rows cannot show a + 1.");

        await Text.FillAsync("rows");
        await Button("Use rows").ClickAsync();

        await Expect(In("Condition 1", "Variable")).ToHaveValueAsync("step");
        await Expect(Label("Match")).ToHaveValueAsync("Any");
        await Expect(Sentence).ToHaveTextAsync("words 1");
    }

    [Fact]
    public async Task SlowAnswer_DoesNotAllowRowsForNewerText()
    {
        await MountEditorAsync("{ group: null, advancedText: 'x' }");
        await Expect(Page.GetByText("Rows cannot show x.")).ToBeVisibleAsync();
        await Page.EvaluateAsync("() => { window.hold = true; }");

        await Text.FillAsync("rows");
        await Page.WaitForFunctionAsync("() => window.held.length === 1");
        await Text.FillAsync("y");
        await Expect(Button("Use rows")).ToBeDisabledAsync();
        await Page.WaitForFunctionAsync("() => window.held.length === 2");
        await Page.EvaluateAsync("() => { window.held[1](); window.held[0](); }");

        await Expect(Page.GetByText("Rows cannot show y.")).ToBeVisibleAsync();
        await Expect(Button("Use rows")).ToBeDisabledAsync();
    }

    [Fact]
    public async Task ServerThatDoesNotAnswer_IsReported()
    {
        await MountEditorAsync(Always, ", writeExpression: async () => { throw new Error('No connection.'); }");

        await Expect(Sentence).ToHaveTextAsync("No connection.");
        await Button("Use advanced text").ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Alert).Filter(new() { Visible = true })).ToHaveTextAsync("No connection.");
    }

    // Errors

    [Fact]
    public async Task Errors_AreShownAtTheirInputs()
    {
        await MountEditorAsync(Nested);

        await ShowErrorsAsync("""
            [{ message: 'E1', input: 'group.items[0].value' }, { message: 'E2', input: 'group.items[1].items[0].variable' },
             { message: 'E3', input: 'group.items[1].items[1]' }, { message: 'E4', input: 'group.items[1].items[1].items[0].comparison' },
             { message: 'E5', input: null }]
            """);

        await Expect(In("Condition 1", "Value")).ToHaveAccessibleDescriptionAsync("E1");
        await Expect(In("Condition 2.1", "Variable")).ToHaveAccessibleDescriptionAsync("E2");
        await Expect(In("Condition 2.2.1", "Comparison")).ToHaveAccessibleDescriptionAsync("E4");
        await Expect(Part("Group 2.2").GetByText("E3")).ToBeVisibleAsync();
        await Expect(Page.GetByText("E5")).ToBeVisibleAsync();

        await ShowErrorsAsync("[]");
        await Expect(Page.GetByRole(AriaRole.Alert).Filter(new() { Visible = true })).ToHaveCountAsync(0);
    }

    private const string WithNew = ", newVariable: { check: async () => ({ warnings: [] }) }";

    [Fact]
    public async Task UnknownVariableInAdvancedText_CanBeAdded()
    {
        await MountEditorAsync("{ group: null, advancedText: 'who == 1' }", WithNew);
        await ShowErrorsAsync("[{ message: 'There is no variable who.', input: 'advancedText', unknownVariable: 'who' }]");
        await Expect(Text).ToHaveAttributeAsync("aria-invalid", "true");

        await Button("Add 'who' as a new variable").ClickAsync();
        await Expect(Label("Name")).ToHaveValueAsync("who");
        await Button("Add variable").ClickAsync();

        await Expect(Page.GetByText("There is no variable who.")).ToBeHiddenAsync();
        await Expect(Text).ToHaveValueAsync("who == 1");
        await Expect(Text).ToBeFocusedAsync();
    }

    [Fact]
    public async Task UnknownVariableInAdvancedText_CanBeWrittenAsText()
    {
        await MountEditorAsync("{ group: null, advancedText: 'ui == who' }", WithNew);
        await ShowErrorsAsync("[{ message: 'There is no variable who.', input: 'advancedText', unknownVariable: 'who' }]");

        await Button("Write 'who' as text").ClickAsync();

        await Expect(Text).ToHaveValueAsync("ui == 'who'");
        await Expect(Page.GetByText("There is no variable who.")).ToBeHiddenAsync();
    }

    [Fact]
    public async Task UnknownVariableAsAValue_CanBeWrittenAsText()
    {
        await MountEditorAsync("""
            { group: { match: 'All', isNegated: false, items: [{ type: 'row', variable: 'ui', comparison: 'Equals', value: { value: null, variable: 'who' } }] } }
            """, WithNew);
        await ShowErrorsAsync("[{ message: 'There is no variable who.', input: 'group.items[0].value', unknownVariable: 'who' }]");

        await Button("Write 'who' as text").ClickAsync();

        await Expect(In("Condition 1", "Type")).ToHaveValueAsync("Text");
        await Expect(In("Condition 1", "Value")).ToHaveValueAsync("who");
    }

    [Fact]
    public async Task NewVariable_IsOfferedInEveryRow()
    {
        await MountEditorAsync(Always, WithNew);
        await Button("Add condition").ClickAsync();
        await Button("Add condition").ClickAsync();

        await In("Condition 1", "Variable").SelectOptionAsync("New variable…");
        await Label("Name").FillAsync("fresh");
        await Part("New variable").GetByLabel("Type").SelectOptionAsync("TrueFalse");
        await Button("Add variable").ClickAsync();

        await Expect(In("Condition 1", "Type")).ToHaveValueAsync("TrueFalse");
        await In("Condition 2", "Variable").SelectOptionAsync("fresh");
        await Expect(In("Condition 2", "Type")).ToHaveValueAsync("TrueFalse");
    }

    [Fact]
    public async Task SlowAnswer_DoesNotSwitchToAdvancedTextAfterAnEdit()
    {
        await MountEditorAsync(Nested);
        await Expect(Sentence).ToHaveTextAsync("words 2");
        await Page.EvaluateAsync("() => { window.hold = true; }");

        await Button("Use advanced text").ClickAsync();
        await In("Condition 1", "Value").FillAsync("newer");
        await Page.WaitForFunctionAsync("() => window.held.length === 2");
        await Page.EvaluateAsync("() => window.held.forEach((answer) => answer())");

        await Expect(Text).ToBeHiddenAsync();
        await Expect(In("Condition 1", "Value")).ToHaveValueAsync("newer");
    }

    [Fact]
    public async Task NotWithoutConditions_IsExplainedInTheSentence()
    {
        await MountEditorAsync(Always, ", writeExpression: async () => ({ errors: [{ message: 'Not needs a condition.', input: 'group' }] })");

        await Label("not").CheckAsync();

        await Expect(Sentence).ToHaveTextAsync("Not needs a condition.");
        await Expect(Page.GetByText("Always", new() { Exact = true })).ToBeHiddenAsync();
    }

    [Fact]
    public async Task WritingAsText_ThatIsRefused_KeepsTheText()
    {
        await MountEditorAsync("{ group: null, advancedText: 'ui == who' }",
            ", writeAsText: async () => ({ errors: [{ message: 'Change it yourself.', input: 'text' }] })");
        await ShowErrorsAsync("[{ message: 'There is no variable who.', input: 'advancedText', unknownVariable: 'who' }]");
        await Expect(Button("Add 'who' as a new variable")).ToHaveCountAsync(0);

        await Button("Write 'who' as text").ClickAsync();

        await Expect(Page.GetByText("Change it yourself.")).ToBeVisibleAsync();
        await Expect(Text).ToHaveValueAsync("ui == who");
    }

    [Fact]
    public async Task AddingAVariableToAdvancedText_CanBeCancelled()
    {
        await MountEditorAsync("{ group: null, advancedText: 'who == 1' }", WithNew);
        await ShowErrorsAsync("[{ message: 'There is no variable who.', input: 'advancedText', unknownVariable: 'who' }]");

        await Button("Add 'who' as a new variable").ClickAsync();
        await Page.Keyboard.PressAsync("Escape");

        await Expect(Part("New variable")).ToHaveCountAsync(0);
        await Expect(Text).ToBeFocusedAsync();
        await Expect(Page.GetByText("There is no variable who.")).ToBeVisibleAsync();
    }

    // Keyboard

    [Fact]
    public async Task Keyboard_MakesAConditionFromBeginningToEnd()
    {
        await MountEditorAsync(Always);
        await Button("Add condition").FocusAsync();

        await Page.Keyboard.PressAsync("Enter");
        await Page.Keyboard.PressAsync("s"); // step
        await Page.Keyboard.PressAsync("Tab");
        await Page.Keyboard.TypeAsync("is g"); // is greater than
        await Page.Keyboard.PressAsync("Tab"); // Type
        await Page.Keyboard.PressAsync("Tab");
        await Page.Keyboard.TypeAsync("7");

        await AssertReadsAsync("""
            {"group":{"type":"group","match":"All","isNegated":false,"items":[
              {"type":"row","variable":"step","comparison":"IsGreaterThan","value":{"value":{"kind":"Number","content":"7"},"variable":null}}]},"advancedText":null}
            """);
        await AssertEveryInputHasALabelAsync();
    }

    [Fact]
    public async Task Focus_AfterDeleting_GoesToTheNextPreviousOrAddButton()
    {
        await MountEditorAsync(Always);
        for (var i = 0; i < 3; i++)
            await Button("Add condition").ClickAsync();

        await Button("Delete condition 2").PressAsync("Enter");
        await Expect(In("Condition 2", "Variable")).ToBeFocusedAsync();
        await Button("Delete condition 2").PressAsync("Enter");
        await Expect(In("Condition 1", "Variable")).ToBeFocusedAsync();
        await Button("Delete condition 1").PressAsync("Enter");
        await Expect(Button("Add condition")).ToBeFocusedAsync();
    }

    [Fact]
    public async Task EveryInput_HasALabel()
    {
        await MountEditorAsync(Nested, WithNew);
        await AssertEveryInputHasALabelAsync();
        await Button("Use advanced text").ClickAsync();
        await AssertEveryInputHasALabelAsync();
    }
}
