using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Tests.Components;

public class NewVariableTests : ComponentTest
{
    private const string Note = "States before this rule runs will not have this variable."
        + " A filter that uses it will not work on those states.";

    protected override IReadOnlyList<string> Scripts => ["editor-tools", "value-editor", "variable-list", "new-variable"];

    /// <summary>The form with a server that refuses "bad" and warns about "Step".</summary>
    private Task MountFormAsync(string more = "") => MountAsync($$"""
        editors.newVariable({
          check: async (variable) => {
            window.calls.push(['check', variable]);
            if (variable.name === 'bad') return { errors: [{ message: 'Bad name.', input: 'name' }] };
            if (variable.value && variable.value.content === 'x') return { errors: [{ message: 'Bad value.', input: 'value' }] };
            return { warnings: variable.name === 'Step' ? [{ message: 'There is also step.', input: 'name' }] : [] };
          },
          onDone: (variable) => window.calls.push(['done', variable]),
          onCancel: () => window.calls.push(['cancel']){{more}}
        })
        """);

    private async Task AssertLastCallAsync(string expected) =>
        Assert.Equal(expected, await Page.EvaluateAsync<string>("() => JSON.stringify(window.calls.at(-1) ?? null)"));

    [Fact]
    public async Task GoodVariable_IsReturned()
    {
        await MountFormAsync();

        await Label("Name").FillAsync("my var");
        await Label("Type").SelectOptionAsync("Number");
        await Label("Value").FillAsync("5.0");
        await Button("Add variable").ClickAsync();

        await AssertLastCallAsync("""["done",{"name":"my var","value":{"kind":"Number","content":"5.0"}}]""");
        await Expect(Label("No starting value")).ToHaveCountAsync(0);
    }

    [Theory]
    [InlineData("bad", "1", "Bad name.", "Name")]
    [InlineData("good", "x", "Bad value.", "Value")]
    public async Task RefusedVariable_ShowsWhyAtItsInput(string name, string value, string message, string input)
    {
        await MountFormAsync();

        await Label("Name").FillAsync(name);
        await Label("Value").FillAsync(value);
        await Button("Add variable").ClickAsync();

        await Expect(Label(input)).ToHaveAccessibleDescriptionAsync(new System.Text.RegularExpressions.Regex(message));
        await Expect(Label(input)).ToBeFocusedAsync();
        Assert.Equal(1, await Page.EvaluateAsync<int>("() => window.calls.length"));
    }

    [Fact]
    public async Task Warning_IsShownBeforeTheVariableIsAdded()
    {
        await MountFormAsync();
        await Label("Name").FillAsync("Step");
        await Button("Add variable").ClickAsync();

        await Expect(Page.GetByText("There is also step.")).ToBeVisibleAsync();
        await AssertLastCallAsync("""["check",{"name":"Step","value":{"kind":"Text","content":""}}]""");

        // Another name has to be checked again.
        await Label("Name").FillAsync("Other");
        await Expect(Page.GetByText("There is also step.")).ToBeHiddenAsync();
        await Label("Name").FillAsync("Step");
        await Button("Add variable").ClickAsync();
        await Button("Add anyway").ClickAsync();

        await AssertLastCallAsync("""["done",{"name":"Step","value":{"kind":"Text","content":""}}]""");
    }

    [Fact]
    public async Task NoStartingValue_IsOffAtFirstAndHasItsNote()
    {
        await MountFormAsync(", allowNoStartingValue: true, name: 'late', kind: 'Number'");

        await Expect(Label("No starting value")).Not.ToBeCheckedAsync();
        await Expect(Label("Type")).ToHaveValueAsync("Number");
        await Expect(Page.GetByText(Note)).ToBeVisibleAsync();

        await Label("No starting value").CheckAsync();
        await Expect(Label("Value")).ToBeHiddenAsync();
        await Button("Add variable").ClickAsync();

        await AssertLastCallAsync("""["done",{"name":"late","value":null}]""");
    }

    [Fact]
    public async Task NameOfAVariableAddedBefore_IsRefusedWithoutTheServer()
    {
        await MountFormAsync(", store: (() => { const s = editors.tools.variableStore([]); s.add({ name: 'a', value: null }); return s; })()");

        await Label("Name").FillAsync("a");
        await Button("Add variable").ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Alert).Filter(new() { Visible = true })).ToContainTextAsync("already a variable named 'a'");
        await AssertLastCallAsync("null");
    }

    [Fact]
    public async Task ServerThatDoesNotAnswer_IsReported()
    {
        await MountAsync("editors.newVariable({ check: async () => { throw new Error('No connection.'); }, onDone: () => window.calls.push('done') })");

        await Button("Add variable").ClickAsync();

        await Expect(Page.GetByText("No connection.")).ToBeVisibleAsync();
        await AssertLastCallAsync("null");
    }

    [Theory]
    [InlineData("Label")]
    [InlineData("Cancel")]
    public async Task SlowAnswer_IsIgnoredAfterAnEditOrCancel(string action)
    {
        await MountAsync("""
            editors.newVariable({
              check: () => new Promise((resolve) => { window.answer = () => resolve({ warnings: [] }); }),
              onDone: () => window.calls.push('done'), onCancel: () => {} })
            """);
        await Label("Name").FillAsync("a");
        await Button("Add variable").ClickAsync();

        if (action == "Cancel")
            await Button("Cancel").ClickAsync();
        else
            await Label("Name").FillAsync("ab");
        await Page.EvaluateAsync("async () => { window.answer(); await new Promise((resolve) => setTimeout(resolve, 20)); }");

        await AssertLastCallAsync("null");
    }

    [Fact]
    public async Task Escape_DoesNotCloseTheDialogAroundTheForm()
    {
        await MountFormAsync();
        await Page.EvaluateAsync("""
            () => { const dialog = document.createElement('dialog'); dialog.append(component.element);
              document.body.append(dialog); dialog.showModal(); component.focus(); }
            """);

        await Page.Keyboard.PressAsync("Escape");

        await AssertLastCallAsync("""["cancel"]""");
        await Expect(Page.Locator("dialog")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Keyboard_EnterAddsAndEscapeCancels()
    {
        await MountFormAsync();
        await Page.EvaluateAsync("() => component.focus()");

        await Page.Keyboard.TypeAsync("a");
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Button("Add variable")).ToBeEnabledAsync();
        await AssertLastCallAsync("""["done",{"name":"a","value":{"kind":"Text","content":""}}]""");

        await Page.Keyboard.PressAsync("Escape");
        await AssertLastCallAsync("""["cancel"]""");
        await AssertEveryInputHasALabelAsync();
    }
}
