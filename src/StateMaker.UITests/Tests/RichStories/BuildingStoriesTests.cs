using StateMaker.UITests.Helpers;
using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;
using Xunit.Abstractions;

namespace StateMaker.UITests.Tests.RichStories;

/// <summary>Simple tests of building machines: LB-04 and LB-06.</summary>
public class BuildingStoriesTests : RichUITest
{
    public BuildingStoriesTests(ITestOutputHelper output) : base(output)
    {
    }

    [RichFact]
    public Task LB04_Build_ShowsTheMachine() =>
        RunAsync("LB-04: A tester can build the machine and see it", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(BuildFileData.Simple);
            await Viewer.BuildAsync();
            await Log.StepAsync("Check that the new machine is shown, and fits", async () =>
            {
                AssertDraws(await GraphArea.ReadAsync(), ["S0", "S1"], [new("S0", "S1", "User_Schedules")]);
                await AssertFitsAsync();
                await Expect(ViewerPage.MachineViewButton).ToHaveAttributeAsync("aria-pressed", "true");
                await Expect(ViewerPage.StatusLine).ToHaveTextAsync("Showing 2 of 2 states \u00b7 1 of 1 transitions");
                await Expect(ViewerPage.MessageArea).ToBeHiddenAsync();
            });
        });

    [RichFact]
    public Task LB04_WhileABuildIsRunning_AnotherCannotStart() =>
        RunAsync("LB-04: A tester sees that a build is running, and cannot start another", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(BuildFileData.Simple);
            await Steps.DoAsync("Start a build, and check the page while it is running", UserAction.Build, async () =>
            {
                var letBuildsGoOn = await ViewerPage.HoldBuildsAsync();
                await ViewerPage.ClickBuildAsync();
                await Expect(ViewerPage.StatusLine).ToHaveTextAsync("Building\u2026");
                await Expect(ViewerPage.BuildButton).ToBeDisabledAsync();
                letBuildsGoOn();
                await GraphArea.WaitUntilIdleAsync();
            });
            await Log.StepAsync("Check that the build is finished, and that another can start", async () =>
            {
                await Expect(ViewerPage.StatusLine).ToHaveTextAsync("Showing 2 of 2 states \u00b7 1 of 1 transitions");
                await Expect(ViewerPage.BuildButton).ToBeEnabledAsync();
                await Expect(ViewerPage.BuildButton).ToHaveTextAsync("Build");
            });
        });

    [RichFact]
    public Task LB04_BuildingAgain_RemovesTheFilter() =>
        RunAsync("LB-04: A tester can build again, which gives a new machine without the filter", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(BuildFileData.Simple);
            await Viewer.BuildAsync();
            await Filter.LoadFilterAsync(FilterFileData.FromSampleData("filter_start_state.json"));
            await Filter.SetModeAsync(ViewMode.Hide);
            await Log.StepAsync("Check that the filter is used", () => Expect(ViewerPage.StatusLine).ToHaveTextAsync(
                "Showing 1 of 2 states \u00b7 0 of 1 transitions \u00b7 1 matched filter"));

            await Viewer.BuildAsync();
            await Log.StepAsync("Check that the whole new machine is shown", async () =>
            {
                await Expect(ViewerPage.StatusLine).ToHaveTextAsync("Showing 2 of 2 states \u00b7 1 of 1 transitions");
                await Expect(ViewerPage.ActiveFilterName).ToBeHiddenAsync();
                AssertEmphasizes(await GraphArea.ReadAsync());
            });
        });

    [RichFact]
    public Task LB04_BuildThatFails_KeepsTheView() =>
        RunAsync("LB-04: A tester sees why a build fails, and still sees the rules", async () =>
        {
            var file = Files.BuildWithBadExpression();
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(file);
            var before = await ReadPageAsync();
            await Viewer.BuildAsync();
            await Log.StepAsync("Check that there is an error, and that the view is the same", async () =>
            {
                await Expect(ViewerPage.MessageArea).ToContainTextAsync(file.ExpectedError!);
                await AssertUnchangedAsync(before);
                await Expect(ViewerPage.RulesViewButton).ToHaveAttributeAsync("aria-pressed", "true");
                await Expect(ViewerPage.MachineViewButton).ToBeDisabledAsync();
                await Expect(ViewerPage.BuildButton).ToBeEnabledAsync();
            });
        });

    [RichFact]
    public Task LB04_WithoutABuildFile_BuildIsDisabled() =>
        RunAsync("LB-04: A tester cannot build without a build file", async () =>
        {
            await Viewer.OpenAsync();
            await Log.StepAsync("Check Build with nothing loaded", () => Expect(ViewerPage.BuildButton).ToBeDisabledAsync());
            await Viewer.LoadMachineAsync(CartMachine);
            await Log.StepAsync("Check Build with a machine", () => Expect(ViewerPage.BuildButton).ToBeDisabledAsync());
        });

    [RichFact]
    public Task LB06_DefaultDepthLimit_IsReported() =>
        RunAsync("LB-06: A tester sees that the default depth limit stopped the build", () => CheckBuildAsync(BuildFileData.Large, 486,
            "The build stopped at the default depth limit of 50. The machine may be incomplete."
            + " To change this, set maxDepth in the build file."));

    [RichFact]
    public Task LB06_DefaultStateLimit_IsReported() =>
        RunAsync("LB-06: A tester sees that the default limit of states stopped the build", () => CheckBuildAsync(
            Files.BuildWithLimits(maxStates: null, maxDepth: 5000), 100,
            "The build stopped at the default limit of 100 states. The machine may be incomplete."
            + " To change this, set maxStates in the build file."));

    [RichFact]
    public Task LB06_DepthLimitInTheFile_IsReportedWithoutAWarning() =>
        RunAsync("LB-06: A tester sees that the build file's own depth limit stopped the build", () => CheckBuildAsync(
            BuildFileData.Valid(MachineFile.SamplePath("build_20deep_linear.json"), new BuildOutcome(21, 20, ReachesMaxDepth: true)), 21,
            "The build stopped at the build file's depth limit of 20."));

    [RichFact]
    public Task LB06_StateLimitInTheFile_IsReportedWithoutAWarning() =>
        RunAsync("LB-06: A tester sees that the build file's own limit of states stopped the build", () => CheckBuildAsync(
            Files.BuildWithLimits(maxStates: 20, maxDepth: 5000), 20,
            "The build stopped at the build file's limit of 20 states."));

    [RichFact]
    public Task LB06_ViewerMaximum_IsReported() =>
        RunAsync("LB-06: A tester sees that the viewer's maximum stopped the build", () => CheckBuildAsync(
            Files.BuildWithLimits(maxStates: 1001, maxDepth: 5000), 1000,
            "The build stopped at the viewer's maximum of 1000 states. The machine may be incomplete."
            + " Use statemaker.console to build more states."));

    [RichFact]
    public Task LB06_BothLimits_AreReported() =>
        RunAsync("LB-06: A tester sees that both limits stopped the build", () => CheckBuildAsync(
            Files.BuildThatReachesBothLimits(), 3,
            "The build stopped at the build file's limit of 3 states and the build file's depth limit of 1."));

    [RichFact]
    public Task LB06_CompleteMachineAsLargeAsTheLimit_HasNoMessage() =>
        RunAsync("LB-06: A tester gets no message when the complete machine has exactly 100 states",
            () => CheckBuildAsync(Files.BuildOfExactly100States(), 100, null));

    private async Task CheckBuildAsync(BuildFileData file, int stateCount, string? message)
    {
        await Viewer.OpenAsync();
        await Viewer.LoadBuildFileAsync(file);
        await Viewer.BuildAsync();
        await Log.StepAsync($"Check that there are {stateCount} states, and {(message is null ? "no message" : "the right message")}", async () =>
        {
            var transitionCount = file.Outcome!.TransitionCount;
            await Expect(ViewerPage.StatusLine).ToHaveTextAsync(
                $"Showing {stateCount} of {stateCount} states \u00b7 {transitionCount} of {transitionCount} transitions");
            Assert.Equal(stateCount, (await GraphArea.ReadAsync()).Nodes.Count);
            if (message is null)
                await Expect(ViewerPage.MessageArea).ToBeHiddenAsync();
            else
                await Expect(ViewerPage.MessageArea).ToHaveTextAsync(message);
        });
    }
}
