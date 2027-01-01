using StateMaker.Viewer.Editing;
using static StateMaker.Tests.Editing.EditingTestHelpers;

namespace StateMaker.Tests.Editing;

[Collection(EditingTestGroup.Name)]
public class ExpressionDescriberTests
{
    private static ConditionRow TextRow(string content) => Row("ui", Comparison.Equals, Text(content));

    public static TheoryData<ConditionGroup, string> Conditions => new()
    {
        { All(), "Always" },
        { Any(), "Always" },

        // Comparisons
        { All(Row("step", Comparison.Equals, Number("5"))), "step equals 5" },
        { All(Row("step", Comparison.DoesNotEqual, Number("5"))), "step does not equal 5" },
        { All(Row("step", Comparison.IsLessThan, Number("5"))), "step is less than 5" },
        { All(Row("step", Comparison.IsAtMost, Number("5"))), "step is at most 5" },
        { All(Row("step", Comparison.IsGreaterThan, Number("5"))), "step is greater than 5" },
        { All(Row("step", Comparison.IsAtLeast, Number("-5.0"))), "step is at least -5.0" },
        { All(Row("vha", Comparison.Equals, TrueFalse("true"))), "vha is true" },
        { All(Row("vha", Comparison.DoesNotEqual, TrueFalse("false"))), "vha is not false" },
        { All(Row("vha", Comparison.IsLessThan, TrueFalse("true"))), "vha is less than true" },
        { All(Row("step", Comparison.IsLessThan, Var("limit"))), "step is less than the value of limit" },
        { All(Row("_stateId", Comparison.Equals, Text("S0"))), "State ID equals S0" },
        { All(Row("a", Comparison.Equals, Var("_stateId"))), "a equals the value of State ID" },

        // Text that could be misread is shown in quotes.
        { All(TextRow("alerts")), "ui equals alerts" },
        { All(TextRow("")), "ui equals empty text" },
        { All(TextRow(" ")), "ui equals \" \"" },
        { All(TextRow("alerts ")), "ui equals \"alerts \"" },
        { All(TextRow("New York")), "ui equals \"New York\"" },
        { All(TextRow("5")), "ui equals \"5\"" },
        { All(TextRow("true")), "ui equals \"true\"" },
        { All(TextRow("or")), "ui equals \"or\"" },
        { All(TextRow("it's")), "ui equals \"it's\"" },
        { All(TextRow("one\r\ntwo\nthree")), "ui equals \"one↵two↵three\"" },
        { All(TextRow("größe")), "ui equals größe" },

        // Groups
        { All(Is1("a"), Is1("b")), "a equals 1 and b equals 1" },
        { Any(Is1("a"), Is1("b"), Is1("c")), "a equals 1 or b equals 1 or c equals 1" },
        {
            All(TextRow("alerts"), Any(Row("step", Comparison.IsLessThan, Number("5")), Row("vha", Comparison.Equals, TrueFalse("true")))),
            "ui equals alerts, and either step is less than 5 or vha is true"
        },
        { Any(Is1("a"), All(Is1("b"), Is1("c"))), "a equals 1, or both b equals 1 and c equals 1" },
        { Any(Is1("a"), All(Is1("b"), Is1("c"), Is1("d"))), "a equals 1, or all of b equals 1 and c equals 1 and d equals 1" },
        { All(Any(Is1("a"), Is1("b")), Any(Is1("c"), Is1("d"))), "either a equals 1 or b equals 1, and either c equals 1 or d equals 1" },
        {
            All(Is1("a"), Any(Is1("b"), All(Is1("c"), Is1("d"))), Is1("e")),
            "a equals 1, and (b equals 1, or both c equals 1 and d equals 1), and e equals 1"
        },

        // A group with one item reads as the item.
        { All(Any(Is1("a"), Is1("b"))), "a equals 1 or b equals 1" },
        { All(Is1("a"), Any(Is1("b"))), "a equals 1 and b equals 1" },

        // Not
        { Not(All(Is1("a"))), "not (a equals 1)" },
        { Not(Any(Is1("a"), Is1("b"))), "not (a equals 1 or b equals 1)" },
        { All(Is1("a"), Not(Any(Is1("b"), Is1("c")))), "a equals 1 and not (b equals 1 or c equals 1)" },
        { Not(All(Not(All(Is1("a"))))), "not (not (a equals 1))" },
        { Not(All(Is1("a"), Any(Is1("b"), Is1("c")))), "not (a equals 1, and either b equals 1 or c equals 1)" },
    };

    [Theory]
    [MemberData(nameof(Conditions))]
    public void DescribeCondition_Rows_ReadAsPlainWords(ConditionGroup group, string expected)
    {
        Assert.Equal(expected, ExpressionDescriber.DescribeCondition(Model(group)));
    }

    [Fact]
    public void DescribeCondition_AdvancedText_IsShownAsTyped()
    {
        Assert.Equal(" (step+1)*2 < limit",
            ExpressionDescriber.DescribeCondition(ConditionModel.FromAdvancedText(" (step+1)*2 < limit")));
    }

    public static TheoryData<ChangeModel, string> Changes => new()
    {
        { Set("ui", EditorValueKind.Text, "blueai"), "set ui to blueai" },
        { Set("ui", EditorValueKind.Text, ""), "set ui to empty text" },
        { Set("step", EditorValueKind.Number, "5.0"), "set step to 5.0" },
        { Set("vha", EditorValueKind.TrueFalse, "true"), "set vha to true" },
        { Copy("previous", "ui"), "set previous to the value of ui" },
        { Calculate("step", "step", Operation.Plus, Number("1")), "set step to step plus 1" },
        { Calculate("step", "a", Operation.Minus, Var("b")), "set step to a minus b" },
        { Calculate("step", "step", Operation.Times, Number("2")), "set step to step times 2" },
        { Calculate("step", "step", Operation.DividedBy, Number("2")), "set step to step divided by 2" },
        { Calculate("step", "step", Operation.Remainder, Number("2")), "set step to the remainder of step divided by 2" },
        { Advanced("step", "(a + 1) * 2"), "set step to (a + 1) * 2" },
    };

    [Theory]
    [MemberData(nameof(Changes))]
    public void DescribeChange_EveryAction_ReadsAsPlainWords(ChangeModel change, string expected)
    {
        Assert.Equal(expected, ExpressionDescriber.DescribeChange(change));
    }

    [Fact]
    public void Describe_UnknownEnumerationValue_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ExpressionDescriber.DescribeCondition(Model(All(Row("a", (Comparison)99, Number("1"))))));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ExpressionDescriber.DescribeChange(Calculate("a", "b", (Operation)99, Number("1"))));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ExpressionDescriber.DescribeChange(new ChangeModel("a", (ChangeAction)99)));
    }
}
