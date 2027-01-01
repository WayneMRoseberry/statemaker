using Microsoft.Extensions.Logging;
using StateMaker.UITests.Helpers;
using StateMaker.UITests.Helpers.Oracles;
using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;
using StateMaker.Viewer;

namespace StateMaker.UITests.Tests.Support;

using LogLevel = Microsoft.Extensions.Logging.LogLevel;

/// <summary>
/// Shows that each oracle finds its fault, and finds nothing when all is well. The snapshots are
/// made by hand or with the viewer's session, so these tests need no browser and always run.
/// </summary>
public sealed class OracleTests : IDisposable
{
    private static readonly StepRecords NoRecords = new([], [], [], []);

    private readonly TestFiles _files = new();

    public void Dispose() => _files.Dispose();

    // ---- Good steps ----

    private static MachineFile Cart => MachineFile.FromSampleData("machine_cart_3options_select_buy.json");
    private static FilterFileData Fish => FilterFileData.FromSampleData("filter_cart_fish.json");

    /// <summary>
    /// Does the actions with the viewer's session, and draws a page as the viewer should. Returns
    /// what the oracles get for the last action.
    /// </summary>
    private static StepContext After(params UserAction[] actions)
    {
        var session = new ViewerSession();
        StepContext? context = null;
        foreach (var action in actions)
        {
            var recordBefore = context?.Session ?? SessionRecord.Empty;
            var record = recordBefore.After(action);
            var error = Record.Exception(() => Do(session, action));
            Assert.Equal(record.MustBeRefused, error is not null);

            var graph = session.GetGraph();
            var machine = graph.ModelFileName is null ? null : MachineContent.Parse(session.ExportJson(visibleOnly: false).Content);
            if (action.Kind == UserActionKind.Build && error is null)
                record = record.WithBuiltMachine(machine);
            var records = error is null ? NoRecords : NoRecords with
            {
                ViewerLog = [new LogEntry(LogLevel.Warning, "StateMaker.Viewer", "Refused", null)],
                Console = [new ConsoleEntry("error", "Failed to load resource: the server responded with a status of 400 (Bad Request)", "")],
                FailedResponses = [new FailedResponse(400, "POST", "/api")],
            };
            context = new StepContext(action, recordBefore, record, context?.Now,
                new Snapshot(DrawPage(graph, error?.Message), graph, machine), records, TimeSpan.FromSeconds(1));
        }
        return context!;
    }

    private static void Do(ViewerSession session, UserAction action)
    {
        switch (action.Kind)
        {
            case UserActionKind.LoadMachine:
                session.LoadModelFromJson(action.Machine!.FileName, File.ReadAllText(action.Machine.FullPath));
                break;
            case UserActionKind.LoadBuildFile:
                session.LoadBuildFile(action.BuildFile!.FileName, File.ReadAllText(action.BuildFile.FullPath));
                break;
            case UserActionKind.LoadFilter:
                session.LoadFilter(action.Filter!.FileName, File.ReadAllText(action.Filter.FullPath));
                break;
            case UserActionKind.Build:
                session.Build();
                break;
            case UserActionKind.SetMode:
                session.SetMode(action.Mode);
                break;
            case UserActionKind.ClearFilter:
                session.ClearFilter();
                break;
            case UserActionKind.ShowRules:
                session.SetView(ViewerView.Rules);
                break;
            case UserActionKind.ShowMachine:
                session.SetView(ViewerView.Machine);
                break;
        }
    }

    private static PageSnapshot DrawPage(GraphDto graph, string? message)
    {
        var isRules = graph.View == "Rules";
        var hasMachine = graph.ModelFileName is not null;
        var nodes = isRules
            ? graph.BuildFile!.Rules.Select((r, i) => Node(r.Id, i) with
            {
                Kind = "rule",
                Label = string.Join('\n', [r.Name, "", $"When: {r.Condition}",
                    .. r.Transformations.Select(t => $"{t.Variable} = {t.Expression}").DefaultIfEmpty("No transformations")]),
            })
            : graph.States.Select((s, i) => Node(s.Id, i) with { IsStart = s.IsStart, HasRedBorder = s.IsMatch, HasBoldLabel = s.IsMatch });
        var drawn = new DrawnGraph(nodes.ToList(),
            isRules ? [] : graph.Transitions.Select(t => new DrawnEdge(t.Id, t.Source, t.Target, t.RuleName)).ToList(),
            new DrawnView(1, 0, 0, true));
        var isActive = graph.FilterFileName is not null && graph.Mode != "ShowAll";
        var status = isRules
            ? $"{drawn.Nodes.Count} rules \u00b7 max states 20"
            : !hasMachine ? null
            : $"Showing {drawn.Nodes.Count} of {graph.TotalStateCount} states \u00b7 {drawn.Edges.Count} of {graph.TotalTransitionCount} transitions"
                + (isActive ? $" \u00b7 {graph.MatchedCount} matched filter" : "");
        return new PageSnapshot(drawn, new PageArea(0, 0, 1000, 1000),
            graph.BuildFile?.FileName ?? graph.ModelFileName,
            isRules || graph.FilterFileName is null ? null : $"Filter: {graph.FilterFileName}{(isActive ? "" : " (off)")}",
            message, drawn.Nodes.Count == 0 ? "Nothing to show" : null, SizeNote: null, status, "Build",
            CanBuild: graph.BuildFile is not null, CanFilter: hasMachine && !isRules, CanSave: hasMachine && !isRules,
            CanShowRules: graph.BuildFile is not null, CanShowMachine: hasMachine,
            IsRulesViewActive: isRules, IsMachineViewActive: hasMachine && !isRules,
            DetailTitle: null, IsBuildPanelOpen: isRules, Text: "Load Model");

        static DrawnNode Node(string id, int i) =>
            new(id, "state", id, 50 + 100 * (i % 10), 50 + 60 * (i / 10), 60, 40, false, false, false, false);
    }

    private static StepContext Emphasized => After(UserAction.Open, UserAction.LoadMachine(Cart), UserAction.LoadFilter(Fish));

    private static StepContext Rules => After(UserAction.Open, UserAction.LoadBuildFile(BuildFileData.Simple));

    private static StepContext Built =>
        After(UserAction.Open, UserAction.LoadBuildFile(BuildFileData.Simple), UserAction.Build);

    private static StepContext Refused => After(UserAction.Open, UserAction.LoadMachine(Cart), UserAction.LoadFilter(Fish),
        UserAction.LoadFilter(new FilterFileData(MachineFile.SamplePath("filter_invalid_json.json"), null)));

    private const string SizeNote = "Graph is larger than the screen";

    private static StepContext Loaded => After(UserAction.Open, UserAction.LoadMachine(Cart));

    private static StepContext Fitted => After(UserAction.Open, UserAction.LoadMachine(Cart), UserAction.Fit);

    private static StepContext WithoutStart => After(UserAction.Open, UserAction.LoadMachine(Cart),
        UserAction.LoadFilter(FilterFileData.FromSampleData("filter_start_state.json")), UserAction.SetMode(ViewMode.Hide));

    private static StepContext ManyRules => After(UserAction.Open, UserAction.LoadBuildFile(
        BuildFileData.Valid(MachineFile.SamplePath("build_cart_3options_select_buy.json"), new BuildOutcome(9, 10))));

    /// <summary>
    /// Draws everything in one column, in an area 1000 high. With 9 states, a gap of 1000 fits only
    /// at a zoom of 0.117, a gap of 400 at 0.29, and a gap of 450 at 0.26, so close to the limit.
    /// </summary>
    private static StepContext InColumn(StepContext c, double gap, double zoom, string? note, double top = 30) =>
        WithPage(c, p => p with
        {
            SizeNote = note,
            Drawn = p.Drawn with
            {
                View = p.Drawn.View with { Zoom = zoom },
                Nodes = p.Drawn.Nodes.Select((n, i) => n with
                {
                    X = 500, Y = top + (20 + gap * i) * zoom, Width = 60 * zoom, Height = 40 * zoom,
                }).ToList(),
            },
        });

    private static StepContext WithSelection(string selected, string title) => WithPage(Emphasized, p => p with
    {
        DetailTitle = title,
        Drawn = WithNode(p.Drawn, selected, n => n with { IsSelected = true }),
    });

    [Fact]
    public void GoodSteps_HaveNoFindings()
    {
        AssertNone(After(UserAction.Open));
        AssertNone(After(UserAction.Open, UserAction.LoadMachine(Cart)));
        AssertNone(Emphasized);
        AssertNone(Rules);
        AssertNone(Built);
        AssertNone(Refused);
        AssertNone(WithSelection("S5", "State S5"));
        AssertNone(After(UserAction.Open, UserAction.LoadBuildFile(BuildFileData.Simple), UserAction.Build,
            UserAction.ShowRules, UserAction.ShowMachine));
        AssertNone(After(UserAction.Open, UserAction.LoadMachine(Cart), UserAction.LoadFilter(Fish), UserAction.ClearFilter));
        AssertNone(After(UserAction.Open, UserAction.LoadBuildFile(_files.BuildWithBadExpression()), UserAction.Build));
        foreach (var mode in Enum.GetValues<ViewMode>())
            AssertNone(After(UserAction.Open, UserAction.LoadMachine(Cart), UserAction.LoadFilter(Fish), UserAction.SetMode(mode)));
        AssertNone(After(UserAction.Open, UserAction.LoadMachine(Cart),
            UserAction.LoadFilter(FilterFileData.FromSampleData("filter_all_states.json")), UserAction.SetMode(ViewMode.Hide)));
    }

    [Fact]
    public void LargeGraphs_OpenAtTheirBeginning_AndFitShowsAll()
    {
        AssertNone(InColumn(Loaded, 1000, 0.25, SizeNote));
        AssertNone(InColumn(WithoutStart, 1200, 0.25, SizeNote));
        AssertNone(InColumn(ManyRules, 1700, 0.25, SizeNote));
        AssertNone(InColumn(Fitted, 1000, 0.117, null));
        AssertNone(InColumn(Loaded, 400, 0.29, null));
        // The labels of the arrows can decide whether this one fits.
        AssertNone(InColumn(Loaded, 450, 0.258, null));
        AssertNone(InColumn(Loaded, 450, 0.25, SizeNote));
    }

    private static void AssertNone(StepContext context) => Assert.Equal([], Find(context));

    private static List<(string Id, string Text)> Find(StepContext context) =>
        OracleRunner.Check(OracleList.All.OfType<StepOracle>(), context)
            .Select(f => (f.Oracle.Id, $"{f.Violation}")).ToList();

    // ---- Bad steps ----

    private static StepContext WithPage(StepContext c, Func<PageSnapshot, PageSnapshot> change) =>
        c with { Now = c.Now with { Page = change(c.Now.Page) } };

    private static StepContext WithDrawn(StepContext c, Func<DrawnGraph, DrawnGraph> change) =>
        WithPage(c, p => p with { Drawn = change(p.Drawn) });

    private static DrawnGraph WithNode(DrawnGraph drawn, string id, Func<DrawnNode, DrawnNode> change) =>
        drawn with { Nodes = drawn.Nodes.Select(n => n.Id == id ? change(n) : n).ToList() };

    private static StepContext WithLog(StepContext c, LogLevel level) => c with
    {
        Records = c.Records with { ViewerLog = [new LogEntry(level, "StateMaker.Viewer", "Something", null)] },
    };

    private static MachineContent WithoutVariables(MachineContent machine) => machine with
    {
        States = machine.States.Select(s => s with { Variables = new Dictionary<string, object?>() }).ToList(),
    };

    // Each has one fault. Some faults break more than one rule, but the named oracle must see it.
    private static readonly (string Id, string Fault, Func<StepContext> Create)[] Faults =
    [
        ("A-01", "an error in the log", () => WithLog(Emphasized, LogLevel.Error)),
        ("A-01", "an error in the log of a refusal", () => WithLog(Refused, LogLevel.Critical)),
        ("A-02", "an exception", () => Emphasized with { Records = NoRecords with { PageErrors = ["TypeError"] } }),
        ("A-03", "a console error", () => Emphasized with { Records = NoRecords with { Console = [new("error", "Oops", "")] } }),
        ("A-03", "another console error in a refusal", () => Refused with { Records = NoRecords with { Console = [new("error", "Oops", "")] } }),
        ("A-04", "an unexpected refusal", () => Emphasized with { Records = NoRecords with { FailedResponses = [new(400, "POST", "/api")] } }),
        ("A-04", "a server error in a refusal", () => Refused with { Records = NoRecords with { FailedResponses = [new(500, "POST", "/api")] } }),
        ("A-05", "a missing transition", () => WithDrawn(Emphasized, d => d with { Edges = d.Edges.Skip(1).ToList() })),
        ("A-05", "a transition drawn twice", () => WithDrawn(Emphasized, d => d with { Edges = [.. d.Edges, d.Edges[0]] })),
        ("A-05", "a missing state", () => WithDrawn(Emphasized, d => d with { Nodes = d.Nodes.Skip(1).ToList() })),
        ("A-05", "a rule with another text", () => WithDrawn(Rules, d => WithNode(d, "r0", n => n with { Label = "Other" }))),
        ("A-06", "a wrong number", () => WithPage(Emphasized, p => p with { StatusLine = "Showing 8 of 9 states \u00b7 10 of 10 transitions" })),
        ("A-06", "a wrong total", () => WithPage(Emphasized, p => p with { StatusLine = "Showing 9 of 10 states \u00b7 10 of 10 transitions" })),
        ("A-06", "no status line", () => WithPage(Emphasized, p => p with { StatusLine = null })),
        ("A-06", "a wrong number of rules", () => WithPage(Rules, p => p with { StatusLine = "2 rules \u00b7 max states 20" })),
        ("A-07", "two starts", () => WithDrawn(Emphasized, d => WithNode(d, "S1", n => n with { IsStart = true }))),
        ("A-07", "no start", () => WithDrawn(Emphasized, d => WithNode(d, "S0", n => n with { IsStart = false }))),
        ("A-08", "Build without a build file", () => WithPage(Emphasized, p => p with { CanBuild = true })),
        ("A-08", "Filter on rules", () => WithPage(Rules, p => p with { CanFilter = true })),
        ("A-09", "both views active", () => WithPage(Built, p => p with { IsRulesViewActive = true })),
        ("A-09", "no view active", () => WithPage(Rules, p => p with { IsRulesViewActive = false })),
        ("A-10", "a match that is not red", () => WithDrawn(Emphasized, d => WithNode(d, "S5", n => n with { HasRedBorder = false }))),
        ("A-10", "a match that is not bold", () => WithDrawn(Emphasized, d => WithNode(d, "S5", n => n with { HasBoldLabel = false }))),
        ("A-10", "red without a filter", () => WithDrawn(Built, d => WithNode(d, "S0", n => n with { HasRedBorder = true }))),
        ("A-11", "details of a state that is not selected", () => WithPage(Emphasized, p => p with { DetailTitle = "State S5" })),
        ("A-11", "details of another state", () => WithSelection("S4", "State S5")),
        ("A-11", "details in the Rules view", () => WithPage(Rules, p => p with { DetailTitle = "State S5" })),
        ("A-12", "the build panel with a machine", () => WithPage(Built, p => p with { IsBuildPanelOpen = true })),
        ("A-12", "no build panel with the rules", () => WithPage(Rules, p => p with { IsBuildPanelOpen = false })),
        ("A-13", "no message", () => WithPage(Refused, p => p with { Message = null })),
        ("A-13", "a lost filter", () => WithPage(Refused, p => p with { FilterName = null })),
        ("A-13", "another zoom level", () => WithDrawn(Refused, d => d with { View = d.View with { Zoom = 2 } })),
        ("A-14", "lost variables", () => Emphasized with
        {
            Now = Emphasized.Now with { Machine = WithoutVariables(Emphasized.Now.Machine!) },
        }),
        ("A-14", "no machine", () => Emphasized with { Now = Emphasized.Now with { Machine = null } }),
        ("A-15", "too many states", () => Built with
        {
            Now = Built.Now with
            {
                Machine = new MachineContent("S0", Enumerable.Range(0, 1001)
                    .Select(i => new StateContent($"S{i}", new Dictionary<string, object?>(), new Dictionary<string, object?>())).ToList(), []),
            },
        }),
        ("A-16", "an empty area without a message", () => WithPage(After(UserAction.Open), p => p with { Placeholder = null })),
        ("A-17", "a build that stays on screen", () => WithPage(Built, p => p with { StatusLine = "Building\u2026" })),
        ("A-18", "a warning", () => WithLog(Emphasized, LogLevel.Warning)),
        ("A-19", "undefined", () => WithPage(Emphasized, p => p with { Text = "Showing undefined states" })),
        ("A-19", "an object in a label", () => WithDrawn(Rules, d => WithNode(d, "r0", n => n with { Label = "[object Object]" }))),
        ("A-20", "a state off the screen", () => WithDrawn(Emphasized, d => WithNode(d, "S3", n => n with { X = 990 }))),
        ("A-20", "a large graph that opens in the middle", () => InColumn(Loaded, 1000, 0.25, SizeNote, top: -1000)),
        ("A-20", "a large graph without the note", () => InColumn(Loaded, 1000, 0.25, null)),
        ("A-20", "a large graph that opens as a whole", () => InColumn(Loaded, 1000, 0.117, null)),
        ("A-20", "a large graph at another zoom", () => InColumn(Loaded, 1000, 0.5, SizeNote)),
        ("A-20", "a graph that fits but opens as a large one", () => InColumn(Loaded, 400, 0.25, SizeNote)),
        ("A-20", "a small graph with the note", () => WithPage(Loaded, p => p with { SizeNote = SizeNote })),
        ("A-20", "the top row off the screen without a start", () => InColumn(WithoutStart, 1200, 0.25, SizeNote, top: -200)),
        ("A-20", "the first rule off the screen", () => InColumn(ManyRules, 1700, 0.25, SizeNote, top: -200)),
        ("A-20", "Fit that leaves states off the screen", () => InColumn(Fitted, 1000, 0.25, null)),
        ("A-20", "Fit that keeps the note", () => InColumn(Fitted, 1000, 0.117, SizeNote)),
        ("A-20", "the note on an empty area", () => WithPage(After(UserAction.Open), p => p with { SizeNote = SizeNote })),
        ("A-21", "two states in one place", () => WithDrawn(Built, d => WithNode(d, "S1", n => n with { X = d.Nodes[0].X + 5 }))),
        ("A-22", "a slow step", () => Emphasized with { ResponseTime = TimeSpan.FromSeconds(5.1) }),
        ("A-23", "a filter that was kept", () => WithPage(Built, p => p with { FilterName = "Filter: old.json" })),
        ("A-23", "another file", () => WithPage(Emphasized, p => p with { ModelFileName = "old.json" })),
        ("A-23", "another mode", () => Emphasized with { Now = Emphasized.Now with { Server = Emphasized.Now.Server with { Mode = "Hide" } } }),
        ("A-23", "the other view", () => WithPage(Built, p => p with { IsRulesViewActive = true, IsMachineViewActive = false })),
    ];

    // ---- Oracles for a build, a filter, a save or the rules ----

    private static StepContext Hidden => After(UserAction.Open, UserAction.LoadMachine(Cart), UserAction.LoadFilter(Fish),
        UserAction.SetMode(ViewMode.Hide));

    private static StepContext AllPaths => After(UserAction.Open, UserAction.LoadMachine(Cart), UserAction.LoadFilter(Fish),
        UserAction.SetMode(ViewMode.ShowOnlyAllPaths));

    private static StepContext ShownAll => After(UserAction.Open, UserAction.LoadMachine(Cart), UserAction.LoadFilter(Fish),
        UserAction.SetMode(ViewMode.ShowAll));

    private StepContext BuiltWithLimits(int maxStates, int maxDepth)
    {
        var built = After(UserAction.Open, UserAction.LoadBuildFile(_files.BuildWithLimits(maxStates, maxDepth)), UserAction.Build);
        return WithPage(built, p => p with { Message = built.Now.Server.BuildNotice });
    }

    /// <summary>Saves what the actions show, as the viewer should, and lets a test change the file.</summary>
    private StepContext Saved(SaveFormat format, JsonScope scope, Func<string, string>? change = null, string? name = null,
        params UserAction[] actions)
    {
        var attempt = new SaveAttempt(format, scope: scope);
        var before = After(actions);
        var content = format == SaveFormat.Mermaid ? before.Other.ExportMermaid(before.Session)
            : before.Other.ExportJson(before.Session, scope == JsonScope.Visible);
        var suggested = name ?? "saved.json";
        attempt.File = new SavedFile(suggested, _files.Write($"saved-{format}-{scope}.txt", change is null ? content : change(content)));
        return before with { Action = UserAction.Save(attempt), SessionBefore = before.Session, Before = before.Now };
    }

    private static readonly UserAction[] HideFish =
        [UserAction.Open, UserAction.LoadMachine(Cart), UserAction.LoadFilter(Fish), UserAction.SetMode(ViewMode.Hide)];

    private static readonly UserAction[] EmphasizeFish =
        [UserAction.Open, UserAction.LoadMachine(Cart), UserAction.LoadFilter(Fish)];

    private static readonly UserAction[] BuildSimple =
        [UserAction.Open, UserAction.LoadBuildFile(BuildFileData.Simple), UserAction.Build];

    private static StepContext WithServer(StepContext c, Func<GraphDto, GraphDto> change) =>
        c with { Now = c.Now with { Server = change(c.Now.Server) } };

    private static StepContext WithMachine(StepContext c, Func<MachineContent, MachineContent> change) =>
        c with { Now = c.Now with { Machine = change(c.Now.Machine!) } };

    private static MachineContent WithoutTransitions(MachineContent machine) => machine with { Transitions = [] };

    private static readonly (string Id, string Fault, Func<OracleTests, StepContext> Create)[] FaultsInSituations =
    [
        ("S-01", "a build that gives another machine", _ => WithMachine(Built, WithoutTransitions)),
        ("S-02", "a build without its variables", _ => WithMachine(Built, WithoutVariables)),
        ("S-03", "a machine that is cut short without a message", t => WithPage(t.BuiltWithLimits(5, 50), p => p with { Message = null })),
        ("S-04", "a message about a limit for a complete machine", _ => WithPage(Built, p => p with
        {
            Message = "The build stopped at the build file's limit of 20 states.",
        })),
        ("S-05", "a state missing in All paths", _ => WithServer(AllPaths, g => g with { States = g.States.Skip(1).ToList() })),
        ("S-06", "a state missing in Hide", _ => WithServer(Hidden, g => g with { States = g.States.Skip(1).ToList() })),
        ("S-06", "a match that is not hidden", _ => WithServer(Hidden, g => g with { States = [.. g.States, g.States[0] with { Id = "S5" }] })),
        ("S-07", "another count in one mode", _ => WithServer(Hidden, g => g with { MatchedCount = 2 })),
        ("S-08", "a state too many in All paths", _ => WithServer(AllPaths, g => g with { States = [.. g.States, g.States[0] with { Id = "S8" }] })),
        ("S-10", "an attribute that stays in Show all items", _ => WithServer(ShownAll, g => g with
        {
            States = g.States.Select(s => s with { Attributes = new Dictionary<string, object?> { ["item"] = "fish" } }).ToList(),
        })),
        ("S-11", "a state missing in a Mermaid file", t => t.Saved(SaveFormat.Mermaid, JsonScope.Full,
            text => text.Replace("S8([\"S8\"])", "", StringComparison.Ordinal), null, EmphasizeFish)),
        ("S-11", "a Mermaid file without emphasis", t => t.Saved(SaveFormat.Mermaid, JsonScope.Full,
            text => text.Replace("class S5 emphasized", "", StringComparison.Ordinal), null, EmphasizeFish)),
        ("S-12", "a full machine instead of the visible states", t => t.Saved(SaveFormat.Json, JsonScope.Visible,
            _ => File.ReadAllText(Cart.FullPath), null, HideFish)),
        ("S-13", "a saved file with another variable", t => t.Saved(SaveFormat.Json, JsonScope.Full,
            text => text.Replace("\"step\"", "\"stop\"", StringComparison.Ordinal), null, EmphasizeFish)),
        ("S-13", "a Mermaid file with another rule name", t => t.Saved(SaveFormat.Mermaid, JsonScope.Full,
            text => text.Replace("present options", "present", StringComparison.Ordinal), null, EmphasizeFish)),
        ("S-15", "a save that changes the zoom level", t => WithDrawn(t.Saved(SaveFormat.Json, JsonScope.Full, null, null, EmphasizeFish),
            d => d with { View = d.View with { Zoom = 2 } })),
        ("S-16", "the name of the build file", t => t.Saved(SaveFormat.Json, JsonScope.Full, null, "simple-build.json", BuildSimple)),
        ("S-17", "a rule that is cut off", _ => WithDrawn(ManyRules, d => WithNode(d, "r1", n => n with { Label = n.Label[..^3] }))),
        ("S-17", "two rules in the wrong order", _ => WithDrawn(ManyRules, d => WithNode(WithNode(d, "r0", n => n with { X = 150 }), "r1", n => n with { X = 50 }))),
    ];

    [Fact]
    public void GoodBuildsFiltersAndSaves_HaveNoFindings()
    {
        // The chain never ends, so each limit cuts it short, and a raised limit gives more.
        AssertNone(BuiltWithLimits(5, 50));
        AssertNone(BuiltWithLimits(50, 5));
        AssertNone(After(UserAction.Open, UserAction.LoadBuildFile(_files.BuildOfExactly100States()), UserAction.Build));
        AssertNone(ManyRules);
        foreach (var actions in new[] { HideFish, EmphasizeFish, BuildSimple })
        {
            AssertNone(Saved(SaveFormat.Mermaid, JsonScope.Full, null, null, actions));
            AssertNone(Saved(SaveFormat.Json, JsonScope.Full, null, null, actions));
            AssertNone(Saved(SaveFormat.Json, JsonScope.Visible, null, null, actions));
        }
    }

    [Fact]
    public void FilterOracles_AgreeWithTheViewer_ForEveryFilter()
    {
        foreach (var filter in FilterFileData.CreatePool().Where(f => f.FindMatches(Cart.Content!) is not null))
        {
            foreach (var mode in Enum.GetValues<ViewMode>())
                AssertNone(After(UserAction.Open, UserAction.LoadMachine(Cart), UserAction.LoadFilter(filter), UserAction.SetMode(mode)));
        }
    }

    [Theory]
    [InlineData(300, 200, 600, 400, true)]
    [InlineData(300, 200, 601, 399, true)]
    [InlineData(300, 200, 300, 200, false)]
    [InlineData(300, 200, 600, 200, false)]
    public void JpgAtTwoScales_MustBeTwiceAsLarge(int width, int height, int width2, int height2, bool isGood) =>
        Assert.Equal(isGood, !EndOracles.CompareScales(new(width, height, false, true), new(width2, height2, false, true)).Any());

    public static TheoryData<string, string> FaultNames()
    {
        var names = new TheoryData<string, string>();
        foreach (var (id, fault) in Faults.Select(f => (f.Id, f.Fault)).Concat(FaultsInSituations.Select(f => (f.Id, f.Fault))))
            names.Add(id, fault);
        return names;
    }

    [Theory]
    [MemberData(nameof(FaultNames))]
    public void Fault_IsFoundByItsOracle(string id, string fault)
    {
        var context = Faults.Where(f => f.Id == id && f.Fault == fault).Select(f => f.Create())
            .Concat(FaultsInSituations.Where(f => f.Id == id && f.Fault == fault).Select(f => f.Create(this))).Single();

        Assert.Contains(Find(context), f => f.Id == id && !f.Text.Contains("could not be made", StringComparison.Ordinal));
    }

    [Fact]
    public void EveryOracle_IsInTheListOnce_AndHasAFault()
    {
        Assert.Equal(
            [.. Enumerable.Range(1, 23).Select(i => $"A-{i:00}"), .. Enumerable.Range(1, 6).Select(i => $"E-{i:00}"),
                .. Enumerable.Range(1, 17).Select(i => $"S-{i:00}")],
            OracleList.All.Select(o => o.Id).Order());
        Assert.Equal(OracleList.All.OfType<StepOracle>().Select(o => o.Id).Order(), Faults.Select(f => f.Id).Concat(FaultsInSituations.Select(f => f.Id)).Distinct().Order());
    }

    // ---- When the oracles about layout and words apply ----

    [Fact]
    public void Layout_IsCheckedOnlyAfterTheViewerArrangedIt()
    {
        var zoomed = After(UserAction.Open, UserAction.LoadMachine(Cart), UserAction.Other);
        Assert.False(zoomed.IsFitted || zoomed.IsArranged);
        var fitted = After(UserAction.Open, UserAction.LoadMachine(Cart), UserAction.Fit);
        Assert.True(fitted.IsFitted && !fitted.IsArranged);
        // Only the look changes, so states that the user moved stay where they are.
        Assert.True(Emphasized.IsFitted && !Emphasized.IsArranged);
        var hidden = After(UserAction.Open, UserAction.LoadMachine(Cart), UserAction.LoadFilter(Fish), UserAction.SetMode(ViewMode.Hide));
        Assert.True(hidden.IsFitted && hidden.IsArranged);
        var sameView = After(UserAction.Open, UserAction.LoadMachine(Cart), UserAction.ShowMachine);
        Assert.False(sameView.IsFitted || sameView.IsArranged);
        Assert.False(Refused.IsFitted || Refused.IsArranged);
    }

    [Fact]
    public void WordsOfTheLoadedFile_AreAllowed()
    {
        var machine = MachineFile.FromFile(_files.Write("words.json", """{ "states": { "undefined": {} }, "startingStateId": "undefined" }"""));
        AssertNone(After(UserAction.Open, UserAction.LoadMachine(machine)));

        var refused = After(UserAction.Open, UserAction.LoadBuildFile(_files.BuildWithFault(BuildFault.UndefinedVariableInCondition)));
        AssertNone(WithPage(refused, p => p with { Text = p.Message! }));
    }

    [Fact]
    public void OracleThatThrows_IsAFailFinding()
    {
        var oracle = new StepOracle("X-01", FindingLevel.Investigate, "Always throws.", _ => true,
            _ => throw new InvalidOperationException("Broken"));

        var (found, violation) = Assert.Single(OracleRunner.Check([oracle], Emphasized));

        Assert.Equal(("X-01", FindingLevel.Fail), (found.Id, found.Level));
        Assert.Contains("Broken", violation.Actual, StringComparison.Ordinal);
    }

    // ---- The comparisons that the oracles at the end use ----

    [Fact]
    public void Machines_DifferInEveryPart()
    {
        var machine = Cart.Content!;
        Assert.Empty(Compare.Machines(machine, Cart.Content));
        Assert.Empty(Compare.Machines(machine, machine with { States = machine.States.Reverse().ToList() }));
        Assert.Empty(Compare.Machines(null, null));

        Assert.NotEmpty(Compare.Machines(machine, null));
        Assert.NotEmpty(Compare.Machines(machine, machine with { StartingStateId = "S1" }));
        Assert.NotEmpty(Compare.Machines(machine, machine with { States = machine.States.Skip(1).ToList() }));
        Assert.NotEmpty(Compare.Machines(machine, machine with { Transitions = [.. machine.Transitions, machine.Transitions[0]] }));
        Assert.NotEmpty(Compare.Machines(machine, WithoutVariables(machine)));
        Assert.NotEmpty(Compare.Machines(WithoutVariables(machine), machine));
        // The text "3" is not the number 3.
        Assert.NotEmpty(Compare.Machines(WithVariable(3.0), WithVariable("3")));
        Assert.NotEmpty(Compare.Machines(machine, machine with
        {
            States = machine.States.Select(s => s with { Attributes = new Dictionary<string, object?> { ["item"] = "fish" } }).ToList(),
        }));

        static MachineContent WithVariable(object value) =>
            new("S0", [new StateContent("S0", new Dictionary<string, object?> { ["a"] = value }, new Dictionary<string, object?>())], []);
    }

    [Fact]
    public void Drawings_DifferInLook_AndInPlaceOnlyWhenAsked()
    {
        var page = Emphasized.Page;
        var selected = WithNode(page.Drawn, "S5", n => n with { IsSelected = true });
        Assert.Empty(Compare.Drawings(page.Drawn, selected, withSelection: false));
        Assert.NotEmpty(Compare.Drawings(page.Drawn, selected, withSelection: true));
        Assert.NotEmpty(Compare.Drawings(page.Drawn, WithNode(page.Drawn, "S5", n => n with { HasRedBorder = false }), withSelection: false));

        // The same drawing at another zoom level, in an area that a message has moved down.
        var zoomed = page with
        {
            GraphArea = page.GraphArea with { Y = 40 },
            Drawn = page.Drawn with
            {
                View = new DrawnView(2, 10, 20, true),
                Nodes = page.Drawn.Nodes.Select(n => n with { X = n.X * 2 + 10, Y = n.Y * 2 + 20 + 40 }).ToList(),
            },
        };
        Assert.Empty(EndOracles.FindMoved(page, zoomed));
        var moved = page with { Drawn = WithNode(page.Drawn, "S5", n => n with { X = n.X + 3 }) };
        Assert.Single(EndOracles.FindMoved(page, moved));
    }
}
