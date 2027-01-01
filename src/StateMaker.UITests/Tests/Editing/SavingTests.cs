using System.Text.Json;
using Microsoft.Playwright;
using StateMaker.UITests.Helpers;
using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;
using Xunit.Abstractions;

namespace StateMaker.UITests.Tests.Editing;

/// <summary>Saving build files and filters, and the question before losing unsaved changes.</summary>
public class SavingTests : ViewerUITest
{
    private const string BuildJson = """
        { "initialState": { "step": 0 }, "rules": [ { "name": "Next", "condition": "step < 2", "transformations": { "step": "step + 1" } } ] }
        """;

    private const string FilterJson = """{ "filters": [ { "condition": "step == 1" }, { "condition": "step == 2" } ] }""";

    private const string MachineJson = """{ "startingStateId": "S0", "states": { "S0": { "x": 1 } }, "transitions": [] }""";

    private FileSaver? _saver;
    private FilterDialog? _dialog;
    private FilterEditor? _filterEditor;
    private BuildEditor? _buildEditor;

    public SavingTests(ITestOutputHelper output) : base(output)
    {
    }

    private FileSaver Saver => _saver ?? throw NotStarted();

    private FilterDialog Dialog => _dialog ?? throw NotStarted();

    private FilterEditor FilterEditor => _filterEditor ?? throw NotStarted();

    private BuildEditor BuildEditor => _buildEditor ?? throw NotStarted();

    // The page then downloads files. Playwright cannot use the system's save dialog.
    protected override Task PreparePageAsync() => Page.AddInitScriptAsync("delete window.showSaveFilePicker;");

    protected override void OnViewerStarted()
    {
        _saver = new FileSaver(Page, Log);
        _dialog = new FilterDialog(Page, Log);
        _filterEditor = new FilterEditor(Page, Log);
        _buildEditor = new BuildEditor(Page, Log);
    }

    /// <summary>Opens the viewer with a machine built from build.json, and filter.json. The edits
    /// are made with requests, because other tests show how a user makes them.</summary>
    private async Task OpenAsync(bool editBuild = false, bool editFilter = false)
    {
        await PostAsync("build-file", new { fileName = "build.json", content = BuildJson });
        await PostAsync("build", new { });
        await PostAsync("filter", new { fileName = "filter.json", content = FilterJson });
        if (editBuild)
            await PostAsync("build-file/rules/duplicate", new { position = 0 });
        if (editFilter)
            await PostAsync("filter/apply", new { isNew = false, rules = Array.Empty<object>() });
        await ViewerPage.GotoAsync();
        await GraphArea.WaitUntilIdleAsync();
    }

    private async Task PostAsync(string path, object body)
    {
        var response = await Page.APIRequest.PostAsync($"{ViewerUrl}/api/{path}", new() { DataObject = body });
        Assert.True(response.Ok, await response.TextAsync());
    }

    private static int CountRules(string json, string property)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty(property).GetArrayLength();
    }

    [Fact]
    public Task BuildFile_CanBeSavedAndLoadedAgain() =>
        RunAsync("A user can save an edited build file, and load it again", async () =>
        {
            await OpenAsync();
            await Viewer.ShowRulesAsync();
            await Expect(Saver.BuildMark).ToBeHiddenAsync();
            await BuildEditor.ClickRuleButtonAsync("Duplicate", "Next");
            await Expect(Saver.BuildMark).ToBeVisibleAsync();

            var (name, content) = await Saver.DownloadAsync(Saver.ClickSaveBuildFileAsync);
            Assert.Equal("build.json", name);
            await Expect(Saver.BuildMark).ToBeHiddenAsync();

            using var files = new TestFiles();
            await ViewerPage.ChooseBuildFileAsync(files.Write("again.json", content));
            await Expect(ViewerPage.ModelFileName).ToHaveTextAsync("again.json");
            await Expect(BuildEditor.RuleNames).ToHaveTextAsync(["Next", "Next copy"]);
        });

    [Fact]
    public Task Filter_CanBeSavedWithoutApplyingIt() =>
        RunAsync("A user can save the edits of a filter without applying them, and load them again", async () =>
        {
            await OpenAsync();
            await Dialog.OpenAsync();
            await Expect(Saver.FilterEditsMark).ToBeHiddenAsync();
            await FilterEditor.ClickRuleButtonAsync("Delete", 1);
            await Expect(Saver.FilterEditsMark).ToBeVisibleAsync();

            var (name, content) = await Saver.DownloadAsync(Saver.ClickSaveFilterAsync);
            Assert.Equal("filter.json", name);
            await Expect(Saver.FilterEditsMark).ToBeHiddenAsync();
            await Expect(Dialog.Dialog).ToBeVisibleAsync();
            await Expect(ViewerPage.StatusLine).ToContainTextAsync("2 matched filter");

            using var files = new TestFiles();
            await Dialog.ChooseFileAsync(files.Write("again.json", content));
            await Expect(Dialog.FileName).ToHaveTextAsync("again.json");
            await Expect(Dialog.Rules).ToHaveTextAsync(["step equals 21 state"]);
        });

    [Fact]
    public Task AppliedFilter_IsMarkedUntilItIsSaved() =>
        RunAsync("A user sees that the filter in use has unsaved changes, until it is saved", async () =>
        {
            await OpenAsync(editFilter: true);
            await Expect(Saver.FilterMark).ToBeVisibleAsync();

            await Dialog.OpenAsync();
            await Expect(Saver.FilterEditsMark).ToBeVisibleAsync();
            await Saver.DownloadAsync(Saver.ClickSaveFilterAsync);
            await Expect(Saver.FilterEditsMark).ToBeHiddenAsync();
            await Dialog.ClickCancelAsync();

            await Expect(Saver.FilterMark).ToBeHiddenAsync();
        });

    [Fact]
    public Task SavedFiles_GetTheNameThatTheUserChose() =>
        RunAsync("A user who saves under another name sees that name from then on", async () =>
        {
            await OpenAsync(editBuild: true);
            await Viewer.ShowRulesAsync();

            await Saver.UseSaveDialogAsync(null);
            await Saver.ClickSaveBuildFileAsync();
            await GraphArea.WaitUntilIdleAsync();
            await Expect(ViewerPage.ModelFileName).ToHaveTextAsync("build.json");
            await Expect(Saver.BuildMark).ToBeVisibleAsync();

            await Saver.UseSaveDialogAsync("mine.json");
            await Saver.ClickSaveBuildFileAsync();
            await Expect(ViewerPage.ModelFileName).ToHaveTextAsync("mine.json");
            await Expect(Saver.BuildMark).ToBeHiddenAsync();
            var (suggested, content) = await Saver.GetSaveDialogResultAsync();
            Assert.Equal("build.json", suggested);
            Assert.Equal(2, CountRules(content!, "rules"));

            // A new filter has no name until it is saved, and keeps it when it is applied.
            await Viewer.ShowMachineAsync();
            await Dialog.OpenAsync();
            await FilterEditor.NewFilterAsync();
            await Saver.ClickSaveFilterAsync();
            await Expect(Dialog.FileName).ToHaveTextAsync("mine.json");
            await Dialog.ClickApplyAsync();
            await Expect(ViewerPage.ActiveFilterName).ToHaveTextAsync("Filter: mine.json");
            await Expect(Saver.FilterMark).ToBeHiddenAsync();
        });

    /// <summary>An action that loses unsaved changes, and the file it loses them from (PRD 75).</summary>
    public enum LosingAction
    {
        LoadModelWithBuildFile,
        LoadBuildWithBuildFile,
        NewBuildWithBuildFile,
        LoadModelWithFilter,
        LoadBuildWithFilter,
        NewBuildWithFilter,
        BuildWithFilter,
        NewFilter,
        ChooseFilter,
        ClearFilter,
    }

    public static TheoryData<LosingAction, string> LosingActions()
    {
        var cases = new TheoryData<LosingAction, string>();
        foreach (var action in Enum.GetValues<LosingAction>())
        {
            foreach (var answer in (string[])["Save", "Discard", "Cancel"])
                cases.Add(action, answer);
        }
        return cases;
    }

    [Theory]
    [MemberData(nameof(LosingActions))]
    public Task ActionThatLosesChanges_AsksFirst(LosingAction action, string answer) =>
        RunAsync($"A user who chooses {action} with unsaved changes is asked first, and answers {answer}", async () =>
        {
            var losesBuildFile = action is LosingAction.LoadModelWithBuildFile or LosingAction.LoadBuildWithBuildFile
                or LosingAction.NewBuildWithBuildFile;
            await OpenAsync(editBuild: losesBuildFile, editFilter: !losesBuildFile);
            using var files = new TestFiles();
            var (button, pickedFile, nameAfter, expectedName) = Describe(action, files);
            if (action is LosingAction.NewFilter or LosingAction.ChooseFilter or LosingAction.ClearFilter)
                await Dialog.OpenAsync();
            var name = losesBuildFile ? "build.json" : "filter.json";

            await button.ClickAsync();
            await Expect(Saver.Question).ToContainTextAsync($"'{name}' has unsaved changes");

            if (answer == "Cancel")
            {
                await Saver.AnswerAsync(answer);
                await Expect(Saver.Question).ToHaveCountAsync(0);
                await GraphArea.WaitUntilIdleAsync();
                await Expect(ViewerPage.ModelFileName).ToHaveTextAsync("build.json");
                await Expect(ViewerPage.ActiveFilterName).ToHaveTextAsync("Filter: filter.json");
                await Expect(losesBuildFile ? Saver.BuildMark : Saver.FilterMark).ToBeVisibleAsync();
                return;
            }

            async Task AnswerAsync()
            {
                if (answer == "Save")
                {
                    var (savedName, content) = await Saver.DownloadAsync(() => Saver.AnswerAsync(answer));
                    Assert.Equal(name, savedName);
                    Assert.Equal(losesBuildFile ? 2 : 0, CountRules(content, losesBuildFile ? "rules" : "filters"));
                }
                else
                {
                    await Saver.AnswerAsync(answer);
                }
            }

            if (pickedFile is null)
            {
                await AnswerAsync();
            }
            else
            {
                var chooser = await Page.RunAndWaitForFileChooserAsync(AnswerAsync);
                await chooser.SetFilesAsync(pickedFile);
            }
            await Expect(nameAfter).ToHaveTextAsync(expectedName);
            await Expect(Saver.Question).ToHaveCountAsync(0);
        });

    private (ILocator Button, string? PickedFile, ILocator NameAfter, string ExpectedName) Describe(LosingAction action, TestFiles files) =>
        action switch
        {
            LosingAction.LoadModelWithBuildFile or LosingAction.LoadModelWithFilter =>
                (ViewerPage.LoadModelButton, files.Write("m.json", MachineJson), ViewerPage.ModelFileName, "m.json"),
            LosingAction.LoadBuildWithBuildFile or LosingAction.LoadBuildWithFilter =>
                (ViewerPage.LoadBuildButton, files.Write("other.json", BuildJson), ViewerPage.ModelFileName, "other.json"),
            LosingAction.NewBuildWithBuildFile or LosingAction.NewBuildWithFilter =>
                (BuildEditor.NewBuildButton, null, ViewerPage.ModelFileName, "new-build.json"),
            LosingAction.BuildWithFilter => (ViewerPage.BuildButton, null, ViewerPage.ActiveFilterName, ""),
            LosingAction.NewFilter => (FilterEditor.NewFilterButton, null, Dialog.FileName, "new-filter.json"),
            LosingAction.ChooseFilter =>
                (FilterEditor.ChooseFileButton, files.Write("other.json", FilterJson), Dialog.FileName, "other.json"),
            LosingAction.ClearFilter => (Dialog.ClearButton, null, Dialog.FileName, "No filter loaded"),
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
        };

    [Fact]
    public Task BothFilesUnsaved_AsksAboutEach() =>
        RunAsync("A user with an unsaved build file and filter is asked about each", async () =>
        {
            await OpenAsync(editBuild: true, editFilter: true);

            await BuildEditor.NewBuildAsync();
            await Expect(Saver.Question).ToContainTextAsync("The build file 'build.json'");
            await Saver.DownloadAsync(() => Saver.AnswerAsync("Save"));
            await Expect(Saver.Question).ToContainTextAsync("The filter 'filter.json'");
            await Saver.AnswerAsync("Cancel");

            await Expect(Saver.Question).ToHaveCountAsync(0);
            await Expect(ViewerPage.ModelFileName).ToHaveTextAsync("build.json");
            await Expect(Saver.BuildMark).ToBeHiddenAsync();
            await Expect(Saver.FilterMark).ToBeVisibleAsync();
        });

    [Fact]
    public Task Build_DoesNotAskIfItKeepsTheFilter() =>
        RunAsync("A user who keeps the filter after a build is not asked, and keeps the changes", async () =>
        {
            await OpenAsync(editBuild: true, editFilter: true);
            await PostAsync("filter/keep", new { keep = true });
            await ViewerPage.RefreshAsync();

            await Viewer.BuildAsync();

            await Expect(Saver.Question).ToHaveCountAsync(0);
            await Expect(Saver.FilterMark).ToBeVisibleAsync();
            await Expect(Saver.BuildMark).ToBeVisibleAsync();
            await Expect(BuildEditor.OutOfDateMark).ToBeHiddenAsync();
        });

    [Fact]
    public Task CancelledSave_StopsTheAction() =>
        RunAsync("A user who cancels the save dialog keeps everything as it was", async () =>
        {
            await OpenAsync(editBuild: true);
            await Saver.UseSaveDialogAsync(null);

            await BuildEditor.NewBuildAsync();
            await Saver.AnswerAsync("Save");

            await Expect(Saver.Question).ToHaveCountAsync(0);
            await Expect(ViewerPage.ModelFileName).ToHaveTextAsync("build.json");
            await Expect(Saver.BuildMark).ToBeVisibleAsync();
        });

    [Fact]
    public Task PickerThatTheBrowserRefuses_IsExplained() =>
        RunAsync("A user is told to choose the command again if the browser opens no picker after a save", async () =>
        {
            await OpenAsync(editBuild: true);
            await Saver.UseSaveDialogAsync("mine.json");

            await ViewerPage.LoadBuildButton.ClickAsync();
            await Saver.AnswerAsync("Save");
            await Expect(ViewerPage.MessageArea).ToContainTextAsync("Choose Load Build again");

            await ViewerPage.OpenBuildPickerAsync();
        });

    [Theory]
    [InlineData("nothing", false)]
    [InlineData("build file", true)]
    [InlineData("filter", true)]
    [InlineData("edits on the Filter screen", true)]
    public Task ClosingTheTab_WarnsOnlyAboutUnsavedChanges(string unsaved, bool warns) =>
        RunAsync($"A user closes the tab with unsaved changes in: {unsaved}", async () =>
        {
            await OpenAsync(editBuild: unsaved == "build file", editFilter: unsaved == "filter");
            await Dialog.OpenAsync(); // Browsers warn only after the user has done something.
            if (unsaved == "edits on the Filter screen")
                await FilterEditor.ClickRuleButtonAsync("Delete", 1);

            var warning = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            Page.Close += (_, _) => warning.TrySetResult("closed");
            Page.Dialog += async (_, dialog) =>
            {
                warning.TrySetResult(dialog.Type);
                await dialog.AcceptAsync();
            };
            // Nothing can be drawn or traced after this.
            await Page.CloseAsync(new() { RunBeforeUnload = true });

            Assert.Equal(warns ? "beforeunload" : "closed", await warning.Task.WaitAsync(TimeSpan.FromSeconds(10)));
        });

    [Fact]
    public Task FilterInUse_IsSavedWithItsRules() =>
        RunAsync("A user who saves the filter when asked gets a file with its rules", async () =>
        {
            await OpenAsync();
            await PostAsync("filter/apply", new
            {
                isNew = true,
                rules = new[] { new { condition = new { advancedText = "step % 2 == 0" }, attributes = Array.Empty<object>() } },
            });
            await ViewerPage.RefreshAsync();

            await BuildEditor.NewBuildAsync();
            var (name, content) = await Saver.DownloadAsync(() => Saver.AnswerAsync("Save"));

            Assert.Equal("new-filter.json", name);
            using var document = JsonDocument.Parse(content);
            var rule = Assert.Single(document.RootElement.GetProperty("filters").EnumerateArray());
            Assert.Equal("step % 2 == 0", rule.GetProperty("condition").GetString());
            await Expect(ViewerPage.ModelFileName).ToHaveTextAsync("new-build.json");
        });

    [Fact]
    public Task FailedSave_IsExplained() =>
        RunAsync("A user whose file cannot be written is told why, and the changes stay unsaved", async () =>
        {
            await OpenAsync(editBuild: true);
            await Viewer.ShowRulesAsync();
            await Saver.UseSaveDialogAsync("mine.json", problem: "The disk is full.");

            await Saver.ClickSaveBuildFileAsync();

            await Expect(ViewerPage.MessageArea).ToContainTextAsync("Could not save the build file: The disk is full.");
            await Expect(ViewerPage.ModelFileName).ToHaveTextAsync("build.json");
            await Expect(Saver.BuildMark).ToBeVisibleAsync();
        });
}
