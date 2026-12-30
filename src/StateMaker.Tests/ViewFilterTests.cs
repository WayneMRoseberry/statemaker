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
