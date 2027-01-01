namespace StateMaker.UITests.Infrastructure;

public enum FindingLevel
{
    /// <summary>The rule must never be broken, so the test fails.</summary>
    Fail,

    /// <summary>There may be a good reason, so the test passes and someone has to look at it.</summary>
    Investigate,
}

/// <summary>One violation of an oracle, with what is needed to analyze it.</summary>
/// <param name="Path">What was done up to this moment.</param>
/// <param name="ViewerLog">What the viewer logged since the step before.</param>
/// <param name="Browser">What the browser reported since the step before.</param>
public sealed record Finding(string OracleId, FindingLevel Level, string Description, string Expected, string Actual,
    IReadOnlyList<string> Path, IReadOnlyList<string> ViewerLog, IReadOnlyList<string> Browser)
{
    public override string ToString() => $"{Level.ToString().ToUpperInvariant()} {OracleId}: {Actual}";
}
