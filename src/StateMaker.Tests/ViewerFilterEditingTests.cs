using StateMaker.Tests.Editing;
using StateMaker.Viewer;
using StateMaker.Viewer.Editing;
using static StateMaker.Tests.Editing.DocumentTestHelpers;
using static StateMaker.Tests.Editing.EditingTestHelpers;

namespace StateMaker.Tests;

/// <summary>Tests for editing filters in the viewer's session.</summary>
[Collection(EditingTestGroup.Name)]
public class ViewerFilterEditingTests
{
    // "some" is missing in S0 and null in S1. "empty" is null everywhere. "mixed" has two types.
    private const string ModelJson = """
        {
          "startingStateId": "S0",
          "states": {
            "S0": { "x": 1, "ui": "a", "on": true, "ratio": 1.5, "empty": null, "mixed": 1 },
            "S1": { "x": 2, "ui": "b", "on": false, "ratio": 2, "some": null, "empty": null, "mixed": "1" },
            "S2": { "x": 3, "ui": "b", "on": false, "ratio": 2, "some": 5, "empty": null, "mixed": 1 }
          },
          "transitions": [
            { "sourceStateId": "S0", "targetStateId": "S1", "ruleName": "Go" },
            { "sourceStateId": "S1", "targetStateId": "S2", "ruleName": "Go" }
          ]
        }
        """;

    private const string FilterJson = """
        {"about":"x","filters":[
          {"condition":"x = 2","attributes":{"mark":5.0},"note":"kept"},
          {"condition":"x % 2 == 1"}]}
        """;

    private const string BuildJson = """
        {"initialState":{"step":0},"rules":[
          {"name":"Count","condition":"step < 3","transformations":{"step":"step + 1","late":"'x'"}}]}
        """;

    private static ViewerSession Loaded(string? filter = FilterJson)
    {
        var session = new ViewerSession();
        session.LoadModelFromJson("m.json", ModelJson);
        if (filter is not null)
            session.LoadFilter("filter.json", filter);
        return session;
    }

    private static ViewerSession Built()
    {
        var session = new ViewerSession();
        session.LoadBuildFile("build.json", BuildJson);
        session.Build();
        return session;
    }

    private static FilterRuleModel New(ConditionGroup condition, params NamedValue[] attributes) =>
        new(null, Model(condition), attributes);

    private static FilterRuleModel Equal(string variable, string number) =>
        New(All(Row(variable, Comparison.Equals, Number(number))));

    private static FilterRuleModel AdvancedRule(string text) => new(null, ConditionModel.FromAdvancedText(text), []);

    private static List<FilterRuleModel> Rules(ViewerSession session) =>
        session.GetGraph().FilterRules!.Select(r => r.Editing!.Rule).ToList();

    private static string Snapshot(ViewerSession session) => System.Text.Json.JsonSerializer.Serialize(session.GetGraph());

    private static string[] Matches(ViewerSession session) =>
        session.GetGraph().States.Where(s => s.IsMatch).Select(s => s.Id).ToArray();

    private static int[] Counts(ViewerSession session) =>
        session.GetGraph().FilterRules!.Select(r => r.MatchCount).ToArray();

    // Applying an edited filter

    [Fact]
    public void ApplyFilter_FirstNewFilter_StartsAsEmphasize()
    {
        var session = Loaded(filter: null);

        session.ApplyFilter(isNew: true, [Equal("x", "2")], mode: null);

        var graph = session.GetGraph();
        Assert.Equal(("new-filter.json", "Emphasize", 1), (graph.FilterFileName, graph.Mode, graph.MatchedCount));
        Assert.Equal(["S1"], Matches(session));
    }

    [Fact]
    public void ApplyFilter_RulesAndModeTogether()
    {
        var session = Loaded();

        session.ApplyFilter(isNew: false, [.. Rules(session), New(All(Row("_stateId", Comparison.DoesNotEqual, Text("S9"))))], ViewMode.ShowOnlyShortestPath);

        Assert.Equal("ShowOnlyShortestPath", session.GetGraph().Mode);
        Assert.Equal("filter.json", session.FilterFileName);
        Assert.Equal([1, 2, 3], Counts(session));
        Assert.Equal(3, session.GetGraph().MatchedCount);
    }

    [Fact]
    public void ApplyFilter_WithoutMode_KeepsTheCurrentOne()
    {
        var session = Loaded();
        session.SetMode(ViewMode.Hide);

        session.ApplyFilter(isNew: false, [Equal("x", "1")], mode: null);

        Assert.Equal("Hide", session.GetGraph().Mode);
        Assert.Equal(["S1", "S2"], session.GetGraph().States.Select(s => s.Id));
    }

    [Fact]
    public void ApplyFilter_SetsAttributesAndKeepsWhatWasNotEdited()
    {
        var session = Loaded();
        var rules = Rules(session);

        session.ApplyFilter(isNew: false,
            [rules[1], rules[0], New(All(), new NamedValue("color", TextValue("red")))], mode: null);

        var (name, content) = session.CreateFilterJson(isNew: false, Rules(session));
        Assert.Equal("filter.json", name);
        AssertContent("""
            {"about":"x","filters":[{"condition":"x % 2 == 1"},{"condition":"x = 2","attributes":{"mark":5.0},"note":"kept"},
              {"condition":"true","attributes":{"color":"red"}}]}
            """, content);
        Assert.Equal("red", session.GetGraph().States[0].Attributes["color"]);
    }

    [Fact]
    public void ApplyFilter_NewFilterReplacesTheLoadedOne()
    {
        var session = Loaded();

        session.ApplyFilter(isNew: true, [], mode: null);

        Assert.Equal("new-filter.json", session.FilterFileName);
        Assert.Empty(session.GetGraph().FilterRules!);
        Assert.Equal((3, 0), (session.GetGraph().VisibleStateCount, session.GetGraph().MatchedCount));
        AssertContent("""{"filters":[]}""", session.CreateFilterJson(isNew: false, []).Content);
    }

    [Fact]
    public void ApplyFilter_Refused_KeepsFilterModeAndGraph()
    {
        var session = Loaded();
        session.SetMode(ViewMode.Hide);
        var before = Snapshot(session);

        AssertRefused(() => session.ApplyFilter(false, [Equal("x", "1"), Equal("x", "one")], ViewMode.Emphasize), "rules[1].condition.group.items[0].value");
        AssertRefused(() => session.ApplyFilter(true, [Equal("x", "1"), Equal("some", "5")], ViewMode.Emphasize), "rules[1].condition", "'some'");
        AssertRefused(() => session.ApplyFilter(true, [new FilterRuleModel(0, Model(All()), [])], null), "rules[0]");

        Assert.Equal(before, Snapshot(session));
    }

    [Fact]
    public void ApplyFilter_SeveralProblems_AreAllReported()
    {
        var errors = Assert.Throws<EditException>(() => Loaded().ApplyFilter(true,
            [
                New(All(Row("", Comparison.Equals, Number("1"))), new NamedValue("", TextValue("")), new NamedValue("b", NumberValue("x"))),
                new FilterRuleModel(null, null, []),
            ], null)).Errors;
        Assert.Equal(
            ["rules[0].condition.group.items[0].variable", "rules[0].attributes[0].name", "rules[0].attributes[1].value", "rules[1].condition"],
            errors.Select(e => e.Input));

        errors = Assert.Throws<EditException>(() => Loaded().ApplyFilter(true,
            [Equal("some", "5"), Equal("x", "1"), Equal("nowhere", "1")], null)).Errors;
        Assert.Equal(["rules[0].condition", "rules[2].condition"], errors.Select(e => e.Input));
    }

    [Theory]
    [InlineData("some > 1 && nowhere == 1", "'some'")]
    [InlineData("nowhere == 1", "'nowhere'")]
    [InlineData("x + 1", "true or false")]
    [InlineData("x == null", "true or false")]
    public void ApplyFilter_ThatFailsOnTheMachine_SaysWhyInPlainWords(string condition, string words)
    {
        var ex = AssertRefused(() => Loaded().ApplyFilter(true, [AdvancedRule(condition)], null), "rules[0].condition", words);

        Assert.DoesNotContain("quote", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("parameter", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ApplyFilter_WithoutMachineOrFilter_IsRefused()
    {
        AssertRefused(() => new ViewerSession().ApplyFilter(true, [], null), null);
        AssertRefused(() => Loaded(filter: null).ApplyFilter(false, [], null), null);
        AssertRefused(() => Loaded(filter: null).CreateFilterJson(false, []), null);
        AssertRefused(() => Loaded(filter: null).CheckFilter(false, []), null);
        AssertRefused(() => new ViewerSession().CheckFilter(true, []), null);
    }

    [Fact]
    public void CreateFilterJson_DoesNotApply()
    {
        var session = Loaded();
        var before = Snapshot(session);

        var (name, content) = session.CreateFilterJson(isNew: true, [Equal("nowhere", "1")]);

        Assert.Equal("new-filter.json", name);
        AssertContent("""{"filters":[{"condition":"nowhere == 1"}]}""", content);
        Assert.Equal(before, Snapshot(session));
    }

    // Variables

    [Fact]
    public void FilterVariables_OfALoadedMachine()
    {
        Assert.Equal(
            [
                new FilterVariable("x", "x", EditorValueKind.Number, true, true),
                new FilterVariable("ui", "ui", EditorValueKind.Text, true, true),
                new FilterVariable("on", "on", EditorValueKind.TrueFalse, true, true),
                new FilterVariable("ratio", "ratio", EditorValueKind.Number, true, true),
                new FilterVariable("empty", "empty", null, false, false),
                new FilterVariable("mixed", "mixed", null, true, true),
                new FilterVariable("some", "some", EditorValueKind.Number, true, false),
                new FilterVariable("_stateId", "State ID", EditorValueKind.Text, true, true),
            ],
            Loaded().GetGraph().FilterVariables);
        Assert.Null(new ViewerSession().GetGraph().FilterVariables);
    }

    [Fact]
    public void FilterVariables_IncludeThoseOfTheEditedBuildFile()
    {
        var session = Built();
        session.EditBuildFile(d => d.AddVariable("added", TrueFalseValue("true")));

        Assert.Equal(
            [
                new FilterVariable("step", "step", EditorValueKind.Number, true, true),
                new FilterVariable("late", "late", EditorValueKind.Text, true, false),
                new FilterVariable("_stateId", "State ID", EditorValueKind.Text, true, true),
                new FilterVariable("added", "added", EditorValueKind.TrueFalse, false, false),
            ],
            session.GetGraph().FilterVariables);
    }

    [Fact]
    public void CheckFilter_WarnsAboutVariablesThatStatesDoNotHave()
    {
        var session = Loaded();
        var before = Snapshot(session);

        var warnings = session.CheckFilter(isNew: true,
            [
                Equal("x", "1"),
                New(All(Is1("x"), Any(Is1("some"), Row("x", Comparison.Equals, Var("empty"))))),
                AdvancedRule("x == 1 || who == 'some'"),
                New(All(Row("_stateId", Comparison.Equals, Text("S0")))),
            ]);

        Assert.Equal(
            ["rules[1].condition.group.items[1].items[0].variable", "rules[1].condition.group.items[1].items[1].value", "rules[2].condition.advancedText"],
            warnings.Select(w => w.Input));
        Assert.Contains("Some states", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("No state", warnings[2].Message, StringComparison.Ordinal);
        Assert.Equal(before, Snapshot(session));
        AssertRefused(() => session.CheckFilter(true, [Equal("", "1")]), "rules[0].condition.group.items[0].variable");
    }

    [Fact]
    public void Filter_ThatSkipsTheMissingVariable_CanBeApplied()
    {
        var session = Loaded();
        var rule = New(All(Row("x", Comparison.IsGreaterThan, Number("2")), Row("some", Comparison.Equals, Number("5"))));

        Assert.Single(session.CheckFilter(true, [rule]));
        session.ApplyFilter(true, [rule], null);

        Assert.Equal(["S2"], Matches(session));
    }

    // Keeping the filter after a build

    [Fact]
    public void KeepFilter_IsOffAtFirst_AndBuildingRemovesTheFilter()
    {
        var session = Built();
        Assert.False(session.KeepFilter);
        session.ApplyFilter(true, [Equal("step", "1")], ViewMode.Hide);

        session.Build();

        var graph = session.GetGraph();
        Assert.False(graph.KeepFilter);
        Assert.Equal((null, "ShowAll"), (graph.FilterFileName, graph.Mode));
    }

    [Theory]
    [InlineData(ViewMode.ShowAll)]
    [InlineData(ViewMode.Hide)]
    [InlineData(ViewMode.ShowOnlyAllPaths)]
    public void KeepFilter_AppliesFilterAndModeToTheNewMachine(ViewMode mode)
    {
        var session = Built();
        session.KeepFilter = true;
        session.ApplyFilter(true, [New(All(Row("step", Comparison.IsAtLeast, Number("2"))))], mode);
        Assert.Equal([2], Counts(session));
        session.EditBuildFile(d => d.ChangeVariable("step", NumberValue("1")));

        session.Build();

        var graph = session.GetGraph();
        Assert.Equal((true, "new-filter.json", mode.ToString(), null), (graph.KeepFilter, graph.FilterFileName, graph.Mode, graph.FilterNotAppliedReason));
        Assert.Equal(3, graph.TotalStateCount);
        Assert.Equal([2], Counts(session));
        Assert.Equal(mode == ViewMode.Hide ? 1 : 3, graph.VisibleStateCount);

        session.Build(); // Without a change, the same again.
        Assert.Equal(Snapshot(session), System.Text.Json.JsonSerializer.Serialize(graph));
    }

    [Fact]
    public void KeepFilter_LastsAfterLoading_ButLoadingRemovesTheFilter()
    {
        var session = Built();
        session.KeepFilter = true;
        session.Build(); // Without a filter, there is nothing to keep.
        Assert.Null(session.FilterFileName);
        session.ApplyFilter(true, [], null);

        session.LoadBuildFile("other.json", BuildJson);

        Assert.True(session.GetGraph().KeepFilter);
        Assert.Null(session.FilterFileName);
    }

    private static ViewerSession WithFilterThatIsNotApplied()
    {
        var session = Built();
        session.KeepFilter = true;
        session.ApplyFilter(true, [New(All(Row("_stateId", Comparison.Equals, Text("S0")))), Equal("step", "1")], ViewMode.Hide);
        session.EditBuildFile(d => d.RenameVariable("step", "count"));
        session.Build();
        return session;
    }

    [Fact]
    public void KeepFilter_ThatDoesNotWorkOnTheNewMachine_IsKeptButNotApplied()
    {
        var session = WithFilterThatIsNotApplied();

        var graph = session.GetGraph();
        Assert.StartsWith("The filter 'new-filter.json' is not applied. Rule 2: ", graph.FilterNotAppliedReason, StringComparison.Ordinal);
        Assert.Contains("'step'", graph.FilterNotAppliedReason, StringComparison.Ordinal);
        Assert.Equal(("new-filter.json", "Hide"), (graph.FilterFileName, graph.Mode));
        Assert.Equal((4, 4, 0), (graph.VisibleStateCount, graph.TotalStateCount, graph.MatchedCount));
        Assert.Equal([0, 0], Counts(session));
        Assert.Equal(2, Rules(session).Count);
        Assert.Equal("Machine", graph.View);
        Assert.NotEmpty(session.ExportMermaid().Content);
    }

    [Fact]
    public void FilterThatIsNotApplied_WorksAgainAfterAnotherBuild()
    {
        var session = WithFilterThatIsNotApplied();
        session.EditBuildFile(d => d.RenameVariable("count", "step"));

        session.Build();

        var graph = session.GetGraph();
        Assert.Null(graph.FilterNotAppliedReason);
        Assert.Equal(("Hide", 2, 2), (graph.Mode, graph.VisibleStateCount, graph.MatchedCount));
    }

    [Fact]
    public void FilterThatIsNotApplied_IsReplacedByApplyingLoadingOrClearing()
    {
        void Check(Action<ViewerSession> action, string? fileName)
        {
            var session = WithFilterThatIsNotApplied();
            action(session);
            Assert.Null(session.GetGraph().FilterNotAppliedReason);
            Assert.Equal(fileName, session.FilterFileName);
        }

        Check(s => s.ApplyFilter(false, [Equal("count", "0")], null), "new-filter.json");
        Check(s => s.LoadFilter("f.json", """{"filters":[]}"""), "f.json");
        Check(s => s.ClearFilter(), null);
        Check(s => s.LoadBuildFile("b.json", BuildJson), null);
    }

    [Theory]
    [InlineData(ViewMode.ShowAll)]
    [InlineData(ViewMode.Hide)]
    [InlineData(ViewMode.Emphasize)]
    public void SetMode_OfAFilterThatIsNotApplied_IsRefusedWithTheReason(ViewMode mode)
    {
        var session = WithFilterThatIsNotApplied();
        var before = Snapshot(session);

        var ex = Assert.Throws<InvalidOperationException>(() => session.SetMode(mode));

        Assert.Equal(session.GetGraph().FilterNotAppliedReason, ex.Message);
        Assert.Equal(before, Snapshot(session));
    }

    [Fact]
    public void FailedBuild_KeepsTheFilter()
    {
        var session = Built();
        session.ApplyFilter(true, [Equal("step", "1")], null);
        session.EditBuildFile(d => d.ChangeVariable("step", TextValue("x")));

        Assert.Throws<BuildFileLoadException>(session.Build);

        Assert.Equal("new-filter.json", session.FilterFileName);
    }

    // What the editor gets

    [Fact]
    public void GetGraph_HasTheRulesAsTheEditorShowsThem()
    {
        var rules = Loaded().GetGraph().FilterRules!;

        Assert.Equal("x = 2", rules[0].Condition);
        Assert.Equal("x equals 2", rules[0].Editing!.ConditionText);
        Assert.Null(rules[0].Editing!.AdvancedTextReason);
        Assert.Equal([new NamedValue("mark", NumberValue("5.0"))], rules[0].Editing!.Rule.Attributes);
        Assert.Equal(1, rules[1].Editing!.Rule.OriginalPosition);
        Assert.Equal("x % 2 == 1", rules[1].Editing!.ConditionText);
        Assert.Contains("calculation", rules[1].Editing!.AdvancedTextReason, StringComparison.Ordinal);
    }
}
