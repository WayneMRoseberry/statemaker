using System.Text.Json;

namespace StateMaker.UITests.Helpers;

/// <summary>
/// What a build with the viewer's limits gives. The numbers were worked out without the product.
/// </summary>
public sealed record BuildOutcome(int StateCount, int TransitionCount, bool ReachesMaxStates = false,
    bool ReachesMaxDepth = false);

/// <summary>A rule as written in a build file.</summary>
public sealed record BuildRuleData(string Name, string Condition, IReadOnlyList<KeyValuePair<string, string>> Transformations);

/// <summary>What a valid build file contains. A limit is null when the file does not set it.</summary>
public sealed record BuildContent(IReadOnlyDictionary<string, object?> InitialState, IReadOnlyList<BuildRuleData> Rules,
    int? MaxStates, int? MaxDepth, string? ExplorationStrategy)
{
    /// <summary>Reads a valid file, straight from the JSON and not with the library.</summary>
    public static BuildContent Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var config = root.TryGetProperty("config", out var c) ? c : default;
        return new BuildContent(
            root.GetProperty("initialState").EnumerateObject()
                .ToDictionary(p => p.Name, p => MachineContent.ReadValue(p.Value)),
            root.GetProperty("rules").EnumerateArray().Select(ReadRule).ToList(),
            Setting("maxStates")?.GetInt32(), Setting("maxDepth")?.GetInt32(), Setting("explorationStrategy")?.GetString());

        JsonElement? Setting(string name) =>
            config.ValueKind == JsonValueKind.Object && config.TryGetProperty(name, out var value) ? value : null;
    }

    private static BuildRuleData ReadRule(JsonElement rule) => new(
        rule.GetProperty("name").GetString()!,
        rule.GetProperty("condition").GetString()!,
        rule.TryGetProperty("transformations", out var transformations)
            ? transformations.EnumerateObject().Select(p => KeyValuePair.Create(p.Name, p.Value.GetString()!)).ToList()
            : []);
}

/// <summary>
/// A build file used as test data, with the facts that tests compare the page to.
/// </summary>
/// <param name="FullPath">Where the file is.</param>
/// <param name="Content">What the file contains, or null when the viewer must refuse to load it.</param>
/// <param name="Outcome">What the build gives, or null when the file cannot be loaded or built.</param>
/// <param name="ExpectedError">For a file that cannot be loaded or built, a part of the message.</param>
public sealed record BuildFileData(string FullPath, BuildContent? Content, BuildOutcome? Outcome, string? ExpectedError)
{
    private static readonly int[] MaxStatesToTry = [1, 99, 100, 101, 999, 1000, 1001];
    private static readonly int[] MaxDepthsToTry = [1, 49, 50, 51];

    public string FileName => Path.GetFileName(FullPath);

    /// <summary>Whether the viewer must load the file. The build can still fail.</summary>
    public bool IsValid => Content is not null;

    public bool CanBeBuilt => Outcome is not null;

    /// <summary>Whether the machine that is built is large.</summary>
    public bool IsLarge => Outcome?.StateCount > MachineFile.LargestSmallMachine;

    public static BuildFileData Valid(string path, BuildOutcome outcome) =>
        new(path, BuildContent.Parse(File.ReadAllText(path)), outcome, null);

    /// <summary>A file that loads, but whose build fails.</summary>
    public static BuildFileData FailsWhenBuilt(string path, string expectedError) =>
        new(path, BuildContent.Parse(File.ReadAllText(path)), null, expectedError);

    public static BuildFileData Invalid(string path, string expectedError) => new(path, null, null, expectedError);

    /// <summary>One rule: builds two states.</summary>
    public static BuildFileData Simple { get; } = Valid(RepositorySample("simple-build.json"), new(2, 1));

    /// <summary>Stops at the default depth limit, with a large machine.</summary>
    public static BuildFileData Large { get; } =
        Valid(RepositorySample("large-build.json"), new(486, 914, ReachesMaxDepth: true));

    /// <summary>All build files for random tests, always in the same order.</summary>
    public static IReadOnlyList<BuildFileData> CreatePool(TestFiles files)
    {
        ArgumentNullException.ThrowIfNull(files);

        return
        [
            // Builds that end by themselves.
            Simple,
            Sample("build_cart_3options_select_buy.json", new(9, 10)),
            Sample("genbuild_5high_5deep_tree.json", new(26, 25)),
            Sample("genbuild_2branch_merge_10deep.json", new(29, 50)),
            files.BuildOfExactly100States(),
            files.BuildWithoutRules(),
            // Builds that reach a limit.
            Sample("build_loopback3_12deep.json", new(13, 21, ReachesMaxDepth: true)),
            Sample("build_loopchain_6chain_40states.json", new(40, 44, ReachesMaxStates: true)),
            Large,
            // The limits next to each boundary. The other limit is out of the way.
            files.BuildWithLimits(maxStates: null, maxDepth: 5000),
            .. MaxStatesToTry.Select(n => files.BuildWithLimits(maxStates: n, maxDepth: 5000)),
            files.BuildWithLimits(maxStates: 1000, maxDepth: null),
            .. MaxDepthsToTry.Select(n => files.BuildWithLimits(maxStates: 1000, maxDepth: n)),
            files.BuildWithLimits(maxStates: null, maxDepth: null),
            // Files that load and cannot be built.
            files.BuildWithBadExpression(),
            files.BuildWithConditionThatIsNotTrueOrFalse(),
            // Files that must be refused. The first one is a machine.
            Invalid(MachineFile.SamplePath("machine_20deep_linear.json"), "The file is not a valid build file."),
            files.BuildWithCustomRule(),
            .. Enum.GetValues<BuildFault>().Select(files.BuildWithFault),
        ];
    }

    private static BuildFileData Sample(string fileName, BuildOutcome outcome) =>
        Valid(MachineFile.SamplePath(fileName), outcome);

    private static string RepositorySample(string fileName) => Path.Combine(AppContext.BaseDirectory, "samples", fileName);
}
