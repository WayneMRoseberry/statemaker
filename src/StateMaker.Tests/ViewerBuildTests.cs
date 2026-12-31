using StateMaker.Viewer;

namespace StateMaker.Tests;

/// <summary>Tests for build files in the viewer.</summary>
public class ViewerBuildTests
{
    private const string BuildJson = """
        {
          "initialState": { "packed": 0, "shipped": 0 },
          "rules": [
            { "name": "Pack", "condition": "packed < 3", "transformations": { "packed": "packed + 1" } },
            { "name": "Ship", "condition": "shipped < packed", "transformations": { "shipped": "shipped + 1", "last": "'ship'" } },
            { "name": "Wait", "condition": "true" }
          ],
          "config": { "maxStates": 1000 }
        }
        """;

    private const string ModelJson = """{ "startingStateId": "S0", "states": { "S0": { "x": 1 }, "S1": { "x": 2 } } }""";
    private const string FilterJson = """{ "filters": [ { "condition": "x == 2" } ] }""";

    private static string WithConfig(string config) =>
        $$"""{ "initialState": {}, "rules": [], "config": {{config}} }""";

    private static ViewerSession SessionWithModelAndFilter()
    {
        var session = new ViewerSession();
        session.LoadModelFromJson("machine.json", ModelJson);
        session.LoadFilter("filter.json", FilterJson);
        return session;
    }

    [Fact]
    public void LoadBuildFile_ShowsRulesInFileOrder_WithoutBuilding()
    {
        var session = new ViewerSession();

        session.LoadBuildFile("build.json", BuildJson);

        var graph = session.GetGraph();
        Assert.Equal("Rules", graph.View);
        Assert.Null(graph.ModelFileName);
        Assert.Empty(graph.States);
        Assert.Equal("build.json", session.BuildFileName);
        Assert.Equal("build.json", graph.BuildFile!.FileName);
        Assert.Equal(new[] { "r0", "r1", "r2" }, graph.BuildFile.Rules.Select(r => r.Id));
        Assert.Equal(new[] { "Pack", "Ship", "Wait" }, graph.BuildFile.Rules.Select(r => r.Name));
        Assert.Equal("shipped < packed", graph.BuildFile.Rules[1].Condition);
        Assert.Equal(
            new[] { new TransformationDto("shipped", "shipped + 1"), new TransformationDto("last", "'ship'") },
            graph.BuildFile.Rules[1].Transformations);
        Assert.Empty(graph.BuildFile.Rules[2].Transformations);
    }

    [Theory]
    [InlineData("{}", 100, true, 50, true)]
    [InlineData("""{ "maxStates": 1000 }""", 1000, false, 50, true)]
    [InlineData("""{ "maxDepth": 200 }""", 100, true, 200, false)]
    [InlineData("""{ "maxStates": 5, "maxDepth": 6 }""", 5, false, 6, false)]
    [InlineData("""{ "maxStates": 100, "maxDepth": 50 }""", 100, false, 50, false)]
    public void LoadBuildFile_MissingLimits_GetViewerDefaults(
        string config, int maxStates, bool statesDefault, int maxDepth, bool depthDefault)
    {
        var session = new ViewerSession();

        session.LoadBuildFile("build.json", WithConfig(config));

        var buildFile = session.GetGraph().BuildFile!;
        Assert.Equal(new LimitDto(maxStates, statesDefault), buildFile.MaxStates);
        Assert.Equal(new LimitDto(maxDepth, depthDefault), buildFile.MaxDepth);
    }

    [Fact]
    public void LoadBuildFile_NoConfig_GetsBothDefaults()
    {
        var file = BuildFile.Parse("build.json", """{ "initialState": {}, "rules": [] }""");

        Assert.Equal(100, file.MaxStates);
        Assert.Equal(50, file.MaxDepth);
        Assert.True(file.IsMaxStatesDefault && file.IsMaxDepthDefault && file.IsExplorationStrategyDefault);
    }

    [Fact]
    public void LoadBuildFile_KeepsInitialStateAndStrategy()
    {
        var file = BuildFile.Parse("build.json", """
            { "initialState": { "a": 7 }, "rules": [], "config": { "explorationStrategy": "DepthFirstSearch" } }
            """);

        Assert.Equal(7, file.InitialState.Variables["a"]);
        Assert.Equal(ExplorationStrategy.DEPTHFIRSTSEARCH, file.ExplorationStrategy);
    }

    [Fact]
    public void GetGraph_BuildFile_HasInitialStateWithTypedValues()
    {
        var session = new ViewerSession();

        session.LoadBuildFile("build.json", """
            { "initialState": { "count": 0, "ratio": 1.5, "active": true, "label": "5", "note": null }, "rules": [] }
            """);

        var expected = new Dictionary<string, object?>
        {
            ["count"] = 0, ["ratio"] = 1.5, ["active"] = true, ["label"] = "5", ["note"] = null,
        };
        Assert.Equal(expected, session.GetGraph().BuildFile!.InitialState);
    }

    [Theory]
    [InlineData("{}", "BreadthFirstSearch", true)]
    [InlineData("""{ "explorationStrategy": "BreadthFirstSearch" }""", "BreadthFirstSearch", false)]
    [InlineData("""{ "explorationStrategy": "DepthFirstSearch" }""", "DepthFirstSearch", false)]
    public void GetGraph_BuildFile_HasExplorationStrategy(string config, string value, bool isDefault)
    {
        var session = new ViewerSession();

        session.LoadBuildFile("build.json", WithConfig(config));

        Assert.Equal(new StrategyDto(value, isDefault), session.GetGraph().BuildFile!.ExplorationStrategy);
    }

    [Fact]
    public void LoadBuildFile_RepeatedRuleNames_AreKeptApart()
    {
        var session = new ViewerSession();

        session.LoadBuildFile("build.json", """
            { "initialState": {}, "rules": [ { "name": "Go", "condition": "true" }, { "name": "Go", "condition": "false" } ] }
            """);

        var rules = session.GetGraph().BuildFile!.Rules;
        Assert.Equal(new[] { "r0", "r1" }, rules.Select(r => r.Id));
        Assert.Equal(new[] { "true", "false" }, rules.Select(r => r.Condition));
    }

    [Fact]
    public void LoadBuildFile_NoRules_Loads()
    {
        var session = new ViewerSession();

        session.LoadBuildFile("build.json", WithConfig("{}"));

        Assert.Equal("Rules", session.GetGraph().View);
        Assert.Empty(session.GetGraph().BuildFile!.Rules);
    }

    [Fact]
    public void LoadBuildFile_RemovesModelAndFilter()
    {
        var session = SessionWithModelAndFilter();

        session.LoadBuildFile("build.json", BuildJson);

        var graph = session.GetGraph();
        Assert.Null(graph.ModelFileName);
        Assert.Equal(0, graph.TotalStateCount);
        Assert.Null(graph.FilterFileName);
        Assert.Equal("ShowAll", graph.Mode);
        Assert.Null(session.OriginalJson);
    }

    [Fact]
    public void LoadBuildFile_ReplacesPreviousBuildFile()
    {
        var session = new ViewerSession();
        session.LoadBuildFile("first.json", BuildJson);

        session.LoadBuildFile("second.json", WithConfig("{}"));

        Assert.Equal("second.json", session.GetGraph().BuildFile!.FileName);
        Assert.Empty(session.GetGraph().BuildFile!.Rules);
    }

    [Fact]
    public void LoadBuildFile_AfterStartupError_ClearsError()
    {
        var session = new ViewerSession();
        session.TryLoadStartupModel("does-not-exist.json", out _);
        Assert.NotNull(session.GetGraph().Error);

        session.LoadBuildFile("build.json", BuildJson);

        Assert.Null(session.GetGraph().Error);
    }

    public static IEnumerable<object[]> BadBuildFiles() => new[]
    {
        new object[] { "", "The file is empty." },
        new object[] { "  \n ", "The file is empty." },
        new object[] { "{ not json", "Invalid JSON at line 1" },
        new object[] { "[]", "not a valid build file" },
        new object[] { "5", "not a valid build file" },
        new object[] { ModelJson, "not a valid build file" },
        new object[] { """{ "rules": [] }""", "'initialState'" },
        new object[] { """{ "initialState": {} }""", "'rules'" },
        new object[] { """{ "initialState": {}, "rules": 5 }""", "not a valid build file" },
        new object[] { """{ "initialState": {}, "rules": [ 5 ] }""", "not a valid build file" },
        new object[] { """{ "initialState": {}, "rules": [ { "condition": "true" } ] }""", "'name'" },
        new object[] { """{ "initialState": {}, "rules": [ { "name": "Go" } ] }""", "'condition'" },
        new object[] { """{ "initialState": {}, "rules": [ { "type": "other", "name": "Go" } ] }""", "Unknown rule type 'other'" },
        new object[] { WithConfig("""{ "explorationStrategy": "Sideways" }"""), "Unknown exploration strategy 'Sideways'" },
        new object[] { WithConfig("""{ "maxStates": 1.5 }"""), "must be whole numbers" },
        new object[] { WithConfig("""{ "maxDepth": 3000000000 }"""), "must be whole numbers" },
        new object[] { WithConfig("""{ "maxStates": "many" }"""), "not a valid build file" },
    };

    [Theory]
    [MemberData(nameof(BadBuildFiles))]
    public void LoadBuildFile_BadContent_ThrowsAndKeepsModelAndFilter(string content, string expectedMessage)
    {
        var session = SessionWithModelAndFilter();

        var ex = Assert.Throws<BuildFileLoadException>(() => session.LoadBuildFile("bad.json", content));

        Assert.Contains(expectedMessage, ex.Message, StringComparison.Ordinal);
        var graph = session.GetGraph();
        Assert.Equal("Machine", graph.View);
        Assert.Null(graph.BuildFile);
        Assert.Equal("machine.json", graph.ModelFileName);
        Assert.Equal("filter.json", graph.FilterFileName);
        Assert.Equal("Emphasize", graph.Mode);
    }

    [Fact]
    public void LoadBuildFile_BadContent_KeepsPreviousBuildFile()
    {
        var session = new ViewerSession();
        session.LoadBuildFile("build.json", BuildJson);

        Assert.Throws<BuildFileLoadException>(() => session.LoadBuildFile("bad.json", "{}"));

        Assert.Equal("build.json", session.GetGraph().BuildFile!.FileName);
        Assert.Equal("Rules", session.GetGraph().View);
    }

    [Theory]
    [InlineData("custom")]
    [InlineData("Custom")]
    public void LoadBuildFile_CustomRule_IsRefusedWithoutLoadingTheAssembly(string type)
    {
        // The DLL does not exist, so trying to load it would give "Failed to load assembly".
        var content = $$"""
            {
              "initialState": {},
              "rules": [
                { "name": "Go", "condition": "true" },
                { "type": "{{type}}", "assemblyPath": "does-not-exist.dll", "className": "MyRule" }
              ]
            }
            """;

        var ex = Assert.Throws<BuildFileLoadException>(() => new ViewerSession().LoadBuildFile("build.json", content));

        Assert.Contains("Custom rules are not supported in the viewer", ex.Message, StringComparison.Ordinal);
        Assert.Contains("statemaker.console", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LoadModel_RemovesBuildFile_AndShowsMachine()
    {
        var session = new ViewerSession();
        session.LoadBuildFile("build.json", BuildJson);

        session.LoadModelFromJson("machine.json", ModelJson);

        var graph = session.GetGraph();
        Assert.Null(graph.BuildFile);
        Assert.Equal("Machine", graph.View);
        Assert.Equal("machine.json", graph.ModelFileName);
    }

    [Fact]
    public void LoadModel_Failure_KeepsBuildFile()
    {
        var session = new ViewerSession();
        session.LoadBuildFile("build.json", BuildJson);

        Assert.Throws<ModelLoadException>(() => session.LoadModelFromJson("bad.json", "{}"));

        Assert.Equal("build.json", session.GetGraph().BuildFile!.FileName);
        Assert.Equal("Rules", session.GetGraph().View);
    }
}
