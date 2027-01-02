namespace StateMaker.Viewer.Editing;

/// <summary>
/// Describes conditions and changes in plain words. Call it only with models that
/// <see cref="ExpressionWriter"/> accepts. Advanced text is shown as typed.
/// </summary>
public static class ExpressionDescriber
{
    // Text that would read as a part of the sentence.
    private static readonly HashSet<string> SentenceWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "true", "false", "and", "or", "not", "either", "both", "all",
    };

    /// <summary>For example "ui equals alerts, and either step is less than 5 or vha is true".</summary>
    public static string DescribeCondition(ConditionModel condition)
    {
        ArgumentNullException.ThrowIfNull(condition);

        if (condition.Group is not { } group)
            return condition.AdvancedText ?? "";

        return group.Items is null or [] ? "Always" : DescribeOuter(Unwrap(group));
    }

    /// <summary>For example "set step to step plus 1".</summary>
    public static string DescribeChange(ChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(change);

        var newValue = change.Action switch
        {
            ChangeAction.Set => DescribeValue(change.Value!),
            ChangeAction.Copy => $"the value of {DescribeName(change.Source)}",
            ChangeAction.Calculate => DescribeCalculation(change),
            ChangeAction.Advanced => change.AdvancedText,
            _ => throw new ArgumentOutOfRangeException(nameof(change), change.Action, null),
        };
        return $"set {DescribeName(change.Variable)} to {newValue}";
    }

    // A group with one item means the same as the item, unless it has a "not".
    private static ConditionItem Unwrap(ConditionItem item)
    {
        while (item is ConditionGroup { IsNegated: false, Items: [var only] })
            item = only;
        return item;
    }

    private static string DescribeOuter(ConditionItem item) => item switch
    {
        ConditionGroup { IsNegated: true } group => $"not ({DescribeOuter(Unwrap(group with { IsNegated = false }))})",
        ConditionGroup group => Join(group, HasNestedGroup(group) ? ", " : " "),
        _ => DescribeRow((ConditionRow)item),
    };

    // Inside another group, "either" or "both" shows where the group starts. Brackets show both
    // ends of a group that has commas of its own.
    private static string DescribeNested(ConditionItem item)
    {
        if (item is not ConditionGroup { IsNegated: false } group)
            return DescribeOuter(item);
        if (HasNestedGroup(group))
            return $"({DescribeOuter(group)})";

        var opening = group.Match == GroupMatch.Any ? "either" : group.Items!.Count == 2 ? "both" : "all of";
        return $"{opening} {Join(group, " ")}";
    }

    private static string Join(ConditionGroup group, string space) =>
        string.Join(
            $"{space}{(group.Match == GroupMatch.Any ? "or" : "and")} ",
            group.Items!.Select(item => DescribeNested(Unwrap(item))));

    // A group with "not" always has brackets, so it reads like a row.
    private static bool HasNestedGroup(ConditionGroup group) =>
        group.Items!.Any(item => Unwrap(item) is ConditionGroup { IsNegated: false });

    private static string DescribeRow(ConditionRow row)
    {
        var isTrueFalse = row.Value?.Value?.Kind == EditorValueKind.TrueFalse;
        var comparison = row.Comparison switch
        {
            Comparison.Equals => isTrueFalse ? "is" : "equals",
            Comparison.DoesNotEqual => isTrueFalse ? "is not" : "does not equal",
            Comparison.IsLessThan => "is less than",
            Comparison.IsAtMost => "is at most",
            Comparison.IsGreaterThan => "is greater than",
            Comparison.IsAtLeast => "is at least",
            _ => throw new ArgumentOutOfRangeException(nameof(row), row.Comparison, null),
        };
        var value = row.Value?.Variable is { } variable
            ? $"the value of {DescribeName(variable)}"
            : DescribeValue(row.Value!.Value!);
        return $"{DescribeName(row.Variable)} {comparison} {value}";
    }

    private static string DescribeCalculation(ChangeModel change)
    {
        var first = DescribeName(change.Source);
        var second = change.Operand?.Variable is { } variable
            ? DescribeName(variable)
            : DescribeValue(change.Operand!.Value!);
        return change.Operation switch
        {
            Operation.Plus => $"{first} plus {second}",
            Operation.Minus => $"{first} minus {second}",
            Operation.Times => $"{first} times {second}",
            Operation.DividedBy => $"{first} divided by {second}",
            Operation.Remainder => $"the remainder of {first} divided by {second}",
            _ => throw new ArgumentOutOfRangeException(nameof(change), change.Operation, null),
        };
    }

    private static string? DescribeName(string? name) => name == "_stateId" ? "State ID" : name;

    private static string? DescribeValue(EditorValue value)
    {
        if (value is not { Kind: EditorValueKind.Text, Content: { } text })
            return value.Content;
        if (text.Length == 0)
            return "empty text";

        // Only a plain word can do without quotes. Others could hide a space at the end, or
        // look like a number, like true, or like more of the sentence.
        var isPlainWord = char.IsLetter(text[0])
            && text.All(c => char.IsLetterOrDigit(c) || c is '_' or '-')
            && !SentenceWords.Contains(text);
        return isPlainWord
            ? text
            : $"\"{text.ReplaceLineEndings("↵")}\"";
    }
}
