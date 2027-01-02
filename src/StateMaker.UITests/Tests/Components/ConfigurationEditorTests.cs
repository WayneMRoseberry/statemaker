using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Tests.Components;

public class ConfigurationEditorTests : ComponentTest
{
    protected override IReadOnlyList<string> Scripts => ["editor-tools", "configuration-editor"];

    private Task MountEditorAsync(string configuration) =>
        MountAsync($"editors.configurationEditor({{ configuration: {configuration}, onChange: changed }})");

    [Theory]
    [InlineData("""{"maxStates":null,"maxDepth":null,"explorationStrategy":null}""")]
    [InlineData("""{"maxStates":"2000","maxDepth":"5","explorationStrategy":"DepthFirstSearch"}""")]
    [InlineData("""{"maxStates":null,"maxDepth":"5","explorationStrategy":"BreadthFirstSearch"}""")]
    public async Task LoadedSettings_AreReadUnchanged(string configuration)
    {
        await MountEditorAsync(configuration);

        await AssertReadsAsync(configuration);
        await AssertEveryInputHasALabelAsync();
    }

    [Fact]
    public async Task Settings_CanBeSetAndCleared()
    {
        await MountEditorAsync("{ maxStates: '20', maxDepth: null, explorationStrategy: 'BreadthFirstSearch' }");
        await Expect(Label("Exploration strategy").Locator("option")).ToHaveTextAsync(["Not set", "Breadth first", "Depth first"]);

        await Label("Maximum number of states").FillAsync("");
        await Label("Maximum depth").FillAsync("7");
        await Label("Exploration strategy").SelectOptionAsync("Depth first");
        await AssertReadsAsync("""{"maxStates":null,"maxDepth":"7","explorationStrategy":"DepthFirstSearch"}""");

        await Label("Exploration strategy").SelectOptionAsync("Not set");
        await AssertReadsAsync("""{"maxStates":null,"maxDepth":"7","explorationStrategy":null}""");
        Assert.Equal(4, await Page.EvaluateAsync<int>("() => window.changes"));
    }

    [Fact]
    public async Task Errors_AreShownAtTheirInputs()
    {
        await MountEditorAsync("{}");

        await ShowErrorsAsync("""
            [{ message: 'E1', input: 'maxStates' }, { message: 'E2', input: 'maxDepth' }, { message: 'E3', input: 'explorationStrategy' }, { message: 'E4', input: null }]
            """);

        await Expect(Label("Maximum number of states")).ToHaveAccessibleDescriptionAsync("E1");
        await Expect(Label("Maximum depth")).ToHaveAccessibleDescriptionAsync("E2");
        await Expect(Label("Exploration strategy")).ToHaveAccessibleDescriptionAsync("E3");
        await Expect(Page.GetByText("E4")).ToBeVisibleAsync();
        await Label("Maximum depth").FillAsync("1");
        await Expect(Page.GetByText("E2")).ToBeHiddenAsync();
    }

    [Fact]
    public async Task Keyboard_ReachesEverySetting()
    {
        await MountEditorAsync("{}");

        foreach (var key in new[] { "Tab", "5", "Tab", "6", "Tab", "d" })
            await Page.Keyboard.PressAsync(key);

        await AssertReadsAsync("""{"maxStates":"5","maxDepth":"6","explorationStrategy":"DepthFirstSearch"}""");
    }
}
