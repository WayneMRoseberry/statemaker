using StateMaker.Viewer.Editing;
using static StateMaker.Tests.Editing.EditingTestHelpers;

namespace StateMaker.Tests.Editing;

[Collection(EditingTestGroup.Name)]
public class ExpressionReaderTests
{
    public static TheoryData<string, ConditionGroup> ReadableConditions => new()
    {
        { "true", All() },
        { "(True)", All() },
        { "a == 1", All(Is1("a")) },
        { "step != 5", All(Row("step", Comparison.DoesNotEqual, Number("5"))) },
        { "step < 5", All(Row("step", Comparison.IsLessThan, Number("5"))) },
        { "step <= 5", All(Row("step", Comparison.IsAtMost, Number("5"))) },
        { "step > 5", All(Row("step", Comparison.IsGreaterThan, Number("5"))) },
        { "step >= 5", All(Row("step", Comparison.IsAtLeast, Number("5"))) },

        // Values
        { "a == 5.0", All(Row("a", Comparison.Equals, Number("5.0"))) },
        { "a == 0.25", All(Row("a", Comparison.Equals, Number("0.25"))) },
        { "a == -7", All(Row("a", Comparison.Equals, Number("-7"))) },
        { "a == -5.0", All(Row("a", Comparison.Equals, Number("-5.0"))) },
        { "a == 99999999999", All(Row("a", Comparison.Equals, Number("99999999999"))) },
        { "a == 1e20", All(Row("a", Comparison.Equals, Number("1E+20"))) },
        { "a == 'it\\'s \\\\ \\n'", All(Row("a", Comparison.Equals, Text("it's \\ \n"))) },
        { "a == \"x\"", All(Row("a", Comparison.Equals, Text("x"))) },
        { "a == ''", All(Row("a", Comparison.Equals, Text(""))) },
        { "a == '5'", All(Row("a", Comparison.Equals, Text("5"))) },
        { "a == TRUE", All(Row("a", Comparison.Equals, TrueFalse("true"))) },
        { "a == false", All(Row("a", Comparison.Equals, TrueFalse("false"))) },
        { "[my var] == [a-b]", All(Row("my var", Comparison.Equals, Var("a-b"))) },
        { "{my var} == [true]", All(Row("my var", Comparison.Equals, Var("true"))) },

        // Groups
        { "a == 1 && b == 1 && c == 1", All(Is1("a"), Is1("b"), Is1("c")) },
        { "a == 1 || b == 1 || c == 1", Any(Is1("a"), Is1("b"), Is1("c")) },
        { "a == 1 && b == 1 || c == 1", Any(All(Is1("a"), Is1("b")), Is1("c")) },
        { "a == 1 || b == 1 && c == 1", Any(Is1("a"), All(Is1("b"), Is1("c"))) },
        { "a == 1 && (b == 1 || c == 1)", All(Is1("a"), Any(Is1("b"), Is1("c"))) },
        { "a == 1 && (b == 1 && c == 1)", All(Is1("a"), All(Is1("b"), Is1("c"))) },
        { "!(a == 1)", Not(All(Is1("a"))) },
        { "!(a == 1 || b == 1)", Not(Any(Is1("a"), Is1("b"))) },
        { "!!(a == 1)", Not(All(Not(All(Is1("a"))))) },
        { "a == 1 && !(b == 1 || c == 1)", All(Is1("a"), Not(Any(Is1("b"), Is1("c")))) },

        // Older spellings and extra brackets
        { "a = 1", All(Is1("a")) },
        { "a <> 1", All(Row("a", Comparison.DoesNotEqual, Number("1"))) },
        { "a = 1 and b = 1 OR not (c = 1)", Any(All(Is1("a"), Is1("b")), Not(All(Is1("c")))) },
        { "((a == 1) && ((b) == (1)))", All(Is1("a"), Is1("b")) },
        { "(a == 1 && b == 1) && c == 1", All(Is1("a"), Is1("b"), Is1("c")) },
    };

    [Theory]
    [MemberData(nameof(ReadableConditions))]
    public void ReadCondition_ThatRowsCanRepresent_GivesRowsWithTheSameStructure(string expression, ConditionGroup expected)
    {
        void Check()
        {
            var reading = ExpressionReader.ReadCondition(expression);

            Assert.Null(reading.Reason);
            AssertSame(Model(expected), reading.Condition);
            Assert.Equal(ParsedStructure(expression),
                ParsedStructure(ExpressionWriter.WriteCondition(reading.Condition)));
        }

        Check();
        WithDecimalComma(Check);
    }

    [Theory]
    [MemberData(nameof(ExpressionWriterTests.Groups), MemberType = typeof(ExpressionWriterTests))]
    public void ReadCondition_OfWrittenGroups_WritesTheSameExpression(ConditionGroup group, string written)
    {
        Assert.NotNull(group);

        var reading = ExpressionReader.ReadCondition(written);

        Assert.Null(reading.Reason);
        Assert.Equal(written, ExpressionWriter.WriteCondition(reading.Condition));
    }

    [Theory]
    [InlineData("step % 2 == 0", "calculation")]
    [InlineData("a == b + 1", "calculation")]
    [InlineData("a == -b", "calculation")]
    [InlineData("a == -(-7)", "calculation")]
    [InlineData("Max(a, b) == 1", "function")]
    [InlineData("a == Abs(b)", "function")]
    [InlineData("if(a, b, c)", "function")]
    [InlineData("1 == a", "starts with a value")]
    [InlineData("'x' == a", "starts with a value")]
    [InlineData("-1 == a", "starts with a value")]
    [InlineData("a", "on its own")]
    [InlineData("!a", "on its own")]
    [InlineData("a == 1 && b", "on its own")]
    [InlineData("a && b == 1", "on its own")]
    [InlineData("false", "on its own")]
    [InlineData("!true", "on its own")]
    [InlineData("a == 1 && true", "on its own")]
    [InlineData("5", "on its own")]
    [InlineData("a == null", "null")]
    [InlineData("null == a", "null")]
    [InlineData("null", "null")]
    [InlineData("a == 1 == true", "compares")]
    [InlineData("a == (b == 1)", "compares")]
    [InlineData("a == (b == 1 && c == 1)", "compares")]
    [InlineData("! a == 1", "compares")]
    [InlineData("a == !b", "compares")]
    [InlineData("a in (1, 2)", "cannot show")]
    [InlineData("a like 'x'", "cannot show")]
    [InlineData("a == (b ? 1 : 2)", "cannot show")]
    [InlineData("a ? b : c", "cannot show")]
    [InlineData("a == 1e400", "cannot show")]
    [InlineData("{a]b} == 1", "cannot show")]
    [InlineData("step >= ", "not a valid expression")]
    [InlineData("", "not a valid expression")]
    [InlineData("ui == 'alerts", "not a valid expression")]
    public void ReadCondition_ThatRowsCannotRepresent_GivesAdvancedTextAndReason(string expression, string expectedWords)
    {
        var reading = ExpressionReader.ReadCondition(expression);

        Assert.Equal(ConditionModel.FromAdvancedText(expression), reading.Condition);
        Assert.Contains(expectedWords, reading.Reason, StringComparison.Ordinal);
    }

    public static TheoryData<string, ChangeModel> ReadableChanges => new()
    {
        { "'blueai'", Set("x", EditorValueKind.Text, "blueai") },
        { "'5'", Set("x", EditorValueKind.Text, "5") },
        { "5", Set("x", EditorValueKind.Number, "5") },
        { "-5.0", Set("x", EditorValueKind.Number, "-5.0") },
        { "true", Set("x", EditorValueKind.TrueFalse, "true") },
        { "ui", Copy("x", "ui") },
        { "([my var])", Copy("x", "my var") },
        { "step + 1", Calculate("x", "step", Operation.Plus, Number("1")) },
        { "step - -1", Calculate("x", "step", Operation.Minus, Number("-1")) },
        { "step * 1.5", Calculate("x", "step", Operation.Times, Number("1.5")) },
        { "step / b", Calculate("x", "step", Operation.DividedBy, Var("b")) },
        { "(step % [a-b])", Calculate("x", "step", Operation.Remainder, Var("a-b")) },
    };

    [Theory]
    [MemberData(nameof(ReadableChanges))]
    public void ReadChange_SimpleChange_HasTheSimplestActionWithTheSameStructure(string expression, ChangeModel expected)
    {
        void Check()
        {
            var change = ExpressionReader.ReadChange("x", expression);

            Assert.Equal(expected, change);
            Assert.Equal(ParsedStructure(expression), ParsedStructure(ExpressionWriter.WriteChange(change)));
        }

        Check();
        WithDecimalComma(Check);
    }

    [Theory]
    [InlineData("(a + 1) * 2")]
    [InlineData("a + 1 + 2")]
    [InlineData("1 + a")]
    [InlineData("a + 'x'")]
    [InlineData("a + true")]
    [InlineData("a + null")]
    [InlineData("null + 1")]
    [InlineData("null")]
    [InlineData("-a")]
    [InlineData("!a")]
    [InlineData("a == 1")]
    [InlineData("a ** 2")]
    [InlineData("Max(a, b)")]
    [InlineData("a ? 1 : 2")]
    [InlineData("1e400")]
    [InlineData("{a]b}")]
    [InlineData("a +")]
    [InlineData("")]
    public void ReadChange_OtherExpression_IsAdvancedText(string expression)
    {
        Assert.Equal(Advanced("x", expression), ExpressionReader.ReadChange("x", expression));
    }

    [Theory]
    [InlineData("a == 1 and b <> 2", "((a) = 1) && [b] != 2", true)]
    [InlineData("!(a == 1)", "not (a = 1)", true)]
    [InlineData("a == 5", "a == 5.0", false)]
    [InlineData("a == 5", "a == '5'", false)]
    [InlineData("a == 1", "a == 2", false)]
    [InlineData("a == 1", "b == 1", false)]
    [InlineData("a == 1", "A == 1", false)]
    [InlineData("a == 1", "a != 1", false)]
    [InlineData("a == -1", "a == 1", false)]
    [InlineData("a == -1", "a == ~1", false)]
    [InlineData("a == 1 && (b == 1 && c == 1)", "a == 1 && b == 1 && c == 1", false)]
    [InlineData("Max(a, b)", "Max(a, b)", false)] // In doubt, so not the same.
    [InlineData("a ==", "a ==", false)]
    [InlineData("a", "a ==", false)]
    public void HaveSameStructure_ComparesParsedStructure(string first, string second, bool expected)
    {
        Assert.Equal(expected, ExpressionReader.HaveSameStructure(first, second));
    }

    [Fact]
    public void ReadCondition_VeryLongCondition_OpensAsRows()
    {
        var expression = string.Join(" && ", Enumerable.Range(0, 1000).Select(i => $"v{i} == {i}"));

        var reading = ExpressionReader.ReadCondition(expression);

        Assert.Equal(1000, reading.Condition.Group!.Items!.Count);
        Assert.Equal(expression, ExpressionWriter.WriteCondition(reading.Condition));
    }
}
