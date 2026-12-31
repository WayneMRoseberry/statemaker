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
    private ViewerHelper? _viewer;

    protected ViewerUITest(ITestOutputHelper output) => _output = output;

    protected StepLog Log => _log ?? throw NotStarted();

    /// <summary>The main page: what is on it, and single actions on its controls.</summary>
    protected ViewerPage ViewerPage => _viewerPage ?? throw NotStarted();

    /// <summary>The things a user does with the viewer.</summary>
    protected ViewerHelper Viewer => _viewer ?? throw NotStarted();

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _host = await ViewerHost.StartAsync();
        _log = new StepLog(Context.Tracing, _output);
        _viewerPage = new ViewerPage(Page, _host.Url, _log);
        _viewer = new ViewerHelper(_viewerPage, _log);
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
            await Log.StepAsync(purpose, test, file, line);
        }
        finally
        {
            var path = TracePath(testName);
            await Context.Tracing.StopAsync(new() { Path = path });
            _output.WriteLine($"Trace: {path}");
        }
    }

    // Numbers the traces of a [Theory], whose cases all have the same method name.
    private string TracePath(string testName)
    {
        var name = $"{GetType().Name}.{testName}";
        var count = TraceCounts.AddOrUpdate(name, 1, (_, n) => n + 1);
        return Path.Combine(TraceFolder, count == 1 ? $"{name}.zip" : $"{name}-{count}.zip");
    }

    private static InvalidOperationException NotStarted() => new("The test has not been started.");
}
