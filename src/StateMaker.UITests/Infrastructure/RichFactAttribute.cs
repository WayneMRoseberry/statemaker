namespace StateMaker.UITests.Infrastructure;

/// <summary>A test of the rich UI suite. It is skipped unless the suite is asked for.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RichFactAttribute : FactAttribute
{
    public RichFactAttribute() => Skip = RichSuiteSettings.SkipReason;
}
