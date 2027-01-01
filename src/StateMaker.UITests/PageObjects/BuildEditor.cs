using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;
using StateMaker.Viewer;

namespace StateMaker.UITests.PageObjects;

/// <summary>
/// Everything that edits a build file: the buttons of the build panel, and the dialogs they
/// open. The dialogs have no IDs, so their inputs are found by label, as a user finds them.
/// </summary>
public sealed class BuildEditor
{
    private readonly IPage _page;
    private readonly StepLog _log;

    public BuildEditor(IPage page, StepLog log)
    {
        _page = page;
        _log = log;
    }

    public ILocator NewBuildButton => ById(UiElementIds.MenuNewBuild);
    public ILocator OutOfDateMark => ById(UiElementIds.OutOfDateMark);
    public ILocator InitialState => ById(UiElementIds.BuildInitialState);
    public ILocator RuleNames => ById(UiElementIds.BuildRules).Locator(".rule-name");

    /// <summary>The dialog that is open.</summary>
    public ILocator Dialog => _page.GetByRole(AriaRole.Dialog);

    public Task NewBuildAsync() => ClickAsync(NewBuildButton, "New Build");

    public Task AddRuleAsync() => ClickAsync(ById(UiElementIds.BuildAddRule), "Add rule");

    /// <summary>Clicks Edit, Duplicate or Delete of a rule.</summary>
    public Task ClickRuleButtonAsync(string action, string rule) => ClickAsync(
        ById(UiElementIds.BuildRules).GetByRole(AriaRole.Button, new() { Name = $"{action} '{rule}'", Exact = true }), $"{action} '{rule}'");

    /// <summary>Moves a rule "up" or "down".</summary>
    public Task MoveRuleAsync(string rule, string direction) => ClickAsync(
        ById(UiElementIds.BuildRules).GetByRole(AriaRole.Button, new() { Name = $"Move '{rule}' {direction}", Exact = true }),
        $"Move '{rule}' {direction}");

    /// <summary>Adds a variable to the initial state, and closes the dialog.</summary>
    public async Task AddVariableAsync(string name, string type, string value)
    {
        await ClickAsync(ById(UiElementIds.BuildEditInitialState), "Edit initial state");
        await ClickInDialogAsync("Add variable…");
        await FillVariableAsync(name, type, value);
        await Dialog.GetByRole(AriaRole.Listitem).Filter(new() { HasText = name }).WaitForAsync();
        await ClickInDialogAsync("Close");
    }

    /// <summary>Opens the form of a variable of the initial state.</summary>
    public async Task StartChangingVariableAsync(string name)
    {
        await ClickAsync(ById(UiElementIds.BuildEditInitialState), "Edit initial state");
        await ClickInDialogAsync($"Change '{name}'");
    }

    /// <summary>Chooses true or false in the form that is open.</summary>
    public Task ChooseValueAsync(string value) => Dialog.GetByLabel("Value").SelectOptionAsync(value);

    /// <summary>Renames a variable of the initial state, and closes the dialog.</summary>
    public async Task RenameVariableAsync(string name, string newName)
    {
        await StartChangingVariableAsync(name);
        await Input("Change variable", "Name").FillAsync(newName);
        await ClickInDialogAsync("Close");
        await Dialog.WaitForAsync(new() { State = WaitForSelectorState.Detached });
    }

    /// <summary>Opens the initial state and deletes a variable. Does not wait for the result,
    /// because it can be refused.</summary>
    public async Task DeleteVariableAsync(string name)
    {
        await ClickAsync(ById(UiElementIds.BuildEditInitialState), "Edit initial state");
        await ClickInDialogAsync($"Delete '{name}'");
    }

    public async Task SetLimitsAsync(string maxStates, string maxDepth)
    {
        await ClickAsync(ById(UiElementIds.BuildEditConfig), "Edit configuration");
        await Dialog.GetByLabel("Maximum number of states").FillAsync(maxStates);
        await Dialog.GetByLabel("Maximum depth").FillAsync(maxDepth);
        await OkAsync();
    }

    public Task NameAsync(string name) => Dialog.GetByLabel("Name", new() { Exact = true }).FillAsync(name);

    /// <summary>Adds the first condition.</summary>
    public async Task AddConditionAsync(string variable, string comparison, string value)
    {
        await ClickInDialogAsync("Add condition");
        await Input("Condition 1", "Variable").SelectOptionAsync(variable);
        await Input("Condition 1", "Comparison").SelectOptionAsync(comparison);
        await Input("Condition 1", "Value").FillAsync(value);
    }

    /// <summary>The condition as advanced text.</summary>
    public ILocator AdvancedText => Dialog.GetByLabel("Advanced text");

    /// <summary>Switches the condition to advanced text, and replaces the text.</summary>
    public async Task WriteConditionAsync(string text)
    {
        await ClickInDialogAsync("Use advanced text");
        await AdvancedText.FillAsync(text);
    }

    /// <summary>Adds the first change.</summary>
    public async Task AddChangeAsync(string variable)
    {
        await ClickInDialogAsync("Add change");
        await Input("Change 1", "Variable").SelectOptionAsync(variable);
    }

    /// <summary>Adds the second change, for a variable that does not exist yet.</summary>
    public async Task AddChangeWithNewVariableAsync(string name, string type, string value)
    {
        await ClickInDialogAsync("Add change");
        await Input("Change 2", "Variable").SelectOptionAsync("New variable…");
        await FillVariableAsync(name, type, value);
    }

    /// <summary>Makes a change calculate with its own variable.</summary>
    public async Task CalculateAsync(int change, string operation, string value)
    {
        await Input($"Change {change}", "Action").SelectOptionAsync("calculate");
        await Input($"Change {change}", "Operation").SelectOptionAsync(operation);
        await Input($"Change {change}", "Value").FillAsync(value);
    }

    /// <summary>Chooses OK, and waits until the dialog has closed.</summary>
    public async Task OkAsync()
    {
        await ClickInDialogAsync("OK");
        await Dialog.WaitForAsync(new() { State = WaitForSelectorState.Detached });
    }

    public Task ClickInDialogAsync(string button) =>
        ClickAsync(Dialog.GetByRole(AriaRole.Button, new() { Name = button, Exact = true }), button);

    private async Task FillVariableAsync(string name, string type, string value)
    {
        await Input("New variable", "Name").FillAsync(name);
        await Input("New variable", "Type").SelectOptionAsync(type);
        await Input("New variable", "Value").FillAsync(value);
        await ClickInDialogAsync("Add variable");
        await Group("New variable").WaitForAsync(new() { State = WaitForSelectorState.Detached });
    }

    private ILocator Input(string group, string label) => Group(group).GetByLabel(label, new() { Exact = true });

    private ILocator Group(string name) => Dialog.GetByRole(AriaRole.Group, new() { Name = name, Exact = true });

    private async Task ClickAsync(ILocator button, string name)
    {
        await _log.DetailAsync($"Click {name}");
        await button.ClickAsync();
    }

    private ILocator ById(string id) => _page.Locator($"#{id}");
}
