using System.Text.Json;
using StateMaker.UITests.PageObjects;
using StateMaker.Viewer;

namespace StateMaker.UITests.Helpers.Oracles;

/// <summary>
/// Describes the differences between two machines or drawings, in words for a report. Returns
/// nothing when they are the same. The order of states and transitions does not count.
/// </summary>
public static class Compare
{
    private const int MostToList = 10;

    /// <summary>Compares two machines, with the variables and attributes of every state.</summary>
    public static IReadOnlyList<string> Machines(MachineContent? expected, MachineContent? actual)
    {
        if (expected is null || actual is null)
        {
            return ReferenceEquals(expected, actual) ? []
                : [expected is null ? "there is a machine" : "there is no machine"];
        }

        var differences = new List<string>();
        if (expected.StartingStateId != actual.StartingStateId)
            differences.Add($"the starting state is {actual.StartingStateId ?? "missing"} and not {expected.StartingStateId ?? "missing"}");
        differences.AddRange(Items("state", expected.States.Select(s => s.Id), actual.States.Select(s => s.Id)));
        differences.AddRange(Items("transition", expected.Transitions.Select(Name), actual.Transitions.Select(Name)));

        var actualStates = actual.States.ToLookup(s => s.Id);
        foreach (var state in expected.States)
        {
            if (actualStates[state.Id].FirstOrDefault() is not { } other)
                continue;
            differences.AddRange(Values(state.Id, "variable", state.Variables, other.Variables));
            differences.AddRange(Values(state.Id, "attribute", state.Attributes, other.Attributes));
        }
        return differences;
    }

    /// <summary>Compares which states and transitions, or rules, are drawn, and how they look.</summary>
    /// <param name="withSelection">Whether the selected state counts too. Places never count.</param>
    public static IReadOnlyList<string> Drawings(DrawnGraph expected, DrawnGraph actual, bool withSelection)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);

        return
        [
            .. Items("state or rule", expected.Nodes.Select(Look), actual.Nodes.Select(Look)),
            .. Items("transition", expected.Edges.Select(Name), actual.Edges.Select(Name)),
        ];

        string Look(DrawnNode n) => string.Join(", ", new[]
        {
            // The label of a rule has several lines.
            n.Label == n.Id ? n.Id : $"{n.Id} \"{n.Label.Replace("\n", " / ", StringComparison.Ordinal)}\"",
            n.IsStart ? "start" : "",
            n.HasRedBorder ? "red" : "",
            n.HasBoldLabel ? "bold" : "",
            withSelection && n.IsSelected ? "selected" : "",
        }.Where(part => part.Length > 0));
    }

    public static bool HaveDifferentElements(DrawnGraph a, DrawnGraph b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return !a.Nodes.Select(n => n.Id).Order().SequenceEqual(b.Nodes.Select(n => n.Id).Order())
            || !a.Edges.Select(Name).Order().SequenceEqual(b.Edges.Select(Name).Order());
    }

    /// <summary>
    /// Compares two lists in which an item can occur several times. An item that is there more
    /// often than expected is unexpected.
    /// </summary>
    public static IReadOnlyList<string> Items(string kind, IEnumerable<string> expected, IEnumerable<string> actual)
    {
        var missing = expected.GroupBy(i => i).ToDictionary(g => g.Key, g => g.Count());
        var unexpected = new List<string>();
        foreach (var item in actual)
        {
            if (missing.GetValueOrDefault(item) > 0)
                missing[item]--;
            else
                unexpected.Add($"unexpected {kind} {item}");
        }
        return [.. missing.SelectMany(p => Enumerable.Repeat($"missing {kind} {p.Key}", p.Value)), .. unexpected];
    }

    /// <summary>Returns the violation for a list of differences, if there are any.</summary>
    public static IEnumerable<Violation> ToViolations(string expected, IReadOnlyList<string> differences)
    {
        ArgumentNullException.ThrowIfNull(differences);
        if (differences.Count > 0)
            yield return new Violation(expected, List(differences));
    }

    /// <summary>Joins items for a report. Leaves out the rest of a long list, and says so.</summary>
    public static string List(IReadOnlyList<string> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var text = string.Join("; ", items.Take(MostToList));
        return items.Count > MostToList ? $"{text}; and {items.Count - MostToList} more" : text;
    }

    public static string Name(TransitionContent t) => $"{t?.Source} -[{t?.RuleName}]-> {t?.Target}";

    public static string Name(DrawnEdge e) => $"{e?.Source} -[{e?.Label}]-> {e?.Target}";

    public static string Name(TransitionDto t) => $"{t?.Source} -[{t?.RuleName}]-> {t?.Target}";

    /// <summary>The visible part of the machine, as the server sent it to the page.</summary>
    public static MachineContent VisibleMachine(GraphDto graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        return new MachineContent(
            graph.States.FirstOrDefault(s => s.IsStart)?.Id,
            graph.States.Select(s => new StateContent(s.Id, Read(s.Variables), Read(s.Attributes))).ToList(),
            graph.Transitions.Select(t => new TransitionContent(t.Source, t.Target, t.RuleName)).ToList());

        static Dictionary<string, object?> Read(IReadOnlyDictionary<string, object?> values) =>
            values.ToDictionary(p => p.Key, p => p.Value is JsonElement json ? MachineContent.ReadValue(json) : p.Value);
    }

    private static IEnumerable<string> Values(string stateId, string kind,
        IReadOnlyDictionary<string, object?> expected, IReadOnlyDictionary<string, object?> actual) =>
        Items($"{kind} of {stateId}:", expected.Select(Format), actual.Select(Format));

    // Shows the type too, so that the text "5" and the number 5 differ.
    private static string Format(KeyValuePair<string, object?> value) => $"{value.Key} = {JsonSerializer.Serialize(value.Value)}";
}
