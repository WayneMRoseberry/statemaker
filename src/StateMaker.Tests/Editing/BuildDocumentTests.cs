using StateMaker.Viewer.Editing;
using static StateMaker.Tests.Editing.DocumentTestHelpers;
using static StateMaker.Tests.Editing.EditingTestHelpers;

namespace StateMaker.Tests.Editing;

[Collection(EditingTestGroup.Name)]
public class BuildDocumentTests
{
    // Has unknown properties at every level and expressions in older or unusual spellings.
    private const string Json = """
        {
          "comment": "it's <kept> é",
          "initialState": { "step": 0, "ratio": 5.0, "ui": "step", "on": true, "none": null, "list": [1, 2.0], "my var": 1 },
          "rules": [
            { "name": "First", "note": { "a": [1.0, null] }, "condition": "step=1 and ui <> 'step'",
              "transformations": { "step": "step+1", "ui": "'step'" } },
            { "type": "declarative", "name": "Second", "condition": "( ratio < 5.0 )",
              "transformations": { "late": "step", "ratio": "(ratio + 1) * 2" } },
            { "name": "Third", "condition": "late == 1" }
          ],
          "config": { "maxStates": 20, "logLevel": "DEBUG" },
          "extra": [ { "x": 1.50 } ]
        }
        """;

    private static BuildDocument Document() => BuildDocument.Parse(Json);

    private static BuildRuleModel Rule(string? name, ConditionGroup? condition = null, params ChangeModel[] changes) =>
        new(name, Model(condition ?? All()), changes);

    private static string[] RuleNames(BuildDocument document) =>
        document.GetRules().Select(r => r.Name!).ToArray();

    /// <summary>Checks the edit, that the loader accepts it, and that the original document is
    /// unchanged.</summary>
    private static BuildDocument Check(string expectedJson, Func<BuildDocument, BuildDocument> edit, string json = Json)
    {
        var original = BuildDocument.Parse(json);

        var edited = edit(original);

        AssertContent(expectedJson, edited.ToJson());
        AssertContent(json, original.ToJson());
        new BuildDefinitionLoader().LoadFromJson(edited.ToJson());
        return edited;
    }

    private static string Replace(string oldText, string newText)
    {
        Assert.Contains(oldText, Json, StringComparison.Ordinal);
        return Json.Replace(oldText, newText, StringComparison.Ordinal);
    }

    // Reading and writing

    [Fact]
    public void ToJson_OfEverySampleBuildFile_HasTheSameContent()
    {
        var files = SampleFiles("*build*.json").ToList();

        Assert.True(files.Count > 20, $"Only {files.Count} files were found.");
        Assert.All(files, path =>
        {
            var json = File.ReadAllText(path);
            AssertContent(json, BuildDocument.Parse(json).ToJson());
        });
    }

    [Theory]
    [InlineData(Json)]
    [InlineData("""{"rules":[],"initialState":{}}""")]
    [InlineData("""{"initialState":{"a":1,"b":2,"a":5.0},"rules":[{"name":"x","name":"y","condition":"true"}],"rules":[{"name":"z","condition":"a = 1","condition":"b = 1"}]}""")]
    [InlineData("""{"initialState":{"big":12345678901234567890,"e":1e400,"n":-0.0},"rules":[],"config":{}}""")]
    [InlineData("""{"initialState":{"o":{"k":1,"k":[{"z":1,"z":2}]}},"rules":[]}""")]
    public void ToJson_WithoutEdits_HasTheSameContent(string json)
    {
        AssertContent(json, BuildDocument.Parse(json).ToJson());
    }

    [Fact]
    public void ToJson_IsIndentedAndReadable()
    {
        var json = Document().ToJson();

        Assert.StartsWith("{\n  \"comment\": \"it's <kept> é\",\n  \"initialState\": {\n    \"step\": 0,", json, StringComparison.Ordinal);
        Assert.Contains("'step'", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_IsAnEmptyBuildFile()
    {
        AssertContent("""{"initialState":{},"rules":[]}""", BuildDocument.Empty.ToJson());
        Assert.Empty(new BuildDefinitionLoader().LoadFromJson(BuildDocument.Empty.ToJson()).Rules);
        Assert.Empty(BuildDocument.Empty.GetRules());
        Assert.Empty(BuildDocument.Empty.GetInitialState());
        Assert.Empty(BuildDocument.Empty.GetKnownVariables());
        Assert.Equal(new ConfigurationModel(null, null, null), BuildDocument.Empty.GetConfiguration());
    }

    [Fact]
    public void GetRules_ReadsConditionsAndChanges()
    {
        var rules = Document().GetRules();

        Assert.Equal(["First", "Second", "Third"], rules.Select(r => r.Name));
        AssertSame(Model(All(Is1("step"), Row("ui", Comparison.DoesNotEqual, Text("step")))), rules[0].Condition);
        Assert.Equal([Copy("late", "step"), Advanced("ratio", "(ratio + 1) * 2")], rules[1].Changes);
        Assert.Empty(rules[2].Changes!);
    }

    [Fact]
    public void GetInitialState_KeepsTypesAndShowsOtherValuesAsJson()
    {
        Assert.Equal(
            [
                new NamedValue("step", NumberValue("0")),
                new NamedValue("ratio", NumberValue("5.0")),
                new NamedValue("ui", TextValue("step")),
                new NamedValue("on", TrueFalseValue("true")),
                new NamedValue("none", null, "null"),
                new NamedValue("list", null, "[1,2.0]"),
                new NamedValue("my var", NumberValue("1")),
            ],
            Document().GetInitialState());
    }

    [Theory]
    [InlineData("12345678901234567890")]
    [InlineData("1e400")]
    public void GetInitialState_NumberTooLargeForAnExpression_IsReadOnly(string number)
    {
        var json = $$"""{"initialState":{"big":{{number}}},"rules":[]}""";

        Assert.Equal([new NamedValue("big", null, number)], BuildDocument.Parse(json).GetInitialState());
    }

    // Rules

    [Fact]
    public void AddRule_IsPlacedLast()
    {
        Check(
            Replace("""{ "name": "Third", "condition": "late == 1" }""",
                """{ "name": "Third", "condition": "late == 1" }, {"name":"New","condition":"step == 1","transformations":{"ui":"'it\\'s'"}}"""),
            d => d.AddRule(Rule("New", All(Is1("step")), Set("ui", EditorValueKind.Text, "it's"))));
    }

    [Fact]
    public void AddRule_ToEmptyDocument_IsTheOnlyRule()
    {
        Check("""{"initialState":{},"rules":[{"name":"Only","condition":"true"}]}""",
            d => d.AddRule(Rule("Only")), BuildDocument.Empty.ToJson());
    }

    [Fact]
    public void AddRule_WithNameThatIsInUse_IsAllowed()
    {
        Assert.Equal(["First", "Second", "Third", "First"], RuleNames(Document().AddRule(Rule("First"))));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Rule_WithoutName_IsRefused(string? name)
    {
        AssertRefused(() => Document().AddRule(Rule(name)), "name");
        AssertRefused(() => Document().ChangeRule(0, Rule(name)), "name");
    }

    [Fact]
    public void Rule_WithInvalidPart_IsRefusedAtThatInput()
    {
        AssertRefused(() => Document().AddRule(new BuildRuleModel("x", null, [])), "condition");
        AssertRefused(() => Document().AddRule(new BuildRuleModel("x", new ConditionModel(null, null), [])), "condition");
        AssertRefused(() => Document().AddRule(Rule("x", All(Row("step", Comparison.Equals, Number("z"))))),
            "condition.group.items[0].value");
        AssertRefused(() => Document().AddRule(Rule("x", null, Copy("ui", "step"), Copy("step", ""))), "changes[1].source");
        AssertRefused(() => Document().AddRule(Rule("x", null, Copy("ui", "step"), null!)), "changes[1]");
        AssertRefused(() => Document().AddRule(Rule("x", null, Copy("ui", "step"), Copy("ui", "ratio"))), "changes[1].variable", "ui");
        Assert.Empty(Document().AddRule(new BuildRuleModel("x", Model(All()), null)).GetRules()[3].Changes!);
    }

    [Fact]
    public void ChangeRule_WithWhatWasRead_ChangesNothing()
    {
        for (var i = 0; i < 3; i++)
            Check(Json, d => d.ChangeRule(i, d.GetRules()[i]));
    }

    [Fact]
    public void ChangeRule_Name_KeepsExpressionsAndUnknownProperties()
    {
        Check(Replace("\"name\": \"First\"", "\"name\": \"Renamed\""),
            d => d.ChangeRule(0, d.GetRules()[0] with { Name = "Renamed" }));
    }

    [Fact]
    public void ChangeRule_Condition_KeepsTheChanges()
    {
        Check(Replace("step=1 and ui <> 'step'", "step == 2"),
            d => d.ChangeRule(0, d.GetRules()[0] with { Condition = Model(All(Row("step", Comparison.Equals, Number("2")))) }));
    }

    [Fact]
    public void ChangeRule_OneChange_KeepsTheOtherAsWritten()
    {
        Check(Replace("\"ui\": \"'step'\" }", "\"ui\": \"'b'\", \"on\": \"false\" }"),
            d => d.ChangeRule(0, d.GetRules()[0] with
            {
                // The unused source must not make the first change look edited.
                Changes =
                [
                    d.GetRules()[0].Changes![0] with { AdvancedText = "left over", Value = TextValue("x") },
                    Set("ui", EditorValueKind.Text, "b"),
                    Set("on", EditorValueKind.TrueFalse, "false"),
                ],
            }));
    }

    [Fact]
    public void ChangeRule_RemovedAndAddedChanges()
    {
        Check(Replace("{ \"step\": \"step+1\", \"ui\": \"'step'\" }", "{}"),
            d => d.ChangeRule(0, d.GetRules()[0] with { Changes = [] }));
        Check(Replace("\"condition\": \"late == 1\"", "\"condition\": \"late == 1\", \"transformations\": { \"ui\": \"ratio\" }"),
            d => d.ChangeRule(2, d.GetRules()[2] with { Changes = [Copy("ui", "ratio")] }));
    }

    [Fact]
    public void ChangeRule_WithUneditedInvalidSyntax_KeepsIt()
    {
        const string json = """{"initialState":{"a":1},"rules":[{"name":"x","condition":"a >=","transformations":{"a":"a +"}}]}""";

        Check(json.Replace("\"x\"", "\"y\"", StringComparison.Ordinal),
            d => d.ChangeRule(0, d.GetRules()[0] with { Name = "y" }), json);
    }

    [Theory]
    [InlineData(0, "First copy,Second,Third")]
    [InlineData(2, "First,Second,Third copy")]
    public void DuplicateRule_IsPlacedAfterTheOriginal(int position, string copyOnly)
    {
        var names = RuleNames(Document().DuplicateRule(position)).ToList();

        Assert.Equal(["First", "Second", "Third"], names.Where(n => !n.EndsWith(" copy", StringComparison.Ordinal)));
        Assert.Equal(copyOnly.Split(',')[position], names[position + 1]);
    }

    [Fact]
    public void DuplicateRule_KeepsUnknownProperties()
    {
        const string rule = """{"name":"x","condition":"true","note":[1.0]}""";
        Check($$"""{"initialState":{},"rules":[{{rule}},{{rule.Replace("x", "x copy", StringComparison.Ordinal)}}]}""",
            d => d.DuplicateRule(0), $$"""{"initialState":{},"rules":[{{rule}}]}""");
    }

    [Theory]
    [InlineData(0, "Second,Third")]
    [InlineData(2, "First,Second")]
    public void DeleteRule_RemovesOnlyThatRule(int position, string expected)
    {
        Assert.Equal(expected.Split(','), RuleNames(Document().DeleteRule(position)));
    }

    [Fact]
    public void DeleteRule_OnlyRule_LeavesAnEmptyList()
    {
        Check("""{"initialState":{},"rules":[]}""", d => d.DeleteRule(0),
            """{"initialState":{},"rules":[{"name":"x","condition":"true"}]}""");
    }

    [Theory]
    [InlineData(0, 1, "Second,First,Third")]
    [InlineData(1, 0, "Second,First,Third")]
    [InlineData(1, 2, "First,Third,Second")]
    [InlineData(2, 0, "Third,First,Second")]
    [InlineData(1, 1, "First,Second,Third")]
    public void MoveRule_ChangesTheOrder(int position, int newPosition, string expected)
    {
        var moved = Document().MoveRule(position, newPosition);

        Assert.Equal(expected.Split(','), RuleNames(moved));
        Assert.Contains("\"note\"", moved.ToJson(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void Rules_AtPositionThatDoesNotExist_AreRefused(int position)
    {
        AssertRefused(() => Document().ChangeRule(position, Rule("x")), null);
        AssertRefused(() => Document().DeleteRule(position), null);
        AssertRefused(() => Document().DuplicateRule(position), null);
        AssertRefused(() => Document().MoveRule(position, 0), null);
        AssertRefused(() => Document().MoveRule(0, position), null);
    }

    // Variables of the initial state

    [Fact]
    public void AddVariable_IsPlacedLast()
    {
        Check(Replace("\"my var\": 1 }", "\"my var\": 1, \"new\": 1.0, \"t\": \"'a' \\\\ \\n\", \"b\": false }"),
            d => d.AddVariable("new", NumberValue("1.0")).AddVariable("t", TextValue("'a' \\ \n")).AddVariable("b", TrueFalseValue("false")));
    }

    [Theory]
    [InlineData("step", EditorValueKind.Number, "7", "\"step\": 0", "\"step\": 7")]
    [InlineData("ratio", EditorValueKind.Number, "5", "\"ratio\": 5.0", "\"ratio\": 5")]
    [InlineData("ratio", EditorValueKind.Number, "5.0", "\"ratio\": 5.0", "\"ratio\": 5.0")]
    [InlineData("step", EditorValueKind.Text, "0", "\"step\": 0", "\"step\": \"0\"")]
    [InlineData("none", EditorValueKind.TrueFalse, "true", "\"none\": null", "\"none\": true")]
    [InlineData("list", EditorValueKind.Text, "", "[1, 2.0]", "\"\"")]
    public void ChangeVariable_ReplacesValueAndType(string name, EditorValueKind kind, string content, string oldText, string newText)
    {
        Check(Replace(oldText, newText), d => d.ChangeVariable(name, new EditorValue(kind, content)));
    }

    [Fact]
    public void Variables_WithInvalidInput_AreRefused()
    {
        AssertRefused(() => Document().AddVariable("new", null), "value");
        AssertRefused(() => Document().AddVariable("new", NumberValue("1,5")), "value");
        AssertRefused(() => Document().AddVariable("step", NumberValue("1")), "name");
        AssertRefused(() => Document().ChangeVariable("step", null), "value");
        AssertRefused(() => Document().ChangeVariable("step", TrueFalseValue("yes")), "value");
        AssertRefused(() => Document().ChangeVariable("late", NumberValue("1")), null, "late");
        AssertRefused(() => Document().RenameVariable("late", "x"), null, "late");
        AssertRefused(() => Document().RenameVariable("step", "ui"), "name");
        AssertRefused(() => Document().RenameVariable("step", ""), "name");
        AssertRefused(() => Document().DeleteVariable("late"), null, "late");
    }

    [Fact]
    public void RenameVariable_UpdatesEveryRowAndChangeAndKeepsTheOrder()
    {
        const string json = """
            {"initialState":{"a":1,"b":"a","c":0},"rules":[
              {"name":"1","condition":"a = 1 and (b = 'a' or c < a)","transformations":{"a":"a+1","b":"'a'","c":"a","d":"c % a"}},
              {"name":"2","condition":"c = 1","transformations":{"c":"(c+1)*2"}}]}
            """;
        Check("""
            {"initialState":{"new name":1,"b":"a","c":0},"rules":[
              {"name":"1","condition":"[new name] == 1 && (b == 'a' || c < [new name])","transformations":{"new name":"[new name] + 1","b":"'a'","c":"[new name]","d":"c % [new name]"}},
              {"name":"2","condition":"c = 1","transformations":{"c":"(c+1)*2"}}]}
            """,
            d => d.RenameVariable("a", "new name"), json);
    }

    [Fact]
    public void EditVariable_ChangesNameAndValueTogether()
    {
        const string json = """{"initialState":{"a":5.0,"b":null},"rules":[{"name":"1","condition":"a == 1"}]}""";

        Check("""{"initialState":{"c":"x","b":null},"rules":[{"name":"1","condition":"c == 1"}]}""",
            d => d.EditVariable("a", "c", TextValue("x")), json);
        Check("""{"initialState":{"a":"x","b":null},"rules":[{"name":"1","condition":"a == 1"}]}""",
            d => d.EditVariable("a", "a", TextValue("x")), json);
        // Without a value, the old one stays, also one that cannot be edited.
        Check("""{"initialState":{"a":5.0,"n":null},"rules":[{"name":"1","condition":"a == 1"}]}""",
            d => d.EditVariable("b", "n", null), json);
    }

    [Fact]
    public void EditVariable_WithInvalidInput_GivesEveryError()
    {
        var ex = Assert.Throws<EditException>(() => Document().EditVariable("step", "", NumberValue("x")));
        Assert.Equal(["value", "name"], ex.Errors.Select(e => e.Input));
        AssertRefused(() => Document().EditVariable("step", "ui", NumberValue("1")), "name");
        AssertRefused(() => Document().EditVariable("step", "x", NumberValue("1,5")), "value");
        AssertRefused(() => Document().EditVariable("late", "x", NumberValue("1")), null, "late");
    }

    [Fact]
    public void RenameVariable_ToTheSameName_ChangesNothing()
    {
        Check(Json, d => d.RenameVariable("step", "step"));
    }

    [Fact]
    public void RenameVariable_OnlyInCase_IsAllowed()
    {
        Check("""{"initialState":{"A":1},"rules":[{"name":"x","condition":"A == 1"}]}""",
            d => d.RenameVariable("a", "A"),
            """{"initialState":{"a":1},"rules":[{"name":"x","condition":"a == 1"}]}""");
    }

    [Fact]
    public void RenameVariable_UsedInAdvancedText_IsRefusedWithTheRules()
    {
        const string json = """
            {"initialState":{"a":1,"b":1},"rules":[
              {"name":"Cond","condition":"a % 2 == 0"},
              {"name":"Rows","condition":"a == 1"},
              {"name":"Change","condition":"true","transformations":{"b":"(a + 1) * 2"}},
              {"name":"Text","condition":"Length('a') == b"}]}
            """;
        var ex = AssertRefused(() => BuildDocument.Parse(json).RenameVariable("a", "z"), "name", "'a'", "'Cond'", "'Change'");
        Assert.DoesNotContain("Rows", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Text", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DeleteVariable_ThatNothingUses_IsRemoved()
    {
        Check(Replace("\"none\": null, ", ""), d => d.DeleteVariable("none"));
    }

    [Fact]
    public void DeleteVariable_ThatARuleSets_IsRemovedAlthoughRulesUseIt()
    {
        Check(Replace("\"step\": 0, ", ""), d => d.DeleteVariable("step"));
    }

    [Fact]
    public void DeleteVariable_ThatOnlyTheInitialStateSets_IsRefusedWithTheRules()
    {
        const string json = """
            {"initialState":{"a":1,"b":1},"rules":[{"name":"One","condition":"a == 1"},{"name":"Two","condition":"b == 1"},
              {"name":"Three","condition":"b == 'a'","transformations":{"b":"Max(a, 1)"}}]}
            """;
        var ex = AssertRefused(() => BuildDocument.Parse(json).DeleteVariable("a"), null, "'a'", "'One'", "'Three'");
        Assert.DoesNotContain("Two", ex.Message, StringComparison.Ordinal);
    }

    // Edits that leave a variable without a definition

    [Fact]
    public void DeleteRule_ThatIsTheOnlyOneToSetAUsedVariable_IsRefused()
    {
        AssertRefused(() => Document().DeleteRule(1), null, "'late'", "'Third'");
    }

    [Fact]
    public void ChangeRule_ThatNoLongerSetsAUsedVariable_IsRefused()
    {
        AssertRefused(() => Document().ChangeRule(1, Rule("Second")), null, "'late'", "'Third'");
    }

    [Fact]
    public void AddRule_ThatUsesAnUnknownVariable_IsRefused()
    {
        AssertRefused(() => Document().AddRule(Rule("New", All(Is1("who")))), null, "'who'", "'New'");
        AssertRefused(() => Document().AddRule(new BuildRuleModel("New", ConditionModel.FromAdvancedText("who + 1 > 2"), [])), null, "'who'");
    }

    [Fact]
    public void AddRule_ThatUsesNullOrItsOwnVariable_IsAllowed()
    {
        var edited = Document().AddRule(new BuildRuleModel("New", ConditionModel.FromAdvancedText("own == null"), [Set("own", EditorValueKind.Number, "1")]));

        Assert.Equal(4, edited.GetRules().Count);
    }

    [Fact]
    public void Edit_OfADocumentWithAnUndefinedVariable_IsRefusedOnlyForNewOnes()
    {
        const string json = """{"initialState":{"a":1},"rules":[{"name":"x","condition":"old == 1"}]}""";

        Check("""{"initialState":{},"rules":[{"name":"x","condition":"old == 1"}]}""", d => d.DeleteVariable("a"), json);
    }

    // Known variables

    [Fact]
    public void GetKnownVariables_InitialStateFirstAndThenRules()
    {
        const string json = """
            {"initialState":{"n":1,"t":"","f":false,"x":null},"rules":[
              {"name":"1","condition":"true","transformations":{"n":"'text'","r1":"5","r2":"'a'","r3":"true","r4":"t"}},
              {"name":"2","condition":"true","transformations":{"r1":"6","r2":"5","r5":"n - t","r6":"n + 1","r7":"n + t","r8":"(n+1)*2","r9":"r4","r10":"x","r11":"r11"}},
              {"name":"3","condition":"true","transformations":{"r8":"1"}}]}
            """;
        Assert.Equal(
            [
                new KnownVariable("n", EditorValueKind.Number, true),
                new KnownVariable("t", EditorValueKind.Text, true),
                new KnownVariable("f", EditorValueKind.TrueFalse, true),
                new KnownVariable("x", null, true),
                new KnownVariable("r1", EditorValueKind.Number, false),
                new KnownVariable("r2", null, false), // Two different types.
                new KnownVariable("r3", EditorValueKind.TrueFalse, false),
                new KnownVariable("r4", EditorValueKind.Text, false),
                new KnownVariable("r5", EditorValueKind.Number, false),
                new KnownVariable("r6", EditorValueKind.Number, false),
                new KnownVariable("r7", null, false), // May join text.
                new KnownVariable("r8", null, false), // Advanced text in one of the rules.
                new KnownVariable("r9", EditorValueKind.Text, false),
                new KnownVariable("r10", null, false),
                new KnownVariable("r11", null, false),
            ],
            BuildDocument.Parse(json).GetKnownVariables());
    }

    // New names

    [Theory]
    [InlineData("new")]
    [InlineData("my other var")]
    [InlineData("and")]
    [InlineData("true1")]
    [InlineData("größe")]
    [InlineData("NULL")]
    public void CheckNewName_GoodName_HasNoWarning(string name)
    {
        Assert.Null(Document().CheckNewName(name));
    }

    [Theory]
    [InlineData("Step", "step")]
    [InlineData("LATE", "late")]
    public void CheckNewName_DifferentOnlyInCase_HasAWarning(string name, string existing)
    {
        Assert.Contains($"'{existing}'", Document().CheckNewName(name), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("step")]
    [InlineData("late")]
    [InlineData("a]b")]
    [InlineData("ends with space ")]
    [InlineData("null")]
    [InlineData("_stateId")]
    [InlineData("attributes")]
    public void CheckNewName_BadName_IsRefused(string? name)
    {
        AssertRefused(() => Document().CheckNewName(name), "name");
        AssertRefused(() => Document().AddVariable(name, NumberValue("1")), "name");
        AssertRefused(() => Document().AddRule(Rule("x"), [new NewVariable(name, NumberValue("1"))]), "newVariables[0].name");
    }

    // Rules with new variables

    [Fact]
    public void AddRule_WithNewVariables_AddsThoseWithAStartingValue()
    {
        const string json = """{"initialState":{},"rules":[]}""";
        Check("""{"initialState":{"a":1,"b":"x"},"rules":[{"name":"N","condition":"a == 1","transformations":{"c":"b"}}]}""",
            d => d.AddRule(Rule("N", All(Is1("a")), Copy("c", "b")),
                [new NewVariable("a", NumberValue("1")), new NewVariable("b", TextValue("x")), new NewVariable("c", null)]), json);
        Check("""{"initialState":{},"rules":[{"name":"N","condition":"true"}]}""", d => d.AddRule(Rule("N"), []), json);
    }

    [Fact]
    public void ChangeRule_WithNewVariable_AddsIt()
    {
        var edited = Document().ChangeRule(2, Rule("Third", All(Is1("extra"))), [new NewVariable("extra", NumberValue("1"))]);

        Assert.Equal(new NamedValue("extra", NumberValue("1")), edited.GetInitialState()[^1]);
    }

    [Fact]
    public void Rule_ThatIsRefused_AddsNoVariables()
    {
        var document = Document();

        AssertRefused(() => document.AddRule(Rule(""), [new NewVariable("a", NumberValue("1"))]), "name");
        AssertRefused(() => document.AddRule(Rule("x"), [new NewVariable("a", NumberValue("1")), new NewVariable("b", NumberValue("?"))]), "newVariables[1].value");
        AssertRefused(() => document.AddRule(Rule("x"), [new NewVariable("a", NumberValue("1")), new NewVariable("a", null)]), "newVariables[1].name");
        AssertRefused(() => document.AddRule(Rule("x"), [new NewVariable("a", null), new NewVariable("a", null)]), "newVariables[1].name");
        AssertRefused(() => document.AddRule(Rule("x"), [null!]), "newVariables[0]");
        AssertRefused(() => document.AddRule(Rule("x", All(Is1("a"))), [new NewVariable("a", null)]), null, "'a'");

        AssertContent(Json, document.ToJson());
    }

    // Configuration

    private const string NoConfig = """{"initialState":{},"rules":[]}""";

    [Fact]
    public void GetConfiguration_ReadsOnlyWhatTheFileSets()
    {
        Assert.Equal(new ConfigurationModel("20", null, null), Document().GetConfiguration());
        Assert.Equal(new ConfigurationModel("5", "6", "DepthFirstSearch"), BuildDocument.Parse(
            """{"initialState":{},"rules":[],"config":{"maxStates":5,"maxDepth":6,"explorationStrategy":"DepthFirstSearch"}}""").GetConfiguration());
    }

    [Theory]
    [InlineData("5", null, null, """{"maxStates":5}""")]
    [InlineData(null, "1", "", """{"maxDepth":1}""")]
    [InlineData("", "", "BreadthFirstSearch", """{"explorationStrategy":"BreadthFirstSearch"}""")]
    [InlineData(" 5000 ", "2147483647", "DepthFirstSearch", """{"maxStates":5000,"maxDepth":2147483647,"explorationStrategy":"DepthFirstSearch"}""")]
    public void ChangeConfiguration_WritesOnlyWhatIsSet(string? maxStates, string? maxDepth, string? strategy, string expected)
    {
        var edited = Check(NoConfig.Replace("[]", $"[],\"config\":{expected}", StringComparison.Ordinal),
            d => d.ChangeConfiguration(new ConfigurationModel(maxStates, maxDepth, strategy)), NoConfig);

        // The file had no config, so clearing everything removes it, also after another edit.
        AssertContent(NoConfig, edited.AddRule(Rule("x")).DeleteRule(0)
            .ChangeConfiguration(new ConfigurationModel(null, null, null)).ToJson());
    }

    [Fact]
    public void ChangeConfiguration_WithNothing_AddsNoConfig()
    {
        Check(NoConfig, d => d.ChangeConfiguration(new ConfigurationModel(null, "", " ")), NoConfig);
    }

    [Fact]
    public void ChangeConfiguration_KeepsUnknownSettingsAndAnEmptyConfigOfTheFile()
    {
        Check(Replace("\"maxStates\": 20, ", ""), d => d.ChangeConfiguration(new ConfigurationModel(null, null, null)));
        Check("""{"initialState":{},"rules":[],"config":{}}""",
            d => d.ChangeConfiguration(new ConfigurationModel(null, null, null)),
            """{"initialState":{},"rules":[],"config":{"maxStates":1}}""");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("5.0")]
    [InlineData("many")]
    [InlineData("2147483648")]
    public void ChangeConfiguration_InvalidLimit_IsRefused(string limit)
    {
        AssertRefused(() => Document().ChangeConfiguration(new ConfigurationModel(limit, null, null)), "maxStates");
        AssertRefused(() => Document().ChangeConfiguration(new ConfigurationModel(null, limit, null)), "maxDepth");
    }

    [Fact]
    public void ChangeConfiguration_UnknownStrategy_IsRefused()
    {
        AssertRefused(() => Document().ChangeConfiguration(new ConfigurationModel(null, null, "Random")), "explorationStrategy");
    }

    [Theory]
    [InlineData("[1,2.0]")]
    [InlineData("[ 1, 2 ]")]
    [InlineData("[\n        1,\n        2\n      ]")]
    [InlineData("[\r\n  1,\r\n  2\r\n]")]
    [InlineData("{ \"k\": [1, {}], \"q\": \"it's é\" }")]
    [InlineData("[]")]
    public void Edit_ListOrObjectInInitialState_KeepsItsText(string value)
    {
        // The loader uses the text of the value, including its layout, and conditions can compare it.
        var original = BuildDocument.Parse($$$"""{"initialState":{"x":{{{value}}},"y":1},"rules":[]}""");

        var edited = original.AddRule(new BuildRuleModel("New", Model(All()), []));

        var (state, _) = new RuleFileLoader(new ExpressionEvaluator()).LoadFromJson(edited.ToJson());
        Assert.Equal(value, state!.Variables["x"]);
    }
}
