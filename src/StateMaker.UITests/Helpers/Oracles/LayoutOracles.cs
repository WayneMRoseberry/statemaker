using System.Text.RegularExpressions;
using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;

namespace StateMaker.UITests.Helpers.Oracles;

/// <summary>Oracles about time, text and layout: A-17 and A-19 to A-22.</summary>
public static partial class LayoutOracles
{
    private static readonly TimeSpan LongestStep = TimeSpan.FromSeconds(5);

    // A place can differ this much, in pixels, because of rounding.
    private const double Tolerance = 1;

    // A graph that fits only at a smaller zoom than this opens at its beginning (viewer PRD, 26a).
    private const double SmallestOpeningZoom = 0.25;

    /// <summary>
    /// A page that never becomes idle cannot be read. <see cref="OracleRunner"/> then reports a
    /// violation of this oracle itself.
    /// </summary>
    public static StepOracle BecomesIdle { get; } = new("A-17", FindingLevel.Fail,
        "The page becomes idle within 30 seconds, and \"Building\u2026\" does not stay on screen.",
        _ => true,
        c => new[] { c.Page.BuildButtonText, c.Page.StatusLine }
            .Where(text => text?.Contains("Building", StringComparison.Ordinal) == true)
            .Select(text => new Violation("The build is over", $"The page still says \"{text}\"")));

    public static StepOracle NoBrokenText { get; } = new("A-19", FindingLevel.Investigate,
        "No text on the page contains undefined, NaN or [object Object], unless the loaded file does.",
        _ => true,
        c =>
        {
            var texts = c.Drawn.Nodes.Select(n => n.Label).Concat(c.Drawn.Edges.Select(e => e.Label)).Append(c.Page.Text);
            return texts.SelectMany(text => BrokenText().Matches(text).Select(m => (m.Value, Around: Excerpt(text, m))))
                .DistinctBy(found => found.Value)
                .Where(found => !IsInFiles(found.Value, c.Session))
                .Select(found => new Violation($"No \"{found.Value}\" on the page", $"\"{found.Around}\""));
        });

    public static StepOracle GraphFitsOrOpensAtStart { get; } = new("A-20", FindingLevel.Investigate,
        "After Fit, the whole graph is on screen. After a step that shows a new graph or look, it is too, unless it is"
            + " too large for that. Then the view is at its beginning, with a note.",
        c => c.IsFitted,
        c => c.Drawn.Nodes.Count == 0 ? FindNote(c, false)
            : c.Action.Kind == UserActionKind.Fit ? [.. FindNote(c, false), .. FindOutside(c)]
            : FindWrongOpening(c));

    private static List<Violation> FindWrongOpening(StepContext c)
    {
        // The labels of arrows take space too, and their places are not known. So the real zoom
        // can be a little less than this one, and close to the limit both views are right.
        const double SpaceForLabels = 1.1;
        var zoom = GetZoomThatFits(c);
        var opensAtStart = zoom < SmallestOpeningZoom
            || zoom < SmallestOpeningZoom * SpaceForLabels && c.Page.SizeNote is not null;
        if (!opensAtStart)
            return [.. FindNote(c, false), .. FindOutside(c)];

        var violations = new List<Violation>(FindNote(c, true));
        if (Math.Abs(c.Drawn.View.Zoom - SmallestOpeningZoom) > 0.001)
            violations.Add(new($"Zoom level {SmallestOpeningZoom}, because the graph fits only at {zoom:0.####}", $"{c.Drawn.View.Zoom:0.####}"));
        var first = FindFirstNodes(c);
        if (!first.Any(n => IsInside(n, c.Page.GraphArea)))
            violations.Add(new("The beginning of the graph is on screen", $"{first[0].Id} is not completely inside the graph area"));
        return violations;
    }

    private static IEnumerable<Violation> FindNote(StepContext c, bool isExpected)
    {
        var expected = isExpected ? "Graph is larger than the screen" : null;
        return c.Page.SizeNote == expected ? []
            : [new Violation(expected is null ? "No note about the size" : $"The note \"{expected}\"", c.Page.SizeNote ?? "No note")];
    }

    private static IEnumerable<Violation> FindOutside(StepContext c)
    {
        var outside = c.Drawn.Nodes.Count(n => !IsInside(n, c.Page.GraphArea));
        return outside == 0 ? []
            : [new Violation("All states or rules are inside the graph area",
                $"{outside} of {c.Drawn.Nodes.Count} are not completely inside, at zoom level {c.Drawn.View.Zoom:0.####}")];
    }

    // The first rule, or the starting state. If that is hidden, every state of the top row.
    private static List<DrawnNode> FindFirstNodes(StepContext c)
    {
        var nodes = c.Drawn.Nodes;
        if (c.IsRulesView)
        {
            var firstId = c.Now.Server.BuildFile?.Rules[0].Id;
            return nodes.Where(n => n.Id == firstId).DefaultIfEmpty(nodes[0]).ToList();
        }
        var start = nodes.Where(n => n.IsStart).ToList();
        var top = nodes.Min(n => n.Y);
        return start.Count > 0 ? start : nodes.Where(n => n.Y <= top + Tolerance * c.Drawn.View.Zoom).ToList();
    }

    // Worked out from what is drawn, so that it does not depend on what the viewer decided.
    private static double GetZoomThatFits(StepContext c)
    {
        // The space that the viewer keeps free on each side.
        const double Padding = 30;
        var nodes = c.Drawn.Nodes;
        var width = nodes.Max(n => n.X + n.Width / 2) - nodes.Min(n => n.X - n.Width / 2);
        var height = nodes.Max(n => n.Y + n.Height / 2) - nodes.Min(n => n.Y - n.Height / 2);
        var area = c.Page.GraphArea;
        return c.Drawn.View.Zoom * Math.Min((area.Width - 2 * Padding) / width, (area.Height - 2 * Padding) / height);
    }

    private static bool IsInside(DrawnNode n, PageArea area) =>
        n.X - n.Width / 2 >= area.X - Tolerance && n.X + n.Width / 2 <= area.X + area.Width + Tolerance
        && n.Y - n.Height / 2 >= area.Y - Tolerance && n.Y + n.Height / 2 <= area.Y + area.Height + Tolerance;

    public static StepOracle NoOverlaps { get; } = new("A-21", FindingLevel.Investigate,
        "After an automatic layout, no two states or rules overlap.",
        c => c.IsArranged,
        c =>
        {
            var nodes = c.Drawn.Nodes;
            var overlaps = new List<string>();
            for (var i = 0; i < nodes.Count; i++)
            {
                for (var j = i + 1; j < nodes.Count; j++)
                {
                    if (Overlap(nodes[i], nodes[j], Tolerance * c.Drawn.View.Zoom))
                        overlaps.Add($"{nodes[i].Id} and {nodes[j].Id}");
                }
            }
            return Compare.ToViolations("No overlaps", overlaps);
        });

    public static StepOracle QuickSteps { get; } = new("A-22", FindingLevel.Investigate,
        $"A step that does not build takes less than {LongestStep.TotalSeconds} seconds for a machine of up to"
            + $" {MachineFile.LargestSmallMachine} states.",
        c => c.Action.Kind != UserActionKind.Build && IsSmall(c.SessionBefore) && IsSmall(c.Session),
        c => c.ResponseTime < LongestStep ? []
            : [new Violation($"Less than {LongestStep.TotalSeconds} seconds", $"The page was busy for {c.ResponseTime.TotalSeconds:0.0} seconds")]);

    private static bool IsSmall(SessionRecord session) =>
        (session.Machine?.States.Count ?? 0) <= MachineFile.LargestSmallMachine;

    private static bool Overlap(DrawnNode a, DrawnNode b, double tolerance) =>
        Math.Abs(a.X - b.X) < (a.Width + b.Width) / 2 - tolerance
        && Math.Abs(a.Y - b.Y) < (a.Height + b.Height) / 2 - tolerance;

    private static bool IsInFiles(string text, SessionRecord session) => session.FilePaths.Any(path =>
        Path.GetFileName(path).Contains(text, StringComparison.Ordinal)
        || File.Exists(path) && File.ReadAllText(path).Contains(text, StringComparison.Ordinal));

    private static string Excerpt(string text, Match match)
    {
        const int Around = 40;
        var start = Math.Max(0, match.Index - Around);
        var end = Math.Min(text.Length, match.Index + match.Length + Around);
        return text[start..end].ReplaceLineEndings(" ");
    }

    // The viewer's own message about a mistake in a build file says "undefined variable".
    [GeneratedRegex(@"\bundefined\b(?! variable)|\bNaN\b|\[object Object\]")]
    private static partial Regex BrokenText();
}
