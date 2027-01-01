using System.Text.RegularExpressions;
using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Helpers.Oracles;

/// <summary>Oracles for a build: S-01 to S-04. They run after every build that must succeed.</summary>
public static partial class BuildOracles
{
    private const int LargestMachine = 1000;

    public static StepOracle SameEveryTime { get; } = new("S-01", FindingLevel.Fail,
        "Building the same build file twice gives the same machine.",
        IsBuild,
        c =>
        {
            var (first, second) = c.Other.BuildTwice(c.Session.BuildFile!);
            return
            [
                .. Compare.ToViolations("The same machine as in another viewer", Compare.Machines(first, c.Now.Machine)),
                .. Compare.ToViolations("The same machine after building again", Compare.Machines(first, second)),
            ];
        });

    public static StepOracle SameAsLibrary { get; } = new("S-02", FindingLevel.Fail,
        "A built machine equals the one that the StateMaker library builds with the same limits.",
        IsBuild,
        c => Compare.ToViolations("The machine that the library builds",
            Compare.Machines(c.Other.BuildWithLibrary(c.Session.BuildFile!), c.Now.Machine)));

    public static StepOracle CompleteWithoutMessage { get; } = new("S-03", FindingLevel.Fail,
        "If the build shows no limit message, building again with higher limits gives the same machine.",
        c => IsBuild(c) && c.Page.Message is null && c.Now.Machine?.States.Count < LargestMachine,
        c => Compare.ToViolations("The same machine as with higher limits",
            Compare.Machines(c.Other.BuildWithRaisedLimits(c.Session.BuildFile!, raiseStates: true, raiseDepth: true), c.Now.Machine)));

    public static StepOracle MoreWithHigherLimit { get; } = new("S-04", FindingLevel.Investigate,
        "If the build shows a limit message, building again with that limit raised gives more states or transitions.",
        c => IsBuild(c) && FindRaisable(c) is not (false, false),
        c =>
        {
            var (raiseStates, raiseDepth) = FindRaisable(c);
            var raised = c.Other.BuildWithRaisedLimits(c.Session.BuildFile!, raiseStates, raiseDepth);
            var machine = c.Now.Machine;
            return raised.States.Count > machine?.States.Count || raised.Transitions.Count > machine?.Transitions.Count ? []
                : [new Violation($"More than {machine?.States.Count} states or {machine?.Transitions.Count} transitions with a higher limit",
                    $"{raised.States.Count} states and {raised.Transitions.Count} transitions, although the page says: {c.Page.Message}")];
        });

    private static bool IsBuild(StepContext c) => c.Action.Kind == UserActionKind.Build && !c.Session.MustBeRefused;

    // The limits that the message names and that can be raised. The viewer's maximum cannot.
    private static (bool States, bool Depth) FindRaisable(StepContext c)
    {
        var message = c.Page.Message ?? "";
        return (StatesLimit().IsMatch(message) && OtherViewer.CanRaiseStates(c.Session.BuildFile!),
            message.Contains("depth limit of ", StringComparison.Ordinal));
    }

    [GeneratedRegex(@"\blimit of \d+ states?\b")]
    private static partial Regex StatesLimit();
}
