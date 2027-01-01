using System.Diagnostics.CodeAnalysis;
using StateMaker.UITests.Helpers;
using StateMaker.UITests.Helpers.Oracles;
using StateMaker.UITests.Helpers.Walks;
using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;
using Xunit.Abstractions;

namespace StateMaker.UITests.Tests.RichStories;

/// <summary>
/// Base class of the rich UI suite. Gives each test page objects and helpers for every part of
/// the page, files of its own, and a record of what the viewer and the browser reported. Runs
/// the oracles after each step and at the end, and decides what their findings mean for the test.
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
    private ResponseTimer? _timer;
    private OracleRunner? _oracles;
    private MachineFile? _startupFile;
    private Exception? _error;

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
        try
        {
            await base.InitializeAsync();
        }
        catch
        {
            // xUnit does not call DisposeAsync for a test that could not start.
            _files.Dispose();
            throw;
        }
    }

    protected override async Task PreparePageAsync()
    {
        _browser = new BrowserMonitor(Page);
        _oracles = new OracleRunner(Log, _viewerLogs, _browser);
        _timer = await ResponseTimer.InstallAsync(Page);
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
        _graph = new GraphHelper(GraphArea, _detailPanel, Log, Steps);
        _filter = new FilterHelper(_filterDialog, GraphArea, Log, Steps);
        _save = new SaveHelper(_saveMenu, GraphArea, Files, Log, Steps);
        Oracles.StartViewer(new SnapshotReader(ViewerPage, GraphArea, _timer ?? throw NotStarted(), ViewerUrl), _startupFile);
    }

    /// <summary>What should be loaded and shown now, worked out from the actions so far.</summary>
    protected SessionRecord Session => Oracles.Session;

    /// <summary>The page after the last step, or null when it has not been opened since the viewer started.</summary>
    protected PageSnapshot? LastPage => Oracles.Now?.Page;

    /// <summary>The walk that the test takes, for the coverage of the flowcharts.</summary>
    protected Walker? Walk { get; set; }

    /// <summary>The seed of a random test, for its report and the command that replays it.</summary>
    protected int? Seed { get; set; }

    private OracleRunner Oracles => _oracles ?? throw NotStarted();

    /// <summary>
    /// Starts the viewer again with a machine file on its command line. Use this and not the
    /// method that takes a path, so that the oracles know what must be loaded.
    /// </summary>
    protected Task StartViewerAsync(MachineFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return RestartViewerAsync(file);
    }

    /// <summary>Starts the viewer again, with a machine file on its command line or without a file.</summary>
    protected Task RestartViewerAsync(MachineFile? file)
    {
        _startupFile = file;
        return StartViewerAsync(file?.FullPath);
    }

    protected override async Task WatchStepAsync(string purpose, UserAction action, Func<Task> body)
    {
        await Oracles.WatchAsync(purpose, action, body);
        StopAfterFailFinding();
    }

    // Later results are not reliable, so a test does not go on after a Fail finding.
    private void StopAfterFailFinding()
    {
        if (Oracles.HasFailed)
        {
            Assert.Fail(string.Join(Environment.NewLine,
                Oracles.Findings.Where(f => f.Level == FindingLevel.Fail).Select(f => $"{f}. Expected: {f.Expected}")));
        }
    }

    protected override async Task RunBodyAsync(Func<Task> test)
    {
        try
        {
            await base.RunBodyAsync(test);
        }
        catch (Exception ex)
        {
            _error = ex;
            Oracles.SkipEnd("the steps of the test did not finish");
            throw;
        }

        // Without a page, no step was watched, and there is nothing to check.
        if (Oracles.Now is null)
        {
            Oracles.SkipEnd("the page was not opened");
            return;
        }

        try
        {
            await Viewer.CloseDialogAsync();
            await Oracles.RunEndAsync(new EndContext(Oracles, Viewer, Filter, Save, SavedFiles));
            StopAfterFailFinding();
        }
        catch (Exception ex)
        {
            _error = ex;
            throw;
        }
    }

    protected override void OnTestEnded(string purpose, string testName, string tracePath)
    {
        var replay = Settings.GetReplayCommand($"{GetType().Name}.{testName}", Seed);
        // The trace has a number when the test has several cases, and so has the report.
        var report = new TestReport(Path.GetFileNameWithoutExtension(tracePath), purpose, Seed, replay, tracePath,
            Oracles.Findings, Oracles.Skipped, _error?.Message) { ArrowsTaken = Walk?.Taken ?? [] };
        var path = FindingsReport.Current.Add(report);
        if (report.Findings.Count > 0 || report.Error is not null)
            WriteOutput(report.ToMarkdown());
        WriteOutput($"Report: {path}");
        WriteOutput(report.Result);
    }

    /// <summary>What a user sees of the loaded files, for checking later that it is still the same.</summary>
    protected sealed record PageContent(DrawnGraph Drawn, string? StatusLine, string? ModelFileName, string? FilterName);

    protected async Task<PageContent> ReadPageAsync() => new(await GraphArea.ReadAsync(),
        await ViewerPage.StatusLine.TextContentAsync(), await ViewerPage.ModelFileName.TextContentAsync(),
        await ViewerPage.ActiveFilterName.TextContentAsync());

    /// <summary>
    /// Checks that the same files are loaded, and that the drawing looks the same. Places and
    /// sizes do not count, because a message or a panel can move the drawing.
    /// </summary>
    protected async Task AssertUnchangedAsync(PageContent before)
    {
        ArgumentNullException.ThrowIfNull(before);
        var now = await ReadPageAsync();
        Assert.Equal((before.StatusLine, before.ModelFileName, before.FilterName), (now.StatusLine, now.ModelFileName, now.FilterName));
        Assert.Equal(before.Drawn.Edges, now.Drawn.Edges);
        Assert.Equal(WithoutPlaces(before.Drawn), WithoutPlaces(now.Drawn));

        static IEnumerable<DrawnNode> WithoutPlaces(DrawnGraph drawn) =>
            drawn.Nodes.Select(n => n with { X = 0, Y = 0, Width = 0, Height = 0 });
    }

    /// <summary>Loads the machine that most scenarios use: 9 states and 10 transitions.</summary>
    protected async Task<MachineFile> OpenCartMachineAsync()
    {
        var machine = CartMachine;
        await Viewer.OpenAsync();
        await Viewer.LoadMachineAsync(machine);
        return machine;
    }

    protected static MachineFile CartMachine => MachineFile.FromSampleData("machine_cart_3options_select_buy.json");

    /// <summary>Matches S5 only, and gives it the attribute item.</summary>
    protected static FilterFileData FishFilter => FilterFileData.FromSampleData("filter_cart_fish.json");

    /// <summary>Checks that exactly these states and transitions of the machine are drawn.</summary>
    protected static void AssertDraws(DrawnGraph drawn, IEnumerable<string> stateIds, IEnumerable<TransitionContent> transitions)
    {
        ArgumentNullException.ThrowIfNull(drawn);
        Assert.Equal(stateIds.Order(), drawn.Nodes.Select(n => n.Label).Order());
        Assert.All(drawn.Nodes, n => Assert.False(n.IsRule));
        Assert.Equal(transitions.OrderBy(t => t.ToString()),
            drawn.Edges.Select(e => new TransitionContent(e.Source, e.Target, e.Label)).OrderBy(t => t.ToString()));
    }

    protected static void AssertDraws(DrawnGraph drawn, MachineContent machine)
    {
        ArgumentNullException.ThrowIfNull(machine);
        AssertDraws(drawn, machine.States.Select(s => s.Id), machine.Transitions);
    }

    /// <summary>Checks that exactly these states are red and bold.</summary>
    protected static void AssertEmphasizes(DrawnGraph drawn, params string[] stateIds)
    {
        ArgumentNullException.ThrowIfNull(drawn);
        Assert.Equal(stateIds.Order(), drawn.Nodes.Where(n => n.HasRedBorder).Select(n => n.Id).Order());
        Assert.Equal(stateIds.Order(), drawn.Nodes.Where(n => n.HasBoldLabel).Select(n => n.Id).Order());
    }

    /// <summary>Checks that every state or rule is on the screen, and that they are centered.</summary>
    protected async Task AssertFitsAsync()
    {
        var area = await GraphArea.GetBoundsAsync();
        var nodes = (await GraphArea.ReadAsync()).Nodes;
        var left = nodes.Min(n => n.X - n.Width / 2) - area.X;
        var right = area.X + area.Width - nodes.Max(n => n.X + n.Width / 2);
        var top = nodes.Min(n => n.Y - n.Height / 2) - area.Y;
        var bottom = area.Y + area.Height - nodes.Max(n => n.Y + n.Height / 2);
        Assert.All([left, right, top, bottom], space => Assert.True(space >= 0, $"The graph is {-space} pixels off the screen."));
        // The labels of the arrows count too, and can stick out more on one side.
        Assert.Equal(left, right, tolerance: area.Width * 0.2);
        Assert.Equal(top, bottom, tolerance: area.Height * 0.1);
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
