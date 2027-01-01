using StateMaker.UITests.Helpers;
using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;
using Xunit.Abstractions;

namespace StateMaker.UITests.Tests.RichStories;

/// <summary>Simple tests of looking at what is loaded: VM-02, VM-07, LB-02, LB-03 and LB-05.</summary>
public class ExploringStoriesTests : RichUITest
{
    public ExploringStoriesTests(ITestOutputHelper output) : base(output)
    {
    }

    private const string S5Title = "State S5";

    [RichFact]
    public Task VM02_ClickingStates_ShowsTheirDetails() =>
        RunAsync("VM-02: A tester can open the details of a state, and go on to another", async () =>
        {
            await OpenCartMachineAsync();
            await Graph.ClickStateAsync("S5");
            await Log.StepAsync("Check the details of S5", () => CheckDetailsAsync("S5",
                new("step", "3"), new("cart", "\"fish\""), new("displayed", "\"cart\"")));

            await Graph.ClickStateAsync("S8");
            await Log.StepAsync("Check that the details of S8 replaced them", () => CheckDetailsAsync("S8",
                new("step", "4"), new("cart", "\"empty\""), new("displayed", "\"cart\""), new("buy", "\"done\"")));
        });

    private async Task CheckDetailsAsync(string stateId, params ShownValue[] variables)
    {
        await Expect(DetailPanel.Title).ToHaveTextAsync($"State {stateId}");
        Assert.Equal(variables, await DetailPanel.ReadVariablesAsync());
        await Expect(DetailPanel.AttributesSection).ToBeHiddenAsync();
        Assert.Equal(stateId, Assert.Single((await GraphArea.ReadAsync()).Nodes, n => n.IsSelected).Id);
    }

    [RichTheory]
    [InlineData("click the same state again")]
    [InlineData("click the graph area off any state")]
    [InlineData("click the close button")]
    public Task VM02_Details_CanBeClosed(string closeAction) =>
        RunAsync($"VM-02: A tester can close the details: {closeAction}", async () =>
        {
            await OpenCartMachineAsync();
            await Graph.ClickStateAsync("S5");
            await Log.StepAsync("Check that the details are open", () => Expect(DetailPanel.Title).ToHaveTextAsync(S5Title));

            switch (closeAction)
            {
                case "click the same state again":
                    await Graph.ClickStateAsync("S5");
                    break;
                case "click the graph area off any state":
                    await Graph.ClickEmptyAreaAsync();
                    break;
                default:
                    await Graph.CloseDetailsAsync();
                    break;
            }
            await Log.StepAsync("Check that the panel is closed and no state is highlighted", async () =>
            {
                await Expect(DetailPanel.Panel).ToBeHiddenAsync();
                Assert.DoesNotContain((await GraphArea.ReadAsync()).Nodes, n => n.IsSelected);
            });
        });

    [RichFact]
    public Task VM02_MovingAround_KeepsTheDetailsOpen() =>
        RunAsync("VM-02: A tester can zoom and pan with the details open", async () =>
        {
            await OpenCartMachineAsync();
            await Graph.ClickStateAsync("S5");
            await Graph.ZoomInAsync();
            await Graph.PanAsync(60, 40);
            await Graph.ZoomOutWithWheelAsync();
            await Log.StepAsync("Check that the details still show the same state", async () =>
            {
                await Expect(DetailPanel.Title).ToHaveTextAsync(S5Title);
                await Expect(DetailPanel.Panel).ToBeVisibleAsync();
                Assert.Equal("S5", Assert.Single((await GraphArea.ReadAsync()).Nodes, n => n.IsSelected).Id);
            });
        });

    [RichFact]
    public Task VM02_AttributesFromAFilter_AreListedApart() =>
        RunAsync("VM-02: A tester sees the attributes from a filter apart from the variables", async () =>
        {
            await OpenCartMachineAsync();
            await Filter.LoadFilterAsync(FishFilter);
            await Graph.ClickStateAsync("S5");
            await Log.StepAsync("Check both lists", async () =>
            {
                await Expect(DetailPanel.AttributesSection).ToBeVisibleAsync();
                await Expect(DetailPanel.AttributesSection).ToContainTextAsync("Attributes");
                Assert.Equal([new("item", "\"fish\"")], await DetailPanel.ReadAttributesAsync());
                Assert.Equal([new("step", "3"), new("cart", "\"fish\""), new("displayed", "\"cart\"")],
                    await DetailPanel.ReadVariablesAsync());
            });
        });

    [RichFact]
    public Task VM07_WheelAndButtons_Zoom() =>
        RunAsync("VM-07: A user can zoom with the mouse wheel and with the buttons", async () =>
        {
            await OpenCartMachineAsync();
            await CheckZoomAsync(Graph.ZoomInWithWheelAsync, larger: true);
            await CheckZoomAsync(Graph.ZoomOutWithWheelAsync, larger: false);
            await CheckZoomAsync(Graph.ZoomInAsync, larger: true);
            await CheckZoomAsync(Graph.ZoomOutAsync, larger: false);
        });

    private async Task CheckZoomAsync(Func<Task> zoomAsync, bool larger)
    {
        var before = await GraphArea.ReadAsync();
        await zoomAsync();
        await Log.StepAsync($"Check that the graph is {(larger ? "larger" : "smaller")}", async () =>
        {
            var after = await GraphArea.ReadAsync();
            Assert.Equal(larger, after.View.Zoom > before.View.Zoom);
            Assert.Equal(larger, after.FindState("S0")!.Width > before.FindState("S0")!.Width);
            Assert.NotEqual(before.View.Zoom, after.View.Zoom);
        });
    }

    [RichFact]
    public Task VM07_Dragging_MovesTheView() =>
        RunAsync("VM-07: A user can move the graph by dragging an empty part", async () =>
        {
            await OpenCartMachineAsync();
            var before = await GraphArea.ReadAsync();
            await Graph.PanAsync(70, -50);
            await Log.StepAsync("Check that every state moved with the pointer, at the same zoom", async () =>
            {
                var after = await GraphArea.ReadAsync();
                Assert.Equal(before.View.Zoom, after.View.Zoom);
                Assert.All(before.Nodes, n =>
                {
                    Assert.Equal(n.X + 70, after.FindState(n.Id)!.X, tolerance: 2);
                    Assert.Equal(n.Y - 50, after.FindState(n.Id)!.Y, tolerance: 2);
                });
            });
        });

    [RichFact]
    public Task VM07_Fit_ShowsTheWholeGraph() =>
        RunAsync("VM-07: A user can bring the whole graph back on the screen", async () =>
        {
            await OpenCartMachineAsync();
            await MoveOffTheScreenAsync();
            await Graph.FitAsync();
            await Log.StepAsync("Check that the whole graph is centered on the screen", AssertFitsAsync);
        });

    [RichFact]
    public Task VM07_NewGraph_FitsTheScreen() =>
        RunAsync("VM-07: A new graph fits the screen, whatever the zoom was before", async () =>
        {
            await OpenCartMachineAsync();
            await Filter.LoadFilterAsync(FishFilter);
            await MoveOffTheScreenAsync();
            await Filter.SetModeAsync(ViewMode.ShowOnlyAllPaths);
            await Log.StepAsync("Check that the graph fits after a change of the display mode", AssertFitsAsync);

            await MoveOffTheScreenAsync();
            await Viewer.LoadMachineAsync(MachineFile.FromSampleData("machine_20deep_linear.json"));
            await Log.StepAsync("Check that the graph fits after loading a machine", AssertFitsAsync);
        });

    [RichFact]
    public Task VM07_GraphTooLargeForTheScreen_OpensAtTheStart() =>
        RunAsync("VM-07: A user sees where a very large graph starts, and can still bring all of it on the screen", async () =>
        {
            await BuildChainAsync(1000);
            await Log.StepAsync("Check that the graph opens at the starting state", () => CheckOpensAtAsync("S0"));

            await Graph.FitAsync();
            await Log.StepAsync("Check that all 1000 states are on the screen", async () =>
            {
                Assert.Equal(1000, (await GraphArea.ReadAsync()).Nodes.Count);
                await AssertFitsAsync();
                await Expect(GraphArea.SizeNote).ToBeHiddenAsync();
            });
            await Log.StepAsync("Check that the chain can be seen from the first state to the last", CheckChainIsVisibleAsync);

            await Graph.ZoomOutAsync();
            await Log.StepAsync("Check that zooming out stops when the whole graph is on the screen", AssertFitsAsync);
            await CheckZoomAsync(Graph.ZoomInAsync, larger: true);

            await Viewer.LoadMachineAsync(CartMachine);
            await Log.StepAsync("Check that a small graph fits again, without the note", CheckFitsWithoutNoteAsync);
        });

    [RichFact]
    public Task VM07_LargeGraphWithoutItsStart_OpensAtTheTop() =>
        RunAsync("VM-07: A user who hides the start of a large graph sees its top, and a few states fit", async () =>
        {
            await BuildChainAsync(101);
            await Log.StepAsync("Check that the graph opens at the starting state", () => CheckOpensAtAsync("S0"));

            await Filter.LoadFilterAsync(FilterFileData.FromSampleData("filter_start_state.json"));
            await Filter.SetModeAsync(ViewMode.Hide);
            await Log.StepAsync("Check that the graph opens at the topmost state", () => CheckOpensAtAsync("S1"));

            await Filter.SetModeAsync(ViewMode.ShowOnlyAllPaths);
            await Log.StepAsync("Check that what is left fits, without the note", CheckFitsWithoutNoteAsync);
        });

    private async Task BuildChainAsync(int stateCount)
    {
        await Viewer.OpenAsync();
        await Viewer.LoadBuildFileAsync(Files.BuildWithLimits(maxStates: stateCount, maxDepth: 5000));
        await Viewer.BuildAsync();
    }

    private async Task CheckOpensAtAsync(string stateId)
    {
        await Expect(GraphArea.SizeNote).ToHaveTextAsync("Graph is larger than the screen");
        await Expect(GraphArea.SizeNote).ToBeVisibleAsync();
        var area = await GraphArea.GetBoundsAsync();
        var drawn = await GraphArea.ReadAsync();
        var state = drawn.FindState(stateId)!;
        Assert.Equal(0.25, drawn.View.Zoom, tolerance: 0.001);
        Assert.Equal(area.X + area.Width / 2, state.X, tolerance: 2);
        Assert.InRange(state.Y - state.Height / 2 - area.Y, 0, 50);
    }

    // At this zoom, a state is smaller than a pixel, and being on the screen is not enough.
    private async Task CheckChainIsVisibleAsync()
    {
        var images = new ImageReader(Context);
        var nodes = (await GraphArea.ReadAsync()).Nodes;
        foreach (var index in new[] { 5, 250, 500, 750, 994 })
        {
            var node = nodes[index];
            var image = await images.ReadJpgAsync(await GraphArea.TakePictureAsync(new PageArea(node.X - 10, node.Y - 2, 20, 4)));
            Assert.False(image.IsBlank, $"Nothing can be seen at {node.Id}.");
        }
    }

    private async Task CheckFitsWithoutNoteAsync()
    {
        await AssertFitsAsync();
        await Expect(GraphArea.SizeNote).ToBeHiddenAsync();
    }

    private async Task MoveOffTheScreenAsync()
    {
        await Graph.ZoomInAsync();
        await Graph.ZoomInAsync();
        await Graph.PanAsync(3000, 0);
        await Log.StepAsync("Check that the graph is off the screen", async () =>
        {
            var area = await GraphArea.GetBoundsAsync();
            Assert.Contains((await GraphArea.ReadAsync()).Nodes, n => n.X > area.X + area.Width);
        });
    }

    [RichFact]
    public Task LB02_EveryRule_IsShownInFileOrder() =>
        RunAsync("LB-02: A tester sees every rule with its condition and transformations", async () =>
        {
            var file = BuildFileData.Valid(MachineFile.SamplePath("build_cart_3options_select_buy.json"), new BuildOutcome(9, 10));
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(file);
            await CheckRulesAsync(file, 6);
        });

    [RichFact]
    public Task LB02_RulesOfTheSameName_AreAllShown() =>
        RunAsync("LB-02: A tester sees both of two rules with the same name", async () =>
        {
            var file = Files.BuildWithRulesOfTheSameName();
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(file);
            await CheckRulesAsync(file, 2);
        });

    [RichFact]
    public Task LB02_RuleWithoutTransformations_SaysSo() =>
        RunAsync("LB-02: A tester sees that a rule has no transformations", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(Files.BuildWithRuleWithoutTransformations());
            await Log.StepAsync("Check the text of the rule", async () =>
                Assert.Equal("Stay\n\nWhen: true\nNo transformations", Assert.Single((await GraphArea.ReadAsync()).Nodes).Label));
        });

    [RichFact]
    public Task LB02_LongCondition_WrapsInsideItsRectangle() =>
        RunAsync("LB-02: A tester can read all of a very long condition", async () =>
        {
            var file = Files.BuildWithLongCondition();
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(file);
            await CheckRulesAsync(file, 3);
            await Log.StepAsync("Check that the long rule is higher, and not much wider than its text may be", async () =>
            {
                var drawn = await GraphArea.ReadAsync();
                Assert.True(drawn.Nodes[0].Width / drawn.View.Zoom < 400);
                Assert.True(drawn.Nodes[0].Height > 2 * drawn.Nodes[1].Height);
            });
        });

    private Task CheckRulesAsync(BuildFileData file, int ruleCount) =>
        Log.StepAsync("Check that every rule is shown as in the file, in its order, without lines or overlaps", async () =>
        {
            var drawn = await GraphArea.ReadAsync();
            Assert.Equal(ruleCount, drawn.Nodes.Count);
            Assert.All(drawn.Nodes, n => Assert.True(n.IsRule));
            Assert.Empty(drawn.Edges);
            // In reading order: row by row, and from left to right.
            Assert.Equal(file.Content!.Rules.Select(ExpectedText),
                drawn.Nodes.OrderBy(n => Math.Round(n.Y)).ThenBy(n => n.X).Select(n => n.Label));
            Assert.All(drawn.Nodes, a => Assert.DoesNotContain(drawn.Nodes, b => a != b
                && Math.Abs(a.X - b.X) < (a.Width + b.Width) / 2 && Math.Abs(a.Y - b.Y) < (a.Height + b.Height) / 2));
        });

    private static string ExpectedText(BuildRuleData rule)
    {
        var changes = rule.Transformations.Count > 0
            ? rule.Transformations.Select(t => $"{t.Key} = {t.Value}")
            : ["No transformations"];
        return string.Join('\n', [rule.Name, "", $"When: {rule.Condition}", .. changes]);
    }

    [RichFact]
    public Task LB02_BuildFileWithoutRules_SaysSo() =>
        RunAsync("LB-02: A tester sees that a build file has no rules", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(Files.BuildWithoutRules());
            await Log.StepAsync("Check the message in the empty graph area", async () =>
            {
                await Expect(ViewerPage.GraphPlaceholder).ToHaveTextAsync("This build file has no rules.");
                Assert.Empty((await GraphArea.ReadAsync()).Nodes);
            });
        });

    [RichFact]
    public Task LB02_ClickingARule_DoesNotOpenDetails() =>
        RunAsync("LB-02: A tester who clicks a rule does not get the details of a state", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(BuildFileData.Simple);
            var clicked = await Graph.ClickRuleAsync("User_Schedules");
            await Log.StepAsync("Check that the details are closed", async () =>
            {
                Assert.True(clicked);
                await Expect(DetailPanel.Panel).ToBeHiddenAsync();
                await Expect(BuildPanel.Panel).ToBeVisibleAsync();
            });
        });

    [RichFact]
    public Task LB03_InitialStateAndConfiguration_AreShownWithTheRules() =>
        RunAsync("LB-03: A tester sees the initial state and configuration next to the rules, and only there", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(BuildFileData.Simple);
            await Log.StepAsync("Check the panel and the status line", async () =>
            {
                await Expect(BuildPanel.Panel).ToBeVisibleAsync();
                Assert.Equal([new("ui", "\"alerts\""), new("vha", "true")], await BuildPanel.ReadInitialStateAsync());
                Assert.Equal(
                    [new("maxStates", "20"), new("maxDepth", "50 (default)"), new("explorationStrategy", "\"BreadthFirstSearch\"")],
                    await BuildPanel.ReadConfigurationAsync());
                await Expect(BuildPanel.NoInitialStateText).ToBeHiddenAsync();
                await Expect(ViewerPage.StatusLine).ToHaveTextAsync("1 rule \u00b7 max states 20 \u00b7 max depth 50 (default)");
            });

            await Viewer.BuildAsync();
            await Log.StepAsync("Check that the panel is not shown with the machine", () => Expect(BuildPanel.Panel).ToBeHiddenAsync());
            await Viewer.ShowRulesAsync();
            await Log.StepAsync("Check that the panel is back with the rules", () => Expect(BuildPanel.Panel).ToBeVisibleAsync());
        });

    [RichTheory]
    [InlineData(null, "100 (default)")]
    [InlineData(20, "20")]
    [InlineData(1000, "1000")]
    [InlineData(1001, "1000 (viewer maximum)")]
    public Task LB03_Limit_ShowsWhereItComesFrom(int? inFile, string shown) =>
        RunAsync($"LB-03: A tester sees maxStates as {shown} when the file says {(inFile is null ? "nothing" : $"{inFile}")}", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(Files.BuildWithLimits(inFile, maxDepth: null));
            await Log.StepAsync("Check the limit in the panel and in the status line", async () =>
            {
                Assert.Contains(new ShownValue("maxStates", shown), await BuildPanel.ReadConfigurationAsync());
                await Expect(ViewerPage.StatusLine).ToHaveTextAsync($"1 rule \u00b7 max states {shown} \u00b7 max depth 50 (default)");
            });
        });

    [RichFact]
    public Task LB03_NoInitialVariables_SaysSo() =>
        RunAsync("LB-03: A tester sees that the initial state has no variables", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(Files.BuildWithoutInitialVariables());
            await Log.StepAsync("Check the message in the panel", async () =>
            {
                await Expect(BuildPanel.NoInitialStateText).ToBeVisibleAsync();
                await Expect(BuildPanel.NoInitialStateText).ToHaveTextAsync("The initial state has no variables.");
                Assert.Empty(await BuildPanel.ReadInitialStateAsync());
            });
        });

    [RichFact]
    public Task LB05_ViewButtons_DependOnWhatIsLoaded() =>
        RunAsync("LB-05: A tester can use only the views that have something to show", async () =>
        {
            await Viewer.OpenAsync();
            await CheckViewButtonsAsync("nothing is loaded", rules: false, machine: false);
            await Viewer.LoadBuildFileAsync(BuildFileData.Simple);
            await CheckViewButtonsAsync("a build file is loaded, not built", rules: true, machine: false);
            await Viewer.BuildAsync();
            await CheckViewButtonsAsync("a build file is loaded and built", rules: true, machine: true);
            await Viewer.LoadMachineAsync(CartMachine);
            await CheckViewButtonsAsync("a machine is loaded with Load Model", rules: false, machine: true);
        });

    private Task CheckViewButtonsAsync(string loaded, bool rules, bool machine) =>
        Log.StepAsync($"Check the view buttons when {loaded}", async () =>
        {
            await Expect(ViewerPage.RulesViewButton).ToBeEnabledAsync(new() { Enabled = rules });
            await Expect(ViewerPage.MachineViewButton).ToBeEnabledAsync(new() { Enabled = machine });
        });

    [RichFact]
    public Task LB05_SwitchingViews_ChangesNothingElse() =>
        RunAsync("LB-05: A tester can look at the rules and go back to the same machine and filter", async () =>
        {
            await OpenBuiltMachineWithFilterAsync();
            var before = await ReadPageAsync();
            await Graph.ClickStateAsync("S5");

            await Viewer.ShowRulesAsync();
            await Log.StepAsync("Check that Filter and Save As do not work on rules", async () =>
            {
                await Expect(ViewerPage.FilterButton).ToBeDisabledAsync();
                await Expect(ViewerPage.SaveAsButton).ToBeDisabledAsync();
                await Expect(DetailPanel.Panel).ToBeHiddenAsync();
            });

            await Viewer.ShowMachineAsync();
            await Log.StepAsync("Check that the machine is as before, fits, and has its details closed", async () =>
            {
                await AssertUnchangedAsync(before);
                await AssertFitsAsync();
                await Expect(DetailPanel.Panel).ToBeHiddenAsync();
                await Expect(ViewerPage.FilterButton).ToBeEnabledAsync();
                await Expect(ViewerPage.SaveAsButton).ToBeEnabledAsync();
            });
        });

    [RichFact]
    public Task LB05_Refresh_KeepsEverything() =>
        RunAsync("LB-05: A tester can refresh the page and keep the build file, machine, filter and view", async () =>
        {
            await OpenBuiltMachineWithFilterAsync();
            var machineBefore = await ReadPageAsync();
            await Viewer.RefreshAsync();
            await Log.StepAsync("Check that the machine and the filter are the same", async () =>
            {
                await AssertUnchangedAsync(machineBefore);
                await Expect(ViewerPage.MachineViewButton).ToHaveAttributeAsync("aria-pressed", "true");
                await Expect(ViewerPage.BuildButton).ToBeEnabledAsync();
            });

            await Viewer.ShowRulesAsync();
            var rulesBefore = await ReadPageAsync();
            await Viewer.RefreshAsync();
            await Log.StepAsync("Check that the rules are still shown", async () =>
            {
                await AssertUnchangedAsync(rulesBefore);
                await Expect(ViewerPage.RulesViewButton).ToHaveAttributeAsync("aria-pressed", "true");
            });
        });

    // The build gives the same machine as the sample machine file, so that the same filter works.
    private async Task OpenBuiltMachineWithFilterAsync()
    {
        await Viewer.OpenAsync();
        await Viewer.LoadBuildFileAsync(
            BuildFileData.Valid(MachineFile.SamplePath("build_cart_3options_select_buy.json"), new BuildOutcome(9, 10)));
        await Viewer.BuildAsync();
        await Filter.LoadFilterAsync(FishFilter);
        await Filter.SetModeAsync(ViewMode.ShowOnlyAllPaths);
        await Log.StepAsync("Check that the filter is used", async () =>
        {
            await Expect(ViewerPage.StatusLine).ToHaveTextAsync(
                "Showing 4 of 9 states \u00b7 3 of 10 transitions \u00b7 1 matched filter");
            AssertEmphasizes(await GraphArea.ReadAsync(), "S5");
        });
    }
}
