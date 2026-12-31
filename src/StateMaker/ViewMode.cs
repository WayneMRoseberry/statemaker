namespace StateMaker;

/// <summary>How a viewer treats the states that match a filter.</summary>
public enum ViewMode
{
    /// <summary>Show everything as if no filter were loaded.</summary>
    ShowAll,

    /// <summary>Show everything, with matching states marked.</summary>
    Emphasize,

    /// <summary>Show matching states and every path from the starting state to them.</summary>
    ShowOnlyAllPaths,

    /// <summary>Show matching states and one shortest path from the starting state to each.</summary>
    ShowOnlyShortestPath,

    /// <summary>Show everything except matching states and their transitions.</summary>
    Hide
}
