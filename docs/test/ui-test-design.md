# UI Test Design

This document describes how browser tests are built in this project. The tests for the viewer, in `src/StateMaker.UITests`, are the first to use the design. Use the same design for other UI test code.

The tests use [Playwright for .NET](https://playwright.dev/dotnet/) with xUnit.

## The Design in Short

1. **Page objects** find elements and act on them. They contain no assertions.
2. **Helpers** contain the business logic: what a user does, and what the test data means. They contain no assertions.
3. **Tests** contain the steps and all the assertions. They use helpers and page objects.
4. **Element IDs** come from constants that the product project exposes. Only page objects use them.
5. **Logging** is a tree. The purpose of each step comes first, and the details sit below it.

```mermaid
flowchart TD
    T["Tests<br/>steps and assertions"] --> H["Helpers<br/>business logic"]
    T --> P["Page objects<br/>elements and actions"]
    H --> P
    P --> I["UiElementIds<br/>in StateMaker.Viewer"]
```

Dependencies only go in the direction of the arrows. A page object never uses a helper, and neither of them uses a test. All three also use the step log.

The point of the separation is that each kind of change has one place. If a button moves or gets another ID, only a page object changes. If a task takes different steps, only a helper changes. If the expected behavior changes, only a test changes.

## Where Things Are

| Folder in `src/StateMaker.UITests` | Contents |
|---|---|
| `Tests/` | Test classes |
| `Helpers/` | `ViewerHelper`: what a user does with the viewer. `MachineFile`: a test data file and the facts about it |
| `PageObjects/` | `ViewerPage`: the main page |
| `Infrastructure/` | `ViewerUITest`: base class for tests. `StepLog`: step logging. `ViewerHost`: runs the viewer |

The IDs are in `src/StateMaker.Viewer/UiElementIds.cs`.

## Page Objects

A page object describes one page, or one large part of a page such as a dialog.

**It contains:**
- Elements, as `ILocator` properties, so that tests can check them
- Single actions on controls, such as "click Load Model and choose this file"
- Waits that an action needs to be reliable

**It does not contain:**
- Assertions
- Reasons. `ChooseModelFileAsync` does not know whether the file should load or be rejected
- Element IDs, or other selectors, written as text

```csharp
public ILocator StatusLine => ById(UiElementIds.StatusLine);

public async Task ChooseModelFileAsync(string path)
{
    await _log.DetailAsync("Click Load Model");
    var chooser = await _page.RunAndWaitForFileChooserAsync(() => LoadModelButton.ClickAsync());
    await _log.DetailAsync($"Choose {path}");
    await chooser.SetFilesAsync(path);
}
```

**A wait is not an assertion.** A wait makes the next action safe. For example, `GotoAsync` waits until the page has drawn its first content, because an earlier action could be overwritten. An assertion decides whether the product is right, and belongs in a test. If an action has an outcome that can differ, do not wait for one of the outcomes. Say so in the method's comment, and let the test check it.

## Helpers

A helper describes what a user wants to do, in the user's words. It carries it out with page objects.

**It contains:**
- Tasks made of one or more page object actions, each logged as a step
- Knowledge of the domain, such as what the status line says for a given machine

**It does not contain:**
- Assertions
- Locators, element IDs or direct use of Playwright's `IPage`

```csharp
public Task LoadMachineAsync(MachineFile machine) =>
    _log.StepAsync($"Load the machine file {machine.FileName}", async () =>
    {
        await _log.DetailAsync($"The file has {machine.StateCount} states and {machine.TransitionCount} transitions");
        await _page.ChooseModelFileAsync(machine.FullPath);
    });
```

A helper may work out an *expected* value. The test compares it with the page. Work out expected values without the product code being tested: `MachineFile` counts states directly in the JSON, so a fault in the library's importer cannot appear on both sides of the comparison.

## Tests

A test reads as a list of steps. It does things through helpers, and checks results itself.

```csharp
[Fact]
public Task LoadMachineFile_FromMainPage_ShowsTheMachine() =>
    RunAsync("A user can open the viewer and load a machine file", async () =>
    {
        var machine = MachineFile.FromSampleData("machine_cart_3options_select_buy.json");

        await Viewer.OpenAsync();
        await Viewer.LoadMachineAsync(machine);
        await Log.StepAsync("Check that the whole machine is shown", async () =>
        {
            await Expect(ViewerPage.ModelFileName).ToHaveTextAsync(machine.FileName);
            await Expect(ViewerPage.StatusLine).ToHaveTextAsync(machine.WholeMachineStatus);
        });
    });
```

- Derive the class from `ViewerUITest`. It gives each test its own viewer, browser page, `Log`, `ViewerPage` and `Viewer` helper, so tests cannot affect each other.
- Put the whole test in `RunAsync`. It logs the purpose of the test as the top step and saves the trace.
- Put assertions in a step that says what is being checked.
- Use Playwright's `Expect(...)` for anything on the page. It retries until the page catches up. Reading a value and passing it to xUnit's `Assert` does not retry, and makes tests fail at random.
- Do not use fixed delays.
- A test may call a page object directly for an action that has no business meaning, such as zooming.

## Element IDs

`UiElementIds` has a constant for every element ID in `index.html`. Being in the product project, it is part of what the product offers to test code, and a removed ID becomes a compile error in the tests.

The page itself is plain HTML and JavaScript and cannot use C# constants. `UiElementIdsTests` in `src/StateMaker.Tests` therefore compares the two lists, and fails when an ID is in only one of them. It needs no browser.

When you change an ID in `index.html`, change `viewer.js`, `viewer.css` and `UiElementIds.cs` too.

If a test needs an element that has no ID, give the element an ID instead of finding it by its text or position.

## Logging

There are two kinds of log entry:

| | Says | Logged by | Example |
|---|---|---|---|
| **Step** (`StepAsync`) | *Why*: the purpose, in the user's words | Tests and helpers | `Load the machine file cart.json` |
| **Detail** (`DetailAsync`) | *How*, or with what data | Helpers and page objects | `- Click Load Model` |

Details always sit below a step. A reader should be able to follow the test from the steps alone, and look at the details only when something is wrong. If a step's text names a control or a path, it is probably a detail.

Every entry goes to two places:

- **The Playwright trace**, as nested groups. Playwright's own record of each click and check appears inside the group it belongs to. This uses `Tracing.GroupAsync`, which is what Playwright for .NET has in place of `test.step`.
- **The test output**, as indented lines:

```text
A user can open the viewer and load a machine file
  Open the viewer
    - Go to http://127.0.0.1:65108
  Check that the main page is ready, with nothing loaded
  Load the machine file machine_cart_3options_select_buy.json
    - The file has 9 states and 10 transitions
    - Click Load Model
    - Choose E:\...\sampledata\machine_cart_3options_select_buy.json
  Check that the whole machine is shown
  Check that the machine can now be filtered and saved
```

When a test fails, the innermost step that failed is marked with `FAILED:`.

`StepLog` follows one line of steps, so do not run steps of the same test in parallel.

## Running the Tests

The tests need a browser, which Playwright downloads. Do this once, and again after updating the Playwright package:

```powershell
dotnet build src/StateMaker.UITests
powershell -ExecutionPolicy Bypass -File src/StateMaker.UITests/bin/Debug/net9.0/playwright.ps1 install chromium
```

On Linux and macOS, use `pwsh` in place of `powershell -ExecutionPolicy Bypass -File`.

Run the tests:

```powershell
dotnet test src/StateMaker.UITests --logger "console;verbosity=detailed"
```

The `--logger` option shows the steps of passing tests too. To watch the browser, set the environment variable `HEADED` to `1` first. To slow it down as well, see [Watching the browser](#watching-the-browser).

`dotnet test` without a project runs these tests along with all the others, so it needs the browser as well. To leave them out, use `dotnet test src/StateMaker.Tests`.

### Running the rich UI tests

The rich UI tests, in `Tests/RichStories/`, are a longer suite that runs only when asked for. Without the environment variable `STATEMAKER_RICH_UI`, they are skipped, in CI too.

| Shell | Command to turn the suite on |
|---|---|
| PowerShell | `$env:STATEMAKER_RICH_UI = "1"` |
| Command Prompt | `set STATEMAKER_RICH_UI=1` (no spaces around `=`) |
| Bash | `export STATEMAKER_RICH_UI=1` |

Then, in the same terminal:

```powershell
dotnet test src/StateMaker.UITests --filter "Suite=RichStories" --logger "console;verbosity=detailed"
```

The variable lasts until you close the terminal. To remove it sooner in PowerShell, use `Remove-Item Env:STATEMAKER_RICH_UI`.

The tests in `Tests/Support/` check the settings and test data of the suite. They need no browser and always run.

### Watching the browser

Set `HEADED` to `1` in the same way as above to show the browser. This works for all UI tests. To slow it down, add a pause to each browser action, in milliseconds, at the end of the command:

```powershell
$env:HEADED = "1"
dotnet test src/StateMaker.UITests --filter "Suite=RichStories" -- Playwright.LaunchOptions.SlowMo=500
```

A browser window opens and closes for each test. Very long pauses can make steps time out.

To watch only some tests, filter by part of a class or test name, such as `--filter "FullyQualifiedName~SuiteSetupTests"`.

### Using a test explorer

Visual Studio and VS Code see the environment variables only if they were set before the editor started. Either close all the editor's windows and start it from a terminal where the variables are set, or set them for your Windows account and restart the editor:

```powershell
[Environment]::SetEnvironmentVariable("STATEMAKER_RICH_UI", "1", "User")
```

With the account setting, the rich UI tests run every time you run the whole UI test project. To undo it, use the same command with `$null` in place of `"1"`, and restart the editor.

### Looking at a trace

Every run saves a trace for each test in `ui-traces`, next to the test DLL, replacing the one from the run before. The test output ends with its path. Open it with:

```powershell
powershell -ExecutionPolicy Bypass -File src/StateMaker.UITests/bin/Debug/net9.0/playwright.ps1 show-trace <path>
```

In CI, the traces are in the `ui-test-results` artifact.

## Adding a Test

1. Add any missing elements and actions to a page object. For a new page or dialog, add a new page object.
2. Add any missing user tasks to a helper.
3. Write the test: do things through the helper, and check results in steps.
4. Run it and read only the steps in the output. They should explain the test to someone who has not seen the code.

Check before committing:

- [ ] No `Expect` or `Assert` in `PageObjects/` or `Helpers/`
- [ ] No locators or element IDs in `Helpers/` or `Tests/`
- [ ] No element IDs written as text anywhere in the UI tests
- [ ] Every assertion is inside a step that says what is checked

## Using the Design for Another UI

1. Expose the element IDs as constants from the product project, with a test that compares them with the UI.
2. Write page objects for its pages and helpers for its tasks.
3. Write a base class like `ViewerUITest` that starts the application and creates the page objects and helpers.

`StepLog` does not depend on the viewer and can be used as it is. If a second UI test project needs it, move it to a shared project then.

## Related Documents

- [Viewer Architecture](../architecture/viewer-architecture.md)
- [Viewer Usage Guide](../statemaker-viewer-usage.md)
