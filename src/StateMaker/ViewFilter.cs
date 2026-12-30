namespace StateMaker;

/// <summary>The part of a model that is visible in a display mode.</summary>
public sealed class ViewFilterResult
{
    public ViewFilterResult(StateMachine stateMachine, IReadOnlySet<string> matchingStateIds)
    {
        StateMachine = stateMachine;
        MatchingStateIds = matchingStateIds;
    }

    public StateMachine StateMachine { get; }

    /// <summary>IDs of the states that match the filter. Always empty in <see cref="ViewMode.ShowAll"/>.</summary>
    public IReadOnlySet<string> MatchingStateIds { get; }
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

        switch (mode)
        {
            case ViewMode.ShowAll:
                return new ViewFilterResult(model, new HashSet<string>());

            case ViewMode.Emphasize:
                var result = new FilterEngine(new ExpressionEvaluator()).Apply(model, filterDefinition);
                return new ViewFilterResult(result.StateMachine, result.SelectedStateIds);

            default:
                throw new NotSupportedException($"Display mode '{mode}' is not supported yet.");
        }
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
