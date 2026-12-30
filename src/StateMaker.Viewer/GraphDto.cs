namespace StateMaker.Viewer;

/// <summary>The graph sent to the browser. <see cref="Error"/> is the problem that kept the
/// command-line model from loading, or null.</summary>
public sealed record GraphDto(
    string? ModelFileName,
    IReadOnlyList<StateDto> States,
    IReadOnlyList<TransitionDto> Transitions,
    int VisibleStateCount,
    int TotalStateCount,
    int VisibleTransitionCount,
    int TotalTransitionCount,
    int MatchedCount,
    string? Error = null)
{
    public static GraphDto Empty { get; } = new(
        null, Array.Empty<StateDto>(), Array.Empty<TransitionDto>(), 0, 0, 0, 0, 0);
}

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
