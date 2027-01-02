using System.Globalization;
using System.Text.Json;
using NCalc;
using StateMaker.Viewer.Editing;

namespace StateMaker.Tests.Editing;

/// <summary>Short ways to make models, and a check of parsed expressions that does not use the
/// product's own comparison.</summary>
internal static class EditingTestHelpers
{
    public static Operand Text(string content) => Operand.FromValue(EditorValueKind.Text, content);
    public static Operand Number(string content) => Operand.FromValue(EditorValueKind.Number, content);
    public static Operand TrueFalse(string content) => Operand.FromValue(EditorValueKind.TrueFalse, content);
    public static Operand Var(string name) => Operand.FromVariable(name);

    public static ConditionRow Row(string? variable, Comparison comparison, Operand? value) =>
        new(variable, comparison, value);

    /// <summary>A row "name equals 1".</summary>
    public static ConditionRow Is1(string variable) => Row(variable, Comparison.Equals, Number("1"));

    public static ConditionGroup All(params ConditionItem[] items) => new(GroupMatch.All, false, items);
    public static ConditionGroup Any(params ConditionItem[] items) => new(GroupMatch.Any, false, items);
    public static ConditionGroup Not(ConditionGroup group) => group with { IsNegated = true };
    public static ConditionModel Model(ConditionGroup group) => ConditionModel.FromGroup(group);

    public static ChangeModel Set(string variable, EditorValueKind kind, string content) =>
        new(variable, ChangeAction.Set) { Value = new EditorValue(kind, content) };

    public static ChangeModel Copy(string variable, string source) =>
        new(variable, ChangeAction.Copy) { Source = source };

    public static ChangeModel Calculate(string variable, string source, Operation operation, Operand operand) =>
        new(variable, ChangeAction.Calculate) { Source = source, Operation = operation, Operand = operand };

    public static ChangeModel Advanced(string variable, string text) =>
        new(variable, ChangeAction.Advanced) { AdvancedText = text };

    // Records with lists do not compare by content, but their JSON does.
    public static void AssertSame<T>(T expected, T actual) =>
        Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(actual));

    /// <summary>The parsed structure as text, with the type of every value.</summary>
    public static string ParsedStructure(string expression)
    {
        var parsed = Parse(expression);
        return parsed is null ? throw new ArgumentException($"Invalid syntax: {expression}") : Render(parsed);
    }

    public static LogicalExpression? Parse(string expression)
    {
        var parsed = new Expression(expression, ExpressionOptions.NoCache);
        return parsed.HasErrors() ? null : parsed.LogicalExpression;
    }

    private static string Render(LogicalExpression expression) => expression switch
    {
        BinaryExpression b => $"({Render(b.LeftExpression)} {b.Type} {Render(b.RightExpression)})",
        UnaryExpression u => $"{u.Type}({Render(u.Expression)})",
        Identifier i => $"[{i.Name}]",
        ValueExpression v => string.Create(CultureInfo.InvariantCulture, $"{v.Value!.GetType().Name}<{v.Value}>"),
        _ => $"{expression.GetType().Name}:{expression}",
    };

    /// <summary>Runs an action with a culture that writes 1.5 as 1,5.</summary>
    public static void WithDecimalComma(Action action)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            action();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
