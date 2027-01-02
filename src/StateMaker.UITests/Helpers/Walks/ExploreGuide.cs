using StateMaker.Viewer;

namespace StateMaker.UITests.Helpers.Walks;

/// <summary>Walks flowchart C2: looks at states, rules and the build file, and switches views.</summary>
public sealed class ExploreGuide : WalkGuide
{
    // False after a click on a state that is too small or covered.
    private bool _hasClicked;

    public ExploreGuide(IWalkTools tools) : base(tools)
    {
    }

    public override Flowchart Flowchart => Flowcharts.Explore;

    private bool IsRulesView => Session.View == ViewerView.Rules;

    public override bool IsPossible(FlowchartArrow arrow)
    {
        ArgumentNullException.ThrowIfNull(arrow);
        var hasOtherView = IsRulesView ? Session.HasMachine : Session.BuildFile is not null;
        return (arrow.From, arrow.To) switch
        {
            ("D1", "D2") => !IsRulesView,
            ("D1", "D3") => IsRulesView,
            ("D2", "A1") => SideSteps.UnselectedStates.Count > 0,
            ("C1", "A2") => _hasClicked,
            ("D3", "A3") => Session.BuildFile!.Content!.Rules.Count > 0,
            ("D5", "A6") => hasOtherView,
            ("D5", "C6") => !hasOtherView,
            _ => true,
        };
    }

    protected override Func<Task>? GetAction(string nodeId) => nodeId switch
    {
        "A1" => async () => _hasClicked = await SideSteps.ClickStateAsync(),
        "A2" => ClosePanelAsync,
        "A3" => () => ClickRuleAsync(Tools),
        "A4" => () => ReadBuildPanelAsync(Tools),
        "A5" => SideSteps.MoveViewAsync,
        "A6" => () => IsRulesView ? Tools.Viewer.ShowMachineAsync() : Tools.Viewer.ShowRulesAsync(),
        _ => null,
    };

    // The oracles check that the button is disabled. The step is for the log.
    protected override Func<Task>? GetArrowAction(FlowchartArrow arrow) => arrow is { From: "D5", To: "C6" }
        ? () => Tools.Steps.DoAsync("See that there is no other view", UserAction.Other, () => Task.CompletedTask)
        : null;

    private Task ClosePanelAsync()
    {
        var selected = Tools.Page?.Drawn.Nodes.FirstOrDefault(n => n.IsSelected)?.Id;
        return SideSteps.DoOneOfAsync(
            Tools.Graph.CloseDetailsAsync,
            async () => await CloseIfNotClickedAsync(selected is not null && await Tools.Graph.ClickStateAsync(selected)),
            async () => await CloseIfNotClickedAsync(await Tools.Graph.ClickEmptyAreaAsync()));

        Task CloseIfNotClickedAsync(bool isClicked) => isClicked ? Task.CompletedTask : Tools.Graph.CloseDetailsAsync();
    }

    /// <summary>Clicks a rule, and closes the editor that opens, because it blocks the rest of the page.</summary>
    internal static async Task ClickRuleAsync(IWalkTools tools)
    {
        var rules = tools.Session.BuildFile!.Content!.Rules;
        if (await tools.Graph.ClickRuleAsync(rules[tools.Random.Next(rules.Count)].Name))
            await tools.Viewer.CloseDialogAsync();
    }

    internal static Task ReadBuildPanelAsync(IWalkTools tools) =>
        tools.Steps.DoAsync("Read the Build file panel", UserAction.Other, async () =>
        {
            foreach (var value in await tools.BuildPanel.ReadConfigurationAsync())
                await tools.Log.DetailAsync($"{value}");
        });
}
