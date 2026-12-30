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
    private string? _startupError;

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
    /// Loads the model given on the command line. On failure, returns false and keeps the
    /// error so the page can show it (see <see cref="GraphDto.Error"/>) until a model loads.
    /// </summary>
    public bool TryLoadStartupModel(string path, out string? error)
    {
        try
        {
            LoadModelFromFile(path);
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is ModelLoadException or IOException
            or UnauthorizedAccessException or ArgumentException)
        {
            var reason = ex is FileNotFoundException or DirectoryNotFoundException
                ? "The file was not found."
                : ex.Message;
            error = $"Could not load '{path}': {reason}";
            lock (_lock)
            {
                _startupError = error;
            }
            return false;
        }
    }

    /// <summary>
    /// Reads and imports a state machine file. Throws if the file cannot be read, or
    /// <see cref="ModelLoadException"/> if it is not a valid state machine; the current
    /// model is kept in that case.
    /// </summary>
    public void LoadModelFromFile(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        LoadModelFromJson(Path.GetFileName(path), File.ReadAllText(path));
    }

    /// <summary>
    /// Imports a state machine from JSON text and makes it the current model. Throws
    /// <see cref="ModelLoadException"/> if the text is not a valid state machine; the
    /// current model is kept in that case.
    /// </summary>
    public void LoadModelFromJson(string fileName, string content)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(content);

        var model = ImportModel(content);

        // Every model load ends here, so anything tied to the previous model is reset here.
        lock (_lock)
        {
            _originalJson = content;
            _modelFileName = fileName;
            _model = model;
            _startupError = null;
        }
    }

    private static StateMachine ImportModel(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            throw new ModelLoadException("The file is empty.");

        StateMachine model;
        try
        {
            model = new JsonImporter().Import(content);
        }
        catch (JsonParseException ex)
        {
            throw new ModelLoadException(ex.Message, ex);
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException
            or StateDoesNotExistException)
        {
            // The importer reports a wrong JSON shape with a mix of its own and System.Text.Json
            // messages; the prefix tells the user what the detail means.
            throw new ModelLoadException($"The file is not a valid state machine. {ex.Message}", ex);
        }

        // The importer accepts transitions to states that do not exist, but they cannot be drawn.
        foreach (var t in model.Transitions)
        {
            foreach (var id in new[] { t.SourceStateId, t.TargetStateId })
            {
                if (!model.States.ContainsKey(id))
                    throw new ModelLoadException("The file is not a valid state machine. "
                        + $"Transition '{t.RuleName}' refers to state '{id}', which does not exist.");
            }
        }

        return model;
    }

    /// <summary>Converts the current model into the data sent to the browser.</summary>
    public GraphDto GetGraph()
    {
        lock (_lock)
        {
            if (_model is null)
                return GraphDto.Empty with { Error = _startupError };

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
                MatchedCount: 0,
                Error: _startupError);
        }
    }
}
