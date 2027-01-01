using StateMaker.Viewer;

namespace StateMaker.UITests.Helpers.Walks;

/// <summary>Walks flowchart C1: starts the viewer, and loads machine and build files.</summary>
public sealed class LoadGuide : WalkGuide
{
    private bool _isBuildFile;

    public LoadGuide(IWalkTools tools) : base(tools)
    {
    }

    public override Flowchart Flowchart => Flowcharts.Load;

    public override bool IsPossible(FlowchartArrow arrow)
    {
        ArgumentNullException.ThrowIfNull(arrow);
        return (arrow.From, arrow.To) switch
        {
            ("D4", "C3") => Session.MustBeRefused,
            ("D4", "C4") => !Session.MustBeRefused && Session.View == ViewerView.Machine,
            ("D4", "C5") => !Session.MustBeRefused && Session.View == ViewerView.Rules,
            (_, "A5") => SideSteps.CanUseMachine || Tools.Files.MayBuild(Session.BuildFile),
            _ => true,
        };
    }

    protected override Func<Task>? GetAction(string nodeId) => nodeId switch
    {
        "A1" => () => StartAsync(Tools.Files.PickMachine(mayBeRefused: true)),
        "A2" => () => StartAsync(null),
        "A3" => () => OpenPickerAsync(isBuildFile: false),
        "A4" => () => OpenPickerAsync(isBuildFile: true),
        "A5" => FilterBuildOrExploreAsync,
        _ => null,
    };

    protected override Func<Task>? GetArrowAction(FlowchartArrow arrow) => (arrow?.From, arrow?.To) switch
    {
        ("D3", "C2") => () => Tools.Viewer.CancelPickerAsync(),
        ("D3", "D4") => _isBuildFile
            ? () => Tools.Viewer.PickBuildFileAsync(Tools.Files.PickBuildFile(mayBeRefused: true))
            : () => Tools.Viewer.PickMachineAsync(Tools.Files.PickMachine(mayBeRefused: true)),
        _ => null,
    };

    // The viewer of a new test is running without a file, and its page is not open yet.
    private async Task StartAsync(MachineFile? file)
    {
        if (file is not null || Tools.Page is not null)
            await Tools.RestartViewerAsync(file);
        await Tools.Viewer.OpenAsync();
    }

    private Task OpenPickerAsync(bool isBuildFile)
    {
        _isBuildFile = isBuildFile;
        return isBuildFile ? Tools.Viewer.OpenBuildFilePickerAsync() : Tools.Viewer.OpenMachinePickerAsync();
    }

    private Task FilterBuildOrExploreAsync()
    {
        if (!SideSteps.CanUseMachine)
            return BuildAsync();
        return Tools.Files.MayBuild(Session.BuildFile)
            ? SideSteps.DoOneOfAsync(SideSteps.FilterOrExploreAsync, SideSteps.FilterOrExploreAsync, BuildAsync)
            : SideSteps.FilterOrExploreAsync();
    }

    private Task BuildAsync()
    {
        Tools.Files.Use(Session.BuildFile!.IsLarge);
        return Tools.Viewer.BuildAsync();
    }
}
