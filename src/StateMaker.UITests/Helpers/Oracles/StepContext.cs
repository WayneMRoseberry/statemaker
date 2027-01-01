using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;
using StateMaker.Viewer;

namespace StateMaker.UITests.Helpers.Oracles;

/// <summary>
/// The page and the server at the end of one step, when the page was idle. All oracles judge
/// this same moment.
/// </summary>
/// <param name="Server">What <c>GET /api/graph</c> returns: the visible part of the machine.</param>
/// <param name="Machine">The whole machine, whatever the filter, or null when there is none.</param>
public sealed record Snapshot(PageSnapshot Page, GraphDto Server, MachineContent? Machine);

/// <summary>What the viewer logged and the browser reported during one step.</summary>
public sealed record StepRecords(IReadOnlyList<LogEntry> ViewerLog, IReadOnlyList<ConsoleEntry> Console,
    IReadOnlyList<string> PageErrors, IReadOnlyList<FailedResponse> FailedResponses);

/// <summary>What an oracle that runs after a step can look at.</summary>
/// <param name="SessionBefore">What should have been loaded and shown before the step.</param>
/// <param name="Session">What should be loaded and shown now.</param>
/// <param name="Before">The snapshot after the step before, or null for the first one.</param>
/// <param name="ResponseTime">How long the page took until it was idle again.</param>
public sealed record StepContext(UserAction Action, SessionRecord SessionBefore, SessionRecord Session,
    Snapshot? Before, Snapshot Now, StepRecords Records, TimeSpan ResponseTime)
{
    /// <summary>A second viewer, for what cannot be seen on the page without changing it.</summary>
    public OtherViewer Other { get; init; } = new();

    public PageSnapshot Page => Now.Page;

    public DrawnGraph Drawn => Now.Page.Drawn;

    public bool IsRulesView => Session.View == ViewerView.Rules;

    /// <summary>Whether the step made the viewer replace everything that was drawn.</summary>
    private bool ReplacedDrawing => !Session.MustBeRefused && Action.Kind switch
    {
        UserActionKind.Open or UserActionKind.Refresh or UserActionKind.LoadMachine or UserActionKind.LoadBuildFile
            or UserActionKind.Build => true,
        // Choosing the view that is on screen changes nothing.
        UserActionKind.ShowRules or UserActionKind.ShowMachine => SessionBefore.View != Session.View,
        _ => false,
    };

    /// <summary>
    /// Whether the viewer arranged the states or rules in this step. It keeps the places, which
    /// the user may have changed, when a filter changes only how the same states look.
    /// </summary>
    public bool IsArranged => ReplacedDrawing
        || ChangedFilter && Before is not null && Compare.HaveDifferentElements(Before.Page.Drawn, Drawn);

    /// <summary>Whether the viewer fitted the drawing to the screen in this step.</summary>
    public bool IsFitted => ReplacedDrawing || ChangedFilter || Action.Kind == UserActionKind.Fit;

    private bool ChangedFilter => !Session.MustBeRefused && Action.Kind switch
    {
        UserActionKind.LoadFilter or UserActionKind.ClearFilter => true,
        UserActionKind.SetMode => SessionBefore.Mode != Session.Mode,
        _ => false,
    };
}
