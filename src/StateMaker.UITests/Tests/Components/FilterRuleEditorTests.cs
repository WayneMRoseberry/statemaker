using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Tests.Components;

public class FilterRuleEditorTests : ComponentTest
{
    private const string Rule = """
        { originalPosition: 3, condition: { group: { match: 'All', isNegated: false, items: [
            { type: 'row', variable: 'ui', comparison: 'Equals', value: { value: { kind: 'Text', content: 'a' }, variable: null } }] }, advancedText: null },
          attributes: [{ name: 'color', value: { kind: 'Text', content: 'red' }, otherJson: null }] }
        """;

    protected override IReadOnlyList<string> Scripts =>
        ["editor-tools", "value-editor", "variable-list", "new-variable", "condition-editor", "attribute-list", "editor-dialog", "filter-rule-editor"];

    private ILocator Dialog => Page.GetByRole(AriaRole.Dialog);

    /// <summary>Opens the editor with a server that refuses the attribute name "bad" and warns about the variable "late".</summary>
    private async Task OpenAsync(string rule) => await Page.EvaluateAsync($$"""
        () => {
          window.component = window.editors.openFilterRuleEditor({
            title: 'Edit filter rule', rule: {{rule}},
            variables: [{ name: '_stateId', label: 'State ID', kind: 'Text', isInMachine: true, isInEveryState: true },
              { name: 'ui', label: 'ui', kind: 'Text', isInMachine: true, isInEveryState: true },
              { name: 'late', label: 'late', kind: 'Number', isInMachine: true, isInEveryState: false },
              { name: 'next', label: 'next', kind: 'Number', isInMachine: false, isInEveryState: false }],
            checkRule: async (rule) => {
              if (rule.attributes[0]?.name === 'bad') return { errors: [{ message: 'E1', input: 'attributes[0].name' }, { message: 'E2', input: 'condition.group.items[0].value' }] };
              return { warnings: JSON.stringify(rule).includes('late') ? [{ message: 'Some states do not have late.', input: null }] : [] };
            },
            saveRule: async (rule, isEdited) => { window.calls.push([rule, isEdited]); return {}; },
            writeExpression: async () => ({ description: 'words' }),
            readExpression: async () => ({ reason: 'No.' }),
          });
        }
        """);

    private async Task AssertSavedAsync(string expectedJson) => Assert.Equal(
        System.Text.Json.Nodes.JsonNode.Parse(expectedJson)!.ToJsonString(),
        System.Text.Json.Nodes.JsonNode.Parse(await Page.EvaluateAsync<string>("() => JSON.stringify(window.calls)"))!.ToJsonString());

    [Fact]
    public async Task LoadedRule_IsSavedUnchanged()
    {
        await OpenAsync(Rule);
        await AssertEveryInputHasALabelAsync();

        await Button("OK").ClickAsync();

        await Expect(Dialog).ToHaveCountAsync(0);
        await AssertSavedAsync("""
            [[{"originalPosition":3,"condition":{"group":{"type":"group","match":"All","isNegated":false,"items":[
                {"type":"row","variable":"ui","comparison":"Equals","value":{"value":{"kind":"Text","content":"a"},"variable":null}}]},"advancedText":null},
               "attributes":[{"name":"color","value":{"kind":"Text","content":"red"},"otherJson":null}]},false]]
            """);
    }

    [Fact]
    public async Task NewRule_StartsEmptyAndHasNoNewVariables()
    {
        await OpenAsync("null");
        await Expect(Page.GetByText("Always", new() { Exact = true })).ToBeVisibleAsync();
        await Button("Add condition").ClickAsync();

        await Expect(Label("Variable").Locator("option")).ToHaveTextAsync(
            ["Choose a variable…", "State ID", "ui", "late (not in every state)", "next (not in the machine yet)"]);
        await Label("Variable").SelectOptionAsync("_stateId");
        await Label("Value").FillAsync("S1");
        await Button("OK").ClickAsync();

        await Expect(Dialog).ToHaveCountAsync(0);
        await AssertSavedAsync("""
            [[{"originalPosition":null,"condition":{"group":{"type":"group","match":"All","isNegated":false,"items":[
                {"type":"row","variable":"_stateId","comparison":"Equals","value":{"value":{"kind":"Text","content":"S1"},"variable":null}}]},"advancedText":null},
               "attributes":[]},true]]
            """);
    }

    [Fact]
    public async Task Errors_AreShownAtTheirInputs()
    {
        await OpenAsync(Rule);
        await Label("Name").FillAsync("bad");
        await Button("OK").ClickAsync();

        await Expect(Label("Name")).ToHaveAccessibleDescriptionAsync("E1");
        await Expect(Page.GetByText("E2")).ToBeVisibleAsync();
        await Expect(Dialog).ToBeVisibleAsync();
    }

    [Fact]
    public async Task VariableThatSomeStatesDoNotHave_IsAWarningOnly()
    {
        await OpenAsync(Rule);
        await Label("Variable").SelectOptionAsync("late");
        await Button("OK").ClickAsync();
        await Expect(Page.GetByText("Some states do not have late.")).ToBeVisibleAsync();

        await Button("OK").ClickAsync();
        await Expect(Dialog).ToHaveCountAsync(0);
    }
}
