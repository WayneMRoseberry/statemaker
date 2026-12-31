namespace StateMaker.Tests;

public class MermaidExporterTests
{
    private const string ClassDef =
        "    classDef emphasized stroke:#ff0000,stroke-width:3px,font-weight:bold";

    private static StateMachine Machine()
    {
        var s0 = new State { Variables = { ["step"] = 0 } };
        var s1 = new State { Variables = { ["name"] = "x" }, Attributes = { ["severity"] = "high" } };
        var machine = new StateMachine();
        machine.AddOrUpdateState("S0", s0);
        machine.AddOrUpdateState("S1", s1);
        machine.AddOrUpdateState("S2", new State());
        machine.StartingStateId = "S0";
        machine.Transitions.Add(new Transition("S0", "S1", "Go"));
        machine.Transitions.Add(new Transition("S1", "S2", "Next step"));
        return machine;
    }

    private static string[] Lines(MermaidExportOptions options) =>
        new MermaidExporter(options).Export(Machine()).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    private static readonly string[] DefaultLines =
    {
        "flowchart TD",
        "    S0[\"S0<br />step=0\"]",
        "    S1[\"S1<br />name='x'<br />---<br />severity='high'\"]",
        "    S2[\"S2\"]",
        "    _start_((\" \")) --> S0",
        "    style _start_ fill:#000,stroke:#000,color:#000",
        "    S0 -->|Go| S1",
        "    S1 -->|Next step| S2",
    };

    private static readonly string[] IdOnlyLines =
    {
        "flowchart TD",
        "    S0[\"S0\"]",
        "    S1[\"S1\"]",
        "    S2[\"S2\"]",
        "    _start_((\" \")) --> S0",
        "    style _start_ fill:#000,stroke:#000,color:#000",
        "    S0 -->|Go| S1",
        "    S1 -->|Next step| S2",
    };

    [Fact]
    public void Export_WithoutOptions_IsTheStandardOutput()
    {
        var expected = string.Concat(DefaultLines.Select(l => l + Environment.NewLine));

        Assert.Equal(expected, new MermaidExporter().Export(Machine()));
        Assert.Equal(expected, new MermaidExporter(new MermaidExportOptions()).Export(Machine()));
    }

    [Fact]
    public void Export_StateIdLabelsOnly_LeavesOutVariablesAndAttributes()
    {
        Assert.Equal(IdOnlyLines, Lines(new MermaidExportOptions { StateIdLabelsOnly = true }));
    }

    [Fact]
    public void Export_OvalStates_ChangesOnlyTheStateShape()
    {
        var expected = DefaultLines.ToArray();
        expected[1] = "    S0([\"S0<br />step=0\"])";
        expected[2] = "    S1([\"S1<br />name='x'<br />---<br />severity='high'\"])";
        expected[3] = "    S2([\"S2\"])";

        Assert.Equal(expected, Lines(new MermaidExportOptions { OvalStates = true }));
    }

    [Theory]
    [InlineData("S1", "S1")]
    // Listed in the order of the machine, whatever the order of the set.
    [InlineData("S2 S0", "S0,S2")]
    [InlineData("S1 notInTheMachine", "S1")]
    public void Export_EmphasizedStates_AddsClassAfterStandardOutput(string emphasized, string expectedIds)
    {
        var lines = Lines(new MermaidExportOptions { EmphasizedStateIds = emphasized.Split(' ').ToHashSet() });

        Assert.Equal(DefaultLines.Append(ClassDef).Append($"    class {expectedIds} emphasized"), lines);
    }

    [Theory]
    [InlineData("")]
    [InlineData("notInTheMachine")]
    public void Export_NothingToEmphasize_AddsNoStyles(string emphasized)
    {
        var ids = emphasized.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();

        Assert.Equal(DefaultLines, Lines(new MermaidExportOptions { EmphasizedStateIds = ids }));
    }

    [Fact]
    public void Export_QuoteRuleNames_QuotesAndEscapes()
    {
        var machine = new StateMachine();
        machine.AddOrUpdateState("S0", new State());
        machine.Transitions.Add(new Transition("S0", "S0", "Say(\"a|b\") & <go>"));

        var output = new MermaidExporter(new MermaidExportOptions { QuoteRuleNames = true }).Export(machine);

        Assert.Contains("    S0 -->|\"Say(&quot;a|b&quot;) &amp; &lt;go&gt;\"| S0", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Export_BothSettings_AreCombined()
    {
        var lines = Lines(new MermaidExportOptions
        {
            StateIdLabelsOnly = true,
            EmphasizedStateIds = new HashSet<string> { "S1", "S2" }
        });

        Assert.Equal(IdOnlyLines.Append(ClassDef).Append("    class S1,S2 emphasized"), lines);
    }
}
