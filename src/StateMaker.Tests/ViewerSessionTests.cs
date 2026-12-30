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
}
