# Tasks: State Machine Viewer UI

Source PRD: [prd-viewmachine-ui.md](prd-viewmachine-ui.md)

## Relevant Files

### New project: `src/StateMaker.Viewer/` (its own executable)

- `src/StateMaker.Viewer/StateMaker.Viewer.csproj` - ASP.NET Core web project (`Microsoft.NET.Sdk.Web`, `net9.0` to match the other projects) that references `StateMaker`. Add it to `StateMaker.sln`.
- `src/StateMaker.Viewer/Program.cs` - Entry point: parses arguments, starts the web server on `localhost`, prints the URL, opens the browser and maps the API endpoints.
- `src/StateMaker.Viewer/ViewerOptions.cs` - Parsed command-line options (model file path, `--port`, `--no-browser`) and the default port.
- `src/StateMaker.Viewer/ViewerSession.cs` - Holds the viewer's current state on the server: the original model JSON, the model file name, the loaded filter definition and file name, the display mode, and the last error. Builds the graph to send to the browser.
- `src/StateMaker.Viewer/GraphDto.cs` - Data sent to the browser: states (ID, variables, attributes, isStart, isMatch), transitions (source, target, rule name), counts (visible, total, matched) and messages.
- `src/StateMaker.Viewer/ModelLoadException.cs` - Thrown when a file is not a state machine the viewer can show; its message is shown to the user.
- `src/StateMaker.Viewer/FilterLoadException.cs` - Thrown when a filter file is invalid or cannot be evaluated on the current model; its message is shown to the user.
- `src/StateMaker.Viewer/ApiMessages.cs` - Request and error bodies for the API endpoints.
- `src/StateMaker.Viewer/wwwroot/index.html` - The viewer page: menu bar, graph area, detail panel, status line, filter dialog and save dialog.
- `src/StateMaker.Viewer/wwwroot/css/viewer.css` - Page layout and styles.
- `src/StateMaker.Viewer/wwwroot/js/viewer.js` - Browser code: calls the API, draws the graph with Cytoscape.js, and handles clicks, menus, dialogs and saving.
- `src/StateMaker.Viewer/wwwroot/lib/` - Local copies of `cytoscape.min.js` and `cytoscape-dagre.js` (4.x, which bundles dagre, so no separate `dagre.min.js` is needed), so the viewer works offline. License files and versions are in `lib/README.md`.

### Changes to the `StateMaker` library

- `src/StateMaker/ViewFilter.cs` - New class that takes a model, a filter definition and a display mode, and returns the visible state machine plus the set of matching state IDs. Contains all the display-mode logic so it can be unit tested without a browser.
- `src/StateMaker/ViewMode.cs` - Enum of display modes: `ShowAll`, `Emphasize`, `ShowOnlyAllPaths`, `ShowOnlyShortestPath`, `Hide`.
- `src/StateMaker/ShortestPathFilter.cs` - New class for "Show only → Show shortest path only": keeps the starting state, the reachable matching states, and the states on one shortest path from the start to each of them.
- `src/StateMaker/MermaidExportOptions.cs` - The optional settings for `MermaidExporter`.
- `src/StateMaker/MermaidExporter.cs` - Add optional settings so the viewer's Mermaid output matches the screen: state-ID-only labels, and a set of state IDs to style as emphasized (red, bold) using `classDef` and `class` lines.

### Tests (in the existing `src/StateMaker.Tests/` project)

- `src/StateMaker.Tests/StateMaker.Tests.csproj` - Add a project reference to `StateMaker.Viewer`.
- `src/StateMaker.Tests/ViewFilterTests.cs` - Tests for every display mode, including 0 matches, cycles and disconnected results.
- `src/StateMaker.Tests/ShortestPathFilterTests.cs` - Tests for shortest-path selection on linear, branching, merging and looping graphs.
- `src/StateMaker.Tests/MermaidExporterTests.cs` (or the existing exporter test file) - Tests for the state-ID-only label option and the emphasis styling option, and that output is unchanged when neither option is used.
- `src/StateMaker.Tests/ViewerOptionsTests.cs` - Tests for argument parsing: file argument, no argument, `--port`, invalid port, unknown option.
- `src/StateMaker.Tests/ViewerSessionTests.cs` - Tests for loading models and filters, error handling that keeps the previous state, clearing the filter on model load, and the original model staying unchanged after filtering.
- `src/StateMaker.Tests/ViewerConsistencyTests.cs` - Tests comparing viewer results with `FilterCommand` output for the sample models.

### Documentation

- `docs/statemaker-viewer-usage.md` - New user guide for the viewer.
- `docs/architecture/viewer-architecture.md` - New architecture notes: server/browser split, API endpoints, display-mode logic.
- `README.md` and `docs/README.md` - Link to the viewer docs.
- `samples/large-build.json` - Build definition for a 528-state model, used to check that large models stay usable.

### Notes

- Unit tests go in `src/StateMaker.Tests/`, following the existing project convention.
- Run all tests with `dotnet test`. Run one class with `dotnet test --filter "FullyQualifiedName~ViewFilterTests"`.
- Run the viewer with `dotnet run --project src/StateMaker.Viewer -- <model.json> [--port 5000]`. The built executable is `StateMaker.Viewer.exe` (the default assembly name; no rename is needed).
- The viewer loads only state machine files (`machine_*.json`). The `build_*` and `genbuild_*` sample files are build definitions and are out of scope for this version.
- CI builds with `--warnaserror` and enforces a coverage threshold (see `.github/workflows/ci.yml`). Keep server-side logic in testable classes (`ViewFilter`, `ShortestPathFilter`, `ViewerSession`, `ViewerOptions`) and keep `Program.cs` thin.
- **Show Only sub-options:** the user chooses between **Show all paths to state**, which shows every path from the start to each match (`PathFilter`, same as `statemaker.console filter`), and **Show shortest path only**, which shows one shortest path to each match (`ShortestPathFilter`). They are separate tasks: all paths (5.0) is built first, then shortest path (6.0). Both leave out matching states that cannot be reached from the start, both give an empty graph when nothing reachable matches, and both emphasize matching states in red and bold (PRD requirements 30c and 30d).
- Never filter the loaded model in place. `FilterEngine.Apply` adds attributes to the states it is given, so always re-import a fresh copy from the original JSON with `JsonImporter`.
- Use Cytoscape's `cy.jpg({ full: true, scale: n, bg: '#ffffff' })` to export the whole graph, not just the visible area.

## Instructions for Completing Tasks

**IMPORTANT:** As you complete each task, you must check it off in this markdown file by changing `- [ ]` to `- [x]`. This helps track progress and ensures you don't skip any steps.

Example:
- `- [ ] 1.1 Read file` → `- [x] 1.1 Read file` (after completing)

Update the file after completing each sub-task, not just after completing an entire parent task.

Task order follows the PRD's guidance: the viewer is runnable from task 1.0 onward, and each later task adds a feature the user can see by starting the viewer. At the end of every parent task, run the viewer on a sample model and check the new behavior by hand.

## Tasks

- [x] 0.0 Create feature branch
  - [x] 0.1 Check the current branch with `git branch --show-current`. If it is already `viewmachine`, use it. Otherwise create and check out a new branch: `git checkout -b feature/viewmachine-ui`.

- [x] 1.0 Create the `StateMaker.Viewer` executable and show a model as a graph
  - [x] 1.1 Create `src/StateMaker.Viewer` as an empty ASP.NET Core project targeting `net9.0` (the PRD says `net6.0`, but the existing projects target `net9.0`), reference `src/StateMaker/StateMaker.csproj`, and add it to `StateMaker.sln`. Confirm `dotnet build --warnaserror` still passes.
  - [x] 1.2 Create `ViewerOptions` to parse arguments: an optional model file path, `--port <n>` (default `5000`), and `--no-browser` (for testing). Print a usage message and exit with code 1 for an invalid port or unknown option.
  - [x] 1.3 Add `ViewerOptionsTests` covering: no arguments, file only, file with `--port`, `--port` without a value, a non-numeric port, a port outside 1–65535, and an unknown option.
  - [x] 1.4 In `Program.cs`, bind Kestrel to `http://localhost:<port>` only, serve static files from `wwwroot`, and print `StateMaker Viewer running at http://localhost:<port>` to the console.
  - [x] 1.5 Open the default browser at that URL after the server starts (`Process.Start` with `UseShellExecute = true`), unless `--no-browser` was given. If opening the browser fails, keep running; the URL is already printed.
  - [x] 1.6 Create `ViewerSession` with a `LoadModelFromFile(path)` method that reads the file, imports it with `JsonImporter`, and stores the original JSON text and file name. Load the command-line file at startup.
  - [x] 1.7 Create `GraphDto` and a `ViewerSession.GetGraph()` method that converts the current model into it (state IDs, variables, attributes, `isStart`, transitions with rule names).
  - [x] 1.8 Add the endpoint `GET /api/graph` that returns `GetGraph()` as JSON.
  - [x] 1.9 Download Cytoscape.js, dagre and cytoscape-dagre into `wwwroot/lib/` with their license files. (cytoscape-dagre 4.1.0 bundles dagre.)
  - [x] 1.10 Create `index.html`, `viewer.css` and `viewer.js` with the page layout from PRD section 6: a menu bar (buttons can be placeholders for now), the graph area, and the status line.
  - [x] 1.11 In `viewer.js`, fetch `/api/graph` on page load and draw it with Cytoscape: oval (`ellipse`) nodes labeled with the state ID only, directed edges with arrowheads labeled with the rule name, a thicker outline on the starting state, and the `dagre` layout running top to bottom.
  - [x] 1.12 Configure edges so that multiple transitions between the same two states are drawn separately with readable labels (`curve-style: bezier`), and so that self-transitions are drawn as loops.
  - [x] 1.13 Confirm that mouse-wheel zoom and drag-to-pan work (Cytoscape provides both), and fit the graph to the screen after the first layout.
  - [x] 1.14 Add `ViewerSessionTests` for loading a valid model and for the `GraphDto` contents (start state flag, transition rule names, variables).
  - [x] 1.15 Manual check: run the viewer on a sample machine file from `src/StateMaker.Tests/sampledata/` and confirm the graph appears in the browser.

- [x] 2.0 Add the state detail panel and zoom controls
  - [x] 2.1 Add a right-hand side panel to `index.html` that is hidden by default.
  - [x] 2.2 When a node is clicked, show the panel with the state ID, a **Variables** section listing every variable, and an **Attributes** section that appears only when the state has attributes.
  - [x] 2.3 Format values so their type is clear: strings in quotes, numbers and booleans as plain values, and `null` as `null`. Make sure variable names and values are inserted as text, not HTML.
  - [x] 2.4 Add a close button to the panel. Clicking another node replaces the panel contents. (Clicking an empty part of the graph originally left the panel open; changed by 2.9.)
  - [x] 2.5 Give the selected node a blue outline, and remove it when the panel closes or another node is selected.
  - [x] 2.6 Add **Zoom In**, **Zoom Out** and **Fit to Screen** buttons in a corner of the graph area.
  - [x] 2.7 Show the status line in the PRD requirement 37 format without a filter: "Showing 40 of 40 states · 52 of 52 transitions", using the visible and total counts from `GraphDto`.
  - [x] 2.8 Manual check: click several states and compare the panel with the model JSON file; try the zoom buttons.
  - [x] 2.9 Clicking the selected node again, or clicking outside a node, deselects it and closes the panel (PRD requirement 22). Panning and zooming keep the selection.

- [x] 3.0 Add the Load Model menu and handle model errors
  - [x] 3.1 Allow starting with no file argument. `GET /api/graph` then returns an empty graph, and the page shows "No model loaded. Use Load Model to open a state machine file." in the graph area.
  - [x] 3.2 Add `ViewerSession.LoadModelFromJson(fileName, content)`. It must import into a temporary variable first and replace the current model only if the import succeeds, so a failed load keeps the previous model.
  - [x] 3.3 Loading a model successfully must clear any loaded filter and set the display mode back to Show All.
  - [x] 3.4 Add the endpoint `POST /api/model` that receives the file name and file content and returns the new graph on success, or an error message with HTTP 400 on failure.
  - [x] 3.5 Connect the **Load Model** menu item to a hidden `<input type="file" accept=".json">`. Read the chosen file in the browser, post it, redraw the graph and fit it to the screen. Close the detail panel.
  - [x] 3.6 Show the model file name in the menu bar.
  - [x] 3.7 Show errors in a visible message area (not only in the browser console) for: invalid JSON, a JSON file that is not a state machine, and an empty file.
  - [x] 3.8 At startup, if the command-line file is missing or invalid, print the error to the console, keep the server running, and show the same error on the page.
  - [x] 3.9 Add `ViewerSessionTests` for: loading a second model, a failed load keeping the previous model, a missing file at startup, and a model load clearing the filter.
  - [x] 3.10 Manual check: start with no file, load a model, then try loading a non-model JSON file and confirm the first model stays on screen.

- [x] 4.0 Add the Filter screen with Emphasize and Show All modes
  - [x] 4.1 Create the `ViewMode` enum with `ShowAll`, `Emphasize`, `ShowOnlyAllPaths`, `ShowOnlyShortestPath` and `Hide`.
  - [x] 4.2 Create `ViewFilter` with a method that takes the original model JSON, a `FilterDefinition` and a `ViewMode`, and returns the visible `StateMachine` and the set of matching state IDs. It must re-import a fresh copy with `JsonImporter` and use `FilterEngine.Apply` to find matches. Implement only `ShowAll` (return the unfiltered copy, no matches) and `Emphasize` (return the filtered copy with attributes, all states visible) in this task.
  - [x] 4.3 Add `ViewFilterTests` for `ShowAll` and `Emphasize`, including that the original model is unchanged and that attributes appear only on matching states.
  - [x] 4.4 Add `ViewerSession.LoadFilter(fileName, content)` using `FilterDefinitionLoader.LoadFromJson`. Run the filter once while loading, so condition errors (such as an undefined variable) are reported at load time. On any error, keep the previous filter and mode unchanged.
  - [x] 4.5 Set the mode on a successful filter load (PRD requirement 32): if no filter was loaded before, set it to `Emphasize`; if a filter was already loaded, keep the current mode.
  - [x] 4.6 Add `ViewerSession.SetMode(mode)`. Setting a mode other than `ShowAll` with no filter loaded must return an error.
  - [x] 4.6a Add `ViewerSession.ClearFilter()`: unload the filter and its file name and set the mode to `ShowAll`. The next filter load then counts as a first load (mode `Emphasize`).
  - [x] 4.7 Update `GetGraph()` to use `ViewFilter`, set `isMatch` on matching states, and include the matched count and the filter file name.
  - [x] 4.8 Add endpoints `POST /api/filter` (file name and content), `POST /api/mode` (mode name) and `POST /api/filter/clear`. Each returns the new graph or an error with HTTP 400.
  - [x] 4.9 Build the filter dialog from PRD section 6: the current filter file name or "No filter loaded", a **Choose file** button, the display-mode radio buttons (Show Only with its sub-options **Show all paths to state** and **Show shortest path only**, Hide, Emphasize, Show All), **Clear filter**, and **Cancel** / **Apply**. Disable the mode options and **Clear filter** until a filter is loaded. For now, also disable the modes that tasks 5.0 and 6.0 add.
  - [x] 4.9a Choosing a filter file loads it right away and redraws the graph (PRD requirement 29a). **Apply** applies the selected display mode. **Cancel** closes the dialog without applying a changed mode choice; it does not unload a file that was just chosen. **Clear filter** calls `POST /api/filter/clear` and updates the dialog to "No filter loaded".
  - [x] 4.10 Style matching states in `Emphasize` mode with a red outline and bold label text. Write the styling so tasks 5.0 and 6.0 can reuse it for the Show Only modes.
  - [x] 4.11 Update the status line when a filter is active, in the PRD requirement 37 format: "Showing 40 of 40 states · 52 of 52 transitions · 3 matched filter".
  - [x] 4.12 When a filter matches no states, show "Filter matched 0 states." in the message area.
  - [x] 4.13 Show filter errors (file not valid JSON, rule missing `condition`, condition fails to evaluate) in the message area with the error text from the library.
  - [x] 4.14 Fit the graph to the screen after every filter load, mode change and filter clear. If the detail panel is open (PRD requirement 22a): close it when its state is no longer visible; otherwise refresh it so attributes appear or disappear with the mode.
  - [x] 4.15 Add `ViewerSessionTests` for: loading a filter, `Emphasize` on the first load, loading a second filter while in a non-default mode keeps that mode, a bad filter keeping the previous filter, switching to `ShowAll` and back without reloading the file, setting a mode with no filter loaded, clearing the filter, a load after clearing using `Emphasize`, and a model load clearing the filter and mode.
  - [x] 4.16 Manual check: load a sample model and a filter, check the red/bold states, switch to Show All and back, load a second filter, then use **Clear filter**.
  - [x] 4.17 Show the loaded filter's rules (PRD requirements 29c and 29d).
    - [x] 4.17a Add `ViewFilter.CountMatchesPerRule`, which counts the states each rule matches on its own, with tests for overlapping rules, a rule with no matches, and a filter with no rules.
    - [x] 4.17b Include the rules (condition, attributes, match count) in `GraphDto` in every display mode, and none when no filter is loaded. Add `ViewerSessionTests` for this.
    - [x] 4.17c Show the rules as a read-only list in the filter dialog, inserting conditions and attributes as text, not HTML. Show "This filter has no rules." for an empty filter.
    - [x] 4.17d Show the filter file name next to the model name in the menu bar, with "(off)" in Show All mode.
    - [x] 4.17e Manual check: load `filter_multiple_rules.json`, `filter_attribute_types.json`, `filter_no_attributes.json` and `filter_empty_rules.json` and compare the dialog with the files.

- [x] 5.0 Add the Show Only → Show all paths to state mode and the Hide mode
  - [x] 5.1 In `ViewFilter`, implement `ShowOnlyAllPaths` with the existing `PathFilter`: show the matching states plus every state and transition on any path from the starting state to a matching state. Matching states that cannot be reached from the start are left out (PRD requirement 30c). Return the matching state IDs that are visible, so the browser can emphasize them.
  - [x] 5.2 Add `ViewFilterTests` for `ShowOnlyAllPaths`: branching and merging graphs (every path is kept), cycles, the start state itself matching, 0 matches (empty graph), only unreachable matches (empty graph), and results equal to `PathFilter` output.
  - [x] 5.3 In `ViewFilter`, implement `Hide`: remove every matching state and every transition to or from a matching state. Following PRD requirements 30 and 30e, the starting state is hidden too if it matches, and the result has no start marker.
  - [x] 5.4 Add `ViewFilterTests` for `Hide`: 0 matches (full graph), every state matching (empty graph), and the starting state matching.
  - [x] 5.5 Make sure states left disconnected in Hide mode still appear and the dagre layout places them without overlapping.
  - [x] 5.6 Enable **Show Only**, its **Show all paths to state** sub-option, and **Hide** in the filter dialog. Enable the Show Only sub-options only when Show Only is selected, and select **Show all paths to state** by default. Keep **Show shortest path only** disabled until task 6.0.
  - [x] 5.7 In `ShowOnlyAllPaths` mode, draw matching states with the red outline and bold label from task 4.10. States shown only because they are on a path keep the normal style (PRD requirement 30d).
  - [x] 5.8 When Show Only produces an empty graph, show "Filter matched 0 states." inside the graph area. If states matched but none can be reached from the start, say that instead. When Hide empties the graph, say that every state matched.
  - [x] 5.9 Status line: use the PRD requirement 37 format for every mode, for example "Showing 12 of 40 states · 15 of 52 transitions · 3 matched filter".
  - [x] 5.10 Manual check: on a branching sample model with a filter that matches a few deep states, try Show all paths to state and Hide. Compare Show all paths to state with the output of `statemaker.console filter`, and confirm matches are red and bold while the states on the way to them are not.

- [x] 6.0 Add the Show Only → Show shortest path only mode
  - [x] 6.1 Create `ShortestPathFilter`: run a breadth-first search from the starting state, record each state's parent, and keep the starting state, each reachable matching state, and the states on the shortest path from the start to each of them. Keep only the transitions along those paths.
  - [x] 6.2 When two shortest paths to a match have the same length, choose one consistently (for example, the first one found by following transitions in model order), so the result is the same on every run.
  - [x] 6.3 Handle the same cases as `PathFilter` (PRD requirement 30c): leave out matching states that cannot be reached from the starting state, and return an empty state machine when no matching state is reachable (including when nothing matches).
  - [x] 6.4 Add `ShortestPathFilterTests` for: a linear chain, branches, two paths of different length merging at a match (only the shorter one is kept), two equal-length paths (the same one is chosen every run), cycles, the start state itself matching, an unreachable matching state (left out), only unreachable matches (empty result), and no matches (empty result).
  - [x] 6.5 In `ViewFilter`, implement `ShowOnlyShortestPath` with `ShortestPathFilter`, returning the visible matching state IDs as in task 5.1.
  - [x] 6.6 Add `ViewFilterTests` for `ShowOnlyShortestPath`, including a check, on every `machine_*.json` sample with several filters, that its states are always a subset of the `ShowOnlyAllPaths` states for the same model and filter.
  - [x] 6.7 Enable the **Show shortest path only** sub-option in the filter dialog. Switching between the two sub-options must not require reloading the filter file.
  - [x] 6.8 In `ShowOnlyShortestPath` mode, draw matching states red and bold, and path states in the normal style, as in task 5.7.
  - [x] 6.9 Manual check: on a sample model with several routes to the same state (for example a `loopback` or `merge` sample), compare Show all paths to state with Show shortest path only.

- [x] 7.0 Add Save As Mermaid and JPG
  - [x] 7.1 Add optional settings to `MermaidExporter` (for example a `MermaidExportOptions` class passed to the constructor) so the viewer's output matches the screen (PRD requirement 41):
    - a **state-ID-only labels** setting that leaves variables and attributes out of node labels;
    - an `ISet<string>? EmphasizedStateIds` setting that adds `classDef emphasized stroke:#ff0000,stroke-width:3px,font-weight:bold` and a `class S1,S4 emphasized` line.

    - a **quoted rule names** setting, used by the viewer, so that rule names with characters such as `(` or `|` still render;
    - an **oval states** setting, used by the viewer, that draws states with Mermaid's stadium shape instead of rectangles.

    Output without these settings must stay exactly the same as today, so the console commands are unchanged.
  - [x] 7.2 Add tests for the new settings: ID-only labels; no emphasized states, one, several, and an emphasized ID not in the machine (ignored); both settings together; and the default output unchanged.
  - [x] 7.3 Add the endpoint `GET /api/export/mermaid` that exports the currently visible state machine with ID-only labels. It passes the matching IDs whenever matches are emphasized on screen (`Emphasize`, `ShowOnlyAllPaths` and `ShowOnlyShortestPath`; PRD requirement 42). It returns the result as a file download named `<model name>.mmd`.
  - [x] 7.4 Add a **Save As** menu with **Mermaid** and **JPG** items. Mermaid downloads from the endpoint.
  - [x] 7.5 Build a small JPG save dialog with a **Scale** setting (1×, 2× or 3×; default 2×) so labels stay readable (PRD requirement 40a), and a **Save** button.
  - [x] 7.6 Save the JPG in the browser with `cy.jpg({ full: true, scale, bg: '#ffffff', output: 'blob' })` and download it as `<model name>.jpg`. Hide the blue selected-node outline before exporting and restore it afterwards.
  - [x] 7.7 Disable **Save As** when no model is loaded or the visible graph is empty.
  - [x] 7.8 Manual check: zoom into one corner and save a JPG, then confirm the image contains the whole graph. Save Mermaid in Emphasize mode and in a Show Only mode and render it (for example at mermaid.live) to confirm the labels show state IDs only and the matches are red and bold.
  - [x] 7.9 Open the standard save dialog (`showSaveFilePicker`) for both formats, so the user chooses the file name and location (PRD requirement 43). Fall back to a normal download in browsers without it (Firefox and Safari).
  - [x] 7.10 Refuse JPG images over 50 million pixels, because larger ones could make the page hang.

- [x] 8.0 Verify against the console and write documentation
  - [x] 8.1 Add `ViewerConsistencyTests`: for each sample model and a set of filter files, check that the matching state IDs equal the IDs from `statemaker.console filter --list`, and that the `ShowOnlyAllPaths` states and transitions equal the output of `statemaker.console filter`.
  - [x] 8.2 Add a test that switching from each mode back to `ShowAll` returns the same states, transitions and variables as the originally loaded model.
  - [x] 8.3 Add a test that every `machine_*.json` sample file loads into `ViewerSession` without errors, except `machine_empty_states.json` and `machine_invalid_nonexistent_nodes_in_transitions.json`, which are invalid on purpose and must be rejected.
  - [x] 8.4 Generate a model with at least 500 states (using a build definition from `samples/` or `sampledata/`, or a new one), then check by hand that loading, filtering, panning and zooming have no noticeable delays. Record the result in the architecture doc. (Measured with `samples/large-build.json`, 528 states, in headless Chrome. Drawing took 4.4–5.2 seconds, so the layout was made faster.)
  - [x] 8.5 Write `docs/statemaker-viewer-usage.md`: how to start the viewer, command-line options, loading models, the filter modes, and saving.
  - [x] 8.6 Write `docs/architecture/viewer-architecture.md`: the server/browser split, the API endpoints, `ViewFilter` and display modes (including how Show shortest path only breaks ties, and that both Show Only options leave out unreachable matches), the filter-loading rules (first load uses Emphasize, later loads keep the mode, Clear filter), and why filters run on a fresh copy of the model.
  - [x] 8.7 Add links to the new docs in `README.md` and `docs/README.md`.
  - [x] 8.8 Run `dotnet build --configuration Release --warnaserror` and `dotnet test`, and check that the CI coverage threshold still passes.
