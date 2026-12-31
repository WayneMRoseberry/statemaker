using System.Net.Http.Json;
using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;
using StateMaker.Viewer;

namespace StateMaker.UITests.Helpers.Oracles;

/// <summary>
/// Reads the page and the server for the oracles. Asks the server itself and not through the
/// page, so that these requests are not among those that the browser reports.
/// </summary>
public sealed class SnapshotReader
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(30) };

    private readonly ViewerPage _page;
    private readonly GraphArea _graph;
    private readonly ResponseTimer _timer;
    private readonly Uri _server;

    public SnapshotReader(ViewerPage page, GraphArea graph, ResponseTimer timer, string serverUrl)
    {
        _page = page;
        _graph = graph;
        _timer = timer;
        _server = new Uri(serverUrl);
    }

    /// <summary>
    /// Waits until the page is idle, and reads it. Also returns the longest time that the page took
    /// to respond since the last call.
    /// </summary>
    public async Task<(PageSnapshot Page, TimeSpan ResponseTime)> ReadPageAsync()
    {
        await _graph.WaitUntilIdleAsync();
        return (await _page.ReadSnapshotAsync(), await _timer.TakeLongestAsync());
    }

    /// <summary>Reads what the server shows, and the whole machine if there is one.</summary>
    public async Task<(GraphDto Graph, MachineContent? Machine)> ReadServerAsync()
    {
        var graph = await Client.GetFromJsonAsync<GraphDto>(new Uri(_server, "/api/graph"))
            ?? throw new InvalidOperationException("The server returned no graph.");
        var machine = graph.ModelFileName is null
            ? null
            : MachineContent.Parse(await Client.GetStringAsync(new Uri(_server, "/api/export/json?scope=full")));
        return (graph, machine);
    }
}
