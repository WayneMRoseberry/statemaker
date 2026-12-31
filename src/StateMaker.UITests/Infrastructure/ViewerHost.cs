using Microsoft.AspNetCore.Builder;
using StateMaker.Viewer;

namespace StateMaker.UITests.Infrastructure;

/// <summary>
/// The real viewer web app, running on a free local port so that a browser can open it. Each
/// test starts its own, because the viewer keeps the loaded model on the server.
/// </summary>
public sealed class ViewerHost : IAsyncDisposable
{
    private readonly WebApplication _app;

    private ViewerHost(WebApplication app) => _app = app;

    /// <summary>The address of the main page.</summary>
    public string Url => _app.Urls.Single();

    /// <summary>Starts the viewer with nothing loaded.</summary>
    public static async Task<ViewerHost> StartAsync()
    {
        // Port 0 asks the system for any free port.
        var app = Program.CreateApp(new ViewerSession(), "http://127.0.0.1:0");
        await app.StartAsync();
        return new ViewerHost(app);
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();
}
