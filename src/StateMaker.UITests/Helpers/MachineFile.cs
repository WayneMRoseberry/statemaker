namespace StateMaker.UITests.Helpers;

/// <summary>
/// A state machine file used as test data, with the facts that tests compare the page to.
/// <see cref="Content"/> is null when the viewer must refuse the file.
/// </summary>
public sealed record MachineFile(string FullPath, MachineContent? Content)
{
    // Large machines take long to draw, so tests use few of them.
    internal const int LargestSmallMachine = 100;

    public string FileName => Path.GetFileName(FullPath);

    public bool IsValid => Content is not null;

    public int StateCount => Content?.States.Count ?? 0;

    public int TransitionCount => Content?.Transitions.Count ?? 0;

    public bool IsLarge => StateCount > LargestSmallMachine;

    /// <summary>What the status line says when the whole machine is shown.</summary>
    public string WholeMachineStatus =>
        $"Showing {StateCount} of {StateCount} states \u00b7 {TransitionCount} of {TransitionCount} transitions";

    /// <summary>Reads a valid file from the <c>sampledata</c> folder.</summary>
    public static MachineFile FromSampleData(string fileName) => FromFile(SamplePath(fileName));

    /// <summary>Reads any valid file, for example one that the viewer saved.</summary>
    public static MachineFile FromFile(string path) => new(path, MachineContent.Parse(File.ReadAllText(path)));

    /// <summary>All machine files for random tests, always in the same order.</summary>
    public static IReadOnlyList<MachineFile> CreatePool(TestFiles files)
    {
        ArgumentNullException.ThrowIfNull(files);

        return
        [
            // Different shapes.
            FromSampleData("machine_cart_3options_select_buy.json"),
            FromSampleData("machine_20deep_linear.json"),
            FromSampleData("machine_2branch_merge_10deep.json"),
            FromSampleData("machine_5high_5deep_tree.json"),
            FromSampleData("machine_loopchain_6chain_40states.json"),
            // Several transitions between the same states, and loops on one state.
            FromSampleData("machine_5actions_5deep.json"),
            FromSampleData("machine_multiple_actions_same_two_states.json"),
            FromSampleData("machine_loopback1_multiple5.json"),
            // No transitions, so most states cannot be reached.
            FromSampleData("machine_empty_transition_list.json"),
            // Variables that no sample filter knows.
            FromSampleData("vcai_vha_machine.json"),
            // Large.
            FromSampleData("machine_cart_3options_select_buy_2loopback.json"),

            Invalid(SamplePath("machine_empty_states.json")),
            Invalid(SamplePath("machine_invalid_nonexistent_nodes_in_transitions.json")),
            Invalid(files.Write("machine-empty-file.json", "")),
            Invalid(files.Write("machine-not-json.json", "{ \"states\": ")),
            Invalid(SamplePath("build_20deep_linear.json")),
        ];
    }

    private static MachineFile Invalid(string path) => new(path, null);

    internal static string SamplePath(string fileName) => Path.Combine(AppContext.BaseDirectory, "sampledata", fileName);
}
