using System.Text.Json;
using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;
using StateMaker.Viewer;

namespace StateMaker.UITests.PageObjects;

/// <summary>The page did not finish what it was doing in time.</summary>
public sealed class PageNotIdleException : TimeoutException
{
    public PageNotIdleException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

/// <summary>
/// The drawing in the middle of the page. It has no elements for its states and arrows, so it
/// is read through the viewer's test hook and used with the mouse at positions on the page.
/// </summary>
public sealed class GraphArea
{
    private const float IdleTimeoutMs = 30_000;

    private readonly IPage _page;
    private readonly StepLog _log;

    public GraphArea(IPage page, StepLog log)
    {
        _page = page;
        _log = log;
    }

    public ILocator ZoomInButton => ById(UiElementIds.ZoomIn);
    public ILocator ZoomOutButton => ById(UiElementIds.ZoomOut);
    public ILocator FitButton => ById(UiElementIds.ZoomFit);

    /// <summary>Says that the graph is too large to open as a whole.</summary>
    public ILocator SizeNote => ById(UiElementIds.GraphSizeNote);

    /// <summary>Returns what is drawn now. Wait until the page is idle first.</summary>
    public async Task<DrawnGraph> ReadAsync()
    {
        var json = await _page.EvaluateAsync<string>("() => JSON.stringify(window.stateMakerViewer.getDrawnGraph())");
        return JsonSerializer.Deserialize<DrawnGraph>(json, JsonSerializerOptions.Web)!;
    }

    /// <summary>
    /// Waits until no request is running and everything is drawn. Throws
    /// <see cref="PageNotIdleException"/> if that takes more than 30 seconds.
    /// </summary>
    public async Task WaitUntilIdleAsync()
    {
        try
        {
            await _page.WaitForFunctionAsync("() => window.stateMakerViewer?.getDrawnGraph().view.isIdle === true",
                null, new() { Timeout = IdleTimeoutMs, PollingInterval = 50 });
        }
        catch (TimeoutException ex)
        {
            var hasHook = await _page.EvaluateAsync<bool>("() => Boolean(window.stateMakerViewer)");
            if (hasHook)
                throw new PageNotIdleException($"The page was still busy after {IdleTimeoutMs / 1000} seconds.", ex);
            throw new InvalidOperationException("The page does not have the test hook window.stateMakerViewer.", ex);
        }
    }

    /// <summary>The part of the page that the drawing covers.</summary>
    public async Task<LocatorBoundingBoxResult> GetBoundsAsync() =>
        await ById(UiElementIds.GraphCanvas).BoundingBoxAsync()
            ?? throw new InvalidOperationException("The graph area is not on the page.");

    /// <summary>Takes a picture of a part of the page, as a JPG, to check what can really be seen.</summary>
    public Task<byte[]> TakePictureAsync(PageArea part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return _page.ScreenshotAsync(new()
        {
            Type = ScreenshotType.Jpeg,
            Quality = 100,
            Clip = new() { X = (float)part.X, Y = (float)part.Y, Width = (float)part.Width, Height = (float)part.Height },
        });
    }

    /// <summary>
    /// Whether a click at this point reaches the drawing. It does not when the point is off the
    /// screen, or under a button, a message or a dialog.
    /// </summary>
    public Task<bool> CanReachAsync(double x, double y) =>
        ById(UiElementIds.GraphCanvas).EvaluateAsync<bool>(
            "(area, [x, y]) => area.contains(document.elementFromPoint(x, y))", new[] { x, y });

    public async Task ClickAtAsync(double x, double y)
    {
        await _log.DetailAsync($"Click at {x:0}, {y:0}");
        await _page.Mouse.ClickAsync((float)x, (float)y);
    }

    /// <summary>Turns the mouse wheel at a point. A negative amount zooms in.</summary>
    public async Task TurnWheelAsync(double x, double y, double amount)
    {
        await _log.DetailAsync($"Turn the mouse wheel by {amount:0} at {x:0}, {y:0}");
        await _page.Mouse.MoveAsync((float)x, (float)y);
        // Playwright does not wait until the page has got the event, and before that the page
        // still looks idle.
        await using var received = await _page.EvaluateHandleAsync("""
            () => {
              const box = {};
              box.received = new Promise((resolve) =>
                window.addEventListener('wheel', () => resolve(), { once: true, capture: true }));
              return box;
            }
            """);
        await _page.Mouse.WheelAsync(0, (float)amount);
        await received.EvaluateAsync("(box) => box.received");
    }

    /// <summary>Drags with the left button. Moves the whole drawing, or a state if it starts on one.</summary>
    public async Task DragAsync(double fromX, double fromY, double toX, double toY)
    {
        await _log.DetailAsync($"Drag from {fromX:0}, {fromY:0} to {toX:0}, {toY:0}");
        await _page.Mouse.MoveAsync((float)fromX, (float)fromY);
        await _page.Mouse.DownAsync();
        await _page.Mouse.MoveAsync((float)toX, (float)toY, new() { Steps = 5 });
        await _page.Mouse.UpAsync();
    }

    public Task ClickZoomInAsync() => ClickAsync(ZoomInButton, "+");

    public Task ClickZoomOutAsync() => ClickAsync(ZoomOutButton, "\u2212");

    public Task ClickFitAsync() => ClickAsync(FitButton, "Fit");

    private async Task ClickAsync(ILocator button, string name)
    {
        await _log.DetailAsync($"Click {name}");
        await button.ClickAsync();
    }

    private ILocator ById(string id) => _page.Locator($"#{id}");
}
