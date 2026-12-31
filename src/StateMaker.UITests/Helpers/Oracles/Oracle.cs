using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Helpers.Oracles;

/// <summary>A way in which a rule is broken.</summary>
public sealed record Violation(string Expected, string Actual);

/// <summary>
/// A rule that decides whether what we see is a problem. It returns the violations it finds and
/// never asserts; the base class of the suite decides whether the test fails.
/// </summary>
public abstract record Oracle(string Id, FindingLevel Level, string Description);

/// <summary>An oracle that runs after every step. It only looks at what was read after the step.</summary>
/// <param name="Applies">Whether the rule says something about this step.</param>
public sealed record StepOracle(string Id, FindingLevel Level, string Description,
    Func<StepContext, bool> Applies, Func<StepContext, IEnumerable<Violation>> Check) : Oracle(Id, Level, Description);

/// <summary>An oracle that runs once, when the steps of the test are done. It uses the viewer.</summary>
/// <param name="WhySkipped">Returns why the oracle does not apply, or null when it does.</param>
public sealed record EndOracle(string Id, FindingLevel Level, string Description,
    Func<EndContext, string?> WhySkipped, Func<EndContext, Task<IEnumerable<Violation>>> CheckAsync) : Oracle(Id, Level, Description);
