using StateMaker.UITests.Helpers;
using StateMaker.UITests.Helpers.Walks;
using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Tests.Support;

/// <summary>Checks the files that the suite writes about its findings. Needs no browser, so it always runs.</summary>
public sealed class FindingsReportTests : IDisposable
{
    private readonly TestFiles _files = new();

    public void Dispose() => _files.Dispose();

    private string Folder => Path.Combine(_files.Folder, "ui-findings");

    private string Summary => File.ReadAllText(Path.Combine(Folder, FindingsReport.SummaryName));

    private static Finding Finding(string id, FindingLevel level) =>
        new(id, level, $"Rule of {id}.", "expected text", "seen\ntext", ["C3/A1: Open", "C3/A2: Choose"], ["Warning: logged"], ["Console error: shown"]);

    private static TestReport Test(string name, string? error = null, params Finding[] findings) =>
        new(name, "The purpose", 48213, "dotnet test", "trace.zip", findings, ["E-03: no filter is loaded"], error);

    [Fact]
    public void FileOfATest_HasEverythingAboutAFinding()
    {
        var path = new FindingsReport(Folder).Add(Test("A", null, Finding("A-20", FindingLevel.Investigate)));

        var text = File.ReadAllText(path);
        Assert.All(
            ["INVESTIGATE A-20: Rule of A-20.", "expected text", "seen text", "The purpose", "48213", "dotnet test", "C3/A1: Open",
                "C3/A2: Choose", "Warning: logged", "Console error: shown", "trace.zip", "E-03: no filter is loaded",
                "PASSED WITH 1 FINDING TO INVESTIGATE"],
            part => Assert.Contains(part, text, StringComparison.Ordinal));
    }

    [Fact]
    public void Summary_GroupsByOracle_WithFailFirst()
    {
        var report = new FindingsReport(Folder);
        report.Add(Test("B", null, Finding("A-20", FindingLevel.Investigate)));
        report.Add(Test("C", "failed", Finding("A-23", FindingLevel.Fail)));
        report.Add(Test("A", null, Finding("A-20", FindingLevel.Investigate), Finding("A-19", FindingLevel.Investigate)));

        string[] inOrder = ["Tests finished: 3. Failed: 1.", "## Fail (1)", "### A-23", "[C](C.md)", "## Investigate (3)", "### A-19", "### A-20", "[A](A.md)", "[B](B.md)"];
        var position = 0;
        Assert.All(inOrder, part =>
        {
            position = Summary.IndexOf(part, position, StringComparison.Ordinal);
            Assert.True(position >= 0, $"'{part}' is missing, or not in this order.");
        });
        Assert.DoesNotContain("without a Fail finding", Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void Summary_SaysWhenThereAreNoFindings_AndNamesOtherFailures()
    {
        var report = new FindingsReport(Folder);
        report.Add(Test("A"));
        Assert.Contains("There are no findings.", Summary, StringComparison.Ordinal);

        report.Add(Test("B", "Assert.Equal() Failure"));
        Assert.Contains("[B](B.md): Assert.Equal() Failure", Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void Summary_ShowsWhichArrowsTheWalksMissed()
    {
        var report = new FindingsReport(Folder);
        report.Add(Test("A"));
        Assert.DoesNotContain("Coverage", Summary, StringComparison.Ordinal);

        var all = Flowcharts.Filter.Arrows.Select(a => ("C3", a)).ToList();
        report.Add(Test("B") with { ArrowsTaken = all.Skip(2).ToList() });
        report.Add(Test("C") with { ArrowsTaken = all.Skip(1).Take(5).ToList() });
        Assert.Contains("### C3: 36 of 37 arrows taken", Summary, StringComparison.Ordinal);
        Assert.Contains("- S to A1", Summary, StringComparison.Ordinal);
        Assert.DoesNotContain("- A1 to D1", Summary, StringComparison.Ordinal);
        Assert.Contains("### C1: 0 of 25 arrows taken", Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void FirstTestOfARun_RemovesTheFilesOfTheLastRun()
    {
        new FindingsReport(Folder).Add(Test("Old"));

        var report = new FindingsReport(Folder);
        report.Add(Test("A"));
        report.Add(Test("B"));

        Assert.Equal(["A.md", "B.md", "summary.md"], Directory.GetFiles(Folder).Select(Path.GetFileName).Order());
    }

    [Theory]
    [InlineData(0, null, "PASSED")]
    [InlineData(2, null, "PASSED WITH 2 FINDINGS TO INVESTIGATE")]
    [InlineData(2, "failed", "FAILED")]
    public void Result_SaysHowTheTestEnded(int findings, string? error, string expected) =>
        Assert.Equal(expected, Test("A", error,
            Enumerable.Range(0, findings).Select(i => Finding($"A-{i}", FindingLevel.Investigate)).ToArray()).Result);
}
