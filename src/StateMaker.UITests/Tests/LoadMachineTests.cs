using StateMaker.UITests.Helpers;
using StateMaker.UITests.Infrastructure;
using Xunit.Abstractions;

namespace StateMaker.UITests.Tests;

public class LoadMachineTests : ViewerUITest
{
    public LoadMachineTests(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public Task LoadMachineFile_FromMainPage_ShowsTheMachine() =>
        RunAsync("A user can open the viewer and load a machine file", async () =>
        {
            var machine = MachineFile.FromSampleData("machine_cart_3options_select_buy.json");

            await Viewer.OpenAsync();
            await Log.StepAsync("Check that the main page is ready, with nothing loaded", async () =>
            {
                await Expect(Page).ToHaveTitleAsync("StateMaker Viewer");
                await Expect(ViewerPage.GraphPlaceholder).ToContainTextAsync("No model loaded");
                await Expect(ViewerPage.LoadModelButton).ToBeEnabledAsync();
                await Expect(ViewerPage.SaveAsButton).ToBeDisabledAsync();
            });

            await Viewer.LoadMachineAsync(machine);
            await Log.StepAsync("Check that the whole machine is shown", async () =>
            {
                await Expect(ViewerPage.ModelFileName).ToHaveTextAsync(machine.FileName);
                await Expect(ViewerPage.StatusLine).ToHaveTextAsync(machine.WholeMachineStatus);
                await Expect(ViewerPage.GraphPlaceholder).ToBeHiddenAsync();
                await Expect(ViewerPage.MessageArea).ToBeHiddenAsync();
            });
            await Log.StepAsync("Check that the machine can now be filtered and saved", async () =>
            {
                await Expect(ViewerPage.MachineViewButton).ToHaveAttributeAsync("aria-pressed", "true");
                await Expect(ViewerPage.FilterButton).ToBeEnabledAsync();
                await Expect(ViewerPage.SaveAsButton).ToBeEnabledAsync();
            });
        });
}
