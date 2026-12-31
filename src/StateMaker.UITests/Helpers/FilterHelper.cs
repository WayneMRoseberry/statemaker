using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;

namespace StateMaker.UITests.Helpers;

/// <summary>What a user does with filters. Each task starts and ends with the dialog closed.</summary>
public sealed class FilterHelper
{
    private readonly FilterDialog _dialog;
    private readonly GraphArea _graph;
    private readonly StepLog _log;

    public FilterHelper(FilterDialog dialog, GraphArea graph, StepLog log)
    {
        _dialog = dialog;
        _graph = graph;
        _log = log;
    }

    /// <summary>
    /// Loads a filter, and closes the dialog without choosing a display mode. When the viewer
    /// refuses the file, its message stays on the page.
    /// </summary>
    public Task LoadFilterAsync(FilterFileData filter)
    {
        ArgumentNullException.ThrowIfNull(filter);

        return _log.StepAsync($"Load the filter file {filter.FileName}", async () =>
        {
            await _dialog.OpenAsync();
            await _dialog.ChooseFileAsync(filter.FullPath);
            await _graph.WaitUntilIdleAsync();
            await _dialog.ClickCancelAsync();
        });
    }

    /// <summary>Changes what the filter does. A filter must be loaded.</summary>
    public Task SetModeAsync(ViewMode mode) =>
        _log.StepAsync($"Change the display mode to {mode}", async () =>
        {
            await _dialog.OpenAsync();
            await _dialog.SelectModeAsync(mode);
            await _dialog.ClickApplyAsync();
            await _graph.WaitUntilIdleAsync();
        });

    /// <summary>Removes the filter. A filter must be loaded.</summary>
    public Task ClearAsync() =>
        _log.StepAsync("Remove the filter", async () =>
        {
            await _dialog.OpenAsync();
            await _dialog.ClickClearAsync();
            await _graph.WaitUntilIdleAsync();
            await _dialog.ClickCancelAsync();
        });
}
