using Microsoft.Playwright;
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
    private readonly UserSteps _steps;
    private IFileChooser? _picker;

    public ViewerHelper(ViewerPage page, GraphArea graph, StepLog log, UserSteps steps)
    {
        _page = page;
        _graph = graph;
        _log = log;
        _steps = steps;
    }

    public Task OpenAsync() => DoAsync("Open the viewer", UserAction.Open, _page.GotoAsync);

    public Task RefreshAsync() => DoAsync("Refresh the page", UserAction.Refresh, _page.RefreshAsync);

    public Task LoadMachineAsync(MachineFile machine)
    {
        ArgumentNullException.ThrowIfNull(machine);

        return DoAsync($"Load the machine file {machine.FileName}", UserAction.LoadMachine(machine), async () =>
        {
            await DescribeAsync(machine);
            await _page.ChooseModelFileAsync(machine.FullPath);
        });
    }

    public Task LoadBuildFileAsync(BuildFileData file)
    {
        ArgumentNullException.ThrowIfNull(file);

        return DoAsync($"Load the build file {file.FileName}", UserAction.LoadBuildFile(file), async () =>
        {
            await DescribeAsync(file);
            await _page.ChooseBuildFileAsync(file.FullPath);
        });
    }

    public Task OpenMachinePickerAsync() =>
        DoAsync("Choose Load Model", UserAction.Other, async () => _picker = await _page.OpenModelPickerAsync());

    public Task OpenBuildFilePickerAsync() =>
        DoAsync("Choose Load Build", UserAction.Other, async () => _picker = await _page.OpenBuildPickerAsync());

    /// <summary>Picks a file in the picker that <see cref="OpenMachinePickerAsync"/> opened.</summary>
    public Task PickMachineAsync(MachineFile machine)
    {
        ArgumentNullException.ThrowIfNull(machine);

        return DoAsync($"Pick the machine file {machine.FileName}", UserAction.LoadMachine(machine), async () =>
        {
            await DescribeAsync(machine);
            await _page.AnswerPickerAsync(TakePicker(), machine.FullPath);
        });
    }

    /// <summary>Picks a file in the picker that <see cref="OpenBuildFilePickerAsync"/> opened.</summary>
    public Task PickBuildFileAsync(BuildFileData file)
    {
        ArgumentNullException.ThrowIfNull(file);

        return DoAsync($"Pick the build file {file.FileName}", UserAction.LoadBuildFile(file), async () =>
        {
            await DescribeAsync(file);
            await _page.AnswerPickerAsync(TakePicker(), file.FullPath);
        });
    }

    /// <summary>Leaves the open picker without a file. The page does not hear about that.</summary>
    public Task CancelPickerAsync() => DoAsync("Pick no file", UserAction.Other, () =>
    {
        TakePicker();
        return Task.CompletedTask;
    });

    private IFileChooser TakePicker()
    {
        var picker = _picker ?? throw new InvalidOperationException("No file picker is open.");
        _picker = null;
        return picker;
    }

    private Task DescribeAsync(MachineFile machine) => _log.DetailAsync(machine.IsValid
        ? $"The file has {machine.StateCount} states and {machine.TransitionCount} transitions"
        : "The file is not a valid machine");

    private Task DescribeAsync(BuildFileData file) => _log.DetailAsync(file.Content is null
        ? "The file is not a valid build file"
        : $"The file has {file.Content.Rules.Count} rules");

    public Task BuildAsync() => DoAsync("Build the machine", UserAction.Build, _page.ClickBuildAsync);

    public Task ShowRulesAsync() => DoAsync("Switch to the rules", UserAction.ShowRules, _page.ClickRulesViewAsync);

    public Task ShowMachineAsync() => DoAsync("Switch to the machine", UserAction.ShowMachine, _page.ClickMachineViewAsync);

    /// <summary>Closes the dialog or menu that is open, if any.</summary>
    public async Task CloseDialogAsync()
    {
        if (await _page.HasOpenDialogAsync())
            await DoAsync("Close what is open over the page", UserAction.Other, _page.PressEscapeAsync);
    }

    private Task DoAsync(string purpose, UserAction action, Func<Task> body) =>
        _steps.DoAsync(purpose, action, async () =>
        {
            await body();
            await _graph.WaitUntilIdleAsync();
        });
}
