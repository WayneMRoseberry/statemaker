using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;

namespace StateMaker.UITests.Helpers.Oracles;

/// <summary>
/// Oracles for saving: S-11 to S-13, S-15 and S-16. They run after every step on the way to a
/// saved file, or when there is a file. S-14 needs two more files, and is in <see cref="EndOracles"/>.
/// </summary>
public static class SaveOracles
{
    public static StepOracle MermaidAsOnScreen { get; } = new("S-11", FindingLevel.Fail,
        "A Mermaid file has exactly the visible states and transitions, and emphasizes the same states as the screen.",
        c => HasFile(c, SaveFormat.Mermaid),
        c =>
        {
            var chart = SavedFiles.ReadMermaid(File(c));
            return Compare.ToViolations("What is on the screen",
            [
                .. Compare.Items("state", c.Drawn.Nodes.Select(n => n.Id), chart.StateIds),
                .. Compare.Items("transition", c.Drawn.Edges.Select(Compare.Name), chart.Transitions.Select(Compare.Name)),
                .. Compare.Items("emphasis of", c.Drawn.Nodes.Where(n => n.HasRedBorder).Select(n => n.Id), chart.EmphasizedStateIds),
                .. Compare.Items("start", c.Drawn.Nodes.Where(n => n.IsStart).Select(n => n.Id), new[] { chart.StartingStateId }.OfType<string>()),
            ]);
        });

    public static StepOracle VisibleStatesCanBeLoaded { get; } = new("S-12", FindingLevel.Fail,
        "A file of visible states, when loaded, shows exactly the states and transitions that were visible.",
        c => HasFile(c, SaveFormat.Json) && c.Action.SaveAttempt!.Scope == JsonScope.Visible,
        c =>
        {
            var loaded = OtherViewer.Open(File(c).FullPath);
            return Compare.ToViolations("What is on the screen",
            [
                .. Compare.Items("state", c.Drawn.Nodes.Select(n => n.Id), loaded.States.Select(s => s.Id)),
                .. Compare.Items("transition", c.Drawn.Edges.Select(Compare.Name), loaded.Transitions.Select(Compare.Name)),
            ]);
        });

    public static StepOracle ViewDoesNotCount { get; } = new("S-13", FindingLevel.Fail,
        "Zooming and panning do not change what a Mermaid or JSON file contains.",
        c => HasFile(c, SaveFormat.Mermaid) || HasFile(c, SaveFormat.Json),
        c => Compare.ToViolations("The content that a viewer gives that was never zoomed or moved",
            c.Action.SaveAttempt!.Format == SaveFormat.Mermaid
                ? CompareCharts(SavedFiles.ParseMermaid(c.Other.ExportMermaid(c.Session)), SavedFiles.ReadMermaid(File(c)))
                : Compare.Machines(
                    MachineContent.Parse(c.Other.ExportJson(c.Session, c.Action.SaveAttempt.Scope == JsonScope.Visible)),
                    SavedFiles.ReadMachine(File(c)))));

    public static StepOracle SavingChangesNothing { get; } = new("S-15", FindingLevel.Fail,
        "Saving, or cancelling a save, changes nothing on screen.",
        c => c.Action.Kind == UserActionKind.Save && c.Before is not null,
        c => Compare.ToViolations("Everything is as before the step", SessionOracles.FindChanges(c.Before!.Page, c.Page)));

    public static StepOracle BuildFileNameIsKept { get; } = new("S-16", FindingLevel.Fail,
        "The suggested name of a file saved from a built machine is never the name of its build file.",
        c => c.Session.IsBuilt && c.Action.SaveAttempt?.File is not null,
        c => string.Equals(File(c).SuggestedName, c.Session.BuildFile!.FileName, StringComparison.OrdinalIgnoreCase)
            ? [new Violation($"Another name than {c.Session.BuildFile.FileName}", File(c).SuggestedName)]
            : []);

    private static bool HasFile(StepContext c, SaveFormat format) =>
        c.Action.SaveAttempt is { File: not null } attempt && attempt.Format == format;

    private static SavedFile File(StepContext c) => c.Action.SaveAttempt!.File!;

    private static IReadOnlyList<string> CompareCharts(MermaidContent expected, MermaidContent actual) =>
    [
        .. Compare.Items("state", expected.StateIds, actual.StateIds),
        .. Compare.Items("transition", expected.Transitions.Select(Compare.Name), actual.Transitions.Select(Compare.Name)),
        .. Compare.Items("emphasis of", expected.EmphasizedStateIds, actual.EmphasizedStateIds),
        .. Compare.Items("start", new[] { expected.StartingStateId }.OfType<string>(), new[] { actual.StartingStateId }.OfType<string>()),
    ];
}
