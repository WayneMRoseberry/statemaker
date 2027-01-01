namespace StateMaker.UITests.Helpers.Walks;

public enum NodeKind
{
    Start,
    End,

    /// <summary>Something the user does.</summary>
    Action,

    /// <summary>A choice by the user, or a condition that the viewer evaluates.</summary>
    Decision,

    /// <summary>A result to check. The oracles do that.</summary>
    Result,
}

public enum ArrowKind
{
    Normal,

    /// <summary>Goes around an optional step.</summary>
    Skip,

    /// <summary>Goes back, so that steps can be done again.</summary>
    Repeat,
}

public sealed record FlowchartNode(string Id, NodeKind Kind, string Text, bool IsOptional = false);

public sealed record FlowchartArrow(string From, string To, string Label = "", ArrowKind Kind = ArrowKind.Normal);

/// <summary>
/// A clustered flowchart of the stories document, with the same node IDs and texts. It only
/// describes; how to walk it is in <see cref="Walker"/> and the guides.
/// </summary>
public sealed record Flowchart(string Id, IReadOnlyList<FlowchartNode> Nodes, IReadOnlyList<FlowchartArrow> Arrows)
{
    public FlowchartNode Start => Nodes.Single(n => n.Kind == NodeKind.Start);

    public FlowchartNode Node(string id) => Nodes.Single(n => n.Id == id);

    /// <summary>The arrows that leave a node, always in the same order.</summary>
    public IReadOnlyList<FlowchartArrow> ArrowsFrom(FlowchartNode node) => Arrows.Where(a => a.From == node?.Id).ToList();
}
