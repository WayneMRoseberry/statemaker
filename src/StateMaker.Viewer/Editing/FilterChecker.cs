namespace StateMaker.Viewer.Editing;

/// <summary>Finds the variables a filter can use, and what may keep a filter from working on a
/// machine. Unlike a build, a filter fails on a state that does not have a variable.</summary>
internal static class FilterChecker
{
    /// <summary>
    /// The variables of the machine, the ID of a state, and those of the build file that the
    /// machine does not have yet. A variable that is null in a state counts as missing there.
    /// </summary>
    public static IReadOnlyList<FilterVariable> GetVariables(StateMachine machine, BuildDocument? buildDocument)
    {
        // The library replaces a variable with the name of the state ID.
        var names = machine.States.Values.SelectMany(state => state.Variables.Keys)
            .Distinct().Where(name => name != FilterEngine.StateIdVariableName);
        var variables = names.Select(name => GetVariable(machine, name))
            .Append(new FilterVariable(
                FilterEngine.StateIdVariableName, "State ID", EditorValueKind.Text, IsInMachine: true, IsInEveryState: true))
            .ToList();

        var known = variables.Select(v => v.Name).ToHashSet();
        variables.AddRange((buildDocument?.GetKnownVariables() ?? [])
            .Where(v => !known.Contains(v.Name))
            .Select(v => new FilterVariable(v.Name, v.Name, v.Kind, IsInMachine: false, IsInEveryState: false)));
        return variables;
    }

    private static FilterVariable GetVariable(StateMachine machine, string name)
    {
        var values = machine.States.Values
            .Select(state => state.Variables.GetValueOrDefault(name))
            .Where(value => value is not null)
            .ToList();
        var kinds = values.Select(GetKind).Distinct().ToList();
        return new FilterVariable(name, name, kinds.Count == 1 ? kinds[0] : null,
            IsInMachine: values.Count > 0, IsInEveryState: values.Count == machine.States.Count);
    }

    private static EditorValueKind GetKind(object? value) => value switch
    {
        string => EditorValueKind.Text,
        bool => EditorValueKind.TrueFalse,
        _ => EditorValueKind.Number,
    };

    /// <summary>Warns about each variable that some or all states do not have. The filter may
    /// still work, because "all" and "any" can skip the part that uses it.</summary>
    public static IReadOnlyList<EditError> GetWarnings(
        IReadOnlyList<FilterRuleModel> rules, IReadOnlyList<FilterVariable> variables) =>
        rules.SelectMany((rule, i) => GetMissing(rule, $"rules[{i}]", variables)
            .Select(use => new EditError(
                $"{(use.IsInMachine ? "Some states do not have" : "No state has")} the variable '{use.Name}',"
                + " so the filter may not work on this machine.",
                use.Input))).ToList();

    /// <summary>Runs each rule on the machine, and returns the position of each one that fails, with the
    /// reason.</summary>
    public static IReadOnlyList<(int Position, string Reason)> GetProblems(
        string modelJson, FilterDefinition filter, IReadOnlyList<FilterRuleModel> rules, IReadOnlyList<FilterVariable> variables)
    {
        var problems = new List<(int, string)>();
        foreach (var (i, rule) in filter.Filters.Index())
        {
            try
            {
                ViewFilter.CountMatchesPerRule(modelJson, new FilterDefinition { Filters = { rule } });
            }
            catch (ExpressionEvaluationException)
            {
                // The evaluator's own message is about parameters and quotes.
                problems.Add((i, DescribeProblem(rules[i], variables)));
            }
        }
        return problems;
    }

    private static string DescribeProblem(FilterRuleModel rule, IReadOnlyList<FilterVariable> variables)
    {
        var missing = GetMissing(rule, "", variables).Select(use => $"'{use.Name}'").Distinct().ToList();
        return missing.Count == 0
            ? "This condition does not work on this machine. Check that its result is true or false,"
                + " and that it compares values of the same type."
            : $"This condition does not work on this machine, because not every state has {string.Join(" and ", missing)}."
                + " Use a variable that every state has, or first check something that is true only for the states that have it.";
    }

    private static IEnumerable<(string Input, string Name, bool IsInMachine)> GetMissing(
        FilterRuleModel rule, string input, IReadOnlyList<FilterVariable> variables) =>
        from use in VariableUses.Get(rule.Condition!, $"{input}.condition")
        let variable = variables.FirstOrDefault(v => v.Name == use.Name)
        where variable is not { IsInEveryState: true }
        select (use.Input, use.Name, variable?.IsInMachine ?? false);
}
