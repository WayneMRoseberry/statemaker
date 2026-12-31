using System.Diagnostics;

namespace StateMaker.Viewer;

public static class Program
{
    public static int Main(string[] args)
    {
        if (!ViewerOptions.TryParse(args, out var options, out var error))
        {
            Console.Error.WriteLine($"Error: {error}");
            Console.Error.WriteLine();
            ViewerOptions.PrintUsage(Console.Error);
            return 1;
        }

        var session = new ViewerSession();
        if (options.ModelFilePath is not null
            && !session.TryLoadStartupModel(options.ModelFilePath, out var loadError))
        {
            // Keep going: the page shows the same error and lets the user load another file.
            Console.Error.WriteLine($"Error: {loadError}");
        }

        var url = $"http://localhost:{options.Port}";
        var app = CreateApp(session, url);

        app.Lifetime.ApplicationStarted.Register(() =>
        {
            Console.WriteLine($"StateMaker Viewer running at {url}");
            Console.WriteLine("Press Ctrl+C to stop.");
            if (!options.NoBrowser)
                OpenBrowser(url);
        });

        try
        {
            app.Run();
        }
        catch (IOException ex)
        {
            Console.Error.WriteLine($"Error: could not start the web server at {url}: {ex.Message}");
            return 1;
        }

        return 0;
    }

    /// <summary>
    /// Builds the viewer's web app: static page files plus the API endpoints.
    /// <paramref name="configure"/> lets tests change the builder before the app is built,
    /// for example to run the app on an in-memory test server.
    /// </summary>
    public static WebApplication CreateApp(ViewerSession session, string url,
        Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = AppContext.BaseDirectory,
            WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot"),
        });
        builder.Logging.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Warning);
        builder.WebHost.UseUrls(url);
        configure?.Invoke(builder);

        var app = builder.Build();
        app.UseDefaultFiles();
        app.UseStaticFiles(new StaticFileOptions
        {
            // Without this the browser may reuse a saved copy of the page or its scripts from
            // an earlier run (or an older viewer version) without asking the server.
            // "no-cache" makes it check every time; unchanged files still come back as 304.
            OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = "no-cache",
        });

        // API results change as models and filters are loaded; the browser must never reuse one.
        app.Use((context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
                context.Response.Headers.CacheControl = "no-store";
            return next(context);
        });

        app.MapGet("/api/graph", () => session.GetGraph());
        app.MapPost("/api/model", (LoadFileRequest request) => LoadFile(session, request, session.LoadModelFromJson));
        app.MapPost("/api/build-file", (LoadFileRequest request) => LoadFile(session, request, session.LoadBuildFile));
        app.MapPost("/api/build", () => Build(session));
        app.MapPost("/api/view", (SetViewRequest request) => SetView(session, request));
        app.MapPost("/api/filter", (LoadFileRequest request) => LoadFile(session, request, session.LoadFilter));
        app.MapPost("/api/filter/clear", () =>
        {
            session.ClearFilter();
            return session.GetGraph();
        });
        app.MapPost("/api/mode", (SetModeRequest request) => SetMode(session, request));
        app.MapGet("/api/export/mermaid", () => Export(session.ExportMermaid, "text/plain"));
        app.MapGet("/api/export/json", (string? scope) => ExportJson(session, scope));

        return app;
    }

    private static IResult LoadFile(ViewerSession session, LoadFileRequest request, Action<string, string> load)
    {
        if (string.IsNullOrEmpty(request.FileName) || request.Content is null)
            return Results.BadRequest(new ErrorResponse("The request must include a file name and its content."));

        try
        {
            load(request.FileName, request.Content);
            return Results.Ok(session.GetGraph());
        }
        catch (Exception ex) when (ex is ModelLoadException or FilterLoadException or BuildFileLoadException)
        {
            return Results.BadRequest(new ErrorResponse($"Could not load '{request.FileName}': {ex.Message}"));
        }
    }

    private static IResult Build(ViewerSession session)
    {
        try
        {
            session.Build();
            return Results.Ok(session.GetGraph());
        }
        catch (BuildFileLoadException ex)
        {
            return Results.BadRequest(new ErrorResponse(ex.Message));
        }
    }

    private static IResult SetView(ViewerSession session, SetViewRequest request)
    {
        if (!Enum.TryParse<ViewerView>(request.View, out var view) || !Enum.IsDefined(view))
            return Results.BadRequest(new ErrorResponse($"Unknown view '{request.View}'."));

        try
        {
            session.SetView(view);
            return Results.Ok(session.GetGraph());
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new ErrorResponse(ex.Message));
        }
    }

    private static IResult SetMode(ViewerSession session, SetModeRequest request)
    {
        if (!Enum.TryParse<ViewMode>(request.Mode, out var mode) || !Enum.IsDefined(mode))
            return Results.BadRequest(new ErrorResponse($"Unknown display mode '{request.Mode}'."));

        try
        {
            session.SetMode(mode);
            return Results.Ok(session.GetGraph());
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new ErrorResponse(ex.Message));
        }
    }

    private static IResult ExportJson(ViewerSession session, string? scope) => scope switch
    {
        "full" => Export(() => session.ExportJson(visibleOnly: false), "application/json"),
        "visible" => Export(() => session.ExportJson(visibleOnly: true), "application/json"),
        _ => Results.BadRequest(new ErrorResponse($"Unknown scope '{scope}'. Use 'full' or 'visible'.")),
    };

    private static IResult Export(Func<(string FileName, string Content)> export, string mimeType)
    {
        try
        {
            var (fileName, content) = export();
            return Results.File(System.Text.Encoding.UTF8.GetBytes(content), $"{mimeType}; charset=utf-8", fileName);
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new ErrorResponse(ex.Message));
        }
    }

    private static void OpenBrowser(string url)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException
            or PlatformNotSupportedException or FileNotFoundException)
        {
            Console.Error.WriteLine($"Could not open a browser ({ex.Message}). Open {url} manually.");
        }
    }
}
