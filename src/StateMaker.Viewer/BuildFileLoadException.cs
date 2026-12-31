namespace StateMaker.Viewer;

/// <summary>
/// Thrown when a build file cannot be loaded or built.
/// The message is written for the user and is shown on the page.
/// </summary>
public sealed class BuildFileLoadException : Exception
{
    public BuildFileLoadException(string message)
        : base(message)
    {
    }

    public BuildFileLoadException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
