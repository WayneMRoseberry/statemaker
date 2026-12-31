using StateMaker.UITests.Helpers;
using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;
using Xunit.Abstractions;

namespace StateMaker.UITests.Tests.RichStories;

/// <summary>Simple tests of loading files: VM-01, VM-09 and LB-01.</summary>
public class LoadingStoriesTests : RichUITest
{
    public LoadingStoriesTests(ITestOutputHelper output) : base(output)
    {
    }

    [RichFact]
    public Task VM01_FileOnTheCommandLine_IsShownAsAGraph() =>
        RunAsync("VM-01: A tester can start the viewer with a machine file and see its graph", async () =>
        {
            var machine = CartMachine;
            await StartViewerAsync(machine);
            await Viewer.OpenAsync();
            await Log.StepAsync("Check that every state and transition is shown, with its label", async () =>
            {
                var drawn = await GraphArea.ReadAsync();
                AssertDraws(drawn, machine.Content!);
                Assert.Equal("S0", Assert.Single(drawn.Nodes, n => n.IsStart).Id);
                AssertEmphasizes(drawn);
                await AssertFitsAsync();
                await Expect(ViewerPage.ModelFileName).ToHaveTextAsync(machine.FileName);
                await Expect(ViewerPage.StatusLine).ToHaveTextAsync("Showing 9 of 9 states \u00b7 10 of 10 transitions");
            });
        });

    [RichFact]
    public Task VM01_FileFromTheMenu_IsShown() =>
        RunAsync("VM-01: A tester can start without a file, and open one from the menu", async () =>
        {
            await Viewer.OpenAsync();
            await Log.StepAsync("Check that the page says to load a model", () => Expect(ViewerPage.GraphPlaceholder).ToHaveTextAsync(
                "No model loaded. Use Load Model to open a state machine file, or Load Build to open a build file."));

            await Viewer.LoadMachineAsync(CartMachine);
            await Log.StepAsync("Check that the machine is shown", async () =>
            {
                await Expect(ViewerPage.StatusLine).ToHaveTextAsync("Showing 9 of 9 states \u00b7 10 of 10 transitions");
                await Expect(ViewerPage.GraphPlaceholder).ToBeHiddenAsync();
                AssertDraws(await GraphArea.ReadAsync(), CartMachine.Content!);
            });
        });

    // The command line prints the same error in the console. These tests do not go through the
    // command line, so they check the viewer's log instead.
    [RichTheory]
    [InlineData("machine_empty_states.json", "is not a valid state machine")]
    [InlineData("does-not-exist.json", "The file was not found.")]
    public Task VM01_CommandLineFileThatCannotBeLoaded_IsReported(string fileName, string reason) =>
        RunAsync($"VM-01: A tester sees why the command-line file {fileName} cannot be loaded", async () =>
        {
            await StartViewerAsync(new MachineFile(MachineFile.SamplePath(fileName), null));
            await Viewer.OpenAsync();
            await Log.StepAsync("Check that the page and the log give the same error", async () =>
            {
                await Expect(ViewerPage.MessageArea).ToContainTextAsync(fileName);
                await Expect(ViewerPage.MessageArea).ToContainTextAsync(reason);
                var message = await ViewerPage.MessageArea.TextContentAsync();
                Assert.StartsWith("Could not load '", message, StringComparison.Ordinal);
                Assert.Contains(ViewerLogs.Entries.Since(0), e => e.Message.Contains(message!, StringComparison.Ordinal));
            });

            await Viewer.LoadMachineAsync(CartMachine);
            await Log.StepAsync("Check that another file can still be loaded", async () =>
            {
                await Expect(ViewerPage.StatusLine).ToHaveTextAsync(CartMachine.WholeMachineStatus);
                await Expect(ViewerPage.MessageArea).ToBeHiddenAsync();
            });
        });

    [RichFact]
    public Task VM09_AnotherMachine_ReplacesEverything() =>
        RunAsync("VM-09: A user can open another machine, which replaces the build file, machine and filter", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(BuildFileData.Simple);
            await Viewer.BuildAsync();
            await Filter.LoadFilterAsync(FilterFileData.FromSampleData("filter_start_state.json"));
            await Graph.ClickStateAsync("S0");
            await Log.StepAsync("Check that there is something to replace", async () =>
            {
                await Expect(DetailPanel.Title).ToHaveTextAsync("State S0");
                await Expect(ViewerPage.ActiveFilterName).ToBeVisibleAsync();
            });

            await Viewer.LoadMachineAsync(CartMachine);
            await Log.StepAsync("Check that only the new machine is there", async () =>
            {
                var drawn = await GraphArea.ReadAsync();
                AssertDraws(drawn, CartMachine.Content!);
                AssertEmphasizes(drawn);
                Assert.DoesNotContain(drawn.Nodes, n => n.IsSelected);
                await Expect(ViewerPage.ModelFileName).ToHaveTextAsync(CartMachine.FileName);
                await Expect(ViewerPage.StatusLine).ToHaveTextAsync(CartMachine.WholeMachineStatus);
                await Expect(ViewerPage.ActiveFilterName).ToBeHiddenAsync();
                await Expect(DetailPanel.Panel).ToBeHiddenAsync();
                await Expect(ViewerPage.BuildButton).ToBeDisabledAsync();
                await Expect(ViewerPage.RulesViewButton).ToBeDisabledAsync();
                await AssertFitsAsync();
            });
        });

    [RichTheory]
    [InlineData("machine_empty_states.json")]
    [InlineData("machine_invalid_nonexistent_nodes_in_transitions.json")]
    [InlineData("build_20deep_linear.json")]
    public Task VM09_FileThatIsNotAMachine_ChangesNothing(string fileName) =>
        RunAsync($"VM-09: A user who picks {fileName}, which is not a valid machine, keeps the old machine and filter", async () =>
        {
            await OpenCartMachineAsync();
            await Filter.LoadFilterAsync(FishFilter);
            var before = await ReadPageAsync();

            await Viewer.LoadMachineAsync(new MachineFile(MachineFile.SamplePath(fileName), null));
            await Log.StepAsync("Check that there is an error, and that nothing changed", async () =>
            {
                await Expect(ViewerPage.MessageArea).ToContainTextAsync($"Could not load '{fileName}': ");
                await AssertUnchangedAsync(before);
            });
        });

    [RichFact]
    public Task VM09_SameFileAfterAChange_ShowsTheChange() =>
        RunAsync("VM-09: A user can load the same file again after changing it", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadMachineAsync(Files.CopyMachine(CartMachine, "machine.json"));

            var changed = Files.CopyMachine(MachineFile.FromSampleData("machine_20deep_linear.json"), "machine.json");
            await Viewer.LoadMachineAsync(changed);
            await Log.StepAsync("Check that the changed machine is shown", async () =>
            {
                await Expect(ViewerPage.ModelFileName).ToHaveTextAsync("machine.json");
                await Expect(ViewerPage.StatusLine).ToHaveTextAsync("Showing 21 of 21 states \u00b7 20 of 20 transitions");
                AssertDraws(await GraphArea.ReadAsync(), changed.Content!);
            });
        });

    [RichFact]
    public Task LB01_ValidBuildFile_ReplacesWhatWasLoaded() =>
        RunAsync("LB-01: A tester can load a build file, which replaces the machine and the filter", async () =>
        {
            await OpenCartMachineAsync();
            await Filter.LoadFilterAsync(FishFilter);

            await Viewer.LoadBuildFileAsync(BuildFileData.Simple);
            await Log.StepAsync("Check that the rules are shown, and that nothing has been built", async () =>
            {
                Assert.StartsWith("User_Schedules\n",
                    Assert.Single((await GraphArea.ReadAsync()).Nodes, n => n.IsRule).Label, StringComparison.Ordinal);
                await Expect(ViewerPage.RulesViewButton).ToHaveAttributeAsync("aria-pressed", "true");
                await Expect(ViewerPage.ModelFileName).ToHaveTextAsync("simple-build.json");
                await Expect(ViewerPage.BuildButton).ToBeEnabledAsync();
                await Expect(ViewerPage.MachineViewButton).ToBeDisabledAsync();
                await Expect(ViewerPage.ActiveFilterName).ToBeHiddenAsync();
                await Expect(ViewerPage.MessageArea).ToBeHiddenAsync();
            });

            await Viewer.BuildAsync();
            await Log.StepAsync("Check that the filter does not come back with the new machine", async () =>
            {
                await Expect(ViewerPage.ActiveFilterName).ToBeHiddenAsync();
                AssertEmphasizes(await GraphArea.ReadAsync());
            });
        });

    [RichTheory]
    [InlineData(BuildFault.EmptyFile)]
    [InlineData(BuildFault.InvalidJson)]
    [InlineData(BuildFault.NoInitialState)]
    [InlineData(BuildFault.NoRules)]
    [InlineData(BuildFault.RuleWithoutName)]
    [InlineData(BuildFault.RuleWithoutCondition)]
    [InlineData(BuildFault.UnknownStrategy)]
    [InlineData(BuildFault.MaxStatesNotWhole)]
    [InlineData(BuildFault.MaxStatesZero)]
    [InlineData(BuildFault.MaxStatesNegative)]
    [InlineData(BuildFault.MaxDepthZero)]
    [InlineData(BuildFault.MaxDepthNegative)]
    [InlineData(BuildFault.UndefinedVariableInCondition)]
    [InlineData(BuildFault.UndefinedVariableInTransformation)]
    public Task LB01_BuildFileWithAFault_ChangesNothing(BuildFault fault) =>
        RunAsync($"LB-01: A tester who picks a build file with the fault {fault} keeps what was loaded",
            () => CheckRefusedAsync(Files.BuildWithFault(fault)));

    // The DLL in the file does not exist, so an attempt to load it would give another message.
    [RichFact]
    public Task LB01_CustomRule_IsRefused() =>
        RunAsync("LB-01: A tester sees that the viewer does not support custom rules",
            () => CheckRefusedAsync(Files.BuildWithCustomRule()));

    private async Task CheckRefusedAsync(BuildFileData file)
    {
        await OpenCartMachineAsync();
        await Filter.LoadFilterAsync(FishFilter);
        var before = await ReadPageAsync();

        await Viewer.LoadBuildFileAsync(file);
        await Log.StepAsync("Check that the error names the fault, and that nothing changed", async () =>
        {
            await Expect(ViewerPage.MessageArea).ToContainTextAsync($"Could not load '{file.FileName}': ");
            await Expect(ViewerPage.MessageArea).ToContainTextAsync(file.ExpectedError!);
            await AssertUnchangedAsync(before);
            await Expect(ViewerPage.BuildButton).ToBeDisabledAsync();
            await Expect(ViewerPage.RulesViewButton).ToBeDisabledAsync();
        });
    }
}
