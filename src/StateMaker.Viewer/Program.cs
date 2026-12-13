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
        if (options.ModelFilePath is not null)
        {
            try
            {
                session.LoadModelFromFile(options.ModelFilePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                or InvalidOperationException or JsonParseException or KeyNotFoundException
                or StateDoesNotExistException or System.Text.Json.JsonException)
            {
                Console.Error.WriteLine($"Error loading '{options.ModelFilePath}': {ex.Message}");
            }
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

    private static WebApplication CreateApp(ViewerSession session, string url)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = AppContext.BaseDirectory,
            WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot"),
        });
        builder.Logging.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Warning);
        builder.WebHost.UseUrls(url);

        var app = builder.Build();
        app.UseDefaultFiles();
        app.UseStaticFiles();

        app.MapGet("/api/graph", () => session.GetGraph());

        return app;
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
