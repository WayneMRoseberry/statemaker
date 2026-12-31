using StateMaker.UITests.Helpers;
using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;
using Xunit.Abstractions;

namespace StateMaker.UITests.Tests.RichStories;

/// <summary>
/// Shows that the parts of the suite work together: files, page objects, helpers and records.
/// If these fail, look here before looking at the other tests of the suite.
/// </summary>
public class SuiteSetupTests : RichUITest
{
    public SuiteSetupTests(ITestOutputHelper output) : base(output)
    {
    }

    [RichFact]
    public Task LoadClickAndSave_WorkTogether() =>
        RunAsync("A test can load a machine, look at a state and save a file", async () =>
        {
            var machine = MachineFile.FromSampleData("machine_cart_3options_select_buy.json");
            await Viewer.OpenAsync();
            await Viewer.LoadMachineAsync(machine);
            await Log.StepAsync("Check that the drawing can be read", async () =>
            {
                var drawn = await GraphArea.ReadAsync();
                Assert.Equal(machine.Content!.States.Select(s => s.Id), drawn.Nodes.Select(n => n.Label));
                Assert.Equal(machine.Content.Transitions,
                    drawn.Edges.Select(e => new TransitionContent(e.Source, e.Target, e.Label)));
                Assert.Equal("S0", Assert.Single(drawn.Nodes, n => n.IsStart).Id);
            });

            var clicked = await Graph.ClickStateAsync("S5");
            await Log.StepAsync("Check that the state is selected and its details are shown", async () =>
            {
                Assert.True(clicked);
                await Expect(DetailPanel.Title).ToHaveTextAsync("State S5");
                Assert.Equal([new("step", "3"), new("cart", "\"fish\""), new("displayed", "\"cart\"")],
                    await DetailPanel.ReadVariablesAsync());
                Assert.Equal("S5", Assert.Single((await GraphArea.ReadAsync()).Nodes, n => n.IsSelected).Id);
            });

            var saved = await Save.SaveMachineAsync();
            await Log.StepAsync("Check that the saved file has the same machine", () =>
            {
                Assert.Equal(machine.FileName, saved.SuggestedName);
                Assert.Equivalent(machine.Content, SavedFiles.ReadMachine(saved), strict: true);
                return Task.CompletedTask;
            });
            await Log.StepAsync("Check that the viewer's log and the browser were recorded", () =>
            {
                Assert.Contains(ViewerLogs.Entries.Since(0), e => e.Message.StartsWith("Loaded machine", StringComparison.Ordinal));
                Assert.Empty(BrowserMonitor.Console.Since(0));
                Assert.Empty(BrowserMonitor.PageErrors.Since(0));
                Assert.Empty(BrowserMonitor.FailedResponses.Since(0));
                return Task.CompletedTask;
            });
        });

    [RichFact]
    public Task BuildFilterAndSave_WorkTogether() =>
        RunAsync("A test can build, filter, switch views, and save every kind of file", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(BuildFileData.Simple);
            await Log.StepAsync("Check that the rules and the build file panel can be read", async () =>
            {
                Assert.Equal("User_Schedules\n\nWhen: ui == 'alerts'\nui = 'blueai'",
                    Assert.Single((await GraphArea.ReadAsync()).Nodes, n => n.IsRule).Label);
                Assert.Equal([new("ui", "\"alerts\""), new("vha", "true")], await BuildPanel.ReadInitialStateAsync());
                Assert.Equal(
                    [new("maxStates", "20"), new("maxDepth", "50 (default)"), new("explorationStrategy", "\"BreadthFirstSearch\"")],
                    await BuildPanel.ReadConfigurationAsync());
            });

            await Viewer.BuildAsync();
            await Filter.LoadFilterAsync(FilterFileData.FromSampleData("filter_start_state.json"));
            await Viewer.ShowRulesAsync();
            await Viewer.ShowMachineAsync();
            await Viewer.RefreshAsync();
            await Log.StepAsync("Check that the filter is still active", async () =>
            {
                await Expect(ViewerPage.ActiveFilterName).ToHaveTextAsync("Filter: filter_start_state.json");
                var match = Assert.Single((await GraphArea.ReadAsync()).Nodes, n => n.HasRedBorder && n.HasBoldLabel);
                Assert.Equal("S0", match.Id);
            });

            var full = await Save.SaveFilteredMachineAsync(JsonScope.Full);
            var mermaid = await Save.SaveMermaidAsync();
            var jpg = await Save.SaveJpgAsync(1);
            var largeJpg = await Save.SaveJpgAsync(2);
            await Filter.SetModeAsync(ViewMode.Hide);
            var visible = await Save.SaveFilteredMachineAsync(JsonScope.Visible);
            await Log.StepAsync("Check that every saved file can be read", async () =>
            {
                Assert.Equal(["S0", "S1"], SavedFiles.ReadMachine(full).States.Select(s => s.Id));
                Assert.Equal(["S1"], SavedFiles.ReadMachine(visible).States.Select(s => s.Id));

                var chart = SavedFiles.ReadMermaid(mermaid);
                Assert.Equal(["S0", "S1"], chart.StateIds);
                Assert.Equal("S0", chart.StartingStateId);
                Assert.Equal([new("S0", "S1", "User_Schedules")], chart.Transitions);
                Assert.Equal(["S0"], chart.EmphasizedStateIds);

                var image = await SavedFiles.ReadJpgAsync(jpg);
                var largeImage = await SavedFiles.ReadJpgAsync(largeJpg);
                Assert.False(image.IsBlank);
                Assert.InRange((double)largeImage.Width / image.Width, 1.95, 2.05);
            });

            await Filter.ClearAsync();
            await Log.StepAsync("Check that the filter is gone", () => Expect(ViewerPage.ActiveFilterName).ToBeHiddenAsync());
        });

    [RichFact]
    public Task MovingAround_KeepsStatesClickable() =>
        RunAsync("A test can zoom and move the drawing, and still click a state", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadMachineAsync(MachineFile.FromSampleData("machine_cart_3options_select_buy.json"));
            var start = await GraphArea.ReadAsync();

            await Graph.ZoomInAsync();
            var zoomedIn = await GraphArea.ReadAsync();
            await Graph.ZoomOutWithWheelAsync();
            var wheeledOut = await GraphArea.ReadAsync();
            await Graph.ZoomInWithWheelAsync();
            var wheeledIn = await GraphArea.ReadAsync();
            await Graph.ZoomOutAsync();
            var zoomedOut = await GraphArea.ReadAsync();
            await Log.StepAsync("Check that every way to zoom works", () =>
            {
                Assert.True(zoomedIn.View.Zoom > start.View.Zoom);
                Assert.True(wheeledOut.View.Zoom < zoomedIn.View.Zoom);
                Assert.True(wheeledIn.View.Zoom > wheeledOut.View.Zoom);
                Assert.True(zoomedOut.View.Zoom < wheeledIn.View.Zoom);
                return Task.CompletedTask;
            });

            var moved = await Graph.PanAsync(2000, 0);
            await Log.StepAsync("Check that the drawing moved off the screen", async () =>
            {
                Assert.True(moved);
                Assert.Equal(zoomedOut.View.PanX + 2000, (await GraphArea.ReadAsync()).View.PanX, tolerance: 2);
            });

            var clicked = await Graph.ClickStateAsync("S0");
            await Log.StepAsync("Check that the state was brought back and clicked", async () =>
            {
                Assert.True(clicked);
                await Expect(DetailPanel.Title).ToHaveTextAsync("State S0");
            });

            clicked = await Graph.ClickEmptyAreaAsync();
            await Log.StepAsync("Check that a click on an empty area closes the details", async () =>
            {
                Assert.True(clicked);
                await Expect(DetailPanel.Panel).ToBeHiddenAsync();
            });

            clicked = await Graph.ClickStateAsync("no such state");
            await Log.StepAsync("Check that a state that is not drawn is reported", () =>
            {
                Assert.False(clicked);
                return Task.CompletedTask;
            });
        });

    [RichFact]
    public Task CommandLineFileAndCanceledSave_CanBeTested() =>
        RunAsync("A test can start the viewer with a file, and cancel a save dialog", async () =>
        {
            var machine = MachineFile.FromSampleData("machine_cart_3options_select_buy.json");
            await StartViewerAsync(machine.FullPath);
            await Viewer.OpenAsync();
            await Log.StepAsync("Check that the file is loaded",
                () => Expect(ViewerPage.StatusLine).ToHaveTextAsync(machine.WholeMachineStatus));

            await Log.StepAsync("Cancel a save", async () =>
            {
                await SaveMenu.CancelNextSaveDialogAsync();
                await SaveMenu.OpenAsync();
                await SaveMenu.ClickMermaidAsync();
                await GraphArea.WaitUntilIdleAsync();
                Assert.Equal("machine_cart_3options_select_buy.mmd", await SaveMenu.GetCanceledNameAsync());
            });
            var saved = await Save.SaveMermaidAsync();
            await Log.StepAsync("Check that the next save is a download again",
                () =>
                {
                    Assert.Equal(machine.StateCount, SavedFiles.ReadMermaid(saved).StateIds.Count);
                    return Task.CompletedTask;
                });
        });
}
