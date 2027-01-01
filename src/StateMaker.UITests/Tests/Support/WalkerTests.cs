using StateMaker.UITests.Helpers;
using StateMaker.UITests.Helpers.Oracles;
using StateMaker.UITests.Helpers.Walks;
using StateMaker.Viewer;

namespace StateMaker.UITests.Tests.Support;

/// <summary>Tests of the random walker on a small made-up flowchart. They need no browser, so they always run.</summary>
public sealed class WalkerTests : IDisposable
{
    private readonly TestFiles _files = new();

    public void Dispose() => _files.Dispose();

    // A1 is optional and can be repeated. D1 has one arrow that is never possible, and one with an action.
    private static readonly Flowchart Small = new("T",
    [
        new("S", NodeKind.Start, "Start"),
        new("A1", NodeKind.Action, "Optional", IsOptional: true),
        new("D1", NodeKind.Decision, "Which?"),
        new("A2", NodeKind.Action, "Left"),
        new("A3", NodeKind.Action, "Never"),
        new("C1", NodeKind.Result, "Done"),
        new("Z", NodeKind.End, "End"),
    ],
    [
        new("S", "A1"),
        new("S", "D1", "skip", ArrowKind.Skip),
        new("A1", "A1", "repeat", ArrowKind.Repeat),
        new("A1", "D1"),
        new("D1", "A2", "left"),
        new("D1", "A3", "never"),
        new("D1", "C1", "right"),
        new("A2", "C1"),
        new("A3", "C1"),
        new("C1", "D1", "repeat", ArrowKind.Repeat),
        new("C1", "Z"),
    ]);

    private sealed class SmallGuide(Flowchart flowchart) : IFlowchartGuide
    {
        public List<string> Done { get; } = new();

        public Flowchart Flowchart => flowchart;

        public bool IsPossible(FlowchartArrow arrow) => arrow.To != "A3";

        public Task DoAsync(FlowchartNode action)
        {
            Done.Add(action.Id);
            return Task.CompletedTask;
        }

        public Func<Task>? GetAction(FlowchartArrow arrow) =>
            arrow is not { From: "D1", To: "C1" } ? null : () =>
            {
                Done.Add("D1");
                return Task.CompletedTask;
            };
    }

    private static async Task<(Walker Walker, SmallGuide Guide, bool ReachedEnd)> WalkAsync(int seed, int maxSteps = 30, Flowchart? flowchart = null)
    {
        var guide = new SmallGuide(flowchart ?? Small);
        var walker = new Walker(new Random(seed), maxSteps);
        var reachedEnd = await walker.WalkAsync(guide);
        return (walker, guide, reachedEnd);
    }

    [Fact]
    public async Task SameSeed_GivesTheSamePath()
    {
        var paths = new HashSet<string>();
        for (var seed = 0; seed < 50; seed++)
        {
            var path = (await WalkAsync(seed)).Walker.Path;
            Assert.Equal(path, (await WalkAsync(seed)).Walker.Path);
            paths.Add(string.Join(",", path));
        }
        Assert.InRange(paths.Count, 10, 50);
    }

    [Fact]
    public async Task ManySeeds_TakeEveryPossibleArrow_AndNoOther()
    {
        var taken = new HashSet<FlowchartArrow>();
        var skipped = 0;
        for (var seed = 0; seed < 200; seed++)
        {
            var (walker, guide, _) = await WalkAsync(seed);
            Assert.DoesNotContain("A3", guide.Done);
            Assert.Equal(guide.Done.Count, walker.Steps);
            taken.UnionWith(walker.Taken.Select(t => t.Arrow));
            if (!guide.Done.Contains("A1"))
                skipped++;
        }
        Assert.Equal(Small.Arrows.Where(a => a.To != "A3" && a.From != "A3").Select(a => $"{a}").Order(), taken.Select(a => $"{a}").Order());
        // Used and skipped, each in a good part of the walks.
        Assert.InRange(skipped, 40, 160);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(30)]
    public async Task FlowchartThatRepeatsForever_StopsAtTheLimit(int maxSteps)
    {
        var forever = Small with { Arrows = Small.Arrows.Where(a => a.To != "Z").ToList() };

        var (walker, guide, reachedEnd) = await WalkAsync(1, maxSteps, forever);

        Assert.False(reachedEnd);
        Assert.Equal(maxSteps, walker.Steps);
        Assert.Equal(maxSteps, guide.Done.Count);
    }

    [Fact]
    public async Task StepLimit_StillFollowsTheResultOfTheLastStep()
    {
        // The only step is A2. C1 follows from it, but the second round would be a new step.
        var line = new Flowchart("T", Small.Nodes, [new("S", "A2"), new("A2", "C1"), new("C1", "A2", "repeat", ArrowKind.Repeat)]);

        var (walker, _, reachedEnd) = await WalkAsync(1, maxSteps: 1, line);

        Assert.False(reachedEnd);
        Assert.Equal(["T/S", "T/A2", "T/C1"], walker.Path);
    }

    [Fact]
    public async Task NewArrows_AreMoreLikely_ButNotCertain()
    {
        // After A2 was done once, the arrow to it is an old one, and the one to C1 is new.
        var newChosen = 0;
        var chosen = 0;
        for (var seed = 0; seed < 2000; seed++)
        {
            var path = (await WalkAsync(seed)).Walker.Path;
            var first = path.ToList().IndexOf("T/D1");
            if (path[first + 1] != "T/A2" || path[first + 3] != "T/D1")
                continue;
            chosen++;
            if (path[first + 4] == "T/C1")
                newChosen++;
        }
        Assert.InRange((double)newChosen / chosen, 0.7, 0.9);
    }

    [Fact]
    public async Task WalkThatCannotGoOn_Throws()
    {
        var deadEnd = Small with { Arrows = [new("S", "D1"), new("D1", "A3")] };
        await Assert.ThrowsAsync<InvalidOperationException>(() => WalkAsync(1, flowchart: deadEnd));
        var circle = Small with { Arrows = [new("S", "D1"), new("D1", "D1")] };
        await Assert.ThrowsAsync<InvalidOperationException>(() => WalkAsync(1, flowchart: circle));
    }

    [Fact]
    public void WalkFiles_GiveAtMostOneLargeMachine_AndTheSameOnesForTheSameSeed()
    {
        var withLarge = 0;
        for (var seed = 0; seed < 50; seed++)
        {
            var files = Pick(seed);
            Assert.Equal(files, Pick(seed));
            Assert.InRange(files.Count(f => f.IsLarge), 0, 1);
            withLarge += files.Count(f => f.IsLarge);
        }
        Assert.InRange(withLarge, 10, 50);

        List<(string Name, bool IsLarge)> Pick(int seed)
        {
            var files = new WalkFiles(new Random(seed), _files);
            var picked = new List<(string, bool)>();
            for (var i = 0; i < 10; i++)
            {
                var machine = files.PickMachine(mayBeRefused: true);
                picked.Add((machine.FileName, machine.IsLarge));
                var build = files.PickBuildFile(mayBeRefused: true);
                if (!build.IsValid || !files.MayBuild(build))
                    continue;
                files.Use(build.IsLarge);
                picked.Add((build.FileName, build.IsLarge));
            }
            return picked;
        }
    }

    [Fact]
    public void WalkFiles_GiveEveryKindOfFilterAndBuildFile()
    {
        var files = new WalkFiles(new Random(1), _files);
        foreach (var machine in MachineFile.CreatePool(_files).Where(m => m.IsValid))
        {
            var matches = Enumerable.Range(0, 60).Select(_ => files.PickFilter(machine.Content!).FindMatches(machine.Content!)).ToList();
            Assert.Contains(null, matches);
            Assert.Contains(matches, m => m?.Count == 0);
        }

        var builds = Enumerable.Range(0, 60).Select(_ => files.PickBuildFile(mayBeRefused: true)).ToList();
        Assert.Contains(builds, b => !b.IsValid);
        Assert.Contains(builds, b => b.IsValid && !b.CanBeBuilt);
        Assert.Contains(builds, b => b.CanBeBuilt && !b.IsLarge);
        Assert.Contains(builds, b => b.IsLarge);
    }

    // The walk follows the expected outcome, so a mistake in it would make the walk go wrong.
    [Fact]
    public void HasVisibleStates_AgreesWithTheViewer()
    {
        var empty = 0;
        foreach (var machine in MachineFile.CreatePool(_files).Where(m => m.IsValid && !m.IsLarge))
        {
            foreach (var filter in FilterFileData.CreatePool().Where(f => f.FindMatches(machine.Content!) is not null))
            {
                var session = new ViewerSession();
                session.LoadModelFromJson(machine.FileName, File.ReadAllText(machine.FullPath));
                session.LoadFilter(filter.FileName, File.ReadAllText(filter.FullPath));
                foreach (var mode in Enum.GetValues<ViewMode>())
                {
                    session.SetMode(mode);
                    var record = SessionRecord.Empty.After(UserAction.LoadMachine(machine)).After(UserAction.LoadFilter(filter))
                        .After(UserAction.SetMode(mode));
                    var hasStates = session.GetGraph().States.Count > 0;
                    Assert.True(hasStates == FilterGuide.HasVisibleStates(record), $"{filter.FileName} on {machine.FileName} in {mode}");
                    empty += hasStates ? 0 : 1;
                }
            }
        }
        Assert.NotEqual(0, empty);
    }
}
