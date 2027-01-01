using System.Diagnostics;
using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;

namespace StateMaker.UITests.Helpers.Oracles;

/// <summary>
/// Runs the oracles in one test, and keeps what they find. It does not decide whether the test
/// fails: after a Fail finding, <see cref="HasFailed"/> is true, and the caller must stop.
/// </summary>
public sealed class OracleRunner
{
    private static readonly TimeSpan RefusalTimeout = TimeSpan.FromSeconds(2);

    // Not in the list, because it has nothing to check by itself.
    private static readonly StepOracle CanBeRead = new("READ", FindingLevel.Fail,
        "The page and the server can be read after every step.", _ => false, _ => []);

    private readonly StepLog _log;
    private readonly LogCollector _viewerLogs;
    private readonly BrowserMonitor _browser;
    private readonly List<Finding> _findings = new();
    private readonly List<string> _skipped = new();
    private readonly List<string> _path = new();
    private readonly List<SavedFile> _savedJpgs = new();
    private readonly OtherViewer _other = new();
    private SnapshotReader? _reader;
    private StepRecords _records = new([], [], [], []);
    private int _logsRead, _consoleRead, _errorsRead, _responsesRead;

    public OracleRunner(StepLog log, LogCollector viewerLogs, BrowserMonitor browser)
    {
        _log = log;
        _viewerLogs = viewerLogs;
        _browser = browser;
    }

    /// <summary>What should be loaded and shown now.</summary>
    public SessionRecord Session { get; private set; } = SessionRecord.Empty;

    /// <summary>The snapshot after the last step, or null before the first one.</summary>
    public Snapshot? Now { get; private set; }

    public IReadOnlyList<Finding> Findings => _findings;

    /// <summary>The JPG files that were saved so far.</summary>
    public IReadOnlyList<SavedFile> SavedJpgs => _savedJpgs;

    /// <summary>The oracles at the end that were not run, and why.</summary>
    public IReadOnlyList<string> Skipped => _skipped;

    public bool HasFailed => _findings.Any(f => f.Level == FindingLevel.Fail);

    /// <summary>Call this when a viewer has started, with its command-line file, if any.</summary>
    public void StartViewer(SnapshotReader reader, MachineFile? file)
    {
        _reader = reader;
        Session = Session.After(UserAction.Start(file));
        Now = null;
        if (file is not null)
            _path.Add($"Start the viewer with {file.FileName}");
    }

    /// <summary>Runs a step, and then the oracles that apply to it.</summary>
    public async Task WatchAsync(string purpose, UserAction action, Func<Task> step)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(step);

        _path.Add(purpose);
        var sessionBefore = Session;
        // Worked out before the step, so that nothing on the page can influence it.
        Session = Session.After(action);
        try
        {
            await step();
        }
        catch (PageNotIdleException ex)
        {
            TakeRecords();
            Add(LayoutOracles.BecomesIdle, NotIdle(ex));
            throw;
        }

        if (action.SaveAttempt is { Format: SaveFormat.Jpg, File: { } jpg })
            _savedJpgs.Add(jpg);

        await _log.StepAsync("Check the oracles", async () =>
        {
            var before = Now;
            if (await ReadAsync(action) is not var (now, responseTime))
                return;
            Now = now;
            if (action.Kind == UserActionKind.Build && !Session.MustBeRefused)
                Session = Session.WithBuiltMachine(now.Machine);

            var context = new StepContext(action, sessionBefore, Session, before, now, _records, responseTime) { Other = _other };
            foreach (var (oracle, violation) in Check(OracleList.All.OfType<StepOracle>(), context))
                await AddAndLogAsync(oracle, violation);
        });
    }

    /// <summary>
    /// Runs the oracles for the end of a test, in the order of the list, until one gives a Fail
    /// finding. Their steps are watched too.
    /// </summary>
    public async Task RunEndAsync(EndContext context)
    {
        foreach (var oracle in OracleList.All.OfType<EndOracle>())
        {
            if (HasFailed)
            {
                _skipped.Add($"{oracle.Id}: there was a Fail finding before it");
                continue;
            }
            if (oracle.WhySkipped(context) is { } reason)
            {
                _skipped.Add($"{oracle.Id}: {reason}");
                continue;
            }

            await _log.StepAsync($"{oracle.Id}: {oracle.Description}", async () =>
            {
                try
                {
                    foreach (var violation in (await oracle.CheckAsync(context)).ToList())
                        await AddAndLogAsync(oracle, violation);
                }
                // After a Fail finding, the exception is only how the test was stopped.
                catch (Exception ex) when (!HasFailed)
                {
                    await AddAndLogAsync(AsFail(oracle), CouldNotCheck(ex));
                }
            });
        }
    }

    /// <summary>Marks the oracles for the end of the test as skipped, because the steps did not finish.</summary>
    public void SkipEnd(string reason) =>
        _skipped.AddRange(OracleList.All.OfType<EndOracle>().Select(o => $"{o.Id}: {reason}"));

    /// <summary>
    /// Returns what the oracles that apply find. An oracle that throws could not check anything,
    /// which must never look like a pass, so that is a violation at the level Fail.
    /// </summary>
    public static IEnumerable<(Oracle Oracle, Violation Violation)> Check(IEnumerable<StepOracle> oracles, StepContext context)
    {
        ArgumentNullException.ThrowIfNull(oracles);
        return oracles.SelectMany(oracle =>
        {
            try
            {
                return oracle.Applies(context)
                    ? oracle.Check(context).Select(violation => ((Oracle)oracle, violation)).ToList()
                    : [];
            }
            catch (Exception ex)
            {
                return [(AsFail(oracle), CouldNotCheck(ex))];
            }
        });
    }

    // Returns null, after adding a finding, if the page or the server cannot be read.
    private async Task<(Snapshot Now, TimeSpan ResponseTime)?> ReadAsync(UserAction action)
    {
        try
        {
            var (page, responseTime) = await _reader!.ReadPageAsync();
            if (Session.MustBeRefused && action.Kind != UserActionKind.Open)
                await WaitForRefusalAsync();
            TakeRecords();
            var (graph, machine) = await _reader.ReadServerAsync();
            // What the viewer logged about the requests of the reader does not count.
            _logsRead = _viewerLogs.Entries.Count;
            return (new Snapshot(page, graph, machine), responseTime);
        }
        catch (PageNotIdleException ex)
        {
            TakeRecords();
            await AddAndLogAsync(LayoutOracles.BecomesIdle, NotIdle(ex));
        }
        catch (Exception ex)
        {
            TakeRecords();
            await AddAndLogAsync(CanBeRead, CouldNotCheck(ex));
        }
        return null;
    }

    // The browser can report a refused request a moment after the page has handled it. Without
    // this, the report could count for the next step. If none comes, the oracles look at the rest.
    private async Task WaitForRefusalAsync()
    {
        var stopwatch = Stopwatch.StartNew();
        while ((_browser.FailedResponses.Count == _responsesRead || _browser.Console.Count == _consoleRead)
            && stopwatch.Elapsed < RefusalTimeout)
        {
            await Task.Delay(10);
        }
    }

    private void TakeRecords()
    {
        _records = new StepRecords(_viewerLogs.Entries.Since(_logsRead), _browser.Console.Since(_consoleRead),
            _browser.PageErrors.Since(_errorsRead), _browser.FailedResponses.Since(_responsesRead));
        _logsRead += _records.ViewerLog.Count;
        _consoleRead += _records.Console.Count;
        _errorsRead += _records.PageErrors.Count;
        _responsesRead += _records.FailedResponses.Count;
    }

    private async Task AddAndLogAsync(Oracle oracle, Violation violation)
    {
        if (Add(oracle, violation) is { } finding)
            await _log.DetailAsync($"{finding}");
    }

    // Something that stays on the page breaks a rule after every step. It is reported once.
    private Finding? Add(Oracle oracle, Violation violation)
    {
        if (_findings.Any(f => f.OracleId == oracle.Id && f.Expected == violation.Expected && f.Actual == violation.Actual))
            return null;

        var finding = new Finding(oracle.Id, oracle.Level, oracle.Description, violation.Expected, violation.Actual,
            _path.ToList(),
            _records.ViewerLog.Select(e => $"{e.Level}: {e.Message}{(e.Exception is null ? "" : $" {e.Exception}")}").ToList(),
            [
                .. _records.Console.Select(e => $"Console {e.Type}: {e.Text}"),
                .. _records.PageErrors.Select(e => $"Uncaught exception: {e}"),
                .. _records.FailedResponses.Select(r => $"{r.Method} {r.Url} returned {r.Status}"),
            ]);
        _findings.Add(finding);
        return finding;
    }

    private static Oracle AsFail(Oracle oracle) => oracle with { Level = FindingLevel.Fail };

    private static Violation NotIdle(Exception ex) => new("The page becomes idle", ex.Message);

    private static Violation CouldNotCheck(Exception ex) =>
        new("The check can be made", $"The check could not be made. {ex.GetType().Name}: {ex.Message}");
}
