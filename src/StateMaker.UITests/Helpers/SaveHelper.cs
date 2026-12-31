using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;

namespace StateMaker.UITests.Helpers;

/// <summary>
/// Saves files as a user does. Files are downloaded, as in browsers without a save dialog, and
/// kept in the folder of the test's files.
/// </summary>
public sealed class SaveHelper
{
    private readonly SaveMenu _menu;
    private readonly GraphArea _graph;
    private readonly TestFiles _files;
    private readonly StepLog _log;
    private readonly UserSteps _steps;

    public SaveHelper(SaveMenu menu, GraphArea graph, TestFiles files, StepLog log, UserSteps steps)
    {
        _menu = menu;
        _graph = graph;
        _files = files;
        _log = log;
        _steps = steps;
    }

    public Task<SavedFile> SaveMermaidAsync() =>
        SaveAsync("Save as Mermaid", async () =>
        {
            await _menu.OpenAsync();
            return _menu.ClickMermaidAsync;
        });

    public Task<SavedFile> SaveJpgAsync(int scale) =>
        SaveAsync($"Save as JPG at {scale}\u00d7", async () =>
        {
            await _menu.OpenAsync();
            await _menu.ClickJpgAsync();
            await _menu.SelectJpgScaleAsync(scale);
            return _menu.ClickSaveJpgAsync;
        });

    /// <summary>Saves the machine when no filter is active, so that the viewer does not ask what to save.</summary>
    public Task<SavedFile> SaveMachineAsync() =>
        SaveAsync("Save the machine", async () =>
        {
            await _menu.OpenAsync();
            return _menu.ClickJsonAsync;
        });

    /// <summary>Saves the machine, or a part of it, while a filter is active.</summary>
    public Task<SavedFile> SaveFilteredMachineAsync(JsonScope scope) =>
        SaveAsync(scope == JsonScope.Full ? "Save the full machine" : "Save the visible states", async () =>
        {
            await _menu.OpenAsync();
            await _menu.ClickJsonAsync();
            await _menu.SelectJsonScopeAsync(scope);
            return _menu.ClickSaveJsonAsync;
        });

    /// <summary>
    /// Starts to save as Mermaid, and cancels the save dialog. Returns the name that the dialog
    /// suggested, or null if it did not open, as do the other methods that cancel.
    /// </summary>
    public Task<string?> CancelMermaidAsync() =>
        CancelAsync("Start to save as Mermaid, and cancel", _menu.ClickMermaidAsync);

    public Task<string?> CancelJpgAsync() =>
        CancelAsync("Start to save as JPG, and cancel", async () =>
        {
            await _menu.ClickJpgAsync();
            await _menu.ClickSaveJpgAsync();
            await _graph.WaitUntilIdleAsync();
            // The viewer's own dialog stays open, so that the user can choose again.
            await _menu.ClickCancelJpgAsync();
        });

    /// <summary>Only for when no filter is active.</summary>
    public Task<string?> CancelMachineAsync() =>
        CancelAsync("Start to save the machine, and cancel", _menu.ClickJsonAsync);

    private async Task<string?> CancelAsync(string purpose, Func<Task> chooseFormatAsync)
    {
        string? suggestedName = null;
        await _steps.DoAsync(purpose, UserAction.Other, async () =>
        {
            await _menu.CancelNextSaveDialogAsync();
            await _menu.OpenAsync();
            await chooseFormatAsync();
            await _graph.WaitUntilIdleAsync();
            suggestedName = await _menu.GetCanceledNameAsync();
        });
        return suggestedName;
    }

    // The preparation returns the click that saves, because the download can start right after it.
    private async Task<SavedFile> SaveAsync(string purpose, Func<Task<Func<Task>>> prepareAsync)
    {
        SavedFile? saved = null;
        await _steps.DoAsync(purpose, UserAction.Other, async () =>
        {
            var save = await prepareAsync();
            var download = await _menu.WaitForDownloadAsync(save);
            var path = _files.NewSavePath(download.SuggestedFilename);
            await download.SaveAsAsync(path);
            await _graph.WaitUntilIdleAsync();
            await _log.DetailAsync($"Saved as {download.SuggestedFilename}");
            saved = new SavedFile(download.SuggestedFilename, path);
        });
        return saved!;
    }
}
