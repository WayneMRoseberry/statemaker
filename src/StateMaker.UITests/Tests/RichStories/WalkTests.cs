using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using StateMaker.UITests.Helpers;
using StateMaker.UITests.Helpers.Walks;
using StateMaker.UITests.Infrastructure;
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
        RunWalkAsync("C3 Filter walk", number, async (random, walker) =>
        {
            var machines = MachineFile.CreatePool(Files).Where(m => m.IsValid && !m.IsLarge).ToList();
            await Viewer.OpenAsync();
            await Viewer.LoadMachineAsync(machines[random.Next(machines.Count)]);
            return await walker.WalkAsync(new FilterGuide(random, Filter, Steps, () => Session));
        });

    /// <summary>Runs a walk that returns whether it reached the end of its flowchart.</summary>
    private Task RunWalkAsync(string name, int number, Func<Random, Walker, Task<bool>> walkAsync,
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
            var end = "Stopped by a problem";
            try
            {
                end = await walkAsync(random, walker) ? "Reached the end" : "Reached the step limit";
            }
            finally
            {
                await Log.DetailAsync($"{end} after {walker.Steps} steps. Path: {string.Join(", ", walker.Path)}");
            }
        }, testName);
    }
}
