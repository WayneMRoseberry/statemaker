using System.Text.Json.Serialization;

namespace StateMaker.Viewer.Editing;

[JsonConverter(typeof(JsonStringEnumConverter<EditorValueKind>))]
public enum EditorValueKind
{
    Text,
    Number,
    TrueFalse,
}

/// <summary>
/// A value as the user sees it: without quotes or escape characters. A number stays text, so
/// that <c>5</c> and <c>5.0</c> stay different. A true/false value is <c>true</c> or
/// <c>false</c>.
/// </summary>
public sealed record EditorValue(EditorValueKind Kind, string? Content);

/// <summary>What a variable is compared or calculated with: a typed value or another variable.
/// Exactly one of the two is set.</summary>
public sealed record Operand(EditorValue? Value, string? Variable)
{
    public static Operand FromValue(EditorValueKind kind, string content) => new(new EditorValue(kind, content), null);

    public static Operand FromVariable(string name) => new(null, name);
}
