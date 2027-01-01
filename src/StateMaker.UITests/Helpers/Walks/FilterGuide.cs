using StateMaker.UITests.Helpers.Oracles;

namespace StateMaker.UITests.Helpers.Walks;

/// <summary>Walks flowchart C3: loads, replaces and clears filters, and changes the display mode.</summary>
public sealed class FilterGuide : IFlowchartGuide
{
    // One of this many filter files is one that the viewer must refuse.
    private const int RefusedOneIn = 3;

    private readonly Random _random;
    private readonly FilterHelper _filter;
    private readonly UserSteps _steps;
    private readonly Func<SessionRecord> _getSession;
    private readonly IReadOnlyList<FilterFileData> _pool = FilterFileData.CreatePool();
    // What is selected in the open dialog. It counts only after Apply.
    private ViewMode _selectedMode;

    /// <param name="getSession">Returns what should be loaded and shown now, worked out from the actions.</param>
    public FilterGuide(Random random, FilterHelper filter, UserSteps steps, Func<SessionRecord> getSession)
    {
        _random = random;
        _filter = filter;
        _steps = steps;
        _getSession = getSession;
    }

    public Flowchart Flowchart => Flowcharts.Filter;

    private SessionRecord Session => _getSession();

    public bool IsPossible(FlowchartArrow arrow)
    {
        ArgumentNullException.ThrowIfNull(arrow);
        return (arrow.From, arrow.To) switch
        {
            ("D1", "A2") => Session.Filter is null,
            ("D1", _) => Session.Filter is not null,
            ("D3", "C2") => Session.MustBeRefused,
            ("D3", _) => !Session.MustBeRefused,
            ("D7", "C5") => HasVisibleStates(Session),
            ("D7", _) => !HasVisibleStates(Session),
            _ => true,
        };
    }

    public Task DoAsync(FlowchartNode action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return At(action.Id, action.Id switch
        {
            "A1" => OpenAsync,
            "A2" => ChooseFileAsync,
            "A3" => _filter.ClearInDialogAsync,
            "A4" => () => SelectAsync(ViewMode.Emphasize),
            "A5" => () => SelectAsync(_random.Next(2) == 0 ? ViewMode.ShowOnlyAllPaths : ViewMode.ShowOnlyShortestPath),
            "A6" => () => SelectAsync(ViewMode.Hide),
            "A7" => () => SelectAsync(ViewMode.ShowAll),
            "A9" => _filter.CancelAsync,
            _ => throw new InvalidOperationException($"The Filter walk does not know {action.Id}."),
        });
    }

    public Func<Task>? GetAction(FlowchartArrow arrow) => (arrow?.From, arrow?.To) switch
    {
        ("D6", "C4") => () => At("D6", _filter.CancelAsync),
        ("D6", "D7") => () => At("D6", () => _filter.ApplyAsync(_selectedMode)),
        _ => null,
    };

    private Task At(string nodeId, Func<Task> action) => _steps.AtAsync($"{Flowchart.Id}/{nodeId}", action);

    private async Task OpenAsync()
    {
        await _filter.OpenAsync();
        _selectedMode = Session.Mode;
    }

    private async Task ChooseFileAsync()
    {
        var machine = Session.Machine ?? throw new InvalidOperationException("The Filter walk needs a machine.");
        var mustBeRefused = _random.Next(RefusedOneIn) == 0;
        var files = _pool.Where(f => f.FindMatches(machine) is null == mustBeRefused).ToList();
        await _filter.ChooseFileInDialogAsync(files[_random.Next(files.Count)], machine);
        // The dialog shows the mode that the new filter got.
        _selectedMode = Session.Mode;
    }

    private Task SelectAsync(ViewMode mode)
    {
        _selectedMode = mode;
        return _filter.SelectInDialogAsync(mode);
    }

    /// <summary>
    /// Whether the filter should leave anything on screen. Worked out without the library, so
    /// that a fault in it is not in the expected result too.
    /// </summary>
    public static bool HasVisibleStates(SessionRecord session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Machine is not { } machine)
            return false;
        if (session.Filter is null || session.Mode is ViewMode.ShowAll or ViewMode.Emphasize)
            return machine.States.Count > 0;

        var matches = session.Filter.FindMatches(machine) ?? [];
        return session.Mode == ViewMode.Hide
            ? matches.Count < machine.States.Count
            : FindReachable(machine).Overlaps(matches);
    }

    private static HashSet<string> FindReachable(MachineContent machine)
    {
        var reachable = new HashSet<string>();
        var open = new Stack<string>(machine.StartingStateId is null ? [] : [machine.StartingStateId]);
        while (open.TryPop(out var id))
        {
            if (!reachable.Add(id))
                continue;
            foreach (var transition in machine.Transitions.Where(t => t.Source == id))
                open.Push(transition.Target);
        }
        return reachable;
    }
}
