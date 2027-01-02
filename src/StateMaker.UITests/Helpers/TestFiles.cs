namespace StateMaker.UITests.Helpers;

/// <summary>Everything that can be wrong with a build file, except a custom rule.</summary>
public enum BuildFault
{
    EmptyFile,
    InvalidJson,
    NoInitialState,
    NoRules,
    RuleWithoutName,
    RuleWithoutCondition,
    UnknownStrategy,
    MaxStatesNotWhole,
    MaxStatesZero,
    MaxStatesNegative,
    MaxDepthZero,
    MaxDepthNegative,
    UndefinedVariableInCondition,
    UndefinedVariableInTransformation,
}

/// <summary>
/// Creates test files in a temporary folder of its own, which is deleted when this is disposed.
/// </summary>
public sealed class TestFiles : IDisposable
{
    // The limits that the viewer uses, as its usage guide gives them.
    private const int DefaultMaxStates = 100;
    private const int DefaultMaxDepth = 50;
    private const int LargestMaxStates = 1000;

    private const string CountRule =
        """{ "name": "Count", "condition": "true", "transformations": { "count": "count + 1" } }""";

    private int _savedCount;

    public TestFiles()
    {
        Folder = Path.Combine(Path.GetTempPath(), $"statemaker-ui-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Folder);
    }

    public string Folder { get; }

    /// <summary>Creates a file and returns its path. A file with the same name is replaced.</summary>
    public string Write(string fileName, string content)
    {
        var path = Path.Combine(Folder, fileName);
        File.WriteAllText(path, content);
        return path;
    }

    /// <summary>Copies a machine file, to give it another name.</summary>
    public MachineFile CopyMachine(MachineFile machine, string fileName)
    {
        ArgumentNullException.ThrowIfNull(machine);
        return MachineFile.FromFile(Write(fileName, File.ReadAllText(machine.FullPath)));
    }

    /// <summary>A path for a file that the viewer saves. Files with the same name are kept apart.</summary>
    public string NewSavePath(string fileName)
    {
        var folder = Path.Combine(Folder, "saved", $"{++_savedCount}");
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, fileName);
    }

    /// <summary>
    /// A build that counts up without end, so that one of the limits stops it. A limit that is
    /// null is not in the file.
    /// </summary>
    public BuildFileData BuildWithLimits(int? maxStates, int? maxDepth)
    {
        var settings = new List<string>();
        if (maxStates is not null)
            settings.Add($"\"maxStates\": {maxStates}");
        if (maxDepth is not null)
            settings.Add($"\"maxDepth\": {maxDepth}");
        var path = Write($"build-states-{Name(maxStates)}-depth-{Name(maxDepth)}.json",
            Build(CountRule, string.Join(", ", settings)));

        static string Name(int? limit) => limit is null ? "unset" : $"{limit}";

        // The machine is a chain, so a depth of n is n + 1 states.
        var usedStates = Math.Min(maxStates ?? DefaultMaxStates, LargestMaxStates);
        var statesAtMaxDepth = (maxDepth ?? DefaultMaxDepth) + 1;
        var states = Math.Min(usedStates, statesAtMaxDepth);
        return BuildFileData.Valid(path, new BuildOutcome(states, states - 1,
            ReachesMaxStates: usedStates < statesAtMaxDepth, ReachesMaxDepth: statesAtMaxDepth <= usedStates));
    }

    /// <summary>A complete machine with as many states as the default limit, which must not count as reached.</summary>
    public BuildFileData BuildOfExactly100States() =>
        BuildFileData.Valid(
            Write("build-exactly-100.json", Build(CountRule.Replace("\"true\"", "\"count < 99\"", StringComparison.Ordinal),
                "\"maxDepth\": 200")),
            new BuildOutcome(100, 99));

    /// <summary>Builds only the starting state.</summary>
    public BuildFileData BuildWithoutRules() =>
        BuildFileData.Valid(Write("build-no-rules.json", Build("")), new BuildOutcome(1, 0));

    public BuildFileData BuildWithBadExpression() =>
        BuildFileData.FailsWhenBuilt(Write("build-bad-expression.json", Build("""{ "name": "Go", "condition": "count <" }""")),
            "Error in expression 'count <': Invalid syntax.");

    public BuildFileData BuildWithConditionThatIsNotTrueOrFalse() =>
        BuildFileData.FailsWhenBuilt(Write("build-not-boolean.json", Build("""{ "name": "Go", "condition": "count + 1" }""")),
            "Expected a boolean result");

    /// <summary>Two rules named "Go". The build uses both, one after the other.</summary>
    public BuildFileData BuildWithRulesOfTheSameName() =>
        BuildFileData.Valid(
            Write("build-same-name.json", Build("""
                { "name": "Go", "condition": "count == 0", "transformations": { "count": "1" } },
                { "name": "Go", "condition": "count == 1", "transformations": { "count": "2" } }
                """)),
            new BuildOutcome(3, 2));

    /// <summary>The only rule changes nothing, so it leads from the starting state to itself.</summary>
    public BuildFileData BuildWithRuleWithoutTransformations() =>
        BuildFileData.Valid(Write("build-no-transformations.json", Build("""{ "name": "Stay", "condition": "true" }""")),
            new BuildOutcome(1, 1));

    /// <summary>The first rule has a condition of over 500 characters, and the second a short one.</summary>
    public BuildFileData BuildWithLongCondition()
    {
        return BuildFileData.Valid(
            Write("build-long-condition.json", Build($$"""
                { "name": "Long", "condition": "{{PlainWords.LongCondition}}" },
                { "name": "Short", "condition": "true" },
                { "name": "Short too", "condition": "true" }
                """)),
            new BuildOutcome(1, 3));
    }

    /// <summary>
    /// Four states in a diamond, with two transitions between each state and the next. Lines
    /// cross below the first state and above the last one.
    /// </summary>
    public BuildFileData BuildWithCrossingTransitions() =>
        BuildFileData.Valid(
            Write("build-crossing.json", """
                {
                  "initialState": { "Var1": false, "food": false },
                  "rules": [
                    { "name": "Make Var1 True", "condition": "Var1 == false", "transformations": { "Var1": "true" } },
                    { "name": "Make Var1 false", "condition": "Var1 == false", "transformations": { "Var1": "true" } },
                    { "name": "Add food", "condition": "food == false", "transformations": { "food": "true" } },
                    { "name": "remove food", "condition": "food == true", "transformations": { "food": "false" } }
                  ]
                }
                """),
            new BuildOutcome(4, 8));

    public BuildFileData BuildWithoutInitialVariables() =>
        BuildFileData.Valid(Write("build-no-variables.json", """{ "initialState": {}, "rules": [] }"""), new BuildOutcome(1, 0));

    /// <summary>
    /// The starting state leads to three others, but only two fit in the limit of 3 states. Those
    /// two are at the depth limit, and have more rules to follow.
    /// </summary>
    public BuildFileData BuildThatReachesBothLimits() =>
        BuildFileData.Valid(
            Write("build-both-limits.json", Build(
                string.Join(", ", Enumerable.Range(1, 3).Select(n =>
                    $$"""{ "name": "Add {{n}}", "condition": "true", "transformations": { "count": "count + {{n}}" } }""")),
                "\"maxStates\": 3, \"maxDepth\": 1")),
            new BuildOutcome(3, 2, ReachesMaxStates: true, ReachesMaxDepth: true));

    /// <summary>The DLL does not exist, so an attempt to load it would give another message.</summary>
    public BuildFileData BuildWithCustomRule() =>
        BuildFileData.Invalid(
            Write("build-custom-rule.json",
                Build("""{ "type": "custom", "assemblyPath": "does-not-exist.dll", "className": "MyRule" }""")),
            "Custom rules are not supported in the viewer. Use statemaker.console to build this file.");

    /// <summary>A build file that the viewer must refuse because of one fault.</summary>
    public BuildFileData BuildWithFault(BuildFault fault)
    {
        var (content, error) = fault switch
        {
            BuildFault.EmptyFile => ("", "The file is empty."),
            BuildFault.InvalidJson => ("{ \"initialState\": ", "Invalid JSON"),
            BuildFault.NoInitialState => ("""{ "rules": [] }""", "'initialState'"),
            BuildFault.NoRules => ("""{ "initialState": {} }""", "'rules'"),
            BuildFault.RuleWithoutName => (Build("""{ "condition": "true" }"""), "'name'"),
            BuildFault.RuleWithoutCondition => (Build("""{ "name": "Go" }"""), "'condition'"),
            BuildFault.UnknownStrategy => (Build(CountRule, "\"explorationStrategy\": \"Sideways\""), "'Sideways'"),
            BuildFault.MaxStatesNotWhole => (Build(CountRule, "\"maxStates\": 1.5"), "must be whole numbers"),
            BuildFault.MaxStatesZero => (Build(CountRule, "\"maxStates\": 0"), "'maxStates' must be 1 or more, but is 0."),
            BuildFault.MaxStatesNegative => (Build(CountRule, "\"maxStates\": -1"), "'maxStates' must be 1 or more, but is -1."),
            BuildFault.MaxDepthZero => (Build(CountRule, "\"maxDepth\": 0"), "'maxDepth' must be 1 or more, but is 0."),
            BuildFault.MaxDepthNegative => (Build(CountRule, "\"maxDepth\": -1"), "'maxDepth' must be 1 or more, but is -1."),
            BuildFault.UndefinedVariableInCondition =>
                (Build("""{ "name": "Go", "condition": "done == 1" }"""), "uses the undefined variable 'done' in 'done == 1'"),
            BuildFault.UndefinedVariableInTransformation =>
                (Build("""{ "name": "Go", "condition": "true", "transformations": { "count": "done" } }"""),
                    "uses the undefined variable 'done' in 'done'"),
            _ => throw new ArgumentOutOfRangeException(nameof(fault), fault, null),
        };
        return BuildFileData.Invalid(Write($"build-fault-{fault}.json", content), error);
    }

    public void Dispose()
    {
        if (Directory.Exists(Folder))
            Directory.Delete(Folder, recursive: true);
    }

    private static string Build(string rules, string config = "") =>
        $$"""{ "initialState": { "count": 0 }, "rules": [ {{rules}} ], "config": { {{config}} } }""";
}
