using StateMaker.Viewer.Editing;
using static StateMaker.Tests.Editing.DocumentTestHelpers;
using static StateMaker.Tests.Editing.EditingTestHelpers;

namespace StateMaker.Tests.Editing;

[Collection(EditingTestGroup.Name)]
public class FilterDocumentTests
{
    private const string First = """{"id":1.0,"condition":"step=1","attributes":{"a":5.0,"n":null,"l":[1,2.0],"o":{"k":1}},"note":"x"}""";
    private const string Second = """{"condition":"step % 2 == 0","note":"y"}""";
    private const string Third = """{"condition":"a >=","attributes":null}""";

    private static string Filter(params string[] rules) => $$"""{"about":"it's","filters":[{{string.Join(",", rules)}}],"z":[1.0]}""";

    private static readonly string Json = Filter(First, Second, Third);

    private static void Check(string expectedJson, Func<List<FilterRuleModel>, IEnumerable<FilterRuleModel>> edit)
    {
        var original = FilterDocument.Parse(Json);

        var edited = original.WithRules(edit([.. original.GetRules()]).ToList());

        AssertContent(expectedJson, edited.ToJson());
        AssertContent(Json, original.ToJson());
        FilterDefinitionLoader.LoadFromJson(edited.ToJson());
    }

    private static FilterRuleModel New(ConditionGroup condition, params NamedValue[] attributes) =>
        new(null, Model(condition), attributes);

    private static string WithAttributes(string attributes) =>
        First.Replace("""{"a":5.0,"n":null,"l":[1,2.0],"o":{"k":1}}""", attributes, StringComparison.Ordinal);

    [Fact]
    public void ToJson_OfEverySampleFilter_HasTheSameContent()
    {
        var files = SampleFiles("filter_*.json").ToList();

        Assert.True(files.Count > 10, $"Only {files.Count} files were found.");
        Assert.All(files, path =>
        {
            var json = File.ReadAllText(path);
            var document = FilterDocument.Parse(json);
            AssertContent(json, document.ToJson());
            AssertContent(json, document.WithRules(document.GetRules()).ToJson());
        });
    }

    [Theory]
    [InlineData("""{"filters":[]}""")]
    [InlineData("""{"filters":1,"filters":[{"condition":"a","condition":"b","attributes":{"x":1,"y":2,"x":3.0}}]}""")]
    public void ToJson_WithoutEdits_HasTheSameContent(string json)
    {
        AssertContent(json, FilterDocument.Parse(json).ToJson());
    }

    [Fact]
    public void Empty_IsAFilterWithoutRules()
    {
        AssertContent("""{"filters":[]}""", FilterDocument.Empty.ToJson());
        Assert.Empty(FilterDocument.Empty.GetRules());
        AssertContent("""{"filters":[{"condition":"true"}]}""", FilterDocument.Empty.WithRules([New(All())]).ToJson());
    }

    [Fact]
    public void GetRules_ReadsConditionsAndAttributes()
    {
        var rules = FilterDocument.Parse(Json).GetRules();

        Assert.Equal([0, 1, 2], rules.Select(r => r.OriginalPosition));
        AssertSame(Model(All(Is1("step"))), rules[0].Condition);
        Assert.Equal(
            [
                new NamedValue("a", NumberValue("5.0")), new NamedValue("n", null, "null"),
                new NamedValue("l", null, "[1,2.0]"), new NamedValue("o", null, "{\"k\":1}"),
            ],
            rules[0].Attributes);
        Assert.Empty(rules[1].Attributes!);
        Assert.Empty(rules[2].Attributes!);
    }

    [Fact]
    public void WithRules_WhatWasRead_ChangesNothing() => Check(Json, rules => rules);

    [Fact]
    public void WithRules_NoRules_IsAllowed() => Check(Filter(), _ => []);

    [Fact]
    public void WithRules_AddedRule()
    {
        Check(Filter(First, """{"condition":"ui == 'a'","attributes":{"color":"red","on":true}}""", Second, Third),
            rules =>
            {
                rules.Insert(1, New(All(Row("ui", Comparison.Equals, Text("a"))),
                    new NamedValue("color", TextValue("red")), new NamedValue("on", TrueFalseValue("true"))));
                return rules;
            });
    }

    [Fact]
    public void WithRules_DeletedRule() => Check(Filter(First, Third), rules => [rules[0], rules[2]]);

    [Fact]
    public void WithRules_DuplicatedRule_KeepsUnknownProperties() =>
        Check(Filter(First, First, Second, Third), rules => [rules[0], rules[0], rules[1], rules[2]]);

    [Fact]
    public void WithRules_MovedRules() => Check(Filter(Third, First, Second), rules => [rules[2], rules[0], rules[1]]);

    [Fact]
    public void WithRules_ChangedCondition_KeepsTheRest()
    {
        Check(Filter(First.Replace("step=1", "b == 1", StringComparison.Ordinal), Second, Third),
            rules => [rules[0] with { Condition = Model(All(Is1("b"))) }, rules[1], rules[2]]);
    }

    [Fact]
    public void WithRules_ChangedAttributes_KeepOtherValuesAndTheCondition()
    {
        // Changes "a", renames "n", deletes "l", keeps "o" and adds "new".
        Check(Filter(WithAttributes("""{"a":"5","renamed":null,"o":{"k":1},"new":1}"""), Second, Third),
            rules =>
            [
                rules[0] with
                {
                    Attributes =
                    [
                        new NamedValue("a", TextValue("5")), rules[0].Attributes![1] with { Name = "renamed" },
                        rules[0].Attributes![3], new NamedValue("new", NumberValue("1")),
                    ],
                },
                rules[1], rules[2],
            ]);
    }

    [Fact]
    public void WithRules_AllAttributesDeletedOrFirstAdded()
    {
        Check(Filter(WithAttributes("{}"), """{"condition":"step % 2 == 0","note":"y","attributes":{"x":1}}""", """{"condition":"a >=","attributes":{"x":1}}"""),
            rules =>
            [
                rules[0] with { Attributes = null },
                rules[1] with { Attributes = [new NamedValue("x", NumberValue("1"))] },
                rules[2] with { Attributes = [new NamedValue("x", NumberValue("1"))] },
            ]);
    }

    [Fact]
    public void WithRules_RenamedAttributeWithANumberTooLargeToEdit_KeepsTheNumber()
    {
        var document = FilterDocument.Parse("""{"filters":[{"condition":"true","attributes":{"a":12345678901234567890}}]}""");
        var rule = document.GetRules()[0];

        var edited = document.WithRules([rule with { Attributes = [rule.Attributes![0] with { Name = "b" }] }]);

        AssertContent("""{"filters":[{"condition":"true","attributes":{"b":12345678901234567890}}]}""", edited.ToJson());
    }

    public static TheoryData<FilterRuleModel, string> RefusedRules => new()
    {
        { null!, "rules[1]" },
        { new FilterRuleModel(null, null, []), "rules[1].condition" },
        { New(All(Row("", Comparison.Equals, Number("1")))), "rules[1].condition.group.items[0].variable" },
        { new FilterRuleModel(-1, Model(All()), []), "rules[1]" },
        { new FilterRuleModel(3, Model(All()), []), "rules[1]" },
        { New(All(), new NamedValue("", TextValue("x"))), "rules[1].attributes[0].name" },
        { New(All(), new NamedValue(" ", TextValue("x"))), "rules[1].attributes[0].name" },
        { New(All(), new NamedValue("a", TextValue("x")), new NamedValue("a", TextValue("y"))), "rules[1].attributes[1].name" },
        { New(All(), new NamedValue("a", NumberValue("x"))), "rules[1].attributes[0].value" },
        { New(All(), new NamedValue("a", null)), "rules[1].attributes[0].value" },
        { New(All(), new NamedValue("a", null, "{oops")), "rules[1].attributes[0].value" },
        { New(All(), [null!]), "rules[1].attributes[0]" },
    };

    [Theory]
    [MemberData(nameof(RefusedRules))]
    public void WithRules_InvalidRule_IsRefusedAtItsInput(FilterRuleModel rule, string input)
    {
        AssertRefused(() => FilterDocument.Parse(Json).WithRules([New(All()), rule]), input);
    }

    [Theory]
    [InlineData("[1,2.0]")]
    [InlineData("[ 1, 2 ]")]
    [InlineData("[\n        1,\n        2\n      ]")]
    [InlineData("[\r\n  1,\r\n  2\r\n]")]
    [InlineData("{ \"k\": [1, {}], \"q\": \"it's é\" }")]
    [InlineData("[]")]
    public void WithRules_ListOrObject_KeepsItsText(string value)
    {
        // The loader gives the states of the machine the text of the value, including its layout.
        var original = FilterDocument.Parse(
            $$$"""{"filters":[{"condition":"a = 1","attributes":{"x":{{{value}}},"y":1}},{"condition":"b = 1"}]}""");
        var rules = original.GetRules();
        var changed = rules[0] with { Attributes = [rules[0].Attributes![0], new NamedValue("y", NumberValue("2"))] };

        foreach (var edited in new[] { original.WithRules([rules[1], rules[0]]), original.WithRules([rules[1], changed]) })
        {
            var again = FilterDocument.Parse(edited.ToJson());
            Assert.Equal(value, Load(edited));
            Assert.Equal(value, Load(again.WithRules(again.GetRules())));
        }

        static object? Load(FilterDocument document) =>
            FilterDefinitionLoader.LoadFromJson(document.ToJson()).Filters[1].Attributes["x"];
    }
}
