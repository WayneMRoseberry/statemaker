namespace StateMaker.Tests;

public class ShortestPathFilterTests
{
    /// <summary>Builds a machine whose first state is the start. Transitions are written
    /// "A>B" and named r0, r1, ... in order.</summary>
    private static StateMachine Machine(string states, string transitions)
    {
        var machine = new StateMachine();
        foreach (var id in states.Split(' '))
            machine.AddOrUpdateState(id, new State());
        machine.StartingStateId = states.Split(' ')[0];

        var pairs = transitions.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Split('>'));
        machine.Transitions.AddRange(pairs.Select((p, i) => new Transition(p[0], p[1], $"r{i}")));
        return machine;
    }

    private static StateMachine Filter(StateMachine machine, string selected) =>
        new ShortestPathFilter(machine, selected.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet()).Filter();

    [Theory]
    // Linear chain: nothing after the match.
    [InlineData("A B C D", "A>B B>C C>D", "C", "A B C", "A>B B>C")]
    // Branches: only the branch with the match.
    [InlineData("A B C D", "A>B A>C C>D", "D", "A C D", "A>C C>D")]
    // Matches on different branches: one path to each.
    [InlineData("A B C D E", "A>B A>C B>D C>E", "D E", "A B C D E", "A>B A>C B>D C>E")]
    // Paths of different length that merge at the match: only the shorter one.
    [InlineData("A B C D", "A>B B>C C>D A>D", "D", "A D", "A>D")]
    // A match on the longer route brings in its own path, but not the rest of the long route.
    [InlineData("A B C D", "A>B B>C C>D A>D", "C D", "A B C D", "A>B B>C A>D")]
    // Equal length: the first transition in model order wins, not the first state.
    [InlineData("A B C D", "A>B A>C B>D C>D", "D", "A B D", "A>B B>D")]
    [InlineData("A B C D", "A>C A>B B>D C>D", "D", "A C D", "A>C C>D")]
    // A match on the way to another match.
    [InlineData("A B C", "A>B B>C", "B C", "A B C", "A>B B>C")]
    // Cycles: transitions leading back are dropped.
    [InlineData("A B C", "A>B B>A B>C C>B C>A B>B", "C", "A B C", "A>B B>C")]
    // The start matches: alone, without its loops, or with the path to another match.
    [InlineData("A B", "A>B B>A A>A", "A", "A", "")]
    [InlineData("A B C", "A>B B>C", "A B", "A B", "A>B")]
    // An unreachable match (X) is left out when another match can be reached.
    [InlineData("A B X", "A>B X>B", "B X", "A B", "A>B")]
    public void Filter_KeepsOneShortestPathToEachMatch(
        string states, string transitions, string selected, string expectedStates, string expectedTransitions)
    {
        var result = Filter(Machine(states, transitions), selected);

        Assert.Equal(expectedStates, string.Join(' ', result.States.Keys));
        Assert.Equal(expectedTransitions,
            string.Join(' ', result.Transitions.Select(t => $"{t.SourceStateId}>{t.TargetStateId}")));
        Assert.Equal("A", result.StartingStateId);
    }

    [Fact]
    public void Filter_SeveralTransitionsBetweenTwoStates_KeepsTheFirst()
    {
        var result = Filter(Machine("A B", "A>B A>B A>B"), "B");

        Assert.Equal("r0", Assert.Single(result.Transitions).RuleName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("X")]
    [InlineData("notInTheMachine")]
    public void Filter_NoReachableMatch_ReturnsEmptyMachine(string selected)
    {
        var result = Filter(Machine("A B X", "A>B X>B"), selected);

        Assert.Empty(result.States);
        Assert.Empty(result.Transitions);
        Assert.Null(result.StartingStateId);
    }

    [Fact]
    public void Filter_NoStartingState_ReturnsEmptyMachine()
    {
        var machine = Machine("A B", "A>B");
        machine.StartingStateId = null;

        Assert.Empty(Filter(machine, "B").States);
    }

    [Fact]
    public void Filter_SelectionOrder_DoesNotChangeTheResult()
    {
        var machine = Machine("A B C D E F", "A>B A>C B>D C>D D>E D>F C>F");

        var first = Filter(machine, "D E F");
        var second = Filter(machine, "F E D");

        Assert.Equal(first.States.Keys, second.States.Keys);
        Assert.Equal(first.Transitions, second.Transitions);
    }

    [Fact]
    public void Filter_DoesNotChangeTheOriginal()
    {
        var machine = Machine("A B C D", "A>B B>C C>D A>D");

        Filter(machine, "D");

        Assert.Equal(4, machine.States.Count);
        Assert.Equal(4, machine.Transitions.Count);
        Assert.Equal("A", machine.StartingStateId);
    }
}
