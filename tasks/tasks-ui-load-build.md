# Tasks: Load and Build from Build Files in the Viewer

Source PRD: [prd-ui-load-build.md](prd-ui-load-build.md)

## Relevant Files

### Viewer server: `src/StateMaker.Viewer/`

- `ViewerSession.cs` - Add the loaded build file, the active view, the build itself and the JSON export.
- `Program.cs` - Add the new endpoints. Keep it thin; the logic belongs in `ViewerSession`.
- `GraphDto.cs` - Add the build file name, rules, limits, active view and build notice to the data sent to the page.
- `ApiMessages.cs` - Add the request body for switching views.
- `BuildFile.cs` - New. A loaded build file: name, initial state, rules, limits and which limits are defaults. Also reads and checks the file.
- `BuildFileLoadException.cs` - New. Thrown when a build file cannot be loaded or built; its message is shown to the user. Modeled on `ModelLoadException.cs`.

### Viewer page: `src/StateMaker.Viewer/wwwroot/`

- `index.html` - Add **Load Build**, **Build**, the view control, the **State Machine (JSON)** menu item and its dialog.
- `js/viewer.js` - Draw the rules, run the build, switch views and save JSON.
- `css/viewer.css` - Styles for the view control.

### Library: `src/StateMaker/`

- `DeclarativeRule.cs` - Add read-only `Condition` and `Transformations` properties.
- `StateMachineBuilder.cs` - Add a way to build that also reports which limits cut the machine short.
- `BuildResult.cs` - New. The machine and the limits that were reached.

### Tests: `src/StateMaker.Tests/`

- `DeclarativeRuleTests.cs` - The new properties.
- `StateMachineBuilderTests.cs` - Limit reporting, and unchanged results from `Build`.
- `ViewerBuildTests.cs` - New. Loading build files, building, switching views and exporting JSON with `ViewerSession`.
- `ViewerHttpTests.cs` - The new endpoints.
- `ViewerBuildConsistencyTests.cs` - New. Compares viewer builds with `BuildCommand` for every sample build file.

### Documentation

- `docs/statemaker-viewer-usage.md`, `docs/architecture/viewer-architecture.md` - Describe the new features.
- `README.md`, `docs/README.md` - Update the short descriptions of the viewer.

### Notes

- Run all tests with `dotnet test`. Run one class with `dotnet test --filter "FullyQualifiedName~ViewerBuildTests"`.
- Run the viewer with `dotnet run --project src/StateMaker.Viewer`, then load a file such as `samples/simple-build.json`.
- CI builds with `--warnaserror` and requires 80% line coverage. There are no automated tests for `viewer.js`, so check page changes by hand.
- The console must not change. Do not put the default limits in `BuilderConfig` or `BuildDefinitionLoader`; the console uses both.
- Every successful request that changes something returns the whole `GraphDto`, and the page redraws from it. Follow this pattern for the new endpoints, and use `updateGraph` in `viewer.js` to call them.
- Insert file text into the page as text (`textContent`), never as HTML.
- Numbers such as "PRD 22" refer to the numbered requirements in the source PRD.

## Instructions for Completing Tasks

**IMPORTANT:** As you complete each task, you must check it off in this markdown file by changing `- [ ]` to `- [x]`. This helps track progress and ensures you don't skip any steps.

Example:
- `- [ ] 1.1 Read file` → `- [x] 1.1 Read file` (after completing)

Update the file after completing each sub-task, not just after completing an entire parent task.

## Tasks

- [x] 0.0 Create feature branch
  - [x] 0.1 Create and check out `feature/load-build-ui` (already done)

- [x] 1.0 Load a build file and show its rules (PRD 4.1 and 4.2)
  - [x] 1.1 Add read-only `Condition` and `Transformations` properties to `DeclarativeRule`, with tests. Expose the transformations as `IReadOnlyDictionary<string, string>`.
  - [x] 1.2 Create `BuildFile` and `BuildFileLoadException`. `BuildFile` reads the JSON with `BuildDefinitionLoader.LoadFromJson`. It turns an empty file, `JsonParseException`, `InvalidOperationException` and `FormatException` (for example from `"maxStates": 1.5`) into a `BuildFileLoadException` with a readable message (PRD 4).
  - [x] 1.3 Refuse custom rules **before** calling the loader, because the loader opens the rule's DLL (PRD 5). Look at each rule's `type`, ignoring upper and lower case. If the JSON does not have the expected shape, skip this check and let the loader report the problem.
  - [x] 1.4 Fill in the default limits in `BuildFile`: `maxStates` 100 and `maxDepth` 50, each only when the file does not set it. Remember which ones are defaults (PRD 21–23).
  - [x] 1.5 Add `LoadBuildFile(fileName, content)` to `ViewerSession`. On success it stores the build file, removes the previous machine, filter and startup error, and makes Rules the active view. On failure everything stays as it was (PRD 2–4).
  - [x] 1.6 Make a successful model load remove the build file and make Machine the active view. A failed load must keep the build file (PRD 7).
  - [x] 1.7 Extend `GraphDto` with the build file name, the rules (ID such as `r0`, name, condition, transformations), both limits with an "is default" flag, and the active view. Use the rule's position for the ID, because names can repeat (PRD 14). `GetGraph` must include these even when there is no machine.
  - [x] 1.8 Add the endpoint `POST /api/build-file` using the existing `LoadFile` helper, and add `BuildFileLoadException` to the exceptions it catches.
  - [x] 1.9 Add the **Load Build** menu item with a hidden file input, and show the build file name in the menu bar (PRD 1 and 6). As `loadModelFile` does, close the detail panel and reset `currentGraph` before drawing.
  - [x] 1.10 Draw the rules when Rules is the active view: one rectangle per rule with its name, condition and transformations, or "No transformations" (PRD 8–12). Give rule nodes their own class and style, because the existing `node` style sizes nodes by their ID.
  - [x] 1.11 Wrap long text at spaces and size each node to fit it (PRD 13). Expressions can be long without spaces, so allow breaks inside long words. (Done with zero-width spaces, preferably after an operator: Cytoscape's `text-overflow-wrap: anywhere` also splits words that would fit on the next line.) Lay the nodes out with Cytoscape's `grid` layout, in file order and without overlaps.
  - [x] 1.12 Make clicks on rule nodes do nothing (PRD 16), and disable **Filter** and **Save As** in the Rules view (PRD 35).
  - [x] 1.13 Show the rules status line, for example "2 rules · max states 1000 · max depth 50 (default)" (PRD 17), and "This build file has no rules." when the list is empty (PRD 18). Update the "No model loaded" text to mention **Load Build**.
  - [x] 1.14 Add tests to `ViewerBuildTests`: a valid file; each error in PRD 4, checking that the previous content is kept; default limits when neither, one or both are set; repeated rule names; no rules; and that loading a build file removes the machine and filter.
  - [x] 1.15 Add a test that a custom rule is refused, including `"type": "Custom"`. Use a DLL path that does not exist and check that the message is about custom rules and not about failing to load an assembly. This shows that the DLL was never opened.
  - [x] 1.16 Add an HTTP test for the new endpoint: success, and status 400 with a message on failure.
  - [x] 1.17 Manual check: load `samples/simple-build.json`, `samples/large-build.json` and a file with very long conditions. Check that all text is readable, nothing overlaps, and zoom, pan and **Fit** work (PRD 15).
  - [x] 1.18 Send the initial state and exploration strategy to the page, and show the initial state and configuration in a side panel in the Rules view, marking settings the file does not set (PRD 17a). Add tests and check it in the browser.

- [x] 2.0 Make the builder report when a limit cut the machine short (PRD 24 and 25)
  - [x] 2.1 Create `BuildResult` with the state machine, `MaxStatesReached` and `MaxDepthReached`.
  - [x] 2.2 Add a method to `StateMachineBuilder`, for example `BuildWithReport`, that returns a `BuildResult`. Share the code with `Build` instead of copying it. Leave the `IStateMachineBuilder` interface unchanged.
  - [x] 2.3 Set `MaxStatesReached` when a rule produced a new state that was not added because of the limit.
  - [x] 2.4 Set `MaxDepthReached` when a state at the maximum depth has at least one available rule. Check this **only** in the new method: `Build` does not evaluate rules for these states today, and doing so could make a console build fail or run more slowly. If a condition throws during this check, set `MaxDepthReached` and do not fail the build.
  - [x] 2.5 Add tests for `BuildWithReport`: no limits; each limit reached; both reached; a complete machine with exactly `maxStates` states (not reached); a complete machine whose deepest states have no available rules (not reached); and depth-first as well as breadth-first search.
  - [x] 2.6 Add tests that `Build` and `BuildWithReport` return the same machine, and that `Build` still does not evaluate rules for states at the maximum depth.

- [x] 3.0 Build the machine from the menu and show it (PRD 4.3)
  - [x] 3.1 Add `Build()` to `ViewerSession`. It calls `BuildWithReport` with the limits from `BuildFile`, exports the machine with `JsonExporter`, and stores it through the same code that stores a loaded model. The build file must be kept, so separate "store the machine" from "remove the build file" (task 1.6).
  - [x] 3.2 Name the machine `<build file name>-machine.json`. The existing Mermaid and JPG saving then suggests the right names (PRD 42).
  - [x] 3.3 Run the build outside the lock, so other requests are not blocked. Take the lock to read the build file and again to store the result. If a different file was loaded in the meantime, discard the result and report that.
  - [x] 3.4 On success, remove the filter and make Machine the active view (PRD 27 and 29). On failure, throw a `BuildFileLoadException` with the reason (for example from `ExpressionEvaluationException`) and keep the view, machine and filter (PRD 28).
  - [x] 3.5 When a limit was reached, add a build notice to `GraphDto` that names each limit, its value and whether it was a default (PRD 24). Keep it with the machine, so it is still there after a page refresh, and remove it when another file is loaded.
  - [x] 3.6 Add the endpoint `POST /api/build`. Return status 400 with a message if no build file is loaded or the build fails.
  - [x] 3.7 Add the **Build** menu item, enabled only when a build file is loaded (PRD 19). While the build runs, show "Building…" and disable the item, and always restore it afterwards, also after an error (PRD 26).
  - [x] 3.8 Show the build notice above the graph in the Machine view. If there is also a filter notice, show both.
  - [x] 3.9 Add tests: the built machine and its file name; the notice for a default limit, a limit from the file, both limits, and none; a bad condition keeps the previous machine and filter; building again clears the filter; a build file with no rules gives one state; filters and display modes work on a built machine; and building with no build file fails.
  - [x] 3.10 Add a test with a rule that never stops applying and no limits: it must finish and give the notice.
  - [x] 3.11 Add an HTTP test for the new endpoint: success, a failed build, and no build file.
  - [x] 3.12 Manual check: build `samples/simple-build.json` and click a state. Then build `samples/large-build.json` and check that the message says the default depth limit of 50 was reached (486 states).

- [x] 4.0 Switch between the Rules and Machine views (PRD 4.4)
  - [x] 4.1 Add `SetView` to `ViewerSession`. It changes only the active view, and refuses a view that has nothing to show, following the table in PRD 32.
  - [x] 4.2 Add the endpoint `POST /api/view` with body `{ view }`, handling an unknown name in the same way as `SetMode` in `Program.cs`.
  - [x] 4.3 Add the **Rules** / **Machine** control to the page. Show which view is active, also to screen readers (for example with `aria-pressed`), and enable each button as in PRD 32.
  - [x] 4.4 When switching, close the detail panel, reset `currentGraph` so the graph is drawn again, and fit it to the screen (PRD 34).
  - [x] 4.5 Check that everything that depends on the view changes with it: status line, messages, **Filter** and **Save As**.
  - [x] 4.6 Add tests: each row of the PRD 32 table; switching to Rules and back returns the same states, transitions, filter and display mode (PRD 33); and an HTTP test for the endpoint, including an unknown view.
  - [x] 4.7 Manual check: build, load a filter, choose **Hide filtered items**, switch to Rules and back, then refresh the page in each view (PRD 36). Nothing should be lost.

- [x] 5.0 Add Save As State Machine (JSON) (PRD 4.5)
  - [x] 5.1 Add `ExportJson` to `ViewerSession` with a choice of full or visible. Full exports the unfiltered machine, without filter attributes. Visible exports what is shown, with the attributes, and fails if no states are visible (PRD 39). Use `JsonExporter` for both (PRD 41).
  - [x] 5.2 Return the file names from the table in PRD 42, including `-filtered` for visible states only.
  - [x] 5.3 Add the endpoint `GET /api/export/json?scope=full|visible`. Return status 400 for an unknown scope or when there is nothing to save.
  - [x] 5.4 Add the **State Machine (JSON)** item to the **Save As** menu, and a dialog with **Full Machine** (selected each time it opens) and **Visible states only**. Skip the dialog and save the full machine when no filter is active (PRD 39 and 40); `isFilterActive` already checks this.
  - [x] 5.5 Let `saveFile` take a suggested file name, because it now always uses the model name. Add a JSON file type next to `MERMAID_FILE`, and add the dialog's message element to `showMessage`, so errors are visible while the dialog is open.
  - [x] 5.6 Enable **Save As** in the Machine view whenever a machine is loaded. When no states are visible, disable **Mermaid**, **JPG** and **Visible states only** (PRD 43).
  - [x] 5.7 Add tests: full and visible exports in each display mode; no filter attributes in the full export; the full export when the filter hides everything; a hidden starting state; the file names for built and loaded machines; and that an exported file loads again with the same states and transitions.
  - [x] 5.8 Add HTTP tests for the endpoint: both scopes, an unknown scope and nothing loaded.
  - [x] 5.9 Manual check: save a built machine both ways, load each file with **Load Model**, and run the console's `export` command on one of them. Also check that cancelling the save dialog saves nothing.

- [x] 6.0 Verify against the console and update the documentation (PRD sections 7 and 8)
  - [x] 6.1 Confirm the answer to open question 1 in the PRD: does a default limit apply when the file already sets the other one? These tasks follow PRD 22, which says yes. If the answer changes, update PRD 21–22, tasks 1.4 and 3.12, and their tests. (Answer: yes, PRD 22 stays.)
  - [x] 6.1a Add an absolute maximum of 1000 states that a build file cannot raise (PRD 22a), with tests.
  - [x] 6.1b Fix `GenbuildVerificationTests`: five `genbuild_*` samples did not describe the same machine as their `machine_*` files.
  - [x] 6.2 Add `ViewerBuildConsistencyTests`: load and build every `build_*.json` and `genbuild_*.json` sample, and check that there is one node per rule. Compare the states, variables and transitions with `BuildCommand` output for the same file with the viewer's defaults written in where a limit is missing. Copy the files in `samples/` to the test output so they are covered too.
  - [x] 6.3 Put these tests in a collection that does not run in parallel, as `ViewerConsistencyTests` does, because `TestBatteryTests` fails when other tests slow it down.
  - [x] 6.4 Update `docs/statemaker-viewer-usage.md`: Quick Start, loading a build file, the Rules view, building and default limits, switching views, saving JSON, custom rules, and the text and troubleshooting entry that tell users to run `build` in the console first.
  - [x] 6.5 Update `docs/architecture/viewer-architecture.md`: the new files and endpoints, how a built machine is stored, where the defaults are applied and why, limit reporting, and the check for custom rules.
  - [x] 6.6 Update the viewer descriptions in `README.md` and `docs/README.md`. In `prd-viewmachine-ui.md`, add a note that this PRD replaces its "Build definition files" non-goal and requirement 43a.
  - [x] 6.7 Run `dotnet build --configuration Release --warnaserror` and `dotnet test`, and check that line coverage is still at least 80%.
  - [x] 6.8 Do a final check in the browser of the whole flow: load a build file, build, filter, switch views, save, and load the saved file.
