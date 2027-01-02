using StateMaker.Tests.Editing;
using StateMaker.Viewer;
using StateMaker.Viewer.Editing;
using static StateMaker.Tests.Editing.DocumentTestHelpers;
using static StateMaker.Tests.Editing.EditingTestHelpers;

namespace StateMaker.Tests;

/// <summary>Tests for editing build files in the viewer's session.</summary>
[Collection(EditingTestGroup.Name)]
public class ViewerBuildEditingTests
{
    private const string BuildJson = """
        {
          "initialState": { "step": 0, "ui": "a", "none": null },
          "rules": [
            { "name": "Count", "condition": "step = 0 or step < 2", "transformations": { "step": "step + 1" } },
            { "name": "Odd", "condition": "step % 2 == 1", "transformations": { "late": "true" } }
          ],
          "config": { "maxStates": 500 }
        }
        """;

    private const string FilterJson = """{ "filters": [ { "condition": "step == 1" } ] }""";

    private static BuildRuleModel Rule(string name, params ChangeModel[] changes) => new(name, Model(All()), changes);

    private static ViewerSession Loaded()
    {
        var session = new ViewerSession();
        session.LoadBuildFile("build.json", BuildJson);
        return session;
    }

    private static ViewerSession Built()
    {
        var session = Loaded();
        session.Build();
        return session;
    }

    private static string Snapshot(ViewerSession session) => System.Text.Json.JsonSerializer.Serialize(session.GetGraph());

    private static void AddWait(ViewerSession session) => session.AddRule(Rule("Wait"));

    // New build file

    [Fact]
    public void CreateBuildFile_ReplacesEverything()
    {
        var session = Built();
        session.LoadFilter("filter.json", FilterJson);

        session.CreateBuildFile();

        var graph = session.GetGraph();
        Assert.Equal("new-build.json", graph.BuildFile!.FileName);
        Assert.Empty(graph.BuildFile.Rules);
        Assert.Empty(graph.BuildFile.InitialState);
        Assert.Equal(new LimitDto(100, IsDefault: true), graph.BuildFile.MaxStates);
        Assert.Equal(("Rules", null, null, false), (graph.View, graph.ModelFileName, graph.FilterFileName, graph.IsOutOfDate));
    }

    [Fact]
    public void CreateBuildFile_CanBeEditedAndBuilt()
    {
        var session = new ViewerSession();
        session.CreateBuildFile();

        session.AddRule(new BuildRuleModel("Step", Model(All(Row("n", Comparison.IsLessThan, Number("3")))),
            [Calculate("n", "n", Operation.Plus, Number("1"))]), [new NewVariable("n", NumberValue("0"))]);
        session.Build();

        var graph = session.GetGraph();
        Assert.Equal(4, graph.TotalStateCount);
        Assert.Equal("new-build-machine.json", graph.ModelFileName);
    }

    // Edits

    [Fact]
    public void Edits_ChangeWhatTheSessionShows()
    {
        var session = Loaded();

        AddWait(session);
        Assert.Equal(["Count", "Odd", "Wait"], session.GetGraph().BuildFile!.Rules.Select(r => r.Name));

        session.ChangeRule(2, Rule("Changed"));
        Assert.Equal("Changed", session.GetGraph().BuildFile!.Rules[2].Name);

        session.EditBuildFile(d => d.ChangeVariable("step", NumberValue("1")));
        Assert.Equal(1, session.GetGraph().BuildFile!.InitialState["step"]);

        session.EditBuildFile(d => d.ChangeConfiguration(new ConfigurationModel(null, "7", null)));
        Assert.Equal(new LimitDto(7, IsDefault: false), session.GetGraph().BuildFile!.MaxDepth);
        Assert.Equal(new LimitDto(100, IsDefault: true), session.GetGraph().BuildFile!.MaxStates);
        Assert.Equal("Rules", session.GetGraph().View);
    }

    [Fact]
    public void RefusedEdit_ChangesNothing()
    {
        var session = Built();
        session.LoadFilter("filter.json", FilterJson);
        var before = Snapshot(session);

        Assert.Throws<EditException>(() => session.AddRule(Rule("")));
        Assert.Throws<EditException>(() => session.ChangeRule(5, Rule("x")));
        Assert.Throws<EditException>(() => session.EditBuildFile(d => d.AddVariable("step", NumberValue("1"))));
        var unknown = Assert.Throws<EditException>(() => session.AddRule(Rule("x", Copy("a", "who"))));

        Assert.Equal("who", unknown.Errors[0].UnknownVariable);
        Assert.Equal(before, Snapshot(session));
    }

    [Fact]
    public void Edit_WithoutABuildFile_IsRefused()
    {
        var session = new ViewerSession();
        Assert.Throws<EditException>(() => AddWait(session));

        session.LoadModelFromJson("m.json", """{ "startingStateId": "S0", "states": { "S0": { "x": 1 } } }""");
        Assert.Throws<EditException>(() => session.EditBuildFile(d => d.DeleteRule(0)));
    }

    [Fact]
    public void CustomRules_AreStillRefused()
    {
        var session = Loaded();

        Assert.Throws<BuildFileLoadException>(() => session.LoadBuildFile("c.json",
            """{"initialState":{},"rules":[{"type":"custom","assemblyPath":"a.dll","className":"B"}]}"""));

        Assert.Equal("build.json", session.BuildFileName);
    }

    [Fact]
    public void Edits_RememberThatTheFileHadNoConfig()
    {
        var file = BuildFile.Parse("b.json", """{"initialState":{},"rules":[]}""")
            .Edit(d => d.ChangeConfiguration(new ConfigurationModel("5", null, null)))
            .Edit(d => d.ChangeConfiguration(new ConfigurationModel(null, null, null)));

        AssertContent("""{"initialState":{},"rules":[]}""", file.Document.ToJson());
    }

    // Building, and the mark for a machine that is out of date

    [Fact]
    public void Build_UsesUnsavedEdits()
    {
        var session = Loaded();
        session.EditBuildFile(d => d.ChangeVariable("step", NumberValue("10")));

        session.Build();

        var state = Assert.Single(session.GetGraph().States);
        Assert.Equal(10, state.Variables["step"]);
    }

    [Fact]
    public void Edit_MarksTheMachineAndKeepsItWorking()
    {
        var session = Loaded();
        AddWait(session);
        Assert.False(session.GetGraph().IsOutOfDate); // There is no machine yet.
        session.Build();
        Assert.False(session.GetGraph().IsOutOfDate);
        var states = session.GetGraph().TotalStateCount;
        var exported = session.ExportJson(visibleOnly: false);

        session.EditBuildFile(d => d.DeleteRule(2));

        Assert.True(session.GetGraph().IsOutOfDate);
        Assert.Equal(states, session.GetGraph().TotalStateCount);
        Assert.Equal(exported, session.ExportJson(visibleOnly: false));
        Assert.NotEmpty(session.ExportMermaid().Content);

        session.LoadFilter("filter.json", FilterJson);
        session.SetMode(ViewMode.Hide);
        session.SetView(ViewerView.Rules);
        session.ClearFilter();
        Assert.True(session.GetGraph().IsOutOfDate);
    }

    [Fact]
    public void Mark_IsRemovedOnlyByBuildingOrLoading()
    {
        void Check(Action<ViewerSession> action)
        {
            var session = Built();
            AddWait(session);
            Assert.True(session.GetGraph().IsOutOfDate);
            action(session);
            Assert.False(session.GetGraph().IsOutOfDate);
        }

        Check(s => s.Build());
        Check(s => s.CreateBuildFile());
        Check(s => s.LoadBuildFile("other.json", BuildJson));
        Check(s => s.LoadModelFromJson("m.json", """{ "startingStateId": "S0", "states": { "S0": { "x": 1 } } }"""));

        var changedBack = Built();
        AddWait(changedBack);
        changedBack.EditBuildFile(d => d.DeleteRule(2));
        Assert.True(changedBack.GetGraph().IsOutOfDate);
    }

    [Fact]
    public void Edit_ThatChangesNothing_DoesNotMarkTheMachine()
    {
        var session = Built();

        session.ChangeRule(0, session.GetGraph().BuildFile!.Rules[0].Editing!.Rule);

        Assert.False(session.GetGraph().IsOutOfDate);
    }

    [Fact]
    public void FailedBuild_KeepsEditsMachineAndMark()
    {
        var session = Built();
        session.EditBuildFile(d => d.ChangeVariable("step", TextValue("x")));
        var before = Snapshot(session);

        Assert.Throws<BuildFileLoadException>(session.Build);

        Assert.Equal(before, Snapshot(session));
        Assert.True(session.GetGraph().IsOutOfDate);
    }

    [Theory]
    [InlineData("edit", "edited")]
    [InlineData("load", "another file was loaded")]
    [InlineData("new", "another file was loaded")]
    [InlineData("edit and load", "another file was loaded")]
    public void ChangeDuringABuild_DiscardsTheResultAndSaysWhy(string change, string reason)
    {
        ViewerSession? session = null;
        session = new ViewerSession((state, rules, config) =>
        {
            if (change.Contains("edit", StringComparison.Ordinal))
                AddWait(session!);
            if (change.Contains("load", StringComparison.Ordinal))
                session!.LoadBuildFile("other.json", BuildJson);
            if (change == "new")
                session!.CreateBuildFile();
            return new StateMachineBuilder().BuildWithReport(state, rules, config);
        });
        session.LoadBuildFile("build.json", BuildJson);

        var ex = Assert.Throws<BuildFileLoadException>(session.Build);

        Assert.Contains("'build.json' was discarded", ex.Message, StringComparison.Ordinal);
        Assert.Contains(reason, ex.Message, StringComparison.Ordinal);
        Assert.Null(session.GetGraph().ModelFileName);
        Assert.Equal(change == "edit" ? 3 : change == "new" ? 0 : 2, session.GetGraph().BuildFile!.Rules.Count);
    }

    // What the editors get

    [Fact]
    public void GetGraph_HasWhatTheEditorsNeed()
    {
        var session = Loaded();
        session.EditBuildFile(d => d.DuplicateRule(0).ChangeRule(1, d.GetRules()[0]));

        var file = session.GetGraph().BuildFile!;

        Assert.Equal(new NamedValue("none", null, "null"), file.Editing!.InitialState[2]);
        Assert.Equal(["step", "ui", "none", "late"], file.Editing.KnownVariables.Select(v => v.Name));
        Assert.Equal(new ConfigurationModel("500", null, null), file.Editing.Configuration);

        var count = file.Rules[0].Editing!;
        AssertSame(Model(Any(Row("step", Comparison.Equals, Number("0")), Row("step", Comparison.IsLessThan, Number("2")))), count.Rule.Condition);
        Assert.Equal("step equals 0 or step is less than 2", count.ConditionText);
        Assert.Equal(["set step to step plus 1"], count.ChangeTexts);
        Assert.Null(count.AdvancedTextReason);
        Assert.Contains("'Count'", count.NameWarning, StringComparison.Ordinal);

        var odd = file.Rules[2].Editing!;
        Assert.Equal("step % 2 == 1", odd.Rule.Condition!.AdvancedText);
        Assert.Equal("step % 2 == 1", odd.ConditionText);
        Assert.Contains("calculation", odd.AdvancedTextReason, StringComparison.Ordinal);
        Assert.Null(odd.NameWarning);
    }
}
