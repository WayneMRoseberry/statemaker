using StateMaker.UITests.PageObjects;

namespace StateMaker.UITests.Helpers.Walks;

/// <summary>
/// Things a user does on the way, where a flowchart says only roughly what. Each call is one
/// step, chosen at random from what is possible now. Every dialog is closed again.
/// </summary>
public sealed class SideSteps
{
    private const int LongestPan = 300;

    private readonly IWalkTools _tools;

    public SideSteps(IWalkTools tools) => _tools = tools;

    public bool CanUseMachine => _tools.Session.HasMachine && _tools.Session.View == StateMaker.Viewer.ViewerView.Machine;

    /// <summary>The states that can be clicked to open their details, always in the same order.</summary>
    public IReadOnlyList<string> UnselectedStates => _tools.Page?.Drawn.Nodes.Where(n => !n.IsRule && !n.IsSelected)
        .Select(n => n.Id).Order(StringComparer.Ordinal).ToList() ?? [];

    /// <summary>Zooms, moves or fits the view.</summary>
    public Task MoveViewAsync()
    {
        var graph = _tools.Graph;
        return DoOneOfAsync(graph.ZoomInAsync, graph.ZoomOutAsync, graph.ZoomInWithWheelAsync, graph.ZoomOutWithWheelAsync,
            graph.FitAsync, () => graph.PanAsync(Distance(), Distance()));

        int Distance() => _tools.Random.Next(-LongestPan, LongestPan + 1);
    }

    /// <summary>Loads a filter, changes the display mode or removes the filter. Needs the Machine view.</summary>
    public Task FilterAsync()
    {
        var machine = _tools.Session.Machine ?? throw new InvalidOperationException("There is no machine to filter.");
        Func<Task> load = () => _tools.Filter.LoadFilterAsync(_tools.Files.PickFilter(machine));
        if (_tools.Session.Filter is null)
            return load();

        Func<Task> setMode = () => _tools.Filter.SetModeAsync(Pick(Enum.GetValues<ViewMode>()));
        return DoOneOfAsync(load, setMode, setMode, _tools.Filter.ClearAsync);
    }

    /// <summary>Goes one step towards a graph without states: loads a filter that matches none, or hides the rest.</summary>
    public Task HideAllStatesAsync()
    {
        var machine = _tools.Session.Machine ?? throw new InvalidOperationException("There is no machine to filter.");
        var modes = _tools.Session.Filter is null ? []
            : Enum.GetValues<ViewMode>().Where(m => !FilterGuide.HasVisibleStates(_tools.Session.After(UserAction.SetMode(m)))).ToList();
        return modes.Count > 0 ? _tools.Filter.SetModeAsync(Pick(modes))
            : _tools.Filter.LoadFilterAsync(_tools.Files.PickFilterWithoutMatches(machine));
    }

    /// <summary>Opens the details of a state. Returns false if the state could not be clicked. Needs an unselected state.</summary>
    public Task<bool> ClickStateAsync() => _tools.Graph.ClickStateAsync(Pick(UnselectedStates));

    /// <summary>Saves in one of the formats. Needs the Machine view.</summary>
    public Task SaveAsync()
    {
        var save = _tools.Save;
        var choices = new List<Func<Task>>();
        if (_tools.Session.IsFilterActive)
            choices.Add(() => save.SaveFilteredMachineAsync(JsonScope.Full));
        else
            choices.Add(save.SaveMachineAsync);
        if (FilterGuide.HasVisibleStates(_tools.Session))
        {
            choices.Add(save.SaveMermaidAsync);
            if (_tools.Session.IsFilterActive)
                choices.Add(() => save.SaveFilteredMachineAsync(JsonScope.Visible));
            if (_tools.Page is { } page && JpgSize.IsTooLarge(page.Drawn, 1) == false)
                choices.Add(() => save.SaveJpgAsync(1));
        }
        return DoOneOfAsync(choices.ToArray());
    }

    /// <summary>Filters, moves the view or opens details. Needs the Machine view.</summary>
    public Task FilterOrExploreAsync() => UnselectedStates.Count > 0
        ? DoOneOfAsync(FilterAsync, MoveViewAsync, ClickStateAsync)
        : DoOneOfAsync(FilterAsync, MoveViewAsync);

    public Task DoOneOfAsync(params Func<Task>[] actions) => Pick(actions)();

    private T Pick<T>(IReadOnlyList<T> items) => items[_tools.Random.Next(items.Count)];
}
