namespace StateMaker.Viewer.Editing;

/// <summary>
/// A problem with an edit, or a warning about one, written for the user. <see cref="Input"/>
/// says which input it belongs to, as a path in the submitted JSON such as
/// <c>group.items[0].value</c>, or is null if it belongs to no single input.
/// <see cref="UnknownVariable"/> is the name of a variable that does not exist, so that the page
/// can offer to add it.
/// </summary>
public sealed record EditError(string Message, string? Input, string? UnknownVariable = null);

/// <summary>Thrown when an edit is refused, with at least one error.</summary>
public sealed class EditException : Exception
{
    public EditException(string message, string? input = null)
        : this([new EditError(message, input)])
    {
    }

    public EditException(IReadOnlyList<EditError> errors)
        : base(errors?[0].Message)
    {
        ArgumentNullException.ThrowIfNull(errors);
        Errors = errors;
    }

    public IReadOnlyList<EditError> Errors { get; }

    /// <summary>The input of the first error.</summary>
    public string? Input => Errors[0].Input;

    /// <summary>Runs every step, and then throws one exception with the errors of all of them.</summary>
    internal static List<TResult> RunAll<TItem, TResult>(IEnumerable<TItem> items, Func<TItem, int, TResult> step)
    {
        var results = new List<TResult>();
        var errors = new List<EditError>();
        foreach (var (index, item) in items.Index())
        {
            try
            {
                results.Add(step(item, index));
            }
            catch (EditException ex)
            {
                errors.AddRange(ex.Errors);
            }
        }
        return errors.Count == 0 ? results : throw new EditException(errors);
    }

    /// <inheritdoc cref="RunAll{TItem, TResult}"/>
    internal static void RunAll(params Action[] steps) =>
        RunAll(steps, (step, _) =>
        {
            step();
            return true;
        });
}
