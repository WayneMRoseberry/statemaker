namespace StateMaker.UITests.PageObjects;

/// <summary>A rectangle on the page.</summary>
public sealed record PageArea(double X, double Y, double Width, double Height);

/// <summary>
/// Everything on the page that the oracles look at, read at one moment. A text is null when it
/// is hidden or empty.
/// </summary>
/// <param name="SizeNote">The note that the graph is too large to open as a whole.</param>
/// <param name="Text">All text that is visible outside the drawing.</param>
public sealed record PageSnapshot(
    DrawnGraph Drawn,
    PageArea GraphArea,
    string? ModelFileName,
    string? FilterName,
    string? Message,
    string? Placeholder,
    string? SizeNote,
    string? StatusLine,
    string? BuildButtonText,
    bool CanBuild,
    bool CanFilter,
    bool CanSave,
    bool CanShowRules,
    bool CanShowMachine,
    bool IsRulesViewActive,
    bool IsMachineViewActive,
    string? DetailTitle,
    bool IsBuildPanelOpen,
    string Text);
