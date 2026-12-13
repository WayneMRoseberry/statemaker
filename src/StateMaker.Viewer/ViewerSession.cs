namespace StateMaker.Viewer;

/// <summary>
/// Holds the viewer's current state on the server and builds the graph sent to the browser.
/// All public members are thread-safe.
/// </summary>
public sealed class ViewerSession
{
    private readonly object _lock = new();
    private string? _originalJson;
    private string? _modelFileName;
    private StateMachine? _model;

    public string? ModelFileName
    {
        get { lock (_lock) { return _modelFileName; } }
    }

    /// <summary>The original JSON text of the loaded model, or null when no model is loaded.</summary>
    public string? OriginalJson
    {
        get { lock (_lock) { return _originalJson; } }
    }

    /// <summary>
    /// Reads and imports a state machine file. Throws if the file cannot be read or is not
    /// a valid state machine; the current model is kept in that case.
    /// </summary>
    public void LoadModelFromFile(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var content = File.ReadAllText(path);
        var model = new JsonImporter().Import(content);

        lock (_lock)
        {
            _originalJson = content;
            _modelFileName = Path.GetFileName(path);
            _model = model;
        }
    }

    /// <summary>Converts the current model into the data sent to the browser.</summary>
    public GraphDto GetGraph()
    {
        lock (_lock)
        {
            if (_model is null)
                return GraphDto.Empty;

            var states = _model.States
                .Select(kvp => new StateDto(
                    kvp.Key,
                    new Dictionary<string, object?>(kvp.Value.Variables),
                    new Dictionary<string, object?>(kvp.Value.Attributes),
                    IsStart: kvp.Key == _model.StartingStateId,
                    IsMatch: false))
                .ToList();

            var transitions = _model.Transitions
                .Select((t, i) => new TransitionDto($"e{i}", t.SourceStateId, t.TargetStateId, t.RuleName))
                .ToList();

            return new GraphDto(
                _modelFileName,
                states,
                transitions,
                VisibleStateCount: states.Count,
                TotalStateCount: states.Count,
                VisibleTransitionCount: transitions.Count,
                TotalTransitionCount: transitions.Count,
                MatchedCount: 0);
        }
    }
}
