using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;
using StateMaker.Viewer;

namespace StateMaker.UITests.PageObjects;

/// <summary>The parts of the Filter screen that edit a filter, and the dialogs they open.</summary>
public sealed class FilterEditor
{
    private readonly IPage _page;
    private readonly StepLog _log;

    public FilterEditor(IPage page, StepLog log)
    {
        _page = page;
        _log = log;
    }

    public ILocator NewFilterButton => ById(UiElementIds.FilterNew);
    public ILocator ChooseFileButton => ById(UiElementIds.FilterChoose);
    public ILocator KeepFilterOption => ById(UiElementIds.FilterKeep);

    /// <summary>The dialog of one rule.</summary>
    public ILocator RuleDialog => _page.GetByRole(AriaRole.Dialog, new() { NameRegex = new("filter rule$") });

    public Task NewFilterAsync() => ClickAsync(NewFilterButton, "New filter");

    public Task AddRuleAsync() => ClickAsync(ById(UiElementIds.FilterAddRule), "Add rule");

    /// <summary>Clicks Edit, Duplicate or Delete of a rule. The first rule is number 1.</summary>
    public Task ClickRuleButtonAsync(string action, int rule) => ClickAsync(RuleButton($"{action} rule {rule}"), $"{action} rule {rule}");

    /// <summary>Moves a rule "up" or "down".</summary>
    public Task MoveRuleAsync(int rule, string direction) =>
        ClickAsync(RuleButton($"Move rule {rule} {direction}"), $"Move rule {rule} {direction}");

    /// <summary>Adds the first condition of a rule, for a value that equals.</summary>
    public async Task AddConditionAsync(string variable, string value)
    {
        await ClickInEditorAsync("Add condition");
        await Input("Condition 1", "Variable").SelectOptionAsync(variable);
        await SetValueAsync(value);
    }

    /// <summary>Changes the value of the first condition.</summary>
    public Task SetValueAsync(string value) => Input("Condition 1", "Value").FillAsync(value);

    /// <summary>Adds the first attribute, with a text.</summary>
    public async Task AddAttributeAsync(string name, string text)
    {
        await ClickInEditorAsync("Add attribute");
        await Input("Attribute 1", "Name").FillAsync(name);
        await Input("Attribute 1", "Value").FillAsync(text);
    }

    public async Task OkAsync()
    {
        await ClickInEditorAsync("OK");
        await RuleDialog.WaitForAsync(new() { State = WaitForSelectorState.Detached });
    }

    public Task ClickInEditorAsync(string button) =>
        ClickAsync(RuleDialog.GetByRole(AriaRole.Button, new() { Name = button, Exact = true }), button);

    /// <summary>Answers the question whether to discard the edits.</summary>
    public async Task AnswerDiscardAsync(string answer)
    {
        var question = _page.GetByRole(AriaRole.Dialog, new() { Name = "Discard changes" });
        await ClickAsync(question.GetByRole(AriaRole.Button, new() { Name = answer, Exact = true }), answer);
        await question.WaitForAsync(new() { State = WaitForSelectorState.Detached });
    }

    private ILocator RuleButton(string name) =>
        ById(UiElementIds.FilterRules).GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private ILocator Input(string group, string label) =>
        RuleDialog.GetByRole(AriaRole.Group, new() { Name = group, Exact = true }).GetByLabel(label, new() { Exact = true });

    private async Task ClickAsync(ILocator button, string name)
    {
        await _log.DetailAsync($"Click {name}");
        await button.ClickAsync();
    }

    private ILocator ById(string id) => _page.Locator($"#{id}");
}
