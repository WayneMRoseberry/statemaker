using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Tests.Components;

public class EditorDialogTests : ComponentTest
{
    protected override IReadOnlyList<string> Scripts => ["editor-tools", "editor-dialog"];

    private ILocator Dialog => Page.GetByRole(AriaRole.Dialog);

    private async Task ConfirmAsync(string result) => await Page.EvaluateAsync($$"""
        () => { editors.confirm({ title: 'Delete rule', question: "Delete the rule '<b>'?", okText: 'Delete',
          onConfirm: async () => { window.calls.push('confirmed'); return {{result}}; }, onClosed: () => window.calls.push('closed') }); }
        """);

    private Task<string> CallsAsync() => Page.EvaluateAsync<string>("() => window.calls.join()");

    [Fact]
    public async Task Confirm_AsksTheQuestionFirst()
    {
        await ConfirmAsync("{}");
        await Expect(Page.GetByText("Delete the rule '<b>'?")).ToBeVisibleAsync();

        // So that Enter by accident deletes nothing.
        await Expect(Button("Cancel")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Enter");

        await Expect(Dialog).ToHaveCountAsync(0);
        Assert.Equal("closed", await CallsAsync());
    }

    [Fact]
    public async Task Confirm_DoesItAndCloses()
    {
        await ConfirmAsync("{}");
        await Button("Delete").ClickAsync();

        await Expect(Dialog).ToHaveCountAsync(0);
        Assert.Equal("confirmed,closed", await CallsAsync());
    }

    [Fact]
    public async Task Confirm_StaysOpenWithTheReasonIfRefused()
    {
        await ConfirmAsync("{ errors: [{ message: 'The rule is needed.', input: null }] }");
        await Button("Delete").ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("The rule is needed.");
        await Expect(Dialog).ToBeVisibleAsync();
    }

    private Task OpenWithFinishAsync(string finish) => MountlessAsync($$"""
        () => { editors.openDialog({ title: 'Look', cancelText: 'Close', onClosed: () => window.calls.push('closed'),
          createContent: () => ({ element: document.createElement('input'), showErrors() {}, finish: {{finish}},
            discardForm: () => window.calls.push('discard') === 1 }) }); }
        """);

    private async Task MountlessAsync(string script) => await Page.EvaluateAsync(script);

    [Theory]
    [InlineData("async () => true", 0)]
    [InlineData("async () => false", 1)]
    public async Task Close_FinishesTheContentFirst(string finish, int openDialogs)
    {
        await OpenWithFinishAsync(finish);

        await Button("Close").ClickAsync();
        await Page.WaitForTimeoutAsync(50);

        await Expect(Dialog).ToHaveCountAsync(openDialogs);
    }

    [Fact]
    public async Task Escape_DiscardsAnOpenFormBeforeItCloses()
    {
        await OpenWithFinishAsync("async () => false");

        await Page.Keyboard.PressAsync("Escape");
        await Expect(Dialog).ToBeVisibleAsync();
        await Page.Keyboard.PressAsync("Escape");
        await Expect(Dialog).ToHaveCountAsync(0);

        Assert.Equal("discard,discard,closed", await CallsAsync());
    }

    [Fact]
    public async Task DialogWithoutOk_HasOnlyClose()
    {
        await Page.EvaluateAsync("""
            () => { editors.openDialog({ title: 'Look', cancelText: 'Close',
              createContent: () => ({ element: document.createElement('input'), showErrors() {}, focus() { this.element.focus(); } }) }); }
            """);

        await Expect(Dialog.GetByRole(AriaRole.Button)).ToHaveTextAsync(["Close"]);
        await Button("Close").ClickAsync();
        await Expect(Dialog).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Close_ChosenTwice_FinishesOnce()
    {
        await OpenWithFinishAsync("() => { window.calls.push('finish'); return new Promise((resolve) => { window.answer = resolve; }); }");

        await Button("Close").ClickAsync();
        await Button("Close").ClickAsync();
        await Page.EvaluateAsync("() => window.answer(true)");

        await Expect(Dialog).ToHaveCountAsync(0);
        Assert.Equal("finish,closed", await CallsAsync());
    }

    [Fact]
    public async Task ChangeDuringASave_DoesNotStopIt()
    {
        await MountlessAsync("""
            () => { editors.openDialog({ title: 'Edit', onClosed: () => window.calls.push('closed'),
              createContent: (onChange) => { window.change = onChange; return { element: document.createElement('input'), showErrors() {} }; },
              save: () => { window.calls.push('save'); return new Promise((resolve) => { window.answer = resolve; }); } }); }
            """);
        await Button("OK").ClickAsync();
        await Page.WaitForFunctionAsync("() => window.calls.length === 1");

        await Page.EvaluateAsync("() => window.change()");
        await Button("OK").ClickAsync();
        await Button("Cancel").ClickAsync();
        await Expect(Dialog).ToBeVisibleAsync();
        await Page.EvaluateAsync("() => window.answer({})");

        await Expect(Dialog).ToHaveCountAsync(0);
        Assert.Equal("save,closed", await CallsAsync());
    }
}
