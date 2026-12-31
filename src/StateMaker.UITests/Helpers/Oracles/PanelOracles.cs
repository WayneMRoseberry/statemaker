using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Helpers.Oracles;

/// <summary>Oracles about the controls and the side panels: A-08, A-09, A-11 and A-12.</summary>
public static class PanelOracles
{
    public static StepOracle ControlsFitWhatIsLoaded { get; } = new("A-08", FindingLevel.Fail,
        "Build, Filter, Save As, Rules and Machine can be used only when they have something to work on.",
        _ => true,
        c =>
        {
            var hasBuildFile = c.Session.BuildFile is not null;
            var showsMachine = c.Session.HasMachine && !c.IsRulesView;
            return new[]
            {
                Check("Build", hasBuildFile, c.Page.CanBuild),
                Check("Filter", showsMachine, c.Page.CanFilter),
                Check("Save As", showsMachine, c.Page.CanSave),
                Check("Rules", hasBuildFile, c.Page.CanShowRules),
                Check("Machine", c.Session.HasMachine, c.Page.CanShowMachine),
            }.OfType<Violation>();

            static Violation? Check(string control, bool expected, bool actual) => expected == actual ? null
                : new Violation($"{control} is {Word(expected)}", $"{control} is {Word(actual)}");

            static string Word(bool isEnabled) => isEnabled ? "enabled" : "disabled";
        });

    public static StepOracle OneActiveView { get; } = new("A-09", FindingLevel.Fail,
        "When something is loaded, exactly one of Rules and Machine is active.",
        c => c.Session.HasMachine || c.Session.BuildFile is not null,
        c => c.Page.IsRulesViewActive == c.Page.IsMachineViewActive
            ? [new Violation("One active view", c.Page.IsRulesViewActive ? "Both are active" : "None is active")]
            : []);

    public static StepOracle DetailPanelBelongsToState { get; } = new("A-11", FindingLevel.Fail,
        "An open detail panel belongs to a state that is visible and selected, and is never open in the Rules view.",
        c => c.Page.DetailTitle is not null,
        CheckDetailPanel);

    private static IEnumerable<Violation> CheckDetailPanel(StepContext c)
    {
        var title = c.Page.DetailTitle!;
        if (c.IsRulesView)
            yield return new Violation("No detail panel in the Rules view", $"The panel is open: {title}");
        var selected = c.Drawn.Nodes.Where(n => n.IsSelected).Select(n => $"State {n.Id}").ToList();
        if (selected.Count != 1 || selected[0] != title)
        {
            yield return new Violation($"Only \"{title}\" is selected, as the panel says",
                selected.Count == 0 ? "No visible state is selected" : $"Selected: {Compare.List(selected)}");
        }
    }

    public static StepOracle BuildPanelInRulesView { get; } = new("A-12", FindingLevel.Fail,
        "The build file panel is open in the Rules view, and only there.",
        _ => true,
        c => c.Page.IsBuildPanelOpen == c.IsRulesView ? []
            : [new Violation($"The panel is {Word(c.IsRulesView)}", $"The panel is {Word(c.Page.IsBuildPanelOpen)}")]);

    private static string Word(bool isOpen) => isOpen ? "open" : "closed";
}
