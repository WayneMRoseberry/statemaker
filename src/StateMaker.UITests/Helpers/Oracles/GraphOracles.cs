using System.Globalization;
using System.Text.RegularExpressions;
using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;
using StateMaker.Viewer;

namespace StateMaker.UITests.Helpers.Oracles;

/// <summary>Oracles about the drawing and the status line: A-05 to A-07, A-10, A-15 and A-16.</summary>
public static partial class GraphOracles
{
    public static StepOracle RulesAsInFile { get; } = new("S-17", FindingLevel.Fail,
        "The Rules view has one rectangle per rule, in file order, with the text exactly as in the file.",
        // The user can move the rectangles later.
        c => c.IsRulesView && c.IsArranged,
        c =>
        {
            var expected = c.Session.BuildFile!.Content!.Rules.Select(Describe).ToList();
            // In reading order: row by row, and from left to right.
            var actual = c.Drawn.Nodes.OrderBy(n => Math.Round(n.Y)).ThenBy(n => n.X).Select(n => n.Label).ToList();
            var different = Enumerable.Range(0, Math.Max(expected.Count, actual.Count))
                .Where(i => expected.ElementAtOrDefault(i) != actual.ElementAtOrDefault(i))
                .Select(i => $"rule {i + 1} is {Quote(actual.ElementAtOrDefault(i))} and not {Quote(expected.ElementAtOrDefault(i))}");
            return Compare.ToViolations("The rules of the file, in its order", different.ToList());

            static string Describe(BuildRuleData rule) => string.Join('\n', [rule.Name, "", $"When: {rule.Condition}",
                .. rule.Transformations.Select(t => $"{t.Key} = {t.Value}").DefaultIfEmpty("No transformations")]);

            static string Quote(string? text) => text is null ? "missing" : $"\"{text.Replace("\n", " / ", StringComparison.Ordinal)}\"";
        });

    private const int LargestBuiltMachine = 1000;

    public static StepOracle DrawnAsServerSays { get; } = new("A-05", FindingLevel.Fail,
        "The drawn graph has the same states and transitions, or rules, as the server's: none missing, extra or twice.",
        _ => true,
        c =>
        {
            var drawnNodes = c.Drawn.Nodes.Select(n => $"{n.Kind} {n.Id} \"{n.Label}\"");
            var drawnEdges = c.Drawn.Edges.Select(Compare.Name);
            var server = c.Now.Server;
            // Several transitions can have the same source, target and rule, so each one counts.
            return server.View == nameof(ViewerView.Rules)
                ? Check(server.BuildFile?.Rules.Select(r => $"rule {r.Id} \"{RuleText(r)}\"") ?? [], [])
                : Check(server.States.Select(s => $"state {s.Id} \"{s.Id}\""), server.Transitions.Select(Compare.Name));

            IEnumerable<Violation> Check(IEnumerable<string> nodes, IEnumerable<string> edges) =>
                Compare.ToViolations("What the server returns is drawn, each once",
                    [.. Compare.Items("element", nodes, drawnNodes), .. Compare.Items("transition", edges, drawnEdges)]);
        });

    public static StepOracle StatusLineCounts { get; } = new("A-06", FindingLevel.Fail,
        "The numbers in the status line equal the numbers drawn, and visible is never more than total.",
        _ => true,
        CheckStatusLine);

    private static IEnumerable<Violation> CheckStatusLine(StepContext c)
    {
        var text = c.Page.StatusLine ?? "";
        if (c.IsRulesView)
        {
            var rules = RulesStatus().Match(text);
            if (!rules.Success || Number(rules, 1) != c.Drawn.Nodes.Count)
                yield return new Violation($"{c.Drawn.Nodes.Count} rules, as drawn", Quote(text));
            yield break;
        }
        if (!c.Session.HasMachine)
        {
            if (text.Length > 0)
                yield return new Violation("An empty status line, because there is no machine", Quote(text));
            yield break;
        }

        var status = MachineStatus().Match(text);
        if (!status.Success)
        {
            yield return new Violation("The number of states and transitions", Quote(text));
            yield break;
        }
        if (Number(status, 1) != c.Drawn.Nodes.Count || Number(status, 3) != c.Drawn.Edges.Count)
            yield return new Violation($"{c.Drawn.Nodes.Count} states and {c.Drawn.Edges.Count} transitions, as drawn", Quote(text));
        if (Number(status, 1) > Number(status, 2) || Number(status, 3) > Number(status, 4))
            yield return new Violation("Not more visible than there are in total", Quote(text));
        if (c.Now.Machine is { } machine
            && (Number(status, 2) != machine.States.Count || Number(status, 4) != machine.Transitions.Count))
        {
            yield return new Violation(
                $"A total of {machine.States.Count} states and {machine.Transitions.Count} transitions, as in the machine", Quote(text));
        }
    }

    public static StepOracle OneStart { get; } = new("A-07", FindingLevel.Fail,
        "At most one state is drawn as the start, and it is the machine's starting state.",
        _ => true,
        c =>
        {
            // A filter can hide the starting state. Then nothing is drawn as the start.
            var start = c.IsRulesView ? null : c.Session.Machine?.StartingStateId;
            string[] expected = start is not null && c.Drawn.FindState(start) is not null ? [start] : [];
            return Compare.ToViolations(expected.Length == 0 ? "No state is drawn as the start" : $"Only {start} is drawn as the start",
                Compare.Items("start", expected, c.Drawn.Nodes.Where(n => n.IsStart).Select(n => n.Id)));
        });

    public static StepOracle Emphasis { get; } = new("A-10", FindingLevel.Fail,
        "Exactly the visible matches are red and bold in Emphasize and both Show only modes, and nothing in the others.",
        _ => true,
        c =>
        {
            var usesEmphasis = !c.IsRulesView
                && c.Session.Mode is ViewMode.Emphasize or ViewMode.ShowOnlyAllPaths or ViewMode.ShowOnlyShortestPath;
            var matches = usesEmphasis && c.Session.Machine is not null
                ? c.Session.Filter?.FindMatches(c.Session.Machine) ?? []
                : [];
            var visible = matches.Where(id => c.Drawn.FindState(id) is not null).ToList();
            var expected = visible.Count == 0 ? "Nothing is red or bold" : $"Red and bold: {Compare.List(visible)}";
            return Compare.ToViolations(expected,
            [
                .. Compare.Items("red border:", visible, Ids(n => n.HasRedBorder)),
                .. Compare.Items("bold label:", visible, Ids(n => n.HasBoldLabel)),
            ]);

            IEnumerable<string> Ids(Func<DrawnNode, bool> where) => c.Drawn.Nodes.Where(where).Select(n => n.Id);
        });

    public static StepOracle BuiltMachineSize { get; } = new("A-15", FindingLevel.Fail,
        $"A built machine never has more than {LargestBuiltMachine} states.",
        c => c.Session.IsBuilt,
        c => c.Now.Machine?.States.Count > LargestBuiltMachine
            ? [new Violation($"At most {LargestBuiltMachine} states", $"{c.Now.Machine.States.Count} states")]
            : []);

    public static StepOracle EmptyAreaExplained { get; } = new("A-16", FindingLevel.Fail,
        "An empty graph area always has a message that explains it.",
        c => c.Drawn.Nodes.Count == 0,
        c => c.Page.Placeholder is null ? [new Violation("A message in the empty graph area", "No message")] : []);

    /// <summary>The text of a rule on screen: name, condition and transformations.</summary>
    private static string RuleText(BuildRuleDto rule)
    {
        var changes = rule.Transformations.Count > 0
            ? rule.Transformations.Select(t => $"{t.Variable} = {t.Expression}")
            : ["No transformations"];
        return string.Join('\n', [rule.Name, "", $"When: {rule.Condition}", .. changes]);
    }

    private static int Number(Match match, int group) => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);

    private static string Quote(string text) => $"The status line says \"{text}\"";

    [GeneratedRegex(@"^(\d+) rules? \u00b7 ")]
    private static partial Regex RulesStatus();

    [GeneratedRegex(@"^Showing (\d+) of (\d+) states \u00b7 (\d+) of (\d+) transitions( \u00b7 \d+ matched filter)?$")]
    private static partial Regex MachineStatus();
}
