using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;
using StateMaker.UITests.Helpers;
using StateMaker.UITests.PageObjects;
using Xunit.Abstractions;

namespace StateMaker.UITests.Infrastructure;

/// <summary>
/// Base class for viewer UI tests. Gives each test its own running viewer, browser page, step
/// log, page object and helper. <see cref="PageTest"/> supplies the browser and <c>Expect</c>.
/// </summary>
public abstract class ViewerUITest : PageTest
{
    private static readonly string TraceFolder = Path.Combine(AppContext.BaseDirectory, "ui-traces");
    private static readonly ConcurrentDictionary<string, int> TraceCounts = new();

    private readonly ITestOutputHelper _output;
    private ViewerHost? _host;
    private StepLog? _log;
    private ViewerPage? _viewerPage;
    private GraphArea? _graphArea;
    private ViewerHelper? _viewer;
    private UserSteps? _steps;

    protected ViewerUITest(ITestOutputHelper output) => _output = output;

    protected StepLog Log => _log ?? throw NotStarted();

    /// <summary>The main page: what is on it, and single actions on its controls.</summary>
    protected ViewerPage ViewerPage => _viewerPage ?? throw NotStarted();

    /// <summary>The drawing of the machine or the rules.</summary>
    protected GraphArea GraphArea => _graphArea ?? throw NotStarted();

    /// <summary>The things a user does with the viewer.</summary>
    protected ViewerHelper Viewer => _viewer ?? throw NotStarted();

    /// <summary>Runs what a user does, for a step that no helper has.</summary>
    protected UserSteps Steps => _steps ?? throw NotStarted();

    /// <summary>The address of the viewer.</summary>
    protected string ViewerUrl => _host?.Url ?? throw NotStarted();

    protected void WriteOutput(string text) => _output.WriteLine(text);

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _log = new StepLog(Context.Tracing, _output);
        _steps = new UserSteps(_log, WatchStepAsync);
        await PreparePageAsync();
        await StartViewerAsync();
    }

    /// <summary>Called once, before the viewer starts and before the page opens anything.</summary>
    protected virtual Task PreparePageAsync() => Task.CompletedTask;

    /// <summary>Called whenever a viewer has started, to create page objects and helpers for it.</summary>
    protected virtual void OnViewerStarted()
    {
    }

    /// <summary>Called for everything a helper does as a user. Must run <paramref name="body"/> once.</summary>
    protected virtual Task WatchStepAsync(string purpose, UserAction action, Func<Task> body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body();
    }

    /// <summary>Called to run the body of the test. Can do more after it, which is in the trace too.</summary>
    protected virtual Task RunBodyAsync(Func<Task> test)
    {
        ArgumentNullException.ThrowIfNull(test);
        return test();
    }

    /// <summary>Called at the very end, whether the test passed or not, when its trace is saved.</summary>
    protected virtual void OnTestEnded(string purpose, string testName, string tracePath)
    {
    }

    /// <summary>What the viewer logs in this test, or null to not collect it.</summary>
    protected virtual LogCollector? ViewerLogs => null;

    /// <summary>
    /// Starts the viewer, with <paramref name="startupFile"/> as its command-line file. A viewer
    /// that is already running is stopped first, so a test can call this to choose the file.
    /// </summary>
    protected async Task StartViewerAsync(string? startupFile = null)
    {
        if (_host is not null)
        {
            // Leaves the page first, so that it has no open connections to the old viewer.
            await Page.GotoAsync("about:blank");
            await _host.DisposeAsync();
            _host = null;
        }

        _host = await ViewerHost.StartAsync(startupFile, ViewerLogs);
        _viewerPage = new ViewerPage(Page, _host.Url, Log);
        _graphArea = new GraphArea(Page, Log);
        _viewer = new ViewerHelper(_viewerPage, _graphArea, Log, Steps);
        OnViewerStarted();
    }

    public override async Task DisposeAsync()
    {
        // Closes the browser page first, so that it has no open connections to the viewer.
        await base.DisposeAsync();
        if (_host is not null)
            await _host.DisposeAsync();
    }

    /// <summary>
    /// Runs the whole test as the top step of the log, and saves a Playwright trace of it.
    /// <paramref name="purpose"/> says what the test shows, in the words of a user.
    /// </summary>
    protected async Task RunAsync(string purpose, Func<Task> test,
        [CallerMemberName] string testName = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        await Context.Tracing.StartAsync(new() { Title = purpose, Screenshots = true, Snapshots = true, Sources = true });
        try
        {
            await Log.StepAsync(purpose, () => RunBodyAsync(test), file, line);
        }
        finally
        {
            var path = TracePath(testName);
            await Context.Tracing.StopAsync(new() { Path = path });
            _output.WriteLine($"Trace: {path}");
            OnTestEnded(purpose, testName, path);
        }
    }

    // Numbers the traces of a [Theory], whose cases all have the same method name.
    private string TracePath(string testName)
    {
        var name = $"{GetType().Name}.{testName}";
        var count = TraceCounts.AddOrUpdate(name, 1, (_, n) => n + 1);
        return Path.Combine(TraceFolder, count == 1 ? $"{name}.zip" : $"{name}-{count}.zip");
    }

    protected static InvalidOperationException NotStarted() => new("The test has not been started.");
}
