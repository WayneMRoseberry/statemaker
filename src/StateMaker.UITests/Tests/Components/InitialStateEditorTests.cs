using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Tests.Components;

public class InitialStateEditorTests : ComponentTest
{
    protected override IReadOnlyList<string> Scripts =>
        ["editor-tools", "value-editor", "variable-list", "new-variable", "initial-state-editor"];

    /// <summary>An editor with a server that applies edits, and refuses the name "bad", the value
    /// "x" and deleting "used".</summary>
    private Task MountEditorAsync(string variables) => MountAsync($$"""
        (() => {
          let variables = {{variables}};
          const record = (name, value) => window.calls.push([name, value]);
          const refuse = (message, input) => ({ errors: [{ message, input }] });
          return editors.initialStateEditor({ variables,
            checkVariable: async (variable) => {
              record('check', variable);
              if (variable.name === 'bad') return refuse('Bad name.', 'name');
              return { warnings: variable.name === 'Step' ? [{ message: 'There is also step.', input: 'name' }] : [] };
            },
            addVariable: async (variable) => { record('add', variable); return { variables: variables = [...variables, variable] }; },
            changeVariable: async (change) => {
              record('change', change);
              if (change.value?.content === 'x') return refuse('Bad value.', 'value');
              return { variables: variables = variables.map((v) => v.name !== change.name ? v
                : { name: change.newName, value: change.value ?? v.value, otherJson: change.value ? null : v.otherJson }) };
            },
            deleteVariable: async (name) => {
              record('delete', name);
              if (name === 'used') return refuse("The rules 'A' and 'B' use it.", null);
              return { variables: variables = variables.filter((v) => v.name !== name) };
            } });
        })()
        """);

    private const string Three = """
        [{ name: 'step', value: { kind: 'Number', content: '5.0' } }, { name: 'used', value: { kind: 'Text', content: ' a ' } }, { name: 'list', value: null, otherJson: '[1]' }]
        """;

    private ILocator Items => Page.GetByRole(AriaRole.Listitem);

    private async Task AssertLastCallAsync(string expected) =>
        Assert.Equal(expected, await Page.EvaluateAsync<string>("() => JSON.stringify(window.calls.at(-1) ?? null)"));

    [Fact]
    public async Task Variables_AreListedWithTheirValues()
    {
        await MountEditorAsync(Three);

        await Expect(Items.Locator(".variable-text")).ToHaveTextAsync(["step: 5.0", "used: \" a \"", "list: [1]"]);
        await Expect(Page.GetByText("The initial state has no variables.")).ToBeHiddenAsync();
    }

    [Fact]
    public async Task Variable_CanBeAdded()
    {
        await MountEditorAsync("[]");
        await Expect(Page.GetByText("The initial state has no variables.")).ToBeVisibleAsync();

        await Button("Add variable…").ClickAsync();
        await Expect(Label("Name")).ToBeFocusedAsync();
        await Label("Name").FillAsync("on");
        await Label("Type").SelectOptionAsync("TrueFalse");
        await AssertEveryInputHasALabelAsync();
        await Button("Add variable").ClickAsync();

        await Expect(Items.Locator(".variable-text")).ToHaveTextAsync(["on: true"]);
        await AssertLastCallAsync("""["add",{"name":"on","value":{"kind":"TrueFalse","content":"true"}}]""");
        await Expect(Button("Add variable…")).ToBeFocusedAsync();
        await Expect(Label("Name")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task RefusedName_KeepsTheFormOpen()
    {
        await MountEditorAsync("[]");
        await Button("Add variable…").ClickAsync();
        await Label("Name").FillAsync("bad");
        await Button("Add variable").ClickAsync();

        await Expect(Label("Name")).ToHaveAccessibleDescriptionAsync("Bad name.");

        await Button("Cancel").ClickAsync();
        await Expect(Label("Name")).ToHaveCountAsync(0);
        await Expect(Button("Add variable…")).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Change_SendsOnlyWhatIsNew()
    {
        await MountEditorAsync(Three);

        await Button("Change 'step'").ClickAsync();
        await Expect(Label("Name")).ToHaveValueAsync("step");
        await Expect(Label("Value")).ToHaveValueAsync("5.0");
        await Label("Value").FillAsync("6");
        await Button("Change variable").ClickAsync();
        await Expect(Items.First).ToContainTextAsync("step: 6");
        await AssertLastCallAsync("""["change",{"name":"step","newName":"step","value":{"kind":"Number","content":"6"}}]""");
        await Expect(Button("Change 'step'")).ToBeFocusedAsync();

        await Button("Change 'list'").ClickAsync();
        await Label("Name").FillAsync("items");
        await Button("Change variable").ClickAsync();
        await Expect(Items.Last).ToContainTextAsync("items: [1]");
        await AssertLastCallAsync("""["change",{"name":"list","newName":"items","value":null}]""");
    }

    [Fact]
    public async Task Change_WithoutAnEdit_SendsNothing()
    {
        await MountEditorAsync(Three);

        await Button("Change 'list'").ClickAsync();
        await Button("Change variable").ClickAsync();

        await Expect(Label("Name")).ToHaveCountAsync(0);
        await AssertLastCallAsync("null");
    }

    [Fact]
    public async Task ReadOnlyValue_CanBeReplaced()
    {
        await MountEditorAsync(Three);

        await Button("Change 'list'").ClickAsync();
        await Button("Replace value").ClickAsync();
        await Label("Value").FillAsync("new");
        await Button("Change variable").ClickAsync();

        await AssertLastCallAsync("""["change",{"name":"list","newName":"list","value":{"kind":"Text","content":"new"}}]""");
    }

    [Fact]
    public async Task RefusedValue_IsShownAtTheValue()
    {
        await MountEditorAsync(Three);
        await Button("Change 'step'").ClickAsync();
        await Label("Value").FillAsync("x");
        await Button("Change variable").ClickAsync();

        await Expect(Label("Value")).ToHaveAccessibleDescriptionAsync("Bad value.");
    }

    [Fact]
    public async Task Rename_IsCheckedUnlessOnlyTheCaseChanges()
    {
        await MountEditorAsync(Three);

        await Button("Change 'step'").ClickAsync();
        await Label("Name").FillAsync("STEP");
        await Button("Change variable").ClickAsync();
        await Expect(Items.First).ToContainTextAsync("STEP: 5.0");
        Assert.DoesNotContain("check", await Page.EvaluateAsync<string>("() => JSON.stringify(window.calls)"), StringComparison.Ordinal);

        await Button("Change 'used'").ClickAsync();
        await Label("Name").FillAsync("Step");
        await Button("Change variable").ClickAsync();
        await Expect(Page.GetByText("There is also step.")).ToBeVisibleAsync();
        await Button("Change anyway").ClickAsync();
        await AssertLastCallAsync("""["change",{"name":"used","newName":"Step","value":null}]""");
    }

    [Fact]
    public async Task Delete_MovesTheFocusOrSaysWhyNot()
    {
        await MountEditorAsync(Three);

        await Button("Delete 'used'").ClickAsync();
        await Expect(Items.Nth(1).GetByRole(AriaRole.Alert)).ToHaveTextAsync("The rules 'A' and 'B' use it.");
        await Expect(Items).ToHaveCountAsync(3);

        await Button("Delete 'list'").PressAsync("Enter");
        await Expect(Button("Change 'used'")).ToBeFocusedAsync();
        await Button("Delete 'step'").PressAsync("Enter");
        await Expect(Button("Change 'used'")).ToBeFocusedAsync();
        await Expect(Page.GetByText("The rules 'A' and 'B' use it.")).ToBeHiddenAsync();
    }

    [Fact]
    public async Task DeletingTheOnlyVariable_MovesTheFocusToAdd()
    {
        await MountEditorAsync("[{ name: 'a', value: { kind: 'Text', content: '' } }]");

        await Button("Delete 'a'").PressAsync("Enter");

        await Expect(Button("Add variable…")).ToBeFocusedAsync();
        await Expect(Page.GetByText("The initial state has no variables.")).ToBeVisibleAsync();
    }

    private Task<bool> FinishAsync() => Page.EvaluateAsync<bool>("() => component.finish()");

    [Fact]
    public async Task Finish_SavesAnOpenFormWithEdits()
    {
        await MountEditorAsync(Three);
        await Button("Change 'step'").ClickAsync();
        await Label("Value").FillAsync("6");

        Assert.True(await FinishAsync());

        await AssertLastCallAsync("""["change",{"name":"step","newName":"step","value":{"kind":"Number","content":"6"}}]""");
        await Expect(Label("Name")).ToHaveCountAsync(0);

        await Button("Add variable…").ClickAsync();
        await Label("Name").FillAsync("more");
        Assert.True(await FinishAsync());
        await AssertLastCallAsync("""["add",{"name":"more","value":{"kind":"Text","content":""}}]""");
    }

    [Fact]
    public async Task Finish_WithoutEdits_SavesNothing()
    {
        await MountEditorAsync(Three);
        Assert.True(await FinishAsync());
        await Button("Add variable…").ClickAsync();
        Assert.True(await FinishAsync());
        await Button("Change 'list'").ClickAsync();
        Assert.True(await FinishAsync());

        await AssertLastCallAsync("null");
    }

    [Fact]
    public async Task Finish_ThatIsRefusedOrWarned_KeepsTheForm()
    {
        await MountEditorAsync(Three);
        await Button("Change 'step'").ClickAsync();
        await Label("Value").FillAsync("x");
        Assert.False(await FinishAsync());
        await Expect(Label("Value")).ToHaveAccessibleDescriptionAsync("Bad value.");

        await Button("Cancel").ClickAsync();
        await Button("Add variable…").ClickAsync();
        await Label("Name").FillAsync("Step");
        Assert.False(await FinishAsync());
        await Expect(Page.GetByText("There is also step.")).ToBeVisibleAsync();
        Assert.True(await FinishAsync()); // The user saw the warning.
        await Expect(Items).ToHaveCountAsync(4);
    }

    [Fact]
    public async Task OpeningAnotherForm_SavesTheEditsOfTheFirst()
    {
        await MountEditorAsync(Three);
        await Button("Change 'step'").ClickAsync();
        await Label("Value").FillAsync("6");
        await Button("Change 'used'").ClickAsync();

        await Expect(Label("Name")).ToHaveValueAsync("used");
        await Expect(Items.First).ToContainTextAsync("step: 6");
        await Label("Name").FillAsync("bad");
        await Button("Add variable…").ClickAsync();
        await Expect(Label("Name")).ToHaveAccessibleDescriptionAsync("Bad name.");
        await Expect(Label("Name")).ToHaveValueAsync("bad");
    }

    [Fact]
    public async Task Delete_SavesTheEditsOfAnotherVariableButNotItsOwn()
    {
        await MountEditorAsync(Three);
        await Button("Change 'step'").ClickAsync();
        await Label("Value").FillAsync("6");
        await Button("Delete 'list'").ClickAsync();
        await Expect(Items).ToHaveCountAsync(2);
        await Expect(Items.First).ToContainTextAsync("step: 6");

        await Button("Change 'step'").ClickAsync();
        await Label("Value").FillAsync("7");
        await Button("Delete 'step'").ClickAsync();
        await Expect(Items).ToHaveCountAsync(1);
        Assert.DoesNotContain("\"7\"", await Page.EvaluateAsync<string>("() => JSON.stringify(window.calls)"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task DiscardForm_LosesOnlyTheForm()
    {
        await MountEditorAsync(Three);
        Assert.False(await Page.EvaluateAsync<bool>("() => component.discardForm()"));
        await Button("Change 'step'").ClickAsync();
        await Label("Value").FillAsync("6");

        Assert.True(await Page.EvaluateAsync<bool>("() => component.discardForm()"));

        await Expect(Label("Name")).ToHaveCountAsync(0);
        await Expect(Button("Change 'step'")).ToBeFocusedAsync();
        await AssertLastCallAsync("null");
    }

    [Fact]
    public async Task OpeningAnotherForm_ClosesTheFirst()
    {
        await MountEditorAsync(Three);

        await Button("Change 'step'").ClickAsync();
        await Button("Change 'used'").ClickAsync();
        await Expect(Label("Name")).ToHaveValueAsync("used");
        await Button("Add variable…").ClickAsync();
        await Expect(Label("Name")).ToHaveValueAsync("");
    }

    [Fact]
    public async Task FailedRequest_IsShownAndKeepsTheForm()
    {
        await MountAsync("""
            editors.initialStateEditor({ variables: [{ name: 'step', value: { kind: 'Number', content: '1' } }],
              checkVariable: async () => ({ warnings: [] }),
              changeVariable: async () => { throw new Error('No server.'); } })
            """);
        await Button("Change 'step'").ClickAsync();
        await Label("Value").FillAsync("2");

        await Button("Change variable").ClickAsync();

        await Expect(Page.GetByText("No server.")).ToBeVisibleAsync();
        await Expect(Label("Value")).ToHaveValueAsync("2");
        await Expect(Items.Locator(".variable-text")).ToHaveTextAsync(["step: 1"]);
    }

    [Fact]
    public async Task Finish_DuringAnEdit_WaitsForIt()
    {
        await MountAsync("""
            editors.initialStateEditor({ variables: [],
              checkVariable: async () => ({ warnings: [] }),
              addVariable: (variable) => new Promise((resolve) => {
                window.calls.push('add');
                window.answer = () => resolve({ variables: [variable] });
              }) })
            """);
        await Button("Add variable…").ClickAsync();
        await Label("Name").FillAsync("a");
        await Button("Add variable").ClickAsync();
        await Page.WaitForFunctionAsync("() => window.calls.length === 1");

        var finished = await Page.EvaluateAsync<bool>(
            "async () => { const finish = window.component.finish(); window.answer(); return finish; }");

        Assert.True(finished);
        Assert.Equal(1, await Page.EvaluateAsync<int>("() => window.calls.length"));
        await Expect(Items).ToHaveCountAsync(1);
    }
}
