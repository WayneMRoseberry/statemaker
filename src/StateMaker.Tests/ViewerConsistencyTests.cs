using System.Text.Json;
using StateMaker.Viewer;

namespace StateMaker.Tests;

/// <summary>
/// Runs on its own, after the test classes that run in parallel: these tests keep the processor
/// busy for seconds, and <see cref="TestBatteryTests"/> fails when its builds are slowed down.
/// </summary>
[CollectionDefinition(nameof(ViewerConsistencyTests), DisableParallelization = true)]
public class ViewerConsistencyTestGroup
{
}

/// <summary>
/// Checks that the viewer shows the same results as <c>statemaker.console filter</c>, for every
/// sample model with every sample filter.
/// </summary>
[Collection(nameof(ViewerConsistencyTests))]
public class ViewerConsistencyTests
{
    private static readonly string SampleDirectory = Path.Combine(AppContext.BaseDirectory, "sampledata");

    /// <summary>Samples that are invalid on purpose.</summary>
    private static readonly string[] InvalidModels =
        { "machine_empty_states.json", "machine_invalid_nonexistent_nodes_in_transitions.json" };

    private static IEnumerable<string> SampleFiles(string pattern) =>
        Directory.EnumerateFiles(SampleDirectory, pattern).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal);

    public static IEnumerable<object[]> ValidModels() =>
        SampleFiles("machine_*.json").Except(InvalidModels).Select(f => new object[] { f });

    public static IEnumerable<object[]> InvalidModelFiles() => InvalidModels.Select(f => new object[] { f });

    private static string PathTo(string fileName) => Path.Combine(SampleDirectory, fileName);

    private static ViewerSession SessionWith(string modelFile)
    {
        var session = new ViewerSession();
        session.LoadModelFromFile(PathTo(modelFile));
        return session;
    }

    /// <summary>Loads the filter; returns false if the viewer refuses it.</summary>
    private static bool TryLoadFilter(ViewerSession session, string filterFile)
    {
        try
        {
            session.LoadFilter(filterFile, File.ReadAllText(PathTo(filterFile)));
            return true;
        }
        catch (FilterLoadException)
        {
            return false;
        }
    }

    /// <summary>Output of the console's filter command, or null if the command fails.</summary>
    private static JsonElement? ConsoleFilter(string modelFile, string filterFile, bool list)
    {
        using var writer = new StringWriter();
        try
        {
            new FilterCommand().Execute(PathTo(modelFile), PathTo(filterFile), null, "json", writer, list);
        }
        catch (Exception ex) when (ex is InvalidOperationException or JsonParseException or ExpressionEvaluationException)
        {
            return null;
        }
        using var document = JsonDocument.Parse(writer.ToString());
        return document.RootElement.Clone();
    }

    private static List<string> Sorted(IEnumerable<string> items) => items.Order(StringComparer.Ordinal).ToList();

    private static string Text(StateDto state) =>
        $"{state.Id} start={state.IsStart} {ValuesText(state.Variables)} | {ValuesText(state.Attributes)}";

    private static string ValuesText(IReadOnlyDictionary<string, object?> values) =>
        string.Join(", ", values.Select(v => $"{v.Key}={v.Value ?? "null"}:{v.Value?.GetType().Name}"));

    private static string Text(TransitionDto t) => $"{t.Source} -{t.RuleName}-> {t.Target}";

    [Theory]
    [MemberData(nameof(ValidModels))]
    public void MatchingStates_EqualConsoleFilterList(string modelFile)
    {
        var compared = 0;
        foreach (var filterFile in SampleFiles("filter_*.json"))
        {
            var expected = ConsoleFilter(modelFile, filterFile, list: true);
            var session = SessionWith(modelFile);

            Assert.True(expected.HasValue == TryLoadFilter(session, filterFile),
                $"Only one of the console and the viewer accepts {filterFile} on {modelFile}.");
            if (expected is null)
                continue;

            var graph = session.GetGraph();
            var expectedIds = expected.Value.EnumerateArray().Select(s => s.GetProperty("stateId").GetString()!).ToList();

            Assert.Equal(Sorted(expectedIds), Sorted(graph.States.Where(s => s.IsMatch).Select(s => s.Id)));
            Assert.Equal(expectedIds.Count, graph.MatchedCount);
            compared++;
        }
        Assert.True(compared > 0, "No filter could be compared.");
    }

    [Theory]
    [MemberData(nameof(ValidModels))]
    public void ShowOnlyAllPaths_EqualsConsoleFilterOutput(string modelFile)
    {
        var compared = 0;
        foreach (var filterFile in SampleFiles("filter_*.json"))
        {
            var expected = ConsoleFilter(modelFile, filterFile, list: false);
            if (expected is null)
                continue;

            var session = SessionWith(modelFile);
            Assert.True(TryLoadFilter(session, filterFile));
            session.SetMode(ViewMode.ShowOnlyAllPaths);
            var graph = session.GetGraph();

            var start = expected.Value.GetProperty("startingStateId").GetString();
            Assert.Equal(Sorted(expected.Value.GetProperty("states").EnumerateObject().Select(s => s.Name)),
                Sorted(graph.States.Select(s => s.Id)));
            Assert.Equal(start, graph.States.SingleOrDefault(s => s.IsStart)?.Id);
            // Kept as a list, so that several transitions between the same states are counted.
            Assert.Equal(
                Sorted(expected.Value.GetProperty("transitions").EnumerateArray().Select(t =>
                    $"{t.GetProperty("sourceStateId").GetString()} -{t.GetProperty("ruleName").GetString()}-> "
                    + t.GetProperty("targetStateId").GetString())),
                Sorted(graph.Transitions.Select(Text)));
            compared++;
        }
        Assert.True(compared > 0, "No filter could be compared.");
    }

    [Theory]
    [MemberData(nameof(ValidModels))]
    public void ShowAll_AfterAnyMode_ShowsTheOriginalModel(string modelFile)
    {
        var original = SessionWith(modelFile).GetGraph();

        foreach (var filterFile in SampleFiles("filter_*.json"))
        {
            var session = SessionWith(modelFile);
            if (!TryLoadFilter(session, filterFile))
                continue;

            foreach (var mode in Enum.GetValues<ViewMode>())
            {
                session.SetMode(mode);
                session.SetMode(ViewMode.ShowAll);
                var graph = session.GetGraph();

                // In order: the order of states and transitions affects how the graph is drawn.
                Assert.Equal(original.States.Select(Text), graph.States.Select(Text));
                Assert.Equal(original.Transitions, graph.Transitions);
                Assert.DoesNotContain(graph.States, s => s.IsMatch);
            }
        }
    }

    [Theory]
    [MemberData(nameof(ValidModels))]
    public void SampleModel_LoadsCompletely(string modelFile)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(PathTo(modelFile)));

        var graph = SessionWith(modelFile).GetGraph();

        Assert.Null(graph.Error);
        Assert.Equal(document.RootElement.GetProperty("states").EnumerateObject().Select(s => s.Name),
            graph.States.Select(s => s.Id));
        Assert.Equal(document.RootElement.GetProperty("transitions").GetArrayLength(), graph.Transitions.Count);
    }

    [Theory]
    [MemberData(nameof(InvalidModelFiles))]
    public void SampleModel_InvalidOnPurpose_IsRejected(string modelFile)
    {
        Assert.Throws<ModelLoadException>(() => SessionWith(modelFile));
    }
}
