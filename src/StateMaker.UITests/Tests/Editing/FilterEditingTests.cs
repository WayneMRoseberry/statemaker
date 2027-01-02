using StateMaker.UITests.Helpers;
using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;
using Xunit.Abstractions;

namespace StateMaker.UITests.Tests.Editing;

/// <summary>One plain path for each way to edit a filter. The details are in the component tests.</summary>
public class FilterEditingTests : ViewerUITest
{
    private const string TwoRules = """
        { "filters": [ { "condition": "ui == 'alerts'", "attributes": { "color": "red" } }, { "condition": "vha == true" } ] }
        """;

    private FilterDialog? _dialog;
    private FilterEditor? _editor;
    private BuildEditor? _buildEditor;

    public FilterEditingTests(ITestOutputHelper output) : base(output)
    {
    }

    private FilterDialog Dialog => _dialog ?? throw NotStarted();

    private FilterEditor Editor => _editor ?? throw NotStarted();

    private BuildEditor BuildEditor => _buildEditor ?? throw NotStarted();

    protected override void OnViewerStarted()
    {
        _dialog = new FilterDialog(Page, Log);
        _editor = new FilterEditor(Page, Log);
        _buildEditor = new BuildEditor(Page, Log);
    }

    /// <summary>Builds a machine where "ui" is "alerts" in S0 and "blueai" in S1, and "vha" is true in both.</summary>
    private async Task BuildSimpleMachineAsync()
    {
        await Viewer.OpenAsync();
        await Viewer.LoadBuildFileAsync(BuildFileData.Valid(
            Path.Combine(AppContext.BaseDirectory, "samples", "simple-build.json"), new BuildOutcome(2, 1)));
        await Viewer.BuildAsync();
    }

    private async Task OpenLoadedFilterAsync()
    {
        using var files = new TestFiles();
        await BuildSimpleMachineAsync();
        await Dialog.OpenAsync();
        await Dialog.ChooseFileAsync(files.Write("two.json", TwoRules));
        await AssertRulesAsync("ui equals alerts1 statecolor=\"red\"", "vha is true2 states");
    }

    private Task AssertRulesAsync(params string[] texts) => Expect(Dialog.Rules).ToHaveTextAsync(texts);

    private async Task AssertMatchesAsync(params string[] states)
    {
        await GraphArea.WaitUntilIdleAsync();
        var drawn = await GraphArea.ReadAsync();
        Assert.Equal(states, drawn.Nodes.Where(n => n.HasRedBorder).Select(n => n.Id));
    }

    [Fact]
    public Task NewFilter_CanBeMadeAndApplied() =>
        RunAsync("A user can make a filter from nothing and apply it", async () =>
        {
            await BuildSimpleMachineAsync();
            await Dialog.OpenAsync();
            await Editor.NewFilterAsync();
            await Expect(Dialog.FileName).ToHaveTextAsync("new-filter.json");
            await Expect(Dialog.NoRulesText).ToBeVisibleAsync();
            await Expect(Dialog.ModeOption(ViewMode.Emphasize)).ToBeCheckedAsync();

            await Editor.AddRuleAsync();
            await Editor.AddConditionAsync("ui", "blueai");
            await Editor.AddAttributeAsync("color", "blue");
            await Editor.OkAsync();
            await AssertRulesAsync("ui equals blueaicount unknowncolor=\"blue\"");
            await AssertMatchesAsync();

            await Dialog.ClickApplyAsync();
            await Expect(Dialog.Dialog).ToBeHiddenAsync();
            await AssertMatchesAsync("S1");
            await Expect(ViewerPage.ActiveFilterName).ToHaveTextAsync("Filter: new-filter.json");
            await Dialog.OpenAsync();
            await AssertRulesAsync("ui equals blueai1 statecolor=\"blue\"");
        });

    [Fact]
    public Task LoadedFilter_CanBeEdited() =>
        RunAsync("A user can change, duplicate, move and delete the rules of a filter, and apply them with a mode", async () =>
        {
            await OpenLoadedFilterAsync();

            await Editor.ClickRuleButtonAsync("Edit", 1);
            await Editor.SetValueAsync("blueai");
            await Editor.OkAsync();
            await AssertRulesAsync("ui equals blueaicount unknowncolor=\"red\"", "vha is true2 states");
            await Editor.ClickRuleButtonAsync("Duplicate", 1);
            await Editor.MoveRuleAsync(3, "up");
            await Editor.ClickRuleButtonAsync("Delete", 2);
            await AssertRulesAsync("ui equals blueaicount unknowncolor=\"red\"", "ui equals blueaicount unknowncolor=\"red\"");
            await AssertMatchesAsync("S0", "S1"); // Nothing is applied yet.

            await Dialog.SelectModeAsync(ViewMode.Hide);
            await Dialog.ClickApplyAsync();
            await Expect(ViewerPage.StatusLine).ToContainTextAsync("Showing 1 of 2 states");
            await Expect(ViewerPage.ActiveFilterName).ToHaveTextAsync("Filter: two.json");
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task CancelledEdit_IsDiscardedAfterAQuestion(bool withEscape) =>
        RunAsync("A user who cancels is asked first, and then loses only the edits", async () =>
        {
            await OpenLoadedFilterAsync();
            await Editor.ClickRuleButtonAsync("Delete", 1);

            Task CancelAsync() => withEscape ? ViewerPage.PressEscapeAsync() : Dialog.ClickCancelAsync();
            await CancelAsync();
            await Editor.AnswerDiscardAsync("Keep editing");
            await AssertRulesAsync("vha is true2 states");
            await CancelAsync();
            await Editor.AnswerDiscardAsync("Discard");
            await Expect(Dialog.Dialog).ToBeHiddenAsync();

            await Dialog.OpenAsync();
            await Expect(Dialog.Rules).ToHaveCountAsync(2);
            await Dialog.ClickCancelAsync(); // Without edits, nothing is asked.
            await Expect(Dialog.Dialog).ToBeHiddenAsync();
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Build_KeepsTheFilterOnlyIfAsked(bool keep) =>
        RunAsync("A user can choose whether a build keeps the filter", async () =>
        {
            await OpenLoadedFilterAsync();
            if (keep)
                await Editor.KeepFilterOption.CheckAsync();
            await Dialog.ClickCancelAsync();

            await Viewer.BuildAsync();

            if (keep)
                await Expect(ViewerPage.ActiveFilterName).ToHaveTextAsync("Filter: two.json");
            else
                await Expect(ViewerPage.ActiveFilterName).ToBeHiddenAsync();
            await Dialog.OpenAsync();
            await Expect(Editor.KeepFilterOption).ToBeCheckedAsync(new() { Checked = keep });
        });

    [Fact]
    public Task FilterForAVariableThatIsNotInTheMachineYet_SaysWhyItCannotBeApplied() =>
        RunAsync("A user can write a filter for a new variable, and use it after the next build", async () =>
        {
            await BuildSimpleMachineAsync();
            await Viewer.ShowRulesAsync();
            await BuildEditor.AddVariableAsync("count", "Number", "0");
            await Viewer.ShowMachineAsync();

            await Dialog.OpenAsync();
            await Editor.NewFilterAsync();
            await Editor.AddRuleAsync();
            await Editor.AddConditionAsync("count (not in the machine yet)", "0");
            await Editor.ClickInEditorAsync("OK");
            await Expect(Editor.RuleDialog).ToContainTextAsync("No state has the variable 'count'");
            await Editor.OkAsync();

            await Dialog.ClickApplyAsync();
            await Expect(Dialog.Message).ToContainTextAsync("Rule 1: This condition does not work on this machine, because not every state has 'count'.");
            await Expect(Dialog.Rules).ToHaveCountAsync(1);
            await AssertMatchesAsync();
        });

    [Fact]
    public Task KeptFilterThatDoesNotWork_SaysWhy() =>
        RunAsync("A user can see why a filter that was kept is not applied to the new machine", async () =>
        {
            await OpenLoadedFilterAsync();
            await Editor.KeepFilterOption.CheckAsync();
            await Dialog.ClickCancelAsync();
            await Viewer.ShowRulesAsync();
            await BuildEditor.RenameVariableAsync("vha", "other");
            await Viewer.BuildAsync();

            await Expect(ViewerPage.MessageArea).ToContainTextAsync("The filter 'two.json' is not applied. Rule 2:");
            await Expect(ViewerPage.ActiveFilterName).ToHaveTextAsync("Filter: two.json (not applied)");
            await Expect(ViewerPage.StatusLine).ToHaveTextAsync("Showing 2 of 2 states \u00b7 1 of 1 transitions");
            await Dialog.OpenAsync();
            await Expect(Dialog.Message).ToContainTextAsync("The filter 'two.json' is not applied. Rule 2:");
            await AssertRulesAsync("ui equals alertscount unknowncolor=\"red\"", "vha is truecount unknown");
        });

    [Fact]
    public Task AttributeWithAList_IsAlwaysShownTheSame() =>
        RunAsync("A user sees an attribute with a list as its value in the same way before and after editing its rule", async () =>
        {
            const string AfterLoading = "ui equals alerts1 statelist=\"[1,2]\", object=\"{\\\"a\\\":1}\"";
            using var files = new TestFiles();
            await BuildSimpleMachineAsync();
            await Dialog.OpenAsync();
            await Dialog.ChooseFileAsync(files.Write("list.json",
                """{ "filters": [ { "condition": "ui == 'alerts'", "attributes": { "list": [1,2], "object": {"a":1} } } ] }"""));
            await AssertRulesAsync(AfterLoading);

            await Editor.ClickRuleButtonAsync("Edit", 1);
            await Editor.SetValueAsync("blueai");
            await Editor.OkAsync();
            await AssertRulesAsync(AfterLoading.Replace("alerts1 state", "blueaicount unknown", StringComparison.Ordinal));

            await Dialog.ClickApplyAsync();
            await AssertMatchesAsync("S1");
            await Dialog.OpenAsync();
            await AssertRulesAsync(AfterLoading.Replace("alerts", "blueai", StringComparison.Ordinal));
        });

    [Fact]
    public Task RuleThatWasOnlyLookedAt_IsNotEdited() =>
        RunAsync("A user who opens a filter rule and changes nothing still sees its count, and keeps what cannot be edited", async () =>
        {
            using var files = new TestFiles();
            await BuildSimpleMachineAsync();
            await Dialog.OpenAsync();
            await Dialog.ChooseFileAsync(files.Write("list.json",
                """{ "filters": [ { "condition": "ui == 'alerts'", "attributes": { "none": null } } ] }"""));
            await AssertRulesAsync("ui equals alerts1 statenone=null");

            await Editor.ClickRuleButtonAsync("Edit", 1);
            await Editor.OkAsync();
            await AssertRulesAsync("ui equals alerts1 statenone=null");

            await Editor.ClickRuleButtonAsync("Edit", 1);
            await Editor.SetValueAsync("blueai");
            await Editor.OkAsync();
            await AssertRulesAsync("ui equals blueaicount unknownnone=null");

            await Editor.ClickRuleButtonAsync("Delete", 1);
            await Expect(Dialog.NoRulesText).ToBeVisibleAsync();
        });
}
