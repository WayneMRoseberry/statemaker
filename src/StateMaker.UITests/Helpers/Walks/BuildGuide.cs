namespace StateMaker.UITests.Helpers.Walks;

/// <summary>Walks flowchart C4: loads build files and builds them.</summary>
public sealed class BuildGuide : WalkGuide
{
    public BuildGuide(IWalkTools tools) : base(tools)
    {
    }

    public override Flowchart Flowchart => Flowcharts.Build;

    public override bool IsPossible(FlowchartArrow arrow)
    {
        ArgumentNullException.ThrowIfNull(arrow);
        var isCutShort = Session.BuildFile?.Outcome is { } outcome && (outcome.ReachesMaxStates || outcome.ReachesMaxDepth);
        return (arrow.From, arrow.To) switch
        {
            ("D1", "C2") => Session.MustBeRefused,
            ("D1", "C3") => !Session.MustBeRefused,
            ("D2", "C4") => !isCutShort,
            ("D2", "C5") => isCutShort,
            ("D3", "A3") => Tools.Files.MayBuild(Session.BuildFile),
            _ => true,
        };
    }

    protected override Func<Task>? GetAction(string nodeId) => nodeId switch
    {
        "A1" => () => Tools.Viewer.LoadBuildFileAsync(Tools.Files.PickBuildFile(mayBeRefused: false)),
        "A2" => CheckRulesAsync,
        "A3" => BuildAsync,
        "A4" => () => SideSteps.DoOneOfAsync(SideSteps.FilterOrExploreAsync, SideSteps.SaveAsync),
        _ => null,
    };

    private Task CheckRulesAsync() => Session.BuildFile!.Content!.Rules.Count > 0
        ? SideSteps.DoOneOfAsync(() => ExploreGuide.ClickRuleAsync(Tools), () => ExploreGuide.ReadBuildPanelAsync(Tools), SideSteps.MoveViewAsync)
        : ExploreGuide.ReadBuildPanelAsync(Tools);

    private Task BuildAsync()
    {
        Tools.Files.Use(Session.BuildFile!.IsLarge);
        return Tools.Viewer.BuildAsync();
    }
}
