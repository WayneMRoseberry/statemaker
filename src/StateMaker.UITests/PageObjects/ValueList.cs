using Microsoft.Playwright;

namespace StateMaker.UITests.PageObjects;

/// <summary>A name and its value, exactly as the page shows them.</summary>
public sealed record ShownValue(string Name, string Text);

/// <summary>Reads the lists of names and values in the side panels.</summary>
internal static class ValueList
{
    /// <summary>Returns the visible names and values in order; none when the list is hidden.</summary>
    public static async Task<IReadOnlyList<ShownValue>> ReadAsync(ILocator list)
    {
        var names = await list.GetByRole(AriaRole.Term).AllTextContentsAsync();
        var values = await list.GetByRole(AriaRole.Definition).AllTextContentsAsync();
        if (names.Count != values.Count)
            throw new InvalidOperationException($"The list has {names.Count} names but {values.Count} values.");
        return names.Zip(values, (name, value) => new ShownValue(name, value)).ToList();
    }
}
