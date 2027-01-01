namespace StateMaker.UITests.Helpers.Walks;

/// <summary>
/// Chooses the files of a walk from the pools. Loads or builds at most one large machine in a
/// walk, because each one takes long to draw. Later steps can go on with that machine.
/// </summary>
public sealed class WalkFiles
{
    // One of this many files is one that the viewer must refuse, where that is allowed.
    private const int RefusedOneIn = 3;
    private const int LargeOneIn = 6;
    // These give outcomes of their own, which would be rare if every file had the same chance.
    private const int CannotBeBuiltOneIn = 6;
    private const int NoMatchOneIn = 4;

    private readonly Random _random;
    private readonly IReadOnlyList<MachineFile> _machines;
    private readonly IReadOnlyList<BuildFileData> _buildFiles;
    private readonly IReadOnlyList<FilterFileData> _filters = FilterFileData.CreatePool();

    public WalkFiles(Random random, TestFiles files)
    {
        _random = random;
        _machines = MachineFile.CreatePool(files);
        _buildFiles = BuildFileData.CreatePool(files);
    }

    /// <summary>Whether this walk has loaded or built its one large machine.</summary>
    public bool HasUsedLarge { get; private set; }

    /// <summary>Chooses a file to load now. A large one counts as used.</summary>
    /// <param name="largeOneIn">How rare large machines are, while one is still allowed.</param>
    public MachineFile PickMachine(bool mayBeRefused, int largeOneIn = LargeOneIn)
    {
        if (mayBeRefused && IsOneIn(RefusedOneIn))
            return Pick(_machines.Where(m => !m.IsValid));
        var isLarge = !HasUsedLarge && IsOneIn(largeOneIn);
        HasUsedLarge |= isLarge;
        return Pick(_machines.Where(m => m.IsValid && m.IsLarge == isLarge));
    }

    /// <summary>Chooses a build file. It can be one that loads but cannot be built.</summary>
    public BuildFileData PickBuildFile(bool mayBeRefused)
    {
        if (mayBeRefused && IsOneIn(RefusedOneIn))
            return Pick(_buildFiles.Where(f => !f.IsValid));
        if (IsOneIn(CannotBeBuiltOneIn))
            return Pick(_buildFiles.Where(f => f.IsValid && !f.CanBeBuilt));
        var isLarge = !HasUsedLarge && IsOneIn(LargeOneIn);
        return Pick(_buildFiles.Where(f => f.CanBeBuilt && f.IsLarge == isLarge));
    }

    public FilterFileData PickFilter(MachineContent machine)
    {
        if (IsOneIn(RefusedOneIn))
            return Pick(_filters.Where(f => f.FindMatches(machine) is null));
        var accepted = _filters.Where(f => f.FindMatches(machine) is not null).ToList();
        var withMatches = accepted.Where(f => f.FindMatches(machine)!.Count > 0).ToList();
        return IsOneIn(NoMatchOneIn) || withMatches.Count == 0
            ? Pick(accepted.Except(withMatches))
            : Pick(withMatches);
    }

    /// <summary>Chooses a filter that the viewer accepts, and that matches no state.</summary>
    public FilterFileData PickFilterWithoutMatches(MachineContent machine) =>
        Pick(_filters.Where(f => f.FindMatches(machine)?.Count == 0));

    /// <summary>Whether the walk may build this file, which is not so for a second large machine.</summary>
    public bool MayBuild(BuildFileData? file) => file is not null && MayUse(file.IsLarge);

    /// <summary>Whether the walk may load or build one more machine of this size.</summary>
    public bool MayUse(bool isLarge) => !isLarge || !HasUsedLarge;

    /// <summary>Call this when a machine is loaded or built that was not chosen here.</summary>
    public void Use(bool isLarge) => HasUsedLarge |= isLarge;

    private bool IsOneIn(int count) => _random.Next(count) == 0;

    private T Pick<T>(IEnumerable<T> files)
    {
        var list = files.ToList();
        return list[_random.Next(list.Count)];
    }
}
