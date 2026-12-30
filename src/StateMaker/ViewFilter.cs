namespace StateMaker;

/// <summary>The part of a model that is visible in a display mode.</summary>
public sealed class ViewFilterResult
{
    public ViewFilterResult(StateMachine stateMachine, IReadOnlySet<string> matchingStateIds, int matchedCount)
    {
        StateMachine = stateMachine;
        MatchingStateIds = matchingStateIds;
        MatchedCount = matchedCount;
    }

    public StateMachine StateMachine { get; }

    /// <summary>IDs of the visible states that match the filter. Always empty in
    /// <see cref="ViewMode.ShowAll"/> and <see cref="ViewMode.Hide"/>.</summary>
    public IReadOnlySet<string> MatchingStateIds { get; }

    /// <summary>How many states of the whole model match the filter, visible or not. Always 0
    /// in <see cref="ViewMode.ShowAll"/>, which does not use the filter.</summary>
    public int MatchedCount { get; }
}

/// <summary>Applies a filter to a model in a given display mode.</summary>
public static class ViewFilter
{
    /// <summary>
    /// Returns the visible state machine and the matching state IDs. Takes the model as JSON
    /// because <see cref="FilterEngine"/> adds attributes to the states it is given: every call
    /// imports a fresh copy, so no result affects the loaded model or another result.
    /// </summary>
    public static ViewFilterResult Apply(string modelJson, FilterDefinition filterDefinition, ViewMode mode)
    {
        ArgumentNullException.ThrowIfNull(modelJson);
        ArgumentNullException.ThrowIfNull(filterDefinition);

        var model = new JsonImporter().Import(modelJson);
        if (mode == ViewMode.ShowAll)
            return new ViewFilterResult(model, new HashSet<string>(), 0);

        var matches = new FilterEngine(new ExpressionEvaluator()).Apply(model, filterDefinition).SelectedStateIds;
        var visible = mode switch
        {
            ViewMode.Emphasize => model,
            ViewMode.ShowOnlyAllPaths => InModelOrder(new PathFilter(model, matches).Filter(), model),
            ViewMode.Hide => RemoveStates(model, matches),
            ViewMode.ShowOnlyShortestPath => new ShortestPathFilter(model, matches).Filter(),
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown display mode."),
        };

        var visibleMatches = matches.Where(visible.States.ContainsKey).ToHashSet();
        return new ViewFilterResult(visible, visibleMatches, matches.Count);
    }

    /// <summary>
    /// Puts the states of <paramref name="part"/> in the order they have in the model. PathFilter
    /// returns them in search order, from the matches backwards; graph layouts use the order to
    /// decide which transitions of a cycle point back, so it would pull the start off the top.
    /// </summary>
    private static StateMachine InModelOrder(StateMachine part, StateMachine model)
    {
        var ordered = new StateMachine();
        foreach (var (id, state) in model.States)
        {
            if (part.States.ContainsKey(id))
                ordered.AddOrUpdateState(id, state);
        }
        ordered.StartingStateId = part.StartingStateId;
        ordered.Transitions.AddRange(part.Transitions);
        return ordered;
    }

    /// <summary>Removes the states and every transition to or from them. Removing the starting
    /// state leaves the machine without one.</summary>
    private static StateMachine RemoveStates(StateMachine model, HashSet<string> stateIds)
    {
        foreach (var id in stateIds)
            model.RemoveState(id);
        model.Transitions.RemoveAll(t => stateIds.Contains(t.SourceStateId) || stateIds.Contains(t.TargetStateId));
        return model;
    }

    /// <summary>
    /// Returns, for each rule in order, how many states of the model it matches on its own.
    /// A state that matches several rules is counted for each of them.
    /// </summary>
    public static IReadOnlyList<int> CountMatchesPerRule(string modelJson, FilterDefinition filterDefinition)
    {
        ArgumentNullException.ThrowIfNull(modelJson);
        ArgumentNullException.ThrowIfNull(filterDefinition);

        // One copy is enough for all rules: conditions cannot see the attributes rules add.
        var model = new JsonImporter().Import(modelJson);
        var engine = new FilterEngine(new ExpressionEvaluator());

        return filterDefinition.Filters
            .Select(rule => engine.Apply(model, new FilterDefinition { Filters = { rule } }).SelectedStateIds.Count)
            .ToList();
    }
}
