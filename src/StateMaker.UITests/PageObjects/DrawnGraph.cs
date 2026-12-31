namespace StateMaker.UITests.PageObjects;

/// <summary>What is drawn in the graph area at one moment, as told by the viewer's test hook.</summary>
public sealed record DrawnGraph(IReadOnlyList<DrawnNode> Nodes, IReadOnlyList<DrawnEdge> Edges, DrawnView View)
{
    /// <summary>The state with this ID, or null if it is not drawn.</summary>
    public DrawnNode? FindState(string id) => Nodes.FirstOrDefault(n => !n.IsRule && n.Id == id);
}

/// <summary>
/// A state or a rule. <see cref="X"/> and <see cref="Y"/> are its center on the page, in the
/// same units as the mouse. A state that matches the filter has a red border and a bold label.
/// </summary>
public sealed record DrawnNode(string Id, string Kind, string Label, double X, double Y, double Width, double Height,
    bool IsStart, bool HasRedBorder, bool HasBoldLabel, bool IsSelected)
{
    public bool IsRule => Kind == "rule";

    /// <summary>Whether a point is inside the node's rectangle, or closer to it than the margin.</summary>
    public bool Contains(double x, double y, double margin = 0) =>
        Math.Abs(x - X) <= Width / 2 + margin && Math.Abs(y - Y) <= Height / 2 + margin;
}

public sealed record DrawnEdge(string Id, string Source, string Target, string Label);

/// <summary>The zoom level and position, and whether everything is loaded and drawn.</summary>
public sealed record DrawnView(double Zoom, double PanX, double PanY, bool IsIdle);
