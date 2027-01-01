using System.Text.Json;
using StateMaker.Viewer.Editing;

namespace StateMaker.Viewer;

/// <summary>What the page shows: the rules of the build file, or the state machine.</summary>
public enum ViewerView
{
    Machine,
    Rules,
}

/// <summary>
/// A build definition file loaded in the viewer. Limits missing from the file are filled in
/// here and not in the library, because the console must keep building without limits.
/// </summary>
public sealed class BuildFile
{
    public const int DefaultMaxStates = 100;
    public const int DefaultMaxDepth = 50;

    /// <summary>The most states the viewer builds. A build file cannot raise this.</summary>
    public const int AbsoluteMaxStates = 1000;

    private BuildFile(string fileName, State initialState, IReadOnlyList<DeclarativeRule> rules, BuilderConfig config,
        BuildDocument document)
    {
        Document = document;
        FileName = fileName;
        InitialState = initialState;
        Rules = rules;
        ExplorationStrategy = config.ExplorationStrategy;
        IsExplorationStrategyDefault = document.GetConfiguration().ExplorationStrategy is null;
        MaxStates = Math.Min(config.MaxStates ?? DefaultMaxStates, AbsoluteMaxStates);
        IsMaxStatesDefault = config.MaxStates is null;
        IsMaxStatesCapped = config.MaxStates > AbsoluteMaxStates;
        MaxDepth = config.MaxDepth ?? DefaultMaxDepth;
        IsMaxDepthDefault = config.MaxDepth is null;
    }

    public string FileName { get; private set; }

    /// <summary>The JSON of the file, with everything that the editors must keep.</summary>
    public BuildDocument Document { get; }

    public State InitialState { get; }
    public IReadOnlyList<DeclarativeRule> Rules { get; }
    public ExplorationStrategy ExplorationStrategy { get; }
    public int MaxStates { get; }
    public int MaxDepth { get; }

    /// <summary>True when the file does not set the limit, so the viewer's default is used.</summary>
    public bool IsMaxStatesDefault { get; }

    /// <inheritdoc cref="IsMaxStatesDefault"/>
    public bool IsMaxDepthDefault { get; }

    /// <summary>True when the file asks for more than <see cref="AbsoluteMaxStates"/>, which is
    /// then used instead.</summary>
    public bool IsMaxStatesCapped { get; }

    /// <summary>True when the file does not set the strategy, so the library's default is used.</summary>
    public bool IsExplorationStrategyDefault { get; }

    /// <summary>The configuration for a build, with the viewer's defaults and maximum applied.</summary>
    public BuilderConfig CreateConfig() => new()
    {
        MaxStates = MaxStates,
        MaxDepth = MaxDepth,
        ExplorationStrategy = ExplorationStrategy,
    };

    /// <summary>
    /// Says which limits cut a build of this file short, or returns null if none did. A limit
    /// set in the file is intended, so only the viewer's own limits come with a warning.
    /// </summary>
    public string? DescribeLimits(BuildResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var limits = new List<string>();
        var missingSettings = new List<string>();
        if (result.MaxStatesReached)
        {
            limits.Add(IsMaxStatesCapped
                ? $"the viewer's maximum of {MaxStates} states"
                : $"{Source(IsMaxStatesDefault)} limit of {MaxStates} {(MaxStates == 1 ? "state" : "states")}");
            if (IsMaxStatesDefault)
                missingSettings.Add("maxStates");
        }
        if (result.MaxDepthReached)
        {
            limits.Add($"{Source(IsMaxDepthDefault)} depth limit of {MaxDepth}");
            if (IsMaxDepthDefault)
                missingSettings.Add("maxDepth");
        }

        if (limits.Count == 0)
            return null;

        var notice = $"The build stopped at {string.Join(" and ", limits)}.";
        var isCapped = result.MaxStatesReached && IsMaxStatesCapped;
        if (missingSettings.Count > 0 || isCapped)
            notice += " The machine may be incomplete.";
        if (missingSettings.Count > 0)
            notice += $" To change this, set {string.Join(" and ", missingSettings)} in the build file.";
        if (isCapped)
            notice += " Use statemaker.console to build more states.";
        return notice;

        static string Source(bool isDefault) => isDefault ? "the default" : "the build file's";
    }

    /// <summary>
    /// Reads a build file. Throws <see cref="BuildFileLoadException"/> if the text is not a
    /// valid build definition, uses custom rules, sets a limit below 1, or has a rule that uses
    /// an undefined variable. The last two are checked here and not in the library, because the
    /// console must keep accepting them.
    /// </summary>
    public static BuildFile Parse(string fileName, string content)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(content);

        return Parse(fileName, content, () => BuildDocument.Parse(content));
    }

    /// <summary>A build file without variables, rules and settings.</summary>
    public static BuildFile CreateNew(string fileName) =>
        Parse(fileName, BuildDocument.Empty.ToJson(), () => BuildDocument.Empty);

    /// <summary>Returns the edited file, after the same checks as for a loaded one. Returns this
    /// file if the edit changes nothing.</summary>
    public BuildFile Edit(Func<BuildDocument, BuildDocument> edit)
    {
        ArgumentNullException.ThrowIfNull(edit);

        var edited = edit(Document);
        var content = edited.ToJson();
        return content == Document.ToJson() ? this : Parse(FileName, content, () => edited);
    }

    /// <summary>The same file under another name.</summary>
    public BuildFile WithFileName(string fileName)
    {
        var renamed = (BuildFile)MemberwiseClone();
        renamed.FileName = fileName;
        return renamed;
    }

    // The document is created after the checks, because it needs content that the loader accepts.
    private static BuildFile Parse(string fileName, string content, Func<BuildDocument> createDocument)
    {
        if (string.IsNullOrWhiteSpace(content))
            throw new BuildFileLoadException("The file is empty.");

        // Must come before the loader, which loads the DLL of a custom rule as it reads the file.
        if (HasCustomRule(content))
            throw new BuildFileLoadException(
                "Custom rules are not supported in the viewer. Use statemaker.console to build this file.");

        BuildDefinitionResult definition;
        try
        {
            definition = new BuildDefinitionLoader().LoadFromJson(content);
        }
        catch (JsonParseException ex)
        {
            throw new BuildFileLoadException(ex.Message, ex);
        }
        catch (InvalidOperationException ex)
        {
            throw new BuildFileLoadException($"The file is not a valid build file. {ex.Message}", ex);
        }
        catch (FormatException ex)
        {
            // The JSON library's own message does not say which value is wrong.
            throw new BuildFileLoadException(
                "The file is not a valid build file. 'maxStates' and 'maxDepth' must be whole numbers"
                + $" no larger than {int.MaxValue}.", ex);
        }

        var rules = definition.Rules.Cast<DeclarativeRule>().ToList();
        CheckLimit("maxStates", definition.Config.MaxStates);
        CheckLimit("maxDepth", definition.Config.MaxDepth);
        CheckVariables(definition.InitialState, rules);

        return new BuildFile(fileName, definition.InitialState, rules, definition.Config, createDocument());
    }

    private static void CheckLimit(string setting, int? value)
    {
        if (value < 1)
            throw new BuildFileLoadException($"'{setting}' must be 1 or more, but is {value}.");
    }

    // A variable may be set by any rule, also a later one: rules may depend on each other.
    private static void CheckVariables(State initialState, List<DeclarativeRule> rules)
    {
        var defined = new HashSet<string>(initialState.Variables.Keys, StringComparer.Ordinal);
        defined.UnionWith(rules.SelectMany(r => r.Transformations.Keys));

        foreach (var rule in rules)
        {
            foreach (var expression in rule.Transformations.Values.Prepend(rule.Condition))
            {
                // An expression with invalid syntax gives no names; the build reports it.
                var undefined = ExpressionReader.GetVariableNames(expression).FirstOrDefault(name => !defined.Contains(name));
                if (undefined is not null)
                {
                    throw new BuildFileLoadException(
                        $"Rule '{rule.GetName()}' uses the undefined variable '{undefined}' in '{expression}'."
                        + $" If you meant text, write it in single quotes: '{undefined}'.");
                }
            }
        }
    }

    // Returns false for JSON that is invalid or has another shape; the loader reports those.
    private static bool HasCustomRule(string content)
    {
        try
        {
            using var doc = JsonDocument.Parse(content);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("rules", out var rules)
                && rules.ValueKind == JsonValueKind.Array
                && rules.EnumerateArray().Any(IsCustomRule);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool IsCustomRule(JsonElement rule) =>
        rule.ValueKind == JsonValueKind.Object
        && rule.TryGetProperty("type", out var type)
        && type.ValueKind == JsonValueKind.String
        && string.Equals(type.GetString(), "custom", StringComparison.OrdinalIgnoreCase);
}
