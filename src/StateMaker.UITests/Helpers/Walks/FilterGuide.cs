using StateMaker.UITests.Helpers.Oracles;

namespace StateMaker.UITests.Helpers.Walks;

/// <summary>Walks flowchart C3: loads, replaces and clears filters, and changes the display mode.</summary>
public sealed class FilterGuide : WalkGuide
{
    private const int HidesAllOneIn = 4;

    // What is selected in the open dialog. It counts only after Apply.
    private ViewMode _selectedMode;

    // Whether the walk is hiding all states, to see what the viewer says then. That takes a few
    // particular choices, which would rarely follow each other by chance.
    private bool _isHidingAll;

    public FilterGuide(IWalkTools tools) : base(tools)
    {
    }

    public override Flowchart Flowchart => Flowcharts.Filter;

    public override bool IsPossible(FlowchartArrow arrow)
    {
        ArgumentNullException.ThrowIfNull(arrow);
        if (_isHidingAll && !LeadsToHidingAll(arrow))
            return false;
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

    public override void OnTaken(FlowchartArrow arrow) => _isHidingAll &= arrow?.From != "D7";

    private bool LeadsToHidingAll(FlowchartArrow arrow)
    {
        var modes = FindModesWithoutStates(Session);
        return (arrow.From, arrow.To) switch
        {
            ("D1", "D2") => modes.Count == 0,
            ("D1", "D4") => modes.Count > 0,
            ("D2", _) => arrow.To == "A2",
            ("C3", _) => arrow.To == "D4",
            ("D4", "A5") => modes.Contains(ViewMode.ShowOnlyAllPaths),
            ("D4", "A6") => modes.Contains(ViewMode.Hide),
            ("D4", _) => false,
            ("D6", _) => arrow.To == "D7",
            _ => true,
        };
    }

    protected override Func<Task>? GetAction(string nodeId) => nodeId switch
    {
        "A1" => OpenAsync,
        "A2" => ChooseFileAsync,
        "A3" => Tools.Filter.ClearInDialogAsync,
        "A4" => () => SelectAsync(ViewMode.Emphasize),
        "A5" => () => SelectAsync(Tools.Random.Next(2) == 0 ? ViewMode.ShowOnlyAllPaths : ViewMode.ShowOnlyShortestPath),
        "A6" => () => SelectAsync(ViewMode.Hide),
        "A7" => () => SelectAsync(ViewMode.ShowAll),
        "A9" => Tools.Filter.CancelAsync,
        _ => null,
    };

    protected override Func<Task>? GetArrowAction(FlowchartArrow arrow) => (arrow?.From, arrow?.To) switch
    {
        ("D6", "C4") => Tools.Filter.CancelAsync,
        ("D6", "D7") => () => Tools.Filter.ApplyAsync(_selectedMode),
        _ => null,
    };

    private async Task OpenAsync()
    {
        await Tools.Filter.OpenAsync();
        _selectedMode = Session.Mode;
        _isHidingAll = HasVisibleStates(Session) && Tools.Random.Next(HidesAllOneIn) == 0;
    }

    private async Task ChooseFileAsync()
    {
        var machine = Session.Machine ?? throw new InvalidOperationException("The Filter walk needs a machine.");
        var filter = _isHidingAll ? Tools.Files.PickFilterWithoutMatches(machine) : Tools.Files.PickFilter(machine);
        await Tools.Filter.ChooseFileInDialogAsync(filter, machine);
        // The dialog shows the mode that the new filter got.
        _selectedMode = Session.Mode;
    }

    private Task SelectAsync(ViewMode mode)
    {
        _selectedMode = mode;
        return Tools.Filter.SelectInDialogAsync(mode);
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

    /// <summary>The modes in which the loaded filter leaves nothing on screen. Empty without a filter.</summary>
    public static IReadOnlyList<ViewMode> FindModesWithoutStates(SessionRecord session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.Filter is null ? []
            : Enum.GetValues<ViewMode>().Where(m => !HasVisibleStates(session.After(UserAction.SetMode(m)))).ToList();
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
