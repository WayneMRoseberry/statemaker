using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Logging;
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

    /// <summary>
    /// Starts the viewer, with nothing loaded or with <paramref name="startupFile"/> loaded in the
    /// same way as a file on the command line. A file that cannot be loaded does not stop the
    /// viewer from starting. What the viewer logs goes to <paramref name="logs"/>, if given.
    /// </summary>
    public static async Task<ViewerHost> StartAsync(string? startupFile = null, LogCollector? logs = null)
    {
        var session = new ViewerSession();
        if (startupFile is not null)
            session.TryLoadStartupModel(startupFile, out _);

        // Port 0 asks the system for any free port.
        var app = Program.CreateApp(session, "http://127.0.0.1:0", builder =>
        {
            if (logs is not null)
                builder.Logging.AddProvider(logs);
        });
        await app.StartAsync();
        return new ViewerHost(app);
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();
}
