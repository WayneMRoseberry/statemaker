using Microsoft.Playwright;
using StateMaker.UITests.Infrastructure;

namespace StateMaker.UITests.Tests.Components;

public class RuleListTests : ComponentTest
{
    protected override IReadOnlyList<string> Scripts => ["editor-tools", "rule-list"];

    /// <summary>A list that records what is asked for. Moving, duplicating and deleting also
    /// change the rules, as the page does after the answer of the server.</summary>
    private Task MountListAsync(string names) => MountAsync($$"""
        (() => {
          const names = {{names}};
          const act = (name, edit) => async (...args) => {
            window.calls.push([name, ...args]);
            await Promise.resolve();
            edit?.(...args);
            list.update(names.map((rule) => ({ name: rule })));
          };
          const list = editors.ruleList({
            onEdit: act('edit'),
            onDuplicate: act('duplicate', (i) => names.splice(i + 1, 0, `${names[i]} copy`)),
            onDelete: act('delete', (i) => names.splice(i, 1)),
            onMove: act('move', (from, to) => names.splice(to, 0, names.splice(from, 1)[0])) });
          list.update(names.map((name) => ({ name })));
          return list;
        })()
        """);

    private ILocator Items => Page.GetByRole(AriaRole.Listitem);

    private async Task AssertCallsAsync(string expected) =>
        Assert.Equal(expected, await Page.EvaluateAsync<string>("() => JSON.stringify(window.calls)"));

    [Fact]
    public async Task NoRules_SaysHowToStart()
    {
        await MountListAsync("[]");

        await Expect(Page.GetByText("No rules yet. Choose Add rule.")).ToBeVisibleAsync();
        await Expect(Items).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task OnlyRule_CannotBeMoved()
    {
        await MountListAsync("['<b>One</b>']");

        await Expect(Items).ToContainTextAsync(["<b>One</b>"]);
        await Expect(Page.GetByText("No rules yet.")).ToBeHiddenAsync();
        await Expect(Button("Move '<b>One</b>' up")).ToBeDisabledAsync();
        await Expect(Button("Move '<b>One</b>' down")).ToBeDisabledAsync();
    }

    [Fact]
    public async Task Buttons_AskForTheRuleTheyBelongTo()
    {
        await MountListAsync("['A', 'B', 'C']");
        await Expect(Button("Move 'A' up")).ToBeDisabledAsync();
        await Expect(Button("Move 'C' down")).ToBeDisabledAsync();

        await Button("Edit 'B'").ClickAsync();
        await Button("Duplicate 'B'").ClickAsync();
        await Expect(Items).ToHaveCountAsync(4);
        await Button("Delete 'A'").ClickAsync();
        await Expect(Items).ToHaveCountAsync(3);

        await AssertCallsAsync("""[["edit",1],["duplicate",1],["delete",0]]""");
    }

    [Fact]
    public async Task Move_KeepsTheFocusOnTheMovedRule()
    {
        await MountListAsync("['A', 'B', 'C']");

        await Button("Move 'A' down").PressAsync("Enter");
        await Expect(Items).ToContainTextAsync(["B", "A", "C"]);
        await Expect(Button("Move 'A' down")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Enter");
        await Expect(Items).ToContainTextAsync(["B", "C", "A"]);

        // It cannot go any further, so the other button gets the focus.
        await Expect(Button("Move 'A' up")).ToBeFocusedAsync();
        await AssertCallsAsync("""[["move",0,1],["move",1,2]]""");
    }

    [Fact]
    public async Task RulesWithTheSameName_AreToldApartByTheirPosition()
    {
        await MountListAsync("['A', 'A']");

        await Button("Move 'A' up").Nth(1).PressAsync("Enter");

        await AssertCallsAsync("""[["move",1,0]]""");
        await Expect(Button("Move 'A' down").First).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Focus_CanBeMovedToARule()
    {
        await MountListAsync("['A', 'B']");

        await Page.EvaluateAsync("() => component.focusRule(1)");
        await Expect(Button("Edit 'B'")).ToBeFocusedAsync();
        // The last rule was deleted.
        await Page.EvaluateAsync("() => component.focusRule(2)");
        await Expect(Button("Edit 'B'")).ToBeFocusedAsync();
        Assert.True(await Page.EvaluateAsync<bool>("() => { component.update([]); return !component.focusRule(0); }"));
    }

    [Fact]
    public async Task ListWithIcons_HasNoTextInItsButtons()
    {
        await MountAsync("""
            (() => {
              const ol = document.createElement('ol');
              const list = editors.ruleList({ list: ol, hasIcons: true, getLabel: (rule, index) => `rule ${index + 1}`,
                createContent: (rule) => [document.createTextNode(rule.text)],
                onEdit: (index) => window.calls.push(index), onDuplicate() {}, onDelete() {}, onMove() {} });
              list.update([{ text: 'a == 1' }, { text: 'b' }]);
              return { ...list, element: ol };
            })()
            """);

        await Expect(Items).ToHaveTextAsync(["a == 1", "b"]);
        await Button("Edit rule 2").ClickAsync();
        await AssertCallsAsync("[1]");
        await Expect(Button("Move rule 1 up")).ToBeDisabledAsync();
        foreach (var name in new[] { "Edit", "Duplicate", "Delete" })
        {
            var size = await Button($"{name} rule 1").BoundingBoxAsync();
            Assert.True(size!.Width >= 20, $"{name} is {size.Width} wide");
        }
    }

    [Fact]
    public async Task Duplicate_MovesTheFocusToTheCopy()
    {
        await MountListAsync("['A', 'B']");

        await Button("Duplicate 'A'").PressAsync("Enter");

        await Expect(Button("Edit 'A copy'")).ToBeFocusedAsync();
    }
}
