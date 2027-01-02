using System.Text.Json;
using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Tests.Components;

public class ValueEditorTests : ComponentTest
{
    protected override IReadOnlyList<string> Scripts => ["editor-tools", "value-editor", "variable-list", "new-variable"];

    private Task MountValueAsync(string kind, string content, string more = "") => MountAsync(
        $"editors.valueEditor({{ value: {{ kind: '{kind}', content: {JsonSerializer.Serialize(content)} }}, onChange: changed{more} }})");

    private Task AssertValueAsync(string kind, string content) => AssertReadsAsync(
        $$"""{"value":{"kind":"{{kind}}","content":{{JsonSerializer.Serialize(content)}}},"variable":null,"otherJson":null}""");

    [Theory]
    [InlineData("Text", "alerts")]
    [InlineData("Text", "")]
    [InlineData("Text", " a ")]
    [InlineData("Text", "one\ntwo\n")]
    [InlineData("Text", "one\r\ntwo")]
    [InlineData("Text", "a\rb")]
    [InlineData("Text", "it's \"here\" \\ <b>é</b>")]
    [InlineData("Number", "5.0")]
    [InlineData("TrueFalse", "false")]
    public async Task LoadedValue_IsReadUnchanged(string kind, string content)
    {
        await MountValueAsync(kind, content);

        await AssertValueAsync(kind, content);
        await Expect(Label("Type")).ToHaveValueAsync(kind);
    }

    [Fact]
    public async Task Text_IsReadExactlyAsTyped()
    {
        await MountValueAsync("Text", "");

        await Label("Value").PressSequentiallyAsync(" it's \"x\" \\ é ");
        await Label("Value").PressAsync("Enter");
        await Label("Value").PressSequentiallyAsync("two");

        await AssertValueAsync("Text", " it's \"x\" \\ é \ntwo");
        Assert.True(await Page.EvaluateAsync<int>("() => window.changes") > 0);
    }

    [Fact]
    public async Task EditedText_KeepsItsKindOfLineBreak()
    {
        await MountValueAsync("Text", "one\r\ntwo");

        await Label("Value").PressAsync("Control+End");
        await Label("Value").PressSequentiallyAsync("!");

        await AssertValueAsync("Text", "one\r\ntwo!");
    }

    [Theory]
    [InlineData("", "Empty text")]
    [InlineData(" a", "Space or line break at the start")]
    [InlineData("a ", "Space or line break at the end")]
    [InlineData("a\n", "Space or line break at the end")]
    [InlineData(" a ", "Space or line break at the start and at the end")]
    [InlineData("   ", "Only spaces or line breaks")]
    public async Task Text_ThatIsHardToSee_IsPointedOut(string content, string hint)
    {
        await MountValueAsync("Text", content);

        await Expect(Page.GetByText(hint, new() { Exact = true })).ToBeVisibleAsync();

        await Label("Value").FillAsync("a");
        await Expect(Page.GetByText(hint, new() { Exact = true })).ToBeHiddenAsync();
    }

    [Fact]
    public async Task ChangingTheType_KeepsWhatWasTyped()
    {
        await MountValueAsync("Text", "5");

        await Label("Type").SelectOptionAsync("Number");
        await AssertValueAsync("Number", "5");

        await Label("Type").SelectOptionAsync("TrueFalse");
        await AssertValueAsync("TrueFalse", "true");
        await Label("Value").SelectOptionAsync("false");
        await AssertValueAsync("TrueFalse", "false");

        await Label("Type").SelectOptionAsync("Text");
        await AssertValueAsync("Text", "5");
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[1,2.0]")]
    [InlineData("{\"a\":\"<b>\"}")]
    public async Task OtherValue_IsReadOnlyUntilItIsReplaced(string json)
    {
        await MountAsync($"editors.valueEditor({{ value: null, otherJson: {JsonSerializer.Serialize(json)}, onChange: changed }})");

        await Expect(Page.GetByText(json, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Label("Type")).ToHaveCountAsync(0);
        await AssertReadsAsync($$"""{"value":null,"variable":null,"otherJson":{{JsonSerializer.Serialize(json)}}}""");

        await Button("Replace value").ClickAsync();
        await Expect(Label("Type")).ToBeFocusedAsync();
        await Label("Value").FillAsync("new");
        await AssertValueAsync("Text", "new");
    }

    [Fact]
    public async Task Kinds_CanBeLimited()
    {
        await MountValueAsync("Number", "1", ", kinds: ['Number']");

        await Expect(Label("Type").Locator("option")).ToHaveTextAsync(["Number"]);
    }

    [Fact]
    public async Task AnotherVariable_CanBeTheValue()
    {
        await MountValueAsync("Number", "1", ", store: editors.tools.variableStore([{ name: 'limit', kind: 'Number' }])");

        await Expect(Label("Type").Locator("option")).ToHaveTextAsync(["Text", "Number", "True/False", "Variable"]);
        await Label("Type").SelectOptionAsync("Variable");
        await AssertReadsAsync("""{"value":null,"variable":null,"otherJson":null}""");
        await Label("Value").SelectOptionAsync("limit");
        await AssertReadsAsync("""{"value":null,"variable":"limit","otherJson":null}""");
    }

    [Fact]
    public async Task SetKind_ChangesTheTypeButNotAVariable()
    {
        const string store = ", store: editors.tools.variableStore([{ name: 'limit' }])";
        await MountValueAsync("Text", "5", store);
        await Page.EvaluateAsync("() => component.setKind('Number')");
        await AssertValueAsync("Number", "5");

        await Page.EvaluateAsync("() => component.setKind(null)");
        await AssertValueAsync("Number", "5");

        await Label("Type").SelectOptionAsync("Variable");
        await Page.EvaluateAsync("() => component.setKind('Text')");
        await Expect(Label("Type")).ToHaveValueAsync("Variable");
    }

    [Fact]
    public async Task Errors_AreShownAtTheValueUntilItChanges()
    {
        await MountValueAsync("Number", "x");

        await ShowErrorsAsync("[{ message: 'Not <a> number.', input: null }]");
        await Expect(Page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Not <a> number.");
        await Expect(Label("Value")).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(Label("Value")).ToHaveAccessibleDescriptionAsync("Not <a> number.");

        await Label("Value").FillAsync("1");
        await Expect(Page.GetByRole(AriaRole.Alert)).ToBeHiddenAsync();
        await Expect(Label("Value")).Not.ToHaveAttributeAsync("aria-invalid", "true");
    }

    [Fact]
    public async Task Keyboard_ReachesTypeAndValue()
    {
        await MountValueAsync("Text", "");

        await Page.Keyboard.PressAsync("Tab");
        await Expect(Label("Type")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("t"); // The next type that starts with T.
        await Expect(Label("Type")).ToHaveValueAsync("TrueFalse");
        await Page.Keyboard.PressAsync("Tab");
        await Expect(Label("Value")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("f");

        await AssertValueAsync("TrueFalse", "false");
        await AssertEveryInputHasALabelAsync();
    }
}
