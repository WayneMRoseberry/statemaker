using System.Text.Json.Serialization;
using StateMaker.Viewer.Editing;

namespace StateMaker.Viewer;

/// <summary>A file the user picked or saved in the browser: its name and its text.</summary>
public sealed record LoadFileRequest(string? FileName, string? Content);

/// <summary>Sent with HTTP 400 when a request fails; the page shows <see cref="Error"/>. A refused
/// edit also has each error with the input it belongs to.</summary>
public sealed record ErrorResponse(
    string Error,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<EditError>? Errors = null);

/// <summary>The view to switch to: the name of a <see cref="ViewerView"/> value.</summary>
public sealed record SetViewRequest(string? View);

/// <summary>The display mode to switch to: the name of a <see cref="ViewMode"/> value.</summary>
public sealed record SetModeRequest(string? Mode);

/// <summary>A rule to add, change or check, with the variables introduced in its editor.
/// <see cref="Position"/> is null for a new rule.</summary>
public sealed record EditRuleRequest(int? Position, BuildRuleModel? Rule, IReadOnlyList<NewVariable>? NewVariables);

/// <summary>A rule of the build file, and where to move it.</summary>
public sealed record RulePositionRequest(int? Position, int? NewPosition);

/// <summary>A variable of the initial state. Each request uses only the parts it needs.</summary>
public sealed record EditVariableRequest(string? Name, string? NewName, EditorValue? Value);

/// <summary>A condition to turn into an expression.</summary>
public sealed record WriteExpressionRequest(ConditionModel? Condition);

/// <summary>Advanced text to turn into rows.</summary>
public sealed record ReadExpressionRequest(string? Text);

/// <summary>A condition as an expression, in plain words, and as the editor shows it.
/// <see cref="Reason"/> says why it cannot be shown as rows, or is null.</summary>
public sealed record ExpressionResponse(string Expression, string Description, ConditionModel Condition, string? Reason);

/// <summary>Body of the request that turns a variable of an expression into text.</summary>
public sealed record VariableAsTextRequest(string? Text, string? Name);

/// <summary>The expression with the variable written as text.</summary>
public sealed record VariableAsTextResponse(string Expression);

/// <summary>The result of a check without errors.</summary>
public sealed record CheckResponse(IReadOnlyList<EditError> Warnings);

/// <summary>The rules of the filter editor. They start from the loaded filter, or from an empty
/// one if <see cref="IsNew"/> is true. Only applying uses the rest: <see cref="Mode"/> is the display
/// mode to apply them with, and <see cref="Saved"/> is what was last saved from the editor, if
/// anything was.</summary>
public sealed record EditFilterRequest(
    bool IsNew, IReadOnlyList<FilterRuleModel>? Rules, string? Mode, LoadFileRequest? Saved = null);

/// <summary>Whether building keeps the filter.</summary>
public sealed record KeepFilterRequest(bool? Keep);
