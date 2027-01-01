using StateMaker.Viewer.Editing;

namespace StateMaker.Viewer;

/// <summary>
/// Holds the viewer's current state on the server and builds the graph sent to the browser.
/// All public members are thread-safe.
/// </summary>
public sealed class ViewerSession
{
    private const string NewBuildFileName = "new-build.json";

    private readonly object _lock = new();
    private readonly Func<State, IRule[], BuilderConfig, BuildResult> _build;
    private string? _originalJson;
    private string? _modelFileName;
    private StateMachine? _model;
    private string? _startupError;
    private FilterDefinition? _filter;
    private string? _filterFileName;
    private IReadOnlyList<FilterRuleDto>? _filterRules;
    private ViewMode _mode = ViewMode.ShowAll;
    // The visible part of the model, or null when no filter is loaded (the whole model shows).
    private ViewFilterResult? _view;
    private BuildFile? _buildFile;
    // Made once for each build file, because it parses every expression.
    private BuildFileDto? _buildFileDto;
    // Goes up when a file is loaded or created, but not when one is edited.
    private int _loadCount;
    // True when the build file was edited after the machine was built from it.
    private bool _isOutOfDate;
    private ViewerView _activeView = ViewerView.Machine;
    // Which limits cut the built machine short, or null.
    private string? _buildNotice;

    public ViewerSession()
        : this(new StateMachineBuilder().BuildWithReport)
    {
    }

    /// <summary>Uses another build function, so that tests can control when a build ends.</summary>
    public ViewerSession(Func<State, IRule[], BuilderConfig, BuildResult> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        _build = build;
    }

    public string? ModelFileName
    {
        get { lock (_lock) { return _modelFileName; } }
    }

    /// <summary>The original JSON text of the loaded model, or null when no model is loaded.</summary>
    public string? OriginalJson
    {
        get { lock (_lock) { return _originalJson; } }
    }

    public string? FilterFileName
    {
        get { lock (_lock) { return _filterFileName; } }
    }

    public string? BuildFileName
    {
        get { lock (_lock) { return _buildFile?.FileName; } }
    }

    public ViewMode Mode
    {
        get { lock (_lock) { return _mode; } }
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
    /// Imports a state machine from JSON text, makes it the current model and unloads any
    /// filter and build file. Throws <see cref="ModelLoadException"/> if the text is not a
    /// valid state machine; everything loaded is kept in that case.
    /// </summary>
    public void LoadModelFromJson(string fileName, string content)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(content);

        var model = ImportModel(content);

        lock (_lock)
        {
            SetModel(fileName, content, model);
            // This model does not come from the build file.
            _buildFile = null;
            _buildFileDto = null;
            _loadCount++;
        }
    }

    /// <summary>
    /// Builds the loaded build file, makes the result the current model and unloads any filter.
    /// Throws <see cref="BuildFileLoadException"/> if no build file is loaded or the build
    /// fails; everything loaded is kept in that case.
    /// </summary>
    public void Build()
    {
        BuildFile? file;
        int loadCount;
        lock (_lock)
        {
            file = _buildFile;
            loadCount = _loadCount;
        }
        if (file is null)
            throw new BuildFileLoadException("Load a build file before building.");

        // A build can take long, so it must not hold the lock: every other request needs it.
        BuildResult result;
        try
        {
            result = _build(file.InitialState, file.Rules.ToArray<IRule>(), file.CreateConfig());
        }
        catch (ExpressionEvaluationException ex)
        {
            throw new BuildFileLoadException($"Could not build '{file.FileName}': {ex.Message}", ex);
        }

        // From here on the machine is the same as one loaded from a file the console wrote.
        var json = new JsonExporter().Export(result.StateMachine);
        var model = ImportModel(json);

        lock (_lock)
        {
            if (!ReferenceEquals(_buildFile, file))
            {
                var reason = loadCount == _loadCount
                    ? "the build file was edited before it finished. Build again."
                    : "another file was loaded before it finished.";
                throw new BuildFileLoadException($"The build of '{file.FileName}' was discarded, because {reason}");
            }

            SetModel(Path.GetFileNameWithoutExtension(file.FileName) + "-machine.json", json, model);
            _buildNotice = file.DescribeLimits(result);
        }
    }

    // Every new model is stored here, so anything tied to the previous model is reset here.
    // Call only while holding _lock.
    private void SetModel(string fileName, string json, StateMachine model)
    {
        _originalJson = json;
        _modelFileName = fileName;
        _model = model;
        _startupError = null;
        _buildNotice = null;
        _isOutOfDate = false;
        _activeView = ViewerView.Machine;
        ResetFilter();
    }

    /// <summary>
    /// Loads a build file and shows its rules, without building it. Unloads the current model
    /// and filter. Throws <see cref="BuildFileLoadException"/> if <see cref="BuildFile.Parse"/>
    /// refuses the file; everything loaded is kept in that case.
    /// </summary>
    public void LoadBuildFile(string fileName, string content)
    {
        var buildFile = BuildFile.Parse(fileName, content);

        lock (_lock)
        {
            SetBuildFile(buildFile);
        }
    }

    /// <summary>Starts an empty build file and shows it. Like loading one, this unloads
    /// everything else.</summary>
    public void CreateBuildFile()
    {
        var buildFile = BuildFile.CreateNew(NewBuildFileName);

        lock (_lock)
        {
            SetBuildFile(buildFile);
        }
    }

    /// <summary>
    /// Edits the build file. A machine that was built from it is kept and marked as out of date.
    /// Throws <see cref="EditException"/> or <see cref="BuildFileLoadException"/> if the edit is
    /// refused; nothing changes in that case.
    /// </summary>
    public void EditBuildFile(Func<BuildDocument, BuildDocument> edit)
    {
        lock (_lock)
        {
            var edited = GetBuildFile().Edit(edit);
            if (ReferenceEquals(edited, _buildFile))
                return;

            _buildFile = edited;
            _buildFileDto = ToDto(edited);
            _isOutOfDate = _model is not null;
        }
    }

    /// <summary>Adds a rule from the rule editor, with the variables introduced there.</summary>
    public void AddRule(BuildRuleModel rule, IReadOnlyList<NewVariable>? newVariables = null) =>
        EditBuildFile(document =>
        {
            // Finds the same problems as the edit, but names the input of an unknown variable.
            document.CheckRule(null, rule, newVariables);
            return document.AddRule(rule, newVariables);
        });

    /// <summary>Changes a rule from the rule editor, and adds the variables introduced there.</summary>
    public void ChangeRule(int position, BuildRuleModel rule, IReadOnlyList<NewVariable>? newVariables = null) =>
        EditBuildFile(document =>
        {
            document.CheckRule(position, rule, newVariables);
            return document.ChangeRule(position, rule, newVariables);
        });

    /// <summary>The build file with its edits. Throws <see cref="EditException"/> if there is
    /// none.</summary>
    public BuildDocument GetBuildDocument()
    {
        lock (_lock)
        {
            return GetBuildFile().Document;
        }
    }

    // Call only while holding _lock.
    private BuildFile GetBuildFile() =>
        _buildFile ?? throw new EditException("Create or load a build file before editing.");

    // Call only while holding _lock.
    private void SetBuildFile(BuildFile buildFile)
    {
        _buildFile = buildFile;
        _buildFileDto = ToDto(buildFile);
        _loadCount++;
        _isOutOfDate = false;
        _activeView = ViewerView.Rules;
        _originalJson = null;
        _modelFileName = null;
        _model = null;
        _buildNotice = null;
        _startupError = null;
        ResetFilter();
    }

    /// <summary>
    /// Switches between the rules and the machine, and changes nothing else. Throws
    /// <see cref="InvalidOperationException"/> when there is nothing to show in the view; the
    /// current view is kept in that case.
    /// </summary>
    public void SetView(ViewerView view)
    {
        lock (_lock)
        {
            if (view == ViewerView.Rules && _buildFile is null)
                throw new InvalidOperationException("Load a build file to see its rules.");
            if (view == ViewerView.Machine && _model is null)
                throw new InvalidOperationException("Build or load a state machine to see it.");

            _activeView = view;
        }
    }

    /// <summary>
    /// Loads a filter definition and applies it. The first filter sets the mode to
    /// <see cref="ViewMode.Emphasize"/>; replacing a loaded filter keeps the current mode.
    /// Throws <see cref="FilterLoadException"/> if the filter is invalid or cannot be
    /// evaluated on the current model; the previous filter and mode are kept in that case.
    /// </summary>
    public void LoadFilter(string fileName, string content)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(content);

        lock (_lock)
        {
            if (_originalJson is null)
                throw new FilterLoadException("Load a model before loading a filter.");
            if (string.IsNullOrWhiteSpace(content))
                throw new FilterLoadException("The file is empty.");

            var mode = _filter is null ? ViewMode.Emphasize : _mode;
            FilterDefinition filter;
            ViewFilterResult view;
            IReadOnlyList<int> ruleCounts;
            try
            {
                filter = FilterDefinitionLoader.LoadFromJson(content);
                view = ViewFilter.Apply(_originalJson, filter, ViewMode.Emphasize);
                // Show All does not evaluate the conditions, so the filter always runs once
                // above; a bad condition is then reported now and not on a later mode change.
                if (mode != ViewMode.Emphasize)
                    view = ViewFilter.Apply(_originalJson, filter, mode);
                ruleCounts = ViewFilter.CountMatchesPerRule(_originalJson, filter);
            }
            catch (InvalidOperationException ex)
            {
                throw new FilterLoadException($"The file is not a valid filter definition. {ex.Message}", ex);
            }
            catch (Exception ex) when (ex is JsonParseException or ExpressionEvaluationException)
            {
                throw new FilterLoadException(ex.Message, ex);
            }

            _filter = filter;
            _filterFileName = fileName;
            _filterRules = filter.Filters
                .Select((rule, i) => new FilterRuleDto(rule.Condition, rule.Attributes, ruleCounts[i]))
                .ToList();
            _mode = mode;
            _view = view;
        }
    }

    /// <summary>
    /// Changes the display mode. Throws <see cref="InvalidOperationException"/> when the mode
    /// needs a filter and none is loaded; the current mode is kept in that case.
    /// </summary>
    public void SetMode(ViewMode mode)
    {
        lock (_lock)
        {
            if (_filter is null || _originalJson is null)
            {
                if (mode != ViewMode.ShowAll)
                    throw new InvalidOperationException("Load a filter before choosing a display mode.");
                return;
            }

            _view = ViewFilter.Apply(_originalJson, _filter, mode);
            _mode = mode;
        }
    }

    /// <summary>Unloads the filter and shows the whole model.</summary>
    public void ClearFilter()
    {
        lock (_lock)
        {
            ResetFilter();
        }
    }

    // Call only while holding _lock.
    private void ResetFilter()
    {
        _filter = null;
        _filterFileName = null;
        _filterRules = null;
        _mode = ViewMode.ShowAll;
        _view = null;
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

    /// <summary>
    /// Exports the visible part of the current model as Mermaid, showing what the screen shows:
    /// state IDs without variables, and matching states emphasized. Throws
    /// <see cref="InvalidOperationException"/> when nothing is visible.
    /// </summary>
    public (string FileName, string Content) ExportMermaid()
    {
        lock (_lock)
        {
            var visible = _view?.StateMachine ?? _model;
            if (visible is null || visible.States.Count == 0)
                throw new InvalidOperationException("There is nothing to save: no states are visible.");

            var exporter = new MermaidExporter(new MermaidExportOptions
            {
                StateIdLabelsOnly = true,
                OvalStates = true,
                QuoteRuleNames = true,
                // Empty in the modes that do not emphasize matches.
                EmphasizedStateIds = _view?.MatchingStateIds,
            });
            return (Path.GetFileNameWithoutExtension(_modelFileName) + ".mmd", exporter.Export(visible));
        }
    }

    /// <summary>
    /// Exports the current model as a state machine file. The full machine ignores the filter
    /// and has none of the attributes it adds; the visible part is what the screen shows, with
    /// those attributes. Throws <see cref="InvalidOperationException"/> when no model is loaded,
    /// or when only visible states are wanted and there are none.
    /// </summary>
    public (string FileName, string Content) ExportJson(bool visibleOnly)
    {
        lock (_lock)
        {
            if (_model is null)
                throw new InvalidOperationException("There is nothing to save: no state machine is loaded.");

            // Filters run on copies of the model, so _model never has their attributes.
            var machine = visibleOnly ? _view?.StateMachine ?? _model : _model;
            if (visibleOnly && machine.States.Count == 0)
                throw new InvalidOperationException("There is nothing to save: no states are visible.");

            var fileName = Path.GetFileNameWithoutExtension(_modelFileName)
                + (visibleOnly ? "-filtered.json" : ".json");
            return (fileName, new JsonExporter().Export(machine));
        }
    }

    private static BuildFileDto ToDto(BuildFile file)
    {
        var models = file.Document.GetRules();
        return new BuildFileDto(
            file.FileName,
            new Dictionary<string, object?>(file.InitialState.Variables),
            file.Rules
                .Select((rule, i) => new BuildRuleDto(
                    $"r{i}",
                    rule.GetName(),
                    rule.Condition,
                    rule.Transformations.Select(t => new TransformationDto(t.Key, t.Value)).ToList(),
                    ToEditingDto(file.Document, i, models[i], rule.Condition)))
                .ToList(),
            new LimitDto(file.MaxStates, file.IsMaxStatesDefault, file.IsMaxStatesCapped),
            new LimitDto(file.MaxDepth, file.IsMaxDepthDefault),
            new StrategyDto(
                file.ExplorationStrategy == ExplorationStrategy.DEPTHFIRSTSEARCH
                    ? "DepthFirstSearch"
                    : "BreadthFirstSearch",
                file.IsExplorationStrategyDefault),
            new BuildFileEditingDto(
                file.Document.GetInitialState(), file.Document.GetKnownVariables(), file.Document.GetConfiguration()));
    }

    private static BuildRuleEditingDto ToEditingDto(
        BuildDocument document, int position, BuildRuleModel rule, string condition) => new(
        rule,
        ExpressionReader.ReadCondition(condition).Reason,
        ExpressionDescriber.DescribeCondition(rule.Condition!),
        rule.Changes!.Select(ExpressionDescriber.DescribeChange).ToList(),
        document.GetNameWarning(position, rule.Name!));

    /// <summary>
    /// Converts the visible part of the current model, and the loaded build file, into the data
    /// sent to the browser.
    /// </summary>
    public GraphDto GetGraph()
    {
        lock (_lock)
        {
            if (_model is null)
            {
                return GraphDto.Empty with
                {
                    Error = _startupError,
                    View = _activeView.ToString(),
                    BuildFile = _buildFileDto,
                };
            }

            var visible = _view?.StateMachine ?? _model;

            var states = visible.States
                .Select(kvp => new StateDto(
                    kvp.Key,
                    new Dictionary<string, object?>(kvp.Value.Variables),
                    new Dictionary<string, object?>(kvp.Value.Attributes),
                    IsStart: kvp.Key == visible.StartingStateId,
                    IsMatch: _view?.MatchingStateIds.Contains(kvp.Key) ?? false))
                .ToList();

            var transitions = visible.Transitions
                .Select((t, i) => new TransitionDto($"e{i}", t.SourceStateId, t.TargetStateId, t.RuleName))
                .ToList();

            return new GraphDto(
                _modelFileName,
                states,
                transitions,
                VisibleStateCount: states.Count,
                TotalStateCount: _model.States.Count,
                VisibleTransitionCount: transitions.Count,
                TotalTransitionCount: _model.Transitions.Count,
                MatchedCount: _view?.MatchedCount ?? 0,
                FilterFileName: _filterFileName,
                Mode: _mode.ToString(),
                FilterRules: _filterRules,
                Error: _startupError,
                View: _activeView.ToString(),
                BuildFile: _buildFileDto,
                BuildNotice: _buildNotice,
                IsOutOfDate: _isOutOfDate);
        }
    }
}
