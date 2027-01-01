using System.Text.RegularExpressions;

namespace StateMaker.UITests.Helpers.Walks;

/// <summary>Reads the clustered flowcharts from the stories document, to compare them with those in code.</summary>
public static partial class FlowchartReader
{
    /// <summary>
    /// Reads the flowchart under the heading of a cluster, such as "C3". Throws
    /// <see cref="FormatException"/> at a line it does not know, so that nothing is overlooked.
    /// </summary>
    public static Flowchart Read(string document, string id)
    {
        ArgumentNullException.ThrowIfNull(document);
        var text = document.ReplaceLineEndings("\n");
        var heading = text.IndexOf($"\n### {id}: ", StringComparison.Ordinal);
        if (heading < 0)
            throw new FormatException($"The document has no heading for {id}.");
        const string Fence = "```mermaid\nflowchart TD\n";
        var start = text.IndexOf(Fence, heading, StringComparison.Ordinal) + Fence.Length;
        return Parse(id, text[start..text.IndexOf("\n```", start, StringComparison.Ordinal)]);
    }

    private static Flowchart Parse(string id, string lines)
    {
        var nodes = new List<FlowchartNode>();
        var arrows = new List<FlowchartArrow>();
        var optional = new HashSet<string>();
        foreach (var line in lines.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.StartsWith("classDef opt ", StringComparison.Ordinal))
                continue;
            if (OptionalLine().Match(line) is { Success: true } ids)
                optional.UnionWith(ids.Groups[1].Value.Split(','));
            else if (ArrowLine().Match(line) is { Success: true } arrow)
                arrows.Add(new FlowchartArrow(AddNode(arrow.Groups["from"].Value), AddNode(arrow.Groups["to"].Value),
                    arrow.Groups["label"].Value, arrow.Groups["arrow"].Value switch
                    {
                        "-.->" => ArrowKind.Skip,
                        "==>" => ArrowKind.Repeat,
                        _ => ArrowKind.Normal,
                    }));
            else
                AddNode(line);
        }

        // The word OPT and the dashed border say the same thing twice.
        var marked = nodes.Where(n => n.IsOptional).Select(n => n.Id);
        if (!optional.SetEquals(marked))
            throw new FormatException($"In {id}, the nodes marked OPT are not the ones with a dashed border.");
        return new Flowchart(id, nodes, arrows);

        // A node has its text only where it is first used, or on a line of its own.
        string AddNode(string part)
        {
            var match = NodeText().Match(part);
            if (!match.Success)
                throw new FormatException($"Unknown line or node in {id}: {part}");
            var nodeId = match.Groups["id"].Value;
            if (match.Groups["shape"].Success)
            {
                var kind = match.Groups["shape"].Value switch
                {
                    "([" => nodeId == "S" ? NodeKind.Start : NodeKind.End,
                    "[" => NodeKind.Action,
                    "{" => NodeKind.Decision,
                    _ => NodeKind.Result,
                };
                nodes.Add(new FlowchartNode(nodeId, kind, match.Groups["text"].Value, match.Groups["opt"].Success));
            }
            return nodeId;
        }
    }

    [GeneratedRegex("^class (\\S+) opt$")]
    private static partial Regex OptionalLine();

    [GeneratedRegex("^(?<from>\\w+(?:[(\\[{].*?[)\\]}])?) (?<arrow>-->|-\\.->|==>)(?:\\|(?<label>[^|]*)\\|)? (?<to>.+)$")]
    private static partial Regex ArrowLine();

    // S([Start]), A1["A1: Text"], A3["OPT A3: Text"], D1{"D1: Text"}, C1("C1: Text"), or only the ID.
    [GeneratedRegex("^(?<id>\\w+)(?:(?<shape>\\(\\[|\\[|\\{|\\()\"?(?<opt>OPT )?(?:\\k<id>: )?(?<text>.*?)\"?(?:\\]\\)|\\]|\\}|\\)))?$")]
    private static partial Regex NodeText();
}
