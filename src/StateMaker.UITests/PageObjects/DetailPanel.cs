using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;
using StateMaker.Viewer;

namespace StateMaker.UITests.PageObjects;

/// <summary>The panel with the variables and attributes of the selected state.</summary>
public sealed class DetailPanel
{
    private readonly IPage _page;
    private readonly StepLog _log;

    public DetailPanel(IPage page, StepLog log)
    {
        _page = page;
        _log = log;
    }

    public ILocator Panel => ById(UiElementIds.DetailPanel);
    public ILocator Title => ById(UiElementIds.DetailTitle);
    public ILocator CloseButton => ById(UiElementIds.DetailClose);
    public ILocator NoVariablesText => ById(UiElementIds.DetailNoVariables);
    public ILocator AttributesSection => ById(UiElementIds.DetailAttributesSection);

    public Task<IReadOnlyList<ShownValue>> ReadVariablesAsync() =>
        ValueList.ReadAsync(ById(UiElementIds.DetailVariables));

    public Task<IReadOnlyList<ShownValue>> ReadAttributesAsync() =>
        ValueList.ReadAsync(ById(UiElementIds.DetailAttributes));

    public async Task ClickCloseAsync()
    {
        await _log.DetailAsync("Click \u00d7 in the detail panel");
        await CloseButton.ClickAsync();
    }

    private ILocator ById(string id) => _page.Locator($"#{id}");
}
