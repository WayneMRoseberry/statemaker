using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;
using StateMaker.Viewer;

namespace StateMaker.UITests.PageObjects;

/// <summary>Which part of the machine a JSON file gets.</summary>
public enum JsonScope
{
    Full,
    Visible,
}

/// <summary>The Save As menu and the dialogs that it opens for JPG and JSON files.</summary>
public sealed class SaveMenu
{
    // Drawing a large JPG can take this long.
    private const float DownloadTimeoutMs = 60_000;

    private readonly IPage _page;
    private readonly StepLog _log;

    public SaveMenu(IPage page, StepLog log)
    {
        _page = page;
        _log = log;
    }

    public ILocator Items => ById(UiElementIds.SaveAsItems);
    public ILocator MermaidItem => ById(UiElementIds.SaveMermaid);
    public ILocator JpgItem => ById(UiElementIds.SaveJpg);
    public ILocator JsonItem => ById(UiElementIds.SaveJson);

    public ILocator JpgDialog => ById(UiElementIds.JpgDialog);
    public ILocator JpgMessage => ById(UiElementIds.JpgMessage);
    public ILocator JpgSaveButton => ById(UiElementIds.JpgSave);

    public ILocator JsonDialog => ById(UiElementIds.JsonDialog);
    public ILocator JsonMessage => ById(UiElementIds.JsonMessage);
    public ILocator JsonSaveButton => ById(UiElementIds.JsonSave);

    public ILocator JpgScaleOption(int scale) =>
        ById(UiElementIds.JpgScale).GetByRole(AriaRole.Radio, new() { Name = $"{scale}\u00d7" });

    public ILocator JsonScopeOption(JsonScope scope) =>
        ById(UiElementIds.JsonScope).GetByRole(AriaRole.Radio,
            new() { Name = scope == JsonScope.Full ? "Full Machine" : "Visible states only" });

    public Task OpenAsync() => ClickAsync(ById(UiElementIds.MenuSaveAs), "Save As");

    public Task ClickMermaidAsync() => ClickAsync(MermaidItem, "Mermaid");

    /// <summary>Opens the JPG dialog.</summary>
    public Task ClickJpgAsync() => ClickAsync(JpgItem, "JPG");

    /// <summary>Opens the JSON dialog if a filter is active, and otherwise saves at once.</summary>
    public Task ClickJsonAsync() => ClickAsync(JsonItem, "State Machine (JSON)");

    public async Task SelectJpgScaleAsync(int scale)
    {
        await _log.DetailAsync($"Select the scale {scale}\u00d7");
        await JpgScaleOption(scale).CheckAsync();
    }

    public async Task SelectJsonScopeAsync(JsonScope scope)
    {
        await _log.DetailAsync($"Select the scope {scope}");
        await JsonScopeOption(scope).CheckAsync();
    }

    public Task ClickSaveJpgAsync() => ClickAsync(JpgSaveButton, "Save in the JPG dialog");

    public Task ClickCancelJpgAsync() => ClickAsync(ById(UiElementIds.JpgCancel), "Cancel in the JPG dialog");

    public Task ClickSaveJsonAsync() => ClickAsync(JsonSaveButton, "Save in the JSON dialog");

    public Task ClickCancelJsonAsync() => ClickAsync(ById(UiElementIds.JsonCancel), "Cancel in the JSON dialog");

    /// <summary>
    /// Does an action that saves a file, and returns the download. Throws
    /// <see cref="TimeoutException"/> if the page does not save one.
    /// </summary>
    public async Task<IDownload> WaitForDownloadAsync(Func<Task> action)
    {
        try
        {
            return await _page.RunAndWaitForDownloadAsync(action, new() { Timeout = DownloadTimeoutMs });
        }
        catch (TimeoutException ex)
        {
            throw new TimeoutException("The page did not save a file.", ex);
        }
    }

    /// <summary>
    /// Makes the next save open a save dialog that the user cancels. Playwright cannot use the
    /// system's dialog, so this is a stand-in. Later saves are downloads again.
    /// </summary>
    public async Task CancelNextSaveDialogAsync()
    {
        await _log.DetailAsync("The next save dialog will be canceled");
        await _page.EvaluateAsync("""
            () => {
              window.uiTestCanceledName = null;
              window.showSaveFilePicker = async (options) => {
                delete window.showSaveFilePicker;
                window.uiTestCanceledName = options.suggestedName;
                throw new DOMException('Canceled by the UI test.', 'AbortError');
              };
            }
            """);
    }

    /// <summary>
    /// The name that the canceled save dialog suggested, or null if the page has not opened it.
    /// </summary>
    public Task<string?> GetCanceledNameAsync() =>
        _page.EvaluateAsync<string?>("() => window.uiTestCanceledName ?? null");

    private async Task ClickAsync(ILocator button, string name)
    {
        await _log.DetailAsync($"Click {name}");
        await button.ClickAsync();
    }

    private ILocator ById(string id) => _page.Locator($"#{id}");
}
