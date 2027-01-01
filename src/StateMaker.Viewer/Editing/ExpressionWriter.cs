using System.Globalization;
using System.Text.RegularExpressions;
using NCalc;

namespace StateMaker.Viewer.Editing;

/// <summary>
/// Turns conditions, changes, values and variable names into expressions. Throws
/// <see cref="EditException"/> if something is missing or cannot be written.
/// </summary>
public static partial class ExpressionWriter
{
    // Words that mean something in an expression, at least in some places.
    private static readonly HashSet<string> ReservedWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "and", "or", "not", "in", "like", "is", "if", "null",
    };

    /// <summary>Writes a condition. Advanced text is returned as typed if its syntax is valid.</summary>
    public static string WriteCondition(ConditionModel condition)
    {
        ArgumentNullException.ThrowIfNull(condition);

        return condition switch
        {
            { Group: { } group, AdvancedText: null } => WriteOuterGroup(group),
            { Group: null, AdvancedText: { } text } => WriteAdvancedText(text),
            _ => throw new EditException("The condition must have either rows or advanced text."),
        };
    }

    /// <summary>Writes the expression for the new value of the changed variable.</summary>
    public static string WriteChange(ChangeModel change)
    {
        ArgumentNullException.ThrowIfNull(change);

        // The name is a property name in the file and not part of the expression, so it does
        // not have to be a name that an expression can use.
        if (string.IsNullOrWhiteSpace(change.Variable))
            throw new EditException("Choose the variable to change.", "variable");

        return change.Action switch
        {
            ChangeAction.Set => WriteValue(
                change.Value ?? throw new EditException("Enter a value.", "value"), "value"),
            ChangeAction.Copy => WriteName(change.Source, "source"),
            ChangeAction.Calculate => WriteCalculation(change),
            ChangeAction.Advanced => WriteAdvancedText(change.AdvancedText),
            _ => throw new EditException("Choose what the change does.", "action"),
        };
    }

    /// <summary>Writes a value. <paramref name="input"/> names the input in a refusal.</summary>
    public static string WriteValue(EditorValue value, string? input = null)
    {
        ArgumentNullException.ThrowIfNull(value);

        return value switch
        {
            { Kind: EditorValueKind.Text, Content: { } text } => WriteText(text),
            { Kind: EditorValueKind.Number } => CheckNumber(value.Content, input),
            { Kind: EditorValueKind.TrueFalse, Content: "true" or "false" } => value.Content,
            { Kind: EditorValueKind.TrueFalse } => throw new EditException("Choose true or false.", input),
            _ => throw new EditException("Enter a value.", input),
        };
    }

    /// <summary>Writes a variable name, in brackets if it needs them.</summary>
    public static string WriteName(string? name, string? input = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new EditException("Choose a variable.", input);

        if (PlainName().IsMatch(name) && !ReservedWords.Contains(name) && !StartsLikeTrueOrFalse(name))
            return name;

        // The parser drops spaces at the end of a name, and has no way to escape ']'.
        var written = $"[{name}]";
        if (ExpressionReader.Parse(written) is not Identifier identifier || identifier.Name != name)
        {
            throw new EditException(
                $"The variable name '{name}' cannot be used here, because it contains ']' or ends with a space.", input);
        }
        return written;
    }

    /// <summary>
    /// Checks a number that the user typed, and returns it without spaces around it. Accepts
    /// the numbers that JSON and expressions both accept, whatever the computer's language.
    /// </summary>
    public static string CheckNumber(string? text, string? input = null)
    {
        var number = text?.Trim();
        if (string.IsNullOrEmpty(number))
            throw new EditException("Enter a number, such as 5 or -1.5.", input);

        if (!NumberFormat().IsMatch(number))
        {
            throw new EditException(
                number.Contains(',', StringComparison.Ordinal)
                    ? $"'{number}' has a comma. Use a decimal point, as in 1.5, and nothing between thousands."
                    : $"'{number}' is not a number. Enter a number such as 5 or -1.5.",
                input);
        }

        // An expression turns a larger whole number into an inexact decimal one.
        var isWhole = number.All(c => char.IsAsciiDigit(c) || c == '-');
        var fits = isWhole
            ? long.TryParse(number.TrimStart('-'), NumberStyles.None, CultureInfo.InvariantCulture, out _)
            : double.IsFinite(double.Parse(number, NumberStyles.Float, CultureInfo.InvariantCulture));
        if (!fits)
            throw new EditException($"{number} is too large. Enter a smaller number.", input);

        return number;
    }

    private static string WriteOuterGroup(ConditionGroup group)
    {
        if (group is { Items: [], IsNegated: true })
        {
            throw new EditException(
                "\"Not\" needs at least one condition. Add a condition, or turn \"not\" off.", "group");
        }

        return group.Items is [] ? "true" : WriteGroup(group, "group");
    }

    // Without the brackets around the group, except for the ones that "not" needs.
    private static string WriteGroup(ConditionGroup group, string input)
    {
        if (group.Items is null or [])
            throw new EditException("This group is empty. Add a condition to it, or delete the group.", input);

        var separator = group.Match switch
        {
            GroupMatch.All => " && ",
            GroupMatch.Any => " || ",
            _ => throw new EditException("Choose \"all\" or \"any\".", $"{input}.match"),
        };
        var written = string.Join(separator,
            EditException.RunAll(group.Items, (item, i) => WriteItem(item, $"{input}.items[{i}]")));
        return group.IsNegated ? $"!({written})" : written;
    }

    private static string WriteItem(ConditionItem item, string input) => item switch
    {
        ConditionRow row => WriteRow(row, input),
        ConditionGroup { IsNegated: true } group => WriteGroup(group, input),
        ConditionGroup group => $"({WriteGroup(group, input)})",
        _ => throw new EditException("This condition is empty. Fill it in, or delete it.", input),
    };

    private static string WriteRow(ConditionRow row, string input)
    {
        Func<string>[] parts =
        [
            () => WriteName(row.Variable, $"{input}.variable"),
            () => WriteComparison(row.Comparison, $"{input}.comparison"),
            () => WriteOperand(row.Value, $"{input}.value"),
        ];
        return string.Join(" ", EditException.RunAll(parts, (part, _) => part()));
    }

    private static string WriteComparison(Comparison comparison, string input) => comparison switch
    {
        Comparison.Equals => "==",
        Comparison.DoesNotEqual => "!=",
        Comparison.IsLessThan => "<",
        Comparison.IsAtMost => "<=",
        Comparison.IsGreaterThan => ">",
        Comparison.IsAtLeast => ">=",
        _ => throw new EditException("Choose a comparison.", input),
    };

    private static string WriteCalculation(ChangeModel change)
    {
        var source = WriteName(change.Source, "source");
        var operation = change.Operation switch
        {
            Operation.Plus => "+",
            Operation.Minus => "-",
            Operation.Times => "*",
            Operation.DividedBy => "/",
            Operation.Remainder => "%",
            _ => throw new EditException("Choose an operation.", "operation"),
        };

        // '1' + '2' gives the number 3, so text is not offered here.
        if (change.Operand?.Value is { Kind: not EditorValueKind.Number })
            throw new EditException("A calculation needs a number or a variable.", "operand");

        return $"{source} {operation} {WriteOperand(change.Operand, "operand")}";
    }

    private static string WriteOperand(Operand? operand, string input) => operand switch
    {
        { Value: { } value, Variable: null } => WriteValue(value, input),
        { Value: null, Variable: { } variable } => WriteName(variable, input),
        _ => throw new EditException("Enter a value or choose a variable.", input),
    };

    private static string WriteAdvancedText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new EditException("Enter an expression.", "advancedText");
        if (ExpressionReader.Parse(text) is null)
            throw new EditException("This is not a valid expression. Check its spelling and brackets.", "advancedText");
        return text;
    }

    // The backslash must come first, or it would escape the ones added after it. A line break
    // inside quotes is a syntax error.
    private static string WriteText(string text) =>
        "'" + text
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("'", "\\'", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal) + "'";

    // The parser reads the start of a name such as true1 as the value true.
    private static bool StartsLikeTrueOrFalse(string name) =>
        name.StartsWith("true", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("false", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_]*\z")]
    private static partial Regex PlainName();

    [GeneratedRegex(@"\A-?(0|[1-9][0-9]*)(\.[0-9]+)?([eE][+-]?[0-9]+)?\z")]
    private static partial Regex NumberFormat();
}
