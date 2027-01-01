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

    /// <summary>One rule that sets x, which starts at 0.</summary>
    private static string WithRule(string condition, string transformation) => $$"""
        {
          "initialState": { "x": 0 },
          "rules": [ { "name": "Go", "condition": "{{condition}}", "transformations": { "x": "{{transformation}}" } } ]
        }
        """;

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
    [InlineData("""{ "maxStates": 1 }""", 1, false, 50, true)]
    [InlineData("""{ "maxDepth": 1 }""", 100, true, 1, false)]
    public void LoadBuildFile_MissingLimits_GetViewerDefaults(
        string config, int maxStates, bool statesDefault, int maxDepth, bool depthDefault)
    {
        var session = new ViewerSession();

        session.LoadBuildFile("build.json", WithConfig(config));

        var buildFile = session.GetGraph().BuildFile!;
        Assert.Equal(new LimitDto(maxStates, statesDefault), buildFile.MaxStates);
        Assert.Equal(new LimitDto(maxDepth, depthDefault), buildFile.MaxDepth);
    }

    [Theory]
    [InlineData(999, 999, false)]
    [InlineData(1000, 1000, false)]
    [InlineData(1001, 1000, true)]
    [InlineData(int.MaxValue, 1000, true)]
    public void LoadBuildFile_MaxStates_CannotExceedTheViewerMaximum(int inFile, int used, bool capped)
    {
        var session = new ViewerSession();

        session.LoadBuildFile("build.json", WithConfig($$"""{ "maxStates": {{inFile}} }"""));

        Assert.Equal(new LimitDto(used, IsDefault: false, capped), session.GetGraph().BuildFile!.MaxStates);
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
        new object[] { WithConfig("""{ "maxStates": 0 }"""), "'maxStates' must be 1 or more, but is 0." },
        new object[] { WithConfig("""{ "maxStates": -1 }"""), "'maxStates' must be 1 or more, but is -1." },
        new object[] { WithConfig("""{ "maxDepth": 0 }"""), "'maxDepth' must be 1 or more, but is 0." },
        new object[] { WithConfig("""{ "maxDepth": -1 }"""), "'maxDepth' must be 1 or more, but is -1." },
        // Undefined in a condition.
        new object[] { WithRule("x == done", "1"), "Rule 'Go' uses the undefined variable 'done' in 'x == done'."
            + " If you meant text, write it in single quotes: 'done'." },
        // Undefined in a transformation.
        new object[] { WithRule("true", "done"), "Rule 'Go' uses the undefined variable 'done' in 'done'." },
        // Names are case-sensitive.
        new object[] { WithRule("X == 0", "1"), "Rule 'Go' uses the undefined variable 'X' in 'X == 0'." },
        // Inside a function.
        new object[] { WithRule("true", "Max(x, y)"), "Rule 'Go' uses the undefined variable 'y' in 'Max(x, y)'." },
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

    public static IEnumerable<object[]> RefusedLimitsAndVariables() => new[]
    {
        new object[] { WithConfig("""{ "maxStates": 0 }""") },
        new object[] { WithConfig("""{ "maxDepth": -1 }""") },
        new object[] { WithRule("done", "1") },
        new object[] { WithRule("true", "done") },
    };

    [Theory]
    [MemberData(nameof(RefusedLimitsAndVariables))]
    public void LoadBuildFile_BadLimitOrVariable_KeepsBuiltMachineFilterAndBuildFile(string content)
    {
        var session = Built(CountBuild("count < 3"));
        session.LoadFilter("filter.json", """{ "filters": [ { "condition": "count == 1" } ] }""");
        var before = System.Text.Json.JsonSerializer.Serialize(session.GetGraph());

        Assert.Throws<BuildFileLoadException>(() => session.LoadBuildFile("bad.json", content));

        Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(session.GetGraph()));
        Assert.Equal("my.build.json", session.GetGraph().BuildFile!.FileName);
        Assert.Equal("filter.json", session.GetGraph().FilterFileName);
    }

    [Fact]
    public void LoadBuildFile_VariableSetOnlyByALaterRule_Loads()
    {
        var graph = Built("""
            {
              "initialState": { "x": 0 },
              "rules": [
                { "name": "Finish", "condition": "ready == true", "transformations": { "x": "2" } },
                { "name": "Prepare", "condition": "x == 0", "transformations": { "x": "1", "ready": "true" } }
              ]
            }
            """).GetGraph();

        Assert.Equal(new[] { "Prepare", "Finish" }, graph.Transitions.Select(t => t.RuleName).Distinct());
    }

    [Theory]
    [InlineData("x == 'done'", "'other'")]
    [InlineData("Abs(x) < 1", "Max(x, 1)")]
    [InlineData("true", "[x] + 1")]
    public void LoadBuildFile_QuotedTextAndFunctionNames_AreNotVariables(string condition, string transformation)
    {
        var session = new ViewerSession();

        session.LoadBuildFile("build.json", WithRule(condition, transformation));

        Assert.Single(session.GetGraph().BuildFile!.Rules);
    }

    [Fact]
    public void LoadBuildFile_Null_IsAValueAndNotAVariable()
    {
        var graph = Built("""
            {
              "initialState": { "x": null },
              "rules": [ { "name": "Go", "condition": "x == null", "transformations": { "x": "1" } } ]
            }
            """).GetGraph();

        Assert.Equal(new object?[] { null, 1 }, graph.States.Select(s => s.Variables["x"]));
    }

    [Theory]
    [InlineData("done +", "1")]
    [InlineData("true", "done +")]
    public void LoadBuildFile_InvalidSyntax_LoadsAndFailsWhenBuilt(string condition, string transformation)
    {
        var session = new ViewerSession();
        session.LoadBuildFile("build.json", WithRule(condition, transformation));

        var ex = Assert.Throws<BuildFileLoadException>(session.Build);

        Assert.Contains("Invalid syntax", ex.Message, StringComparison.Ordinal);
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

    // ---- Building ----

    /// <summary>Counts up from 0 while the condition holds.</summary>
    private static string CountBuild(string condition, string config = "{}") => $$"""
        {
          "initialState": { "count": 0 },
          "rules": [ { "name": "Count", "condition": "{{condition}}", "transformations": { "count": "count + 1" } } ],
          "config": {{config}}
        }
        """;

    private static ViewerSession Built(string buildJson)
    {
        var session = new ViewerSession();
        session.LoadBuildFile("my.build.json", buildJson);
        session.Build();
        return session;
    }

    [Fact]
    public void Build_ShowsMachineAndKeepsBuildFile()
    {
        var graph = Built(CountBuild("count < 3")).GetGraph();

        Assert.Equal("Machine", graph.View);
        Assert.Equal("my.build-machine.json", graph.ModelFileName);
        Assert.Equal("my.build.json", graph.BuildFile!.FileName);
        Assert.Equal(new[] { "S0", "S1", "S2", "S3" }, graph.States.Select(s => s.Id));
        Assert.Equal(new object?[] { 0, 1, 2, 3 }, graph.States.Select(s => s.Variables["count"]));
        Assert.All(graph.Transitions, t => Assert.Equal("Count", t.RuleName));
        Assert.Equal(3, graph.Transitions.Count);
        Assert.True(graph.States[0].IsStart);
        Assert.Null(graph.BuildNotice);
    }

    [Theory]
    // A limit set in the file is intended, so it is only named.
    [InlineData("""{ "maxStates": 5 }""", 5, "The build stopped at the build file's limit of 5 states.")]
    [InlineData("""{ "maxStates": 1 }""", 1, "The build stopped at the build file's limit of 1 state.")]
    [InlineData("""{ "maxDepth": 4 }""", 5, "The build stopped at the build file's depth limit of 4.")]
    [InlineData("""{ "maxDepth": 200 }""", 100, "The build stopped at the default limit of 100 states."
        + " The machine may be incomplete. To change this, set maxStates in the build file.")]
    [InlineData("""{ "maxStates": 1000 }""", 51, "The build stopped at the default depth limit of 50."
        + " The machine may be incomplete. To change this, set maxDepth in the build file.")]
    // The file cannot raise the viewer's maximum, whatever limits it sets.
    [InlineData("""{ "maxStates": 5000, "maxDepth": 5000 }""", 1000, "The build stopped at the viewer's maximum of"
        + " 1000 states. The machine may be incomplete. Use statemaker.console to build more states.")]
    [InlineData("""{ "maxStates": 1000, "maxDepth": 5000 }""", 1000,
        "The build stopped at the build file's limit of 1000 states.")]
    // No limits: without the defaults this would never finish.
    [InlineData("{}", 51, "The build stopped at the default depth limit of 50."
        + " The machine may be incomplete. To change this, set maxDepth in the build file.")]
    public void Build_CutShort_NamesTheLimit(string config, int states, string notice)
    {
        var graph = Built(CountBuild("true", config)).GetGraph();

        Assert.Equal(states, graph.States.Count);
        Assert.Equal(notice, graph.BuildNotice);
    }

    [Theory]
    [InlineData("""{ "maxStates": 3, "maxDepth": 1 }""",
        "The build stopped at the build file's limit of 3 states and the build file's depth limit of 1.")]
    // Only the default limit comes with advice.
    [InlineData("""{ "maxDepth": 4 }""",
        "The build stopped at the default limit of 100 states and the build file's depth limit of 4."
        + " The machine may be incomplete. To change this, set maxStates in the build file.")]
    public void Build_CutShortByBothLimits_NamesBoth(string config, string notice)
    {
        var graph = Built($$"""
            {
              "initialState": { "n": 0 },
              "rules": [
                { "name": "A", "condition": "true", "transformations": { "n": "n * 10 + 1" } },
                { "name": "B", "condition": "true", "transformations": { "n": "n * 10 + 2" } },
                { "name": "C", "condition": "true", "transformations": { "n": "n * 10 + 3" } }
              ],
              "config": {{config}}
            }
            """).GetGraph();

        Assert.Equal(notice, graph.BuildNotice);
    }

    [Theory]
    [InlineData("""{ "maxStates": 4 }""")]
    [InlineData("""{ "maxDepth": 3 }""")]
    public void Build_CompleteMachineExactlyAtLimit_HasNoNotice(string config)
    {
        Assert.Null(Built(CountBuild("count < 3", config)).GetGraph().BuildNotice);
    }

    [Fact]
    public void Build_NoRules_GivesOnlyTheStartingState()
    {
        var graph = Built("""{ "initialState": { "a": 1 }, "rules": [] }""").GetGraph();

        Assert.Single(graph.States);
        Assert.Empty(graph.Transitions);
        Assert.Null(graph.BuildNotice);
    }

    [Fact]
    public void Build_NoBuildFile_ThrowsAndKeepsModel()
    {
        var session = SessionWithModelAndFilter();

        Assert.Throws<BuildFileLoadException>(session.Build);

        Assert.Equal("machine.json", session.GetGraph().ModelFileName);
        Assert.Equal("filter.json", session.GetGraph().FilterFileName);
    }

    [Theory]
    [InlineData("count +", "Invalid syntax")]
    [InlineData("count + 1", "Expected a boolean result")]
    public void Build_BadCondition_ThrowsAndStaysInRulesView(string condition, string reason)
    {
        var session = new ViewerSession();
        session.LoadBuildFile("build.json", CountBuild(condition));

        var ex = Assert.Throws<BuildFileLoadException>(session.Build);

        Assert.StartsWith("Could not build 'build.json': ", ex.Message, StringComparison.Ordinal);
        Assert.Contains(reason, ex.Message, StringComparison.Ordinal);
        Assert.Equal("Rules", session.GetGraph().View);
        Assert.Null(session.GetGraph().ModelFileName);
    }

    [Fact]
    public void Build_Failure_KeepsPreviousMachineFilterAndNotice()
    {
        var fail = false;
        var session = new ViewerSession((state, rules, config) => fail
            ? throw new ExpressionEvaluationException("x", "Failed on purpose.")
            : new StateMachineBuilder().BuildWithReport(state, rules, config));
        session.LoadBuildFile("build.json", CountBuild("true", """{ "maxStates": 5 }"""));
        session.Build();
        session.LoadFilter("filter.json", """{ "filters": [ { "condition": "count == 2" } ] }""");
        session.SetMode(ViewMode.Hide);
        fail = true;

        Assert.Throws<BuildFileLoadException>(session.Build);

        var graph = session.GetGraph();
        Assert.Equal("Machine", graph.View);
        Assert.Equal("Hide", graph.Mode);
        Assert.Equal(4, graph.States.Count);
        Assert.Equal(5, graph.TotalStateCount);
        Assert.NotNull(graph.BuildNotice);
    }

    [Fact]
    public void Build_Machine_SupportsFiltersAndMermaid()
    {
        var session = Built(CountBuild("count < 3"));

        session.LoadFilter("filter.json", """{ "filters": [ { "condition": "count == 1", "attributes": { "mark": "yes" } } ] }""");
        session.SetMode(ViewMode.ShowOnlyAllPaths);

        var graph = session.GetGraph();
        Assert.Equal(new[] { "S0", "S1" }, graph.States.Select(s => s.Id));
        Assert.Equal("yes", graph.States[1].Attributes["mark"]);
        Assert.Equal("my.build-machine.mmd", session.ExportMermaid().FileName);
    }

    [Fact]
    public void Build_Again_ClearsFilterAndGivesTheSameMachine()
    {
        var session = Built(CountBuild("count < 3"));
        var first = session.OriginalJson;
        session.LoadFilter("filter.json", """{ "filters": [ { "condition": "count == 1", "attributes": { "mark": "yes" } } ] }""");

        session.Build();

        Assert.Null(session.GetGraph().FilterFileName);
        Assert.Equal("ShowAll", session.GetGraph().Mode);
        Assert.Equal(first, session.OriginalJson);
    }

    [Fact]
    public void LoadingAnotherFile_RemovesNotice()
    {
        var session = Built(CountBuild("true"));
        session.LoadBuildFile("build.json", BuildJson);
        Assert.Null(session.GetGraph().BuildNotice);
        Assert.Null(session.GetGraph().ModelFileName);

        session.Build();
        session.LoadModelFromJson("machine.json", ModelJson);
        Assert.Null(session.GetGraph().BuildNotice);
    }

    [Fact]
    public async Task Build_AnotherFileLoadedMeanwhile_DiscardsResult()
    {
        using var started = new ManualResetEventSlim();
        using var finish = new ManualResetEventSlim();
        var session = new ViewerSession((state, rules, config) =>
        {
            started.Set();
            finish.Wait(TimeSpan.FromSeconds(30));
            return new StateMachineBuilder().BuildWithReport(state, rules, config);
        });
        session.LoadBuildFile("first.json", CountBuild("count < 3"));

        var build = Task.Run(session.Build);
        Assert.True(started.Wait(TimeSpan.FromSeconds(30)));
        // Must not wait for the build: it runs outside the session's lock.
        session.LoadBuildFile("second.json", BuildJson);
        finish.Set();

        var ex = await Assert.ThrowsAsync<BuildFileLoadException>(() => build);
        Assert.Contains("'first.json' was discarded", ex.Message, StringComparison.Ordinal);
        Assert.Equal("second.json", session.GetGraph().BuildFile!.FileName);
        Assert.Null(session.GetGraph().ModelFileName);
    }

    // ---- Switching views ----

    private static bool CanShow(ViewerSession session, ViewerView view)
    {
        var before = session.GetGraph().View;
        try
        {
            session.SetView(view);
            Assert.Equal(view.ToString(), session.GetGraph().View);
            return true;
        }
        catch (InvalidOperationException)
        {
            Assert.Equal(before, session.GetGraph().View);
            return false;
        }
    }

    [Fact]
    public void SetView_OnlyAllowsViewsWithContent()
    {
        var session = new ViewerSession();
        Assert.False(CanShow(session, ViewerView.Rules));
        Assert.False(CanShow(session, ViewerView.Machine));

        session.LoadBuildFile("build.json", BuildJson);
        Assert.False(CanShow(session, ViewerView.Machine));
        Assert.True(CanShow(session, ViewerView.Rules));

        session.Build();
        Assert.True(CanShow(session, ViewerView.Rules));
        Assert.True(CanShow(session, ViewerView.Machine));

        session.LoadModelFromJson("machine.json", ModelJson);
        Assert.False(CanShow(session, ViewerView.Rules));
        Assert.True(CanShow(session, ViewerView.Machine));
    }

    [Theory]
    [InlineData(ViewMode.ShowAll)]
    [InlineData(ViewMode.Emphasize)]
    [InlineData(ViewMode.ShowOnlyAllPaths)]
    [InlineData(ViewMode.ShowOnlyShortestPath)]
    [InlineData(ViewMode.Hide)]
    public void SetView_RulesAndBack_ChangesNothingElse(ViewMode mode)
    {
        var session = Built(CountBuild("true", """{ "maxStates": 6 }"""));
        session.LoadFilter("filter.json", """{ "filters": [ { "condition": "count == 2", "attributes": { "mark": "yes" } } ] }""");
        session.SetMode(mode);
        var before = System.Text.Json.JsonSerializer.Serialize(session.GetGraph());

        session.SetView(ViewerView.Rules);
        session.SetView(ViewerView.Machine);

        Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(session.GetGraph()));
        Assert.Contains("filter.json", before, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_FromRulesView_ShowsNewMachine()
    {
        var session = Built(CountBuild("count < 3"));
        session.SetView(ViewerView.Rules);

        session.Build();

        Assert.Equal("Machine", session.GetGraph().View);
    }

    // ---- Saving as JSON ----

    // S1 has an attribute of its own; the filter below adds another to it.
    private const string BranchJson = """
        {
          "startingStateId": "S0",
          "states": {
            "S0": { "x": 0 },
            "S1": { "x": 1, "attributes": { "own": "kept" } },
            "S2": { "x": 2, "ratio": 1.5, "on": true, "none": null, "text": "é \"q\"" }
          },
          "transitions": [
            { "sourceStateId": "S0", "targetStateId": "S1", "ruleName": "A" },
            { "sourceStateId": "S0", "targetStateId": "S2", "ruleName": "B" },
            { "sourceStateId": "S2", "targetStateId": "S2", "ruleName": "Loop" }
          ]
        }
        """;

    private static ViewerSession FilteredSession(ViewMode mode, string condition = "x == 1")
    {
        var session = new ViewerSession();
        session.LoadModelFromJson("machine.json", BranchJson);
        session.LoadFilter("filter.json",
            $$"""{ "filters": [ { "condition": "{{condition}}", "attributes": { "mark": "yes" } } ] }""");
        session.SetMode(mode);
        return session;
    }

    // States with their variables, attributes and start flag, and transitions. Not the match flag, which
    // depends on the filter and is not saved.
    private static string Content(GraphDto graph) => System.Text.Json.JsonSerializer.Serialize(new
    {
        States = graph.States.Select(s => new { s.Id, s.Variables, s.Attributes, s.IsStart }),
        graph.Transitions,
    });

    private static GraphDto Reload(string json)
    {
        var session = new ViewerSession();
        session.LoadModelFromJson("saved.json", json);
        return session.GetGraph();
    }

    [Theory]
    [InlineData(ViewMode.ShowAll)]
    [InlineData(ViewMode.Emphasize)]
    [InlineData(ViewMode.ShowOnlyAllPaths)]
    [InlineData(ViewMode.ShowOnlyShortestPath)]
    [InlineData(ViewMode.Hide)]
    public void ExportJson_Full_IgnoresFilterInEveryMode(ViewMode mode)
    {
        var (fileName, json) = FilteredSession(mode).ExportJson(visibleOnly: false);

        Assert.Equal("machine.json", fileName);
        Assert.Equal(Content(Reload(BranchJson)), Content(Reload(json)));
        Assert.DoesNotContain("mark", json, StringComparison.Ordinal);
        Assert.Contains("kept", json, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(ViewMode.ShowAll, "S0 S1 S2", false)]
    [InlineData(ViewMode.Emphasize, "S0 S1 S2", true)]
    [InlineData(ViewMode.ShowOnlyAllPaths, "S0 S1", true)]
    [InlineData(ViewMode.ShowOnlyShortestPath, "S0 S1", true)]
    [InlineData(ViewMode.Hide, "S0 S2", false)]
    public void ExportJson_Visible_MatchesTheScreenInEveryMode(ViewMode mode, string states, bool hasFilterAttribute)
    {
        var session = FilteredSession(mode);

        var (fileName, json) = session.ExportJson(visibleOnly: true);

        Assert.Equal("machine-filtered.json", fileName);
        var saved = Reload(json);
        Assert.Equal(states.Split(' '), saved.States.Select(s => s.Id));
        Assert.Equal(Content(session.GetGraph()), Content(saved));
        Assert.Equal(hasFilterAttribute, json.Contains("mark", StringComparison.Ordinal));
    }

    [Fact]
    public void ExportJson_FilterHidesEverything_OnlyFullCanBeSaved()
    {
        var session = FilteredSession(ViewMode.Hide, "x >= 0");
        Assert.Empty(session.GetGraph().States);

        Assert.Throws<InvalidOperationException>(() => session.ExportJson(visibleOnly: true));
        Assert.Equal(3, Reload(session.ExportJson(visibleOnly: false).Content).States.Count);
    }

    [Fact]
    public void ExportJson_HiddenStartingState_LoadsAgainWithoutOne()
    {
        var session = FilteredSession(ViewMode.Hide, "x == 0");

        var saved = Reload(session.ExportJson(visibleOnly: true).Content);

        Assert.Equal(new[] { "S1", "S2" }, saved.States.Select(s => s.Id));
        Assert.DoesNotContain(saved.States, s => s.IsStart);
        Assert.Equal("Loop", Assert.Single(saved.Transitions).RuleName);
    }

    [Fact]
    public void ExportJson_BuiltMachine_IsNamedAfterTheBuildFileAndLoadsAgain()
    {
        var session = Built(CountBuild("count < 3"));

        var (fileName, json) = session.ExportJson(visibleOnly: false);

        Assert.Equal("my.build-machine.json", fileName);
        // The machine already is the text that the console's build command writes.
        Assert.Equal(session.OriginalJson, json);
        Assert.Equal(Content(session.GetGraph()), Content(Reload(json)));

        session.LoadFilter("filter.json", """{ "filters": [ { "condition": "count == 1" } ] }""");
        Assert.Equal("my.build-machine-filtered.json", session.ExportJson(visibleOnly: true).FileName);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ExportJson_NoMachine_Throws(bool visibleOnly)
    {
        var session = new ViewerSession();
        Assert.Throws<InvalidOperationException>(() => session.ExportJson(visibleOnly));

        // Rules are shown, but nothing has been built.
        session.LoadBuildFile("build.json", BuildJson);
        Assert.Throws<InvalidOperationException>(() => session.ExportJson(visibleOnly));
    }
}
