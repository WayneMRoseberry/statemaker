using System.Diagnostics.CodeAnalysis;
using StateMaker.UITests.Helpers;
using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;
using Xunit.Abstractions;

namespace StateMaker.UITests.Tests.RichStories;

/// <summary>
/// Base class of the rich UI suite. Gives each test page objects and helpers for every part of
/// the page, files of its own, and a record of what the viewer and the browser reported.
/// Mark tests with <see cref="RichFactAttribute"/> or <see cref="RichTheoryAttribute"/>, so that
/// they run only when the suite is asked for.
/// </summary>
[Trait("Suite", "RichStories")]
[SuppressMessage("Design", "CA1001", Justification = "xUnit calls DisposeAsync, which disposes the fields.")]
public abstract class RichUITest : ViewerUITest
{
    private readonly LogCollector _viewerLogs = new();
    private TestFiles? _files;
    private BrowserMonitor? _browser;
    private DetailPanel? _detailPanel;
    private BuildPanel? _buildPanel;
    private FilterDialog? _filterDialog;
    private SaveMenu? _saveMenu;
    private GraphHelper? _graph;
    private FilterHelper? _filter;
    private SaveHelper? _save;
    private SavedFiles? _savedFiles;
    private RichSuiteSettings? _settings;

    protected RichUITest(ITestOutputHelper output) : base(output)
    {
    }

    protected RichSuiteSettings Settings => _settings ?? throw NotStarted();

    protected override LogCollector ViewerLogs => _viewerLogs;

    /// <summary>What the browser reported about the viewer's page.</summary>
    protected BrowserMonitor BrowserMonitor => _browser ?? throw NotStarted();

    protected TestFiles Files => _files ?? throw NotStarted();

    protected DetailPanel DetailPanel => _detailPanel ?? throw NotStarted();
    protected BuildPanel BuildPanel => _buildPanel ?? throw NotStarted();
    protected FilterDialog FilterDialog => _filterDialog ?? throw NotStarted();
    protected SaveMenu SaveMenu => _saveMenu ?? throw NotStarted();

    /// <summary>What a user does with the drawing.</summary>
    protected GraphHelper Graph => _graph ?? throw NotStarted();

    /// <summary>What a user does with filters.</summary>
    protected FilterHelper Filter => _filter ?? throw NotStarted();

    /// <summary>Saves files.</summary>
    protected SaveHelper Save => _save ?? throw NotStarted();

    /// <summary>Reads files that were saved.</summary>
    protected SavedFiles SavedFiles => _savedFiles ?? throw NotStarted();

    public override async Task InitializeAsync()
    {
        // First, so that a wrong setting stops the test before anything starts.
        _settings = RichSuiteSettings.FromEnvironment();
        _files = new TestFiles();
        await base.InitializeAsync();
    }

    protected override async Task PreparePageAsync()
    {
        _browser = new BrowserMonitor(Page);
        _savedFiles = new SavedFiles(new ImageReader(Context));
        // Playwright cannot use the system's save dialog. Without this function, the page
        // downloads files instead. SaveMenu can put a stand-in in its place.
        await Page.AddInitScriptAsync("delete window.showSaveFilePicker;");
    }

    protected override void OnViewerStarted()
    {
        _detailPanel = new DetailPanel(Page, Log);
        _buildPanel = new BuildPanel(Page);
        _filterDialog = new FilterDialog(Page, Log);
        _saveMenu = new SaveMenu(Page, Log);
        _graph = new GraphHelper(GraphArea, _detailPanel, Log);
        _filter = new FilterHelper(_filterDialog, GraphArea, Log);
        _save = new SaveHelper(_saveMenu, GraphArea, Files, Log);
    }

    public override async Task DisposeAsync()
    {
        try
        {
            await base.DisposeAsync();
        }
        finally
        {
            _files?.Dispose();
            _viewerLogs.Dispose();
        }
    }
}
