# PRD: Rich UI Test Suite for the Viewer

## 1. Introduction/Overview

The project `src/StateMaker.UITests` tests the StateMaker Viewer in a real browser with Playwright. It has one test today, which loads a machine file and checks the page. Many faults in a UI like this appear only after a longer, less predictable sequence: load a build file, build, filter, switch views, load a file that fails, filter again, save.

This feature adds a **new, separate suite** that explores such sequences. Its complex tests take **seeded random walks** through the flowcharts in [view-build-ui-stories.md](../src/StateMaker.UITests/docs/view-build-ui-stories.md). Along the way, they check rules that must hold whatever path was taken. These rules are called *oracles*.

**Goal:** Find faults in the viewer that short, scripted tests miss, and give enough information to replay and analyze each one.

This PRD comes from [rich-ui-test-requirements.txt](../src/StateMaker.UITests/docs/rich-ui-test-requirements.txt). The suite must follow the existing [UI Test Design](../docs/test/ui-test-design.md) unless this document says otherwise.

### Terms

| Term | Meaning |
|------|---------|
| Stories document | `src/StateMaker.UITests/docs/view-build-ui-stories.md`: 17 Gherkin stories (`VM-01` to `VM-09`, `LB-01` to `LB-08`), their flowcharts, 5 clustered flowcharts (`C1` to `C5`), and input/output tables |
| Walk | One test case that moves through a flowchart, choosing at random where there is a choice |
| Seed | The number that decides every random choice in a walk. The same seed gives the same choices |
| Oracle | A rule that decides whether what we see is a problem, without knowing the exact expected state |
| Finding | One recorded violation of an oracle |
| Drawn graph | What the page has really drawn, as opposed to what the server sent |
| Test hook | A small read-only function in the page that reports the drawn graph to tests |

### Decisions already made

| Question | Decision |
|---|---|
| How complex tests choose a path | Seeded random walks |
| How tests see the graph | A small read-only test hook in the viewer |
| What the product logs are | The logs that exist today, plus new logging in the viewer |
| What a violation does | Two levels: **Fail** and **Investigate** |
| When the suite runs | On demand only. Scheduling will be handled separately |
| Build limits below 1, and undefined variables in build rules | Errors when the build file is loaded. The viewer must be changed (section 4.11) |
| New log entries in the console | Shown, at level Information and above |

## 2. Goals

1. Cover all 17 stories in the stories document.
2. Explore optional steps, repeated steps and branches with random walks that can be replayed from a seed.
3. Judge results with a named set of oracles, so that a test does not need to know the exact state in advance.
4. Give every finding what is needed to analyze it: the seed, the path, the logs and a Playwright trace.
5. Let the suite run in isolation, and never as a side effect of running the existing tests.
6. Make the drawn graph and the viewer's activity visible to tests.

## 3. User Stories

- **As a tester**, I want to run the rich suite by itself, so that its length and uncertain results do not get in the way of my other tests.
- **As a tester**, I want each walk to take a different path, so that the suite explores sequences I would not have thought of.
- **As a tester**, I want to replay a walk from its seed, so that I can reproduce a problem and confirm a fix.
- **As a tester**, I want certain faults to fail the test and doubtful results to be reported separately, so that I know what to look at first.
- **As a tester**, I want to see which arrows of the flowcharts the walks took, so that I know what has not been explored.
- **As a tester**, I want to add an oracle in one place, so that it is checked in every test it suits.
- **As a developer**, I want the viewer to log what it did and what failed, so that I can work out the cause of a finding.

## 4. Functional Requirements

### 4.1 The Suite

1. The suite must be part of the existing project `src/StateMaker.UITests`. Test classes must be in `Tests/RichStories/`. New helpers must be in `Helpers/` and new page objects in `PageObjects/`.
2. Every test in the suite must have the trait `Suite` with the value `RichStories`.
3. The suite must run only when it is asked for. Its tests must be **skipped**, with a reason that says how to run them, unless the environment variable `STATEMAKER_RICH_UI` is `1`. This applies to the command line, the IDE and CI.
4. With the variable set, the suite must be able to run without the other tests:

    ```powershell
    $env:STATEMAKER_RICH_UI = "1"
    dotnet test src/StateMaker.UITests --filter "Suite=RichStories"
    ```

5. The existing tests must keep working as they do now, and the CI workflow must not run the suite.
6. Each test must use its own viewer and browser page, as the base class `ViewerUITest` provides. No test may depend on another test or on the order of the tests.

### 4.2 Simple Story Tests

7. The suite must have at least one simple test for each of the 17 stories. A simple test is a fixed sequence of actions and checks taken from a Gherkin scenario, with no random choices.
8. The name or purpose text of each simple test must include the story ID, for example `VM-05`.
9. Simple tests must check exact expected values where the stories document gives them. For example, for `machine_cart_3options_select_buy.json` with `filter_cart_fish.json` in Hide mode: "Showing 8 of 9 states · 8 of 10 transitions · 1 matched filter".

### 4.3 Random Walks

10. There must be one walk test for each clustered flowchart, `C1` to `C5`, and one **session walk** that moves between the clusters.
11. Each flowchart must be described in code as nodes and arrows, using the node IDs of the stories document (`A1`, `D1`, `C1`). The description must be separate from the code that walks it, so that a changed flowchart needs a change in one place.
12. A walk must support:
    - **Optional steps:** take the step or skip it.
    - **Repeated steps:** take a repeat arrow any number of times, within the walk's step limit.
    - **User choices:** pick any choice that is available in the current state.
    - **Conditions:** at a decision that the viewer makes, such as "Is the file valid?", follow the arrow that fits the chosen input and the known session. The walk must work out the outcome it expects **before** it acts.
    - **Preconditions:** never choose a step that the user could not do. For example, do not choose Build when no build file is loaded. That such a control is disabled is checked by oracle A-08.
13. When there are several choices, the walk must prefer arrows it has not taken yet in the same walk. The choice must still be random, and must depend only on the seed.
14. Inputs must also be chosen with the seed, from the pools in section 4.4.
15. A walk must end when it reaches the End node or its step limit. At the step limit, it must finish the current step, close any open dialog and run the end-of-test oracles. Reaching the limit is not a failure.
16. These settings must be read from environment variables. An invalid value must stop the run with a clear message.

    | Variable | Meaning | Default |
    |---|---|---|
    | `STATEMAKER_RICH_UI_WALKS` | Walks for each walk test | 5 |
    | `STATEMAKER_RICH_UI_STEPS` | Most steps in one walk | 30 |
    | `STATEMAKER_RICH_UI_SEED` | Run only the walk with this seed | Not set: new seeds each run |

17. **Replay:** with the seed, the same step limit, the same walk test and the same version of the code, a walk must make the same choices with the same inputs. No choice may depend on time, on test order or on other walks.
18. The seed must be logged at the start of each walk, and again at the end if there are findings, with the exact command that replays it.
19. Every action must be logged with `StepLog`, including the flowchart node, for example `C3/A6: Hide the matching states`.

### 4.4 Test Data

20. Valid and invalid files must come from `src/StateMaker.Tests/sampledata/` and `samples/` where a suitable file exists. The project must copy the files it needs to its output.
21. Other files must be created by a helper in a temporary folder that is deleted after the test. These include build files with chosen limits, files with each fault listed in the stories document, and a build file with a custom rule.
22. The pools must cover the values in the input/output tables, including:
    - **Machine files:** valid ones with different shapes, one with no transitions, and invalid ones.
    - **Filter files:** ones that match none, some and all states, ones with no rules, ones with attributes, and invalid ones.
    - **Build files:** ones that end by themselves, ones that reach each limit, ones with no rules, ones that fail when built, and invalid ones. The invalid ones include limits below 1 and undefined variables.
    - **`maxStates`:** not set, 1, 99, 100, 101, 999, 1000 and 1001; refused: -1 and 0. **`maxDepth`:** not set, 1, 49, 50 and 51; refused: -1 and 0.
23. For each file, the helper must know what tests need to compare, such as the number of states and whether the file is valid. As in the existing `MachineFile`, these facts must come from the file itself or be written by hand, and not from the product code that is being tested.
24. Walks must mostly use machines of up to 100 states, to keep them short. At most one step in a walk may use a larger one.

### 4.5 Helpers and Page Objects

25. Page objects must be added for the parts of the page that have none: the graph area, the state detail panel, the build file panel, the Filter dialog, the Save As menu and its two dialogs.
26. Helpers must be added for the user's tasks: loading files, building, switching views, filtering, exploring the graph and saving. Another helper must read saved files so that tests can compare their content.
27. The rules in the UI Test Design must hold. In particular, page objects and helpers must contain no assertions, and element IDs must come only from `UiElementIds`.
28. To click a state, a test must click its real position on the page, as given by the test hook. If the position is off the screen or under a control, the helper must first use **Fit** or choose another state.
29. To save, tests must use the browser download that the viewer falls back to when a page cannot open a save dialog. Playwright cannot operate the system's save dialog, so the tests must remove `window.showSaveFilePicker` before the page loads. To cover the other path, one simple test must replace that function with a stand-in and check that cancelling saves nothing.
30. To start a walk with a command-line file, the test must load it with `ViewerSession.TryLoadStartupModel` before starting the viewer. Tests run the viewer in the test process, so they do not go through its command line.

### 4.6 Oracles

31. The oracles in section 5 must be implemented, each with its ID, level and description.
32. Each oracle must have one of two levels:
    - **Fail:** the rule must never be broken. A violation fails the test.
    - **Investigate:** the rule should hold, but there may be a good reason when it does not. A violation is reported and does not fail the test.
33. Each oracle must have one of three times to run:
    - **After each step:** cheap checks, run after every action.
    - **At the end:** more expensive checks, run once at the end of every test, simple or complex.
    - **Where suited:** checks that need a certain situation, such as an active filter. The tests or walks that create it run them.
34. An oracle must return its findings and contain no assertions. The base class of the suite decides whether the test fails. This keeps assertions out of helpers, as the UI Test Design requires.
35. After a Fail finding, a walk must take no more steps, because later results are not reliable. It must still save its report. After an Investigate finding, the walk must continue.
36. If a check cannot be made, for example because the test hook does not answer, that must be a Fail finding. It must never count as a pass.
37. Checks must wait until the page is idle, as reported by the test hook, and must not use fixed delays.
38. Adding an oracle that runs after each step or at the end must not require a change in any test.

### 4.7 Reports

39. Each finding must record:
    - the oracle's ID, level and description
    - what was expected and what was seen
    - the test, the seed and the command that replays it
    - the path so far, as node IDs with the inputs used
    - the viewer log entries and browser messages since the previous step
    - the path of the Playwright trace
40. Findings must be written to the test output, and to one file for each test in the folder `ui-findings`, next to `ui-traces`.
41. A test with Investigate findings and no Fail findings must pass, and its output must say so clearly, for example: `PASSED WITH 2 FINDINGS TO INVESTIGATE`.
42. At the end of a run, a summary file `ui-findings/summary.md` must list all findings, grouped by oracle, Fail before Investigate. It must also be written when there are no findings, and must then say so.
43. The summary must show the coverage of each flowchart: how many of its arrows were taken, and which were not. Low coverage must not fail the run, because walks are random.

### 4.8 Changes to the Viewer: Test Hook

44. The page must offer one function that returns the drawn graph, `window.stateMakerViewer.getDrawnGraph()`. It must return:
    - **For each node:** its ID, whether it is a state or a rule, its label, its position and size on the page, and whether it is drawn as the start, as a match (red, bold) or as selected
    - **For each arrow:** its ID, source, target and label
    - **For the view:** the zoom level and position, and whether the page is idle (no request running and nothing left to draw)
45. The values must come from the graph library's drawn elements and their current styles, and not from the last answer of the server. Otherwise the tests could not find drawing faults.
46. The hook must be read-only. It must return copies, and nothing a caller does with them may change the page.
47. The hook must not change how the viewer looks or behaves for users.

### 4.9 Changes to the Viewer: Logging

48. The viewer server must log each of these with the standard .NET logging that it already uses:

    | Event | Level | Must include |
    |---|---|---|
    | Machine, build file or filter loaded | Information | Kind, file name, number of states or rules |
    | Build finished | Information | File name, states, transitions, duration, limits reached |
    | View or display mode changed, filter cleared | Information | New value |
    | Mermaid or JSON file created | Information | Format, suggested name, number of states |
    | A file, build or request was refused | Warning | Operation, file name, reason |
    | Any unexpected exception | Error | Operation and full exception |

49. The difference between Warning and Error matters to the oracles. Something the user can cause with a bad file is a **Warning**. Only faults in the viewer are an **Error**.
50. JPG files are made in the browser, so the server cannot log them. The page must write a message to the browser console when a JPG is saved, and an error when it cannot be.
51. Log entries must not contain file contents or variable values.
52. `ViewerHost` must collect the log entries of each test, so that oracles can read them. Entries of tests that run at the same time must not mix.

### 4.10 Documentation

53. `docs/test/ui-test-design.md` must describe the suite: how to run it, how to replay a seed, how to read the reports, and how to add an oracle or change a flowchart.
54. `docs/architecture/viewer-architecture.md` must describe the test hook and the logging.

### 4.11 Changes to the Viewer: Checks on Build Files

55. The viewer must refuse a build file with a limit below 1 or with an undefined variable in a rule, as requirements 4a to 4c of [prd-ui-load-build.md](./prd-ui-load-build.md) say.
56. `samples/simple-build.json` must be corrected, because it has an undefined variable. All other valid sample files must still load.
57. The stories document and `docs/statemaker-viewer-usage.md` must be updated to match.

## 5. Proposed Oracles

In these tables, "machine" means the whole loaded machine, and "visible" means what the filter leaves on screen.

### 5.1 After each step

| ID | Rule | Level |
|---|---|---|
| A-01 | The viewer log has no entry of level Error or higher | Fail |
| A-02 | The page has no uncaught JavaScript exception | Fail |
| A-03 | The browser console has no error, except the one a browser writes when a request is refused as expected | Fail |
| A-04 | No request gets a server error (5xx). A request is refused (4xx) only when the step used an input that must be refused | Fail |
| A-05 | The drawn graph has the same states and transitions as the server's graph: none missing, none extra, none twice | Fail |
| A-06 | The numbers in the status line equal the numbers drawn, and visible is never more than total | Fail |
| A-07 | At most one state is drawn as the start, and it is the machine's starting state | Fail |
| A-08 | Build, Filter, Save As, Rules and Machine are enabled or disabled as the stories document says for what is loaded and which view is active | Fail |
| A-09 | When something is loaded, exactly one of Rules and Machine is active | Fail |
| A-10 | States are red and bold only in Emphasize and both Show only modes. In those modes, exactly the visible matches are | Fail |
| A-11 | An open detail panel belongs to a state that is visible and selected. It is never open in the Rules view | Fail |
| A-12 | The build file panel is open in the Rules view, and only there | Fail |
| A-13 | A refused file or failed build shows a message, and changes nothing that was loaded, filtered or shown | Fail |
| A-14 | Only a successful load or build changes the machine. Filtering, exploring, switching views and saving never do | Fail |
| A-15 | A built machine never has more than 1000 states | Fail |
| A-16 | An empty graph area always has a message that explains it | Fail |
| A-17 | The page becomes idle within 30 seconds, and "Building…" does not stay on screen | Fail |
| A-18 | The viewer log has no Warning, except for a step that used an input that must be refused | Investigate |
| A-19 | No text on the page contains `undefined`, `NaN` or `[object Object]`, unless the loaded file does | Investigate |
| A-20 | After **Fit**, the whole graph is on screen. After a load, a build, a switch of view or a change of filter or display mode, it is too, unless it would fit only at a zoom below 0.25. Then the zoom is 0.25, the start state is on screen (or the topmost visible state, or the first rule), and the note "Graph is larger than the screen" is shown | Fail |
| A-21 | After an automatic layout, no two states or rules overlap | Fail |
| A-22 | A step that does not build takes less than 5 seconds for a machine of up to 100 states | Investigate |
| A-23 | The loaded file, filter, display mode and active view shown on the page are the ones that the actions so far should give. For example, no filter is loaded after a new machine is loaded | Fail |

### 5.2 At the end of every test

These run in the order shown, because the last ones replace what is loaded. An oracle that needs something that is not loaded does not apply and is skipped. The report says which ones were skipped.

| ID | Rule | Level |
|---|---|---|
| E-01 | **Refresh:** after the page is refreshed, the build file, machine, filter, display mode and active view are the same | Fail |
| E-02 | **Views:** after a switch to Rules and back, the same states, transitions and emphasis are drawn | Fail |
| E-03 | **Filter off:** Show all items shows the machine exactly as it was loaded or built, with no emphasis and no attributes from the filter | Fail |
| E-04 | **Save and reload:** the machine saved as Full Machine and opened with Load Model has the same states, variables, transitions and starting state | Fail |
| E-05 | **Same picture:** after E-04, the reloaded machine is also drawn in the same positions as a fresh drawing of the original | Investigate |
| E-06 | **Still working:** after everything else, a known valid machine file can be loaded and is shown correctly | Fail |

E-04 implements the rule from the requirements: *any machine built from a build definition can be saved and reloaded and will appear exactly the same.* It applies to loaded machines too. The file name, the build file and the message about a build limit are not part of the machine, and are expected to differ after the reload.

### 5.3 Where suited

| ID | Rule | When | Level |
|---|---|---|---|
| S-01 | Building the same build file twice gives the same machine | A build | Fail |
| S-02 | A built machine equals the one that the `StateMaker` library builds with the same limits | A build | Fail |
| S-03 | If the build shows no limit message, building again with higher limits gives the same machine | A build that is below 1000 states and has no message | Fail |
| S-04 | If the build shows a limit message, building again with that limit raised gives a machine with more states or transitions | A build with a message, where the limit can be raised | Investigate |
| S-05 | The states in Shortest path are a subset of those in All paths | A filter | Fail |
| S-06 | The visible states in Hide, together with the matches, are all states of the machine, and no state is in both | A filter | Fail |
| S-07 | The matched count is the same in every mode that uses the filter | A filter | Fail |
| S-08 | All paths shows the same states as the library's `PathFilter`, which the console `filter` command uses | A filter | Fail |
| S-09 | Changing the mode and changing it back shows the same graph | A filter | Fail |
| S-10 | Clear filter and Show all items show the same states, transitions and variables | A filter | Fail |
| S-11 | A Mermaid file has exactly the visible states and transitions, and emphasizes the same states as the screen | A Mermaid save | Fail |
| S-12 | A file of visible states, when loaded, shows exactly the states and transitions that were visible | A JSON save of visible states | Fail |
| S-13 | Zooming and panning do not change what a Mermaid or JSON file contains | A save | Fail |
| S-14 | A JPG opens as an image, is not blank, and is about twice as wide and high at 2× as at 1× | A JPG save | Fail |
| S-15 | Saving, or cancelling a save, changes nothing on screen | A save | Fail |
| S-16 | The suggested name of a file saved from a built machine is never the name of its build file | A save of a built machine | Fail |
| S-17 | The Rules view has one rectangle per rule, in file order, with the text exactly as in the file | A build file | Fail |

S-02 and S-08 compare the viewer with the library that it uses. They find faults in the viewer, but not faults in the library, which `StateMaker.Tests` covers.

## 6. Non-Goals (Out of Scope)

- **Scheduling:** Running the suite nightly or at other set times will be handled separately. So will running it in CI.
- **Guaranteed coverage:** Walks are random, so one run need not take every arrow. The summary shows what was missed.
- **Fixing faults:** Faults that the suite finds in the viewer are handled as separate work.
- **The viewer's command line:** `--port`, `--no-browser`, exit codes and the usage message are not covered, because the tests start the viewer in the test process.
- **Other browsers:** The suite runs in Chromium only.
- **Screenshot comparison:** Appearance is checked through the test hook, not by comparing images.
- **Performance testing:** A-22 only points out steps that are unusually slow.
- **Shortening a failing walk:** Finding the shortest path that still fails is done by hand.
- **New viewer features:** Only the test hook, the logging, and the checks on build files (section 4.11) are added.

## 7. Design Considerations

### Example output

```text
C3 Filter walk, seed 48213
  C3/A1: Open the Filter screen
  C3/A2: Choose a filter file
    - filter_cart_fish.json, expected to be accepted
  C3/A6: Hide the matching states
  C3/D6: Apply
  Check the oracles
    - INVESTIGATE A-22: the page was busy for 5.1 seconds, and the limit is 5
  ...
PASSED WITH 1 FINDING TO INVESTIGATE
Replay with:
  $env:STATEMAKER_RICH_UI = "1"; $env:STATEMAKER_RICH_UI_SEED = "48213"
  dotnet test src/StateMaker.UITests --filter "FullyQualifiedName~FilterWalk"
```

### Where things go

| Folder in `src/StateMaker.UITests` | New contents |
|---|---|
| `Tests/RichStories/` | Simple story tests, walk tests, and the base class of the suite |
| `Helpers/` | User tasks, test data, saved files, oracles, and the flowchart descriptions and walker |
| `PageObjects/` | Graph area, panels, dialogs and the Save As menu |
| `Infrastructure/` | Log collection, findings and reports |

## 8. Technical Considerations

- **Build on what exists:** Use `ViewerUITest`, `ViewerHost`, `StepLog` and `ViewerPage`. Extend them only where needed, and keep `LoadMachineTests` working.
- **Skipping unless asked:** The installed version of xUnit (2.8) cannot skip a test while it runs. Use attributes derived from `Fact` and `Theory` that set `Skip` when the environment variable is missing.
- **Seeds:** Give each walk its own `new Random(seed)`, and use it for every choice. Never use `Random.Shared`.
- **Known session:** To know which steps are possible and which outcome to expect, the walker needs a small record of the session: what is loaded, whether a filter is active, and which view is shown. Keep it small. It should not become a second implementation of the viewer.
- **Refused requests in the console:** Chromium writes a console error for every response with a 4xx status. A-03 must allow these when A-04 expects the refusal.
- **Reading the machine:** `GET /api/graph` gives what the server shows. `GET /api/export/json?scope=full` gives the whole machine whatever the filter, and helps with A-14. It returns 400 when no machine is loaded, so call it only when one is. Calls made by the tests must not be counted by the oracles that look at logs and requests.
- **Logging level:** `Program.CreateApp` sets the lowest level to Warning. The viewer's own messages need Information, while those of ASP.NET should stay at Warning.
- **The hook and the graph library:** `viewer.js` keeps its Cytoscape object private. The hook should convert what is needed to plain data, and must not expose the object itself.
- **Moved states:** A user can drag states. E-05 must compare with a fresh drawing of the original, which loading the file again gives.
- **Implementation order:** Each step should give something that runs:
  1. The checks on build files, the test hook and the logging in the viewer, with tests in `StateMaker.Tests` where no browser is needed.
  2. The new page objects and helpers, and the simple story tests.
  3. Findings, reports and the oracles that run after each step and at the end. Apply them to the simple tests.
  4. The walker, with the Filter walk (`C3`) first.
  5. The other cluster walks, the session walk and the oracles in section 5.3.
  6. The coverage summary and the documentation.

## 9. Success Metrics

- Each of the 17 stories has at least one simple test, and each of the 5 clusters has a walk test.
- `dotnet test src/StateMaker.UITests` without the environment variable skips every test of the suite, and still runs the existing tests.
- Running a walk twice with the same seed logs the same path and the same inputs.
- **The oracles find faults:** for at least five faults put into the viewer on purpose, one at a time, the suite reports a finding from the expected oracle. Examples are not drawing one transition, keeping the filter after a load, and leaving a variable out of a saved file. These faults are not committed.
- Ten runs in a row with the default settings have no failure that is caused by the tests themselves, such as bad timing.
- With the default settings, the suite finishes in 15 minutes or less on a developer's computer.
- Over ten runs with the default settings, the walks together take every arrow that the tests are able to take.
- All existing tests continue to pass.

## 10. Open Questions

1. **What should `maxStates` or `maxDepth` of zero or less do?** The viewer accepts such values and builds only the starting state. The build PRD did not say what is right.
answer: both values should be treated as an error if less than 1. Update product requirements to indicate. *(Done: section 4.11, and requirement 4a of the build PRD.)*


2. **Should a build rule that uses an undefined variable be reported?** Today the rule never applies and nothing is said, while the same mistake in a filter is an error.
answer: a build rule that uses an undefined variable should be reported on load as having an error. Update product requirements to indicate. *(Done: section 4.11, and requirement 4b of the build PRD.)*

3. **Should users see the new Information entries in the viewer's console?** This PRD assumes yes, because the viewer has no log file and the entries help when a user reports a problem. If the console should stay quiet, only Warning and Error would be shown there, and the tests would still collect everything.
answer: yes - the viewer is a web application, so the console would only be visible to operations

4. **Are the levels in section 5 right?** The levels are a proposal. The ones to look at first are A-20, A-21 and E-05, which could become Fail once they have proven reliable.
answer: raise A-20, A-21 and S-14 to Fail. The others keep their levels. *(Done: section 5, after the ten runs in `tasks-rich-ui-tests.md`.)*

5. **Are the default sizes right?** 5 walks of up to 30 steps for each of the 6 walk tests is an estimate. It should be checked against the 15-minute target once the first walks run.
answer: deferring answer for now