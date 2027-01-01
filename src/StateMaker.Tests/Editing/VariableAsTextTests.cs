using StateMaker.Viewer.Editing;
using static StateMaker.Tests.Editing.DocumentTestHelpers;

namespace StateMaker.Tests.Editing;

/// <summary>Tests for turning a variable that does not exist into text (PRD 60).</summary>
[Collection(EditingTestGroup.Name)]
public class VariableAsTextTests
{
    [Theory]
    [InlineData("ui == alerts", "alerts", "ui == 'alerts'")]
    [InlineData("alerts==ui||ui!=alerts", "alerts", "'alerts'==ui||ui!='alerts'")]
    [InlineData("  ui  ==  alerts ", "alerts", "  ui  ==  'alerts' ")]
    [InlineData("ui == [new york] and ui != 'new york'", "new york", "ui == 'new york' and ui != 'new york'")]
    [InlineData("ui == {it's}", "it's", "ui == 'it\\'s'")]
    [InlineData("a == 'say \\'a\\' ' && b == \"a\"", "a", "'a' == 'say \\'a\\' ' && b == \"a\"")]
    [InlineData("ab == a && a1 == a", "a", "ab == 'a' && a1 == 'a'")]
    [InlineData("[a b] == b", "b", "[a b] == 'b'")]
    [InlineData("Max(Max, 1) == Max", "Max", "Max('Max', 1) == 'Max'")]
    [InlineData("A == a", "a", "A == 'a'")]
    public void WriteVariableAsText_ReplacesOnlyTheVariable(string expression, string name, string expected)
    {
        Assert.Equal(expected, ExpressionReader.WriteVariableAsText(expression, name));
    }

    [Theory]
    [InlineData("ui == 'alerts'", "alerts")]
    [InlineData("ui == alerts &&", "alerts")]
    [InlineData("", "alerts")]
    public void WriteVariableAsText_WhenItIsNotAVariable_IsRefused(string expression, string name)
    {
        AssertRefused(() => ExpressionReader.WriteVariableAsText(expression, name), "text");
    }
}
