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

    public SaveHelper(SaveMenu menu, GraphArea graph, TestFiles files, StepLog log)
    {
        _menu = menu;
        _graph = graph;
        _files = files;
        _log = log;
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

    // The preparation returns the click that saves, because the download can start right after it.
    private async Task<SavedFile> SaveAsync(string purpose, Func<Task<Func<Task>>> prepareAsync)
    {
        SavedFile? saved = null;
        await _log.StepAsync(purpose, async () =>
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
