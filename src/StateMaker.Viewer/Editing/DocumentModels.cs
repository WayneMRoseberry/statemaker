namespace StateMaker.Viewer.Editing;

/// <summary>
/// A variable of the initial state, or an attribute of a filter rule. A value that is not text,
/// a number or true/false, such as null or a list, is read-only: then <see cref="Value"/> is
/// null and <see cref="OtherJson"/> has the value as JSON.
/// </summary>
public sealed record NamedValue(string? Name, EditorValue? Value, string? OtherJson = null);

/// <summary>A rule of a build file, as the rule editor shows it.</summary>
public sealed record BuildRuleModel(string? Name, ConditionModel? Condition, IReadOnlyList<ChangeModel>? Changes);

/// <summary>A variable introduced while editing a rule. Without a <see cref="Value"/> it has no
/// starting value, and exists only after a rule sets it.</summary>
public sealed record NewVariable(string? Name, EditorValue? Value);

/// <summary>A variable that rules can use. <see cref="Kind"/> is null if it is not known.</summary>
public sealed record KnownVariable(string Name, EditorValueKind? Kind, bool HasStartingValue);

/// <summary>The settings in a build file, as text. A setting that is null or empty is not in
/// the file.</summary>
public sealed record ConfigurationModel(string? MaxStates, string? MaxDepth, string? ExplorationStrategy);

/// <summary>A rule of a filter, as the filter editor shows it. <see cref="OriginalPosition"/>
/// is its position in the document being edited, or null if it is new.</summary>
public sealed record FilterRuleModel(
    int? OriginalPosition, ConditionModel? Condition, IReadOnlyList<NamedValue>? Attributes);

/// <summary>
/// A variable that a filter can use. <see cref="Label"/> is the name to show.
/// <see cref="IsInMachine"/> is false if no state of the machine has a value for it, for example
/// because the build file was edited after the build.
/// </summary>
public sealed record FilterVariable(
    string Name, string Label, EditorValueKind? Kind, bool IsInMachine, bool IsInEveryState);
