using System.Globalization;
using System.Text.RegularExpressions;
using NCalc;

namespace StateMaker.Viewer.Editing;

/// <summary>A condition as the editor shows it. <see cref="Reason"/> says why it is advanced
/// text, or is null when it is shown as rows.</summary>
public sealed record ConditionReading(ConditionModel Condition, string? Reason);

/// <summary>
/// Turns expressions into the rows, groups and changes of the editors. An expression that they
/// cannot represent exactly becomes advanced text.
/// </summary>
public static partial class ExpressionReader
{
    private const string NotShown = "Rows cannot show a part of this expression.";
    private const string ComparesResult = "Rows cannot show a comparison that compares the result of another condition.";

    /// <summary>Reads a condition as rows and groups, or as advanced text with the reason.</summary>
    public static ConditionReading ReadCondition(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);

        var parsed = Parse(expression);
        if (parsed is null)
            return AsAdvancedText("This is not a valid expression.");

        ConditionGroup group;
        if (parsed is ValueExpression { Value: true })
        {
            group = new ConditionGroup(GroupMatch.All, false, []);
        }
        else
        {
            var item = ReadItem(parsed, out var reason);
            if (item is null)
                return AsAdvancedText(reason);
            group = item as ConditionGroup ?? new ConditionGroup(GroupMatch.All, false, [item]);
        }

        var condition = ConditionModel.FromGroup(group);
        return IsExact(parsed, () => ExpressionWriter.WriteCondition(condition))
            ? new ConditionReading(condition, null)
            : AsAdvancedText(NotShown);

        ConditionReading AsAdvancedText(string? reason) =>
            new(ConditionModel.FromAdvancedText(expression), reason);
    }

    /// <summary>Reads the expression for the new value of <paramref name="variable"/>, as the
    /// simplest action that represents it exactly.</summary>
    public static ChangeModel ReadChange(string variable, string expression)
    {
        ArgumentNullException.ThrowIfNull(variable);
        ArgumentNullException.ThrowIfNull(expression);

        if (Parse(expression) is { } parsed
            && ReadSimpleChange(variable, parsed) is { } change
            && IsExact(parsed, () => ExpressionWriter.WriteChange(change)))
        {
            return change;
        }

        return new ChangeModel(variable, ChangeAction.Advanced) { AdvancedText = expression };
    }

    /// <summary>
    /// True if two expressions differ only in spelling and extra brackets. False if in doubt,
    /// for example for an expression with a function.
    /// </summary>
    public static bool HaveSameStructure(string first, string second) =>
        Parse(first) is { } a && Parse(second) is { } b && AreSame(a, b);

    /// <summary>Returns null if the syntax is invalid.</summary>
    internal static LogicalExpression? Parse(string expression)
    {
        // LogicalExpression is null until HasErrors has parsed the text.
        var parsed = new Expression(expression, ExpressionOptions.NoCache);
        return parsed.HasErrors() ? null : parsed.LogicalExpression;
    }

    /// <summary>
    /// Writes the variable <paramref name="name"/> as text everywhere in an expression, and
    /// leaves the rest as the user typed it. Refuses if the expression does not use the variable.
    /// </summary>
    public static string WriteVariableAsText(string expression, string name)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(name);

        var names = GetVariableNames(expression).ToHashSet();
        if (names.Remove(name))
        {
            var text = ExpressionWriter.WriteValue(new EditorValue(EditorValueKind.Text, name));
            var written = ExpressionPart().Replace(expression, part =>
                (part.Groups["plain"].Success && part.Value == name)
                || (part.Groups["bracketed"].Success && part.Groups["bracketed"].Value.Trim() == name)
                    ? text
                    : part.Value);

            // Nothing else may have changed.
            if (Parse(written) is not null && names.SetEquals(GetVariableNames(written)))
                return written;
        }

        throw new EditException($"'{name}' cannot be written as text here. Change the text yourself.", "text");
    }

    // Text, dates and numbers come first, so that no name is found inside them. A name before
    // "(" is a function.
    [GeneratedRegex("""
        '(?:\\.|[^'\\])*' | "(?:\\.|[^"\\])*" | \#[^#]*\# | \d[\w.]*
        | \[(?<bracketed>[^\]]*)\] | \{(?<bracketed>[^}]*)\}
        | (?<plain>[\p{L}_]\w*)(?!\w|\s*\()
        """, RegexOptions.IgnorePatternWhitespace | RegexOptions.Singleline)]
    private static partial Regex ExpressionPart();

    /// <summary>The variables an expression uses, or none if its syntax is invalid.</summary>
    internal static IEnumerable<string> GetVariableNames(string expression)
    {
        var parsed = new Expression(expression, ExpressionOptions.NoCache);
        if (parsed.HasErrors())
            return [];

        // NCalc has no null literal and reports null as a variable. It works as a value in
        // rules, because a build gives every unknown name the value null.
        return parsed.GetParameterNames().Where(name => name != "null");
    }

    private static bool IsExact(LogicalExpression original, Func<string> write)
    {
        try
        {
            return Parse(write()) is { } written && AreSame(original, written);
        }
        catch (EditException)
        {
            // For example a name with ']', which a file can have in braces: {a]b}.
            return false;
        }
    }

    // Compares no IDs of identifiers, because every parse makes new ones.
    private static bool AreSame(LogicalExpression first, LogicalExpression second) => (first, second) switch
    {
        (BinaryExpression a, BinaryExpression b) =>
            a.Type == b.Type && AreSame(a.LeftExpression, b.LeftExpression) && AreSame(a.RightExpression, b.RightExpression),
        (UnaryExpression a, UnaryExpression b) => a.Type == b.Type && AreSame(a.Expression, b.Expression),
        (Identifier a, Identifier b) => a.Name == b.Name,
        // Equals also compares the types, so 5 and 5.0 differ.
        (ValueExpression a, ValueExpression b) => Equals(a.Value, b.Value),
        _ => false,
    };

    private static ConditionItem? ReadItem(LogicalExpression expression, out string? reason)
    {
        switch (expression)
        {
            case BinaryExpression { Type: BinaryExpressionType.And or BinaryExpressionType.Or } binary:
                return ReadGroup(binary, out reason);

            case BinaryExpression binary when GetComparison(binary.Type) is { } comparison:
                return ReadRow(binary, comparison, out reason);

            case UnaryExpression { Type: UnaryExpressionType.Not } not:
                return ReadItem(not.Expression, out reason) switch
                {
                    null => null,
                    ConditionGroup { IsNegated: false } group => group with { IsNegated = true },
                    var item => new ConditionGroup(GroupMatch.All, true, [item]),
                };

            case Identifier { Name: not "null" } or ValueExpression:
                reason = "Rows cannot use a variable or a value on its own, without a comparison.";
                return null;

            default:
                reason = DescribeProblem(expression);
                return null;
        }
    }

    // "a && b && c" is nested to the left. "a && (b && c)" is not, and keeps its nested group.
    private static ConditionGroup? ReadGroup(BinaryExpression binary, out string? reason)
    {
        var parts = new Stack<LogicalExpression>();
        LogicalExpression rest = binary;
        while (rest is BinaryExpression next && next.Type == binary.Type)
        {
            parts.Push(next.RightExpression);
            rest = next.LeftExpression;
        }
        parts.Push(rest);

        reason = null;
        var items = new List<ConditionItem>();
        foreach (var part in parts)
        {
            if (ReadItem(part, out reason) is not { } item)
                return null;
            items.Add(item);
        }
        return new ConditionGroup(
            binary.Type == BinaryExpressionType.And ? GroupMatch.All : GroupMatch.Any, false, items);
    }

    private static ConditionRow? ReadRow(BinaryExpression binary, Comparison comparison, out string? reason)
    {
        if (binary.LeftExpression is not Identifier { Name: not "null" } variable)
        {
            reason = ReadValue(binary.LeftExpression) is not null
                ? "Rows cannot show a comparison that starts with a value. The variable must come first."
                : DescribeProblem(binary.LeftExpression);
            return null;
        }

        var operand = ReadOperand(binary.RightExpression);
        reason = operand is null ? DescribeProblem(binary.RightExpression) : null;
        return operand is null ? null : new ConditionRow(variable.Name, comparison, operand);
    }

    private static ChangeModel? ReadSimpleChange(string variable, LogicalExpression expression)
    {
        if (expression is BinaryExpression { LeftExpression: Identifier { Name: not "null" } source } binary)
        {
            return GetOperation(binary.Type) is { } operation
                && ReadOperand(binary.RightExpression) is { } second
                && second.Value is null or { Kind: EditorValueKind.Number }
                    ? new ChangeModel(variable, ChangeAction.Calculate)
                    {
                        Source = source.Name,
                        Operation = operation,
                        Operand = second,
                    }
                    : null;
        }

        return ReadOperand(expression) switch
        {
            { Value: { } value } => new ChangeModel(variable, ChangeAction.Set) { Value = value },
            { Variable: { } name } => new ChangeModel(variable, ChangeAction.Copy) { Source = name },
            _ => null,
        };
    }

    // The parser reports null as a variable.
    private static Operand? ReadOperand(LogicalExpression expression) => expression switch
    {
        Identifier { Name: "null" } => null,
        Identifier identifier => Operand.FromVariable(identifier.Name),
        _ => ReadValue(expression) is { } value ? new Operand(value, null) : null,
    };

    private static EditorValue? ReadValue(LogicalExpression expression) => expression switch
    {
        ValueExpression { Value: string text } => new EditorValue(EditorValueKind.Text, text),
        ValueExpression { Value: bool value } => new EditorValue(EditorValueKind.TrueFalse, value ? "true" : "false"),
        ValueExpression value => ReadNumber(value, ""),
        UnaryExpression { Type: UnaryExpressionType.Negate, Expression: ValueExpression value } => ReadNumber(value, "-"),
        _ => null,
    };

    private static EditorValue? ReadNumber(ValueExpression expression, string sign)
    {
        var number = expression.Value switch
        {
            int i => i.ToString(CultureInfo.InvariantCulture),
            long l => l.ToString(CultureInfo.InvariantCulture),
            double d when double.IsFinite(d) => WriteDouble(d),
            _ => null,
        };
        return number is null ? null : new EditorValue(EditorValueKind.Number, sign + number);

        // Without ".0", 5.0 would become the whole number 5.
        static string WriteDouble(double value)
        {
            var text = value.ToString("R", CultureInfo.InvariantCulture);
            return text.AsSpan().ContainsAny('.', 'E') ? text : text + ".0";
        }
    }

    private static string DescribeProblem(LogicalExpression expression) => expression switch
    {
        Identifier { Name: "null" } => "Rows cannot use null.",
        Function => "Rows cannot show a function.",
        UnaryExpression { Type: UnaryExpressionType.Not }
            or BinaryExpression { Type: BinaryExpressionType.And or BinaryExpressionType.Or } => ComparesResult,
        BinaryExpression binary when GetComparison(binary.Type) is not null => ComparesResult,
        BinaryExpression
        {
            Type: BinaryExpressionType.In or BinaryExpressionType.NotIn or BinaryExpressionType.Like
                or BinaryExpressionType.NotLike or BinaryExpressionType.Coalesce or BinaryExpressionType.Unknown,
        } => NotShown,
        BinaryExpression or UnaryExpression => "Rows cannot show a calculation.",
        _ => NotShown,
    };

    private static Comparison? GetComparison(BinaryExpressionType type) => type switch
    {
        BinaryExpressionType.Equal => Comparison.Equals,
        BinaryExpressionType.NotEqual => Comparison.DoesNotEqual,
        BinaryExpressionType.Lesser => Comparison.IsLessThan,
        BinaryExpressionType.LesserOrEqual => Comparison.IsAtMost,
        BinaryExpressionType.Greater => Comparison.IsGreaterThan,
        BinaryExpressionType.GreaterOrEqual => Comparison.IsAtLeast,
        _ => null,
    };

    private static Operation? GetOperation(BinaryExpressionType type) => type switch
    {
        BinaryExpressionType.Plus => Operation.Plus,
        BinaryExpressionType.Minus => Operation.Minus,
        BinaryExpressionType.Times => Operation.Times,
        BinaryExpressionType.Div => Operation.DividedBy,
        BinaryExpressionType.Modulo => Operation.Remainder,
        _ => null,
    };
}
