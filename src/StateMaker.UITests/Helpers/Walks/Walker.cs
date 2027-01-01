namespace StateMaker.UITests.Helpers.Walks;

/// <summary>Connects a flowchart to the viewer: which arrows are possible now, and what to do.</summary>
public interface IFlowchartGuide
{
    Flowchart Flowchart { get; }

    /// <summary>
    /// Whether an arrow can be taken now. At a choice, that is what the user could do. At a
    /// condition that the viewer evaluates, it is the outcome that is expected, and not what the page shows.
    /// </summary>
    bool IsPossible(FlowchartArrow arrow);

    /// <summary>What to do at an action.</summary>
    Task DoAsync(FlowchartNode action);

    /// <summary>What to do to take an arrow, or null if nothing. Some choices have no action of their own.</summary>
    Func<Task>? GetAction(FlowchartArrow arrow);

    /// <summary>Called when an arrow is taken, before anything is done, so that the guide can remember the choice.</summary>
    void OnTaken(FlowchartArrow arrow)
    {
    }
}

/// <summary>
/// Takes a random walk through a flowchart. It knows nothing about the viewer. Everything it
/// chooses comes from the given <see cref="Random"/>, so the same seed gives the same walk.
/// </summary>
public sealed class Walker
{
    // How much more likely an arrow is that this walk has not taken yet.
    private const int NewArrowWeight = 4;

    private readonly Random _random;
    private readonly int _maxSteps;
    private readonly HashSet<(string FlowchartId, FlowchartArrow Arrow)> _taken = new();
    private readonly List<string> _path = new();

    public Walker(Random random, int maxSteps)
    {
        _random = random;
        _maxSteps = maxSteps;
    }

    /// <summary>How many things the user did.</summary>
    public int Steps { get; private set; }

    /// <summary>The nodes so far, in order, such as "C3/A1".</summary>
    public IReadOnlyList<string> Path => _path;

    /// <summary>The arrows that were taken at least once.</summary>
    public IReadOnlyCollection<(string FlowchartId, FlowchartArrow Arrow)> Taken => _taken;

    /// <summary>
    /// Walks from Start until End, and returns true. Returns false when the step limit comes
    /// first: then everything that follows from the last step is done, but no new step.
    /// </summary>
    public async Task<bool> WalkAsync(IFlowchartGuide guide)
    {
        ArgumentNullException.ThrowIfNull(guide);

        var flowchart = guide.Flowchart;
        var node = flowchart.Start;
        var arrowsWithoutStep = 0;
        _path.Add($"{flowchart.Id}/{node.Id}");
        while (node.Kind != NodeKind.End)
        {
            var arrow = Choose(guide, node);
            var next = flowchart.Node(arrow.To);
            var action = guide.GetAction(arrow);
            if (Steps >= _maxSteps && (action is not null || next.Kind == NodeKind.Action))
                return false;

            _taken.Add((flowchart.Id, arrow));
            guide.OnTaken(arrow);
            _path.Add($"{flowchart.Id}/{next.Id}");
            var stepsBefore = Steps;
            if (action is not null)
                await DoAsync(action);
            if (next.Kind == NodeKind.Action)
                await DoAsync(() => guide.DoAsync(next));

            arrowsWithoutStep = Steps == stepsBefore ? arrowsWithoutStep + 1 : 0;
            if (arrowsWithoutStep > flowchart.Nodes.Count)
                throw new InvalidOperationException($"The walk goes around in {flowchart.Id} without doing anything, at {next.Id}.");
            node = next;
        }
        return true;
    }

    private Task DoAsync(Func<Task> action)
    {
        Steps++;
        return action();
    }

    private FlowchartArrow Choose(IFlowchartGuide guide, FlowchartNode node)
    {
        var flowchart = guide.Flowchart;
        // In the order of the flowchart, so that the choice depends only on the random number.
        var possible = flowchart.ArrowsFrom(node).Where(guide.IsPossible).ToList();
        if (possible.Count == 0)
            throw new InvalidOperationException($"No arrow from {flowchart.Id}/{node.Id} is possible.");

        var number = _random.Next(possible.Sum(Weight));
        foreach (var arrow in possible)
        {
            number -= Weight(arrow);
            if (number < 0)
                return arrow;
        }
        throw new InvalidOperationException("The weights do not add up.");

        // An arrow to End is always new. Preferring it would make most walks very short.
        int Weight(FlowchartArrow arrow) =>
            _taken.Contains((flowchart.Id, arrow)) || flowchart.Node(arrow.To).Kind == NodeKind.End ? 1 : NewArrowWeight;
    }
}
