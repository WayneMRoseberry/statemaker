namespace StateMaker.Viewer;

/// <summary>A file the user picked in the browser: its name and its text.</summary>
public sealed record LoadFileRequest(string? FileName, string? Content);

/// <summary>Sent with HTTP 400 when a request fails; the page shows <see cref="Error"/>.</summary>
public sealed record ErrorResponse(string Error);

/// <summary>The view to switch to: the name of a <see cref="ViewerView"/> value.</summary>
public sealed record SetViewRequest(string? View);

/// <summary>The display mode to switch to: the name of a <see cref="ViewMode"/> value.</summary>
public sealed record SetModeRequest(string? Mode);
