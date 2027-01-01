using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Helpers;

public enum UserActionKind
{
    /// <summary>Starts the viewer, with or without a command-line file. The page is not open yet.</summary>
    Start,
    Open,
    Refresh,
    LoadMachine,
    LoadBuildFile,
    Build,
    ShowRules,
    ShowMachine,
    LoadFilter,
    SetMode,
    ClearFilter,
    Fit,
    /// <summary>Anything that changes neither what is loaded nor how it is shown, such as zooming or saving.</summary>
    Other,
}

/// <summary>What a user did, with the input that was used.</summary>
public sealed record UserAction(UserActionKind Kind)
{
    public MachineFile? Machine { get; private init; }
    public BuildFileData? BuildFile { get; private init; }
    public FilterFileData? Filter { get; private init; }
    public ViewMode Mode { get; private init; }

    public static UserAction Open { get; } = new(UserActionKind.Open);
    public static UserAction Refresh { get; } = new(UserActionKind.Refresh);
    public static UserAction Build { get; } = new(UserActionKind.Build);
    public static UserAction ShowRules { get; } = new(UserActionKind.ShowRules);
    public static UserAction ShowMachine { get; } = new(UserActionKind.ShowMachine);
    public static UserAction ClearFilter { get; } = new(UserActionKind.ClearFilter);
    public static UserAction Fit { get; } = new(UserActionKind.Fit);
    public static UserAction Other { get; } = new(UserActionKind.Other);

    public static UserAction Start(MachineFile? file) => new(UserActionKind.Start) { Machine = file };
    public static UserAction LoadMachine(MachineFile file) => new(UserActionKind.LoadMachine) { Machine = file };
    public static UserAction LoadBuildFile(BuildFileData file) => new(UserActionKind.LoadBuildFile) { BuildFile = file };
    public static UserAction LoadFilter(FilterFileData file) => new(UserActionKind.LoadFilter) { Filter = file };
    public static UserAction SetMode(ViewMode mode) => new(UserActionKind.SetMode) { Mode = mode };
}

/// <summary>
/// Does something before and after a step. It must run <paramref name="step"/> once.
/// </summary>
public delegate Task StepWatcher(string purpose, UserAction action, Func<Task> step);

/// <summary>
/// Logs and runs the steps that a user does with the viewer. Every helper does its tasks through
/// this, so that a test class can watch all of them in one place.
/// </summary>
public sealed class UserSteps
{
    private readonly StepLog _log;
    private readonly StepWatcher _watcher;
    private string? _place;

    public UserSteps(StepLog log, StepWatcher watcher)
    {
        _log = log;
        _watcher = watcher;
    }

    public Task DoAsync(string purpose, UserAction action, Func<Task> body)
    {
        var text = _place is null ? purpose : $"{_place}: {purpose}";
        return _watcher(text, action, () => _log.StepAsync(text, body));
    }

    /// <summary>
    /// Runs an action at a place in a flowchart, such as "C3/A6". The place is put before the
    /// purpose of every step in it, in the log and in the findings.
    /// </summary>
    public async Task AtAsync(string place, Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _place = place;
        try
        {
            await action();
        }
        finally
        {
            _place = null;
        }
    }
}
