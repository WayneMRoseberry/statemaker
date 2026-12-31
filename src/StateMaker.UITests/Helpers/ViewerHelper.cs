using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;

namespace StateMaker.UITests.Helpers;

/// <summary>
/// The things a user does with the viewer, each logged as a step and carried out through page
/// objects. Contains no assertions and no element IDs or locators.
/// </summary>
public sealed class ViewerHelper
{
    private readonly ViewerPage _page;
    private readonly StepLog _log;

    public ViewerHelper(ViewerPage page, StepLog log)
    {
        _page = page;
        _log = log;
    }

    public Task OpenAsync() =>
        _log.StepAsync("Open the viewer", () => _page.GotoAsync());

    public Task LoadMachineAsync(MachineFile machine)
    {
        ArgumentNullException.ThrowIfNull(machine);

        return _log.StepAsync($"Load the machine file {machine.FileName}", async () =>
        {
            await _log.DetailAsync($"The file has {machine.StateCount} states and {machine.TransitionCount} transitions");
            await _page.ChooseModelFileAsync(machine.FullPath);
        });
    }
}
