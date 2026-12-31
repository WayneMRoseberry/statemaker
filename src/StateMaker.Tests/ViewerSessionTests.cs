using StateMaker.Viewer;

namespace StateMaker.Tests;

public class ViewerSessionTests
{
    private static string SamplePath(string fileName) =>
        Path.Combine(AppContext.BaseDirectory, "sampledata", fileName);

    private const string SmallModelJson = """
        {
          "startingStateId": "S0",
          "states": {
            "S0": { "name": "start", "count": 0, "active": true, "ratio": 1.5, "note": null },
            "S1": { "name": "next", "count": 1, "active": false, "ratio": 2.5, "note": "x",
                    "attributes": { "severity": "high" } }
          },
          "transitions": [
            { "sourceStateId": "S0", "targetStateId": "S1", "ruleName": "Go" },
            { "sourceStateId": "S0", "targetStateId": "S1", "ruleName": "Jump" },
            { "sourceStateId": "S1", "targetStateId": "S1", "ruleName": "Stay" }
          ]
        }
        """;

    private static string WriteTempModel(string content)
    {
        var path = Path.Combine(Path.GetTempPath(), $"viewer_{Guid.NewGuid():N}.json");
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public void GetGraph_NoModelLoaded_ReturnsEmptyGraph()
    {
        var session = new ViewerSession();

        var graph = session.GetGraph();

        Assert.Null(graph.ModelFileName);
        Assert.Empty(graph.States);
        Assert.Empty(graph.Transitions);
        Assert.Equal(0, graph.TotalStateCount);
        Assert.Null(session.OriginalJson);
    }

    [Fact]
    public void LoadModelFromFile_SampleModel_StoresFileNameAndJson()
    {
        var path = SamplePath("machine_cart_3options_select_buy.json");
        var session = new ViewerSession();

        session.LoadModelFromFile(path);

        Assert.Equal("machine_cart_3options_select_buy.json", session.ModelFileName);
        Assert.Equal(File.ReadAllText(path), session.OriginalJson);
    }

    [Fact]
    public void GetGraph_SampleModel_HasAllStatesAndTransitions()
    {
        var session = new ViewerSession();
        session.LoadModelFromFile(SamplePath("machine_cart_3options_select_buy.json"));

        var graph = session.GetGraph();

        Assert.Equal("machine_cart_3options_select_buy.json", graph.ModelFileName);
        Assert.Equal(9, graph.States.Count);
        Assert.Equal(10, graph.Transitions.Count);
        Assert.Equal(9, graph.VisibleStateCount);
        Assert.Equal(9, graph.TotalStateCount);
        Assert.Equal(10, graph.VisibleTransitionCount);
        Assert.Equal(10, graph.TotalTransitionCount);
        Assert.Equal(0, graph.MatchedCount);
        Assert.Single(graph.States, s => s.IsStart);
        Assert.True(graph.States.Single(s => s.Id == "S0").IsStart);
        Assert.Contains(graph.Transitions, t => t.Source == "S0" && t.Target == "S1" && t.RuleName == "present options");
    }

    [Fact]
    public void GetGraph_StartStateFlag_OnlyOnStartingState()
    {
        var path = WriteTempModel(SmallModelJson);
        try
        {
            var session = new ViewerSession();
            session.LoadModelFromFile(path);

            var graph = session.GetGraph();

            Assert.True(graph.States.Single(s => s.Id == "S0").IsStart);
            Assert.False(graph.States.Single(s => s.Id == "S1").IsStart);
            Assert.All(graph.States, s => Assert.False(s.IsMatch));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void GetGraph_Transitions_KeepRuleNamesAndUniqueIds()
    {
        var path = WriteTempModel(SmallModelJson);
        try
        {
            var session = new ViewerSession();
            session.LoadModelFromFile(path);

            var graph = session.GetGraph();

            Assert.Equal(new[] { "Go", "Jump", "Stay" }, graph.Transitions.Select(t => t.RuleName));
            Assert.Equal(3, graph.Transitions.Select(t => t.Id).Distinct().Count());
            var loop = graph.Transitions.Single(t => t.RuleName == "Stay");
            Assert.Equal("S1", loop.Source);
            Assert.Equal("S1", loop.Target);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void GetGraph_Variables_KeepNamesAndTypedValues()
    {
        var path = WriteTempModel(SmallModelJson);
        try
        {
            var session = new ViewerSession();
            session.LoadModelFromFile(path);

            var s0 = session.GetGraph().States.Single(s => s.Id == "S0");

            Assert.Equal(5, s0.Variables.Count);
            Assert.Equal("start", s0.Variables["name"]);
            Assert.Equal(0, s0.Variables["count"]);
            Assert.Equal(true, s0.Variables["active"]);
            Assert.Equal(1.5, s0.Variables["ratio"]);
            Assert.Null(s0.Variables["note"]);
            Assert.Empty(s0.Attributes);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void GetGraph_Attributes_SeparateFromVariables()
    {
        var path = WriteTempModel(SmallModelJson);
        try
        {
            var session = new ViewerSession();
            session.LoadModelFromFile(path);

            var s1 = session.GetGraph().States.Single(s => s.Id == "S1");

            Assert.False(s1.Variables.ContainsKey("attributes"));
            Assert.Equal("high", s1.Attributes["severity"]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void GetGraph_ReturnsCopies_ModelNotChangedByCaller()
    {
        var path = WriteTempModel(SmallModelJson);
        try
        {
            var session = new ViewerSession();
            session.LoadModelFromFile(path);

            var first = session.GetGraph().States.Single(s => s.Id == "S0");
            ((Dictionary<string, object?>)first.Variables)["name"] = "changed";

            var second = session.GetGraph().States.Single(s => s.Id == "S0");
            Assert.Equal("start", second.Variables["name"]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void LoadModelFromFile_MissingFile_ThrowsAndKeepsNoModel()
    {
        var session = new ViewerSession();

        Assert.Throws<FileNotFoundException>(() =>
            session.LoadModelFromFile(SamplePath("does_not_exist.json")));
        Assert.Empty(session.GetGraph().States);
    }

    [Fact]
    public void LoadModelFromFile_InvalidModel_ThrowsAndKeepsPreviousModel()
    {
        var session = new ViewerSession();
        session.LoadModelFromFile(SamplePath("machine_cart_3options_select_buy.json"));
        var path = WriteTempModel("{ \"notStates\": {} }");
        try
        {
            Assert.Throws<ModelLoadException>(() => session.LoadModelFromFile(path));

            Assert.Equal("machine_cart_3options_select_buy.json", session.ModelFileName);
            Assert.Equal(9, session.GetGraph().States.Count);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void LoadModelFromJson_SecondModel_ReplacesFirst()
    {
        var session = new ViewerSession();
        session.LoadModelFromFile(SamplePath("machine_cart_3options_select_buy.json"));

        session.LoadModelFromJson("small.json", SmallModelJson);

        var graph = session.GetGraph();
        Assert.Equal("small.json", graph.ModelFileName);
        Assert.Equal(SmallModelJson, session.OriginalJson);
        Assert.Equal(new[] { "S0", "S1" }, graph.States.Select(s => s.Id));
        Assert.Equal(3, graph.Transitions.Count);
    }

    [Theory]
    [InlineData("", "The file is empty.")]
    [InlineData("  \n ", "The file is empty.")]
    [InlineData("{ not json", "Invalid JSON at line 1")]
    [InlineData("[]", "not a valid state machine")]
    [InlineData("5", "not a valid state machine")]
    [InlineData("""{ "filters": [] }""", "must contain a 'states' object")]
    [InlineData("""{ "states": [] }""", "not a valid state machine")]
    [InlineData("""{ "states": { "S0": 1 } }""", "not a valid state machine")]
    [InlineData("""{ "startingStateId": "S9", "states": { "S0": {} } }""", "S9")]
    [InlineData("""{ "states": { "S0": {} }, "transitions": {} }""", "not a valid state machine")]
    [InlineData("""{ "states": { "S0": {} }, "transitions": [ {} ] }""", "not a valid state machine")]
    [InlineData("""{ "states": { "S0": {} }, "transitions": [ { "sourceStateId": "S0", "targetStateId": "S7", "ruleName": "Go" } ] }""",
        "Transition 'Go' refers to state 'S7'")]
    public void LoadModelFromJson_BadContent_ThrowsAndKeepsPreviousModel(string content, string expectedMessage)
    {
        var session = new ViewerSession();
        session.LoadModelFromJson("small.json", SmallModelJson);

        var ex = Assert.Throws<ModelLoadException>(() => session.LoadModelFromJson("bad.json", content));

        Assert.Contains(expectedMessage, ex.Message, StringComparison.Ordinal);
        var graph = session.GetGraph();
        Assert.Equal("small.json", graph.ModelFileName);
        Assert.Equal(SmallModelJson, session.OriginalJson);
        Assert.Equal(2, graph.States.Count);
        Assert.Null(graph.Error);
    }

    [Fact]
    public void TryLoadStartupModel_MissingFile_ReportsErrorOnGraph()
    {
        var path = SamplePath("does_not_exist.json");
        var session = new ViewerSession();

        Assert.False(session.TryLoadStartupModel(path, out var error));

        Assert.Equal($"Could not load '{path}': The file was not found.", error);
        var graph = session.GetGraph();
        Assert.Equal(error, graph.Error);
        Assert.Null(graph.ModelFileName);
        Assert.Empty(graph.States);
    }

    [Theory]
    [InlineData("machine_empty_states.json")]
    [InlineData("machine_invalid_nonexistent_nodes_in_transitions.json")]
    public void TryLoadStartupModel_InvalidModel_ReportsErrorOnGraph(string fileName)
    {
        var session = new ViewerSession();

        Assert.False(session.TryLoadStartupModel(SamplePath(fileName), out var error));

        Assert.Contains("not a valid state machine", error, StringComparison.Ordinal);
        Assert.Equal(error, session.GetGraph().Error);
    }

    [Fact]
    public void TryLoadStartupModel_ValidModel_LoadsWithoutError()
    {
        var session = new ViewerSession();

        Assert.True(session.TryLoadStartupModel(SamplePath("machine_loopback1.json"), out var error));

        Assert.Null(error);
        Assert.Null(session.GetGraph().Error);
        Assert.Equal("machine_loopback1.json", session.ModelFileName);
    }

    [Fact]
    public void LoadModelFromJson_AfterStartupError_ClearsError()
    {
        var session = new ViewerSession();
        session.TryLoadStartupModel(SamplePath("does_not_exist.json"), out _);

        Assert.Throws<ModelLoadException>(() => session.LoadModelFromJson("bad.json", "{}"));
        Assert.NotNull(session.GetGraph().Error);

        session.LoadModelFromJson("small.json", SmallModelJson);
        Assert.Null(session.GetGraph().Error);
    }

    // ---- Filters ----

    // Matches S1 of SmallModelJson.
    private const string CountFilterJson =
        """{ "filters": [ { "condition": "count > 0", "attributes": { "tag": "late" } } ] }""";

    // Matches S0 of SmallModelJson.
    private const string NameFilterJson =
        """{ "filters": [ { "condition": "name == 'start'", "attributes": { "tag": "first" } } ] }""";

    private static ViewerSession SessionWithFilter()
    {
        var session = new ViewerSession();
        session.LoadModelFromJson("small.json", SmallModelJson);
        session.LoadFilter("count.json", CountFilterJson);
        return session;
    }

    private static string[] MatchedIds(ViewerSession session) =>
        session.GetGraph().States.Where(s => s.IsMatch).Select(s => s.Id).ToArray();

    private static void AssertNoFilter(ViewerSession session)
    {
        var graph = session.GetGraph();
        Assert.Null(session.FilterFileName);
        Assert.Null(graph.FilterFileName);
        Assert.Equal(ViewMode.ShowAll, session.Mode);
        Assert.Equal("ShowAll", graph.Mode);
        Assert.Equal(0, graph.MatchedCount);
        Assert.All(graph.States, s => Assert.False(s.IsMatch));
        Assert.All(graph.States, s => Assert.False(s.Attributes.ContainsKey("tag")));
    }

    [Fact]
    public void LoadFilter_FirstFilter_EmphasizesMatches()
    {
        var session = SessionWithFilter();

        var graph = session.GetGraph();
        Assert.Equal("count.json", graph.FilterFileName);
        Assert.Equal("Emphasize", graph.Mode);
        Assert.Equal(1, graph.MatchedCount);
        Assert.Equal(new[] { "S1" }, MatchedIds(session));
        Assert.Equal(2, graph.VisibleStateCount);
        Assert.Equal(2, graph.TotalStateCount);
        Assert.Equal(3, graph.VisibleTransitionCount);
        Assert.True(graph.States.Single(s => s.Id == "S0").IsStart);

        var s1 = graph.States.Single(s => s.Id == "S1");
        Assert.Equal("late", s1.Attributes["tag"]);
        Assert.Equal("high", s1.Attributes["severity"]);
        Assert.Empty(graph.States.Single(s => s.Id == "S0").Attributes);
    }

    [Fact]
    public void LoadFilter_SecondFilter_ReplacesFirstAndKeepsMode()
    {
        var session = SessionWithFilter();
        session.SetMode(ViewMode.ShowAll);

        session.LoadFilter("name.json", NameFilterJson);

        Assert.Equal("name.json", session.FilterFileName);
        Assert.Equal(ViewMode.ShowAll, session.Mode);
        Assert.Empty(MatchedIds(session));

        session.SetMode(ViewMode.Emphasize);
        Assert.Equal(new[] { "S0" }, MatchedIds(session));
        Assert.False(session.GetGraph().States.Single(s => s.Id == "S1").Attributes.ContainsKey("tag"));
    }

    [Theory]
    [InlineData(ViewMode.Emphasize)]
    [InlineData(ViewMode.ShowAll)]
    public void LoadFilter_BadFilter_KeepsPreviousFilterAndMode(ViewMode mode)
    {
        var badFilters = new (string Content, string Expected)[]
        {
            ("", "The file is empty."),
            ("{ not json", "Invalid JSON at line 1"),
            ("[]", "not a valid filter definition"),
            ("""{ "states": {} }""", "must contain a 'filters' array"),
            ("""{ "filters": [ { "attributes": {} } ] }""", "must contain a 'condition' field"),
            ("""{ "filters": [ { "condition": 5 } ] }""", "not a valid filter definition"),
            ("""{ "filters": [ { "condition": "missing == 1" } ] }""", "Undefined parameter"),
        };
        var session = SessionWithFilter();
        session.SetMode(mode);

        foreach (var (content, expected) in badFilters)
        {
            var ex = Assert.Throws<FilterLoadException>(() => session.LoadFilter("bad.json", content));

            Assert.Contains(expected, ex.Message, StringComparison.Ordinal);
            Assert.Equal("count.json", session.FilterFileName);
            Assert.Equal(mode, session.Mode);
        }

        session.SetMode(ViewMode.Emphasize);
        Assert.Equal(new[] { "S1" }, MatchedIds(session));
    }

    [Fact]
    public void GetGraph_FilterRules_ShownInEveryModeUntilCleared()
    {
        var session = new ViewerSession();
        session.LoadModelFromJson("small.json", SmallModelJson);
        Assert.Null(session.GetGraph().FilterRules);

        session.LoadFilter("two.json", """
            { "filters": [
                { "condition": "count  >= 0", "attributes": { "tag": "any", "level": 2 } },
                { "condition": "count > 0" } ] }
            """);

        foreach (var mode in new[] { ViewMode.Emphasize, ViewMode.ShowAll })
        {
            session.SetMode(mode);
            var rules = session.GetGraph().FilterRules;
            Assert.NotNull(rules);
            Assert.Equal(new[] { "count  >= 0", "count > 0" }, rules.Select(r => r.Condition));
            Assert.Equal(new[] { 2, 1 }, rules.Select(r => r.MatchCount));
            Assert.Equal("any", rules[0].Attributes["tag"]);
            Assert.Equal(2, rules[0].Attributes["level"]);
            Assert.Empty(rules[1].Attributes);
        }

        session.ClearFilter();
        Assert.Null(session.GetGraph().FilterRules);
    }

    [Fact]
    public void GetGraph_FilterWithNoRules_HasEmptyRuleList()
    {
        var session = new ViewerSession();
        session.LoadModelFromJson("small.json", SmallModelJson);

        session.LoadFilter("empty.json", """{ "filters": [] }""");

        var rules = session.GetGraph().FilterRules;
        Assert.NotNull(rules);
        Assert.Empty(rules);
    }

    [Fact]
    public void LoadFilter_NoModel_Throws()
    {
        var session = new ViewerSession();

        Assert.Throws<FilterLoadException>(() => session.LoadFilter("count.json", CountFilterJson));
        Assert.Null(session.FilterFileName);
    }

    [Fact]
    public void LoadFilter_NoMatches_LoadsWithZeroMatched()
    {
        var session = new ViewerSession();
        session.LoadModelFromJson("small.json", SmallModelJson);

        session.LoadFilter("none.json", """{ "filters": [ { "condition": "count > 99" } ] }""");

        var graph = session.GetGraph();
        Assert.Equal("none.json", graph.FilterFileName);
        Assert.Equal(0, graph.MatchedCount);
        Assert.Equal(2, graph.VisibleStateCount);
    }

    [Fact]
    public void SetMode_ShowAllAndBack_KeepsFilterLoaded()
    {
        var session = SessionWithFilter();

        session.SetMode(ViewMode.ShowAll);
        var graph = session.GetGraph();
        Assert.Equal("count.json", graph.FilterFileName);
        Assert.Equal(0, graph.MatchedCount);
        Assert.False(graph.States.Single(s => s.Id == "S1").Attributes.ContainsKey("tag"));

        session.SetMode(ViewMode.Emphasize);
        Assert.Equal(new[] { "S1" }, MatchedIds(session));
        Assert.Equal("late", session.GetGraph().States.Single(s => s.Id == "S1").Attributes["tag"]);
    }

    [Fact]
    public void GetGraph_HideAndShowOnly_CountVisibleTotalAndMatched()
    {
        var session = SessionWithFilter();

        // Hides S1, and with it every transition.
        session.SetMode(ViewMode.Hide);
        var graph = session.GetGraph();
        Assert.Equal(new[] { "S0" }, graph.States.Select(s => s.Id));
        Assert.Equal((1, 2), (graph.VisibleStateCount, graph.TotalStateCount));
        Assert.Equal((0, 3), (graph.VisibleTransitionCount, graph.TotalTransitionCount));
        Assert.Equal(1, graph.MatchedCount);

        // Replacing the filter keeps Hide; S0 is the start, so nothing is marked as the start.
        session.LoadFilter("name.json", NameFilterJson);
        graph = session.GetGraph();
        Assert.Equal("Hide", graph.Mode);
        Assert.Equal(new[] { "S1" }, graph.States.Select(s => s.Id));
        Assert.All(graph.States, s => Assert.False(s.IsStart));

        session.SetMode(ViewMode.ShowOnlyAllPaths);
        graph = session.GetGraph();
        Assert.Equal("ShowOnlyAllPaths", graph.Mode);
        Assert.Equal(new[] { "S0" }, MatchedIds(session));
        Assert.Equal((1, 2), (graph.VisibleStateCount, graph.TotalStateCount));

        // Switching between the Show Only options does not need the file again. In the shortest
        // path to S1, only the first of the two S0 to S1 transitions is kept.
        session.LoadFilter("count.json", CountFilterJson);
        Assert.Equal(3, session.GetGraph().VisibleTransitionCount);
        session.SetMode(ViewMode.ShowOnlyShortestPath);
        graph = session.GetGraph();
        Assert.Equal("ShowOnlyShortestPath", graph.Mode);
        Assert.Equal("count.json", graph.FilterFileName);
        Assert.Equal("Go", Assert.Single(graph.Transitions).RuleName);
        Assert.Equal(new[] { "S1" }, MatchedIds(session));

        session.SetMode(ViewMode.ShowAll);
        Assert.Equal(2, session.GetGraph().VisibleStateCount);
    }

    [Theory]
    [InlineData(ViewMode.Emphasize, true, "S0 S1")]
    [InlineData(ViewMode.ShowOnlyAllPaths, true, "S0 S1")]
    [InlineData(ViewMode.ShowOnlyShortestPath, true, "S0 S1")]
    [InlineData(ViewMode.Hide, false, "S0")]
    [InlineData(ViewMode.ShowAll, false, "S0 S1")]
    public void ExportMermaid_MatchesTheScreenInEveryMode(ViewMode mode, bool emphasized, string states)
    {
        var session = SessionWithFilter();
        session.SetMode(mode);

        var (fileName, content) = session.ExportMermaid();

        Assert.Equal("small.mmd", fileName);
        var lines = content.Split(Environment.NewLine);
        Assert.Equal("flowchart TD", lines[0]);
        Assert.Equal(emphasized, lines.Contains("    class S1 emphasized"));
        Assert.Equal(states.Split(' ').Select(id => $"    {id}([\"{id}\"])"), lines.Where(l => l.EndsWith("\"])", StringComparison.Ordinal)));
        Assert.Equal(session.GetGraph().Transitions.Select(t => $"    {t.Source} -->|\"{t.RuleName}\"| {t.Target}"),
            lines.Where(l => l.Contains("-->|", StringComparison.Ordinal)));
        Assert.Contains("    _start_((\" \")) --> S0", lines);
    }

    [Fact]
    public void ExportMermaid_NothingVisible_Throws()
    {
        var session = new ViewerSession();
        Assert.Throws<InvalidOperationException>(() => session.ExportMermaid());

        session.LoadModelFromJson("small.json", SmallModelJson);
        session.LoadFilter("all.json", """{ "filters": [ { "condition": "count >= 0" } ] }""");
        session.SetMode(ViewMode.Hide);
        Assert.Throws<InvalidOperationException>(() => session.ExportMermaid());
    }

    [Fact]
    public void SetMode_NoFilter_OnlyShowAllIsAllowed()
    {
        var session = new ViewerSession();
        session.LoadModelFromJson("small.json", SmallModelJson);

        Assert.Throws<InvalidOperationException>(() => session.SetMode(ViewMode.Emphasize));
        session.SetMode(ViewMode.ShowAll);

        AssertNoFilter(session);
    }

    [Fact]
    public void ClearFilter_UnloadsFilter_AndNextLoadEmphasizes()
    {
        var session = SessionWithFilter();
        session.SetMode(ViewMode.ShowAll);

        session.ClearFilter();
        AssertNoFilter(session);

        session.LoadFilter("name.json", NameFilterJson);
        Assert.Equal(ViewMode.Emphasize, session.Mode);
    }

    [Fact]
    public void LoadModelFromJson_Success_ClearsFilterAndMode()
    {
        var session = SessionWithFilter();

        session.LoadModelFromJson("again.json", SmallModelJson);

        Assert.Equal("again.json", session.ModelFileName);
        AssertNoFilter(session);
    }

    [Fact]
    public void LoadModelFromJson_Failure_KeepsFilter()
    {
        var session = SessionWithFilter();

        Assert.Throws<ModelLoadException>(() => session.LoadModelFromJson("bad.json", "{}"));

        Assert.Equal("count.json", session.FilterFileName);
        Assert.Equal(new[] { "S1" }, MatchedIds(session));
    }
}
