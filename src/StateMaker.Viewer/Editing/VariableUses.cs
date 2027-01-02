namespace StateMaker.Viewer.Editing;

/// <summary>Finds every place where a condition or change uses a variable, with its input.
/// Call only with models that <see cref="ExpressionWriter"/> accepts.</summary>
internal static class VariableUses
{
    public static IEnumerable<(string Input, string Name)> Get(BuildRuleModel rule)
    {
        return Get(rule.Condition!, "condition").Concat((rule.Changes ?? []).SelectMany((change, i) => change.Action switch
        {
            ChangeAction.Copy => [($"changes[{i}].source", change.Source!)],
            ChangeAction.Calculate when change.Operand!.Variable is { } second =>
                [($"changes[{i}].source", change.Source!), ($"changes[{i}].operand", second)],
            ChangeAction.Calculate => [($"changes[{i}].source", change.Source!)],
            ChangeAction.Advanced => Get(change.AdvancedText!, $"changes[{i}].advancedText"),
            _ => Array.Empty<(string, string)>(),
        }));
    }

    public static IEnumerable<(string Input, string Name)> Get(ConditionModel condition, string input) =>
        condition.Group is { } group
            ? Get(group, $"{input}.group")
            : Get(condition.AdvancedText!, $"{input}.advancedText");

    private static IEnumerable<(string Input, string Name)> Get(ConditionItem item, string input) => item switch
    {
        ConditionGroup group => group.Items!.SelectMany((child, i) => Get(child, $"{input}.items[{i}]")),
        ConditionRow { Value.Variable: { } second } row => [($"{input}.variable", row.Variable!), ($"{input}.value", second)],
        _ => [($"{input}.variable", ((ConditionRow)item).Variable!)],
    };

    private static IEnumerable<(string Input, string Name)> Get(string expression, string input) =>
        ExpressionReader.GetVariableNames(expression).Distinct().Select(name => (input, name));
}
