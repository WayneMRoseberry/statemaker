using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;
using StateMaker.Viewer;

namespace StateMaker.UITests.Helpers.Oracles;

/// <summary>What the oracles at the end of a test use. They run one after the other, on the same viewer.</summary>
public sealed class EndContext
{
    private readonly OracleRunner _runner;

    public EndContext(OracleRunner runner, ViewerHelper viewer, FilterHelper filter, SaveHelper save,
        SavedFiles files)
    {
        ArgumentNullException.ThrowIfNull(runner);
        _runner = runner;
        Viewer = viewer;
        Filter = filter;
        Save = save;
        Files = files;
        SavedJpgs = runner.SavedJpgs.ToList();
        Original = runner.Session;
    }

    public ViewerHelper Viewer { get; }
    public FilterHelper Filter { get; }
    public SaveHelper Save { get; }
    public SavedFiles Files { get; }

    /// <summary>The JPG files that the steps of the test saved.</summary>
    public IReadOnlyList<SavedFile> SavedJpgs { get; }

    /// <summary>What was loaded when the steps of the test were done.</summary>
    public SessionRecord Original { get; }

    public SessionRecord Session => _runner.Session;

    public Snapshot Now => _runner.Now ?? throw new InvalidOperationException("The page has not been opened.");

    /// <summary>The drawing of the machine that E-04 saved and loaded again, or null before that.</summary>
    public PageSnapshot? Reloaded { get; set; }

    public async Task ShowMachineAsync()
    {
        if (Session.View != ViewerView.Machine)
            await Viewer.ShowMachineAsync();
    }
}

/// <summary>
/// Oracles that run once at the end of every test: E-01 to E-06, and S-09 and S-14, which apply
/// only to some tests but need the page for themselves.
/// </summary>
public static class EndOracles
{
    private const string NoMachine = "no machine is loaded";

    // Two drawings of the same machine can differ this much, in units of the drawing.
    private const double PlaceTolerance = 1;

    public static EndOracle Refresh { get; } = new("E-01", FindingLevel.Fail,
        "After the page is refreshed, the build file, machine, filter, display mode and active view are the same.",
        _ => null,
        async c =>
        {
            var before = c.Now;
            await c.Viewer.RefreshAsync();
            var now = c.Now;
            return Compare.ToViolations("Everything as before the refresh",
            [
                .. Compare.Items("loaded or shown:", Describe(before), Describe(now)),
                .. Compare.Machines(before.Machine, now.Machine),
                // A refresh closes the detail panel, so the selection does not count.
                .. Compare.Drawings(before.Page.Drawn, now.Page.Drawn, withSelection: false),
            ]);

            static IEnumerable<string> Describe(Snapshot s) =>
            [
                $"file name {s.Page.ModelFileName}", $"build file {s.Server.BuildFile?.FileName}",
                $"machine {s.Server.ModelFileName}", $"filter {s.Server.FilterFileName}", $"{s.Page.FilterName}",
                $"display mode {s.Server.Mode}", $"status line {s.Page.StatusLine}",
                $"Rules active: {s.Page.IsRulesViewActive}", $"Machine active: {s.Page.IsMachineViewActive}",
            ];
        });

    public static EndOracle Views { get; } = new("E-02", FindingLevel.Fail,
        "After a switch to Rules and back, the same states, transitions and emphasis are drawn.",
        c => c.Session.IsBuilt ? null : "there is no build file with a built machine",
        async c =>
        {
            await c.ShowMachineAsync();
            var before = c.Now.Page.Drawn;
            await c.Viewer.ShowRulesAsync();
            await c.Viewer.ShowMachineAsync();
            return Compare.ToViolations("The same drawing as before",
                Compare.Drawings(before, c.Now.Page.Drawn, withSelection: false));
        });

    public static EndOracle ModeAndBack { get; } = new("S-09", FindingLevel.Fail,
        "Changing the display mode and changing it back shows the same graph.",
        c => c.Session.HasMachine && c.Session.Filter is not null ? null : "no filter is loaded",
        async c =>
        {
            await c.ShowMachineAsync();
            var mode = c.Session.Mode;
            var before = c.Now;
            // A mode that hides states, so that the graph is drawn again both times.
            await c.Filter.SetModeAsync(mode == ViewMode.Hide ? ViewMode.ShowOnlyAllPaths : ViewMode.Hide);
            await c.Filter.SetModeAsync(mode);
            return Compare.ToViolations("The same graph as before",
            [
                .. Compare.Drawings(before.Page.Drawn, c.Now.Page.Drawn, withSelection: false),
                .. Compare.Machines(Compare.VisibleMachine(before.Server), Compare.VisibleMachine(c.Now.Server)),
            ]);
        });

    public static EndOracle JpgImages { get; } = new("S-14", FindingLevel.Investigate,
        "A JPG opens as an image, is not blank, and is about twice as wide and high at 2\u00d7 as at 1\u00d7.",
        c => c.SavedJpgs.Count == 0 ? "no JPG was saved" : null,
        async c =>
        {
            var violations = new List<Violation>();
            foreach (var file in c.SavedJpgs)
                await ReadJpgAsync(c, file, violations);

            // The saved images can be read without a machine, but a new one cannot be saved. That
            // is so when a build file was loaded after the last JPG, and not built.
            if (!c.Session.HasMachine)
                return violations;

            // Drawing a large machine as an image takes long, and 2\u00d7 can be too large.
            await c.ShowMachineAsync();
            var drawn = c.Now.Page.Drawn;
            if (drawn.Nodes.Count is > 0 and <= MachineFile.LargestSmallMachine && JpgSize.IsTooLarge(drawn, 2) == false)
            {
                var single = await ReadJpgAsync(c, await c.Save.SaveJpgAsync(1), violations);
                var twice = await ReadJpgAsync(c, await c.Save.SaveJpgAsync(2), violations);
                if (single is not null && twice is not null)
                    violations.AddRange(CompareScales(single, twice));
            }
            return violations;
        });

    private static async Task<ImageFacts?> ReadJpgAsync(EndContext c, SavedFile file, List<Violation> violations)
    {
        try
        {
            var image = await c.Files.ReadJpgAsync(file);
            if (image.IsBlank)
                violations.Add(new("An image with the graph", $"{file.SuggestedName} has the same color everywhere"));
            return image;
        }
        catch (Microsoft.Playwright.PlaywrightException ex)
        {
            violations.Add(new("A file that opens as an image", $"{file.SuggestedName}: {ex.Message}"));
            return null;
        }
    }

    /// <summary>Compares the same graph at 1x and 2x. The sides are rounded to whole pixels.</summary>
    public static IEnumerable<Violation> CompareScales(ImageFacts once, ImageFacts twice)
    {
        ArgumentNullException.ThrowIfNull(once);
        ArgumentNullException.ThrowIfNull(twice);
        return IsTwice(once.Width, twice.Width) && IsTwice(once.Height, twice.Height) ? []
            : [new Violation($"About {once.Width * 2} by {once.Height * 2} pixels", $"{twice.Width} by {twice.Height} pixels")];

        static bool IsTwice(int one, int two) => Math.Abs(two - 2 * one) <= 4 + one / 50;
    }

    public static EndOracle FilterOff { get; } = new("E-03", FindingLevel.Fail,
        "Show all items shows the machine as it was loaded or built, with no emphasis and no attributes from the filter.",
        c => !c.Session.HasMachine ? NoMachine : c.Session.Filter is null ? "no filter is loaded" : null,
        async c =>
        {
            await c.ShowMachineAsync();
            await c.Filter.SetModeAsync(ViewMode.ShowAll);
            var drawn = c.Now.Page.Drawn;
            return Compare.ToViolations("The whole machine, without emphasis",
            [
                .. Compare.Machines(c.Original.Machine, Compare.VisibleMachine(c.Now.Server)),
                .. Compare.Items("state", c.Original.Machine!.States.Select(s => s.Id), drawn.Nodes.Select(n => n.Id)),
                .. Compare.Items("transition", c.Original.Machine.Transitions.Select(Compare.Name), drawn.Edges.Select(Compare.Name)),
                .. Compare.Items("emphasis of", [], drawn.Nodes.Where(n => n.HasRedBorder || n.HasBoldLabel).Select(n => n.Id)),
            ]);
        });

    public static EndOracle SaveAndReload { get; } = new("E-04", FindingLevel.Fail,
        "The machine saved as Full Machine and opened with Load Model has the same states, variables, transitions and starting state.",
        c => c.Session.HasMachine ? null : NoMachine,
        async c =>
        {
            await c.ShowMachineAsync();
            // The viewer asks what to save only while a filter is active.
            var saved = c.Session.IsFilterActive
                ? await c.Save.SaveFilteredMachineAsync(JsonScope.Full)
                : await c.Save.SaveMachineAsync();
            await c.Viewer.LoadMachineAsync(MachineFile.FromFile(saved.FullPath));
            c.Reloaded = c.Now.Page;
            return Compare.ToViolations("The same machine as before it was saved",
                Compare.Machines(c.Original.Machine, Compare.VisibleMachine(c.Now.Server)));
        });

    public static EndOracle SamePicture { get; } = new("E-05", FindingLevel.Investigate,
        "The reloaded machine is drawn in the same positions as a fresh drawing of the original.",
        c => c.Reloaded is null ? "the machine was not saved and loaded again" : null,
        async c =>
        {
            // The user may have moved states, so the original is loaded, or built, again.
            if (c.Original.MachineFile is { } file)
            {
                await c.Viewer.LoadMachineAsync(file);
            }
            else
            {
                await c.Viewer.LoadBuildFileAsync(c.Original.BuildFile!);
                await c.Viewer.BuildAsync();
            }
            return Compare.ToViolations("The same places", FindMoved(c.Now.Page, c.Reloaded!));
        });

    public static EndOracle StillWorking { get; } = new("E-06", FindingLevel.Fail,
        "After everything else, a known valid machine file can be loaded and is shown correctly.",
        _ => null,
        async c =>
        {
            var known = MachineFile.FromSampleData("machine_cart_3options_select_buy.json");
            await c.Viewer.LoadMachineAsync(known);
            var page = c.Now.Page;
            return Compare.ToViolations($"{known.FileName} is shown",
            [
                .. Compare.Items("file name", [known.FileName], [page.ModelFileName ?? "none"]),
                .. Compare.Items("status line", [known.WholeMachineStatus], [page.StatusLine ?? "none"]),
                .. Compare.Items("state", known.Content!.States.Select(s => s.Id), page.Drawn.Nodes.Select(n => n.Id)),
                .. Compare.Items("transition", known.Content.Transitions.Select(Compare.Name), page.Drawn.Edges.Select(Compare.Name)),
            ]);
        });

    /// <summary>
    /// Describes the states that are in another place in the second drawing. The zoom and the
    /// position of the view do not count, because a message can make the graph area smaller.
    /// </summary>
    public static IReadOnlyList<string> FindMoved(PageSnapshot expected, PageSnapshot actual)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);

        var moved = new List<string>();
        foreach (var node in expected.Drawn.Nodes)
        {
            if (actual.Drawn.FindState(node.Id) is not { } other)
            {
                moved.Add($"{node.Id} is missing");
                continue;
            }
            var (x, y) = Place(node, expected);
            var (otherX, otherY) = Place(other, actual);
            if (Math.Abs(x - otherX) > PlaceTolerance || Math.Abs(y - otherY) > PlaceTolerance)
                moved.Add($"{node.Id} is at {otherX:0}, {otherY:0} and not at {x:0}, {y:0}");
        }
        return moved;

        static (double X, double Y) Place(DrawnNode node, PageSnapshot page)
        {
            var view = page.Drawn.View;
            return ((node.X - page.GraphArea.X - view.PanX) / view.Zoom, (node.Y - page.GraphArea.Y - view.PanY) / view.Zoom);
        }
    }
}
