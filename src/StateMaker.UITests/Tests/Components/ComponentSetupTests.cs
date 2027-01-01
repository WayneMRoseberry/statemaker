using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Tests.Components;

/// <summary>Shows that a component runs without the viewer.</summary>
public class ComponentSetupTests : ComponentTest
{
    protected override IReadOnlyList<string> Scripts => ["editor-tools"];

    [Fact]
    public async Task Component_IsShownWithTheStylesOfTheViewer()
    {
        await MountAsync("""
            (() => { const input = editors.tools.create('input');
              return { element: editors.tools.field('Name', input), read: () => input.value }; })()
            """);

        await Label("Name").FillAsync("x");

        await AssertReadsAsync("\"x\"");
        await Expect(Page.Locator("body")).ToHaveCSSAsync("font-size", "14px");
    }

    [Theory]
    [InlineData("value", "value", "[null]")]
    [InlineData("value.content", "value", "[\"content\"]")]
    [InlineData("items[1].value", "items[1]", "[\"value\"]")]
    [InlineData("items[10].value", "items[1]", "[]")]
    [InlineData("items[1].items[2]", "items[1]", "[\"items[2]\"]")]
    [InlineData("values", "value", "[]")]
    [InlineData(null, "value", "[]")]
    public async Task ErrorsAt_FindsTheErrorsOfAPart(string? input, string path, string expected)
    {
        var found = await Page.EvaluateAsync<string>(
            "([input, path]) => JSON.stringify(editors.tools.errorsAt([{ message: 'm', input }], path).map((e) => e.input))",
            new[] { input, path });

        Assert.Equal(expected, found);
    }
}
