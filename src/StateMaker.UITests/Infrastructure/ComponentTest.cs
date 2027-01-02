using System.Text.Json;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;

namespace StateMaker.UITests.Infrastructure;

/// <summary>
/// Base class for tests of a page component from <c>wwwroot/js/editors</c>. The component runs in
/// an empty page with only its scripts and <c>viewer.css</c>. There is no viewer: the test gives
/// the component functions that stand in for the server.
/// </summary>
public abstract class ComponentTest : PageTest
{
    private static readonly string WebRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot");

    private readonly List<string> _pageErrors = [];

    /// <summary>The scripts of the component and of those it uses, without folder and extension.</summary>
    protected abstract IReadOnlyList<string> Scripts { get; }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        Page.PageError += (_, error) => _pageErrors.Add(error);
        await Page.SetContentAsync("<!DOCTYPE html><html lang=\"en\"><head><title>Component</title></head><body></body></html>");
        await Page.AddStyleTagAsync(new() { Path = Path.Combine(WebRoot, "css", "viewer.css") });
        foreach (var script in Scripts)
            await Page.AddScriptTagAsync(new() { Path = Path.Combine(WebRoot, "js", "editors", script + ".js") });
        await Page.EvaluateAsync("() => { window.editors = window.StateMakerEditors; window.calls = []; window.changes = 0; }");
    }

    public override async Task DisposeAsync()
    {
        await base.DisposeAsync();
        Assert.Empty(_pageErrors);
    }

    /// <summary>
    /// Shows the component that a JavaScript expression returns. The expression can use
    /// <c>editors</c>, and <c>changed</c> as a function that counts calls.
    /// </summary>
    protected Task MountAsync(string expression) => Page.EvaluateAsync(
        "(code) => { const changed = () => { window.changes++; };"
        + " window.component = new Function('editors', 'changed', `return (${code});`)(window.editors, changed);"
        + " document.body.replaceChildren(window.component.element); }", expression);

    /// <summary>Checks what the component returns as its value.</summary>
    protected async Task AssertReadsAsync(string expectedJson)
    {
        var actual = await Page.EvaluateAsync<string>("() => JSON.stringify(window.component.read())");
        Assert.Equal(Normalize(expectedJson), Normalize(actual));
    }

    protected Task ShowErrorsAsync(string errors) =>
        Page.EvaluateAsync($"() => window.component.showErrors({errors})");

    protected ILocator Label(string text) => Page.GetByLabel(text, new() { Exact = true });

    protected ILocator Button(string text) => Page.GetByRole(AriaRole.Button, new() { Name = text, Exact = true });

    /// <summary>Checks that every input on the page has a name for people who cannot see it.</summary>
    protected async Task AssertEveryInputHasALabelAsync()
    {
        var unnamed = await Page.EvaluateAsync<string[]>(
            "() => [...document.querySelectorAll('input, select, textarea')]"
            + ".filter((e) => !e.getAttribute('aria-label') && ![...e.labels].some((l) => l.textContent.trim()))"
            + ".map((e) => e.outerHTML)");
        Assert.Empty(unnamed);
        Assert.Equal(0, await Page.Locator("button").Filter(new() { HasNotTextRegex = new("\\S") }).Locator("visible=true").CountAsync());
    }

    private static string Normalize(string json)
    {
        using var document = JsonDocument.Parse(json);
        return JsonSerializer.Serialize(document.RootElement);
    }
}
