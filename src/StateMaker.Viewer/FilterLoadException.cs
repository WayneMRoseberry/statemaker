namespace StateMaker.Viewer;

/// <summary>
/// Thrown when a filter file cannot be read or applied to the current model.
/// The message is written for the user and is shown on the page.
/// </summary>
public sealed class FilterLoadException : Exception
{
    public FilterLoadException(string message)
        : base(message)
    {
    }

    public FilterLoadException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
