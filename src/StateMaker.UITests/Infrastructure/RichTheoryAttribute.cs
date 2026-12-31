namespace StateMaker.UITests.Infrastructure;

/// <summary>A <see cref="TheoryAttribute"/> version of <see cref="RichFactAttribute"/>.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RichTheoryAttribute : TheoryAttribute
{
    public RichTheoryAttribute() => Skip = RichSuiteSettings.SkipReason;
}
