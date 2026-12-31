using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;
using StateMaker.Viewer;

namespace StateMaker.UITests.PageObjects;

/// <summary>The Filter dialog, and the menu button that opens it.</summary>
public sealed class FilterDialog
{
    private readonly IPage _page;
    private readonly StepLog _log;

    public FilterDialog(IPage page, StepLog log)
    {
        _page = page;
        _log = log;
    }

    public ILocator Dialog => ById(UiElementIds.FilterDialog);
    public ILocator FileName => ById(UiElementIds.FilterFileName);
    public ILocator Message => ById(UiElementIds.FilterMessage);
    public ILocator Rules => ById(UiElementIds.FilterRules).GetByRole(AriaRole.Listitem);
    public ILocator NoRulesText => ById(UiElementIds.FilterNoRules);
    public ILocator ClearButton => ById(UiElementIds.FilterClear);
    public ILocator ApplyButton => ById(UiElementIds.FilterApply);
    public ILocator CancelButton => ById(UiElementIds.FilterCancel);

    /// <summary>"Show only filtered items", which has a sub-option for each of its two modes.</summary>
    public ILocator ShowOnlyOption => Option("Show only filtered items");

    /// <summary>The option of a display mode. For the Show only modes, this is the sub-option.</summary>
    public ILocator ModeOption(ViewMode mode) => Option(mode switch
    {
        ViewMode.ShowAll => "Show all items",
        ViewMode.Emphasize => "Emphasize filtered items",
        ViewMode.Hide => "Hide filtered items",
        ViewMode.ShowOnlyAllPaths => "Show all paths to state",
        ViewMode.ShowOnlyShortestPath => "Show shortest path only",
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
    });

    public Task OpenAsync() => ClickAsync(ById(UiElementIds.MenuFilter), "Filter");

    /// <summary>
    /// Clicks "Choose file…" and picks a file. Does not wait for the file to be loaded, because it
    /// cannot know whether the caller expects the file to be accepted.
    /// </summary>
    public async Task ChooseFileAsync(string path)
    {
        await _log.DetailAsync("Click Choose file");
        var chooser = await _page.RunAndWaitForFileChooserAsync(() => ById(UiElementIds.FilterChoose).ClickAsync());
        await _log.DetailAsync($"Choose {path}");
        await chooser.SetFilesAsync(path);
    }

    public async Task SelectModeAsync(ViewMode mode)
    {
        await _log.DetailAsync($"Select the display mode {mode}");
        // The sub-options can be used only while the option above them is selected.
        if (mode is ViewMode.ShowOnlyAllPaths or ViewMode.ShowOnlyShortestPath)
            await ShowOnlyOption.CheckAsync();
        await ModeOption(mode).CheckAsync();
    }

    public Task ClickApplyAsync() => ClickAsync(ApplyButton, "Apply");

    public Task ClickCancelAsync() => ClickAsync(CancelButton, "Cancel");

    public Task ClickClearAsync() => ClickAsync(ClearButton, "Clear filter");

    private async Task ClickAsync(ILocator button, string name)
    {
        await _log.DetailAsync($"Click {name}");
        await button.ClickAsync();
    }

    private ILocator Option(string name) =>
        ById(UiElementIds.FilterModes).GetByRole(AriaRole.Radio, new() { Name = name });

    private ILocator ById(string id) => _page.Locator($"#{id}");
}
