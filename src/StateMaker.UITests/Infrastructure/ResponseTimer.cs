using Microsoft.Playwright;

namespace StateMaker.UITests.Infrastructure;

/// <summary>
/// Measures in the page how long the viewer takes to respond: from what the user does, or from
/// the start of loading the page, until the page is idle. The time of a whole step in a test is
/// no use for this, because most of it is Playwright moving the mouse and recording the trace.
/// </summary>
public sealed class ResponseTimer
{
    private const string Script = """
        (() => {
          const timer = { longest: 0, pending: 0 };
          window.uiTestTimer = timer;
          const measureFrom = (start) => {
            timer.pending++;
            const check = () => {
              if (window.stateMakerViewer?.getDrawnGraph().view.isIdle) {
                timer.longest = Math.max(timer.longest, performance.now() - start);
                timer.pending--;
              } else {
                setTimeout(check, 10);
              }
            };
            // Later, so that the page has handled the event first.
            setTimeout(check, 0);
          };
          measureFrom(0);
          for (const type of ['click', 'change', 'pointerup', 'wheel']) {
            window.addEventListener(type, () => measureFrom(performance.now()), { capture: true, passive: true });
          }
        })();
        """;

    private readonly IPage _page;

    private ResponseTimer(IPage page) => _page = page;

    /// <summary>Call this before the page opens anything.</summary>
    public static async Task<ResponseTimer> InstallAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        await page.AddInitScriptAsync(Script);
        return new ResponseTimer(page);
    }

    /// <summary>
    /// Returns the longest response since the last call, or since the page was loaded. Wait until
    /// the page is idle first.
    /// </summary>
    public async Task<TimeSpan> TakeLongestAsync() =>
        TimeSpan.FromMilliseconds(await _page.EvaluateAsync<double>("""
            async () => {
              const timer = window.uiTestTimer;
              while (timer.pending > 0) {
                await new Promise((resolve) => setTimeout(resolve, 5));
              }
              const longest = timer.longest;
              timer.longest = 0;
              return longest;
            }
            """));
}
