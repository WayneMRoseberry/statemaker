namespace StateMaker.Viewer.Editing;

/// <summary>
/// Thrown when an edit is refused. The message is written for the user. <see cref="Input"/>
/// says which input it belongs to, as a path in the submitted JSON such as
/// <c>group.items[0].value</c>, or is null if it belongs to no single input.
/// </summary>
public sealed class EditException : Exception
{
    public EditException(string message, string? input = null)
        : base(message)
    {
        Input = input;
    }

    public string? Input { get; }
}
