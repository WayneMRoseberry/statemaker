using StateMaker.UITests.Helpers;
using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;
using Xunit.Abstractions;

namespace StateMaker.UITests.Tests.RichStories;

/// <summary>Simple tests of saving files: VM-08, LB-07 and LB-08.</summary>
public class SavingStoriesTests : RichUITest
{
    public SavingStoriesTests(ITestOutputHelper output) : base(output)
    {
    }

    private static readonly int[] JpgScales = [1, 2, 3];

    /// <summary>Loads the cart machine under the name that the stories use.</summary>
    private async Task<MachineFile> OpenMachineJsonAsync()
    {
        var machine = Files.CopyMachine(CartMachine, "machine.json");
        await Viewer.OpenAsync();
        await Viewer.LoadMachineAsync(machine);
        return machine;
    }

    [RichFact]
    public Task VM08_Mermaid_HoldsWhatIsVisible() =>
        RunAsync("VM-08: A user can save the visible states as Mermaid, whatever the zoom", async () =>
        {
            await OpenMachineJsonAsync();
            await Filter.LoadFilterAsync(FishFilter);
            await Filter.SetModeAsync(ViewMode.ShowOnlyAllPaths);
            await Graph.ZoomInAsync();
            await Graph.PanAsync(3000, 0);
            var saved = await Save.SaveMermaidAsync();
            await Log.StepAsync("Check that the file has the four states on the way to S5, with S5 emphasized", () =>
            {
                Assert.Equal("machine.mmd", saved.SuggestedName);
                var chart = SavedFiles.ReadMermaid(saved);
                Assert.Equal(["S0", "S1", "S2", "S5"], chart.StateIds.Order());
                Assert.Equal("S0", chart.StartingStateId);
                Assert.Equal(
                    [new("S0", "S1", "present options"), new("S1", "S2", "pick option fish"), new("S2", "S5", "order selected")],
                    chart.Transitions.OrderBy(t => t.Source));
                Assert.Equal(["S5"], chart.EmphasizedStateIds);
                return Task.CompletedTask;
            });
        });

    [RichFact]
    public Task VM08_Jpg_HasTheSizeOfTheScale() =>
        RunAsync("VM-08: A user can save the graph as JPG at three scales, whatever the zoom", async () =>
        {
            await OpenMachineJsonAsync();
            var drawn = await GraphArea.ReadAsync();
            // The size of the states alone at 1x. The labels of arrows can add to it.
            var width = (drawn.Nodes.Max(n => n.X + n.Width / 2) - drawn.Nodes.Min(n => n.X - n.Width / 2)) / drawn.View.Zoom;
            var height = (drawn.Nodes.Max(n => n.Y + n.Height / 2) - drawn.Nodes.Min(n => n.Y - n.Height / 2)) / drawn.View.Zoom;

            await Graph.ZoomInAsync();
            await Graph.PanAsync(3000, 0);
            foreach (var scale in JpgScales)
            {
                var saved = await Save.SaveJpgAsync(scale);
                await Log.StepAsync($"Check that the whole graph is in the file at {scale}\u00d7", async () =>
                {
                    Assert.Equal("machine.jpg", saved.SuggestedName);
                    var image = await SavedFiles.ReadJpgAsync(saved);
                    Assert.InRange(image.Width, width * scale - 5, (width + 200) * scale);
                    Assert.InRange(image.Height, height * scale - 5, (height + 50) * scale);
                    Assert.False(image.IsBlank);
                    Assert.True(image.HasWhiteCorners);
                });
            }
        });

    [RichFact]
    public Task VM08_JpgDialog_StartsAt2xEachTime() =>
        RunAsync("VM-08: A user who chose another scale gets 2\u00d7 again for the next JPG", async () =>
        {
            await OpenMachineJsonAsync();
            await Save.SaveJpgAsync(1);
            await Save.OpenMenuAsync();
            await Save.OpenJpgDialogAsync();
            await Log.StepAsync("Check that 2\u00d7 is selected", () => Expect(SaveMenu.JpgScaleOption(2)).ToBeCheckedAsync());

            await Save.SelectScaleAsync(3);
            await Save.CloseJpgDialogAsync();
            await Save.OpenMenuAsync();
            await Save.OpenJpgDialogAsync();
            await Log.StepAsync("Check that 2\u00d7 is selected after a cancelled save too", () => Expect(SaveMenu.JpgScaleOption(2)).ToBeCheckedAsync());
            await Save.CloseJpgDialogAsync();
        });

    [RichFact]
    public Task VM08_JpgThatIsTooLarge_IsNotSaved() =>
        RunAsync("VM-08: A user is told to choose a smaller scale when the image would be too large", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadMachineAsync(MachineFile.FromSampleData("machine_cart_3options_select_buy_2loopback.json"));
            var saved = await Save.SaveJpgAsync(1);
            await Log.StepAsync("Check that the image is within the limit at 1\u00d7, and over it at 3\u00d7", async () =>
            {
                var image = await SavedFiles.ReadJpgAsync(saved);
                Assert.InRange((long)image.Width * image.Height, 50_000_000 / 9 + 1, 50_000_000);
            });

            await Log.StepAsync("Try to save at 3\u00d7, and check the message", async () =>
            {
                await SaveMenu.OpenAsync();
                await SaveMenu.ClickJpgAsync();
                await SaveMenu.SelectJpgScaleAsync(3);
                await SaveMenu.ClickSaveJpgAsync();
                await Expect(SaveMenu.JpgMessage).ToHaveTextAsync(
                    "Could not save the JPG: The graph is too large to save at 3\u00d7. Choose a smaller scale.");
                await SaveMenu.ClickCancelJpgAsync();
            });
            await CheckOnlyDownloadsAsync(saved.SuggestedName);
        });

    // There is no machine at the end, so the oracles cannot save the graph once more.
    [RichFact]
    public Task VM08_LB01_SaveAsJpg_ThenLoadABuildFile() =>
        RunAsync("VM-08, LB-01: A user can save a JPG, and then go on with a build file", async () =>
        {
            await OpenMachineJsonAsync();
            await Save.SaveJpgAsync(1);
            await Viewer.LoadBuildFileAsync(BuildFileData.Simple);
            await Expect(ViewerPage.MessageArea).ToBeHiddenAsync();
        });

    [RichFact]
    public Task VM08_LB07_CanceledSaveDialog_SavesNothing() =>
        RunAsync("VM-08, LB-07: A user can cancel the save dialog of every format, and nothing is saved", async () =>
        {
            await OpenMachineJsonAsync();
            var before = await ReadPageAsync();
            var mermaid = await Save.CancelMermaidAsync();
            var jpg = await Save.CancelJpgAsync();
            var json = await Save.CancelMachineAsync();
            await Log.StepAsync("Check that each dialog was opened, and that there is no error", async () =>
            {
                Assert.Equal(("machine.mmd", "machine.jpg", "machine.json"), (mermaid, jpg, json));
                await Expect(ViewerPage.MessageArea).ToBeHiddenAsync();
                await AssertUnchangedAsync(before);
                Assert.Empty(BrowserMonitor.Console.Since(0));
                Assert.Empty(BrowserMonitor.PageErrors.Since(0));
            });
            await CheckOnlyDownloadsAsync();
        });

    // Saves one more file. If the page had saved another one, it would be reported before it.
    private async Task CheckOnlyDownloadsAsync(params string[] expected)
    {
        var last = await Save.SaveMermaidAsync();
        await Log.StepAsync("Check that nothing else was saved", () =>
        {
            Assert.Equal([.. expected, last.SuggestedName], BrowserMonitor.Downloads.Since(0));
            return Task.CompletedTask;
        });
    }

    [RichFact]
    public Task VM08_LB08_NothingVisible_LeavesOnlyTheFullMachine() =>
        RunAsync("VM-08, LB-08: A user whose filter hides every state can save only the full machine", async () =>
        {
            var machine = await OpenMachineJsonAsync();
            await Filter.LoadFilterAsync(FilterFileData.FromSampleData("filter_all_states.json"));
            await Filter.SetModeAsync(ViewMode.Hide);
            await Log.StepAsync("Check what can be saved", async () =>
            {
                await SaveMenu.OpenAsync();
                await Expect(SaveMenu.MermaidItem).ToBeDisabledAsync();
                await Expect(SaveMenu.JpgItem).ToBeDisabledAsync();
                await SaveMenu.ClickJsonAsync();
                await Expect(SaveMenu.JsonScopeOption(JsonScope.Visible)).ToBeDisabledAsync();
                await Expect(SaveMenu.JsonScopeOption(JsonScope.Full)).ToBeCheckedAsync();
                await SaveMenu.ClickCancelJsonAsync();
            });

            var saved = await Save.SaveFilteredMachineAsync(JsonScope.Full);
            await CheckFullMachineAsync(saved, "machine.json", machine);
        });

    [RichFact]
    public Task LB07_BuiltMachine_CanBeSavedAndUsed() =>
        RunAsync("LB-07: A user can save the built machine, and use the file in the viewer and the console", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(BuildFileData.Simple);
            await Viewer.BuildAsync();
            var saved = await Save.SaveMachineAsync();
            await Log.StepAsync("Check the name, and that the file has the whole machine", () =>
            {
                Assert.Equal("simple-build-machine.json", saved.SuggestedName);
                var content = SavedFiles.ReadMachine(saved);
                Assert.Equal("S0", content.StartingStateId);
                Assert.Equal(["S0", "S1"], content.States.Select(s => s.Id));
                Assert.Equal(["alerts", "blueai"], content.States.Select(s => s.Text("ui")));
                Assert.All(content.States, s => Assert.Equal(true, s.Variables["vha"]));
                Assert.Equal([new("S0", "S1", "User_Schedules")], content.Transitions);
                return Task.CompletedTask;
            });

            await Viewer.LoadMachineAsync(MachineFile.FromFile(saved.FullPath));
            await Log.StepAsync("Check that the viewer shows the same machine from the file", async () =>
            {
                await Expect(ViewerPage.ModelFileName).ToHaveTextAsync("simple-build-machine.json");
                AssertDraws(await GraphArea.ReadAsync(), ["S0", "S1"], [new("S0", "S1", "User_Schedules")]);
            });
            await Log.StepAsync("Check that the console can export and filter the file", () =>
            {
                var export = ConsoleCommand.Run("export", saved.FullPath, "--format", "mermaid");
                Assert.Equal((0, ""), (export.ExitCode, export.Errors));
                Assert.Contains("User_Schedules", export.Output, StringComparison.Ordinal);
                var filter = ConsoleCommand.Run("filter", saved.FullPath, FilterFileData.FromSampleData("filter_start_state.json").FullPath);
                Assert.Equal((0, ""), (filter.ExitCode, filter.Errors));
                Assert.Contains("S0", filter.Output, StringComparison.Ordinal);
                return Task.CompletedTask;
            });
        });

    [RichFact]
    public Task LB07_LoadedMachine_IsSavedUnderItsOwnName() =>
        RunAsync("LB-07: A user can save a machine that was loaded, under the same name", async () =>
        {
            var machine = await OpenMachineJsonAsync();
            await CheckFullMachineAsync(await Save.SaveMachineAsync(), "machine.json", machine);
        });

    [RichFact]
    public Task LB08_FullMachineOrVisiblePart_CanBeSaved() =>
        RunAsync("LB-08: A user can choose between the full machine and the part that the filter shows", async () =>
        {
            var machine = await OpenMachineJsonAsync();
            await Filter.LoadFilterAsync(FishFilter);
            await Filter.SetModeAsync(ViewMode.ShowOnlyAllPaths);
            await Log.StepAsync("Check that the viewer asks what to save, with the full machine selected", async () =>
            {
                await SaveMenu.OpenAsync();
                await SaveMenu.ClickJsonAsync();
                await Expect(SaveMenu.JsonDialog).ToBeVisibleAsync();
                await Expect(SaveMenu.JsonScopeOption(JsonScope.Full)).ToBeCheckedAsync();
                await Expect(SaveMenu.JsonScopeOption(JsonScope.Visible)).ToBeEnabledAsync();
                await SaveMenu.ClickCancelJsonAsync();
            });

            await CheckFullMachineAsync(await Save.SaveFilteredMachineAsync(JsonScope.Full), "machine.json", machine);

            var visible = await Save.SaveFilteredMachineAsync(JsonScope.Visible);
            await Log.StepAsync("Check that the other file has only what is on the screen, with the attribute", () =>
            {
                Assert.Equal("machine-filtered.json", visible.SuggestedName);
                string[] ids = ["S0", "S1", "S2", "S5"];
                var expected = machine.Content! with
                {
                    States = machine.Content.States.Where(s => ids.Contains(s.Id))
                        .Select(s => s.Id == "S5" ? s with { Attributes = new Dictionary<string, object?> { ["item"] = "fish" } } : s)
                        .ToList(),
                    Transitions = machine.Content.Transitions.Where(t => ids.Contains(t.Source) && ids.Contains(t.Target)).ToList(),
                };
                Assert.Equivalent(expected, SavedFiles.ReadMachine(visible), strict: true);
                return Task.CompletedTask;
            });
        });

    [RichFact]
    public Task LB08_BuiltMachine_IsNamedAfterItsBuildFile() =>
        RunAsync("LB-08: A user gets names from the build file for both parts of a built machine", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(BuildFileData.Simple);
            await Viewer.BuildAsync();
            await Filter.LoadFilterAsync(FilterFileData.FromSampleData("filter_start_state.json"));
            await Filter.SetModeAsync(ViewMode.Hide);
            var full = await Save.SaveFilteredMachineAsync(JsonScope.Full);
            var visible = await Save.SaveFilteredMachineAsync(JsonScope.Visible);
            await Log.StepAsync("Check the names, and which states are in the files", () =>
            {
                Assert.Equal("simple-build-machine.json", full.SuggestedName);
                Assert.Equal(["S0", "S1"], SavedFiles.ReadMachine(full).States.Select(s => s.Id));
                Assert.Equal("simple-build-machine-filtered.json", visible.SuggestedName);
                Assert.Equal(["S1"], SavedFiles.ReadMachine(visible).States.Select(s => s.Id));
                return Task.CompletedTask;
            });
        });

    [RichFact]
    public Task LB08_FilterThatIsOff_SavesTheFullMachineWithoutAsking() =>
        RunAsync("LB-08: A user whose filter is off is not asked what to save", async () =>
        {
            var machine = await OpenMachineJsonAsync();
            await Filter.LoadFilterAsync(FishFilter);
            await Filter.SetModeAsync(ViewMode.ShowAll);
            // Fails if the viewer opens the dialog, because nothing is saved then.
            await CheckFullMachineAsync(await Save.SaveMachineAsync(), "machine.json", machine);
        });

    private Task CheckFullMachineAsync(SavedFile saved, string name, MachineFile machine) =>
        Log.StepAsync($"Check that {name} has the full machine, without attributes from a filter", () =>
        {
            Assert.Equal(name, saved.SuggestedName);
            Assert.Equivalent(machine.Content, SavedFiles.ReadMachine(saved), strict: true);
            return Task.CompletedTask;
        });
}
