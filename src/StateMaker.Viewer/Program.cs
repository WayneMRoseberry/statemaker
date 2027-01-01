using System.Diagnostics;
using Microsoft.Extensions.Logging.EventLog;
using StateMaker.Viewer.Editing;

namespace StateMaker.Viewer;

// The StateMaker library has a LogLevel of its own.
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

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
        // Only the viewer's own messages are shown from Information; those of ASP.NET from Warning.
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.Logging.AddFilter(ViewerLog.Category, LogLevel.Information);
        // On Windows, warnings also go to the system's event log by default. Files that a user
        // picked by mistake do not belong there.
        if (OperatingSystem.IsWindows())
            builder.Logging.AddFilter<EventLogLoggerProvider>(ViewerLog.Category, LogLevel.None);
        // Lets HandleExceptions log requests that ASP.NET refuses. It would do so silently.
        builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
        builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.MaxDepth = EditableJson.MaxDepth);
        builder.WebHost.UseUrls(url);
        configure?.Invoke(builder);

        var app = builder.Build();
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(ViewerLog.Category);
        app.Use((HttpContext context, RequestDelegate next) => HandleExceptions(context, next, logger));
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
        app.MapPost("/api/model", (LoadFileRequest request) =>
            LoadFile(session, logger, "load machine", request, session.LoadModelFromJson,
                graph => ViewerLog.MachineLoaded(logger, request.FileName, graph.TotalStateCount)));
        app.MapPost("/api/build-file", (LoadFileRequest request) =>
            LoadFile(session, logger, "load build file", request, session.LoadBuildFile,
                graph => ViewerLog.BuildFileLoaded(logger, request.FileName, graph.BuildFile?.Rules.Count ?? 0)));
        EditingEndpoints.Map(app, session, logger);
        app.MapPost("/api/build", () => Build(session, logger));
        app.MapPost("/api/view", (SetViewRequest request) => SetView(session, logger, request));
        app.MapPost("/api/filter", (LoadFileRequest request) =>
            LoadFile(session, logger, "load filter", request, session.LoadFilter,
                graph => ViewerLog.FilterLoaded(logger, request.FileName, graph.FilterRules?.Count ?? 0)));
        app.MapPost("/api/filter/clear", () =>
        {
            session.ClearFilter();
            ViewerLog.FilterCleared(logger, session.Mode);
            return session.GetGraph();
        });
        app.MapPost("/api/mode", (SetModeRequest request) => SetMode(session, logger, request));
        app.MapGet("/api/export/mermaid", () =>
            Export(session, logger, "Mermaid", session.ExportMermaid, visibleOnly: true, "text/plain"));
        app.MapGet("/api/export/json", (string? scope) => ExportJson(session, logger, scope));

        LogStartupFile(session, logger);
        return app;
    }

    // The command-line file is loaded before the app, and so the logger, exists.
    private static void LogStartupFile(ViewerSession session, ILogger logger)
    {
        var graph = session.GetGraph();
        if (graph.Error is not null)
            ViewerLog.RequestRefused(logger, "load command-line file", graph.Error);
        else if (graph.ModelFileName is not null)
            ViewerLog.MachineLoaded(logger, graph.ModelFileName, graph.TotalStateCount);
    }

    // Every exception that no endpoint expects ends here, so that each one is logged once: when
    // it goes on to ASP.NET, that logs it too.
    private static async Task HandleExceptions(HttpContext context, RequestDelegate next, ILogger logger)
    {
        var operation = $"{context.Request.Method} {context.Request.Path}";
        try
        {
            await next(context);
        }
        catch (BadHttpRequestException ex) when (!context.Response.HasStarted)
        {
            // For example a body that is not JSON. The page never sends one.
            ViewerLog.RequestRefused(logger, operation, ex.Message);
            context.Response.StatusCode = ex.StatusCode;
            await context.Response.WriteAsJsonAsync(new ErrorResponse(ex.Message));
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The browser closed the connection, for example because the page was refreshed.
        }
        catch (Exception ex)
        {
            ViewerLog.UnexpectedError(logger, ex, operation);
            if (context.Response.HasStarted)
            {
                // Too late for an error status; a cut connection tells the page something is wrong.
                context.Abort();
                return;
            }
            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(new ErrorResponse(
                "The viewer had an unexpected error. Its console shows the details."));
        }
    }

    internal static IResult Refuse(ILogger logger, string operation, string reason)
    {
        ViewerLog.RequestRefused(logger, operation, reason);
        return Results.BadRequest(new ErrorResponse(reason));
    }

    private static IResult LoadFile(ViewerSession session, ILogger logger, string operation,
        LoadFileRequest request, Action<string, string> load, Action<GraphDto> logLoaded)
    {
        if (string.IsNullOrEmpty(request.FileName) || request.Content is null)
            return Refuse(logger, operation, "The request must include a file name and its content.");

        try
        {
            load(request.FileName, request.Content);
        }
        catch (Exception ex) when (ex is ModelLoadException or FilterLoadException or BuildFileLoadException)
        {
            ViewerLog.FileRefused(logger, operation, request.FileName, ex.Message);
            return Results.BadRequest(new ErrorResponse($"Could not load '{request.FileName}': {ex.Message}"));
        }

        var graph = session.GetGraph();
        logLoaded(graph);
        return Results.Ok(graph);
    }

    private static IResult Build(ViewerSession session, ILogger logger)
    {
        var fileName = session.BuildFileName;
        var stopwatch = Stopwatch.StartNew();
        try
        {
            session.Build();
        }
        catch (BuildFileLoadException ex)
        {
            if (fileName is null)
                return Refuse(logger, "build", ex.Message);

            ViewerLog.FileRefused(logger, "build", fileName, ex.Message);
            return Results.BadRequest(new ErrorResponse(ex.Message));
        }

        var duration = stopwatch.ElapsedMilliseconds;
        var graph = session.GetGraph();
        ViewerLog.BuildFinished(logger, fileName, duration, graph.TotalStateCount, graph.TotalTransitionCount,
            graph.BuildNotice ?? "none.");
        if (graph.FilterNotAppliedReason is not null)
            ViewerLog.KeptFilterNotApplied(logger, graph.FilterFileName);
        return Results.Ok(graph);
    }

    private static IResult SetView(ViewerSession session, ILogger logger, SetViewRequest request)
    {
        const string Operation = "change view";
        if (!Enum.TryParse<ViewerView>(request.View, out var view) || !Enum.IsDefined(view))
            return Refuse(logger, Operation, $"Unknown view '{request.View}'.");

        try
        {
            session.SetView(view);
        }
        catch (InvalidOperationException ex)
        {
            return Refuse(logger, Operation, ex.Message);
        }

        ViewerLog.ViewSet(logger, view);
        return Results.Ok(session.GetGraph());
    }

    private static IResult SetMode(ViewerSession session, ILogger logger, SetModeRequest request)
    {
        const string Operation = "change display mode";
        if (!Enum.TryParse<ViewMode>(request.Mode, out var mode) || !Enum.IsDefined(mode))
            return Refuse(logger, Operation, $"Unknown display mode '{request.Mode}'.");

        try
        {
            session.SetMode(mode);
        }
        catch (InvalidOperationException ex)
        {
            return Refuse(logger, Operation, ex.Message);
        }

        ViewerLog.ModeSet(logger, mode);
        return Results.Ok(session.GetGraph());
    }

    private static IResult ExportJson(ViewerSession session, ILogger logger, string? scope)
    {
        if (scope is not ("full" or "visible"))
            return Refuse(logger, "create JSON file", $"Unknown scope '{scope}'. Use 'full' or 'visible'.");

        var visibleOnly = scope == "visible";
        return Export(session, logger, "JSON", () => session.ExportJson(visibleOnly), visibleOnly, "application/json");
    }

    private static IResult Export(ViewerSession session, ILogger logger, string format,
        Func<(string FileName, string Content)> export, bool visibleOnly, string mimeType)
    {
        string fileName, content;
        try
        {
            (fileName, content) = export();
        }
        catch (InvalidOperationException ex)
        {
            return Refuse(logger, $"create {format} file", ex.Message);
        }

        var graph = session.GetGraph();
        ViewerLog.FileCreated(logger, format, fileName, visibleOnly ? graph.VisibleStateCount : graph.TotalStateCount);
        return Results.File(System.Text.Encoding.UTF8.GetBytes(content), $"{mimeType}; charset=utf-8", fileName);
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
