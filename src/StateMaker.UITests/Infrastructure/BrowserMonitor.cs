using Microsoft.Playwright;

namespace StateMaker.UITests.Infrastructure;

/// <summary>A message in the browser's console. <see cref="Type"/> is, for example, "error" or "info".</summary>
public sealed record ConsoleEntry(string Type, string Text, string Location);

/// <summary>A response with status 400 or higher.</summary>
public sealed record FailedResponse(int Status, string Method, string Url);

/// <summary>
/// Keeps what goes on in the browser page of one test, from the moment it is created. Requests
/// that a test makes itself, and other pages, are not included.
/// </summary>
public sealed class BrowserMonitor
{
    public BrowserMonitor(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        page.Console += (_, message) =>
            Console.Add(new ConsoleEntry(message.Type, message.Text, message.Location));
        page.PageError += (_, error) => PageErrors.Add(error);
        page.Download += (_, download) => Downloads.Add(download.SuggestedFilename);
        page.Response += (_, response) =>
        {
            if (response.Status >= 400)
                FailedResponses.Add(new FailedResponse(response.Status, response.Request.Method, response.Url));
        };
    }

    public RecordedEntries<ConsoleEntry> Console { get; } = new();

    /// <summary>JavaScript exceptions that nothing on the page caught.</summary>
    public RecordedEntries<string> PageErrors { get; } = new();

    /// <summary>The suggested names of the files that the page saved.</summary>
    public RecordedEntries<string> Downloads { get; } = new();

    public RecordedEntries<FailedResponse> FailedResponses { get; } = new();
}
