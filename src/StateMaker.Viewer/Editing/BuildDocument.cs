using System.Globalization;
using System.Text.Json.Nodes;

namespace StateMaker.Viewer.Editing;

/// <summary>
/// The JSON of a build file. It cannot be changed: an edit returns a new document, and a refused
/// edit throws <see cref="EditException"/>. Everything that was not edited is kept, including
/// unknown properties and the spelling of expressions.
/// </summary>
public sealed class BuildDocument
{
    private const string InitialStateProperty = "initialState";
    private const string RulesProperty = "rules";
    private const string NameProperty = "name";
    private const string TransformationsProperty = "transformations";
    private const string ConfigProperty = "config";
    private const string MaxStatesProperty = "maxStates";
    private const string MaxDepthProperty = "maxDepth";
    private const string StrategyProperty = "explorationStrategy";

    private readonly JsonObject _root;

    // Whether the file had a config before any edit. Only then may an empty one stay.
    private readonly bool _fileHasConfig;

    private BuildDocument(JsonObject root, bool fileHasConfig)
    {
        _root = root;
        _fileHasConfig = fileHasConfig;
    }

    /// <summary>A build file without variables, rules and settings.</summary>
    public static BuildDocument Empty { get; } = new(
        new JsonObject { [InitialStateProperty] = new JsonObject(), [RulesProperty] = new JsonArray() },
        fileHasConfig: false);

    /// <summary>Call only with JSON that <see cref="BuildDefinitionLoader"/> accepts, without
    /// custom rules.</summary>
    public static BuildDocument Parse(string json)
    {
        var root = EditableJson.Read(json);
        return new BuildDocument(root, root.ContainsKey(ConfigProperty));
    }

    public string ToJson() => EditableJson.Write(_root);

    private static JsonObject InitialState(JsonObject root) => (JsonObject)root[InitialStateProperty]!;

    private static JsonArray Rules(JsonObject root) => (JsonArray)root[RulesProperty]!;

    // Reading

    public IReadOnlyList<BuildRuleModel> GetRules() =>
        Rules(_root).Select(rule => new BuildRuleModel(
            GetName(rule!),
            ExpressionReader.ReadCondition(GetCondition(rule!)).Condition,
            GetTransformations(rule!).Select(t => ExpressionReader.ReadChange(t.Key, t.Value)).ToList())).ToList();

    public IReadOnlyList<NamedValue> GetInitialState() =>
        InitialState(_root).Select(v => EditableJson.ReadValue(v.Key, v.Value)).ToList();

    /// <summary>The variables that rules can use: first those of the initial state, and then
    /// those that only rules set.</summary>
    public IReadOnlyList<KnownVariable> GetKnownVariables()
    {
        var known = GetInitialState().Select(v => new KnownVariable(v.Name!, v.Value?.Kind, true)).ToList();
        var kinds = known.ToDictionary(v => v.Name, v => v.Kind);
        foreach (var change in GetRules().SelectMany(rule => rule.Changes!))
        {
            var name = change.Variable!;
            var index = known.FindIndex(v => v.Name == name);
            if (index >= 0 && known[index].HasStartingValue)
                continue;

            var kind = GetKind(change, kinds);
            if (index < 0)
                known.Add(new KnownVariable(name, kind, false));
            else if (known[index].Kind != kind)
                known[index] = known[index] with { Kind = null };
            kinds[name] = known[index < 0 ? ^1 : index].Kind;
        }
        return known;
    }

    public ConfigurationModel GetConfiguration()
    {
        var config = _root[ConfigProperty];
        return new ConfigurationModel(
            config?[MaxStatesProperty]?.ToString(),
            config?[MaxDepthProperty]?.ToString(),
            config?[StrategyProperty]?.ToString());
    }

    // Rules

    /// <summary>Adds a rule at the end, and the variables that were introduced with it.</summary>
    public BuildDocument AddRule(BuildRuleModel rule, IReadOnlyList<NewVariable>? newVariables = null) =>
        Edit(root => SubmitRule(root, null, rule, newVariables));

    /// <summary>Changes a rule. Whatever the submitted rule leaves as it was is not rewritten.</summary>
    public BuildDocument ChangeRule(int position, BuildRuleModel rule, IReadOnlyList<NewVariable>? newVariables = null) =>
        Edit(root => SubmitRule(root, position, rule, newVariables));

    public BuildDocument DeleteRule(int position) =>
        Edit(root => Rules(root).Remove(GetRule(root, position)));

    /// <summary>Places a copy after the rule.</summary>
    public BuildDocument DuplicateRule(int position) =>
        Edit(root =>
        {
            var copy = GetRule(root, position).DeepClone();
            copy[NameProperty] = GetName(copy) + " copy";
            Rules(root).Insert(position + 1, copy);
        });

    /// <summary>Moves a rule to another position in the list.</summary>
    public BuildDocument MoveRule(int position, int newPosition) =>
        Edit(root =>
        {
            var rule = GetRule(root, position);
            if (newPosition < 0 || newPosition >= Rules(root).Count)
                throw new EditException("The rule cannot be moved any further.");
            Rules(root).RemoveAt(position);
            Rules(root).Insert(newPosition, rule);
        });

    // Variables of the initial state

    public BuildDocument AddVariable(string? name, EditorValue? value) =>
        Edit(root =>
        {
            JsonNode? created = null;
            EditException.RunAll(
                () => CheckNewName(name),
                () => created = EditableJson.CreateValue(value, "value"));
            InitialState(root)[name!] = created;
        });

    public BuildDocument ChangeVariable(string name, EditorValue? value) =>
        Edit(root =>
        {
            CheckIsInInitialState(name);
            InitialState(root)[name] = EditableJson.CreateValue(value, "value");
        });

    /// <summary>Renames a variable in the initial state and in every rule. Refused if advanced
    /// text uses it, because that is not rewritten.</summary>
    public BuildDocument RenameVariable(string name, string? newName)
    {
        CheckIsInInitialState(name);
        if (name == newName)
            return this;
        CheckNewName(newName);

        var blocking = Rules(_root).Where(rule => UsesInAdvancedText(rule!, name)).Select(rule => GetName(rule!)).ToList();
        if (blocking.Count > 0)
        {
            throw new EditException(
                $"'{name}' cannot be renamed, because {ListRules(blocking)} it in advanced text."
                + " Change the advanced text first.", "name");
        }

        return Edit(root =>
        {
            Rename(InitialState(root), name, newName!);
            foreach (var rule in Rules(root))
                RenameInRule((JsonObject)rule!, name, newName!);
        });
    }

    /// <summary>Refused if a rule uses the variable and no rule sets it.</summary>
    public BuildDocument DeleteVariable(string name) =>
        Edit(root =>
        {
            CheckIsInInitialState(name);
            InitialState(root).Remove(name);
        });

    /// <summary>
    /// Checks a rule as the user submits it, with each error at its input. Returns the warnings.
    /// <paramref name="position"/> is null for a new rule.
    /// </summary>
    public IReadOnlyList<EditError> CheckRule(
        int? position, BuildRuleModel rule, IReadOnlyList<NewVariable>? newVariables = null)
    {
        ArgumentNullException.ThrowIfNull(rule);

        var root = (JsonObject)_root.DeepClone();
        SubmitRule(root, position, rule, newVariables);

        var defined = GetDefinedVariables(root);
        var unknown = GetVariableUses(rule)
            .Where(use => !defined.Contains(use.Name))
            .Select(use => new EditError(
                $"There is no variable '{use.Name}'. Add it as a new variable, or write it as text.", use.Input, use.Name))
            .ToList();
        if (unknown.Count > 0)
            throw new EditException(unknown);

        var warnings = new List<EditError>();
        if (GetNameWarning(position, rule.Name!) is { } nameWarning)
            warnings.Add(new EditError(nameWarning, "name"));
        foreach (var (i, variable) in (newVariables ?? []).Index())
        {
            if (CheckNewName(variable.Name) is { } warning)
                warnings.Add(new EditError(warning, $"newVariables[{i}].name"));
        }
        return warnings;
    }

    /// <summary>Warns if another rule has the same name, or returns null.</summary>
    public string? GetNameWarning(int? position, string name) =>
        Rules(_root).Index().Any(other => other.Index != position && GetName(other.Item!) == name)
            ? $"Another rule is also named '{name}'. Their transitions will have the same label."
            : null;

    /// <summary>
    /// Checks the name of a new variable. Returns a warning, or null if there is none.
    /// </summary>
    public string? CheckNewName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new EditException("Enter a name for the variable.", "name");

        // null and _stateId mean something else in expressions, and a saved machine uses
        // "attributes" for what a filter adds.
        if (name is "null" or FilterEngine.StateIdVariableName or "attributes")
            throw new EditException($"'{name}' has a special meaning. Use another name.", "name");

        var known = GetKnownVariables().Select(v => v.Name).ToList();
        if (known.Contains(name))
            throw new EditException($"There is already a variable named '{name}'. Use another name.", "name");

        ExpressionWriter.WriteName(name, "name");

        var similar = known.Find(other => string.Equals(other, name, StringComparison.OrdinalIgnoreCase));
        return similar is null
            ? null
            : $"There is also a variable named '{similar}'. Upper and lower case matter, so these are two variables.";
    }

    // Configuration

    /// <summary>Writes the settings that have a value and removes the others. The viewer's
    /// defaults are never written.</summary>
    public BuildDocument ChangeConfiguration(ConfigurationModel configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return Edit(root =>
        {
            var config = root[ConfigProperty] as JsonObject ?? [];
            SetOrRemove(config, MaxStatesProperty, ReadLimit(configuration.MaxStates, MaxStatesProperty));
            SetOrRemove(config, MaxDepthProperty, ReadLimit(configuration.MaxDepth, MaxDepthProperty));
            SetOrRemove(config, StrategyProperty, ReadStrategy(configuration.ExplorationStrategy));

            if (config.Count == 0 && !_fileHasConfig)
                root.Remove(ConfigProperty);
            else if (config.Parent is null)
                root[ConfigProperty] = config;
        });
    }

    private static JsonValue? ReadLimit(string? text, string input)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        if (!int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var limit) || limit < 1)
        {
            throw new EditException(
                string.Create(CultureInfo.InvariantCulture, $"Enter a whole number from 1 to {int.MaxValue}, or leave this empty."),
                input);
        }
        return JsonValue.Create(limit);
    }

    private static JsonValue? ReadStrategy(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        return text is "BreadthFirstSearch" or "DepthFirstSearch"
            ? JsonValue.Create(text)
            : throw new EditException("Choose a strategy from the list.", StrategyProperty);
    }

    private static void SetOrRemove(JsonObject config, string property, JsonValue? value)
    {
        if (value is null)
            config.Remove(property);
        else
            config[property] = value;
    }

    // Editing

    // Works on a copy, so a refusal halfway leaves nothing changed.
    private BuildDocument Edit(Action<JsonObject> edit)
    {
        var root = (JsonObject)_root.DeepClone();
        edit(root);
        CheckUndefinedVariables(root);
        return new BuildDocument(root, _fileHasConfig);
    }

    // Variables that were undefined before the edit are not the fault of the edit.
    private void CheckUndefinedVariables(JsonObject root)
    {
        var before = GetUndefinedVariables(_root).Select(use => use.Variable).ToHashSet();
        var undefined = GetUndefinedVariables(root).Where(use => !before.Contains(use.Variable)).ToList();
        if (undefined.Count == 0)
            return;

        var variable = undefined[0].Variable;
        var rules = undefined.Where(use => use.Variable == variable).Select(use => use.Rule).ToList();
        throw new EditException(
            $"The variable '{variable}' would not exist, because neither the initial state nor a rule sets it,"
            + $" but {ListRules(rules)} it.");
    }

    private static List<(string Variable, string Rule)> GetUndefinedVariables(JsonObject root)
    {
        var defined = GetDefinedVariables(root);
        return Rules(root)
            .SelectMany(rule => GetExpressions(rule!)
                .SelectMany(ExpressionReader.GetVariableNames)
                .Where(name => !defined.Contains(name))
                .Distinct()
                .Select(name => (name, GetName(rule!))))
            .ToList();
    }

    // For example "the rules 'A' and 'B' use".
    private static string ListRules(IReadOnlyList<string> names)
    {
        var quoted = names.Distinct().Select(name => $"'{name}'").ToList();
        return quoted.Count == 1
            ? $"the rule {quoted[0]} uses"
            : $"the rules {string.Join(", ", quoted.SkipLast(1))} and {quoted[^1]} use";
    }

    private void CheckIsInInitialState(string name)
    {
        if (!InitialState(_root).ContainsKey(name))
            throw new EditException($"There is no variable '{name}' in the initial state.");
    }

    private void AddNewVariables(JsonObject root, IReadOnlyList<NewVariable>? variables)
    {
        var added = new HashSet<string>();
        EditException.RunAll(variables ?? [], (variable, i) =>
        {
            var input = $"newVariables[{i}]";
            if (variable is null)
                throw new EditException("The new variable is missing.", input);
            EditableJson.WithInput(input, () => CheckNewName(variable.Name));
            if (!added.Add(variable.Name!))
                throw new EditException($"There is already a variable named '{variable.Name}'. Use another name.", $"{input}.name");

            // Without a starting value, the rule itself introduces the variable.
            if (variable.Value is not null)
                InitialState(root)[variable.Name!] = EditableJson.CreateValue(variable.Value, $"{input}.value");
            return true;
        });
    }

    private void SubmitRule(JsonObject root, int? position, BuildRuleModel rule, IReadOnlyList<NewVariable>? newVariables)
    {
        var target = position is { } existing ? GetRule(root, existing) : [];
        EditException.RunAll(
            () => AddNewVariables(root, newVariables),
            () => SetRule(target, rule));
        if (position is null)
            Rules(root).Add((JsonNode)target);
    }

    private static HashSet<string> GetDefinedVariables(JsonObject root) =>
        InitialState(root).Select(v => v.Key)
            .Concat(Rules(root).SelectMany(rule => GetTransformations(rule!).Select(t => t.Key)))
            .ToHashSet();

    // Every place where a submitted rule uses a variable.
    private static IEnumerable<(string Input, string Name)> GetVariableUses(BuildRuleModel rule)
    {
        var uses = rule.Condition!.Group is { } group
            ? GetVariableUses(group, "condition.group")
            : GetVariableUses(rule.Condition.AdvancedText!, "condition.advancedText");
        return uses.Concat((rule.Changes ?? []).SelectMany((change, i) => change.Action switch
        {
            ChangeAction.Copy => [($"changes[{i}].source", change.Source!)],
            ChangeAction.Calculate when change.Operand!.Variable is { } second =>
                [($"changes[{i}].source", change.Source!), ($"changes[{i}].operand", second)],
            ChangeAction.Calculate => [($"changes[{i}].source", change.Source!)],
            ChangeAction.Advanced => GetVariableUses(change.AdvancedText!, $"changes[{i}].advancedText"),
            _ => Array.Empty<(string, string)>(),
        }));
    }

    private static IEnumerable<(string Input, string Name)> GetVariableUses(ConditionItem item, string input) => item switch
    {
        ConditionGroup group => group.Items!.SelectMany((child, i) => GetVariableUses(child, $"{input}.items[{i}]")),
        ConditionRow { Value.Variable: { } second } row => [($"{input}.variable", row.Variable!), ($"{input}.value", second)],
        _ => [($"{input}.variable", ((ConditionRow)item).Variable!)],
    };

    private static IEnumerable<(string Input, string Name)> GetVariableUses(string expression, string input) =>
        ExpressionReader.GetVariableNames(expression).Distinct().Select(name => (input, name));

    private static JsonObject GetRule(JsonObject root, int position) =>
        position >= 0 && position < Rules(root).Count
            ? (JsonObject)Rules(root)[position]!
            : throw new EditException("This rule is no longer in the build file.");

    private static string GetName(JsonNode rule) => rule[NameProperty]!.GetValue<string>();

    private static string GetCondition(JsonNode rule) => rule[EditableJson.ConditionProperty]!.GetValue<string>();

    private static IEnumerable<KeyValuePair<string, string>> GetTransformations(JsonNode rule) =>
        rule[TransformationsProperty] is JsonObject transformations
            ? transformations.Select(t => KeyValuePair.Create(t.Key, t.Value!.GetValue<string>()))
            : [];

    private static IEnumerable<string> GetExpressions(JsonNode rule) =>
        GetTransformations(rule).Select(t => t.Value).Prepend(GetCondition(rule));

    private static void SetRule(JsonObject target, BuildRuleModel rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        EditException.RunAll(
            () => SetName(target, rule.Name),
            () => EditableJson.SetCondition(target, rule.Condition, EditableJson.ConditionProperty),
            () => SetChanges(target, rule.Changes ?? []));
    }

    private static void SetName(JsonObject target, string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new EditException("Enter a name for the rule.", "name");
        target[NameProperty] = name;
    }

    private static void SetChanges(JsonObject target, IReadOnlyList<ChangeModel> submitted)
    {
        var original = GetTransformations(target).ToDictionary();
        var changes = CreateTransformations(submitted, original);
        // Without changes, a rule needs no property for them, but may have one.
        if (changes.Count > 0 || original.Count > 0)
            target[TransformationsProperty] = changes;
    }

    private static JsonObject CreateTransformations(
        IReadOnlyList<ChangeModel> changes, Dictionary<string, string> original)
    {
        var created = new JsonObject();
        EditException.RunAll(changes, (change, i) =>
        {
            var input = $"changes[{i}]";
            if (change is null)
                throw new EditException("The change is missing.", input);
            var written = change.Variable is { } variable
                && original.TryGetValue(variable, out var text)
                && ExpressionReader.ReadChange(variable, text) == WithoutUnusedParts(change)
                    ? text
                    : EditableJson.WithInput(input, () => ExpressionWriter.WriteChange(change));
            if (!created.TryAdd(change.Variable!, written))
                throw new EditException($"This rule already changes '{change.Variable}'. Choose another variable.", $"{input}.variable");
            return true;
        });
        return created;
    }

    private static ChangeModel WithoutUnusedParts(ChangeModel change)
    {
        var used = new ChangeModel(change.Variable, change.Action);
        return change.Action switch
        {
            ChangeAction.Set => used with { Value = change.Value },
            ChangeAction.Copy => used with { Source = change.Source },
            ChangeAction.Calculate => used with { Source = change.Source, Operation = change.Operation, Operand = change.Operand },
            _ => used with { AdvancedText = change.AdvancedText },
        };
    }

    private static EditorValueKind? GetKind(ChangeModel change, Dictionary<string, EditorValueKind?> kinds) => change switch
    {
        { Action: ChangeAction.Set } => change.Value!.Kind,
        { Action: ChangeAction.Copy } => kinds.GetValueOrDefault(change.Source!),
        // Two variables joined by plus can also be text.
        { Action: ChangeAction.Calculate, Operation: Operation.Plus, Operand.Variable: not null } => null,
        { Action: ChangeAction.Calculate } => EditorValueKind.Number,
        _ => null,
    };

    // Renaming

    private static bool UsesInAdvancedText(JsonNode rule, string name) =>
        (ExpressionReader.ReadCondition(GetCondition(rule)).Condition.AdvancedText is { } condition && Uses(condition, name))
        || GetTransformations(rule).Any(t =>
            ExpressionReader.ReadChange(t.Key, t.Value).AdvancedText is { } text && Uses(text, name));

    private static bool Uses(string expression, string name) =>
        ExpressionReader.GetVariableNames(expression).Contains(name);

    // Rewrites only the expressions that use the variable.
    private static void RenameInRule(JsonObject rule, string name, string newName)
    {
        var condition = GetCondition(rule);
        if (Uses(condition, name))
        {
            var group = (ConditionGroup)Rename(ExpressionReader.ReadCondition(condition).Condition.Group!, name, newName);
            rule[EditableJson.ConditionProperty] = ExpressionWriter.WriteCondition(ConditionModel.FromGroup(group));
        }

        if (rule[TransformationsProperty] is not JsonObject transformations)
            return;
        foreach (var (variable, expression) in GetTransformations(rule).ToList())
        {
            if (Uses(expression, name))
            {
                var change = ExpressionReader.ReadChange(variable, expression);
                transformations[variable] = ExpressionWriter.WriteChange(change with
                {
                    Source = Rename(change.Source, name, newName),
                    Operand = Rename(change.Operand, name, newName),
                });
            }
        }
        if (transformations.ContainsKey(name))
            Rename(transformations, name, newName);
    }

    // Keeps the position of the property.
    private static void Rename(JsonObject target, string name, string newName)
    {
        var index = target.IndexOf(name);
        var value = target[index];
        target.RemoveAt(index);
        target.Insert(index, newName, value);
    }

    private static ConditionItem Rename(ConditionItem item, string name, string newName) => item switch
    {
        ConditionRow row => row with
        {
            Variable = Rename(row.Variable, name, newName),
            Value = Rename(row.Value, name, newName),
        },
        _ => (ConditionGroup)item with
        {
            Items = ((ConditionGroup)item).Items!.Select(i => Rename(i, name, newName)).ToList(),
        },
    };

    private static Operand? Rename(Operand? operand, string name, string newName) =>
        operand?.Variable == name ? Operand.FromVariable(newName) : operand;

    private static string? Rename(string? variable, string name, string newName) =>
        variable == name ? newName : variable;
}
