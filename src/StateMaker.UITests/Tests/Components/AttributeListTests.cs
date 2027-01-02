using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Tests.Components;

public class AttributeListTests : ComponentTest
{
    private const string Loaded = """
        [{ name: 'color', value: { kind: 'Text', content: ' red ' }, otherJson: null }, { name: 'size', value: { kind: 'Number', content: '5.0' }, otherJson: null },
         { name: 'on', value: { kind: 'TrueFalse', content: 'false' }, otherJson: null }, { name: 'tags', value: null, otherJson: '[1,"a"]' }]
        """;

    private const string LoadedJson = """
        [{"name":"color","value":{"kind":"Text","content":" red "},"otherJson":null},{"name":"size","value":{"kind":"Number","content":"5.0"},"otherJson":null},
         {"name":"on","value":{"kind":"TrueFalse","content":"false"},"otherJson":null},{"name":"tags","value":null,"otherJson":"[1,\"a\"]"}]
        """;

    protected override IReadOnlyList<string> Scripts => ["editor-tools", "value-editor", "variable-list", "attribute-list"];

    private Task MountListAsync(string attributes) =>
        MountAsync($"editors.attributeList({{ attributes: {attributes}, onChange: changed }})");

    private ILocator In(int attribute, string label) =>
        Page.GetByRole(AriaRole.Group, new() { Name = $"Attribute {attribute}", Exact = true }).GetByLabel(label, new() { Exact = true });

    [Fact]
    public async Task NoAttributes_IsExplained()
    {
        await MountListAsync("[]");

        await Expect(Page.GetByText("This rule sets no attributes.")).ToBeVisibleAsync();
        await AssertReadsAsync("[]");
    }

    [Fact]
    public async Task LoadedAttributes_AreReadUnchanged()
    {
        await MountListAsync(Loaded);

        await AssertReadsAsync(LoadedJson);
        await Expect(Page.GetByText("This rule sets no attributes.")).ToBeHiddenAsync();
        await AssertEveryInputHasALabelAsync();
    }

    [Fact]
    public async Task Attributes_CanBeAddedRenamedChangedAndDeleted()
    {
        await MountListAsync(Loaded);

        await Button("Add attribute").ClickAsync();
        await Expect(In(5, "Name")).ToBeFocusedAsync();
        await In(5, "Name").FillAsync("my <b>");
        await In(5, "Type").SelectOptionAsync("Number");
        await In(5, "Value").FillAsync("7");
        await In(1, "Name").FillAsync("colour");
        await In(3, "Value").SelectOptionAsync("true");
        await Button("Delete attribute 2").ClickAsync();
        await Button("Delete attribute 3").ClickAsync();

        await AssertReadsAsync("""
            [{"name":"colour","value":{"kind":"Text","content":" red "},"otherJson":null},{"name":"on","value":{"kind":"TrueFalse","content":"true"},"otherJson":null},
             {"name":"my <b>","value":{"kind":"Number","content":"7"},"otherJson":null}]
            """);
    }

    [Fact]
    public async Task ReadOnlyValue_IsKeptWhenRenamedAndCanBeReplaced()
    {
        await MountListAsync("[{ name: 'tags', value: null, otherJson: 'null' }]");

        await In(1, "Name").FillAsync("labels");
        await AssertReadsAsync("""[{"name":"labels","value":null,"otherJson":"null"}]""");
        await Button("Replace value").ClickAsync();
        await AssertReadsAsync("""[{"name":"labels","value":{"kind":"Text","content":""},"otherJson":null}]""");
    }

    [Fact]
    public async Task Errors_AreShownAtTheirInputs()
    {
        await MountListAsync(Loaded);

        await ShowErrorsAsync("""
            [{ message: 'Enter a name.', input: '[0].name' }, { message: 'Repeated.', input: '[1].name' }, { message: 'E3', input: '[1].value' },
             { message: 'E4', input: '[2]' }, { message: 'E5', input: null }]
            """);

        await Expect(In(1, "Name")).ToHaveAccessibleDescriptionAsync("Enter a name.");
        await Expect(In(2, "Name")).ToHaveAccessibleDescriptionAsync("Repeated.");
        await Expect(In(2, "Value")).ToHaveAccessibleDescriptionAsync("E3");
        await Expect(Page.GetByText("E4")).ToBeVisibleAsync();
        await Expect(Page.GetByText("E5")).ToBeVisibleAsync();
        await In(1, "Name").FillAsync("x");
        await Expect(Page.GetByText("Enter a name.")).ToBeHiddenAsync();
    }

    [Fact]
    public async Task Keyboard_AddsAndDeletes()
    {
        await MountListAsync("[]");
        await Button("Add attribute").PressAsync("Enter");
        await Page.Keyboard.TypeAsync("a");
        await Page.Keyboard.PressAsync("Tab");
        await Page.Keyboard.PressAsync("Tab");
        await Page.Keyboard.TypeAsync("b");
        await AssertReadsAsync("""[{"name":"a","value":{"kind":"Text","content":"b"},"otherJson":null}]""");

        await Button("Add attribute").PressAsync("Enter");
        await Button("Delete attribute 1").PressAsync("Enter");
        await Expect(In(1, "Name")).ToBeFocusedAsync();
        await Button("Delete attribute 1").PressAsync("Enter");
        await Expect(Button("Add attribute")).ToBeFocusedAsync();
        Assert.Equal(6, await Page.EvaluateAsync<int>("() => window.changes"));
    }
}
