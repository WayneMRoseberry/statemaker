using StateMaker.UITests.Helpers;
using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;
using Xunit.Abstractions;

namespace StateMaker.UITests.Tests.RichStories;

/// <summary>Simple tests of filtering: VM-03, VM-04, VM-05 and VM-06.</summary>
public class FilteringStoriesTests : RichUITest
{
    public FilteringStoriesTests(ITestOutputHelper output) : base(output)
    {
    }

    // The results table under F3 in the stories document. Each row is one test, which goes
    // through the display modes in the order of the columns.
    [RichTheory]
    [InlineData("filter_cart_fish.json", 1, "9/10", "4/3", "4/3", "8/8")]
    [InlineData("filter_cart_bought.json", 1, "9/10", "9/10", "5/4", "8/7")]
    [InlineData("filter_even_steps.json", 5, "9/10", "9/10", "7/6", "4/0")]
    [InlineData("filter_all_states.json", 9, "9/10", "9/10", "9/8", "0/0")]
    [InlineData("filter_no_match.json", 0, "9/10", "0/0", "0/0", "9/10")]
    [InlineData("filter_empty_rules.json", 0, "9/10", "0/0", "0/0", "9/10")]
    public Task VM03_VM04_VM05_EveryMode_ShowsTheRightStates(string filterName, int matched,
        string emphasize, string allPaths, string shortestPath, string hide) =>
        RunAsync($"VM-03, VM-04, VM-05: A user sees the right states with {filterName} in every display mode", async () =>
        {
            var machine = await OpenCartMachineAsync();
            var filter = FilterFileData.FromSampleData(filterName);
            var matches = filter.FindMatches(machine.Content!)!;
            await Filter.LoadFilterAsync(filter);
            await CheckAsync(ViewMode.Emphasize, emphasize);
            await Filter.SetModeAsync(ViewMode.ShowOnlyAllPaths);
            var allPathsStates = await CheckAsync(ViewMode.ShowOnlyAllPaths, allPaths);
            await Filter.SetModeAsync(ViewMode.ShowOnlyShortestPath);
            var shortestPathStates = await CheckAsync(ViewMode.ShowOnlyShortestPath, shortestPath);
            await Log.StepAsync("Check that the shortest path is a part of all paths",
                () => { Assert.Subset(allPathsStates, shortestPathStates); return Task.CompletedTask; });
            await Filter.SetModeAsync(ViewMode.Hide);
            await CheckAsync(ViewMode.Hide, hide);

            async Task<HashSet<string>> CheckAsync(ViewMode mode, string visible)
            {
                var counts = visible.Split('/');
                HashSet<string> shown = [];
                await Log.StepAsync($"Check that {mode} shows {visible} states and transitions", async () =>
                {
                    await Expect(ViewerPage.StatusLine).ToHaveTextAsync(
                        $"Showing {counts[0]} of 9 states \u00b7 {counts[1]} of 10 transitions \u00b7 {matched} matched filter");
                    var drawn = await GraphArea.ReadAsync();
                    Assert.Equal((counts[0], counts[1]), ($"{drawn.Nodes.Count}", $"{drawn.Edges.Count}"));
                    Assert.Equal(matched, matches.Count);
                    if (mode == ViewMode.Hide)
                    {
                        AssertEmphasizes(drawn);
                        AssertDraws(drawn, machine.Content!.States.Select(s => s.Id).Except(matches),
                            machine.Content.Transitions.Where(t => !matches.Contains(t.Source) && !matches.Contains(t.Target)));
                    }
                    else
                    {
                        AssertEmphasizes(drawn, [.. matches]);
                    }
                    shown = drawn.Nodes.Select(n => n.Id).ToHashSet();
                });
                return shown;
            }
        });

    [RichFact]
    public Task VM03_FirstFilter_EmphasizesItsMatches() =>
        RunAsync("VM-03: A tester sees the undesirable state in red and bold, and what the filter says", async () =>
        {
            var machine = await OpenCartMachineAsync();
            await Filter.LoadFilterAsync(FishFilter);
            await Log.StepAsync("Check that the match stands out in the whole machine", async () =>
            {
                var drawn = await GraphArea.ReadAsync();
                AssertDraws(drawn, machine.Content!);
                AssertEmphasizes(drawn, "S5");
                await Expect(ViewerPage.ActiveFilterName).ToHaveTextAsync("Filter: filter_cart_fish.json");
                await Expect(ViewerPage.StatusLine).ToHaveTextAsync(
                    "Showing 9 of 9 states \u00b7 10 of 10 transitions \u00b7 1 matched filter");
            });
            await CheckDialogAsync(FishFilter.FileName, ViewMode.Emphasize, ("cart equals fish", "1 state", "item=\"fish\""));
        });

    [RichFact]
    public Task VM03_FilterWithSeveralRules_ListsEachRule() =>
        RunAsync("VM-03: A tester sees each rule of a filter with its own number of matches", async () =>
        {
            await OpenCartMachineAsync();
            await Filter.LoadFilterAsync(FilterFileData.FromSampleData("filter_multiple_rules.json"));
            await CheckDialogAsync("filter_multiple_rules.json", ViewMode.Emphasize,
                ("step is at least 3", "4 states", "priority=\"low\", late=true"),
                ("step is at least 5", "0 states", "priority=\"high\", review=\"needed\""),
                ("step equals 0", "1 state", "role=\"start\""));
        });

    [RichFact]
    public Task VM03_AnotherFilter_KeepsTheDisplayMode() =>
        RunAsync("VM-03: A tester can replace the filter and keep the display mode", async () =>
        {
            await OpenCartMachineAsync();
            await Filter.LoadFilterAsync(FishFilter);
            await Filter.SetModeAsync(ViewMode.Hide);
            await Filter.LoadFilterAsync(FilterFileData.FromSampleData("filter_even_steps.json"));
            await Log.StepAsync("Check that the matches of the new filter are hidden", async () =>
            {
                await Expect(ViewerPage.ActiveFilterName).ToHaveTextAsync("Filter: filter_even_steps.json");
                await Expect(ViewerPage.StatusLine).ToHaveTextAsync(
                    "Showing 4 of 9 states \u00b7 0 of 10 transitions \u00b7 5 matched filter");
            });
            await CheckDialogAsync("filter_even_steps.json", ViewMode.Hide, ("step % 2 == 0", "5 states", "parity=\"even\""));
        });

    [RichTheory]
    [InlineData("filter_invalid_empty_file.json")]
    [InlineData("filter_invalid_json.json")]
    [InlineData("filter_invalid_no_filters_property.json")]
    [InlineData("filter_invalid_missing_condition.json")]
    [InlineData("filter_invalid_condition_syntax.json")]
    [InlineData("filter_invalid_condition_not_boolean.json")]
    [InlineData("filter_invalid_undefined_variable.json")]
    public Task VM03_FilterThatCannotBeUsed_ChangesNothing(string fileName) =>
        RunAsync($"VM-03: A tester who picks {fileName}, which cannot be used, keeps the old filter", async () =>
        {
            await OpenCartMachineAsync();
            await Filter.LoadFilterAsync(FishFilter);
            await Filter.SetModeAsync(ViewMode.Hide);
            var before = await ReadPageAsync();

            await Filter.LoadFilterAsync(new FilterFileData(MachineFile.SamplePath(fileName), null));
            await Log.StepAsync("Check that there is an error, and that nothing changed", async () =>
            {
                await Expect(ViewerPage.MessageArea).ToContainTextAsync($"Could not load '{fileName}': ");
                await AssertUnchangedAsync(before);
            });
            await CheckDialogAsync(FishFilter.FileName, ViewMode.Hide, ("cart equals fish", "1 state", "item=\"fish\""));
        });

    private Task CheckDialogAsync(string fileName, ViewMode mode, params (string Condition, string Matches, string Attributes)[] rules) =>
        Log.StepAsync($"Check that the Filter screen shows {fileName}, its rules and the mode {mode}", async () =>
        {
            await FilterDialog.OpenAsync();
            await Expect(FilterDialog.FileName).ToHaveTextAsync(fileName);
            await Expect(FilterDialog.ModeOption(mode)).ToBeCheckedAsync();
            await Expect(FilterDialog.Rules).ToHaveCountAsync(rules.Length);
            for (var i = 0; i < rules.Length; i++)
            {
                // The page puts space between the parts, but there is none in its text.
                await Expect(FilterDialog.Rules.Nth(i)).ToHaveTextAsync(
                    $"{rules[i].Condition}{rules[i].Matches}{rules[i].Attributes}");
            }
            await FilterDialog.ClickCancelAsync();
        });

    [RichFact]
    public Task VM03_FilterWithoutMatches_SaysSo() =>
        RunAsync("VM-03: A tester sees that a filter matches nothing", async () =>
        {
            var machine = await OpenCartMachineAsync();
            await Filter.LoadFilterAsync(FilterFileData.FromSampleData("filter_no_match.json"));
            await Log.StepAsync("Check the message, and that every state has its normal style", async () =>
            {
                await Expect(ViewerPage.MessageArea).ToHaveTextAsync("Filter matched 0 states.");
                var drawn = await GraphArea.ReadAsync();
                AssertDraws(drawn, machine.Content!);
                AssertEmphasizes(drawn);
            });
        });

    [RichFact]
    public Task VM04_ShortestPath_ShowsOnlyTheWayToTheMatch() =>
        RunAsync("VM-04: A business analyst sees one shortest path to the bought state", async () =>
        {
            var machine = await OpenCartMachineAsync();
            await Filter.LoadFilterAsync(FilterFileData.FromSampleData("filter_cart_bought.json"));
            await Filter.SetModeAsync(ViewMode.ShowOnlyShortestPath);
            await Log.StepAsync("Check that there is one path, from the start to the match", async () =>
            {
                await Expect(ViewerPage.StatusLine).ToHaveTextAsync(
                    "Showing 5 of 9 states \u00b7 4 of 10 transitions \u00b7 1 matched filter");
                var drawn = await GraphArea.ReadAsync();
                AssertEmphasizes(drawn, "S8");
                // Three paths are equally short, so the test does not say which one it must be.
                var path = new List<string> { "S0" };
                while (drawn.Edges.SingleOrDefault(e => e.Source == path[^1]) is { } next && path.Count < 10)
                    path.Add(next.Target);
                Assert.Equal("S8", path[^1]);
                Assert.Equal(path.Order(), drawn.Nodes.Select(n => n.Id).Order());
                Assert.All(drawn.Edges,
                    e => Assert.Contains(new TransitionContent(e.Source, e.Target, e.Label), machine.Content!.Transitions));
            });
        });

    [RichTheory]
    [InlineData("filter_no_match.json", "Filter matched 0 states.")]
    [InlineData("filter_attribute_types.json", "Filter matched 1 state, but none can be reached from the starting state.")]
    public Task VM04_NoPath_SaysWhy(string filterName, string message) =>
        RunAsync($"VM-04: A business analyst sees why there is no path to show with {filterName}", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadMachineAsync(MachineFile.FromSampleData("machine_empty_transition_list.json"));
            await Filter.LoadFilterAsync(FilterFileData.FromSampleData(filterName));
            foreach (var mode in new[] { ViewMode.ShowOnlyAllPaths, ViewMode.ShowOnlyShortestPath })
            {
                await Filter.SetModeAsync(mode);
                await Log.StepAsync("Check the message in the empty graph area", async () =>
                {
                    await Expect(ViewerPage.GraphPlaceholder).ToHaveTextAsync(message);
                    Assert.Empty((await GraphArea.ReadAsync()).Nodes);
                });
            }
        });

    [RichFact]
    public Task VM05_StatesThatAreCutOff_StayVisible() =>
        RunAsync("VM-05: A tester still sees states that can no longer be reached", async () =>
        {
            var machine = await OpenCartMachineAsync();
            // Matches S1, which every path goes through.
            await Filter.LoadFilterAsync(FilterFileData.FromSampleData("filter_attribute_types.json"));
            await Filter.SetModeAsync(ViewMode.Hide);
            await Log.StepAsync("Check that only S1 and its transitions are hidden", async () =>
            {
                AssertDraws(await GraphArea.ReadAsync(), ["S0", "S2", "S3", "S4", "S5", "S6", "S7", "S8"],
                    machine.Content!.Transitions.Where(t => t.Source != "S1" && t.Target != "S1"));
                await Expect(ViewerPage.StatusLine).ToHaveTextAsync(
                    "Showing 8 of 9 states \u00b7 6 of 10 transitions \u00b7 1 matched filter");
            });
        });

    [RichFact]
    public Task VM05_HiddenStartingState_LeavesNoStart() =>
        RunAsync("VM-05: A tester can hide the starting state, and no other state looks like the start", async () =>
        {
            await OpenCartMachineAsync();
            await Filter.LoadFilterAsync(FilterFileData.FromSampleData("filter_start_state.json"));
            await Filter.SetModeAsync(ViewMode.Hide);
            await Log.StepAsync("Check that the start is gone", async () =>
            {
                var drawn = await GraphArea.ReadAsync();
                Assert.Equal(8, drawn.Nodes.Count);
                Assert.Null(drawn.FindState("S0"));
                Assert.DoesNotContain(drawn.Nodes, n => n.IsStart);
            });
        });

    [RichFact]
    public Task VM05_EveryStateHidden_SaysSo() =>
        RunAsync("VM-05: A tester sees that the filter hides every state", async () =>
        {
            await OpenCartMachineAsync();
            await Filter.LoadFilterAsync(FilterFileData.FromSampleData("filter_all_states.json"));
            await Filter.SetModeAsync(ViewMode.Hide);
            await Log.StepAsync("Check the message in the empty graph area", async () =>
            {
                await Expect(ViewerPage.GraphPlaceholder).ToHaveTextAsync("Filter matched every state, so all states are hidden.");
                Assert.Empty((await GraphArea.ReadAsync()).Nodes);
            });
        });

    [RichFact]
    public Task VM06_Filter_CanBeTurnedOffAndOnAgain() =>
        RunAsync("VM-06: A user can turn the filter off, and on again without picking the file", async () =>
        {
            var machine = await OpenCartMachineAsync();
            await Filter.LoadFilterAsync(FishFilter);
            await Graph.ClickStateAsync("S5");
            await Log.StepAsync("Check that the state has the filter's attribute",
                () => Expect(DetailPanel.AttributesSection).ToBeVisibleAsync());

            await Filter.SetModeAsync(ViewMode.ShowAll);
            await Log.StepAsync("Check that the filter is off, but still loaded", async () =>
            {
                await CheckNoFilterIsUsedAsync(machine);
                await Expect(ViewerPage.ActiveFilterName).ToHaveTextAsync("Filter: filter_cart_fish.json (off)");
                await Expect(DetailPanel.Title).ToHaveTextAsync("State S5");
                await Expect(DetailPanel.AttributesSection).ToBeHiddenAsync();
            });

            await Filter.SetModeAsync(ViewMode.Hide);
            await Log.StepAsync("Check that the filter is on again", async () =>
            {
                await Expect(ViewerPage.ActiveFilterName).ToHaveTextAsync("Filter: filter_cart_fish.json");
                await Expect(ViewerPage.StatusLine).ToHaveTextAsync(
                    "Showing 8 of 9 states \u00b7 8 of 10 transitions \u00b7 1 matched filter");
                Assert.Null((await GraphArea.ReadAsync()).FindState("S5"));
            });
        });

    [RichFact]
    public Task VM06_Filter_CanBeRemoved() =>
        RunAsync("VM-06: A user can remove the filter", async () =>
        {
            var machine = await OpenCartMachineAsync();
            await Filter.LoadFilterAsync(FishFilter);
            await Filter.SetModeAsync(ViewMode.Hide);
            await Filter.ClearAsync();
            await Log.StepAsync("Check that the whole machine is shown", async () =>
            {
                await CheckNoFilterIsUsedAsync(machine);
                await Expect(ViewerPage.ActiveFilterName).ToBeHiddenAsync();
            });
            await Log.StepAsync("Check that the Filter screen has no filter, and nothing to choose", async () =>
            {
                await FilterDialog.OpenAsync();
                // Whether there is a period after it is finding 3 in section 7 of the stories document.
                await Expect(FilterDialog.FileName).ToContainTextAsync("No filter loaded");
                await Expect(FilterDialog.Rules).ToHaveCountAsync(0);
                await Expect(FilterDialog.ClearButton).ToBeDisabledAsync();
                await Expect(FilterDialog.ShowOnlyOption).ToBeDisabledAsync();
                foreach (var mode in Enum.GetValues<ViewMode>())
                    await Expect(FilterDialog.ModeOption(mode)).ToBeDisabledAsync();
            });
        });

    private async Task CheckNoFilterIsUsedAsync(MachineFile machine)
    {
        var drawn = await GraphArea.ReadAsync();
        AssertDraws(drawn, machine.Content!);
        AssertEmphasizes(drawn);
        await Expect(ViewerPage.StatusLine).ToHaveTextAsync("Showing 9 of 9 states \u00b7 10 of 10 transitions");
    }
}
