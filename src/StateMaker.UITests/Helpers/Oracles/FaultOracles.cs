using Microsoft.Extensions.Logging;
using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Helpers.Oracles;

using LogLevel = Microsoft.Extensions.Logging.LogLevel;

/// <summary>Oracles about faults that the viewer or the browser reported: A-01 to A-04 and A-18.</summary>
public static class FaultOracles
{
    public static StepOracle NoErrorsInLog { get; } = new("A-01", FindingLevel.Fail,
        "The viewer log has no entry of level Error or higher.",
        _ => true,
        c => c.Records.ViewerLog.Where(e => e.Level >= LogLevel.Error)
            .Select(e => new Violation("No errors in the viewer log", $"{e.Level}: {e.Message} {e.Exception?.Message}".TrimEnd())));

    public static StepOracle NoPageExceptions { get; } = new("A-02", FindingLevel.Fail,
        "The page has no uncaught JavaScript exception.",
        _ => true,
        c => c.Records.PageErrors.Select(e => new Violation("No uncaught exceptions", e)));

    public static StepOracle NoConsoleErrors { get; } = new("A-03", FindingLevel.Fail,
        "The browser console has no error, except the one that the browser writes when a request is refused as expected.",
        _ => true,
        c => c.Records.Console.Where(e => e.Type == "error" && !(c.Session.MustBeRefused && IsAboutRefusal(e)))
            .Select(e => new Violation("No errors in the browser console", $"{e.Text} ({e.Location})")));

    public static StepOracle NoFailedRequests { get; } = new("A-04", FindingLevel.Fail,
        "No request gets a server error, and one is refused only when the step used an input that must be refused.",
        _ => true,
        c =>
        {
            // One input is one request.
            var allowed = c.Session.MustBeRefused ? 1 : 0;
            return c.Records.FailedResponses.Where(r => r.Status >= 500)
                .Concat(c.Records.FailedResponses.Where(r => r.Status < 500).Skip(allowed))
                .Select(r => new Violation(
                    allowed == 0 ? "No refused or failed requests" : "One refused request, and no server errors",
                    $"{r.Method} {r.Url} returned {r.Status}"));
        });

    public static StepOracle NoWarningsInLog { get; } = new("A-18", FindingLevel.Investigate,
        "The viewer log has no Warning, except for a step that used an input that must be refused.",
        c => !c.Session.MustBeRefused,
        c => c.Records.ViewerLog.Where(e => e.Level == LogLevel.Warning)
            .Select(e => new Violation("No warnings in the viewer log", e.Message)));

    // Chromium: "Failed to load resource: the server responded with a status of 400 (Bad Request)"
    private static bool IsAboutRefusal(ConsoleEntry entry) =>
        entry.Text.StartsWith("Failed to load resource: the server responded with a status of 4", StringComparison.Ordinal);
}
