using StateMaker.Viewer.Editing;

namespace StateMaker.Viewer;

/// <summary>A file as it was saved: the name that the user chose, and its content.</summary>
public sealed record SavedContent(string FileName, string Content);

/// <summary>
/// Holds the viewer's current state on the server and builds the graph sent to the browser.
/// All public members are thread-safe.
/// </summary>
public sealed class ViewerSession
{
    private const string NewBuildFileName = "new-build.json";
    internal const string NewFilterFileName = "new-filter.json";

    private readonly object _lock = new();
    private readonly Func<State, IRule[], BuilderConfig, BuildResult> _build;
    private string? _originalJson;
    private string? _modelFileName;
    private StateMachine? _model;
    private string? _startupError;
    private FilterDefinition? _filter;
    private string? _filterFileName;
    private FilterDocument? _filterDocument;
    // The content of the filter when it was loaded, created or last saved, or null without one.
    private string? _savedFilterJson;
    // Why a filter that was kept after a build is not applied, or null.
    private string? _filterProblem;
    private bool _keepFilter;
    private IReadOnlyList<FilterRuleDto>? _filterRules;
    private ViewMode _mode = ViewMode.ShowAll;
    // The visible part of the model, or null when no filter is loaded (the whole model shows).
    private ViewFilterResult? _view;
    private BuildFile? _buildFile;
    // The content of the build file when it was loaded, created or last saved.
    private string? _savedBuildJson;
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
            _savedBuildJson = null;
            _loadCount++;
        }
    }

    /// <summary>
    /// Builds the loaded build file, makes the result the current model and unloads any filter,
    /// unless <see cref="KeepFilter"/> is on.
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
            // Saving during the build changes only the name. Two new files share their document, so
            // the document alone does not show that another file was created.
            if (_loadCount != loadCount || !ReferenceEquals(_buildFile!.Document, file.Document))
            {
                var reason = loadCount == _loadCount
                    ? "the build file was edited before it finished. Build again."
                    : "another file was loaded before it finished.";
                throw new BuildFileLoadException($"The build of '{file.FileName}' was discarded, because {reason}");
            }

            var (filterFileName, filterDocument, savedFilterJson) = (_filterFileName, _filterDocument, _savedFilterJson);
            var (filter, mode) = (_filter, _mode);
            SetModel(Path.GetFileNameWithoutExtension(_buildFile.FileName) + "-machine.json", json, model);
            if (_keepFilter && filter is not null)
                RestoreFilter(filterFileName!, filterDocument!, savedFilterJson!, filter, mode);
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

    /// <summary>Creates the build file with its edits, to be saved. Throws
    /// <see cref="EditException"/> if there is none.</summary>
    public string CreateBuildFileJson() => GetBuildDocument().ToJson();

    /// <summary>
    /// Records that the user saved the build file. <paramref name="content"/> is what was saved,
    /// because the user can make an edit while the save dialog is open: that edit is still unsaved.
    /// Throws <see cref="EditException"/> if there is no build file.
    /// </summary>
    public void RecordBuildFileSave(string fileName, string content)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(content);

        lock (_lock)
        {
            _buildFile = GetBuildFile().WithFileName(fileName);
            _buildFileDto = _buildFileDto! with { FileName = fileName };
            _savedBuildJson = content;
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
        _savedBuildJson = buildFile.Document.ToJson();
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

            EvaluatedFilter evaluated;
            try
            {
                evaluated = EvaluateFilter(_originalJson, FilterDefinitionLoader.LoadFromJson(content), NextFilterMode);
            }
            catch (InvalidOperationException ex)
            {
                throw new FilterLoadException($"The file is not a valid filter definition. {ex.Message}", ex);
            }
            catch (Exception ex) when (ex is JsonParseException or ExpressionEvaluationException)
            {
                throw new FilterLoadException(ex.Message, ex);
            }

            var document = FilterDocument.Parse(content);
            SetFilter(fileName, document, document.ToJson(), evaluated);
        }
    }

    /// <summary>
    /// Applies the rules of the filter editor, and the display mode with them. Without a
    /// <paramref name="mode"/>, a first filter starts as <see cref="ViewMode.Emphasize"/> and a
    /// later one keeps the current mode. <paramref name="saved"/> is set if the rules were saved
    /// in the editor before they are applied. Throws <see cref="EditException"/> if a rule is invalid
    /// or does not work on the machine; the previous filter and mode are kept in that case.
    /// </summary>
    public void ApplyFilter(bool isNew, IReadOnlyList<FilterRuleModel> rules, ViewMode? mode, SavedContent? saved = null)
    {
        lock (_lock)
        {
            var (fileName, document) = EditFilter(isNew, rules);
            var filter = FilterDefinitionLoader.LoadFromJson(document.ToJson());
            var problems = FilterChecker.GetProblems(_originalJson!, filter, rules, GetFilterVariables());
            if (problems.Count > 0)
                throw new EditException(problems.Select(p => new EditError(p.Reason, $"rules[{p.Position}].condition")).ToList());

            var savedJson = saved?.Content ?? (isNew ? FilterDocument.Empty.ToJson() : _savedFilterJson!);
            SetFilter(saved?.FileName ?? fileName, document, savedJson, EvaluateFilter(_originalJson!, filter, mode ?? NextFilterMode));
        }
    }

    /// <summary>Checks the rules of the filter editor without applying them. Returns warnings
    /// about variables that some states do not have.</summary>
    public IReadOnlyList<EditError> CheckFilter(bool isNew, IReadOnlyList<FilterRuleModel> rules)
    {
        lock (_lock)
        {
            EditFilter(isNew, rules);
            return FilterChecker.GetWarnings(rules, GetFilterVariables());
        }
    }

    /// <summary>Creates the file of the filter in the editor, without applying it. It does not
    /// have to work on the machine.</summary>
    public (string FileName, string Content) CreateFilterJson(bool isNew, IReadOnlyList<FilterRuleModel> rules)
    {
        lock (_lock)
        {
            var (fileName, document) = EditFilter(isNew, rules);
            return (fileName, document.ToJson());
        }
    }

    /// <summary>Records that the user saved the filter in use. Throws <see cref="EditException"/>
    /// if there is none.</summary>
    public void RecordFilterSave(SavedContent file)
    {
        ArgumentNullException.ThrowIfNull(file);

        lock (_lock)
        {
            if (_filter is null)
                throw new EditException("Apply or load a filter before saving it.");

            _filterFileName = file.FileName;
            _savedFilterJson = file.Content;
        }
    }

    /// <summary>Whether building keeps the filter and applies it to the new machine. Lasts until
    /// the viewer stops.</summary>
    public bool KeepFilter
    {
        get { lock (_lock) { return _keepFilter; } }
        set { lock (_lock) { _keepFilter = value; } }
    }

    // Call only while holding _lock.
    private (string FileName, FilterDocument Document) EditFilter(bool isNew, IReadOnlyList<FilterRuleModel> rules)
    {
        if (_model is null)
            throw new EditException("Build or load a state machine before editing a filter.");
        if (isNew)
            return (NewFilterFileName, FilterDocument.Empty.WithRules(rules));
        if (_filterDocument is null)
            throw new EditException("Create or load a filter before editing.");
        return (_filterFileName!, _filterDocument.WithRules(rules));
    }

    // Call only while holding _lock, with a model.
    private IReadOnlyList<FilterVariable> GetFilterVariables() =>
        FilterChecker.GetVariables(_model!, _buildFile?.Document);

    // The mode of a filter that comes without one. Call only while holding _lock.
    private ViewMode NextFilterMode => _filter is null ? ViewMode.Emphasize : _mode;

    private sealed record EvaluatedFilter(
        FilterDefinition Filter, ViewMode Mode, ViewFilterResult View, IReadOnlyList<int> RuleCounts);

    private static EvaluatedFilter EvaluateFilter(string modelJson, FilterDefinition filter, ViewMode mode)
    {
        var view = ViewFilter.Apply(modelJson, filter, ViewMode.Emphasize);
        // Show All does not evaluate the conditions, so the filter always runs once
        // above; a bad condition is then reported now and not on a later mode change.
        if (mode != ViewMode.Emphasize)
            view = ViewFilter.Apply(modelJson, filter, mode);
        return new EvaluatedFilter(filter, mode, view, ViewFilter.CountMatchesPerRule(modelJson, filter));
    }

    // Call only while holding _lock.
    private void SetFilter(string fileName, FilterDocument document, string savedJson, EvaluatedFilter evaluated)
    {
        _filter = evaluated.Filter;
        _filterFileName = fileName;
        _filterDocument = document;
        _savedFilterJson = savedJson;
        _filterRules = ToDto(evaluated.Filter, document, evaluated.RuleCounts);
        _filterProblem = null;
        _mode = evaluated.Mode;
        _view = evaluated.View;
    }

    // Puts the filter back after a build. If it does not work on the new machine, it stays
    // loaded with its mode, and the whole machine shows. Call only while holding _lock.
    private void RestoreFilter(
        string fileName, FilterDocument document, string savedJson, FilterDefinition filter, ViewMode mode)
    {
        var problems = FilterChecker.GetProblems(_originalJson!, filter, document.GetRules(), GetFilterVariables());
        if (problems.Count == 0)
        {
            SetFilter(fileName, document, savedJson, EvaluateFilter(_originalJson!, filter, mode));
            return;
        }

        _filter = filter;
        _filterFileName = fileName;
        _filterDocument = document;
        _savedFilterJson = savedJson;
        _filterRules = ToDto(filter, document, new int[filter.Filters.Count]);
        _filterProblem = $"Rule {problems[0].Position + 1}: {problems[0].Reason}";
        _mode = mode;
    }

    // Call only while holding _lock.
    private string? FilterNotAppliedReason => _filterProblem is null
        ? null
        : $"The filter '{_filterFileName}' is not applied. {_filterProblem}";

    private static List<FilterRuleDto> ToDto(FilterDefinition filter, FilterDocument document, IReadOnlyList<int> counts)
    {
        var models = document.GetRules();
        return filter.Filters
            .Select((rule, i) => new FilterRuleDto(rule.Condition, rule.Attributes, counts[i],
                new FilterRuleEditingDto(
                    models[i],
                    ExpressionReader.ReadCondition(rule.Condition).Reason,
                    ExpressionDescriber.DescribeCondition(models[i].Condition!))))
            .ToList();
    }

    /// <summary>
    /// Changes the display mode. Throws <see cref="InvalidOperationException"/> when the mode
    /// needs a filter and none is loaded, or when the filter does not work on the machine; the
    /// current mode is kept in that case.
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
            if (FilterNotAppliedReason is { } reason)
                throw new InvalidOperationException(reason);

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
        _filterDocument = null;
        _savedFilterJson = null;
        _filterProblem = null;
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

    // Call only while holding _lock.
    private bool HasUnsavedBuildChanges => _buildFile is not null && _buildFile.Document.ToJson() != _savedBuildJson;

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
                    KeepFilter = _keepFilter,
                    HasUnsavedBuildChanges = HasUnsavedBuildChanges,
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
                IsOutOfDate: _isOutOfDate,
                FilterNotAppliedReason: FilterNotAppliedReason,
                FilterVariables: GetFilterVariables(),
                KeepFilter: _keepFilter,
                HasUnsavedBuildChanges: HasUnsavedBuildChanges,
                HasUnsavedFilterChanges: _filterDocument is not null && _filterDocument.ToJson() != _savedFilterJson);
        }
    }
}
