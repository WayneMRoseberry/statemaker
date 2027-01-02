using System.Text.Json.Serialization;

namespace StateMaker.Viewer.Editing;

[JsonConverter(typeof(JsonStringEnumConverter<ChangeAction>))]
public enum ChangeAction
{
    Set,
    Copy,
    Calculate,
    Advanced,
}

[JsonConverter(typeof(JsonStringEnumConverter<Operation>))]
public enum Operation
{
    Plus,
    Minus,
    Times,
    DividedBy,
    Remainder,
}

/// <summary>
/// One change that a build rule makes to <see cref="Variable"/>. <see cref="Action"/> decides
/// which of the other properties are used; the rest are ignored.
/// </summary>
public sealed record ChangeModel(string? Variable, ChangeAction Action)
{
    /// <summary>The new value, for <see cref="ChangeAction.Set"/>.</summary>
    public EditorValue? Value { get; init; }

    /// <summary>The variable to copy, or the first part of a calculation.</summary>
    public string? Source { get; init; }

    /// <summary>For <see cref="ChangeAction.Calculate"/>.</summary>
    public Operation Operation { get; init; }

    /// <summary>The second part of a calculation: a number or a variable.</summary>
    public Operand? Operand { get; init; }

    /// <summary>The expression, for <see cref="ChangeAction.Advanced"/>.</summary>
    public string? AdvancedText { get; init; }
}
