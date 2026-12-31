using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Tests.Support;

/// <summary>Tests of the suite's settings. They need no browser, so they always run.</summary>
public class RichSuiteSettingsTests
{
    private static RichSuiteSettings Read(params (string Name, string Value)[] variables) =>
        RichSuiteSettings.Read(name => variables.FirstOrDefault(v => v.Name == name).Value);

    [Fact]
    public void Read_NothingSet_GivesDefaults() =>
        Assert.Equal(new RichSuiteSettings(Walks: 5, Steps: 30, Seed: null), Read());

    [Fact]
    public void Read_AllSet_GivesValues() =>
        Assert.Equal(new RichSuiteSettings(Walks: 1, Steps: 200, Seed: 0),
            Read((RichSuiteSettings.WalksVariable, "1"), (RichSuiteSettings.StepsVariable, "200"),
                (RichSuiteSettings.SeedVariable, "0")));

    [Theory]
    [InlineData(RichSuiteSettings.WalksVariable, "0", "from 1 ")]
    [InlineData(RichSuiteSettings.WalksVariable, "many", "from 1 ")]
    [InlineData(RichSuiteSettings.StepsVariable, "-3", "from 1 ")]
    [InlineData(RichSuiteSettings.StepsVariable, "1.5", "from 1 ")]
    [InlineData(RichSuiteSettings.SeedVariable, "-1", "from 0 ")]
    [InlineData(RichSuiteSettings.SeedVariable, "3000000000", "to 2147483647")]
    public void Read_InvalidValue_NamesVariableValueAndWhatIsAllowed(string name, string value, string allowed)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => Read((name, value)));

        Assert.Contains(name, ex.Message, StringComparison.Ordinal);
        Assert.Contains($"'{value}'", ex.Message, StringComparison.Ordinal);
        Assert.Contains(allowed, ex.Message, StringComparison.Ordinal);
    }
}
