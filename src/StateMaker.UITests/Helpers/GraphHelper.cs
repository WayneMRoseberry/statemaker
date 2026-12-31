using StateMaker.UITests.Infrastructure;
using StateMaker.UITests.PageObjects;

namespace StateMaker.UITests.Helpers;

/// <summary>What a user does with the drawing: looking at states, zooming and moving around.</summary>
public sealed class GraphHelper
{
    // Keeps a click or drag on an empty area clear of the outline of a state.
    private const double EmptyAreaMargin = 8;
    private const double WheelTurn = 200;

    private readonly GraphArea _graph;
    private readonly DetailPanel _panel;
    private readonly StepLog _log;
    private readonly UserSteps _steps;

    public GraphHelper(GraphArea graph, DetailPanel panel, StepLog log, UserSteps steps)
    {
        _graph = graph;
        _panel = panel;
        _log = log;
        _steps = steps;
    }

    /// <summary>
    /// Clicks a state at its place on the page. If it is off the screen, or something covers it,
    /// uses Fit first. Returns false, without clicking, if it cannot be clicked after that either.
    /// </summary>
    public Task<bool> ClickStateAsync(string stateId) =>
        ClickNodeAsync($"Click the state {stateId}", drawn => drawn.FindState(stateId));

    /// <summary>Clicks the first rule with this name, in the same way as <see cref="ClickStateAsync"/>.</summary>
    public Task<bool> ClickRuleAsync(string ruleName) =>
        ClickNodeAsync($"Click the rule {ruleName}",
            drawn => drawn.Nodes.FirstOrDefault(n => n.IsRule && n.Label.Split('\n')[0] == ruleName));

    private async Task<bool> ClickNodeAsync(string purpose, Func<DrawnGraph, DrawnNode?> find)
    {
        var clicked = false;
        await _steps.DoAsync(purpose, UserAction.Other, async () =>
        {
            var node = await FindClickableAsync(find);
            if (node is null)
            {
                await _log.DetailAsync("It cannot be clicked where it is now");
                await FitCoreAsync();
                node = await FindClickableAsync(find);
            }
            if (node is null)
            {
                await _log.DetailAsync("It cannot be clicked after Fit either");
                return;
            }
            await _graph.ClickAtAsync(node.X, node.Y);
            await _graph.WaitUntilIdleAsync();
            clicked = true;
        });
        return clicked;
    }

    /// <summary>Clicks where nothing is drawn. Returns false if there is no such place.</summary>
    public async Task<bool> ClickEmptyAreaAsync()
    {
        var clicked = false;
        await _steps.DoAsync("Click an empty area", UserAction.Other, async () =>
        {
            if (await FindEmptyPointAsync() is not var (x, y))
            {
                await _log.DetailAsync("There is no empty area");
                return;
            }
            await _graph.ClickAtAsync(x, y);
            await _graph.WaitUntilIdleAsync();
            clicked = true;
        });
        return clicked;
    }

    public Task CloseDetailsAsync() =>
        _steps.DoAsync("Close the details", UserAction.Other, async () =>
        {
            await _panel.ClickCloseAsync();
            await _graph.WaitUntilIdleAsync();
        });

    public Task ZoomInAsync() => DoAsync("Zoom in", _graph.ClickZoomInAsync);

    public Task ZoomOutAsync() => DoAsync("Zoom out", _graph.ClickZoomOutAsync);

    public Task FitAsync() => _steps.DoAsync("Show the whole graph", UserAction.Fit, FitCoreAsync);

    public Task ZoomInWithWheelAsync() => ZoomWithWheelAsync("Zoom in with the mouse wheel", -WheelTurn);

    public Task ZoomOutWithWheelAsync() => ZoomWithWheelAsync("Zoom out with the mouse wheel", WheelTurn);

    /// <summary>Moves the whole drawing. Returns false if there is no empty area to drag.</summary>
    public async Task<bool> PanAsync(double right, double down)
    {
        var moved = false;
        await _steps.DoAsync("Move the drawing", UserAction.Other, async () =>
        {
            if (await FindEmptyPointAsync() is not var (x, y))
            {
                await _log.DetailAsync("There is no empty area");
                return;
            }
            await _graph.DragAsync(x, y, x + right, y + down);
            await _graph.WaitUntilIdleAsync();
            moved = true;
        });
        return moved;
    }

    private async Task ZoomWithWheelAsync(string purpose, double amount)
    {
        await DoAsync(purpose, async () =>
        {
            var area = await _graph.GetBoundsAsync();
            await _graph.TurnWheelAsync(area.X + area.Width / 2, area.Y + area.Height / 2, amount);
        });
    }

    private Task DoAsync(string purpose, Func<Task> action) =>
        _steps.DoAsync(purpose, UserAction.Other, async () =>
        {
            await action();
            await _graph.WaitUntilIdleAsync();
        });

    private async Task FitCoreAsync()
    {
        await _graph.ClickFitAsync();
        await _graph.WaitUntilIdleAsync();
    }

    // Returns null when a click at the node's center would not reach it.
    private async Task<DrawnNode?> FindClickableAsync(Func<DrawnGraph, DrawnNode?> find)
    {
        var drawn = await _graph.ReadAsync();
        var node = find(drawn);
        if (node is null || drawn.Nodes.Any(n => n != node && n.Contains(node.X, node.Y)))
            return null;
        return await _graph.CanReachAsync(node.X, node.Y) ? node : null;
    }

    private async Task<(double X, double Y)?> FindEmptyPointAsync()
    {
        const int Steps = 20;
        var drawn = await _graph.ReadAsync();
        var area = await _graph.GetBoundsAsync();
        // Starts in the middle row, where nothing of the page lies over the drawing.
        foreach (var row in Enumerable.Range(1, Steps - 1).OrderBy(i => Math.Abs(i - Steps / 2)))
        {
            for (var column = 1; column < Steps; column++)
            {
                var x = area.X + area.Width * column / Steps;
                var y = area.Y + area.Height * row / Steps;
                if (!drawn.Nodes.Any(n => n.Contains(x, y, EmptyAreaMargin)) && await _graph.CanReachAsync(x, y))
                    return (x, y);
            }
        }
        return null;
    }
}
