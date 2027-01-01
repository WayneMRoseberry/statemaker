using System.Text.Json.Serialization;

namespace StateMaker.Viewer.Editing;

[JsonConverter(typeof(JsonStringEnumConverter<Comparison>))]
public enum Comparison
{
    Equals,
    DoesNotEqual,
    IsLessThan,
    IsAtMost,
    IsGreaterThan,
    IsAtLeast,
}

/// <summary>Whether all or any of a group's items must be true.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<GroupMatch>))]
public enum GroupMatch
{
    All,
    Any,
}

/// <summary>A condition in the editor: rows and groups, or an expression that the user typed.
/// Exactly one of the two is set.</summary>
public sealed record ConditionModel(ConditionGroup? Group, string? AdvancedText)
{
    public static ConditionModel FromGroup(ConditionGroup group) => new(group, null);

    public static ConditionModel FromAdvancedText(string text) => new(null, text);
}

/// <summary>An item of a group: a row or another group.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(ConditionRow), "row")]
[JsonDerivedType(typeof(ConditionGroup), "group")]
public abstract record ConditionItem;

/// <summary>One comparison, such as "step is less than 5".</summary>
public sealed record ConditionRow(string? Variable, Comparison Comparison, Operand? Value) : ConditionItem;

/// <summary>Rows and groups joined by "all" or "any". <see cref="IsNegated"/> reverses the
/// result. Only the outer group may have no items, which means "Always".</summary>
public sealed record ConditionGroup(GroupMatch Match, bool IsNegated, IReadOnlyList<ConditionItem>? Items)
    : ConditionItem;
