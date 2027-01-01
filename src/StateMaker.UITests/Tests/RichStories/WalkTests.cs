using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using StateMaker.UITests.Helpers;
using StateMaker.UITests.Helpers.Oracles;
using StateMaker.UITests.Helpers.Walks;
using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;
using StateMaker.Viewer;
using Xunit.Abstractions;

namespace StateMaker.UITests.Tests.RichStories;

/// <summary>
/// Random walks through the clustered flowcharts of the stories document. They have no checks of
/// their own: the oracles, which run after each step and at the end, find the problems.
/// </summary>
public class WalkTests : RichUITest
{
    public WalkTests(ITestOutputHelper output) : base(output)
    {
    }

    /// <summary>
    /// The numbers of the walks of each test, and not their seeds. A test runner asks for this
    /// more than once, and the names of the tests must be the same each time.
    /// </summary>
    public static TheoryData<int> WalkNumbers()
    {
        var count = 1;
        try
        {
            var settings = RichSuiteSettings.FromEnvironment();
            count = settings.Seed is null ? settings.Walks : 1;
        }
        catch (InvalidOperationException)
        {
            // The one test fails when it starts, with the message about the setting.
        }

        var numbers = new TheoryData<int>();
        foreach (var number in Enumerable.Range(1, count))
            numbers.Add(number);
        return numbers;
    }

    [RichTheory]
    [MemberData(nameof(WalkNumbers))]
    public Task FilterWalk(int number) =>
        RunWalkAsync("C3 Filter walk", number, async (tools, walker) =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadMachineAsync(tools.Files.PickMachine(mayBeRefused: false));
            return await walker.WalkAsync(new FilterGuide(tools));
        });

    [RichTheory]
    [MemberData(nameof(WalkNumbers))]
    public Task LoadWalk(int number) =>
        RunWalkAsync("C1 Load walk", number, (tools, walker) => walker.WalkAsync(new LoadGuide(tools)));

    [RichTheory]
    [MemberData(nameof(WalkNumbers))]
    public Task ExploreWalk(int number) =>
        RunWalkAsync("C2 Explore walk", number, async (tools, walker) =>
        {
            await Viewer.OpenAsync();
            switch (tools.Random.Next(4))
            {
                case 0:
                    await Viewer.LoadMachineAsync(tools.Files.PickMachine(mayBeRefused: false));
                    break;
                case 1:
                    await Viewer.LoadBuildFileAsync(tools.Files.PickBuildFile(mayBeRefused: false));
                    break;
                default:
                    await LoadAndBuildAsync(tools);
                    break;
            }
            return await walker.WalkAsync(new ExploreGuide(tools));
        });

    [RichTheory]
    [MemberData(nameof(WalkNumbers))]
    public Task BuildWalk(int number) =>
        RunWalkAsync("C4 Build walk", number, async (tools, walker) =>
        {
            await Viewer.OpenAsync();
            return await walker.WalkAsync(new BuildGuide(tools));
        });

    [RichTheory]
    [MemberData(nameof(WalkNumbers))]
    public Task SaveWalk(int number) =>
        RunWalkAsync("C5 Save walk", number, async (tools, walker) =>
        {
            await Viewer.OpenAsync();
            // More large machines than elsewhere, because most others fit in a JPG at every scale.
            if (tools.Random.Next(2) == 0)
                await Viewer.LoadMachineAsync(tools.Files.PickMachine(mayBeRefused: false, largeOneIn: 2));
            else
                await LoadAndBuildAsync(tools);
            return await walker.WalkAsync(new SaveGuide(tools));
        });

    /// <summary>Goes from flowchart to flowchart, as long as the step limit allows.</summary>
    [RichTheory]
    [MemberData(nameof(WalkNumbers))]
    public Task SessionWalk(int number) =>
        RunWalkAsync("Session walk", number, async (tools, walker) =>
        {
            var isDone = await walker.WalkAsync(new LoadGuide(tools));
            while (isDone && walker.Steps < Settings.Steps)
            {
                var guides = new List<Func<IFlowchartGuide>> { () => new LoadGuide(tools), () => new BuildGuide(tools) };
                if (Session.HasMachine || Session.BuildFile is not null)
                    guides.Add(() => new ExploreGuide(tools));
                if (Session.HasMachine && Session.View == ViewerView.Machine)
                    guides.AddRange([() => new FilterGuide(tools), () => new SaveGuide(tools)]);
                isDone = await walker.WalkAsync(guides[tools.Random.Next(guides.Count)]());
            }
            return false;
        });

    private async Task LoadAndBuildAsync(WalkTools tools)
    {
        var file = tools.Files.PickBuildFile(mayBeRefused: false);
        // A build that fails leaves no machine.
        while (!file.CanBeBuilt)
            file = tools.Files.PickBuildFile(mayBeRefused: false);
        tools.Files.Use(file.IsLarge);
        await Viewer.LoadBuildFileAsync(file);
        await Viewer.BuildAsync();
    }

    /// <summary>Gives the guides what belongs to this test, also after a restart of the viewer.</summary>
    private sealed class WalkTools(WalkTests test, Random random) : IWalkTools
    {
        public Random Random { get; } = random;
        public WalkFiles Files { get; } = new(random, test.Files);
        public UserSteps Steps => test.Steps;
        public StepLog Log => test.Log;
        public ViewerHelper Viewer => test.Viewer;
        public GraphHelper Graph => test.Graph;
        public FilterHelper Filter => test.Filter;
        public SaveHelper Save => test.Save;
        public BuildPanel BuildPanel => test.BuildPanel;
        public SessionRecord Session => test.Session;
        public PageSnapshot? Page => test.LastPage;
        public Task RestartViewerAsync(MachineFile? file) => test.RestartViewerAsync(file);
    }

    /// <summary>Runs a walk that returns whether it reached the end of its flowchart.</summary>
    private Task RunWalkAsync(string name, int number, Func<WalkTools, Walker, Task<bool>> walkAsync,
        [CallerMemberName] string testName = "")
    {
        var seed = Settings.Seed ?? RandomNumberGenerator.GetInt32(int.MaxValue);
        Seed = seed;
        return RunAsync($"{name}, seed {seed}", async () =>
        {
            await Log.DetailAsync($"Walk {number}, at most {Settings.Steps} steps");
            // Every choice of the walk comes from this one.
            var random = new Random(seed);
            var walker = new Walker(random, Settings.Steps);
            Walk = walker;
            var end = "Stopped by a problem";
            try
            {
                end = await walkAsync(new WalkTools(this, random), walker) ? "Reached the end" : "Reached the step limit";
            }
            finally
            {
                await Log.DetailAsync($"{end} after {walker.Steps} steps. Path: {string.Join(", ", walker.Path)}");
            }
        }, testName);
    }
}
