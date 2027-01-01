using System.Text;
using StateMaker.UITests.Helpers.Walks;
using static System.FormattableString;

namespace StateMaker.UITests.Infrastructure;

/// <summary>What the oracles found in one test.</summary>
/// <param name="Name">The name of the test and its number, which also names its file.</param>
/// <param name="ReplayCommand">The lines that run the test again.</param>
/// <param name="Skipped">The oracles for the end of the test that were not run, and why.</param>
/// <param name="Error">Why the test failed, or null when it passed.</param>
public sealed record TestReport(string Name, string Purpose, int? Seed, string ReplayCommand, string TracePath,
    IReadOnlyList<Finding> Findings, IReadOnlyList<string> Skipped, string? Error)
{
    /// <summary>The arrows of the flowcharts that a walk took. Empty for other tests.</summary>
    public IReadOnlyCollection<(string FlowchartId, FlowchartArrow Arrow)> ArrowsTaken { get; init; } = [];

    /// <summary>Says how the test ended, in the words that the output of the test uses.</summary>
    public string Result => (Error, Findings.Count) switch
    {
        (not null, _) => "FAILED",
        (null, 0) => "PASSED",
        (null, 1) => "PASSED WITH 1 FINDING TO INVESTIGATE",
        _ => $"PASSED WITH {Findings.Count} FINDINGS TO INVESTIGATE",
    };

    public string ToMarkdown()
    {
        var text = new StringBuilder();
        text.AppendLine(Invariant($"# {Name}")).AppendLine();
        text.AppendLine(Invariant($"{Purpose}")).AppendLine();
        text.AppendLine(Invariant($"- Result: **{Result}**"));
        if (Error is not null)
            text.AppendLine(Invariant($"- Error: {OneLine(Error)}"));
        if (Seed is not null)
            text.AppendLine(Invariant($"- Seed: {Seed}"));
        text.AppendLine(Invariant($"- Trace: {TracePath}")).AppendLine();
        text.AppendLine("Replay with:").AppendLine().AppendLine("```powershell").AppendLine(ReplayCommand).AppendLine("```");

        text.AppendLine().AppendLine("## Findings");
        if (Findings.Count == 0)
            text.AppendLine().AppendLine("None.");
        foreach (var finding in Findings.OrderBy(f => f.Level))
        {
            text.AppendLine().AppendLine(Invariant($"### {finding.Level.ToString().ToUpperInvariant()} {finding.OracleId}: {finding.Description}")).AppendLine();
            text.AppendLine(Invariant($"- Expected: {OneLine(finding.Expected)}"));
            text.AppendLine(Invariant($"- Seen: {OneLine(finding.Actual)}"));
            AppendList("Path", finding.Path);
            AppendList("Viewer log since the step before", finding.ViewerLog);
            AppendList("Browser messages since the step before", finding.Browser);
        }

        if (Skipped.Count > 0)
        {
            text.AppendLine().AppendLine("## Skipped oracles").AppendLine();
            foreach (var skipped in Skipped)
                text.AppendLine(Invariant($"- {skipped}"));
        }
        return text.ToString();

        void AppendList(string title, IReadOnlyList<string> items)
        {
            text.AppendLine(Invariant($"- {title}:{(items.Count == 0 ? " none" : "")}"));
            for (var i = 0; i < items.Count; i++)
                text.AppendLine(Invariant($"  {i + 1}. {OneLine(items[i])}"));
        }
    }

    internal static string OneLine(string text) => text.ReplaceLineEndings(" ").Trim();
}

/// <summary>
/// Writes the findings of a run: one file for each test, and a summary. The summary is written
/// again after every test, because xUnit has no simple event for the end of a run. So it is also
/// complete when a run is stopped.
/// </summary>
public sealed class FindingsReport
{
    public const string SummaryName = "summary.md";

    private readonly object _lock = new();
    private readonly List<TestReport> _tests = new();
    private readonly string _folder;
    private bool _isCleared;

    public FindingsReport(string folder) => _folder = folder;

    /// <summary>The report of this run, in <c>ui-findings</c>, next to <c>ui-traces</c>.</summary>
    public static FindingsReport Current { get; } = new(Path.Combine(AppContext.BaseDirectory, "ui-findings"));

    /// <summary>
    /// Writes the file of a test, and the summary of all tests so far. The first call removes the
    /// files of the run before. Returns the path of the test's file.
    /// </summary>
    public string Add(TestReport test)
    {
        ArgumentNullException.ThrowIfNull(test);

        lock (_lock)
        {
            if (!_isCleared)
            {
                if (Directory.Exists(_folder))
                    Directory.Delete(_folder, recursive: true);
                Directory.CreateDirectory(_folder);
                _isCleared = true;
            }

            _tests.Add(test);
            var path = Path.Combine(_folder, $"{test.Name}.md");
            File.WriteAllText(path, test.ToMarkdown());
            File.WriteAllText(Path.Combine(_folder, SummaryName), Summarize());
            return path;
        }
    }

    private string Summarize()
    {
        var text = new StringBuilder();
        var failed = _tests.Where(t => t.Error is not null).OrderBy(t => t.Name, StringComparer.Ordinal).ToList();
        text.AppendLine("# Findings of the rich UI suite").AppendLine();
        text.AppendLine(Invariant($"Tests finished: {_tests.Count}. Failed: {failed.Count}."));

        var findings = _tests.SelectMany(t => t.Findings.Select(f => (Test: t, Finding: f))).ToList();
        if (findings.Count == 0)
            text.AppendLine().AppendLine("There are no findings.");

        foreach (var level in findings.GroupBy(f => f.Finding.Level).OrderBy(g => g.Key))
        {
            text.AppendLine().AppendLine(Invariant($"## {level.Key} ({level.Count()})"));
            foreach (var oracle in level.GroupBy(f => (f.Finding.OracleId, f.Finding.Description))
                .OrderBy(g => g.Key.OracleId, StringComparer.Ordinal))
            {
                text.AppendLine().AppendLine(Invariant($"### {oracle.Key.OracleId}: {oracle.Key.Description}")).AppendLine();
                foreach (var (test, finding) in oracle.OrderBy(f => f.Test.Name, StringComparer.Ordinal))
                    text.AppendLine(Invariant($"- [{test.Name}]({test.Name}.md): {TestReport.OneLine(finding.Actual)}"));
            }
        }

        // A test can also fail because of its own checks.
        var withoutFinding = failed.Where(t => t.Findings.All(f => f.Level != FindingLevel.Fail)).ToList();
        if (withoutFinding.Count > 0)
        {
            text.AppendLine().AppendLine("## Tests that failed without a Fail finding").AppendLine();
            foreach (var test in withoutFinding)
                text.AppendLine(Invariant($"- [{test.Name}]({test.Name}.md): {TestReport.OneLine(test.Error!)}"));
        }
        AppendCoverage(text);
        return text.ToString();
    }

    // Low coverage is no fault, because walks are random. It shows what this run has not tried.
    private void AppendCoverage(StringBuilder text)
    {
        var taken = _tests.SelectMany(t => t.ArrowsTaken).ToHashSet();
        if (taken.Count == 0)
            return;

        text.AppendLine().AppendLine("## Coverage of the flowcharts");
        foreach (var flowchart in Flowcharts.All)
        {
            var missed = flowchart.Arrows.Where(a => !taken.Contains((flowchart.Id, a))).ToList();
            text.AppendLine().AppendLine(Invariant($"### {flowchart.Id}: {flowchart.Arrows.Count - missed.Count} of {flowchart.Arrows.Count} arrows taken"));
            if (missed.Count > 0)
                text.AppendLine().AppendLine("Not taken:").AppendLine();
            foreach (var arrow in missed)
                text.AppendLine(Invariant($"- {arrow.From} to {arrow.To}{(arrow.Label.Length > 0 ? $" ({arrow.Label})" : "")}"));
        }
    }
}
