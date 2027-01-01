using StateMaker.UITests.Helpers.Walks;

namespace StateMaker.UITests.Tests.Support;

/// <summary>Compares the flowcharts in code with the stories document. Needs no browser, so it always runs.</summary>
public class FlowchartTests
{
    private static string Document { get; } =
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "docs", "view-build-ui-stories.md"));

    public static IEnumerable<object[]> FlowchartIds() => Flowcharts.All.Select(f => new object[] { f.Id });

    [Theory]
    [MemberData(nameof(FlowchartIds))]
    public void FlowchartInCode_IsTheOneInTheDocument(string id)
    {
        var expected = FlowchartReader.Read(Document, id);
        var actual = Flowcharts.All.Single(f => f.Id == id);

        Assert.Equal(expected.Nodes.OrderBy(n => n.Id, StringComparer.Ordinal), actual.Nodes.OrderBy(n => n.Id, StringComparer.Ordinal));
        Assert.Equal(expected.Arrows.Select(a => $"{a}").Order(), actual.Arrows.Select(a => $"{a}").Order());
    }

    // The number of lines with an arrow, counted without the reader, so that the reader cannot overlook any.
    [Theory]
    [InlineData("C1", 25)]
    [InlineData("C2", 29)]
    [InlineData("C3", 37)]
    [InlineData("C4", 22)]
    [InlineData("C5", 34)]
    public void EveryFlowchartInTheDocument_CanBeRead(string id, int arrows)
    {
        var flowchart = FlowchartReader.Read(Document, id);

        Assert.Equal(arrows, flowchart.Arrows.Count);
        Assert.Equal(flowchart.Nodes.Count, flowchart.Nodes.Select(n => n.Id).Distinct().Count());
        Assert.Equal(flowchart.Nodes.Select(n => n.Id).Order(), flowchart.Arrows.SelectMany(a => new[] { a.From, a.To }).Distinct().Order());
        Assert.Single(flowchart.Nodes, n => n.Kind == NodeKind.Start);
        Assert.Single(flowchart.Nodes, n => n.Kind == NodeKind.End);
    }

    [Theory]
    [InlineData("A1 --- D1")]
    [InlineData("class A1 opt")]
    public void UnknownOrInconsistentLine_IsRefused(string line) =>
        Assert.Throws<FormatException>(() => FlowchartReader.Read(
            $"\n### C9: Test\n```mermaid\nflowchart TD\n    S([Start]) --> A1[\"A1: Go\"]\n    {line}\n```", "C9"));
}
