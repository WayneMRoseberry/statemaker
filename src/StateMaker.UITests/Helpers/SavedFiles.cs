using System.Net;
using System.Text.RegularExpressions;
using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Helpers;

/// <summary>A file that the viewer saved. <see cref="SuggestedName"/> is the name it proposed.</summary>
public sealed record SavedFile(string SuggestedName, string FullPath);

/// <summary>What a Mermaid flowchart that the viewer saved contains.</summary>
public sealed record MermaidContent(IReadOnlyList<string> StateIds, string? StartingStateId,
    IReadOnlyList<TransitionContent> Transitions, IReadOnlyList<string> EmphasizedStateIds);

/// <summary>
/// Reads the files that the viewer saved, without the product's code, so that a fault in it
/// cannot hide itself.
/// </summary>
public sealed partial class SavedFiles
{
    private readonly ImageReader _images;

    public SavedFiles(ImageReader images) => _images = images;

    public static MachineContent ReadMachine(SavedFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return MachineContent.Parse(File.ReadAllText(file.FullPath));
    }

    public static MermaidContent ReadMermaid(SavedFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return ParseMermaid(File.ReadAllText(file.FullPath));
    }

    public Task<ImageFacts> ReadJpgAsync(SavedFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return _images.ReadJpgAsync(file.FullPath);
    }

    /// <summary>
    /// Reads the kind of flowchart that the viewer writes. Throws <see cref="FormatException"/> at
    /// a line it does not know, so that nothing unexpected in the file is overlooked.
    /// </summary>
    public static MermaidContent ParseMermaid(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lines = text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (lines.FirstOrDefault() != "flowchart TD")
            throw new FormatException("The file does not start with 'flowchart TD'.");

        var states = new List<string>();
        var transitions = new List<TransitionContent>();
        var emphasized = new List<string>();
        string? start = null;
        foreach (var line in lines.Skip(1))
        {
            if (StartLine().Match(line) is { Success: true } startLine)
                start = startLine.Groups["id"].Value;
            else if (StateLine().Match(line) is { Success: true } state && WebUtility.HtmlDecode(state.Groups["label"].Value) == state.Groups["id"].Value)
                states.Add(state.Groups["id"].Value);
            else if (TransitionLine().Match(line) is { Success: true } transition)
                transitions.Add(new TransitionContent(transition.Groups["source"].Value, transition.Groups["target"].Value,
                    WebUtility.HtmlDecode(transition.Groups["rule"].Value)));
            else if (EmphasizedLine().Match(line) is { Success: true } matches)
                emphasized.AddRange(matches.Groups["ids"].Value.Split(','));
            else if (!StyleLine().IsMatch(line))
                throw new FormatException($"Unknown line in the Mermaid file: {line}");
        }
        return new MermaidContent(states, start, transitions, emphasized);
    }

    // _start_((" ")) --> S0
    [GeneratedRegex(@"^_start_\(\("" ""\)\) --> (?<id>\S+)$")]
    private static partial Regex StartLine();

    // S0(["S0"])
    [GeneratedRegex(@"^(?<id>[^\s(]+)\(\[""(?<label>.*)""\]\)$")]
    private static partial Regex StateLine();

    // S0 -->|"Rule"| S1
    [GeneratedRegex(@"^(?<source>\S+) -->\|""(?<rule>.*)""\| (?<target>\S+)$")]
    private static partial Regex TransitionLine();

    // class S0,S1 emphasized
    [GeneratedRegex(@"^class (?<ids>\S+) emphasized$")]
    private static partial Regex EmphasizedLine();

    // The look of the start marker and of emphasized states: red and bold.
    [GeneratedRegex(@"^(style _start_ \S+|classDef emphasized stroke:#ff0000,\S*font-weight:bold)$")]
    private static partial Regex StyleLine();
}
