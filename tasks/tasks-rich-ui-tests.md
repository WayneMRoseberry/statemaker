# Tasks: Rich UI Test Suite for the Viewer

Source PRD: [prd-rich-ui-tests.md](prd-rich-ui-tests.md)

## Relevant Files

### Viewer: `src/StateMaker.Viewer/`

- `BuildFile.cs` - Refuse limits below 1 and undefined variables when a build file is read.
- `Program.cs` - Set the log levels, and log what was done, refused requests and unexpected exceptions.
- `ViewerLog.cs` - New. The messages that the viewer logs.
- `ViewerSession.cs` - Comment only.
- `wwwroot/js/viewer.js` - Add the test hook and the console messages for JPG files.

### Samples

- `samples/simple-build.json` - Correct the undefined variable `blueai`.

### Viewer tests: `src/StateMaker.Tests/`

- `ViewerBuildTests.cs` - The new checks on build files.
- `ViewerHttpTests.cs` - The new checks through the endpoint.
- `ViewerBuildConsistencyTests.cs` - No change expected. Shows that every sample build file still loads.
- `ViewerLoggingTests.cs` - New. What is logged, at which level, and what must not be logged.

### UI tests: `src/StateMaker.UITests/`

- `StateMaker.UITests.csproj` - Copy the sample files and the stories document to the output, and refer to `StateMaker.Console`.
- `Infrastructure/ViewerHost.cs` - Collect log entries, and start with a command-line file.
- `Infrastructure/ViewerUITest.cs` - Small extension points for the new base class, and starting the viewer with a file.
- `Infrastructure/RichSuiteSettings.cs` - New. Reads and checks the environment variables.
- `Infrastructure/RichFactAttribute.cs`, `RichTheoryAttribute.cs` - New. Skip the suite unless it is asked for.
- `Infrastructure/RecordedEntries.cs` - New. A list of entries that can return those since a given moment.
- `Infrastructure/ImageReader.cs` - New. Reads JPG files with the browser.
- `Infrastructure/LogCollector.cs` - New. Keeps the viewer's log entries of one test.
- `Infrastructure/BrowserMonitor.cs` - New. Keeps console messages, page exceptions, refused requests and saved files of one test.
- `Infrastructure/Finding.cs`, `FindingsReport.cs` - New. One violation, and the files for a test and a run.
- `Infrastructure/ResponseTimer.cs` - New. Measures in the page how long the viewer takes to respond, for A-22.
- `PageObjects/PageSnapshot.cs` - New. Everything on the page that the oracles look at, read at one moment.
- `PageObjects/GraphArea.cs`, `DetailPanel.cs`, `BuildPanel.cs`, `FilterDialog.cs`, `SaveMenu.cs` - New. The parts of the page.
- `PageObjects/DrawnGraph.cs`, `ValueList.cs` - New. What the test hook returns, and the lists in the side panels.
- `Helpers/MachineContent.cs`, `MachineFile.cs` - What a machine file contains, and the pool of machine files. The first is new.
- `Helpers/BuildFileData.cs`, `FilterFileData.cs`, `TestFiles.cs` - New. Test data, the facts about it, and temporary files.
- `Helpers/ViewerHelper.cs`, `FilterHelper.cs`, `GraphHelper.cs`, `SaveHelper.cs` - What a user does. All but the first are new.
- `Helpers/UserSteps.cs` - New. What a user did, and the one place through which all helpers do it, so that the oracles can run after each step.
- `Helpers/JpgSize.cs` - New. Works out whether the viewer must refuse a JPG because of its size.
- `Helpers/ConsoleCommand.cs` - New. Runs `statemaker.console` on a file that the viewer saved.
- `Helpers/SavedFiles.cs` - New. Reads saved machine, Mermaid and JPG files.
- `Helpers/Oracles/` - New. The oracle type, the list of all oracles (`OracleList.cs`), the runner, the session record, and the oracles of PRD 5.1, 5.2 and 5.3. `OtherViewer.cs` is the second viewer, for oracles that must not change the one under test.
- `Helpers/Walks/` - New. The flowchart descriptions (`Flowcharts.cs`), the reader of the stories document, the walker, and a guide for each flowchart, which connects it to the helpers. `WalkTools.cs` is what the guides work with, `WalkFiles.cs` chooses the files of a walk, and `SideSteps.cs` holds what a user does on the way.
- `Tests/RichStories/RichUITest.cs` - New. Base class of the suite.
- `Tests/RichStories/SuiteSetupTests.cs` - New. Shows that the parts of the suite work together.
- `Tests/Support/` - New. Tests of the settings, the test data, the oracles and the reports. They need no browser and always run.
- `Tests/RichStories/LoadingStoriesTests.cs`, `ExploringStoriesTests.cs`, `FilteringStoriesTests.cs`, `BuildingStoriesTests.cs`, `SavingStoriesTests.cs` - New. Simple tests for `VM-01` to `VM-09` and `LB-01` to `LB-08`, one class for each of the tasks 4.1 to 4.5.
- `Tests/Support/FlowchartTests.cs`, `WalkerTests.cs` - New. Compare the flowcharts in code with the stories document, and test the walker. They need no browser and always run. The first compares all flowcharts in `Flowcharts.All`.
- `Tests/RichStories/WalkTests.cs` - New. The walk tests: one for each of `C1` to `C5`, and the session walk.

### Documentation

- `src/StateMaker.UITests/docs/view-build-ui-stories.md` - The new checks on build files.
- `docs/statemaker-viewer-usage.md` - The new checks on build files.
- `docs/architecture/viewer-architecture.md` - The checks, the test hook and the logging.
- `docs/test/ui-test-design.md` - How to run, watch, read and extend the suite.
- `README.md` - How to run and watch the suite.

### Notes

- Read [UI Test Design](../docs/test/ui-test-design.md) first. Page objects and helpers contain no assertions, and element IDs come only from `UiElementIds`.
- "PRD 12" means requirement 12 of the source PRD. "Build PRD 4a" means requirement 4a of [prd-ui-load-build.md](prd-ui-load-build.md). IDs such as A-05 are the oracles in section 5 of the source PRD.
- Run the viewer tests, which need no browser, with `dotnet test src/StateMaker.Tests --filter "FullyQualifiedName~Viewer"`.
- Run the rich suite with:

    ```powershell
    $env:STATEMAKER_RICH_UI = "1"
    dotnet test src/StateMaker.UITests --filter "Suite=RichStories" --logger "console;verbosity=detailed"
    ```

- Warnings are errors in every project. CI also requires 80% line coverage from `StateMaker.Tests`.
- If a test finds a fault in the viewer, do not change the test to hide it, and do not fix the viewer as part of these tasks. Write the fault down and report it (PRD section 6).
- The file names above are suggestions. If you choose others, update this list.

## Findings to Inspect

An oracle is believed until a person has inspected its finding. Do not relax an oracle to make a finding go away.

| Oracle | Found by | What was seen | Status |
|---|---|---|---|
| A-20 (Investigate) | `LB06_ViewerMaximum_IsReported` | A machine of 1000 states in a chain does not fit on the screen after a build or a load: about 890 of the 1000 states are outside the graph area. The viewer is at its smallest zoom level, 0.05, so **Fit** cannot show the whole graph either. | Closed. Inspected: a real fault. The viewer was corrected (viewer PRD, 25 to 26b; `tasks-large-graph-fit.md`), and the oracle checks the new rule. No findings in the full run since. |
| A-22 (Investigate) | Several simple tests | Steps took 5 to 11.5 seconds. The traces of two of them showed that most of the time was Playwright and its trace recording, so the oracle now measures only how long the page is busy. No findings since. | Closed. The change to the oracle was confirmed by the product owner. |
| None: the walk itself failed | `SaveWalk`, seed 909840727, run 5 of 10 | The JPG dialog remembers the last scale until the page is refreshed. The walk saved at 1×, opened the dialog again and did not choose a scale. The stories document says that this gives 2×, which is too large for this machine and must be refused. The viewer saved at 1× instead. The viewer PRD says "The default is 2×" (40a), but not whether that is so each time. The JSON dialog does go back to its default each time. | Closed. The product owner decided: 2× every time. A real fault. The viewer was corrected (viewer PRD, 40a), and a simple test checks it. The test and the walk with this seed fail on the old viewer and pass on the new one. |
| A-22 (Investigate) | `SaveWalk`, seed 1444285312, run 5 of 10 | Opening the empty viewer kept the page busy for 5.1 seconds. The limit is 5. | **Open.** Seen once in ten runs. Probably the busy computer: the failed walk above ran in the same run. |

## Planted Faults

Results of 8.1. Each fault was put, alone, into a copy of the viewer outside the repository. None was in the repository at any time. Each ran with one simple test and 2 walks, unless the table says otherwise.

| Fault | Expected | Found by |
|---|---|---|
| The last transition is not drawn | A-05 | A-05 and A-06, in the simple test and both walks |
| A new machine keeps the old filter | A-23 | A-23, in the simple test and both walks. Also A-10 |
| A variable is missing from every JSON file the server creates | E-04 | A-14 and S-02, before E-04 was reached |
| A variable is lost in the page, while it saves the file | E-04 | S-13, in the simple test and 4 of 6 walks. It checks each saved file, so it stops the test at the save that E-04 makes |
| Matches have no red border | A-10 | A-10, in the simple test and 1 of 2 walks |
| The endpoint for the display mode throws for Hide | A-01, A-04 | A-01 and A-04, in the simple test and 4 of 6 walks. Also A-03, A-05, A-10 and A-20 |
| The session, which the second viewer uses too, throws for Hide | A-01, A-04 | S-06 and S-07, when the filter was loaded and before the user chose Hide |
| The start state looks like any other | A-07 | A-07, in the simple test and both walks |
| **Filter** can be used in the Rules view | A-08 | A-08, in the simple test and both walks |
| Clicking a state while another is open throws in the page | A-02 | A-02, in the simple test. The 2 walks did not do this |
| **Fit** zooms in 3 times too far | A-20 | A-20, in the simple test and all 6 walks |
| States are too close together | A-21 | A-21, in the simple test and both walks |
| A refused filter removes the loaded one | A-13 or A-23 | A-23 and A-05, in 5 of 7 cases of the simple test and 1 of 4 session walks of 60 steps. The other 2 cases do not reach the fault. 8 Filter walks did not refuse a filter while another was loaded |
| A build goes one level too deep | S-02 | S-02, in the simple test and 1 of 2 walks |
| The message about a limit is missing | S-03 | S-03, in the simple test and both walks |
| A Mermaid file has no emphasis | S-11 | S-11, in the simple test. The 2 walks did not save one with matches |
| A JPG has the size of 1× at every scale | S-14 | S-14, in 1 of 6 walks. In the simple test, its own check failed first |
| A saved file has the name of the build file | S-16 | S-16, in the simple test and 1 of 2 walks |
| The rules are in the reverse order | S-17 | S-17, in the simple test. Most build files have one rule, so the 2 walks did not show it |

**Missed:** **Fit** moves the graph 400 pixels to the right. No oracle reported it, because a narrow graph is then still on the screen, and A-20 asks for no more. The simple test for **Fit** (`VM07`) did find it.

What this shows:

- Every fault was found by an oracle, a simple test, or both. A few walks alone do not find everything: several of the faults need a combination of steps that is not in every walk.
- The oracles overlap, so the first one to report a fault is often not the one that describes it best. Read all findings of a test.
- E-04 never reported a fault itself, because other oracles see the same faults earlier. It is a second line of defence.

## Ten Runs

Results of 8.3 to 8.7: ten runs, one after another, with the default settings, on a computer with 4 cores and 16 GB of memory that was also used for other work. Each run had 134 tests, 30 of them walks.

| | Result |
|---|---|
| Failures (8.3) | 1 in 1,340 tests: `SaveWalk`, run 5. It was a fault in the viewer, and not in the tests. See the JPG scale in "Findings to Inspect" |
| Coverage (8.4) | Every arrow was taken except one: `C6` to `Z` in `C3`, the end of the walk after a filter that leaves nothing on screen. `C6` was reached in only 2 runs. The Filter walk now aims for it 1 time in 4, and the arrow was taken in the next walks. No arrow had to be listed as one that no test can take |
| Time (8.5) | 12.6 to 15.2 minutes, 13.4 on average. One run of the ten was over the target of 15 |
| Investigate findings (8.6) | 1, from A-22 |

**Proposal for the default sizes (PRD open question 5):** keep 5 walks of 30 steps. The average is below the target, and the run over it was probably slowed by other work on the computer.

**Levels (PRD open question 4).** The product owner accepted the proposal to raise A-20, A-21 and S-14, and they are now Fail. The ten runs were done with the earlier levels:

| Oracle | In the ten runs | Now | Why |
|---|---|---|---|
| A-20 | Investigate | Fail | No false findings in ten runs, and it found a planted fault in every test that could show it |
| A-21 | Investigate | Fail | The same |
| S-14 | Investigate | Fail | No false findings in ten runs, and it found a planted fault. Its rule allows for rounding |
| E-05 | Investigate | Investigate | No false findings, but it has not been tried with a planted fault |
| A-22 | Investigate | Investigate | It depends on how busy the computer is, as the one finding shows |
| A-18, A-19, S-04 | Investigate | Investigate | No findings, and not tried with a planted fault |

## Instructions for Completing Tasks

**IMPORTANT:** As you complete each task, you must check it off in this markdown file by changing `- [ ]` to `- [x]`. This helps track progress and ensures you don't skip any steps.

Example:
- `- [ ] 1.1 Read file` → `- [x] 1.1 Read file` (after completing)

Update the file after completing each sub-task, not just after completing an entire parent task.

## Tasks

- [x] 0.0 Create feature branch
  - [x] 0.1 Use the existing branch `tests/rich-ui-test-behavior`. Check that it is checked out and up to date with `main`.

- [x] 1.0 Refuse build files with limits below 1 or undefined variables (PRD 4.11)
  - [x] 1.1 Correct `samples/simple-build.json`: change `"ui": "blueai"` to `"ui": "'blueai'"` (PRD 56). Do this first, because the file will not load after 1.3.
  - [x] 1.2 In `BuildFile.Parse`, refuse a `maxStates` or `maxDepth` that is set and is less than 1. Name the setting and its value in the message (Build PRD 4a).
  - [x] 1.3 In `BuildFile.Parse`, refuse a rule whose condition or transformation uses an undefined variable (Build PRD 4b). A variable is defined if it is in `initialState`, or if **any** rule in the file sets it. Names are case-sensitive.
  - [x] 1.4 Get the variable names with NCalc's `Expression.GetParameterNames()`, not with a search in the text. The viewer gets NCalc through the `StateMaker` library. A search would mistake text in quotes and function names for variables. Skip an expression with invalid syntax; the build reports it, as today.
  - [x] 1.5 Name the rule, the expression and the variable in the message, and suggest single quotes (Build PRD 4b).
  - [x] 1.6 Keep both checks in the viewer project. Do not change `BuildDefinitionLoader` or `BuilderConfig`, which the console uses (Build PRD 4c).
  - [x] 1.7 Add tests to `ViewerBuildTests` for limits: -1 and 0 are refused and 1 is accepted, for each setting.
  - [x] 1.8 Add tests to `ViewerBuildTests` for variables: undefined in a condition; undefined in a transformation; set only by a **later** rule (accepted); a different letter case (refused); a name inside quotes (accepted); invalid syntax (loads, and fails when built).
  - [x] 1.9 Check in these tests that a refused file keeps the previous machine, filter and build file. Add one refused file to `ViewerHttpTests`: status 400 with the message.
  - [x] 1.10 Run `ViewerBuildConsistencyTests` to confirm that all sample build files still load.
  - [x] 1.11 Update the stories document (PRD 57): the rows for the limits and expressions in F2 and the sentence below that table, the examples of `LB-01`, and rows 1 and 2 of its section 7, which are now decided.
  - [x] 1.12 Update `docs/statemaker-viewer-usage.md`: the new errors, in "Build Limits" and "Troubleshooting".

- [x] 2.0 Add the test hook and the logging to the viewer (PRD 4.8, 4.9)
  - [x] 2.1 In `Program.CreateApp`, let the viewer's own messages through from Information, and keep those of ASP.NET at Warning. Information entries must appear in the console.
  - [x] 2.2 Log loads, builds, changes of view and mode, clearing a filter, and exports at Information, with the details listed in PRD 48.
  - [x] 2.3 Log refused files, builds and requests at Warning, with the operation, file name and reason. A command-line file that cannot be loaded is also a Warning.
  - [x] 2.4 Log unexpected exceptions at Error with the full exception. Make sure that each one gives **one** Error entry, because ASP.NET may log it too.
  - [x] 2.5 Check that no entry contains file contents or variable values (PRD 51). Reasons can quote a part of the file, such as an expression in an error message. Use the same text that the user sees, and add nothing to it.
  - [x] 2.6 Create `ViewerLoggingTests`: one test for each row of the table in PRD 48, and one that searches all entries for a variable value that is unique to the loaded file.
  - [x] 2.7 In `viewer.js`, write a console message when a JPG is saved, and a console error when it cannot be (PRD 50). An image that is refused because of its size, and a cancelled save, are not errors.
  - [x] 2.8 Track in `viewer.js` whether the page is idle: no request is running, nothing is left to draw, and the first graph has been drawn.
  - [x] 2.9 Add `window.stateMakerViewer.getDrawnGraph()` with the content listed in PRD 44. Give positions in page coordinates, so that a test can click them: add the position of the graph area to the library's rendered positions.
  - [x] 2.10 Read the appearance from the drawn styles (outline color and width, font weight), not from CSS classes or the server's data (PRD 45). Return only plain copies (PRD 46).
  - [x] 2.11 Handle a match that is also selected: it keeps its red border and bold label, and gets a blue ring around it. Report the border, the label and the selection separately, so that A-10 can check each one.
  - [x] 2.12 Manual check: call the hook in the browser's developer tools in both views, with a filter, and with a state selected. Change the returned object and check that the page does not change.
  - [x] 2.13 Describe the checks on build files, the hook and the logging in `docs/architecture/viewer-architecture.md` (PRD 54).

- [x] 3.0 Set up the on-demand suite, with its test data, page objects and helpers (PRD 4.1, 4.4, 4.5)
  - [x] 3.1 Create `RichSuiteSettings` for the environment variables in PRD 3 and 16, with their defaults. An invalid value must fail the tests with a message that names the variable, its value and what is allowed.
  - [x] 3.2 Create the attributes `RichFact` and `RichTheory`. They set `Skip`, with the reason and how to run the suite, unless `STATEMAKER_RICH_UI` is `1` (PRD 3).
  - [x] 3.3 Create the base class `RichUITest`, derived from `ViewerUITest`, with the trait `Suite=RichStories` (PRD 2). Remove `window.showSaveFilePicker` with an init script before the page loads (PRD 29), and let a test replace it instead.
  - [x] 3.4 Extend `ViewerHost` to collect the log entries of its own viewer in a `LogCollector` (PRD 52), and to load a command-line file with `TryLoadStartupModel` before it starts (PRD 30).
  - [x] 3.5 Create `BrowserMonitor`. It keeps console messages, uncaught exceptions and responses with status 400 or higher, and can return those since a given moment.
  - [x] 3.6 Copy the files that are needed from `sampledata` and `samples` to the output (PRD 20).
  - [x] 3.7 Create `TestFiles`, which writes files to a temporary folder and deletes the folder after the test (PRD 21). It must be able to make a build file with chosen limits, one with each fault, one with a custom rule, and one that builds exactly 100 states.
  - [x] 3.8 Create the pools of machine, build and filter files with the values in PRD 22. Record for each file whether it is valid and the facts that tests compare. Read these from the JSON or write them by hand; never get them from the product (PRD 23). Mark machines with more than 100 states as large (PRD 24).
  - [x] 3.9 Create the page object `GraphArea`: read the hook, wait until the page is idle, click at a position, turn the wheel, drag, and use the zoom buttons. The wait must end with a clear error after 30 seconds.
  - [x] 3.10 Create page objects for the state detail panel, the build file panel, the Filter dialog, and the Save As menu with its two dialogs (PRD 25). Extend `ViewerPage` with Load Build, Build, the view buttons and page refresh.
  - [x] 3.11 Create the helpers for the user's tasks (PRD 26). `GraphHelper` must click a state at its real position. If the position is off the screen, under a control or covered by another state, it must use **Fit** first, or report that the state cannot be clicked (PRD 28).
  - [x] 3.12 Create `SavedFiles` to read a saved machine file, a Mermaid file (states, transitions, start, emphasis) and a JPG (size, and whether it is blank). Do not use the product's code for this. Look for a way to read JPG files without a new package first, for example by loading the image in the browser.
  - [x] 3.13 Write one small test with `RichFact` that loads a machine, clicks a state and saves a file, to prove that the parts work together.
  - [x] 3.14 Check the ways to run (PRD 3 to 5): without the variable, the new test is skipped and `LoadMachineTests` passes; with it and the filter, only the new test runs. Confirm that `ci.yml` does not set the variable.

- [x] 4.0 Write a simple test for each of the 17 stories (PRD 4.2)
  - [x] 4.1 Write tests for loading: `VM-01` (from the command line and from the menu), `VM-09`, and `LB-01` (valid, each fault, custom rule).
  - [x] 4.2 Write tests for exploring: `VM-02` (open, change, and close in each of the three ways), `VM-07`, `LB-02`, `LB-03`, and `LB-05` (the table of buttons, and a page refresh).
  - [x] 4.3 Write tests for filtering: `VM-03`, `VM-04`, `VM-05` and `VM-06`. Use the results table under F3 in the stories document as the data of a theory.
  - [x] 4.4 Write tests for building: `LB-04`, and `LB-06` with each kind of limit message and with a complete machine of exactly 100 states.
  - [x] 4.5 Write tests for saving: `VM-08`, `LB-07` and `LB-08`, including the suggested names.
  - [x] 4.6 Write the test that replaces `showSaveFilePicker` with a stand-in, cancels, and checks that nothing is saved and no error is shown (PRD 29).
  - [x] 4.7 Check that the name or purpose of every test has its story ID (PRD 8), that all 17 are present (PRD 7), and that exact values are compared where the stories document gives them (PRD 9).
  - [x] 4.8 Run the tests ten times. Correct any test that fails because of timing. Do not add fixed delays.

- [x] 5.0 Add findings, reports, and the oracles that run after each step and at the end (PRD 4.6, 4.7, 5.1, 5.2)
  - [x] 5.1 Create the oracle type: ID, level, description, when it runs, whether it applies now, and a check that returns findings and never asserts (PRD 31 to 34). Keep all oracles in one list, so that adding one needs no change in any test (PRD 38).
  - [x] 5.2 Give the oracles one snapshot of the page, server and logs for each step, taken when the page is idle (PRD 37). Then all oracles judge the same moment, and the page is read only once.
  - [x] 5.3 Create the session record: what is loaded, the filter, mode and view, and whether the last step used an input that must be refused. Update it from the actions, not from the page. Keep it small.
  - [x] 5.4 Write the oracles for faults and logs: A-01 to A-04 and A-18. Allow the console error that Chromium writes for a refusal that is expected. Leave out requests that the tests themselves make.
  - [x] 5.5 Write the oracles for the graph and status line: A-05 to A-07, A-10, A-15 and A-16. In A-05, count each transition, because there can be several between the same two states. In the Rules view, compare the rules.
  - [x] 5.6 Write the oracles for controls and panels: A-08, A-09, A-11 and A-12.
  - [x] 5.7 Write the oracles that compare with the step before or with the session record: A-13, A-14 and A-23.
  - [x] 5.8 Write the oracles for time, text and layout: A-17 and A-19 to A-22. A-20 and A-21 apply only right after an action that arranges or fits the graph. A-19 must allow words that are in the loaded file.
  - [x] 5.9 Write the oracles for the end of a test, E-01 to E-06, in this order (PRD 5.2). List those that do not apply as skipped. E-05 needs a fresh drawing of the original, so load the original again before the comparison.
  - [x] 5.10 Report a check that throws, or a hook that does not answer, as a Fail finding (PRD 36).
  - [x] 5.11 Make `RichUITest` run the oracles after each step and at the end, and decide the result: fail on a Fail finding, and pass with the message in PRD 41 when there are only Investigate findings.
  - [x] 5.12 Write the findings with everything listed in PRD 39 to the test output and to one file for each test in `ui-findings` (PRD 40). The trace path is known only when the test ends, so write the file after that.
  - [x] 5.13 Write `ui-findings/summary.md` (PRD 42). xUnit has no simple event for the end of a run, so write the summary again after every test, under a lock. Clear the folder once, when the run starts. The summary is then also complete after a run that was stopped.
  - [x] 5.14 Test the oracles without a browser where possible: give each one a good snapshot and a bad one, and check that only the bad one gives a finding. Oracles that need a browser are tested in 8.1.
  - [x] 5.15 Run all simple tests with the oracles. Look into every finding, and decide whether the oracle or the viewer is wrong.

- [x] 6.0 Build the random walker and the Filter walk, C3 (PRD 4.3)
  - [x] 6.1 Create the flowchart description: nodes (ID, kind, whether optional) and arrows (from, to, label, and whether it is a skip or a repeat). Keep it apart from the walker (PRD 11).
  - [x] 6.2 Describe flowchart `C3`, and connect its actions to the helpers and its choices to conditions on the session record.
  - [x] 6.3 Write `FlowchartTests`: read the Mermaid flowcharts `C1` to `C5` from the stories document and compare their nodes and arrows with those in code. A change in only one of them then fails the test. It needs no browser.
  - [x] 6.4 Create the walker (PRD 12). At each node, find the arrows that are possible now, then choose one. At a decision that the viewer makes, follow the arrow for the expected outcome, worked out before the action.
  - [x] 6.5 Prefer arrows that this walk has not taken yet, with a weight and not as a fixed rule, so that the choice stays random (PRD 13).
  - [x] 6.6 Take every random choice from the walk's own `Random(seed)`, including the choice of files (PRD 14 and 17). Put choices in a fixed order before picking one; the order of a dictionary or a set must not matter.
  - [x] 6.7 End a walk at End, at the step limit, or after a Fail finding (PRD 15 and 35). At the step limit, finish the step and close any open dialog. Then run the oracles for the end of the test, but not after a Fail finding.
  - [x] 6.8 Create the walk test as a `RichTheory` whose data is the walk's number, 1 to N, and **not** its seed. Make the seed when the test runs. Test runners look for tests and run them in separate passes, and seeds that differ between the two would break this.
  - [x] 6.9 With `STATEMAKER_RICH_UI_SEED` set, run exactly one walk with that seed.
  - [x] 6.10 Log the seed at the start, and again with the replay command when there are findings (PRD 18). Log each action with its node, such as `C3/A6` (PRD 19). Include `STATEMAKER_RICH_UI_STEPS` in the command when it is not the default.
  - [x] 6.11 Test the walker without a browser on a small made-up flowchart: the same seed gives the same path; impossible arrows are never taken; optional steps are both taken and skipped over many seeds; and a flowchart that repeats forever stops at the limit.
  - [x] 6.12 Run the Filter walk with at least 20 seeds. Replay two of them, and compare the paths and inputs in the logs.

- [x] 7.0 Add the other walks, the session walk, the oracles for specific situations, and flowchart coverage (PRD 4.3, 4.7, 5.3)
  - [x] 7.1 Describe flowchart `C1` and add the Load walk. The path that gives a file on the command line must choose the file before the viewer starts. The Cancel path opens the file picker and picks nothing.
  - [x] 7.2 Describe flowchart `C2` and add the Explore walk.
  - [x] 7.3 Describe flowchart `C4` and add the Build walk, with the build files and limits from the pools.
  - [x] 7.4 Describe flowchart `C5` and add the Save walk. The path where the JPG is too large needs a large machine. A download cannot be cancelled, so use the stand-in from 4.6 for the paths where the save dialog is cancelled.
  - [x] 7.5 Add the session walk. It starts with `C1`, then goes from cluster to cluster as the session allows, and shares the step limit between them.
  - [x] 7.6 Limit each walk to one step with a large machine (PRD 24).
  - [x] 7.7 Write the oracles for builds: S-01 to S-04. S-02 uses the library with the limits that the viewer used. S-04 does not apply to the viewer's maximum of 1000 states.
  - [x] 7.8 Write the oracles for filters: S-05 to S-10. S-08 uses the library's `PathFilter`.
  - [x] 7.9 Write the oracles for saving and rules: S-11 to S-17. Images can be rounded, so allow a small difference in S-14.
  - [x] 7.10 Run each of these oracles in the simple tests and walks that create its situation (PRD 33). An oracle that changes what is loaded, or the mode, must put it back, or run in a second viewer, so that the walk can continue and replay is not affected.
  - [x] 7.11 Record the arrows that all walks take, and show for each flowchart in the summary how many were taken and which were not (PRD 43). Leave out arrows that no test can take, and say why. *Result: none had to be left out. Each arrow of `C1` to `C5` was taken in at least one run.*
  - [x] 7.12 Test each new oracle with a good and a bad example, as in 5.14.

- [x] 8.0 Prove that the suite finds faults and is reliable, and update the documentation (PRD 4.10, 9)
  - [x] 8.1 Put at least five faults into the viewer, one at a time, and check that the expected oracle reports each one. For example: one transition is not drawn (A-05); the filter is kept after a load (A-23); a variable is missing from a saved file (E-04); matches are not red (A-10); an exception is thrown in an endpoint (A-01 and A-04). **Undo each fault, and commit none of them.**
  - [x] 8.2 Write down the results of 8.1 in this file: the fault, the oracle that found it, and any fault that was missed.
  - [x] 8.3 Run the suite ten times with the default settings. Correct every failure that the tests themselves cause.
  - [x] 8.4 Look at the coverage over these ten runs. Find out why any arrow was never taken, and correct the walk or list the arrow as one that no test can take.
  - [x] 8.5 Measure the time of a run. If it is more than 15 minutes, first look for slow steps, and then propose other default sizes (PRD open question 5).
  - [x] 8.6 List the Investigate findings of the ten runs, and propose which levels to change (PRD open question 4). Leave the decision to the product owner.
  - [x] 8.7 Report each real fault that was found in the viewer, with its seed and trace.
  - [x] 8.8 Update `docs/test/ui-test-design.md` (PRD 53): the new folders, how to run the suite, how to replay a seed, how to read the reports, and how to add an oracle or change a flowchart. Say how oracles fit the rule that helpers contain no assertions.
  - [x] 8.9 Run all tests in the solution without the environment variable: everything passes, and the suite is skipped.
