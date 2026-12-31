using System.Reflection;
using System.Text.RegularExpressions;
using StateMaker.Viewer;

namespace StateMaker.Tests;

/// <summary>
/// Keeps <see cref="UiElementIds"/> and the page in step. Without this, a renamed ID would only
/// show up as a UI test timing out while it looks for an element that no longer exists.
/// </summary>
public class UiElementIdsTests
{
    [Fact]
    public void Constants_AreExactlyTheIdsInThePage()
    {
        var html = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "wwwroot", "index.html"));
        var pageIds = Regex.Matches(html, "\\sid=\"([^\"]+)\"").Select(m => m.Groups[1].Value);

        var constants = typeof(UiElementIds)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(f => (string)f.GetRawConstantValue()!);

        Assert.Equal(pageIds.Order(StringComparer.Ordinal), constants.Order(StringComparer.Ordinal));
    }
}
