namespace StateMaker.Viewer;

/// <summary>The graph sent to the browser. <see cref="Error"/> is the problem that kept the
/// command-line model from loading, or null. <see cref="View"/> is the name of the
/// <see cref="ViewerView"/> to show, and <see cref="BuildFile"/> is null when no build file is
/// loaded. <see cref="BuildNotice"/> says which limits cut the built machine short, or is
/// null.</summary>
public sealed record GraphDto(
    string? ModelFileName,
    IReadOnlyList<StateDto> States,
    IReadOnlyList<TransitionDto> Transitions,
    int VisibleStateCount,
    int TotalStateCount,
    int VisibleTransitionCount,
    int TotalTransitionCount,
    int MatchedCount,
    string? FilterFileName = null,
    string Mode = nameof(ViewMode.ShowAll),
    IReadOnlyList<FilterRuleDto>? FilterRules = null,
    string? Error = null,
    string View = nameof(ViewerView.Machine),
    BuildFileDto? BuildFile = null,
    string? BuildNotice = null)
{
    public static GraphDto Empty { get; } = new(
        null, Array.Empty<StateDto>(), Array.Empty<TransitionDto>(), 0, 0, 0, 0, 0);
}

/// <summary>The loaded build file: its initial state, its rules in file order, and the
/// configuration a build uses.</summary>
public sealed record BuildFileDto(
    string FileName,
    IReadOnlyDictionary<string, object?> InitialState,
    IReadOnlyList<BuildRuleDto> Rules,
    LimitDto MaxStates,
    LimitDto MaxDepth,
    StrategyDto ExplorationStrategy);

/// <summary>A build limit. <see cref="IsDefault"/> is true when the file does not set it, and
/// <see cref="IsCapped"/> when the file asks for more than the viewer allows.</summary>
public sealed record LimitDto(int Value, bool IsDefault, bool IsCapped = false);

/// <summary>The exploration strategy, as spelled in build files. <see cref="IsDefault"/> is true
/// when the file does not set it.</summary>
public sealed record StrategyDto(string Value, bool IsDefault);

/// <summary>A rule of the build file. <see cref="Id"/> comes from its position, because two
/// rules can have the same name.</summary>
public sealed record BuildRuleDto(
    string Id,
    string Name,
    string Condition,
    IReadOnlyList<TransformationDto> Transformations);

/// <summary>A variable a rule changes and the expression for its new value.</summary>
public sealed record TransformationDto(string Variable, string Expression);

/// <summary>A rule of the loaded filter. <see cref="MatchCount"/> is the number of states in
/// the model that match this rule on its own.</summary>
public sealed record FilterRuleDto(
    string Condition,
    IReadOnlyDictionary<string, object?> Attributes,
    int MatchCount);

/// <summary>A state as sent to the browser.</summary>
public sealed record StateDto(
    string Id,
    IReadOnlyDictionary<string, object?> Variables,
    IReadOnlyDictionary<string, object?> Attributes,
    bool IsStart,
    bool IsMatch);

/// <summary>A transition as sent to the browser. <see cref="Id"/> is unique per transition,
/// so several transitions between the same two states are kept apart.</summary>
public sealed record TransitionDto(
    string Id,
    string Source,
    string Target,
    string RuleName);
