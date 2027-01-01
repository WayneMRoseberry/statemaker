using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Tests.Components;

public class VariableListTests : ComponentTest
{
    protected override IReadOnlyList<string> Scripts => ["editor-tools", "value-editor", "variable-list", "new-variable"];

    private Task MountListAsync(string variables, string more = "") => MountAsync(
        $"editors.variableList({{ label: 'Variable', store: editors.tools.variableStore({variables}), onChange: changed{more} }})");

    private const string WithNew = ", newVariable: { check: async () => ({ warnings: [] }) }";

    private ILocator Options => Label("Variable").Locator("option");

    [Fact]
    public async Task NoVariables_OffersOnlyToChoose()
    {
        await MountListAsync("[]");

        await Expect(Options).ToHaveTextAsync(["Choose a variable…"]);
        await AssertReadsAsync("null");
    }

    [Fact]
    public async Task Variables_AreListedAsWrittenWithTheirNotes()
    {
        await MountListAsync("""
            [{ name: 'Step' }, { name: 'step', isInMachine: true, isInEveryState: true },
             { name: 'late', isInMachine: true, isInEveryState: false }, { name: 'new', isInMachine: false, isInEveryState: false },
             { name: '_stateId', label: 'State ID' }, { name: '<b>' }]
            """);

        await Expect(Options).ToHaveTextAsync([
            "Choose a variable…", "Step", "step", "late (not in every state)", "new (not in the machine yet)", "State ID", "<b>"]);

        await Label("Variable").SelectOptionAsync("_stateId");
        await AssertReadsAsync("\"_stateId\"");
        Assert.Equal(1, await Page.EvaluateAsync<int>("() => window.changes"));
    }

    [Fact]
    public async Task SelectedVariable_ThatIsNoLongerKnown_IsKept()
    {
        await MountListAsync("[{ name: 'a' }]", ", selected: 'gone'");

        await Expect(Options).ToHaveTextAsync(["a", "gone (unknown)"]);
        await AssertReadsAsync("\"gone\"");
    }

    [Fact]
    public async Task NewVariable_IsTheLastChoiceOnlyWhereAllowed()
    {
        await MountListAsync("[{ name: 'a' }]");
        await Expect(Options).ToHaveTextAsync(["Choose a variable…", "a"]);

        await MountListAsync("[{ name: 'a' }]", WithNew);
        await Expect(Options).ToHaveTextAsync(["Choose a variable…", "a", "New variable…"]);
    }

    [Fact]
    public async Task NewVariable_IsAddedToTheStoreAndSelected()
    {
        await MountListAsync("[{ name: 'a' }]", ", selected: 'a'" + WithNew);

        await Label("Variable").SelectOptionAsync("New variable…");
        await Expect(Label("Name")).ToBeFocusedAsync();
        await AssertReadsAsync("\"a\""); // Not chosen yet.
        await Label("Name").FillAsync("b");
        await Label("Type").SelectOptionAsync("Number");
        await Label("Value").FillAsync("1");
        await Button("Add variable").ClickAsync();

        await AssertReadsAsync("\"b\"");
        await Expect(Options).ToHaveTextAsync(["a", "b", "New variable…"]);
        await Expect(Label("Variable")).ToBeFocusedAsync();
        await Expect(Label("Name")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task NewVariable_Cancelled_KeepsTheSelection()
    {
        await MountListAsync("[{ name: 'a' }]", ", selected: 'a'" + WithNew);

        await Label("Variable").SelectOptionAsync("New variable…");
        await Button("Cancel").ClickAsync();

        await AssertReadsAsync("\"a\"");
        await Expect(Options).ToHaveTextAsync(["a", "New variable…"]);
        await Expect(Label("Variable")).ToBeFocusedAsync();
        Assert.Equal(0, await Page.EvaluateAsync<int>("() => window.changes"));
    }

    [Fact]
    public async Task VariableAddedToTheStore_IsOfferedInEveryList()
    {
        await MountAsync("""
            (() => { const store = editors.tools.variableStore([{ name: 'a' }]);
              const first = editors.variableList({ label: 'First', store });
              const second = editors.variableList({ label: 'Second', store, selected: 'b' });
              const element = document.createElement('div'); element.append(first.element, second.element);
              return { element, read: () => store.added(), store }; })()
            """);
        await Expect(Label("Second").Locator("option")).ToHaveTextAsync(["a", "b (unknown)"]);

        await Page.EvaluateAsync("() => component.store.add({ name: 'b', value: { kind: 'Text', content: '' } })");

        await Expect(Label("First").Locator("option")).ToHaveTextAsync(["Choose a variable…", "a", "b"]);
        await Expect(Label("Second").Locator("option")).ToHaveTextAsync(["a", "b"]);
        await AssertReadsAsync("""[{"name":"b","value":{"kind":"Text","content":""}}]""");
    }

    [Fact]
    public async Task UnknownVariable_CanBeAddedFromItsError()
    {
        await MountListAsync("[]", ", selected: 'who'" + WithNew);

        await ShowErrorsAsync("[{ message: 'There is no variable who.', input: null, unknownVariable: 'who' }]");
        await Button("Add 'who' as a new variable").ClickAsync();
        await Expect(Label("Name")).ToHaveValueAsync("who");
        await Button("Add variable").ClickAsync();

        await Expect(Options).ToHaveTextAsync(["who", "New variable…"]);
        await Expect(Page.GetByText("There is no variable who.")).ToBeHiddenAsync();
    }

    [Fact]
    public async Task Keyboard_ChoosesAVariable()
    {
        await MountListAsync("[{ name: 'a' }, { name: 'b' }]");

        await Page.Keyboard.PressAsync("Tab");
        await Page.Keyboard.PressAsync("b");

        await AssertReadsAsync("\"b\"");
        await AssertEveryInputHasALabelAsync();
    }
}
