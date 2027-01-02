using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Tests.Components;

/// <summary>Tests of the question whether to save, discard or cancel.</summary>
public class SaveQuestionTests : ComponentTest
{
    protected override IReadOnlyList<string> Scripts => ["editor-tools", "editor-dialog"];

    private ILocator Dialog => Page.GetByRole(AriaRole.Dialog);

    /// <summary>Asks the question. <paramref name="onSave"/> is the body of the function that saves.</summary>
    private async Task AskAsync(string onSave = "return true;") => await Page.EvaluateAsync($$"""
        () => {
          editors.askToSave({ question: "Save '<b>'?", onSave: async () => { window.calls.push('saving'); {{onSave}} } })
            .then((mayGoOn) => window.calls.push(mayGoOn));
        }
        """);

    private async Task AssertEndsWithAsync(string calls)
    {
        await Expect(Dialog).ToHaveCountAsync(0);
        Assert.Equal(calls, await Page.EvaluateAsync<string>("() => window.calls.join()"));
    }

    [Fact]
    public async Task Question_IsShownAsTextWithItsAnswers()
    {
        await AskAsync();

        await Expect(Page.GetByText("Save '<b>'?")).ToBeVisibleAsync();
        await Expect(Dialog.GetByRole(AriaRole.Button)).ToHaveTextAsync(["Cancel", "Discard", "Save"]);
        await Expect(Button("Cancel")).ToBeFocusedAsync(); // So that Enter by accident loses nothing.
    }

    [Theory]
    [InlineData("Save", "saving,true")]
    [InlineData("Discard", "true")]
    [InlineData("Cancel", "false")]
    public async Task EachAnswer_SaysWhetherToGoOn(string answer, string calls)
    {
        await AskAsync();
        await Button(answer).ClickAsync();
        await AssertEndsWithAsync(calls);
    }

    [Fact]
    public async Task Escape_IsCancel()
    {
        await AskAsync();
        await Page.Keyboard.PressAsync("Escape");
        await AssertEndsWithAsync("false");
    }

    [Fact]
    public async Task CancelledSave_IsCancel()
    {
        await AskAsync("return false;");
        await Button("Save").ClickAsync();
        await AssertEndsWithAsync("saving,false");
    }

    [Theory]
    [InlineData("Save", "saving,saving,true")]
    [InlineData("Discard", "saving,true")]
    [InlineData("Cancel", "saving,false")]
    public async Task FailedSave_ShowsTheReasonAndAsksAgain(string secondAnswer, string calls)
    {
        await AskAsync("if (window.calls.length === 1) throw new Error('The disk is full.'); return true;");
        await Button("Save").ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("The disk is full.");

        await Button(secondAnswer).ClickAsync();

        await AssertEndsWithAsync(calls);
    }

    [Fact]
    public async Task OtherAnswers_DoNothingDuringASave()
    {
        await AskAsync("await new Promise((resolve) => { window.finishSaving = resolve; }); return true;");
        await Button("Save").ClickAsync();
        await Page.WaitForFunctionAsync("() => window.finishSaving");

        await Button("Discard").ClickAsync();
        await Button("Cancel").ClickAsync();
        await Button("Save").ClickAsync();
        await Expect(Dialog).ToBeVisibleAsync();
        await Page.EvaluateAsync("() => window.finishSaving()");

        await AssertEndsWithAsync("saving,true");
    }
}
