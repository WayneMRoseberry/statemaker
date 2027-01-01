using System.Text.Json;
using System.Text.Json.Nodes;
using StateMaker.Viewer;

namespace StateMaker.UITests.Helpers.Oracles;

/// <summary>
/// A second viewer, without a page, for questions that would change what is loaded in the first
/// one: what another display mode shows, or what a build with other limits gives. So an oracle
/// has nothing to put back, and a walk goes on as if the oracle had not run.
/// </summary>
public sealed class OtherViewer
{
    // The limits that the viewer uses, as its usage guide gives them.
    private const int DefaultMaxStates = 100;
    private const int DefaultMaxDepth = 50;
    private const int LargestMaxStates = 1000;

    // Building a large machine takes a second, and a test can build the same file many times.
    private readonly Dictionary<(string Path, int? MaxStates, int? MaxDepth), MachineContent> _raised = new();
    private readonly Dictionary<string, (MachineContent, MachineContent)> _builtTwice = new();
    private readonly Dictionary<string, MachineContent> _builtByLibrary = new();

    private ViewerSession _session = new();
    private object? _source;
    private FilterFileData? _filter;

    /// <summary>What a display mode shows for the machine and the filter that are loaded.</summary>
    public GraphDto Show(SessionRecord session, ViewMode mode)
    {
        Load(session);
        _session.SetMode(mode);
        return GetGraph(_session);
    }

    /// <summary>What is shown after the filter is removed.</summary>
    public GraphDto ShowWithoutFilter(SessionRecord session)
    {
        Load(session);
        _session.ClearFilter();
        _filter = null;
        return GetGraph(_session);
    }

    /// <summary>The Mermaid file of what should be on screen, from a page that was never zoomed.</summary>
    public string ExportMermaid(SessionRecord session)
    {
        ArgumentNullException.ThrowIfNull(session);
        Show(session, session.Mode);
        return _session.ExportMermaid().Content;
    }

    public string ExportJson(SessionRecord session, bool visibleOnly)
    {
        ArgumentNullException.ThrowIfNull(session);
        Show(session, session.Mode);
        return _session.ExportJson(visibleOnly).Content;
    }

    /// <summary>What is shown after a machine file is loaded in a viewer with nothing else.</summary>
    public static GraphDto Open(string path)
    {
        var session = new ViewerSession();
        session.LoadModelFromJson(Path.GetFileName(path), File.ReadAllText(path));
        return GetGraph(session);
    }

    /// <summary>Builds a file two times, one after the other.</summary>
    public (MachineContent First, MachineContent Second) BuildTwice(BuildFileData file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (!_builtTwice.TryGetValue(file.FullPath, out var machines))
        {
            var session = new ViewerSession();
            session.LoadBuildFile(file.FileName, File.ReadAllText(file.FullPath));
            session.Build();
            var first = ReadMachine(session);
            session.Build();
            _builtTwice[file.FullPath] = machines = (first, ReadMachine(session));
        }
        return machines;
    }

    /// <summary>Builds a file with the library alone, with the limits that the viewer must use.</summary>
    public MachineContent BuildWithLibrary(BuildFileData file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (!_builtByLibrary.TryGetValue(file.FullPath, out var machine))
        {
            var definition = new BuildDefinitionLoader().LoadFromJson(File.ReadAllText(file.FullPath));
            (definition.Config.MaxStates, definition.Config.MaxDepth) = GetLimits(file);
            var built = new StateMachineBuilder().Build(definition.InitialState, definition.Rules, definition.Config);
            _builtByLibrary[file.FullPath] = machine = MachineContent.Parse(new JsonExporter().Export(built));
        }
        return machine;
    }

    /// <summary>The states that the library's path filter keeps for these matches.</summary>
    public IReadOnlyList<string> FindPathStates(SessionRecord session, IEnumerable<string> matches)
    {
        var machine = new JsonImporter().Import(ExportJson(session, visibleOnly: false));
        return new PathFilter(machine, matches.ToHashSet()).Filter().States.Keys.ToList();
    }

    /// <summary>The limits that the viewer must use for a file: its own, or the defaults, or the maximum.</summary>
    public static (int MaxStates, int MaxDepth) GetLimits(BuildFileData file)
    {
        var content = file?.Content ?? throw new ArgumentException("The build file is not valid.", nameof(file));
        return (Math.Min(content.MaxStates ?? DefaultMaxStates, LargestMaxStates), content.MaxDepth ?? DefaultMaxDepth);
    }

    public static bool CanRaiseStates(BuildFileData file) => GetLimits(file).MaxStates < LargestMaxStates;

    /// <summary>Builds a file after doubling one or both of its limits, as far as the viewer allows.</summary>
    public MachineContent BuildWithRaisedLimits(BuildFileData file, bool raiseStates, bool raiseDepth)
    {
        ArgumentNullException.ThrowIfNull(file);
        var (states, depth) = GetLimits(file);
        int? maxStates = raiseStates ? Math.Min(states * 2, LargestMaxStates) : null;
        int? maxDepth = raiseDepth ? depth * 2 : null;
        var key = (file.FullPath, maxStates, maxDepth);
        if (!_raised.TryGetValue(key, out var machine))
        {
            var json = JsonNode.Parse(File.ReadAllText(file.FullPath))!.AsObject();
            if (json["config"] is not JsonObject config)
                json["config"] = config = new JsonObject();
            if (maxStates is not null)
                config["maxStates"] = maxStates;
            if (maxDepth is not null)
                config["maxDepth"] = maxDepth;
            var session = new ViewerSession();
            session.LoadBuildFile(file.FileName, json.ToJsonString());
            session.Build();
            _raised[key] = machine = ReadMachine(session);
        }
        return machine;
    }

    // Loads the same files as the first viewer, unless they are there from the last question.
    private void Load(SessionRecord session)
    {
        ArgumentNullException.ThrowIfNull(session);
        // The content is part of it, because a test can write another file to the same path.
        object source = session.IsBuilt ? session.BuildFile! : session.MachineFile
            ?? throw new InvalidOperationException("There is no machine.");
        if (!source.Equals(_source))
        {
            _session = new ViewerSession();
            if (session.IsBuilt)
            {
                _session.LoadBuildFile(session.BuildFile!.FileName, File.ReadAllText(session.BuildFile.FullPath));
                _session.Build();
            }
            else
            {
                _session.LoadModelFromJson(session.MachineFile!.FileName, File.ReadAllText(session.MachineFile.FullPath));
            }
            (_source, _filter) = (source, null);
        }

        if (session.Filter is null && _filter is not null)
            _session.ClearFilter();
        else if (session.Filter is not null && session.Filter != _filter)
            _session.LoadFilter(session.Filter.FileName, File.ReadAllText(session.Filter.FullPath));
        _filter = session.Filter;
    }

    private static MachineContent ReadMachine(ViewerSession session) =>
        MachineContent.Parse(session.ExportJson(visibleOnly: false).Content);

    // Through JSON, as the page gets it.
    private static GraphDto GetGraph(ViewerSession session) =>
        JsonSerializer.Deserialize<GraphDto>(JsonSerializer.Serialize(session.GetGraph(), JsonSerializerOptions.Web), JsonSerializerOptions.Web)!;
}
