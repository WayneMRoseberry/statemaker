using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;
using StateMaker.Viewer;

namespace StateMaker.UITests.PageObjects;

/// <summary>
/// The viewer's main page. Offers its elements, for tests to check, and single actions on its
/// controls. Contains no assertions and does not know why an action is done.
/// Elements are found only through <see cref="UiElementIds"/>.
/// </summary>
public sealed class ViewerPage
{
    private readonly IPage _page;
    private readonly string _url;
    private readonly StepLog _log;

    public ViewerPage(IPage page, string url, StepLog log)
    {
        _page = page;
        _url = url;
        _log = log;
    }

    public ILocator LoadModelButton => ById(UiElementIds.MenuLoadModel);
    public ILocator FilterButton => ById(UiElementIds.MenuFilter);
    public ILocator SaveAsButton => ById(UiElementIds.MenuSaveAs);
    public ILocator MachineViewButton => ById(UiElementIds.ViewMachine);
    public ILocator ModelFileName => ById(UiElementIds.ModelFileName);
    public ILocator MessageArea => ById(UiElementIds.MessageArea);
    public ILocator GraphPlaceholder => ById(UiElementIds.GraphPlaceholder);
    public ILocator StatusLine => ById(UiElementIds.StatusLine);

    /// <summary>Opens the page and waits until it has drawn what the server has loaded.</summary>
    public async Task GotoAsync()
    {
        await _log.DetailAsync($"Go to {_url}");
        await _page.GotoAsync(_url);
        // The page asks the server for the graph after it has loaded. An action before the
        // answer is drawn could be overwritten by it. Once drawn, the page shows either the
        // placeholder (nothing to draw) or the status line.
        await GraphPlaceholder.Or(StatusLine).Filter(new() { HasTextRegex = NotEmpty, Visible = true })
            .First.WaitForAsync();
    }

    /// <summary>
    /// Clicks Load Model and picks a file. Does not wait for the file to be loaded, because it
    /// cannot know whether the caller expects the file to be accepted.
    /// </summary>
    public async Task ChooseModelFileAsync(string path)
    {
        await _log.DetailAsync("Click Load Model");
        var chooser = await _page.RunAndWaitForFileChooserAsync(() => LoadModelButton.ClickAsync());
        await _log.DetailAsync($"Choose {path}");
        await chooser.SetFilesAsync(path);
    }

    private static readonly System.Text.RegularExpressions.Regex NotEmpty = new(@"\S");

    private ILocator ById(string id) => _page.Locator($"#{id}");
}
