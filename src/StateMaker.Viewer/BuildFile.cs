using System.Text.Json;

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

    private BuildFile(string fileName, State initialState, IReadOnlyList<DeclarativeRule> rules, BuilderConfig config,
        bool isStrategyDefault)
    {
        FileName = fileName;
        InitialState = initialState;
        Rules = rules;
        ExplorationStrategy = config.ExplorationStrategy;
        IsExplorationStrategyDefault = isStrategyDefault;
        MaxStates = config.MaxStates ?? DefaultMaxStates;
        IsMaxStatesDefault = config.MaxStates is null;
        MaxDepth = config.MaxDepth ?? DefaultMaxDepth;
        IsMaxDepthDefault = config.MaxDepth is null;
    }

    public string FileName { get; }
    public State InitialState { get; }
    public IReadOnlyList<DeclarativeRule> Rules { get; }
    public ExplorationStrategy ExplorationStrategy { get; }
    public int MaxStates { get; }
    public int MaxDepth { get; }

    /// <summary>True when the file does not set the limit, so the viewer's default is used.</summary>
    public bool IsMaxStatesDefault { get; }

    /// <inheritdoc cref="IsMaxStatesDefault"/>
    public bool IsMaxDepthDefault { get; }

    /// <summary>True when the file does not set the strategy, so the library's default is used.</summary>
    public bool IsExplorationStrategyDefault { get; }

    /// <summary>
    /// Reads a build file. Throws <see cref="BuildFileLoadException"/> if the text is not a
    /// valid build definition or uses custom rules.
    /// </summary>
    public static BuildFile Parse(string fileName, string content)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(content);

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

        return new BuildFile(fileName, definition.InitialState,
            definition.Rules.Cast<DeclarativeRule>().ToList(), definition.Config, !SetsStrategy(content));
    }

    // The loader does not say whether the strategy came from the file. Call only with content
    // the loader has accepted.
    private static bool SetsStrategy(string content)
    {
        using var doc = JsonDocument.Parse(content);
        return doc.RootElement.TryGetProperty("config", out var config)
            && config.TryGetProperty("explorationStrategy", out _);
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
