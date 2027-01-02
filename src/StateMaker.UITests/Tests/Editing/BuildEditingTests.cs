using StateMaker.UITests.Helpers;
using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;
using Xunit.Abstractions;

namespace StateMaker.UITests.Tests.Editing;

/// <summary>One plain path for each way to edit a build file. The details are in the component tests.</summary>
public class BuildEditingTests : ViewerUITest
{
    private BuildEditor? _editor;

    public BuildEditingTests(ITestOutputHelper output) : base(output)
    {
    }

    private BuildEditor Editor => _editor ?? throw NotStarted();

    protected override void OnViewerStarted() => _editor = new BuildEditor(Page, Log);

    private static BuildFileData SimpleBuild =>
        BuildFileData.Valid(Path.Combine(AppContext.BaseDirectory, "samples", "simple-build.json"), new BuildOutcome(2, 1));

    private async Task AssertRulesAsync(params string[] names)
    {
        await Expect(Editor.RuleNames).ToHaveTextAsync(names);
        await GraphArea.WaitUntilIdleAsync();
        var drawn = await GraphArea.ReadAsync();
        Assert.Equal(names, drawn.Nodes.Select(n => n.Label.Split('\n')[0]));
    }

    [Fact]
    public Task NewBuildFile_CanBeMadeAndBuilt() =>
        RunAsync("A user can make a build file from nothing and build it", async () =>
        {
            await Viewer.OpenAsync();
            await Editor.NewBuildAsync();
            await Expect(ViewerPage.ModelFileName).ToHaveTextAsync("new-build.json");

            await Editor.AddVariableAsync("step", "Number", "0");
            await Editor.AddRuleAsync();
            await Editor.NameAsync("Next");
            await Editor.AddConditionAsync("step", "is less than", "2");
            await Editor.AddChangeAsync("step");
            await Editor.CalculateAsync(1, "plus", "1");
            await Editor.OkAsync();
            await AssertRulesAsync("Next");

            await Viewer.BuildAsync();
            await Expect(ViewerPage.StatusLine).ToContainTextAsync("Showing 3 of 3 states");
            await Expect(Editor.OutOfDateMark).ToBeHiddenAsync();
        });

    [Fact]
    public Task Rules_CanBeEdited() =>
        RunAsync("A user can change, duplicate, move and delete the rules of a build file", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(SimpleBuild);

            await Editor.ClickRuleButtonAsync("Edit", "User_Schedules");
            await Editor.NameAsync("Schedules");
            await Editor.OkAsync();
            await AssertRulesAsync("Schedules");

            await Editor.ClickRuleButtonAsync("Duplicate", "Schedules");
            await AssertRulesAsync("Schedules", "Schedules copy");
            await Editor.MoveRuleAsync("Schedules", "down");
            await AssertRulesAsync("Schedules copy", "Schedules");

            await Editor.ClickRuleButtonAsync("Delete", "Schedules copy");
            await Expect(Editor.Dialog).ToContainTextAsync("Delete the rule 'Schedules copy'?");
            await Editor.ClickInDialogAsync("Delete");
            await AssertRulesAsync("Schedules");
        });

    [Fact]
    public Task NewVariable_IsAddedWithItsRule() =>
        RunAsync("A user can add a variable while changing a rule", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(SimpleBuild);

            await Editor.ClickRuleButtonAsync("Edit", "User_Schedules");
            await Editor.AddChangeWithNewVariableAsync("count", "Number", "0");
            await Editor.CalculateAsync(2, "plus", "1");
            await Editor.OkAsync();

            await Expect(Editor.InitialState).ToContainTextAsync("count");
            await AssertRulesAsync("User_Schedules");
        });

    [Fact]
    public Task Configuration_CanBeChanged() =>
        RunAsync("A user can set and clear the limits of a build", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(SimpleBuild);

            await Editor.SetLimitsAsync("", "1");

            await Expect(ViewerPage.StatusLine).ToHaveTextAsync("1 rule \u00b7 max states 100 (default) \u00b7 max depth 1");
        });

    [Fact]
    public Task InitialState_ChangeIsKeptWhenTheDialogIsClosed() =>
        RunAsync("A user can change a starting value and close the dialog", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(SimpleBuild);
            await Expect(Editor.InitialState).ToContainTextAsync("true");

            await Editor.StartChangingVariableAsync("vha");
            await Editor.ChooseValueAsync("false");
            await Editor.ClickInDialogAsync("Close");

            await Expect(Editor.Dialog).ToHaveCountAsync(0);
            await Expect(Editor.InitialState).ToContainTextAsync("false");
        });

    [Fact]
    public Task OutOfDateMark_ComesAndGoes() =>
        RunAsync("A user can see that the machine no longer fits its build file", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(SimpleBuild);
            await Viewer.BuildAsync();
            await Expect(Editor.OutOfDateMark).ToBeHiddenAsync();

            await Viewer.ShowRulesAsync();
            await Editor.ClickRuleButtonAsync("Duplicate", "User_Schedules");
            await Expect(Editor.OutOfDateMark).ToHaveTextAsync("Machine is out of date");
            await Viewer.ShowMachineAsync();
            await Expect(Editor.OutOfDateMark).ToBeVisibleAsync();

            await Viewer.BuildAsync();
            await Expect(Editor.OutOfDateMark).ToBeHiddenAsync();
        });

    [Fact]
    public Task Edit_KeepsZoomAndPosition() =>
        RunAsync("A user who zoomed in on a rule stays there after an edit", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(SimpleBuild);
            await GraphArea.ClickZoomInAsync();
            await GraphArea.WaitUntilIdleAsync();
            var before = (await GraphArea.ReadAsync()).View;

            await Editor.ClickRuleButtonAsync("Duplicate", "User_Schedules");
            await AssertRulesAsync("User_Schedules", "User_Schedules copy");

            Assert.Equal(before, (await GraphArea.ReadAsync()).View);
        });

    [Fact]
    public Task ClickedRule_IsSelectedAndOpensInTheEditor() =>
        RunAsync("A user can click a rule in the drawing to edit it", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(SimpleBuild);
            await ClickRuleAsync();
            await Expect(Editor.Dialog.GetByLabel("Name", new() { Exact = true })).ToHaveValueAsync("User_Schedules");
            await GraphArea.WaitUntilIdleAsync();
            Assert.True(Assert.Single((await GraphArea.ReadAsync()).Nodes).IsSelected);

            await ViewerPage.PressEscapeAsync();
            await Expect(Editor.Dialog).ToHaveCountAsync(0);
            await GraphArea.WaitUntilIdleAsync();
            Assert.False(Assert.Single((await GraphArea.ReadAsync()).Nodes).IsSelected);

            await ClickRuleAsync();
            await Editor.NameAsync("Renamed");
            await Editor.OkAsync();
            await AssertRulesAsync("Renamed");

            async Task ClickRuleAsync()
            {
                await GraphArea.WaitUntilIdleAsync();
                var rule = Assert.Single((await GraphArea.ReadAsync()).Nodes);
                await GraphArea.ClickAtAsync(rule.X, rule.Y);
            }
        });

    /// <summary>Only "Mark" sets "mark", and nothing sets "step" except the initial state.</summary>
    private const string DependentRules = """
        { "initialState": { "step": 0, "spare": 1 }, "rules": [
          { "name": "Mark", "condition": "step == 0", "transformations": { "mark": "1" } },
          { "name": "Show", "condition": "mark == 1" }, { "name": "Show", "condition": "mark == 2" } ] }
        """;

    private async Task OpenDependentRulesAsync()
    {
        using var files = new TestFiles();
        await Viewer.OpenAsync();
        await ViewerPage.ChooseBuildFileAsync(files.Write("dependent.json", DependentRules));
        await AssertRulesAsync("Mark", "Show", "Show");
    }

    [Fact]
    public Task DeletingWhatARuleNeeds_IsRefusedWithTheReason() =>
        RunAsync("A user who deletes something that a rule needs is told which rule", async () =>
        {
            await OpenDependentRulesAsync();

            await Editor.ClickRuleButtonAsync("Delete", "Mark");
            await Editor.ClickInDialogAsync("Delete");
            await Expect(Editor.Dialog).ToContainTextAsync("The variable 'mark' would not exist");
            await Editor.ClickInDialogAsync("Cancel");
            await AssertRulesAsync("Mark", "Show", "Show");

            await Editor.DeleteVariableAsync("step");
            await Expect(Editor.Dialog).ToContainTextAsync("but the rule 'Mark' uses it");
            await Editor.ClickInDialogAsync("Delete 'spare'");
            await Expect(Editor.Dialog).Not.ToContainTextAsync("spare");
            await Editor.ClickInDialogAsync("Close");
            await Expect(Editor.InitialState).Not.ToContainTextAsync("spare");
            await Expect(Editor.InitialState).ToContainTextAsync("step");
        });

    [Fact]
    public Task RuleWithTheNameOfAnother_HasAWarningWhenItIsOpened() =>
        RunAsync("A user who opens a rule is told that another one has the same name", async () =>
        {
            await OpenDependentRulesAsync();

            var rule = (await GraphArea.ReadAsync()).Nodes[2];
            await GraphArea.ClickAtAsync(rule.X, rule.Y);

            await Expect(Editor.Dialog).ToContainTextAsync("Another rule is also named 'Show'.");
        });

    [Fact]
    public Task AdvancedText_CanBeCorrectedAndShownAsRows() =>
        RunAsync("A user who forgot the quotes in advanced text can correct it with one click", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(SimpleBuild);
            await Editor.ClickRuleButtonAsync("Edit", "User_Schedules");

            await Editor.WriteConditionAsync("ui == done");
            await Editor.ClickInDialogAsync("OK");
            await Expect(Editor.Dialog).ToContainTextAsync("There is no variable 'done'.");
            await Editor.ClickInDialogAsync("Write 'done' as text");
            await Expect(Editor.AdvancedText).ToHaveValueAsync("ui == 'done'");

            await Editor.ClickInDialogAsync("Use rows");
            await Expect(Editor.Dialog).ToContainTextAsync("ui equals done");
            await Editor.OkAsync();
            await GraphArea.WaitUntilIdleAsync();
            Assert.Contains("When: ui equals done", Assert.Single((await GraphArea.ReadAsync()).Nodes).Label, StringComparison.Ordinal);
        });
}
