using StateMaker.UITests.Helpers.Oracles;
using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;

namespace StateMaker.UITests.Helpers.Walks;

/// <summary>
/// What the guides use to act and to decide. Ask for a helper each time and do not keep it,
/// because a restart of the viewer replaces them.
/// </summary>
public interface IWalkTools
{
    /// <summary>Every choice of the walk comes from this one.</summary>
    Random Random { get; }

    WalkFiles Files { get; }
    UserSteps Steps { get; }
    StepLog Log { get; }
    ViewerHelper Viewer { get; }
    GraphHelper Graph { get; }
    FilterHelper Filter { get; }
    SaveHelper Save { get; }
    BuildPanel BuildPanel { get; }

    /// <summary>What should be loaded and shown now, worked out from the actions.</summary>
    SessionRecord Session { get; }

    /// <summary>The page after the last step, or null when it has not been opened since the viewer started.</summary>
    PageSnapshot? Page { get; }

    /// <summary>Starts the viewer again, with a file on its command line or without one. Does not open the page.</summary>
    Task RestartViewerAsync(MachineFile? file);
}

/// <summary>A guide through one of the clustered flowcharts of the viewer.</summary>
public abstract class WalkGuide : IFlowchartGuide
{
    protected WalkGuide(IWalkTools tools)
    {
        Tools = tools;
        SideSteps = new SideSteps(tools);
    }

    public abstract Flowchart Flowchart { get; }

    protected IWalkTools Tools { get; }

    /// <summary>For actions that say only roughly what to do, such as "Filter, save or explore".</summary>
    protected SideSteps SideSteps { get; }

    protected SessionRecord Session => Tools.Session;

    public abstract bool IsPossible(FlowchartArrow arrow);

    public Task DoAsync(FlowchartNode action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return At(action.Id, GetAction(action.Id)
            ?? throw new InvalidOperationException($"The guide through {Flowchart.Id} does not know {action.Id}."));
    }

    public Func<Task>? GetAction(FlowchartArrow arrow)
    {
        ArgumentNullException.ThrowIfNull(arrow);
        return GetArrowAction(arrow) is { } action ? () => At(arrow.From, action) : null;
    }

    public virtual void OnTaken(FlowchartArrow arrow)
    {
    }

    /// <summary>What to do at an action node, or null if the node is unknown.</summary>
    protected abstract Func<Task>? GetAction(string nodeId);

    /// <summary>What to do to take an arrow, or null if nothing.</summary>
    protected virtual Func<Task>? GetArrowAction(FlowchartArrow arrow) => null;

    private Task At(string nodeId, Func<Task> action) => Tools.Steps.AtAsync($"{Flowchart.Id}/{nodeId}", action);
}
