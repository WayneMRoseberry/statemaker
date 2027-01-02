using StateMaker.UITests.Helpers;
using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;
using StateMaker.Viewer;
using Xunit.Abstractions;

namespace StateMaker.UITests.Tests;

/// <summary>What a user sees of a machine: where it opens, whether its labels can be read, and whether it is sharp.</summary>
public class DrawingTests : ViewerUITest
{
    private DetailPanel? _panel;

    public DrawingTests(ITestOutputHelper output) : base(output)
    {
    }

    private DetailPanel Panel => _panel ?? throw NotStarted();

    protected override void OnViewerStarted() => _panel = new DetailPanel(Page, Log);

    [Fact]
    public Task WideGraph_OpensWithoutEmptySpaceBesideIt() =>
        RunAsync("A user who loads a graph that is too wide for the screen sees as much of it as possible", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadMachineAsync(MachineFile.FromSampleData("machine_cart_3options_select_buy_2loopback.json"));

            await Log.StepAsync("Check that the graph starts at the left and is in the middle from top to bottom", async () =>
            {
                await Expect(GraphArea.SizeNote).ToBeVisibleAsync();
                var area = await GraphArea.GetBoundsAsync();
                var drawn = await GraphArea.ReadAsync();
                Assert.Equal(0.25, drawn.View.Zoom, tolerance: 0.001);
                Assert.True(drawn.Nodes.Max(n => n.X) > area.X + area.Width, "The graph is no longer too wide for this test.");
                // Lines go further out than the states, on one side more than on the other.
                Assert.InRange(drawn.Nodes.Min(n => n.X - n.Width / 2) - area.X, 0, 100);
                var above = drawn.Nodes.Min(n => n.Y - n.Height / 2) - area.Y;
                var below = area.Y + area.Height - drawn.Nodes.Max(n => n.Y + n.Height / 2);
                Assert.Equal(above, below, tolerance: 40);
            });
        });

    [Fact]
    public Task CrossingTransitions_HaveLabelsThatCanBeRead() =>
        RunAsync("A user can read every label where transitions cross", async () =>
        {
            using var files = new TestFiles();
            await Viewer.OpenAsync();
            await Viewer.LoadBuildFileAsync(files.BuildWithCrossingTransitions());
            await Viewer.BuildAsync();
            await CheckLabelsAsync(expectedCount: 8);
        });

    [Theory]
    [InlineData("machine_2branch_merge_10deep.json")]
    [InlineData("machine_doubleloopchain_4chain_20states.json")]
    [InlineData("machine_loopback1_multiple5.json")]
    [InlineData("machine_5actions_5deep.json")]
    public Task SampleMachine_HasLabelsThatCanBeRead(string fileName) =>
        RunAsync("A user can read every label of a sample machine", async () =>
        {
            var machine = MachineFile.FromSampleData(fileName);
            await Viewer.OpenAsync();
            await Viewer.LoadMachineAsync(machine);
            await CheckLabelsAsync(machine.TransitionCount);
        });

    private Task CheckLabelsAsync(int expectedCount) =>
        Log.StepAsync("Check that no label covers another one or a state", async () =>
        {
            var drawn = await GraphArea.ReadAsync();
            var labels = drawn.Labels.Join(drawn.Edges, label => label.EdgeId, edge => edge.Id,
                (label, edge) => (Name: $"{edge.Label} ({edge.Source} to {edge.Target})", label.Box)).ToList();
            Assert.Equal(expectedCount, labels.Count);
            var states = drawn.Nodes.Select(n => (Name: n.Id, Box: new DrawnBox(n.X, n.Y, n.Width, n.Height)));
            var tolerance = drawn.View.Zoom;
            Assert.Empty(labels.SelectMany((label, i) => labels.Skip(i + 1).Concat(states)
                .Where(other => label.Box.Overlaps(other.Box, tolerance))
                .Select(other => $"{label.Name} and {other.Name}")));
        });

    // The states are first drawn small, in a low window. Then the page gets Fit and a click in the
    // same moment, as it does when the computer is busy. The fault depends on when the browser
    // draws, and appeared in about half of the rounds.
    [Fact]
    public Task StatesAfterFitAndAClick_AreSharp() =>
        RunAsync("A user sees sharp states after clicking one while the page is still drawing", async () =>
        {
            await Viewer.OpenAsync();
            await Viewer.LoadMachineAsync(MachineFile.FromSampleData("machine_5actions_5deep.json"));
            for (var round = 1; round <= 8; round++)
            {
                await Page.SetViewportSizeAsync(700, 260);
                await Viewer.RefreshAsync();
                await Page.SetViewportSizeAsync(1280, 950);
                // The page handles a new window size a moment later, and is idle until then.
                await Page.WaitForTimeoutAsync(400);
                await GraphArea.WaitUntilIdleAsync();
                var first = (await GraphArea.ReadAsync()).FindState("S3")!;
                await GraphArea.ClickAtAsync(first.X, first.Y);
                await Expect(Panel.Title).ToHaveTextAsync("State S3");
                await FitAndClickAtOnceAsync("S0");
                await Expect(Panel.Title).ToHaveTextAsync("State S0");

                await Log.StepAsync($"Check the borders, round {round}", async () =>
                {
                    // Long enough for everything that the page still draws by itself.
                    await Page.WaitForTimeoutAsync(1000);
                    await CheckBordersAsync();
                });
            }
        });

    private Task FitAndClickAtOnceAsync(string stateId) =>
        Log.StepAsync($"Click Fit and the state {stateId} at once", () => Page.EvaluateAsync("""
            ([fitId, canvasId, stateId]) => {
              document.getElementById(fitId).click();
              const { x, y } = window.stateMakerViewer.getDrawnGraph().nodes.find((n) => n.id === stateId);
              const target = document.querySelector(`#${canvasId} canvas`);
              for (const type of ['mousedown', 'mouseup']) {
                target.dispatchEvent(new MouseEvent(type, { bubbles: true, cancelable: true, view: window, clientX: x, clientY: y }));
              }
            }
            """, new[] { UiElementIds.ZoomFit, UiElementIds.GraphCanvas, stateId }));

    // A sharp border has a brightness of about 40 at its darkest place, and a blurry one over 160.
    private async Task CheckBordersAsync()
    {
        var images = new ImageReader(Context);
        foreach (var state in (await GraphArea.ReadAsync()).Nodes.Where(n => !n.IsSelected))
        {
            var left = state.X - state.Width / 2;
            var darkest = await images.ReadDarkestAsync(await GraphArea.TakePictureAsync(new PageArea(left - 5, state.Y - 1, 14, 2)));
            Assert.True(darkest < 110, $"The border of {state.Id} is blurry. Its darkest pixel is {darkest}.");
        }
    }
}
