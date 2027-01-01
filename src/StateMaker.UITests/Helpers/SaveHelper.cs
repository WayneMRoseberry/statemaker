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
        SaveAsync("Save as Mermaid", new SaveAttempt(SaveFormat.Mermaid), async () =>
        {
            await _menu.OpenAsync();
            return _menu.ClickMermaidAsync;
        });

    public Task<SavedFile> SaveJpgAsync(int scale) =>
        SaveAsync($"Save as JPG at {scale}\u00d7", new SaveAttempt(SaveFormat.Jpg, scale), async () =>
        {
            await _menu.OpenAsync();
            await _menu.ClickJpgAsync();
            await _menu.SelectJpgScaleAsync(scale);
            return _menu.ClickSaveJpgAsync;
        });

    /// <summary>Saves the machine when no filter is active, so that the viewer does not ask what to save.</summary>
    public Task<SavedFile> SaveMachineAsync() =>
        SaveAsync("Save the machine", new SaveAttempt(SaveFormat.Json), async () =>
        {
            await _menu.OpenAsync();
            return _menu.ClickJsonAsync;
        });

    /// <summary>Saves the machine, or a part of it, while a filter is active.</summary>
    public Task<SavedFile> SaveFilteredMachineAsync(JsonScope scope) =>
        SaveAsync(scope == JsonScope.Full ? "Save the full machine" : "Save the visible states",
            new SaveAttempt(SaveFormat.Json, scope: scope), async () =>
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

    // The parts of these tasks, for tests that mix them.

    public Task OpenMenuAsync() => DoInMenuAsync("Open Save As", _menu.OpenAsync);

    public Task OpenJpgDialogAsync() => DoInMenuAsync("Choose JPG", _menu.ClickJpgAsync);

    /// <summary>Only for when a filter is active. Otherwise the viewer saves at once.</summary>
    public Task OpenJsonDialogAsync() => DoInMenuAsync("Choose State Machine (JSON)", _menu.ClickJsonAsync);

    public Task SelectScaleAsync(int scale) =>
        DoInMenuAsync($"Select the scale {scale}\u00d7", () => _menu.SelectJpgScaleAsync(scale));

    public Task SelectScopeAsync(JsonScope scope) =>
        DoInMenuAsync(scope == JsonScope.Full ? "Select the full machine" : "Select the visible states", () => _menu.SelectJsonScopeAsync(scope));

    /// <summary>Chooses Save for a JPG that the viewer must refuse. The dialog stays open.</summary>
    public Task SaveTooLargeJpgAsync() => DoInMenuAsync("Choose Save for a JPG that is too large", _menu.ClickSaveJpgAsync);

    public Task CloseJpgDialogAsync() => DoInMenuAsync("Close the JPG dialog", _menu.ClickCancelJpgAsync);

    /// <summary>Makes the last click of a save, in the open menu or in the dialog that it opened.</summary>
    public Task<SavedFile> SaveInMenuAsync(SaveAttempt attempt, bool hasDialog)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        return SaveAsync($"Save the {attempt.Format} file", attempt, () => Task.FromResult(GetLastClick(attempt, hasDialog)));
    }

    /// <summary>Makes the same click, and cancels the save dialog. Closes the viewer's own dialog too.</summary>
    public Task CancelInMenuAsync(SaveAttempt attempt, bool hasDialog)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        return DoInMenuAsync($"Start to save the {attempt.Format} file, and cancel", async () =>
        {
            await _menu.CancelNextSaveDialogAsync();
            await GetLastClick(attempt, hasDialog)();
            await _graph.WaitUntilIdleAsync();
            await _log.DetailAsync($"The dialog suggested {await _menu.GetCanceledNameAsync() ?? "nothing, because it did not open"}");
            if (hasDialog)
                await (attempt.Format == SaveFormat.Jpg ? _menu.ClickCancelJpgAsync() : _menu.ClickCancelJsonAsync());
        });
    }

    private Func<Task> GetLastClick(SaveAttempt attempt, bool hasDialog) => attempt.Format switch
    {
        SaveFormat.Mermaid => _menu.ClickMermaidAsync,
        SaveFormat.Jpg => _menu.ClickSaveJpgAsync,
        _ => hasDialog ? _menu.ClickSaveJsonAsync : _menu.ClickJsonAsync,
    };

    private Task DoInMenuAsync(string purpose, Func<Task> body) =>
        _steps.DoAsync(purpose, UserAction.SaveMenu, async () =>
        {
            await body();
            await _graph.WaitUntilIdleAsync();
        });

    private async Task<string?> CancelAsync(string purpose, Func<Task> chooseFormatAsync)
    {
        string? suggestedName = null;
        await _steps.DoAsync(purpose, UserAction.SaveMenu, async () =>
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
    private async Task<SavedFile> SaveAsync(string purpose, SaveAttempt attempt, Func<Task<Func<Task>>> prepareAsync)
    {
        SavedFile? saved = null;
        await _steps.DoAsync(purpose, UserAction.Save(attempt), async () =>
        {
            var save = await prepareAsync();
            var download = await _menu.WaitForDownloadAsync(save);
            var path = _files.NewSavePath(download.SuggestedFilename);
            await download.SaveAsAsync(path);
            await _graph.WaitUntilIdleAsync();
            await _log.DetailAsync($"Saved as {download.SuggestedFilename}");
            saved = new SavedFile(download.SuggestedFilename, path);
            attempt.File = saved;
        });
        return saved!;
    }
}
