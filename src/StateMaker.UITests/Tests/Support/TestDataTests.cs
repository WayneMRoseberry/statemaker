using StateMaker.UITests.Helpers;
using StateMaker.Viewer;

namespace StateMaker.UITests.Tests.Support;

/// <summary>
/// Compares the facts about the test files with the viewer. The facts do not come from the
/// product, so a difference is a mistake in the facts or a fault in the product. These tests
/// need no browser, so they always run.
/// </summary>
public sealed class TestDataTests : IDisposable
{
    private readonly TestFiles _files = new();

    public void Dispose() => _files.Dispose();

    // Returns the message when the file is refused.
    private static string? Load(Action<string, string> load, string path)
    {
        try
        {
            load(Path.GetFileName(path), File.ReadAllText(path));
            return null;
        }
        catch (Exception ex) when (ex is ModelLoadException or FilterLoadException or BuildFileLoadException)
        {
            return ex.Message;
        }
    }

    [Fact]
    public void MachinePool_AgreesWithTheViewer() =>
        Assert.All(MachineFile.CreatePool(_files), machine =>
        {
            var session = new ViewerSession();
            Assert.Equal(machine.IsValid, Load(session.LoadModelFromJson, machine.FullPath) is null);
            var graph = session.GetGraph();
            Assert.Equal((machine.StateCount, machine.TransitionCount), (graph.TotalStateCount, graph.TotalTransitionCount));
        });

    [Fact]
    public void FilterPool_AgreesWithTheViewer_ForEveryMachine()
    {
        var filters = FilterFileData.CreatePool();
        var refused = 0;
        Assert.All(MachineFile.CreatePool(_files).Where(m => m.IsValid), machine => Assert.All(filters, filter =>
        {
            var session = new ViewerSession();
            session.LoadModelFromJson(machine.FileName, File.ReadAllText(machine.FullPath));
            var expected = filter.FindMatches(machine.Content!);

            var error = Load(session.LoadFilter, filter.FullPath);

            Assert.True(expected is null == error is not null, $"{filter.FileName} on {machine.FileName}: {error}");
            Assert.Equal(expected ?? [], session.GetGraph().States.Where(s => s.IsMatch).Select(s => s.Id));
            if (filter.IsValid && expected is null)
                refused++;
        }));
        Assert.NotEqual(0, refused);
    }

    [Fact]
    public void BuildPool_AgreesWithTheViewer() =>
        Assert.All(BuildFileData.CreatePool(_files), file =>
        {
            var session = new ViewerSession();
            var error = Load(session.LoadBuildFile, file.FullPath);
            Assert.Equal(file.IsValid, error is null);
            if (file.Content is not null)
            {
                var loaded = session.GetGraph().BuildFile!;
                Assert.Equal(file.Content.Rules.Select(r => (r.Name, r.Condition)), loaded.Rules.Select(r => (r.Name, r.Condition)));
                Assert.Equal(file.Content.InitialState.Keys, loaded.InitialState.Keys);
                error = Record.Exception(session.Build)?.Message;
            }

            Assert.Equal(file.CanBeBuilt, error is null);
            if (file.Outcome is null)
            {
                Assert.Contains(file.ExpectedError!, error, StringComparison.Ordinal);
                return;
            }

            var graph = session.GetGraph();
            Assert.Equal((file.Outcome.StateCount, file.Outcome.TransitionCount), (graph.TotalStateCount, graph.TotalTransitionCount));
            var notice = graph.BuildNotice ?? "";
            Assert.Equal(file.Outcome.ReachesMaxDepth, notice.Contains("depth limit of", StringComparison.Ordinal));
            Assert.Equal(file.Outcome.ReachesMaxStates,
                notice.Contains(" states.", StringComparison.Ordinal) || notice.Contains("1 state.", StringComparison.Ordinal));
        });

    /// <summary>The expected words are written by hand, so the viewer's own words must agree with them.</summary>
    [Fact]
    public void PlainWordsOfTheBuildPool_AgreeWithTheViewer() =>
        Assert.All(BuildFileData.CreatePool(_files).Append(_files.BuildWithRulesOfTheSameName())
            .Append(_files.BuildWithRuleWithoutTransformations()).Append(_files.BuildWithLongCondition())
            .Append(_files.BuildThatReachesBothLimits()).Where(f => f.IsValid), file =>
        {
            var session = new ViewerSession();
            session.LoadBuildFile(file.FileName, File.ReadAllText(file.FullPath));
            Assert.Equal(
                file.Content!.Rules.Select(PlainWords.OfRule),
                session.GetGraph().BuildFile!.Rules.Select(r => string.Join('\n', [r.Name, "", $"When: {r.Editing!.ConditionText}",
                    .. r.Editing.ChangeTexts.DefaultIfEmpty("No transformations")])));
        });

    [Fact]
    public void Pools_HaveTheSameOrderEveryTime()
    {
        using var others = new TestFiles();

        Assert.Equal(MachineFile.CreatePool(_files).Select(f => f.FileName), MachineFile.CreatePool(others).Select(f => f.FileName));
        Assert.Equal(BuildFileData.CreatePool(_files).Select(f => f.FileName), BuildFileData.CreatePool(others).Select(f => f.FileName));
        Assert.Equal(BuildFileData.CreatePool(_files).Count, BuildFileData.CreatePool(_files).Select(f => f.FileName).Distinct().Count());
    }

    [Fact]
    public void Dispose_DeletesTheFolder()
    {
        var files = new TestFiles();
        File.WriteAllText(files.NewSavePath("a.json"), "");
        Assert.NotEqual(files.NewSavePath("a.json"), files.NewSavePath("a.json"));

        files.Dispose();

        Assert.False(Directory.Exists(files.Folder));
    }

    [Fact]
    public void ParseMermaid_ReadsNamesAndRefusesUnknownLines()
    {
        const string Chart = """
            flowchart TD
                S0(["S0"])
                S1(["S1"])
                _start_((" ")) --> S0
                style _start_ fill:#000,stroke:#000,color:#000
                S0 -->|"a &lt; &quot;b&quot; | c"| S1
                classDef emphasized stroke:#ff0000,stroke-width:3px,font-weight:bold
                class S0,S1 emphasized
            """;

        var content = SavedFiles.ParseMermaid(Chart);

        Assert.Equal(["S0", "S1"], content.StateIds);
        Assert.Equal("S0", content.StartingStateId);
        Assert.Equal([new("S0", "S1", "a < \"b\" | c")], content.Transitions);
        Assert.Equal(["S0", "S1"], content.EmphasizedStateIds);
        Assert.Throws<FormatException>(() => SavedFiles.ParseMermaid(Chart + "\n    S0 --- S1"));
    }
}
