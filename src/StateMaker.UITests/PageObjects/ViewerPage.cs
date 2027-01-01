using System.Text.Json;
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
    public ILocator LoadBuildButton => ById(UiElementIds.MenuLoadBuild);
    public ILocator BuildButton => ById(UiElementIds.MenuBuild);
    public ILocator FilterButton => ById(UiElementIds.MenuFilter);
    public ILocator SaveAsButton => ById(UiElementIds.MenuSaveAs);
    public ILocator RulesViewButton => ById(UiElementIds.ViewRules);
    public ILocator MachineViewButton => ById(UiElementIds.ViewMachine);
    /// <summary>The build file if there is one, and otherwise the machine file.</summary>
    public ILocator ModelFileName => ById(UiElementIds.ModelFileName);
    public ILocator ActiveFilterName => ById(UiElementIds.ActiveFilterName);
    public ILocator MessageArea => ById(UiElementIds.MessageArea);
    public ILocator GraphPlaceholder => ById(UiElementIds.GraphPlaceholder);
    public ILocator StatusLine => ById(UiElementIds.StatusLine);

    /// <summary>Opens the page and waits until it has drawn what the server has loaded.</summary>
    public async Task GotoAsync()
    {
        await _log.DetailAsync($"Go to {_url}");
        await _page.GotoAsync(_url);
        await WaitForFirstDrawingAsync();
    }

    /// <summary>Refreshes the page, as the browser's own button does, and waits as <see cref="GotoAsync"/> does.</summary>
    public async Task RefreshAsync()
    {
        await _log.DetailAsync("Refresh the page");
        await _page.ReloadAsync();
        await WaitForFirstDrawingAsync();
    }

    private async Task WaitForFirstDrawingAsync()
    {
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
    public Task ChooseModelFileAsync(string path) => ChooseFileAsync(LoadModelButton, "Load Model", path);

    /// <summary>Clicks Load Build and picks a file. Does not wait, as with <see cref="ChooseModelFileAsync"/>.</summary>
    public Task ChooseBuildFileAsync(string path) => ChooseFileAsync(LoadBuildButton, "Load Build", path);

    /// <summary>Clicks Build. Does not wait for the build.</summary>
    public Task ClickBuildAsync() => ClickAsync(BuildButton, "Build");

    /// <summary>
    /// Keeps builds waiting on their way to the server, so that a test can look at the page while
    /// one is running. The returned action lets them go on.
    /// </summary>
    public async Task<Action> HoldBuildsAsync()
    {
        await _log.DetailAsync("Builds will wait until the test lets them go on");
        var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await _page.RouteAsync("**/api/build", async route =>
        {
            await released.Task;
            await route.ContinueAsync();
        });
        return released.SetResult;
    }

    public Task ClickRulesViewAsync() => ClickAsync(RulesViewButton, "Rules");

    public Task ClickMachineViewAsync() => ClickAsync(MachineViewButton, "Machine");

    private async Task ClickAsync(ILocator button, string name)
    {
        await _log.DetailAsync($"Click {name}");
        await button.ClickAsync();
    }

    /// <summary>Clicks Load Model, and leaves the file picker that it opens without an answer.</summary>
    public Task<IFileChooser> OpenModelPickerAsync() => OpenPickerAsync(LoadModelButton, "Load Model");

    /// <summary>Clicks Load Build, as <see cref="OpenModelPickerAsync"/> does for Load Model.</summary>
    public Task<IFileChooser> OpenBuildPickerAsync() => OpenPickerAsync(LoadBuildButton, "Load Build");

    /// <summary>Picks a file in an open file picker. Does not wait for the file to be loaded.</summary>
    public async Task AnswerPickerAsync(IFileChooser picker, string path)
    {
        ArgumentNullException.ThrowIfNull(picker);
        await _log.DetailAsync($"Choose {path}");
        await picker.SetFilesAsync(path);
    }

    private async Task<IFileChooser> OpenPickerAsync(ILocator button, string name)
    {
        await _log.DetailAsync($"Click {name}");
        return await _page.RunAndWaitForFileChooserAsync(() => button.ClickAsync());
    }

    private async Task ChooseFileAsync(ILocator button, string name, string path) =>
        await AnswerPickerAsync(await OpenPickerAsync(button, name), path);

    /// <summary>
    /// Reads everything that the oracles look at. It is one call, so that all of it is from the
    /// same moment. Wait until the page is idle first.
    /// </summary>
    public async Task<PageSnapshot> ReadSnapshotAsync()
    {
        var json = await _page.EvaluateAsync<string>(SnapshotScript, SnapshotIds);
        return JsonSerializer.Deserialize<PageSnapshot>(json, JsonSerializerOptions.Web)!;
    }

    private const string SnapshotScript = """
        (ids) => {
          const find = (id) => document.getElementById(id);
          const isVisible = (id) => find(id).checkVisibility();
          const text = (id) => (isVisible(id) && find(id).textContent.trim()) || null;
          const isActive = (id) => find(id).getAttribute('aria-pressed') === 'true';
          const area = find(ids.graphCanvas).getBoundingClientRect();
          return JSON.stringify({
            drawn: window.stateMakerViewer.getDrawnGraph(),
            graphArea: { x: area.x, y: area.y, width: area.width, height: area.height },
            modelFileName: text(ids.modelFileName),
            filterName: text(ids.activeFilterName),
            message: text(ids.messageArea),
            placeholder: text(ids.graphPlaceholder),
            sizeNote: text(ids.graphSizeNote),
            statusLine: text(ids.statusLine),
            buildButtonText: text(ids.menuBuild),
            canBuild: !find(ids.menuBuild).disabled,
            canFilter: !find(ids.menuFilter).disabled,
            canSave: !find(ids.menuSaveAs).disabled,
            canShowRules: !find(ids.viewRules).disabled,
            canShowMachine: !find(ids.viewMachine).disabled,
            isRulesViewActive: isActive(ids.viewRules),
            isMachineViewActive: isActive(ids.viewMachine),
            detailTitle: isVisible(ids.detailPanel) ? find(ids.detailTitle).textContent : null,
            isBuildPanelOpen: isVisible(ids.buildPanel),
            text: document.body.innerText,
          });
        }
        """;

    private static readonly object SnapshotIds = new
    {
        graphCanvas = UiElementIds.GraphCanvas,
        modelFileName = UiElementIds.ModelFileName,
        activeFilterName = UiElementIds.ActiveFilterName,
        messageArea = UiElementIds.MessageArea,
        graphPlaceholder = UiElementIds.GraphPlaceholder,
        graphSizeNote = UiElementIds.GraphSizeNote,
        statusLine = UiElementIds.StatusLine,
        menuBuild = UiElementIds.MenuBuild,
        menuFilter = UiElementIds.MenuFilter,
        menuSaveAs = UiElementIds.MenuSaveAs,
        viewRules = UiElementIds.ViewRules,
        viewMachine = UiElementIds.ViewMachine,
        detailPanel = UiElementIds.DetailPanel,
        detailTitle = UiElementIds.DetailTitle,
        buildPanel = UiElementIds.BuildPanel,
    };

    /// <summary>Whether a dialog or the Save As menu is open.</summary>
    public async Task<bool> HasOpenDialogAsync()
    {
        foreach (var id in ClosedByEscape)
        {
            if (await ById(id).IsVisibleAsync())
                return true;
        }
        return false;
    }

    /// <summary>Presses Escape, which closes an open dialog or the Save As menu.</summary>
    public async Task PressEscapeAsync()
    {
        await _log.DetailAsync("Press Escape");
        await _page.Keyboard.PressAsync("Escape");
    }

    private static readonly string[] ClosedByEscape =
        [UiElementIds.FilterDialog, UiElementIds.JpgDialog, UiElementIds.JsonDialog, UiElementIds.SaveAsItems];

    private static readonly System.Text.RegularExpressions.Regex NotEmpty = new(@"\S");

    private ILocator ById(string id) => _page.Locator($"#{id}");
}
