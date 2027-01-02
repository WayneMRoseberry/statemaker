using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;
using StateMaker.Viewer;

namespace StateMaker.UITests.PageObjects;

/// <summary>Saving build files and filters: the commands, the marks for unsaved changes, and the
/// question before something that would lose them.</summary>
public sealed class FileSaver
{
    private readonly IPage _page;
    private readonly StepLog _log;

    public FileSaver(IPage page, StepLog log)
    {
        _page = page;
        _log = log;
    }

    public ILocator BuildMark => ById(UiElementIds.BuildUnsavedMark);
    public ILocator FilterMark => ById(UiElementIds.FilterUnsavedMark);
    public ILocator FilterEditsMark => ById(UiElementIds.FilterEditsMark);

    /// <summary>The question whether to save.</summary>
    public ILocator Question => _page.GetByRole(AriaRole.Dialog, new() { Name = "Unsaved changes" });

    public Task ClickSaveBuildFileAsync() => ClickAsync(ById(UiElementIds.BuildSave), "Save Build File");

    public Task ClickSaveFilterAsync() => ClickAsync(ById(UiElementIds.FilterSave), "Save filter");

    /// <summary>Answers the question with Save, Discard or Cancel. Does not wait for anything.</summary>
    public Task AnswerAsync(string answer) =>
        ClickAsync(Question.GetByRole(AriaRole.Button, new() { Name = answer, Exact = true }), answer);

    /// <summary>Does something that saves a file, and returns the name and the content of it.</summary>
    public async Task<(string Name, string Content)> DownloadAsync(Func<Task> action)
    {
        var download = await _page.RunAndWaitForDownloadAsync(action);
        await _log.DetailAsync($"Saved as {download.SuggestedFilename}");
        return (download.SuggestedFilename, await File.ReadAllTextAsync(await download.PathAsync()));
    }

    /// <summary>
    /// From now on, saving opens a stand-in for the system's save dialog, which Playwright cannot
    /// use. The user chooses <paramref name="name"/> in it, or cancels if it is null. As in a real
    /// browser, the page may then not open a file picker without another click. With a
    /// <paramref name="problem"/>, writing the file fails for that reason.
    /// </summary>
    public async Task UseSaveDialogAsync(string? name, string? problem = null)
    {
        await _log.DetailAsync(name is null ? "Save dialogs will be canceled" : $"Save dialogs will choose {name}");
        await _page.EvaluateAsync("""
            ([name, problem]) => {
              window.uiTestSave = { suggestedName: null, content: null };
              window.showSaveFilePicker = async ({ suggestedName }) => {
                window.uiTestSave.suggestedName = suggestedName;
                window.open('about:blank').close(); // Uses up the click.
                if (name === null) throw new DOMException('Canceled by the UI test.', 'AbortError');
                return {
                  name,
                  createWritable: async () => ({
                    write: async (blob) => { if (problem) throw new Error(problem); window.uiTestSave.content = await blob.text(); },
                    close: async () => {},
                  }),
                };
              };
            }
            """, new[] { name, problem });
    }

    /// <summary>The name that the stand-in was given, and what was saved with it.</summary>
    public async Task<(string? SuggestedName, string? Content)> GetSaveDialogResultAsync()
    {
        var result = await _page.EvaluateAsync<string?[]>("() => [window.uiTestSave.suggestedName, window.uiTestSave.content]");
        return (result[0], result[1]);
    }

    private async Task ClickAsync(ILocator button, string name)
    {
        await _log.DetailAsync($"Click {name}");
        await button.ClickAsync();
    }

    private ILocator ById(string id) => _page.Locator($"#{id}");
}
