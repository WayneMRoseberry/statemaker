namespace StateMaker.Viewer;

/// <summary>
/// Thrown when a file's content is not a state machine the viewer can show.
/// The message is written for the user and is shown on the page.
/// </summary>
public sealed class ModelLoadException : Exception
{
    public ModelLoadException(string message)
        : base(message)
    {
    }

    public ModelLoadException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
