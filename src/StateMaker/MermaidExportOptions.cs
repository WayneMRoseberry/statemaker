namespace StateMaker;

/// <summary>
/// Optional settings for <see cref="MermaidExporter"/>. They apply to the state machine
/// diagram and not to traversal exports. The defaults give the standard output.
/// </summary>
public class MermaidExportOptions
{
    /// <summary>Label each state with its ID only, without variables and attributes.</summary>
    public bool StateIdLabelsOnly { get; init; }

    /// <summary>Draw states as ovals instead of rectangles. This uses Mermaid's stadium shape
    /// (straight top and bottom, round ends), because Mermaid 11 cannot draw its ellipse shape.</summary>
    public bool OvalStates { get; init; }

    /// <summary>Write rule names in quotes, so names with characters that mean something in
    /// Mermaid, such as parentheses, still render.</summary>
    public bool QuoteRuleNames { get; init; }

    /// <summary>States to draw with a red outline and bold label. IDs that are not in the
    /// exported machine are ignored.</summary>
    public IReadOnlySet<string>? EmphasizedStateIds { get; init; }
}
