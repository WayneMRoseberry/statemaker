using System.Runtime.CompilerServices;
using Microsoft.Playwright;
using Xunit.Abstractions;

namespace StateMaker.UITests.Infrastructure;

/// <summary>
/// Logs what a test is doing as a tree of steps. A step says why something is done, in the words
/// of a user. A detail says how, or with which data, and always sits below a step. Both go to
/// the Playwright trace, as nested groups, and to the test output, as indented lines.
/// </summary>
public sealed class StepLog
{
    private readonly ITracing _tracing;
    private readonly ITestOutputHelper _output;
    private int _depth;
    private Exception? _reported;

    public StepLog(ITracing tracing, ITestOutputHelper output)
    {
        _tracing = tracing;
        _output = output;
    }

    /// <summary>
    /// Runs <paramref name="body"/> as one step. Steps started and details logged inside it
    /// appear below it. If it fails, the innermost step that failed is marked in the output.
    /// </summary>
    public async Task StepAsync(string purpose, Func<Task> body,
        [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        ArgumentNullException.ThrowIfNull(body);

        WriteLine(purpose);
        await _tracing.GroupAsync(purpose, At(file, line));
        _depth++;
        try
        {
            await body();
        }
        catch (Exception ex) when (MarkFailure(ex, purpose))
        {
            throw;
        }
        finally
        {
            _depth--;
            await _tracing.GroupEndAsync();
        }
    }

    /// <summary>Logs a supporting fact, such as a file path or the control that is used.</summary>
    public async Task DetailAsync(string text,
        [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        WriteLine($"- {text}");
        // Playwright has no call that only adds a note, so a detail is a group with nothing in it.
        await _tracing.GroupAsync($"- {text}", At(file, line));
        await _tracing.GroupEndAsync();
    }

    // Makes the trace viewer show the line that logged the step instead of a line in this class.
    private static TracingGroupOptions At(string file, int line) =>
        new() { Location = new Location { File = file, Line = line } };

    // Exceptions pass through every enclosing step; only the first one to see it reports it.
    private bool MarkFailure(Exception ex, string purpose)
    {
        if (!ReferenceEquals(ex, _reported))
        {
            _reported = ex;
            WriteLine($"FAILED: {purpose}");
        }
        return false;
    }

    private void WriteLine(string text) => _output.WriteLine(new string(' ', _depth * 2) + text);
}
