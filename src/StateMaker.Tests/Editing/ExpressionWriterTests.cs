using System.Text.Json;
using StateMaker.Viewer.Editing;
using static StateMaker.Tests.Editing.EditingTestHelpers;

namespace StateMaker.Tests.Editing;

[Collection(EditingTestGroup.Name)]
public class ExpressionWriterTests
{
    private static object? Evaluate(string expression, params (string Name, object Value)[] variables) =>
        new ExpressionEvaluator().Evaluate(expression, variables.ToDictionary(v => v.Name, v => v.Value));

    private static EditException Refused(Action action, string? input)
    {
        var ex = Assert.Throws<EditException>(action);
        Assert.Equal(input, ex.Input);
        Assert.NotEmpty(ex.Message);
        return ex;
    }

    // Values

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(" alerts ")]
    [InlineData("alerts")]
    [InlineData("it's")]
    [InlineData("'")]
    [InlineData("''quoted''")]
    [InlineData("say \"hi\"")]
    [InlineData("\\")]
    [InlineData("\\'")]
    [InlineData("'\\")]
    [InlineData("C:\\new\\table")]
    [InlineData("\\u0041")]
    [InlineData("one\ntwo")]
    [InlineData("one\r\ntwo\r")]
    [InlineData("a\tb\0c")]
    [InlineData("héllo 日本語 😀")]
    [InlineData("5")]
    [InlineData("5.0")]
    [InlineData("true")]
    [InlineData("null")]
    [InlineData("2020-01-01")]
    [InlineData("a && b")]
    public void WriteValue_Text_EvaluatesToTheSameText(string content)
    {
        var written = ExpressionWriter.WriteValue(new EditorValue(EditorValueKind.Text, content));

        Assert.Equal(content, Assert.IsType<string>(Evaluate(written)));
    }

    [Fact]
    public void WriteValue_Text_HasTheFormatOfTheFiles()
    {
        Assert.Equal("'blueai'", ExpressionWriter.WriteValue(new EditorValue(EditorValueKind.Text, "blueai")));
        Assert.Equal("'a\\\\\\'b\\n'", ExpressionWriter.WriteValue(new EditorValue(EditorValueKind.Text, "a\\'b\n")));
    }

    public static TheoryData<string, object> Numbers => new()
    {
        { "0", 0 },
        { "5", 5 },
        { "-7", -7 },
        { "5.0", 5.0 },
        { "-5.0", -5.0 },
        { "0.25", 0.25 },
        { "99999999999", 99999999999L },
        { "-99999999999", -99999999999L },
        { "9223372036854775807", long.MaxValue },
        { "1E+20", 1E+20 },
        { "1e-7", 1E-07 },
    };

    [Theory]
    [MemberData(nameof(Numbers))]
    public void WriteValue_Number_KeepsValueAndType(string content, object expected)
    {
        var written = ExpressionWriter.WriteValue(new EditorValue(EditorValueKind.Number, content));

        Assert.Equal(content, written);
        Assert.Equal(expected, Evaluate(written));
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void WriteValue_TrueFalse_EvaluatesToBoolean(string content, bool expected)
    {
        var written = ExpressionWriter.WriteValue(new EditorValue(EditorValueKind.TrueFalse, content));

        Assert.Equal(content, written);
        Assert.Equal(expected, Evaluate(written));
    }

    [Theory]
    [InlineData(EditorValueKind.TrueFalse, "")]
    [InlineData(EditorValueKind.TrueFalse, "yes")]
    [InlineData(EditorValueKind.TrueFalse, null)]
    [InlineData(EditorValueKind.Text, null)]
    [InlineData(EditorValueKind.Number, null)]
    [InlineData((EditorValueKind)99, "x")]
    public void WriteValue_InvalidContent_IsRefused(EditorValueKind kind, string? content)
    {
        Refused(() => ExpressionWriter.WriteValue(new EditorValue(kind, content), "value"), "value");
    }

    // Names

    [Theory]
    [InlineData("step")]
    [InlineData("_stateId")]
    [InlineData("a1")]
    [InlineData("Step_2")]
    [InlineData("android")]
    [InlineData("order")]
    public void WriteName_PlainName_IsWrittenAsItIs(string name)
    {
        Assert.Equal(name, ExpressionWriter.WriteName(name));
    }

    [Theory]
    [InlineData("my var")]
    [InlineData("a-b")]
    [InlineData("1a")]
    [InlineData("5")]
    [InlineData("a.b")]
    [InlineData("a$")]
    [InlineData("größe")]
    [InlineData("日本")]
    [InlineData("it's")]
    [InlineData("a[b")]
    [InlineData("and")]
    [InlineData("AND")]
    [InlineData("or")]
    [InlineData("not")]
    [InlineData("true")]
    [InlineData("False")]
    [InlineData("in")]
    [InlineData("like")]
    [InlineData("is")]
    public void WriteName_OtherName_IsPutInBrackets(string name)
    {
        Assert.Equal($"[{name}]", ExpressionWriter.WriteName(name));
    }

    // A name such as true1 is valid on its own, but not in "true1 == 1".
    [Fact]
    public void WriteName_AnyName_WorksInEveryPlace()
    {
        string[] words =
        [
            "and", "or", "not", "true", "false", "in", "like", "is", "if", "mod", "div", "xor", "nan", "inf",
            "infinity", "e", "pi", "between", "null", "step", "my var", "a-b", "é",
        ];
        string[] suffixes = ["", "1", "_", "y", "E5"];
        string[] places = ["{0} == 1", "1 == {0}", "{0} == {0} && {0} == 1", "{0} == 1 || {0} == 1", "!({0} == 1)", "{0} - 1", "{0}", "1 % {0}"];

        foreach (var name in words.SelectMany(w => suffixes.SelectMany(s => new[] { w + s, (w + s).ToUpperInvariant() })))
        {
            foreach (var place in places)
            {
                var written = place.Replace("{0}", ExpressionWriter.WriteName(name), StringComparison.Ordinal);
                var bracketed = place.Replace("{0}", $"[{name}]", StringComparison.Ordinal);
                Assert.True(Parse(written) is not null, written);
                Assert.Equal(ParsedStructure(bracketed), ParsedStructure(written));
            }
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("a]b")]
    [InlineData("]")]
    [InlineData("trailing space ")]
    public void WriteName_NameThatCannotBeWritten_IsRefused(string? name)
    {
        Refused(() => ExpressionWriter.WriteName(name, "variable"), "variable");
    }

    // Number input

    [Theory]
    [InlineData("0", "0")]
    [InlineData("12", "12")]
    [InlineData("-12", "-12")]
    [InlineData("1.50", "1.50")]
    [InlineData("-0.5", "-0.5")]
    [InlineData(" 5 ", "5")]
    [InlineData("1e3", "1e3")]
    [InlineData("-9223372036854775807", "-9223372036854775807")]
    public void CheckNumber_ValidNumber_IsReturnedWithoutSpacesAround(string text, string expected)
    {
        Assert.Equal(expected, ExpressionWriter.CheckNumber(text));
        WithDecimalComma(() => Assert.Equal(expected, ExpressionWriter.CheckNumber(text)));
    }

    [Theory]
    [InlineData(null, "Enter a number")]
    [InlineData("", "Enter a number")]
    [InlineData("  ", "Enter a number")]
    [InlineData("abc", "not a number")]
    [InlineData("5a", "not a number")]
    [InlineData("-", "not a number")]
    [InlineData("--5", "not a number")]
    [InlineData("+5", "not a number")]
    [InlineData(".5", "not a number")]
    [InlineData("5.", "not a number")]
    [InlineData("007", "not a number")]
    [InlineData("1 000", "not a number")]
    [InlineData("0x10", "not a number")]
    [InlineData("NaN", "not a number")]
    [InlineData("٥", "not a number")]
    [InlineData("1,5", "decimal point")]
    [InlineData("9223372036854775808", "too large")]
    [InlineData("-9223372036854775808", "too large")]
    [InlineData("1e400", "too large")]
    public void CheckNumber_InvalidNumber_IsRefusedInPlainWords(string? text, string expectedWords)
    {
        void Check()
        {
            var ex = Refused(() => ExpressionWriter.CheckNumber(text, "value"), "value");
            Assert.Contains(expectedWords, ex.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("JSON", ex.Message, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("quote", ex.Message, StringComparison.OrdinalIgnoreCase);
        }

        Check();
        WithDecimalComma(Check);
    }

    // Conditions

    [Theory]
    [InlineData(GroupMatch.All)]
    [InlineData(GroupMatch.Any)]
    public void WriteCondition_NoRows_IsTrue(GroupMatch match)
    {
        Assert.Equal("true", ExpressionWriter.WriteCondition(Model(new ConditionGroup(match, false, []))));
    }

    [Theory]
    [InlineData(Comparison.Equals, "step == 5")]
    [InlineData(Comparison.DoesNotEqual, "step != 5")]
    [InlineData(Comparison.IsLessThan, "step < 5")]
    [InlineData(Comparison.IsAtMost, "step <= 5")]
    [InlineData(Comparison.IsGreaterThan, "step > 5")]
    [InlineData(Comparison.IsAtLeast, "step >= 5")]
    public void WriteCondition_EveryComparison_HasItsOperator(Comparison comparison, string expected)
    {
        Assert.Equal(expected, ExpressionWriter.WriteCondition(Model(All(Row("step", comparison, Number("5"))))));
    }

    public static TheoryData<ConditionGroup, string> Groups => new()
    {
        { Any(Is1("a")), "a == 1" },
        { All(Is1("a"), Is1("b"), Is1("c")), "a == 1 && b == 1 && c == 1" },
        { Any(Is1("a"), Is1("b"), Is1("c")), "a == 1 || b == 1 || c == 1" },
        { All(Row("my var", Comparison.Equals, Var("a-b"))), "[my var] == [a-b]" },
        { All(Row("ui", Comparison.Equals, Text("it's"))), "ui == 'it\\'s'" },
        { All(Row("vha", Comparison.DoesNotEqual, TrueFalse("true"))), "vha != true" },
        { All(Is1("a"), Any(Is1("b"), Is1("c"))), "a == 1 && (b == 1 || c == 1)" },
        { Any(Is1("a"), All(Is1("b"), Is1("c"))), "a == 1 || (b == 1 && c == 1)" },
        { All(Is1("a"), All(Is1("b"), Is1("c"))), "a == 1 && (b == 1 && c == 1)" },
        { All(Is1("a"), Any(Is1("b"), All(Is1("c"), Is1("d"))), Is1("e")), "a == 1 && (b == 1 || (c == 1 && d == 1)) && e == 1" },
        { Not(All(Is1("a"))), "!(a == 1)" },
        { Not(Any(Is1("a"), Is1("b"))), "!(a == 1 || b == 1)" },
        { All(Is1("a"), Not(Any(Is1("b"), Is1("c")))), "a == 1 && !(b == 1 || c == 1)" },
        { Not(All(Not(All(Is1("a"))))), "!(!(a == 1))" },
    };

    [Theory]
    [MemberData(nameof(Groups))]
    public void WriteCondition_Groups_HaveBracketsAroundEveryNestedGroup(ConditionGroup group, string expected)
    {
        Assert.Equal(expected, ExpressionWriter.WriteCondition(Model(group)));
    }

    [Fact]
    public void WriteCondition_NestedGroups_GiveTheResultOfTheModel()
    {
        var written = ExpressionWriter.WriteCondition(
            Model(All(Any(Is1("a"), Is1("b")), Not(All(Is1("b"), Is1("c"))))));

        for (var i = 0; i < 8; i++)
        {
            int a = i & 1, b = (i >> 1) & 1, c = (i >> 2) & 1;
            var expected = (a == 1 || b == 1) && !(b == 1 && c == 1);
            Assert.Equal(expected, Evaluate(written, ("a", a), ("b", b), ("c", c)));
        }
    }

    [Theory]
    [InlineData("(step + 1) * 2 < limit")]
    [InlineData("  a = 1 and not (b <> 2) ")]
    public void WriteCondition_AdvancedText_IsWrittenAsTyped(string text)
    {
        Assert.Equal(text, ExpressionWriter.WriteCondition(ConditionModel.FromAdvancedText(text)));
    }

    public static TheoryData<ConditionModel, string?> RefusedConditions => new()
    {
        { Model(All(Is1("a"), All())), "group.items[1]" },
        { Model(All(Any(Is1("a"), Not(Any())))), "group.items[0].items[1]" },
        { Model(Not(All())), "group" },
        { Model(new ConditionGroup(GroupMatch.All, false, null)), "group" },
        { Model(new ConditionGroup((GroupMatch)99, false, [Is1("a"), Is1("b")])), "group.match" },
        { Model(All(null!, Is1("a"))), "group.items[0]" },
        { Model(All(Row(null, Comparison.Equals, Number("1")))), "group.items[0].variable" },
        { Model(All(Row("a", (Comparison)99, Number("1")))), "group.items[0].comparison" },
        { Model(All(Row("a", Comparison.Equals, null))), "group.items[0].value" },
        { Model(All(Row("a", Comparison.Equals, new Operand(null, null)))), "group.items[0].value" },
        { Model(All(Row("a", Comparison.Equals, new Operand(new EditorValue(EditorValueKind.Number, "1"), "b")))), "group.items[0].value" },
        { Model(All(Is1("a"), Any(Is1("b"), Row("c", Comparison.Equals, Number("x"))))), "group.items[1].items[1].value" },
        { Model(All(Row("a", Comparison.Equals, Var("")))), "group.items[0].value" },
        { ConditionModel.FromAdvancedText(""), "advancedText" },
        { ConditionModel.FromAdvancedText("  "), "advancedText" },
        { ConditionModel.FromAdvancedText("step >= "), "advancedText" },
        { new ConditionModel(null, null), null },
        { new ConditionModel(All(), "true"), null },
    };

    [Theory]
    [MemberData(nameof(RefusedConditions))]
    public void WriteCondition_IncompleteCondition_IsRefusedAtItsInput(ConditionModel condition, string? input)
    {
        Refused(() => ExpressionWriter.WriteCondition(condition), input);
    }

    // Changes

    public static TheoryData<ChangeModel, string> Changes => new()
    {
        { Set("ui", EditorValueKind.Text, "blueai"), "'blueai'" },
        { Set("step", EditorValueKind.Number, "-5.0"), "-5.0" },
        { Set("vha", EditorValueKind.TrueFalse, "false"), "false" },
        { Copy("previous", "ui"), "ui" },
        { Copy("previous", "my var"), "[my var]" },
        { Calculate("step", "step", Operation.Plus, Number("1")), "step + 1" },
        { Calculate("step", "step", Operation.Minus, Number("-1")), "step - -1" },
        { Calculate("step", "step", Operation.Times, Number("1.5")), "step * 1.5" },
        { Calculate("step", "step", Operation.DividedBy, Var("a-b")), "step / [a-b]" },
        { Calculate("step", "step", Operation.Remainder, Var("limit")), "step % limit" },
        { Advanced("step", "(a + 1) * 2"), "(a + 1) * 2" },
    };

    [Theory]
    [MemberData(nameof(Changes))]
    public void WriteChange_EveryAction_HasItsExpression(ChangeModel change, string expected)
    {
        Assert.Equal(expected, ExpressionWriter.WriteChange(change));
    }

    public static TheoryData<ChangeModel, string> RefusedChanges => new()
    {
        { Copy("", "a"), "variable" },
        { new ChangeModel(null, ChangeAction.Set), "variable" },
        { new ChangeModel("a", ChangeAction.Set), "value" },
        { Set("a", EditorValueKind.Number, "x"), "value" },
        { new ChangeModel("a", ChangeAction.Copy), "source" },
        { Calculate("a", "", Operation.Plus, Number("1")), "source" },
        { Calculate("a", "b", (Operation)99, Number("1")), "operation" },
        { Calculate("a", "b", Operation.Plus, null!), "operand" },
        { Calculate("a", "b", Operation.Plus, Text("1")), "operand" },
        { Calculate("a", "b", Operation.Plus, TrueFalse("true")), "operand" },
        { new ChangeModel("a", ChangeAction.Advanced), "advancedText" },
        { Advanced("a", "(b"), "advancedText" },
        { new ChangeModel("a", (ChangeAction)99), "action" },
    };

    [Theory]
    [MemberData(nameof(RefusedChanges))]
    public void WriteChange_IncompleteChange_IsRefusedAtItsInput(ChangeModel change, string input)
    {
        Refused(() => ExpressionWriter.WriteChange(change), input);
    }

    // The page exchanges the models as JSON.

    [Fact]
    public void Models_SentAsJson_ComeBackTheSame()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var condition = Model(All(Is1("a"), Not(Any(Row("b", Comparison.IsAtMost, Var("c"))))));
        var change = Calculate("step", "step", Operation.DividedBy, Number("5.0"));

        var conditionJson = JsonSerializer.Serialize(condition, options);
        Assert.Contains("\"comparison\":\"IsAtMost\"", conditionJson, StringComparison.Ordinal);

        AssertSame(condition, JsonSerializer.Deserialize<ConditionModel>(conditionJson, options)!);
        Assert.Equal(change,
            JsonSerializer.Deserialize<ChangeModel>(JsonSerializer.Serialize(change, options), options));
    }
}
