namespace StateMaker.Viewer;

/// <summary>
/// Command-line options for the viewer: an optional model file, the web server port,
/// and whether to open a browser.
/// </summary>
public sealed class ViewerOptions
{
    public const int DefaultPort = 5000;

    public string? ModelFilePath { get; private set; }
    public int Port { get; private set; } = DefaultPort;
    public bool NoBrowser { get; private set; }

    /// <summary>
    /// Parses the command-line arguments. Returns false and sets <paramref name="error"/>
    /// when an argument is invalid.
    /// </summary>
    public static bool TryParse(IReadOnlyList<string> args, out ViewerOptions options, out string? error)
    {
        ArgumentNullException.ThrowIfNull(args);

        options = new ViewerOptions();
        error = null;

        for (int i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (arg == "--port")
            {
                if (i + 1 >= args.Count)
                {
                    error = "Option '--port' requires a value.";
                    return false;
                }

                var value = args[++i];
                if (!int.TryParse(value, System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture, out var port)
                    || port < 1 || port > 65535)
                {
                    error = $"Invalid port '{value}'. The port must be a number from 1 to 65535.";
                    return false;
                }

                options.Port = port;
            }
            else if (arg == "--no-browser")
            {
                options.NoBrowser = true;
            }
            else if (arg.StartsWith('-'))
            {
                error = $"Unknown option '{arg}'.";
                return false;
            }
            else if (options.ModelFilePath is null)
            {
                options.ModelFilePath = arg;
            }
            else
            {
                error = $"Unexpected argument '{arg}'. Only one model file can be given.";
                return false;
            }
        }

        return true;
    }

    public static void PrintUsage(TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);

        writer.WriteLine("Usage: StateMaker.Viewer [<state-machine-file>] [--port <n>] [--no-browser]");
        writer.WriteLine();
        writer.WriteLine("Arguments:");
        writer.WriteLine("  <state-machine-file>  State machine JSON file to show (optional).");
        writer.WriteLine();
        writer.WriteLine("Options:");
        writer.WriteLine($"  --port <n>            Web server port, 1-65535 (default {DefaultPort}).");
        writer.WriteLine("  --no-browser          Start the server without opening a browser.");
    }
}
