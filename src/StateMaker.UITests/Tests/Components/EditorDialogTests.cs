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
}
