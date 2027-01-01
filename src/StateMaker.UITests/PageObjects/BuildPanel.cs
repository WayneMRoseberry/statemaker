using Microsoft.Playwright;
using StateMaker.Viewer;

namespace StateMaker.UITests.PageObjects;

/// <summary>The panel with the initial state and configuration of the build file.</summary>
public sealed class BuildPanel
{
    private readonly IPage _page;

    public BuildPanel(IPage page) => _page = page;

    public ILocator Panel => ById(UiElementIds.BuildPanel);
    public ILocator NoInitialStateText => ById(UiElementIds.BuildNoInitialState);

    public Task<IReadOnlyList<ShownValue>> ReadInitialStateAsync() =>
        ValueList.ReadAsync(ById(UiElementIds.BuildInitialState));

    /// <summary>Returns the settings with their marks, such as "50 (default)".</summary>
    public Task<IReadOnlyList<ShownValue>> ReadConfigurationAsync() =>
        ValueList.ReadAsync(ById(UiElementIds.BuildConfig));

    private ILocator ById(string id) => _page.Locator($"#{id}");
}
