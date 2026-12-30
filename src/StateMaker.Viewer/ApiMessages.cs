namespace StateMaker.Viewer;

/// <summary>A file the user picked in the browser: its name and its text.</summary>
public sealed record LoadFileRequest(string? FileName, string? Content);

/// <summary>Sent with HTTP 400 when a request fails; the page shows <see cref="Error"/>.</summary>
public sealed record ErrorResponse(string Error);
