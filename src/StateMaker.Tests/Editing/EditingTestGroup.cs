namespace StateMaker.Tests.Editing;

/// <summary>
/// Runs the tests of the editors one after the other, and not at the same time as other tests.
/// Some existing tests
/// measure time, such as <c>TestBatteryTests</c> with its limit of 100 ms for each state, so these
/// tests must not add load while those run.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class EditingTestGroup
{
    public const string Name = "Editing";
}
