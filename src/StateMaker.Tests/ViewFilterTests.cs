namespace StateMaker.Tests;

public class ViewFilterTests
{
    private const string ModelJson = """
        {
          "startingStateId": "S0",
          "states": {
            "S0": { "step": 0 },
            "S1": { "step": 1, "attributes": { "owner": "me" } },
            "S2": { "step": 2 }
          },
          "transitions": [
            { "sourceStateId": "S0", "targetStateId": "S1", "ruleName": "Go" },
            { "sourceStateId": "S1", "targetStateId": "S2", "ruleName": "Go" },
            { "sourceStateId": "S2", "targetStateId": "S0", "ruleName": "Back" }
          ]
        }
        """;

    private static FilterDefinition Filter(string condition) => new()
    {
        Filters =
        {
            new FilterRule
            {
                Condition = condition,
                Attributes = new Dictionary<string, object?> { ["tag"] = "hit" }
            }
        }
    };

    private static void AssertSameMachine(StateMachine expected, StateMachine actual)
    {
        Assert.Equal(expected.StartingStateId, actual.StartingStateId);
        Assert.Equal(expected.States, actual.States);
        Assert.Equal(
            expected.Transitions.Select(t => (t.SourceStateId, t.TargetStateId, t.RuleName)),
            actual.Transitions.Select(t => (t.SourceStateId, t.TargetStateId, t.RuleName)));
    }

    [Fact]
    public void ShowAll_ReturnsUnfilteredModelWithNoMatches()
    {
        var result = ViewFilter.Apply(ModelJson, Filter("step >= 1"), ViewMode.ShowAll);

        Assert.Empty(result.MatchingStateIds);
        AssertSameMachine(new JsonImporter().Import(ModelJson), result.StateMachine);
    }

    [Fact]
    public void Emphasize_ShowsEverything_WithAttributesOnlyOnMatches()
    {
        var result = ViewFilter.Apply(ModelJson, Filter("step >= 1"), ViewMode.Emphasize);

        Assert.Equal(new[] { "S1", "S2" }, result.MatchingStateIds.Order());
        Assert.Equal("S0", result.StateMachine.StartingStateId);
        Assert.Equal(3, result.StateMachine.States.Count);
        Assert.Equal(3, result.StateMachine.Transitions.Count);
        Assert.Empty(result.StateMachine.States["S0"].Attributes);
        Assert.Equal("hit", result.StateMachine.States["S1"].Attributes["tag"]);
        Assert.Equal("me", result.StateMachine.States["S1"].Attributes["owner"]);
        Assert.Equal("hit", result.StateMachine.States["S2"].Attributes["tag"]);
    }

    [Fact]
    public void Emphasize_NoMatches_ShowsUnfilteredModel()
    {
        var result = ViewFilter.Apply(ModelJson, Filter("step > 99"), ViewMode.Emphasize);

        Assert.Empty(result.MatchingStateIds);
        AssertSameMachine(new JsonImporter().Import(ModelJson), result.StateMachine);
    }

    [Fact]
    public void Emphasize_ThenShowAll_LeavesNoTraceOfTheFilter()
    {
        var filter = Filter("step >= 1");
        ViewFilter.Apply(ModelJson, filter, ViewMode.Emphasize);

        var result = ViewFilter.Apply(ModelJson, filter, ViewMode.ShowAll);

        AssertSameMachine(new JsonImporter().Import(ModelJson), result.StateMachine);
    }

    // ---- Show Only (all paths) and Hide ----

    /// <summary>Builds model JSON from "A>B" transitions. States are listed first, the first
    /// one is the start, and each has its own ID as the variable "id".</summary>
    private static string Model(string states, string transitions)
    {
        var ids = states.Split(' ');
        var stateJson = ids.Select(id => $"\"{id}\": {{ \"id\": \"{id}\" }}");
        var transitionJson = transitions.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Split('>'))
            .Select(p => $"{{ \"sourceStateId\": \"{p[0]}\", \"targetStateId\": \"{p[1]}\", \"ruleName\": \"r\" }}");
        return $"{{ \"startingStateId\": \"{ids[0]}\", \"states\": {{ {string.Join(", ", stateJson)} }}, "
            + $"\"transitions\": [ {string.Join(", ", transitionJson)} ] }}";
    }

    private static string StateList(StateMachine machine) => string.Join(' ', machine.States.Keys);

    private static string TransitionList(StateMachine machine) =>
        string.Join(' ', machine.Transitions.Select(t => $"{t.SourceStateId}>{t.TargetStateId}"));

    [Theory]
    // Branches that merge before the match: both are kept, the dead end D is not.
    [InlineData("A B C D E F", "A>B A>C B>D B>E C>E E>F", "id == 'F'", "A B C E F", "A>B A>C B>E C>E E>F")]
    // A longer and a shorter path to the match are both kept.
    [InlineData("A B C D", "A>B B>C A>C C>D", "id == 'C'", "A B C", "A>B B>C A>C")]
    // A cycle on the way to the match, and one leading back from it.
    [InlineData("A B C D", "A>B B>A B>C C>B C>D", "id == 'C'", "A B C", "A>B B>A B>C C>B")]
    // The start matches: it is shown alone, or with the paths to other matches.
    [InlineData("A B C", "A>B B>C", "id == 'A'", "A", "")]
    [InlineData("A B C", "A>B B>C", "id == 'A' || id == 'B'", "A B", "A>B")]
    // An unreachable match (X) is left out when another match can be reached.
    [InlineData("A B X", "A>B X>B", "id == 'B' || id == 'X'", "A B", "A>B")]
    // Several transitions between two states are all kept.
    [InlineData("A B", "A>B A>B", "id == 'B'", "A B", "A>B A>B")]
    public void ShowOnlyAllPaths_KeepsEveryPathToMatches(
        string states, string transitions, string condition, string expectedStates, string expectedTransitions)
    {
        var result = ViewFilter.Apply(Model(states, transitions), Filter(condition), ViewMode.ShowOnlyAllPaths);

        Assert.Equal(expectedStates, StateList(result.StateMachine));
        Assert.Equal(expectedTransitions, TransitionList(result.StateMachine));
        Assert.Equal("A", result.StateMachine.StartingStateId);
        foreach (var (id, state) in result.StateMachine.States)
            Assert.Equal(result.MatchingStateIds.Contains(id), state.Attributes.ContainsKey("tag"));
    }

    [Theory]
    [InlineData("id == 'nothing'", 0)]
    [InlineData("id == 'X'", 1)]
    public void ShowOnlyAllPaths_NoReachableMatch_IsEmpty(string condition, int matchedCount)
    {
        var result = ViewFilter.Apply(Model("A B X", "A>B X>B"), Filter(condition), ViewMode.ShowOnlyAllPaths);

        Assert.Empty(result.StateMachine.States);
        Assert.Empty(result.StateMachine.Transitions);
        Assert.Null(result.StateMachine.StartingStateId);
        Assert.Empty(result.MatchingStateIds);
        Assert.Equal(matchedCount, result.MatchedCount);
    }

    [Fact]
    public void ShowOnlyAllPaths_UnreachableMatch_IsCountedButNotListed()
    {
        var result = ViewFilter.Apply(Model("A B X", "A>B X>B"), Filter("id != 'A'"), ViewMode.ShowOnlyAllPaths);

        Assert.Equal(new[] { "B" }, result.MatchingStateIds);
        Assert.Equal(2, result.MatchedCount);
    }

    [Theory]
    [InlineData("machine_2branch_merge_10deep.json")]
    [InlineData("machine_cart_3options_select_buy_2loopback.json")]
    [InlineData("machine_doubleloopchain_4chain_20states.json")]
    [InlineData("machine_empty_transition_list.json")]
    public void ShowOnlyAllPaths_EqualsPathFilterOutput(string fileName)
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "sampledata", fileName));
        foreach (var condition in new[] { "step == 2", "step == 4", "step >= 9", "step % 2 == 0", "_stateId == 'S4'" })
        {
            var filtered = new FilterEngine(new ExpressionEvaluator()).Apply(new JsonImporter().Import(json), Filter(condition));
            var expected = new PathFilter(filtered.StateMachine, filtered.SelectedStateIds).Filter();

            var actual = ViewFilter.Apply(json, Filter(condition), ViewMode.ShowOnlyAllPaths);

            Assert.Equal(expected.StartingStateId, actual.StateMachine.StartingStateId);
            Assert.Equal(expected.States.OrderBy(s => s.Key, StringComparer.Ordinal),
                actual.StateMachine.States.OrderBy(s => s.Key, StringComparer.Ordinal));
            Assert.Equal(TransitionList(expected), TransitionList(actual.StateMachine));
        }
    }

    [Fact]
    public void ShowOnlyShortestPath_KeepsOnePathAndMarksOnlyMatches()
    {
        var result = ViewFilter.Apply(
            Model("A B C D X", "A>B B>C C>D A>C X>D"), Filter("id == 'D' || id == 'X'"), ViewMode.ShowOnlyShortestPath);

        Assert.Equal("A C D", StateList(result.StateMachine));
        Assert.Equal("C>D A>C", TransitionList(result.StateMachine));
        Assert.Equal("A", result.StateMachine.StartingStateId);
        Assert.Equal(new[] { "D" }, result.MatchingStateIds);
        Assert.Equal(2, result.MatchedCount);
        Assert.Equal("hit", result.StateMachine.States["D"].Attributes["tag"]);
        Assert.Empty(result.StateMachine.States["C"].Attributes);
    }

    [Theory]
    [InlineData("id == 'nothing'", 0)]
    [InlineData("id == 'X'", 1)]
    public void ShowOnlyShortestPath_NoReachableMatch_IsEmpty(string condition, int matchedCount)
    {
        var result = ViewFilter.Apply(Model("A B X", "A>B X>B"), Filter(condition), ViewMode.ShowOnlyShortestPath);

        Assert.Empty(result.StateMachine.States);
        Assert.Empty(result.MatchingStateIds);
        Assert.Equal(matchedCount, result.MatchedCount);
    }

    /// <summary>Every sample model except the two that are invalid on purpose.</summary>
    public static IEnumerable<object[]> SampleModels() =>
        Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "sampledata"), "machine_*.json")
            .Select(f => Path.GetFileName(f)!)
            .Where(f => f is not "machine_empty_states.json"
                and not "machine_invalid_nonexistent_nodes_in_transitions.json")
            .Order(StringComparer.Ordinal)
            .Select(f => new object[] { f });

    /// <summary>Number of steps from the start to each reachable state.</summary>
    private static Dictionary<string, int> Distances(StateMachine machine)
    {
        var distances = new Dictionary<string, int>();
        if (machine.StartingStateId is null)
            return distances;

        distances[machine.StartingStateId] = 0;
        // Repeat over all transitions until nothing improves: slow, but independent of the
        // breadth-first search being tested.
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var t in machine.Transitions)
            {
                if (distances.TryGetValue(t.SourceStateId, out var d)
                    && d + 1 < distances.GetValueOrDefault(t.TargetStateId, int.MaxValue))
                {
                    distances[t.TargetStateId] = d + 1;
                    changed = true;
                }
            }
        }
        return distances;
    }

    [Theory]
    [MemberData(nameof(SampleModels))]
    public void ShowOnlyShortestPath_OnSamples_IsShortestAndWithinAllPaths(string fileName)
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "sampledata", fileName));
        var modelDistances = Distances(new JsonImporter().Import(json));

        foreach (var condition in new[]
            { "step == 0", "step == 2", "step == 5", "step >= 4", "step % 2 == 0", "step > 1000", "_stateId == 'S4'" })
        {
            var all = ViewFilter.Apply(json, Filter(condition), ViewMode.ShowOnlyAllPaths);
            var shortest = ViewFilter.Apply(json, Filter(condition), ViewMode.ShowOnlyShortestPath);

            Assert.Subset(all.StateMachine.States.Keys.ToHashSet(), shortest.StateMachine.States.Keys.ToHashSet());
            Assert.Equal(all.MatchingStateIds.Order(), shortest.MatchingStateIds.Order());
            Assert.Equal(all.StateMachine.StartingStateId, shortest.StateMachine.StartingStateId);

            // One path to each state means every state but the start is entered exactly once.
            Assert.Equal(Math.Max(0, shortest.StateMachine.States.Count - 1), shortest.StateMachine.Transitions.Count);
            var distances = Distances(shortest.StateMachine);
            Assert.Equal(shortest.StateMachine.States.Count, distances.Count);
            Assert.All(distances, d => Assert.Equal(modelDistances[d.Key], d.Value));
        }
    }

    [Theory]
    // C can no longer be reached from the start; it is still shown.
    [InlineData("id == 'B'", "A C", "C>A", "A", 1)]
    // Transitions into and out of a hidden state go; the others stay.
    [InlineData("id == 'C'", "A B", "A>B B>B", "A", 1)]
    // The start is hidden like any other state, and no other state takes its place.
    [InlineData("id == 'A'", "B C", "B>B B>C", null, 1)]
    [InlineData("id == 'nothing'", "A B C", "A>B B>B B>C C>A", "A", 0)]
    [InlineData("id != ''", "", "", null, 3)]
    public void Hide_RemovesMatchesAndTheirTransitions(
        string condition, string expectedStates, string expectedTransitions, string? expectedStart, int matchedCount)
    {
        var result = ViewFilter.Apply(Model("A B C", "A>B B>B B>C C>A"), Filter(condition), ViewMode.Hide);

        Assert.Equal(expectedStates, StateList(result.StateMachine));
        Assert.Equal(expectedTransitions, TransitionList(result.StateMachine));
        Assert.Equal(expectedStart, result.StateMachine.StartingStateId);
        Assert.Empty(result.MatchingStateIds);
        Assert.Equal(matchedCount, result.MatchedCount);
        Assert.All(result.StateMachine.States.Values, s => Assert.Empty(s.Attributes));
    }

    [Fact]
    public void CountMatchesPerRule_CountsEachRuleOnItsOwn_InOrder()
    {
        var filter = new FilterDefinition
        {
            Filters =
            {
                new FilterRule { Condition = "step >= 1" },
                new FilterRule { Condition = "step > 99" },
                new FilterRule { Condition = "step >= 0" },
                new FilterRule { Condition = "_stateId == 'S2'" },
            }
        };

        Assert.Equal(new[] { 2, 0, 3, 1 }, ViewFilter.CountMatchesPerRule(ModelJson, filter));
    }

    [Fact]
    public void CountMatchesPerRule_NoRules_ReturnsEmpty()
    {
        Assert.Empty(ViewFilter.CountMatchesPerRule(ModelJson, new FilterDefinition()));
    }

    [Fact]
    public void Emphasize_BadCondition_Throws()
    {
        Assert.Throws<ExpressionEvaluationException>(() =>
            ViewFilter.Apply(ModelJson, Filter("missing == 1"), ViewMode.Emphasize));
    }
}
