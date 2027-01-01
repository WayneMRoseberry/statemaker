using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;

namespace StateMaker.UITests.Helpers;

/// <summary>
/// What a user does with filters. The first tasks start and end with the dialog closed. The
/// others are the parts of such a task, for tests that mix them.
/// </summary>
public sealed class FilterHelper
{
    private readonly FilterDialog _dialog;
    private readonly GraphArea _graph;
    private readonly StepLog _log;
    private readonly UserSteps _steps;

    public FilterHelper(FilterDialog dialog, GraphArea graph, StepLog log, UserSteps steps)
    {
        _dialog = dialog;
        _graph = graph;
        _log = log;
        _steps = steps;
    }

    /// <summary>
    /// Loads a filter, and closes the dialog without choosing a display mode. When the viewer
    /// refuses the file, its message stays on the page.
    /// </summary>
    public Task LoadFilterAsync(FilterFileData filter)
    {
        ArgumentNullException.ThrowIfNull(filter);

        return _steps.DoAsync($"Load the filter file {filter.FileName}", UserAction.LoadFilter(filter), async () =>
        {
            await _dialog.OpenAsync();
            await _dialog.ChooseFileAsync(filter.FullPath);
            await _graph.WaitUntilIdleAsync();
            await _dialog.ClickCancelAsync();
        });
    }

    /// <summary>Changes what the filter does. A filter must be loaded.</summary>
    public Task SetModeAsync(ViewMode mode) =>
        _steps.DoAsync($"Change the display mode to {mode}", UserAction.SetMode(mode), async () =>
        {
            await _dialog.OpenAsync();
            await _dialog.SelectModeAsync(mode);
            await _dialog.ClickApplyAsync();
            await _graph.WaitUntilIdleAsync();
        });

    /// <summary>Removes the filter. A filter must be loaded.</summary>
    public Task ClearAsync() =>
        _steps.DoAsync("Remove the filter", UserAction.ClearFilter, async () =>
        {
            await _dialog.OpenAsync();
            await _dialog.ClickClearAsync();
            await _graph.WaitUntilIdleAsync();
            await _dialog.ClickCancelAsync();
        });

    public Task OpenAsync() => DoAsync("Open the Filter screen", UserAction.Other, _dialog.OpenAsync);

    /// <summary>Picks a file in the open dialog. The filter is used at once.</summary>
    public Task ChooseFileInDialogAsync(FilterFileData filter, MachineContent machine)
    {
        ArgumentNullException.ThrowIfNull(filter);

        return DoAsync($"Choose the filter file {filter.FileName}", UserAction.LoadFilter(filter), async () =>
        {
            await _log.DetailAsync(filter.FindMatches(machine) is { } matches
                ? $"Expected to be accepted, and to match {matches.Count} of {machine.States.Count} states"
                : "Expected to be refused");
            await _dialog.ChooseFileAsync(filter.FullPath);
        });
    }

    /// <summary>Removes the filter at once. The dialog stays open.</summary>
    public Task ClearInDialogAsync() => DoAsync("Remove the filter", UserAction.ClearFilter, _dialog.ClickClearAsync);

    /// <summary>Selects a display mode in the open dialog. It is not used before Apply.</summary>
    public Task SelectInDialogAsync(ViewMode mode) =>
        DoAsync($"Select the display mode {mode}", UserAction.Other, () => _dialog.SelectModeAsync(mode));

    /// <summary>Uses the mode that is selected in the dialog, and closes it.</summary>
    public Task ApplyAsync(ViewMode selected) =>
        DoAsync($"Apply the display mode {selected}", UserAction.SetMode(selected), _dialog.ClickApplyAsync);

    public Task CancelAsync() => DoAsync("Close the Filter screen without applying", UserAction.Other, _dialog.ClickCancelAsync);

    private Task DoAsync(string purpose, UserAction action, Func<Task> body) =>
        _steps.DoAsync(purpose, action, async () =>
        {
            await body();
            await _graph.WaitUntilIdleAsync();
        });
}
