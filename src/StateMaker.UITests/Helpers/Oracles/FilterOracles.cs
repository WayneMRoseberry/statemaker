using StateMaker.UITests.Infrastructure;
using StateMaker.Viewer;

namespace StateMaker.UITests.Helpers.Oracles;

/// <summary>
/// Oracles for a filter: S-05 to S-08 and S-10. They run whenever a filter is loaded or its mode
/// changes. What the page shows now is used for its own mode, and the second viewer for the others.
/// </summary>
public static class FilterOracles
{
    private static readonly ViewMode[] ActiveModes =
        [ViewMode.Emphasize, ViewMode.ShowOnlyAllPaths, ViewMode.ShowOnlyShortestPath, ViewMode.Hide];

    public static StepOracle ShortestWithinAllPaths { get; } = new("S-05", FindingLevel.Fail,
        "The states in Shortest path are a subset of those in All paths.",
        HasNewFilterOrMode,
        c => Compare.ToViolations("Every state of Shortest path is in All paths",
            StateIds(c, ViewMode.ShowOnlyShortestPath).Except(StateIds(c, ViewMode.ShowOnlyAllPaths))
                .Select(id => $"{id} is only in Shortest path").ToList()));

    public static StepOracle HideAndMatchesAreAll { get; } = new("S-06", FindingLevel.Fail,
        "The visible states in Hide, together with the matches, are all states of the machine, and no state is in both.",
        HasNewFilterOrMode,
        // A state in both would be there twice.
        c => Compare.ToViolations("Each state of the machine once", Compare.Items("state",
            c.Session.Machine!.States.Select(s => s.Id),
            StateIds(c, ViewMode.Hide).Concat(Graph(c, ViewMode.Emphasize).States.Where(s => s.IsMatch).Select(s => s.Id)))));

    public static StepOracle SameCountInEveryMode { get; } = new("S-07", FindingLevel.Fail,
        "The matched count is the same in every mode that uses the filter.",
        HasNewFilterOrMode,
        c =>
        {
            var counts = ActiveModes.Select(mode => (mode, Count: Graph(c, mode).MatchedCount)).ToList();
            return counts.Select(m => m.Count).Distinct().Count() == 1 ? []
                : [new Violation("The same count in every mode", string.Join(", ", counts.Select(m => $"{m.mode}: {m.Count}")))];
        });

    public static StepOracle AllPathsAsLibrary { get; } = new("S-08", FindingLevel.Fail,
        "All paths shows the same states as the library's PathFilter.",
        HasNewFilterOrMode,
        c => Compare.ToViolations("The states that PathFilter keeps", Compare.Items("state",
            c.Other.FindPathStates(c.Session, c.Session.Filter!.FindMatches(c.Session.Machine!)!),
            StateIds(c, ViewMode.ShowOnlyAllPaths))));

    public static StepOracle ClearedAsShowAll { get; } = new("S-10", FindingLevel.Fail,
        "Clear filter and Show all items show the same states, transitions and variables.",
        HasNewFilterOrMode,
        c => Compare.ToViolations("The same as after Clear filter", Compare.Machines(
            Compare.VisibleMachine(c.Other.ShowWithoutFilter(c.Session)), Compare.VisibleMachine(Graph(c, ViewMode.ShowAll)))));

    private static bool HasNewFilterOrMode(StepContext c) =>
        c.Action.Kind is UserActionKind.LoadFilter or UserActionKind.SetMode && !c.Session.MustBeRefused && c.Session.Filter is not null;

    private static GraphDto Graph(StepContext c, ViewMode mode) =>
        c.Session.Mode == mode ? c.Now.Server : c.Other.Show(c.Session, mode);

    private static IEnumerable<string> StateIds(StepContext c, ViewMode mode) => Graph(c, mode).States.Select(s => s.Id);
}
