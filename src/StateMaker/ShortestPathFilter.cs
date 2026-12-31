namespace StateMaker;

/// <summary>
/// Keeps the starting state, each selected state that can be reached from it, and the states
/// and transitions on one shortest path from the start to each of them. Selected states that
/// cannot be reached are left out, and the result is empty when none can be reached, as in
/// <see cref="PathFilter"/>.
/// </summary>
public class ShortestPathFilter
{
    private readonly StateMachine _stateMachine;
    private readonly IReadOnlySet<string> _selectedStateIds;

    public ShortestPathFilter(StateMachine stateMachine, IReadOnlySet<string> selectedStateIds)
    {
        _stateMachine = stateMachine;
        _selectedStateIds = selectedStateIds;
    }

    /// <summary>
    /// Returns the filtered machine, with states and transitions in the order of the original.
    /// When several shortest paths have the same length, the one found first by following
    /// transitions in their original order is kept, so the result is the same on every run.
    /// </summary>
    public StateMachine Filter()
    {
        var result = new StateMachine();
        var startId = _stateMachine.StartingStateId;
        if (startId is null)
            return result;

        var arrivals = FindArrivals(startId);

        // Walk back from each match to the start, stopping where an earlier walk already went.
        var pathStates = new HashSet<string>();
        var pathTransitions = new HashSet<Transition>();
        foreach (var selectedId in _selectedStateIds)
        {
            if (!arrivals.ContainsKey(selectedId))
                continue;

            var current = selectedId;
            while (pathStates.Add(current) && arrivals[current] is { } arrival)
            {
                pathTransitions.Add(arrival);
                current = arrival.SourceStateId;
            }
        }

        if (pathStates.Count == 0)
            return result;

        foreach (var (id, state) in _stateMachine.States)
        {
            if (pathStates.Contains(id))
                result.AddOrUpdateState(id, state);
        }
        result.StartingStateId = startId;
        result.Transitions.AddRange(_stateMachine.Transitions.Where(pathTransitions.Contains));
        return result;
    }

    /// <summary>Breadth-first search from the start. Maps every reachable state to the
    /// transition that first reached it, which is the last step of a shortest path to it; the
    /// start maps to null.</summary>
    private Dictionary<string, Transition?> FindArrivals(string startId)
    {
        var outgoing = _stateMachine.Transitions.ToLookup(t => t.SourceStateId);
        var arrivals = new Dictionary<string, Transition?> { [startId] = null };
        var queue = new Queue<string>();
        queue.Enqueue(startId);

        while (queue.Count > 0)
        {
            foreach (var transition in outgoing[queue.Dequeue()])
            {
                if (arrivals.TryAdd(transition.TargetStateId, transition))
                    queue.Enqueue(transition.TargetStateId);
            }
        }

        return arrivals;
    }
}
