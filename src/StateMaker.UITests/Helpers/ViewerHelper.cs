using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;

namespace StateMaker.UITests.Helpers;

/// <summary>
/// The things a user does with the viewer, each logged as a step and carried out through page
/// objects. Contains no assertions and no element IDs or locators. Each one ends when the page
/// has finished, whether the viewer did what was asked or refused it.
/// </summary>
public sealed class ViewerHelper
{
    private readonly ViewerPage _page;
    private readonly GraphArea _graph;
    private readonly StepLog _log;

    public ViewerHelper(ViewerPage page, GraphArea graph, StepLog log)
    {
        _page = page;
        _graph = graph;
        _log = log;
    }

    public Task OpenAsync() => DoAsync("Open the viewer", _page.GotoAsync);

    public Task RefreshAsync() => DoAsync("Refresh the page", _page.RefreshAsync);

    public Task LoadMachineAsync(MachineFile machine)
    {
        ArgumentNullException.ThrowIfNull(machine);

        return DoAsync($"Load the machine file {machine.FileName}", async () =>
        {
            await _log.DetailAsync(machine.IsValid
                ? $"The file has {machine.StateCount} states and {machine.TransitionCount} transitions"
                : "The file is not a valid machine");
            await _page.ChooseModelFileAsync(machine.FullPath);
        });
    }

    public Task LoadBuildFileAsync(BuildFileData file)
    {
        ArgumentNullException.ThrowIfNull(file);

        return DoAsync($"Load the build file {file.FileName}", async () =>
        {
            await _log.DetailAsync(file.Content is null
                ? "The file is not a valid build file"
                : $"The file has {file.Content.Rules.Count} rules");
            await _page.ChooseBuildFileAsync(file.FullPath);
        });
    }

    public Task BuildAsync() => DoAsync("Build the machine", _page.ClickBuildAsync);

    public Task ShowRulesAsync() => DoAsync("Switch to the rules", _page.ClickRulesViewAsync);

    public Task ShowMachineAsync() => DoAsync("Switch to the machine", _page.ClickMachineViewAsync);

    private Task DoAsync(string purpose, Func<Task> action) =>
        _log.StepAsync(purpose, async () =>
        {
            await action();
            await _graph.WaitUntilIdleAsync();
        });
}
