using StateMaker.Viewer.Editing;

namespace StateMaker.Viewer;

/// <summary>The graph sent to the browser. <see cref="Error"/> is the problem that kept the
/// command-line model from loading, or null. <see cref="View"/> is the name of the
/// <see cref="ViewerView"/> to show, and <see cref="BuildFile"/> is null when no build file is
/// loaded. <see cref="BuildNotice"/> says which limits cut the built machine short, or is
/// null. <see cref="IsOutOfDate"/> is true when the build file was edited after the machine was
/// built from it. <see cref="FilterNotAppliedReason"/> is set when the filter was kept after a
/// build but does not work on the new machine: then the whole machine shows, and the counts have no
/// meaning. <see cref="KeepFilter"/> is the setting that keeps it. A file has unsaved changes
/// if it differs from what was loaded, created or last saved.</summary>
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
    string? BuildNotice = null,
    bool IsOutOfDate = false,
    string? FilterNotAppliedReason = null,
    IReadOnlyList<FilterVariable>? FilterVariables = null,
    bool KeepFilter = false,
    bool HasUnsavedBuildChanges = false,
    bool HasUnsavedFilterChanges = false)
{
    public static GraphDto Empty { get; } = new(
        null, Array.Empty<StateDto>(), Array.Empty<TransitionDto>(), 0, 0, 0, 0, 0);
}

/// <summary>The loaded build file: its initial state, its rules in file order, and the
/// configuration a build uses. <see cref="Editing"/> has the same content as the editors need it.</summary>
public sealed record BuildFileDto(
    string FileName,
    IReadOnlyDictionary<string, object?> InitialState,
    IReadOnlyList<BuildRuleDto> Rules,
    LimitDto MaxStates,
    LimitDto MaxDepth,
    StrategyDto ExplorationStrategy,
    BuildFileEditingDto? Editing = null);

/// <summary>A build file as the editors show it. The settings have only what the file sets.</summary>
public sealed record BuildFileEditingDto(
    IReadOnlyList<NamedValue> InitialState,
    IReadOnlyList<KnownVariable> KnownVariables,
    ConfigurationModel Configuration);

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
    IReadOnlyList<TransformationDto> Transformations,
    BuildRuleEditingDto? Editing = null);

/// <summary>A rule as the editors show it, and in plain words. <see cref="AdvancedTextReason"/> says
/// why the condition cannot be shown as rows, or is null. <see cref="NameWarning"/> is set when
/// another rule has the same name.</summary>
public sealed record BuildRuleEditingDto(
    BuildRuleModel Rule,
    string? AdvancedTextReason,
    string ConditionText,
    IReadOnlyList<string> ChangeTexts,
    string? NameWarning);

/// <summary>A variable a rule changes and the expression for its new value.</summary>
public sealed record TransformationDto(string Variable, string Expression);

/// <summary>A rule of the loaded filter. <see cref="MatchCount"/> is the number of states in
/// the model that match this rule on its own.</summary>
public sealed record FilterRuleDto(
    string Condition,
    IReadOnlyDictionary<string, object?> Attributes,
    int MatchCount,
    FilterRuleEditingDto? Editing = null);

/// <summary>A filter rule as the editor shows it, with its condition in plain words.
/// <see cref="AdvancedTextReason"/> says why the condition cannot be shown as rows, or is null.</summary>
public sealed record FilterRuleEditingDto(FilterRuleModel Rule, string? AdvancedTextReason, string ConditionText);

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
