using StateMaker.Viewer.Editing;
using static StateMaker.Tests.Editing.DocumentTestHelpers;
using static StateMaker.Tests.Editing.EditingTestHelpers;

namespace StateMaker.Tests.Editing;

/// <summary>Tests for the checks of a rule when the user chooses OK (PRD 11, 59, 60).</summary>
[Collection(EditingTestGroup.Name)]
public class BuildRuleCheckTests
{
    private static BuildDocument Document() => BuildDocument.Parse("""
        {"initialState":{"step":0},"rules":[
          {"name":"One","condition":"step == 1","transformations":{"late":"1"}},
          {"name":"Two","condition":"late == 1"}]}
        """);

    private static BuildRuleModel Rule(string name, ConditionModel? condition = null, params ChangeModel[] changes) =>
        new(name, condition ?? Model(All()), changes);

    private static IReadOnlyList<EditError> Errors(BuildRuleModel rule, params NewVariable[] newVariables) =>
        Assert.Throws<EditException>(() => Document().CheckRule(null, rule, newVariables)).Errors;

    private static IEnumerable<string?> Inputs(IReadOnlyList<EditError> errors) => errors.Select(e => e.Input);

    [Fact]
    public void CheckRule_GoodRule_HasNoWarnings()
    {
        Assert.Empty(Document().CheckRule(null, Rule("New", Model(All(Is1("step"), Is1("late"))), Copy("own", "late"))));
        Assert.Empty(Document().CheckRule(0, Document().GetRules()[0]));
    }

    [Fact]
    public void CheckRule_RepeatedName_IsAWarning()
    {
        var warning = Assert.Single(Document().CheckRule(null, Rule("One")));
        Assert.Equal("name", warning.Input);
        Assert.Contains("'One'", warning.Message, StringComparison.Ordinal);

        Assert.Single(Document().CheckRule(1, Rule("One")));
        Assert.Empty(Document().CheckRule(null, Rule("one")));
    }

    [Fact]
    public void CheckRule_NewVariableThatDiffersOnlyInCase_IsAWarning()
    {
        var warnings = Document().CheckRule(null, Rule("New"),
            [new NewVariable("fine", NumberValue("1")), new NewVariable("Step", NumberValue("1"))]);

        Assert.Equal("newVariables[1].name", Assert.Single(warnings).Input);
    }

    [Fact]
    public void CheckRule_SeveralProblems_AreAllReportedAtTheirInputs()
    {
        var errors = Errors(
            Rule("", Model(All(Row("", Comparison.Equals, Number("x")), Is1("step"), Any(Is1("step"), All()))),
                Copy("a", ""), Set("b", EditorValueKind.Number, "1"), Set("b", EditorValueKind.Number, "")),
            new NewVariable("null", null), new NewVariable("ok", NumberValue("?")));

        Assert.Equal(
            [
                "newVariables[0].name", "newVariables[1].value", "name",
                "condition.group.items[0].variable", "condition.group.items[0].value", "condition.group.items[2].items[1]",
                "changes[0].source", "changes[2].value",
            ],
            Inputs(errors));
    }

    [Fact]
    public void CheckRule_UnknownVariables_AreNamedAtTheirInputs()
    {
        var errors = Errors(Rule("New",
            Model(All(Is1("step"), Any(Row("who", Comparison.Equals, Number("1")), Row("step", Comparison.Equals, Var("what"))))),
            Copy("a", "b"), Calculate("c", "step", Operation.Plus, Var("d")), Advanced("e", "(f + step) * g")));

        Assert.Equal(
            [
                ("condition.group.items[1].items[0].variable", "who"),
                ("condition.group.items[1].items[1].value", "what"),
                ("changes[0].source", "b"),
                ("changes[1].operand", "d"),
                ("changes[2].advancedText", "f"),
                ("changes[2].advancedText", "g"),
            ],
            errors.Select(e => (e.Input!, e.UnknownVariable!)));
        Assert.All(errors, e => Assert.Contains($"'{e.UnknownVariable}'", e.Message, StringComparison.Ordinal));
    }

    [Fact]
    public void CheckRule_UnknownVariableInAdvancedCondition_IsNamed()
    {
        var error = Assert.Single(Errors(Rule("New", ConditionModel.FromAdvancedText("alerts + 1 > step && 'text' != alerts"))));

        Assert.Equal(("condition.advancedText", "alerts"), (error.Input, error.UnknownVariable));
    }

    [Fact]
    public void CheckRule_NewVariables_AreKnown()
    {
        var rule = Rule("New", Model(All(Is1("a"))), Copy("b", "a"), Copy("c", "b"));

        Assert.Empty(Document().CheckRule(null, rule, [new NewVariable("a", NumberValue("1")), new NewVariable("b", null)]));
        // Without a starting value, nothing sets "a", and the rule uses it in two places.
        Assert.Equal(["condition.group.items[0].variable", "changes[0].source"], Inputs(Errors(rule, new NewVariable("a", null), new NewVariable("b", null))));
    }

    [Fact]
    public void CheckRule_PositionThatDoesNotExist_IsRefused()
    {
        AssertRefused(() => Document().CheckRule(2, Rule("x")), null);
    }

    [Fact]
    public void Condition_NestedManyTimes_CanBeReadAndKept()
    {
        var condition = "step = 1";
        for (var i = 0; i < 100; i++)
            condition = i % 2 == 0 ? $"(step = 2 || {condition})" : $"(step = 3 && {condition})";
        var json = $$"""{"initialState":{"step":0},"rules":[{"name":"x","condition":"{{condition}}"}]}""";
        var document = BuildDocument.Parse(json);

        var edited = document.ChangeRule(0, document.GetRules()[0]);

        Assert.NotNull(document.GetRules()[0].Condition!.Group);
        AssertContent(json, edited.ToJson());
    }
}
