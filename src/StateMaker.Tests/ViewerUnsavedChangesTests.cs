using StateMaker.Tests.Editing;
using StateMaker.Viewer;
using StateMaker.Viewer.Editing;
using static StateMaker.Tests.Editing.DocumentTestHelpers;
using static StateMaker.Tests.Editing.EditingTestHelpers;

namespace StateMaker.Tests;

/// <summary>Tests for what the viewer's session knows about unsaved changes, and for saving.</summary>
[Collection(EditingTestGroup.Name)]
public class ViewerUnsavedChangesTests
{
    // Not formatted as the viewer writes it, so that loading it could look like a change.
    private const string BuildJson = """
        {"initialState":{"step":0,"ui":"a"},"rules":[
          {"name":"Count","condition":"step < 2","transformations":{"step":"step + 1"}},{"name":"Stop","condition":"step = 2"}]}
        """;

    private const string FilterJson = """{"filters":[{"condition":"step = 1","attributes":{"mark":5.0}},{"condition":"step == 2"}]}""";

    private static ViewerSession Loaded()
    {
        var session = new ViewerSession();
        session.LoadBuildFile("build.json", BuildJson);
        return session;
    }

    private static ViewerSession Filtered()
    {
        var session = Loaded();
        session.Build();
        session.LoadFilter("filter.json", FilterJson);
        return session;
    }

    private static List<FilterRuleModel> Rules(ViewerSession session) =>
        session.GetGraph().FilterRules!.Select(r => r.Editing!.Rule).ToList();

    private static FilterRuleModel StepEquals(string number) =>
        new(null, Model(All(Row("step", Comparison.Equals, Number(number)))), []);

    private static (bool Build, bool Filter) Unsaved(ViewerSession session)
    {
        var graph = session.GetGraph();
        return (graph.HasUnsavedBuildChanges, graph.HasUnsavedFilterChanges);
    }

    private static string Save(ViewerSession session, string fileName)
    {
        var content = session.CreateBuildFileJson();
        session.RecordBuildFileSave(fileName, content);
        return content;
    }

    // Build file

    [Fact]
    public void NothingIsUnsaved_WithoutFilesAndAfterLoadingOrCreatingThem()
    {
        Assert.Equal((false, false), Unsaved(new ViewerSession()));
        Assert.Equal((false, false), Unsaved(Loaded()));
        Assert.Equal((false, false), Unsaved(Filtered()));

        var created = new ViewerSession();
        created.CreateBuildFile();
        Assert.Equal((false, false), Unsaved(created));
    }

    [Fact]
    public void BuildFile_IsUnsavedAfterAnEdit_UntilItIsChangedBack()
    {
        var session = Loaded();

        session.EditBuildFile(d => d.MoveRule(0, 1));
        Assert.Equal((true, false), Unsaved(session));

        session.EditBuildFile(d => d.MoveRule(1, 0));
        Assert.Equal((false, false), Unsaved(session));
    }

    [Fact]
    public void BuildFile_StaysUnsavedAfterABuildAndARefusedEdit()
    {
        var session = Loaded();
        session.EditBuildFile(d => d.DeleteRule(1));

        session.Build();
        Assert.Throws<EditException>(() => session.EditBuildFile(d => d.DeleteRule(9)));

        Assert.Equal((true, false), Unsaved(session));
    }

    [Fact]
    public void SavedBuildFile_GetsItsNewNameAndHasNoUnsavedChanges()
    {
        var session = Loaded();
        session.EditBuildFile(d => d.DeleteRule(1));

        var content = Save(session, "mine.json");

        Assert.Equal("mine.json", session.BuildFileName);
        Assert.Equal("mine.json", session.GetGraph().BuildFile!.FileName);
        Assert.Equal((false, false), Unsaved(session));
        AssertContent("""
            {"initialState":{"step":0,"ui":"a"},"rules":[
              {"name":"Count","condition":"step < 2","transformations":{"step":"step + 1"} }]}
            """, content);

        session.EditBuildFile(d => d.DeleteRule(0));
        Assert.Equal((true, false), Unsaved(session));
        Assert.Equal("mine.json", session.BuildFileName);
    }

    [Fact]
    public void EditDuringASave_IsStillUnsaved()
    {
        var session = Loaded();
        session.EditBuildFile(d => d.DeleteRule(1));
        var content = session.CreateBuildFileJson();
        session.EditBuildFile(d => d.DeleteRule(0));

        session.RecordBuildFileSave("build.json", content);

        Assert.Equal((true, false), Unsaved(session));
    }

    [Fact]
    public void SavingABuildFile_ChangesNothingElse()
    {
        var session = Filtered();
        session.EditBuildFile(d => d.DeleteRule(1));
        session.SetView(ViewerView.Machine);
        var before = session.GetGraph();

        Save(session, "mine.json");

        var graph = session.GetGraph();
        Assert.Equal((true, "Machine", "build-machine.json", "filter.json", "Emphasize"),
            (graph.IsOutOfDate, graph.View, graph.ModelFileName, graph.FilterFileName, graph.Mode));
        Assert.Equal(before.TotalStateCount, graph.TotalStateCount);
    }

    [Fact]
    public void SavingDuringABuild_DoesNotDiscardTheMachine()
    {
        ViewerSession? session = null;
        session = new ViewerSession((state, rules, config) =>
        {
            Save(session!, "mine.json");
            return new StateMachineBuilder().BuildWithReport(state, rules, config);
        });
        session.LoadBuildFile("build.json", BuildJson);

        session.Build();

        Assert.Equal("mine-machine.json", session.ModelFileName);
        Assert.False(session.GetGraph().IsOutOfDate);
    }

    [Fact]
    public void SecondNewBuildFileDuringABuild_StillDiscardsTheMachine()
    {
        ViewerSession? session = null;
        session = new ViewerSession((state, rules, config) =>
        {
            session!.CreateBuildFile();
            return new StateMachineBuilder().BuildWithReport(state, rules, config);
        });
        session.CreateBuildFile();

        var error = Assert.Throws<BuildFileLoadException>(session.Build);

        Assert.Contains("another file was loaded", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutABuildFile_ThereIsNothingToSave()
    {
        var session = new ViewerSession();

        Assert.Throws<EditException>(() => session.CreateBuildFileJson());
        Assert.Throws<EditException>(() => session.RecordBuildFileSave("mine.json", "{}"));
    }

    [Theory]
    [InlineData("load build")]
    [InlineData("new build")]
    [InlineData("load model")]
    public void ReplacingEverything_LeavesNothingUnsaved(string action)
    {
        var session = Filtered();
        session.ApplyFilter(isNew: false, [StepEquals("0")], null);
        session.EditBuildFile(d => d.DeleteRule(1));
        Assert.Equal((true, true), Unsaved(session));

        switch (action)
        {
            case "load build":
                session.LoadBuildFile("other.json", BuildJson);
                break;
            case "new build":
                session.CreateBuildFile();
                break;
            default:
                session.LoadModelFromJson("m.json", """{"startingStateId":"S0","states":{"S0":{}},"transitions":[]}""");
                break;
        }

        Assert.Equal((false, false), Unsaved(session));
    }

    // Filter

    [Fact]
    public void Filter_IsUnsavedAfterAnAppliedEdit_UntilItIsChangedBack()
    {
        var session = Filtered();
        var rules = Rules(session);

        session.ApplyFilter(isNew: false, rules, ViewMode.Hide);
        Assert.Equal((false, false), Unsaved(session));

        session.ApplyFilter(isNew: false, [rules[1], rules[0]], null);
        Assert.Equal((false, true), Unsaved(session));

        rules = Rules(session);
        session.ApplyFilter(isNew: false, [rules[1], rules[0]], null);
        Assert.Equal((false, false), Unsaved(session));
    }

    [Fact]
    public void NewFilter_IsUnsavedOnceItHasRules()
    {
        var session = Filtered();

        session.ApplyFilter(isNew: true, [], null);
        Assert.Equal((false, false), Unsaved(session));

        session.ApplyFilter(isNew: true, [StepEquals("0")], null);
        Assert.Equal((false, true), Unsaved(session));

        session.ClearFilter();
        Assert.Equal((false, false), Unsaved(session));
    }

    [Fact]
    public void SavedFilter_GetsItsNewNameAndHasNoUnsavedChanges()
    {
        var session = Filtered();
        session.ApplyFilter(isNew: false, [StepEquals("0")], ViewMode.Hide);

        session.RecordFilterSave(new SavedContent("mine.json", session.CreateFilterJson(false, Rules(session)).Content));

        Assert.Equal(("mine.json", ViewMode.Hide), (session.FilterFileName, session.Mode));
        Assert.Equal((false, false), Unsaved(session));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FilterSavedBeforeItWasApplied_KeepsItsNameAndIsSaved(bool isNew)
    {
        var session = Filtered();
        IReadOnlyList<FilterRuleModel> rules = [StepEquals("0")];
        var saved = new SavedContent("mine.json", session.CreateFilterJson(isNew, rules).Content);
        Assert.Equal("filter.json", session.FilterFileName);

        session.ApplyFilter(isNew, rules, null, saved);
        Assert.Equal("mine.json", session.FilterFileName);
        Assert.Equal((false, false), Unsaved(session));

        // Edited again after it was saved.
        session.ApplyFilter(isNew, [StepEquals("1")], null, saved);
        Assert.Equal((false, true), Unsaved(session));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Build_KeepsTheUnsavedChangesOfAFilterThatItKeeps(bool keep)
    {
        var session = Filtered();
        session.KeepFilter = keep;
        session.ApplyFilter(isNew: false, [StepEquals("0")], null);

        session.Build();

        Assert.Equal((false, keep), Unsaved(session));
    }

    [Fact]
    public void KeptFilterThatIsNotApplied_CanBeSavedUnderAnotherName()
    {
        var session = Filtered();
        session.KeepFilter = true;
        session.ApplyFilter(isNew: false, [StepEquals("0")], null);
        session.EditBuildFile(d => d.RenameVariable("step", "other"));
        session.Build();
        Assert.Equal((true, true), Unsaved(session));

        session.RecordFilterSave(new SavedContent("mine.json", session.CreateFilterJson(false, Rules(session)).Content));

        Assert.Equal((true, false), Unsaved(session));
        Assert.StartsWith("The filter 'mine.json' is not applied. Rule 1:", session.GetGraph().FilterNotAppliedReason, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutAFilter_NoSaveCanBeRecorded() =>
        Assert.Throws<EditException>(() => Loaded().RecordFilterSave(new SavedContent("mine.json", "{}")));

    [Fact]
    public void RefusedFilter_KeepsTheUnsavedChanges()
    {
        var session = Filtered();
        session.ApplyFilter(isNew: false, [StepEquals("0")], null);

        Assert.Throws<FilterLoadException>(() => session.LoadFilter("bad.json", "{"));

        Assert.Equal((false, true), Unsaved(session));
    }
}
