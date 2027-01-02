using System.Text.Json;
using StateMaker.Tests.Editing;
using StateMaker.Viewer;
using StateMaker.Viewer.Editing;
using static StateMaker.Tests.Editing.DocumentTestHelpers;
using static StateMaker.Tests.Editing.EditingTestHelpers;

namespace StateMaker.Tests;

/// <summary>
/// Checks that files edited in the viewer give the same result as the console gives for the
/// saved file (PRD 8, metrics 2, 3 and 5).
/// </summary>
[Collection(nameof(ViewerConsistencyTests))]
public class ViewerEditingConsistencyTests
{
    // Build files

    /// <summary>Edits that are possible in every sample build file.</summary>
    private static readonly Dictionary<string, Func<BuildDocument, BuildDocument>> BuildEdits = new()
    {
        ["add a rule with a new variable"] = d => d.AddRule(
            new BuildRuleModel("Added", Model(All(Row("new mark", Comparison.Equals, Text("it's off")))),
                [Set("new mark", EditorValueKind.Text, "on"), Set("without start", EditorValueKind.Number, "5.0")]),
            [new NewVariable("new mark", TextValue("it's off")), new NewVariable("without start", null)]),
        ["change a condition"] = d =>
        {
            var rule = d.GetRules()[0];
            var (name, value, _) = d.GetInitialState()[0];
            var row = Row(name, Comparison.DoesNotEqual, new Operand(OtherValue(value!), null));
            var group = rule.Condition!.Group!;
            return d.ChangeRule(0, rule with { Condition = Model(group.Items!.Count == 0 ? All(row) : All(group, row)) });
        },
        ["change what a rule changes"] = d =>
        {
            var rule = d.GetRules()[0];
            var first = d.GetInitialState()[0].Name!;
            return d.ChangeRule(0, rule with { Changes = [.. rule.Changes!, Copy("copied", first)] });
        },
        ["duplicate and rename a rule"] = d =>
        {
            var copy = d.DuplicateRule(0);
            return copy.ChangeRule(1, copy.GetRules()[1] with { Name = "Copy (\"2\")" });
        },
        ["move a rule to the end"] = d =>
        {
            // The new name makes the move visible in a file whose rules are all the same.
            var named = d.ChangeRule(0, d.GetRules()[0] with { Name = "Moved" });
            return named.MoveRule(0, named.GetRules().Count - 1);
        },
        ["delete a rule"] = DeleteLastPossibleRule,
        ["rename a variable"] = d => d.RenameVariable(d.GetInitialState()[0].Name!, "a new name"),
        ["change a starting value"] = d => d.GetInitialState()[0] is var (name, value, _)
            ? d.ChangeVariable(name!, OtherValue(value!))
            : d,
        ["add and delete variables"] = d =>
            d.AddVariable("first", TrueFalseValue("true")).AddVariable("second", NumberValue("-1.5")).DeleteVariable("first"),
        ["change the settings"] = d => d.ChangeConfiguration(new ConfigurationModel("7", "3", "DepthFirstSearch")),
    };

    // Comparing text with a number makes a build fail, so the value keeps its type.
    private static EditorValue OtherValue(EditorValue value) => value with
    {
        Content = value.Kind switch
        {
            EditorValueKind.TrueFalse => value.Content == "true" ? "false" : "true",
            EditorValueKind.Number => "1",
            _ => "it's \"other\"",
        },
    };

    // A rule that is the only one to set a used variable cannot be deleted.
    private static BuildDocument DeleteLastPossibleRule(BuildDocument document)
    {
        for (var i = document.GetRules().Count - 1; i > 0; i--)
        {
            try
            {
                return document.DeleteRule(i);
            }
            catch (EditException)
            {
            }
        }
        return document.DeleteRule(0);
    }

    public static IEnumerable<object[]> BuildFiles() => ViewerBuildConsistencyTests.BuildFiles();

    private static ViewerSession LoadBuildFile(string file)
    {
        var session = new ViewerSession();
        session.LoadBuildFile(Path.GetFileName(file), File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file)));
        return session;
    }

    private static string Build(ViewerSession session)
    {
        session.Build();
        return session.OriginalJson!;
    }

    private static string Rebuild(string savedContent)
    {
        var session = new ViewerSession();
        session.LoadBuildFile("saved.json", savedContent);
        return Build(session);
    }

    private static void AssertSameBuildAsTheConsole(ViewerSession session, string description)
    {
        var saved = session.CreateBuildFileJson();
        var machine = Build(session);

        // The same text means the same states, variables and transitions, in the same order.
        Assert.True(ViewerBuildConsistencyTests.ConsoleBuild(
                ViewerBuildConsistencyTests.WithViewerLimits(saved).ToJsonString()) == machine,
            $"The console builds another machine after: {description}");
        Assert.Equal(machine, Rebuild(saved));
    }

    [Theory]
    [MemberData(nameof(BuildFiles))]
    public void EditedBuildFile_BuildsTheSameMachineAsTheConsole(string file)
    {
        foreach (var (description, edit) in BuildEdits)
        {
            var session = LoadBuildFile(file);
            var original = session.CreateBuildFileJson();

            session.EditBuildFile(edit);

            Assert.NotEqual(original, session.CreateBuildFileJson());
            AssertSameBuildAsTheConsole(session, description);
        }
    }

    [Theory]
    [MemberData(nameof(BuildFiles))]
    public void BuildFileWithManyEdits_BuildsTheSameMachineAsTheConsole(string file)
    {
        var session = LoadBuildFile(file);

        foreach (var edit in BuildEdits.Values)
            session.EditBuildFile(edit);

        AssertSameBuildAsTheConsole(session, "all edits");
        // Both limits are in the file now, so the console needs no help to use them.
        Assert.Equal(ViewerBuildConsistencyTests.ConsoleBuild(session.CreateBuildFileJson()), session.OriginalJson);
    }

    [Theory]
    [MemberData(nameof(BuildFiles))]
    public void BuildFile_LoadedAndSaved_HasTheSameContent(string file)
    {
        AssertContent(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file)), LoadBuildFile(file).CreateBuildFileJson());
    }

    // Filters

    private static readonly Dictionary<string, Func<List<FilterRuleModel>, FilterVariable, IEnumerable<FilterRuleModel>>> FilterEdits = new()
    {
        ["add a rule"] = (rules, variable) => [.. rules, NewRule(variable)],
        ["replace every rule"] = (_, variable) => [NewRule(variable)],
        ["change a condition"] = (rules, _) =>
            [rules[0] with { Condition = Model(Not(Any(Row("_stateId", Comparison.Equals, Text("S1"))))) }, .. rules.Skip(1)],
        ["change the attributes"] = (rules, _) =>
            [rules[0] with { Attributes = [.. rules[0].Attributes!, new NamedValue("it's", TextValue("\"a\\b\n"))] }, .. rules.Skip(1)],
        ["duplicate and turn around"] = (rules, _) => rules.Append(rules[0]).Reverse(),
        ["delete the first rule"] = (rules, _) => rules.Skip(1),
    };

    // The value is not the one of every state, so that the rule does not match all or nothing by design.
    private static FilterRuleModel NewRule(FilterVariable variable) => new(null,
        Model(Any(
            Row(variable.Name, Comparison.DoesNotEqual, variable.Kind switch
            {
                EditorValueKind.Text => Text("empty"),
                EditorValueKind.TrueFalse => TrueFalse("false"),
                _ => Number("1"),
            }),
            Row("_stateId", Comparison.Equals, Text("S0")))),
        [new NamedValue("added", NumberValue("2.5"))]);

    // ViewerConsistencyTests compares every model with every filter. Here a few models are enough:
    // with text, with and without cycles, with true/false values, and without transitions.
    public static TheoryData<string> Models => new()
    {
        "machine_cart_3options_select_buy.json", "machine_2branch_merge_10deep.json", "machine_loopback2_10deep.json",
        "vcai_vha_machine.json", "machine_empty_transition_list.json",
    };

    private static string PathTo(string fileName) => Path.Combine(AppContext.BaseDirectory, "sampledata", fileName);

    private static ViewerSession LoadModel(string modelFile)
    {
        var session = new ViewerSession();
        session.LoadModelFromFile(PathTo(modelFile));
        return session;
    }

    /// <summary>The output of the console's filter command, or null if the command fails.</summary>
    private static string? ConsoleFilter(string modelPath, string filter, bool list)
    {
        var filterPath = Path.Combine(Path.GetTempPath(), $"viewer_filter_{Guid.NewGuid():N}.json");
        File.WriteAllText(filterPath, filter);
        try
        {
            using var writer = new StringWriter();
            new FilterCommand().Execute(modelPath, filterPath, null, "json", writer, list);
            return writer.ToString();
        }
        catch (ExpressionEvaluationException)
        {
            return null;
        }
        finally
        {
            File.Delete(filterPath);
        }
    }

    private static List<string> Sorted(IEnumerable<string> items) => items.Order(StringComparer.Ordinal).ToList();

    /// <summary>The content of a machine without the order of its states and transitions: the
    /// console writes them in search order, and the viewer in the order of the model.</summary>
    private static List<string> MachineContent(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        return Sorted(root.GetProperty("states").EnumerateObject().Select(s => $"{s.Name}: {Content(s.Value.GetRawText())}")
            .Concat(root.GetProperty("transitions").EnumerateArray().Select(t => Content(t.GetRawText())))
            .Append($"start {root.GetProperty("startingStateId")}"));
    }

    private static List<string> MatchingIds(string consoleList)
    {
        using var document = JsonDocument.Parse(consoleList);
        return Sorted(document.RootElement.EnumerateArray().Select(s => s.GetProperty("stateId").GetString()!));
    }

    /// <summary>Applies the rules and compares with the console. Returns false if both refuse
    /// the filter.</summary>
    private static bool IsAppliedLikeTheConsole(
        ViewerSession session, string modelPath, IReadOnlyList<FilterRuleModel> rules, string description)
    {
        var saved = session.CreateFilterJson(isNew: false, rules).Content;
        var expectedMatches = ConsoleFilter(modelPath, saved, list: true);

        if (expectedMatches is null)
        {
            Assert.Throws<EditException>(() => session.ApplyFilter(false, rules, ViewMode.ShowOnlyAllPaths));
            return false;
        }

        session.ApplyFilter(isNew: false, rules, ViewMode.Emphasize);
        Assert.Equal(MatchingIds(expectedMatches), Sorted(session.GetGraph().States.Where(s => s.IsMatch).Select(s => s.Id)));

        session.SetMode(ViewMode.ShowOnlyAllPaths);
        var expected = MachineContent(ConsoleFilter(modelPath, saved, list: false)!);
        if (session.GetGraph().States.Count == 0)
            Assert.DoesNotContain(expected, line => line.StartsWith('S'));
        else
            Assert.True(expected.SequenceEqual(MachineContent(session.ExportJson(visibleOnly: true).Content)),
                $"The console shows another machine after: {description}");

        // The saved file has the same effect when it is loaded again.
        var before = JsonSerializer.Serialize(session.GetGraph().States);
        session.LoadFilter("saved.json", saved);
        Assert.Equal(before, JsonSerializer.Serialize(session.GetGraph().States));
        return true;
    }

    [Theory]
    [MemberData(nameof(Models))]
    public void EditedFilter_GivesTheSameResultAsTheConsole(string modelFile)
    {
        var applied = NoneApplied();
        foreach (var filterPath in SampleFiles("filter_*.json"))
        {
            foreach (var (description, edit) in FilterEdits)
            {
                var session = LoadModel(modelFile);
                try
                {
                    session.LoadFilter(Path.GetFileName(filterPath), File.ReadAllText(filterPath));
                }
                catch (FilterLoadException)
                {
                    // The sample does not fit this model.
                    break;
                }
                var graph = session.GetGraph();
                var rules = graph.FilterRules!.Select(r => r.Editing!.Rule).ToList();
                if (rules.Count == 0 && description is not ("add a rule" or "replace every rule"))
                    continue;

                var variable = graph.FilterVariables!.First(v => v.IsInEveryState);
                if (IsAppliedLikeTheConsole(session, PathTo(modelFile), edit(rules, variable).ToList(),
                        $"{description}, {Path.GetFileName(filterPath)}"))
                    applied[description]++;
            }
        }
        Assert.All(applied, edit => Assert.True(edit.Value > 0, $"Never compared: {edit.Key}"));
    }

    private static Dictionary<string, int> NoneApplied() => FilterEdits.Keys.ToDictionary(k => k, _ => 0);

    // Text values

    public static TheoryData<string> Texts => new()
    {
        "", " ", " a ", "it's", "'", "say \"hi\"", "\"", "\\", "\\'", "C:\\new\\table", "\\u0041", "one\ntwo", "one\r\ntwo\r",
        "a\tb", "héllo 日本語 😀", "5", "5.0", "-1", "1e3", "true", "null", "2020-01-01", "step", "<b>x</b> & y",
    };

    /// <summary>Metric 5: text typed in every kind of input is the same text after building,
    /// filtering, saving and loading, and for the console.</summary>
    [Theory]
    [MemberData(nameof(Texts))]
    public void TextValue_IsTheSameInMachineFilterAndSavedFiles(string text)
    {
        var session = new ViewerSession();
        session.CreateBuildFile();
        session.EditBuildFile(d => d.AddVariable("start", TextValue(text)).AddVariable("step", NumberValue("0")));
        session.AddRule(new BuildRuleModel("Go",
            Model(All(Row("start", Comparison.Equals, Text(text)), Row("step", Comparison.Equals, Number("0")))),
            [Set("result", EditorValueKind.Text, text), Set("step", EditorValueKind.Number, "1")]));

        AssertSameBuildAsTheConsole(session, text);
        var end = session.GetGraph().States[1];
        Assert.Equal(text, end.Variables["start"]);
        Assert.Equal(text, end.Variables["result"]);

        var reloaded = new ViewerSession();
        reloaded.LoadBuildFile("saved.json", session.CreateBuildFileJson());
        var rule = reloaded.GetBuildDocument().GetRules()[0];
        Assert.Equal(TextValue(text), reloaded.GetBuildDocument().GetInitialState()[0].Value);
        Assert.Equal(Text(text), Assert.IsType<ConditionRow>(rule.Condition!.Group!.Items![0]).Value);
        Assert.Equal(TextValue(text), rule.Changes![0].Value);

        // The rule can only match the last state: the first one has no result.
        var filterRule = new FilterRuleModel(null,
            Model(All(Row("step", Comparison.Equals, Number("1")), Row("result", Comparison.Equals, Text(text)))),
            [new NamedValue("note", TextValue(text))]);
        session.ApplyFilter(isNew: true, [filterRule], ViewMode.Emphasize);

        var modelPath = Path.Combine(Path.GetTempPath(), $"viewer_model_{Guid.NewGuid():N}.json");
        File.WriteAllText(modelPath, session.OriginalJson);
        try
        {
            Assert.True(IsAppliedLikeTheConsole(
                session, modelPath, session.GetGraph().FilterRules!.Select(r => r.Editing!.Rule).ToList(), text));
        }
        finally
        {
            File.Delete(modelPath);
        }
        var match = Assert.Single(session.GetGraph().States, s => s.IsMatch);
        Assert.Equal(end.Id, match.Id);
        Assert.Equal(text, match.Attributes["note"]);
        Assert.Equal(TextValue(text), session.GetGraph().FilterRules![0].Editing!.Rule.Attributes![0].Value);
    }
}
