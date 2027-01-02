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
| `Tests/` | Test classes that always run |
| `Tests/Editing/` | One plain path for each way to edit and save |
| `Tests/Components/` | The [component tests](#component-tests), with the details of the editors |
| `Tests/RichStories/` | The [rich UI suite](#the-rich-ui-suite), which runs only when asked for: simple tests for each story, and `WalkTests` |
| `Tests/Support/` | Tests of the suite's own parts: test data, oracles, walker and reports. They need no browser and always run |
| `Helpers/` | What a user does (`ViewerHelper`, `FilterHelper`, `GraphHelper`, `SaveHelper`), and test data with the facts about it (`MachineFile`, `BuildFileData`, `FilterFileData`) |
| `Helpers/Oracles/` | The oracles, and what runs them |
| `Helpers/Walks/` | The flowcharts, the walker, and a guide for each flowchart |
| `PageObjects/` | `ViewerPage`: the main page. One class for each other part of the page, such as `FilterDialog`, `GraphArea` and `BuildEditor` |
| `Infrastructure/` | `ViewerUITest`: base class for tests. `ComponentTest`: base class for component tests. `StepLog`: step logging. `ViewerHost`: runs the viewer. Settings, logs and reports of the suite |
| `docs/` | The [stories document](../../src/StateMaker.UITests/docs/view-build-ui-stories.md), with the stories and flowcharts that the suite tests |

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

## Component Tests

The editors have many details: types, warnings, late answers, the keyboard. Testing all of them in the whole viewer would be slow, and hard to read. So each editor in `wwwroot/js/editors` has its own tests in `Tests/Components`, and `Tests/Editing` only checks that the parts work together.

A component test derives from `ComponentTest`. It opens an empty page with only the component's scripts and `viewer.css`. There is no viewer: the test passes functions that stand in for the server, and decides what they answer.

```csharp
public class ConfigurationEditorTests : ComponentTest
{
    protected override IReadOnlyList<string> Scripts => ["editor-tools", "configuration-editor"];

    [Fact]
    public async Task EmptySetting_IsReadAsNotSet()
    {
        await MountAsync("editors.configurationEditor({ configuration: { maxStates: '5' }, onChange: changed })");

        await Label("Maximum number of states").FillAsync("");

        await AssertReadsAsync("""{"maxStates":null,"maxDepth":null,"explorationStrategy":null}""");
    }
}
```

- `Scripts` lists the component's script and those it uses, in the order of `index.html`.
- `MountAsync` shows the component. `AssertReadsAsync` checks what it returns, which is what the viewer would send to the server.
- `AssertEveryInputHasALabelAsync` checks that every input and button has a name.
- A JavaScript error on the page fails the test at the end.
- These tests may find elements and assert in the same place. They are short, and no page object would be used twice.

What the component sends is only right if the server understands it. `ViewerEditingHttpTests` in `src/StateMaker.Tests` sends the same form to the real endpoints, and `Tests/Editing` does both together.

Choose the lowest level that can show a fault:

| What is tested | Where |
|---|---|
| Expressions, documents, checks | Unit tests in `src/StateMaker.Tests/Editing` |
| Endpoints and the session | `ViewerEditingHttpTests`, `ViewerBuildEditingTests`, `ViewerFilterEditingTests`, `ViewerUnsavedChangesTests` |
| The same result as the console | `ViewerEditingConsistencyTests` |
| One editor | `Tests/Components` |
| One plain path through the viewer | `Tests/Editing` |

## Element IDs

`UiElementIds` has a constant for every element ID in `index.html`. Being in the product project, it is part of what the product offers to test code, and a removed ID becomes a compile error in the tests.

The page itself is plain HTML and JavaScript and cannot use C# constants. `UiElementIdsTests` in `src/StateMaker.Tests` therefore compares the two lists, and fails when an ID is in only one of them. It needs no browser.

When you change an ID in `index.html`, change `viewer.js`, `viewer.css` and `UiElementIds.cs` too.

If a test needs an element that has no ID, give the element an ID instead of finding it by its text or position.

The editors are the exception. Their parts can be on the page several times, so they have no fixed IDs. Page objects find them as a user does: by the role and name of the dialog or group, and the label of the input. This also checks that every input has a name for people who use a screen reader.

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

These variables change the walks. They are optional:

| Variable | Meaning | Default |
|---|---|---|
| `STATEMAKER_RICH_UI_WALKS` | How many walks each of the 6 walk tests does | 5 |
| `STATEMAKER_RICH_UI_STEPS` | The most steps in one walk | 30 |
| `STATEMAKER_RICH_UI_SEED` | Does one walk with this seed instead. See [Replaying a walk](#replaying-a-walk) | not set |

With the defaults, the suite takes about 13 minutes on a computer with 4 cores and 16 GB of memory, and up to 15 when the computer is busy. Do not start two runs at once: each one uses several browsers, and a computer that is short of memory makes them crash or time out.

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

## The Rich UI Suite

The suite has two kinds of test:

- **Simple tests** check one story each, with exact values. Their names start with the ID of the story, such as `VM03` or `LB06`.
- **Walks** go through the flowcharts of the stories document at random, and choose their files at random too. They have no checks of their own.

In both, **oracles** look for problems after every step and at the end of the test. An oracle is a rule that must hold whatever the user did, such as "the drawn graph has the same states as the server's graph". The [PRD](../../tasks/prd-rich-ui-tests.md#5-proposed-oracles) lists them: `A-` oracles run after each step, `E-` oracles at the end, and `S-` oracles only in some situations, such as a save.

```mermaid
flowchart TD
    W["Walk or simple test"] -->|does a step| H["Helper"]
    H --> S["UserSteps"]
    S -->|after each step| R["OracleRunner"]
    R -->|one snapshot of page, server and logs| O["Oracles"]
    O -->|findings| B["RichUITest<br/>decides the result"]
```

### Oracles and the rule about assertions

Helpers contain no assertions, and oracles are helpers. An oracle only *returns* what it finds. The base class `RichUITest` decides what a finding does to the test:

| Level | Meaning | Result of the test |
|---|---|---|
| Fail | The viewer is wrong | The test stops and fails |
| Investigate | Something looks wrong, and a person must decide | The test goes on, and passes with a message such as `PASSED WITH 2 FINDINGS TO INVESTIGATE` |

**Believe an oracle until a person has looked at its finding.** Do not change an oracle to make a finding go away.

### Reading the reports

Each run writes a folder `ui-findings`, next to the test DLL, and replaces the one from the run before. Start with `summary.md`. It has:

- How many tests finished and failed
- All findings, by oracle, with Fail before Investigate
- Tests that failed because of their own checks, without a Fail finding
- The coverage of each flowchart: how many of its arrows the walks took, and which they did not. Walks are random, so low coverage is not a fault

The summary links to one file for each test, such as `WalkTests.SaveWalk-3.md`. For each finding, it gives what was expected and seen, the steps that led to it, and the log entries of the viewer and the browser. It also has the path of the [trace](#looking-at-a-trace), the seed, and the commands that replay the test. The number in the file name counts the order in which the walks ran. It can differ from the number in the name of the test.

### Replaying a walk

Every walk logs its seed. The same seed gives the same steps with the same files:

```powershell
$env:STATEMAKER_RICH_UI = "1"
$env:STATEMAKER_RICH_UI_SEED = "1894295477"
dotnet test src/StateMaker.UITests --filter "FullyQualifiedName~WalkTests.SessionWalk"
```

- Use the same walk test as before. The seed means something else in another one.
- If the run used another number of steps, set `STATEMAKER_RICH_UI_STEPS` too. The command in the report includes it.
- A seed is valid only for the same version of the tests. A change to the walks, the flowcharts or the test files can change what it does.
- Remove the variable afterwards, with `Remove-Item Env:STATEMAKER_RICH_UI_SEED`. While it is set, each walk test does only this one walk.

In the log, each step of a walk starts with its place in the flowcharts. `C3/A6` is node `A6` of flowchart `C3`.

### Adding an oracle

1. Choose when it runs. A `StepOracle` runs after each step and only looks at what was read. An `EndOracle` runs once, and may use the viewer.
2. Add it to the class for its subject in `Helpers/Oracles/`, with an ID, a level, and the rule in one sentence. Start with the level Investigate if you are not sure that the rule always holds.
3. Say when it applies. For a step oracle, this is a condition on the step. For an end oracle, it is the reason why it is skipped, or `null`.
4. Return a `Violation` with what was expected and seen for each problem. Do not assert.
5. Add it to `OracleList.All`. No test has to change. End oracles run in the order of the list.
6. Add a good and a bad example to `OracleTests`, and the rule to the table in the PRD.

A step oracle must not change the viewer that is being tested, or the walk would go on from another place. If it needs another mode or another build, use the second viewer, `c.Other`. An end oracle that changes what is loaded must come after those that need it.

Work out expected values without the product code where you can. An oracle that gets both sides from the product cannot see a fault that is in both.

```csharp
public static StepOracle OneStart { get; } = new("A-07", FindingLevel.Fail,
    "At most one state is drawn as the start, and it is the machine's starting state.",
    _ => true,
    c =>
    {
        // A filter can hide the starting state. Then nothing is drawn as the start.
        var start = c.IsRulesView ? null : c.Session.Machine?.StartingStateId;
        string[] expected = start is not null && c.Drawn.FindState(start) is not null ? [start] : [];
        return Compare.ToViolations(expected.Length == 0 ? "No state is drawn as the start" : $"Only {start} is drawn as the start",
            Compare.Items("start", expected, c.Drawn.Nodes.Where(n => n.IsStart).Select(n => n.Id)));
    });
```

### Changing a flowchart

The flowcharts are in the stories document, as Mermaid, and in `Helpers/Walks/Flowcharts.cs`. `FlowchartTests` fails when they differ.

1. Change the flowchart in the stories document.
2. Make the same change in `Flowcharts.cs`.
3. Change the guide of the flowchart, such as `FilterGuide`:
   - `GetAction` and `GetArrowAction` say what the user does at a node, or on an arrow.
   - `IsPossible` says whether an arrow can be taken now. For a decision that the viewer makes, work out the outcome from the session record and the test data. Do not read it from the page, or a fault would send the walk down the wrong path without a finding.
4. Run `Tests/Support/`, and then the walk several times. Look at the coverage for arrows that are never taken.

Take every random choice from `Tools.Random`, and put the choices in a fixed order first. Otherwise a seed does not give the same walk again.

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
