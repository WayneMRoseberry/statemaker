using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;

namespace StateMaker.UITests.Helpers.Oracles;

/// <summary>Oracles that compare with the step before or with the session record: A-13, A-14 and A-23.</summary>
public static class SessionOracles
{
    public static StepOracle RefusalChangesNothing { get; } = new("A-13", FindingLevel.Fail,
        "A refused file or failed build shows a message, and changes nothing that was loaded, filtered or shown.",
        c => c.Session.MustBeRefused,
        c =>
        {
            var differences = c.Before is null ? [] : FindChanges(c.Before.Page, c.Page);
            return
            [
                .. c.Page.Message is null ? [new Violation("A message that says why", "No message")] : Array.Empty<Violation>(),
                .. Compare.ToViolations("Everything is as before the step", differences),
            ];
        });

    public static StepOracle MachineChangesOnlyByLoading { get; } = new("A-14", FindingLevel.Fail,
        "Only a successful load or build changes the machine.",
        _ => true,
        // The record has the content of the file that was loaded, or of the machine right after the build.
        c => Compare.ToViolations("The machine as it was loaded or built", Compare.Machines(c.Session.Machine, c.Now.Machine)));

    public static StepOracle ShowsWhatActionsGive { get; } = new("A-23", FindingLevel.Fail,
        "The loaded file, filter, display mode and active view are the ones that the actions so far should give.",
        _ => true,
        c =>
        {
            var session = c.Session;
            var filter = session.Filter is null || c.IsRulesView ? null
                : $"Filter: {session.Filter.FileName}{(session.IsFilterActive ? "" : " (off)")}";
            var hasContent = session.HasMachine || session.BuildFile is not null;
            return new[]
            {
                Check("The file name on the page", session.BuildFile?.FileName ?? session.MachineName, c.Page.ModelFileName),
                Check("The machine", session.MachineName, c.Now.Server.ModelFileName),
                Check("The build file", session.BuildFile?.FileName, c.Now.Server.BuildFile?.FileName),
                Check("The filter on the page", filter, c.Page.FilterName),
                Check("The filter", session.Filter?.FileName, c.Now.Server.FilterFileName),
                // The page shows the mode only in the Filter dialog.
                Check("The display mode", $"{session.Mode}", c.Now.Server.Mode),
                Check("The view", $"{session.View}", c.Now.Server.View),
                Check("Whether Rules is active", $"{hasContent && c.IsRulesView}", $"{c.Page.IsRulesViewActive}"),
                Check("Whether Machine is active", $"{hasContent && !c.IsRulesView}", $"{c.Page.IsMachineViewActive}"),
            }.OfType<Violation>();

            static Violation? Check(string what, string? expected, string? actual) => expected == actual ? null
                : new Violation($"{what}: {expected ?? "none"}", $"{what}: {actual ?? "none"}");
        });

    /// <summary>
    /// Describes what is different on the page. The message does not count, and neither do places
    /// on the page, because a message moves the drawing down.
    /// </summary>
    internal static IReadOnlyList<string> FindChanges(PageSnapshot before, PageSnapshot now)
    {
        var changes = new List<string>(Compare.Drawings(before.Drawn, now.Drawn, withSelection: true));
        Check("the file name", before.ModelFileName, now.ModelFileName);
        Check("the filter", before.FilterName, now.FilterName);
        Check("the status line", before.StatusLine, now.StatusLine);
        Check("the message in the graph area", before.Placeholder, now.Placeholder);
        Check("the note about the size", before.SizeNote, now.SizeNote);
        Check("the detail panel", before.DetailTitle, now.DetailTitle);
        Check("the build file panel", before.IsBuildPanelOpen, now.IsBuildPanelOpen);
        Check("the Rules button", (before.CanShowRules, before.IsRulesViewActive), (now.CanShowRules, now.IsRulesViewActive));
        Check("the Machine button", (before.CanShowMachine, before.IsMachineViewActive), (now.CanShowMachine, now.IsMachineViewActive));
        Check("the Build, Filter and Save As buttons",
            (before.CanBuild, before.CanFilter, before.CanSave), (now.CanBuild, now.CanFilter, now.CanSave));
        Check("the zoom level", before.Drawn.View.Zoom, now.Drawn.View.Zoom);
        Check("the position of the view", (before.Drawn.View.PanX, before.Drawn.View.PanY), (now.Drawn.View.PanX, now.Drawn.View.PanY));
        return changes;

        void Check<T>(string what, T expected, T actual)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                changes.Add($"{what} was {expected?.ToString() ?? "empty"} and is {actual?.ToString() ?? "empty"}");
        }
    }
}
