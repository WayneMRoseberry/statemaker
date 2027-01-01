namespace StateMaker.UITests.Helpers.Oracles;

/// <summary>
/// All oracles. To add one that runs after each step or at the end, add it here; no test has to
/// change. The oracles at the end run in the order of this list.
/// </summary>
public static class OracleList
{
    public static IReadOnlyList<Oracle> All { get; } =
    [
        FaultOracles.NoErrorsInLog,
        FaultOracles.NoPageExceptions,
        FaultOracles.NoConsoleErrors,
        FaultOracles.NoFailedRequests,
        GraphOracles.DrawnAsServerSays,
        GraphOracles.StatusLineCounts,
        GraphOracles.OneStart,
        PanelOracles.ControlsFitWhatIsLoaded,
        PanelOracles.OneActiveView,
        GraphOracles.Emphasis,
        PanelOracles.DetailPanelBelongsToState,
        PanelOracles.BuildPanelInRulesView,
        SessionOracles.RefusalChangesNothing,
        SessionOracles.MachineChangesOnlyByLoading,
        GraphOracles.BuiltMachineSize,
        GraphOracles.EmptyAreaExplained,
        LayoutOracles.BecomesIdle,
        FaultOracles.NoWarningsInLog,
        LayoutOracles.NoBrokenText,
        LayoutOracles.GraphFitsOrOpensAtStart,
        LayoutOracles.NoOverlaps,
        LayoutOracles.QuickSteps,
        SessionOracles.ShowsWhatActionsGive,

        EndOracles.Refresh,
        EndOracles.Views,
        EndOracles.FilterOff,
        EndOracles.SaveAndReload,
        EndOracles.SamePicture,
        EndOracles.StillWorking,
    ];
}
