# PRD: State Machine Viewer UI

## 1. Introduction/Overview

StateMaker can build state machines and export them as JSON, DOT, GraphML, or Mermaid. To look at a generated state machine today, a user must export it and open it in a separate tool (Graphviz, a Mermaid renderer, a GraphML editor). None of those tools understand StateMaker filters, and none of them let the user click a state to see its variables.

This feature adds a **web-based viewer** for generated state machines. The user starts the viewer with a state machine JSON file, and a browser page shows the state machine as an interactive graph. The user can click states to see their variables, pan and zoom, load a filter file to change which states are shown or emphasized, load a different state machine, and save the graph as a JPG image or a Mermaid file.

**Goal:** Give users one place to explore a generated state machine visually, with filter support built in, without needing external graph tools.

## 2. Goals

1. Display any state machine JSON file produced by `statemaker.console build -o <file>` as an interactive graph in a web browser.
2. Let the user inspect every variable of any state with a single click.
3. Let the user apply a StateMaker filter definition file and choose how matching states are treated (show only, hide, emphasize, or ignore the filter).
4. Let the user pan and zoom to navigate large graphs.
5. Let the user save the currently filtered graph as a JPG image or a Mermaid file.
6. Reuse the existing StateMaker library (`JsonImporter`, `FilterDefinitionLoader`, `FilterEngine`, `PathFilter`, `MermaidExporter`) instead of re-implementing its logic.

## 3. User Stories

- **As a tester**, I want to open a generated state machine and see it as a graph, so I can understand its shape without reading JSON.
- **As a tester**, I want to click a state and see all of its variables, so I can understand what each state represents.
- **As a tester**, I want to load a filter that describes undesirable states and highlight those states in red and bold, so I can see where they sit in the overall machine.
- **As a business analyst**, I want to load a filter and show only the paths that lead to the matching states, so I can focus on the sequences of actions that reach important outcomes.
- **As a tester**, I want to hide states that match a filter, so I can remove noise (for example, error states) from a large graph.
- **As a user**, I want to turn the filter off and see every state again without reloading the model.
- **As a user**, I want to zoom and pan, so I can move around a graph that is too large to fit on screen.
- **As a user**, I want to save what I am looking at as a JPG or Mermaid file, so I can put it in a document or share it.
- **As a user**, I want to open a different state machine from a menu, without restarting the viewer.

## 4. Functional Requirements

### 4.1 Starting the Viewer and Loading Models

1. The viewer must be its own executable (`StateMaker.Viewer`), separate from `statemaker.console`, and must be startable from the command line with a state machine file as an argument, for example: `StateMaker.Viewer.exe <state-machine-file>`.
2. When started, the viewer must start a local web server and open the viewer page in the user's default browser. The address (for example `http://localhost:5000`) must also be printed to the console, so the user can open it manually if the browser does not open.
2a. The viewer must accept a `--port <n>` option that sets the port of the web server. When `--port` is not given, the viewer must use port **5000**. A port that is not a number, or is outside 1–65535, must print a usage message and exit with code 1.
2b. The viewer must accept a `--no-browser` option that starts the server without opening a browser (used for testing). An unknown option must print a usage message and exit with code 1.
3. When started with a file argument, the viewer page must display that state machine as soon as it opens.
4. The viewer must also be startable without a file argument. In that case the page opens with an empty graph area and a message telling the user to load a model from the menu.
5. The page must have a menu with a **Load Model** item. Selecting it must open a file picker, and the chosen file must replace the currently displayed state machine.
6. The viewer must accept only state machine JSON files in the format produced by `statemaker.console build` (and `export`/`filter` with JSON format). These are read with the existing `JsonImporter`.
7. If a model file is not found, is not valid JSON, or is not a valid state machine, the viewer must show a clear error message and keep displaying the previous model (if any). When started from the command line with an invalid file, the console must print the error and the page must open with the error message shown.
8. Loading a new model must clear any filter that was applied to the previous model.

### 4.2 Graph Display

9. The state machine must be drawn as a directed graph.
10. Each state must be drawn as an **oval** node.
11. Each node must be labeled with its state ID (for example `S0`).
12. The starting state must be visually distinguishable from other states (for example, a thicker border or a "start" marker).
13. Each transition must be drawn as an **arrow (directed edge)** from its source state to its target state.
14. Each edge must be labeled with the name of the rule (action or event) that causes the transition. This is the `RuleName` of the `Transition`.
15. When there are multiple transitions between the same two states, each must be drawn as a separate edge with its own label, and the labels must not sit on top of each other.
16. Self-transitions (a state transitioning to itself) must be drawn as a loop on that node.
17. The graph must be laid out automatically when a model is loaded, so that nodes do not overlap. A layered (top-to-bottom) layout starting from the starting state is preferred.

### 4.3 State Detail View

18. Clicking a node must open a detail view for that state.
19. The detail view must show the state ID and a list of **all** of the state's variables, with each variable's name and value.
20. If the state has attributes (from a filter), the detail view must list them separately from the variables, under their own heading.
21. Values must be shown in a way that makes their type clear: strings in quotes, numbers and booleans as plain values, and `null` shown as `null`.
22. The user must be able to close the detail view. Clicking a different node must show that node's details instead. Clicking the selected node again, or clicking anywhere in the graph area outside a node, must deselect the node (remove its highlight) and close the detail view. Panning and zooming must not deselect it.
22a. If the state shown in the detail view is no longer visible (because a filter or display mode hid it, the filter was cleared, or a new model was loaded), the detail view must close. If the state is still visible after a filter or mode change, the detail view must stay open and refresh, so attributes appear or disappear with the mode.

### 4.4 Pan and Zoom

23. The user must be able to zoom in and out using the mouse wheel.
24. The user must be able to pan the view by clicking and dragging on an empty part of the graph area.
25. There must be on-screen controls for **Zoom In**, **Zoom Out**, and **Fit to Screen**. Fit to Screen must size and center the view so the whole visible graph fits in the window, however small the graph then becomes.
25a. Every state and transition must stay visible at a zoom below 0.05, where it would otherwise be too thin to see. It must then be drawn at least a few pixels thick. This must not change the fit or saved images.
26. After a model is loaded or a filter mode is changed, the view must automatically fit the visible graph to the screen, unless the graph is too large (26a).
26a. A graph is too large when it would fit only at a zoom below 0.25. The automatic fit must then use a zoom of 0.25. In a direction in which the graph fits at this zoom, it must be centered. In the other direction, the view must be at the start state: at the top of the graph area, and centered from left to right, but never with empty space beside the graph while a part of it is off the screen on the other side. If the start state is hidden, the topmost visible state takes its place.
26b. While 26a applies, a note in the graph area must say "Graph is larger than the screen". It must disappear when the user clicks **Fit to Screen**, and when the next graph fits or is empty.

### 4.5 Filtering

27. The menu must have a **Filter** item that opens a filter screen (a dialog or panel).
28. The filter screen must let the user choose a filter definition file using a file picker. The file uses the existing filter definition format (`{ "filters": [ { "condition": ..., "attributes": ... } ] }`) and is read with the existing `FilterDefinitionLoader`.
29. The filter screen must show the name of the currently loaded filter file, or "No filter loaded."
29a. Choosing a filter file loads it immediately. **Cancel** only closes the filter screen without applying a changed display-mode choice; it does not undo loading a filter file.
29b. The filter screen must have a **Clear filter** button, enabled only when a filter is loaded. Clearing the filter unloads the filter file, shows the model with no filter (the same view as **Show all items (no filter)**), and the filter screen then shows "No filter loaded."
29c. When a filter is loaded, the filter screen must show its rules, read-only and in file order. For each rule it must show the condition exactly as written in the file, the number of states in the model that match that rule on its own, and the attributes the rule adds (shown as in requirement 21), if any. The rules and counts are shown in every display mode, including **Show all items (no filter)**. A filter file with no rules must show "This filter has no rules."
29d. The menu bar must show the name of the loaded filter file next to the model file name, marked "(off)" when the display mode is **Show all items (no filter)**. Nothing is shown when no filter is loaded.
30. The filter screen must let the user choose exactly one of the following display modes:
    - **Show only filtered items**, with a sub-option the user must also choose (see requirements 30a and 30b). **Show all paths to state** is selected by default.
    - **Hide filtered items**: show every state except the matching states. Transitions to or from a hidden state must also be hidden.
    - **Emphasize filtered items**: show every state and transition. Matching states must be drawn with a **red** outline and **bold** label text. Non-matching states keep the normal style.
    - **Show all items (no filter)**: show every state and transition with normal styling, as if no filter were loaded. The loaded filter file stays loaded, so the user can switch back to another mode without picking the file again.
30a. **Show only filtered items → Show all paths to state:** show the matching states plus every state and transition on any path from the starting state to a matching state. This must use the existing `PathFilter`, so the result is the same as the `statemaker.console filter` command. This option is implemented first.
30b. **Show only filtered items → Show shortest path only:** show the starting state, the matching states, and only the states and transitions on one shortest path from the starting state to each matching state. When two shortest paths have the same length, the same one must be chosen every time. This option is implemented after 30a.
30c. Both **Show only filtered items** options must treat the same cases the same way:
    - A matching state that cannot be reached from the starting state is **not** shown (this is how `PathFilter` and the console `filter` command already behave).
    - When no states match, or no matching state can be reached from the starting state, the graph is empty (see requirement 36).
    - The states shown by **Show shortest path only** are always a subset of the states shown by **Show all paths to state** for the same model and filter.
30d. In both **Show only filtered items** options, matching states must be drawn with the same **red** outline and **bold** label text as in **Emphasize filtered items** mode. States shown only because they are on a path to a match keep the normal style. This lets the user tell matches apart from the states needed to reach them.
30e. In **Hide filtered items** mode, the starting state is hidden like any other state if it matches the filter, and no start marker is shown.
31. A state "matches" the filter when at least one filter rule's condition evaluates to `true` for that state. This must use the existing `FilterEngine` so results are the same as the console `filter` command.
32. When a filter file is loaded and no filter was loaded before (at the start of a session, after **Clear filter**, or after loading a new model), the display mode must be set to **Emphasize filtered items**. When a filter file is loaded to replace one that is already loaded, the current display mode must be kept (for example, if the user was in **Hide filtered items**, the new filter is applied in **Hide filtered items** mode).
33. Applying a filter or changing the display mode must never change the loaded model itself. Switching to **Show all items (no filter)** must show the model exactly as it was loaded. (The developer must apply the filter to a copy of the model or re-load the original. See Technical Considerations.)
34. Attributes added by matching filter rules must appear in the state detail view (requirement 20) whenever a filter mode other than **Show all items (no filter)** is active.
35. If the filter file cannot be loaded (file not found, invalid JSON, a rule missing `condition`) or a condition fails to evaluate (for example, it refers to an undefined variable), the viewer must show the error message and keep the previous filter state unchanged.
36. If a filter matches no states, the viewer must show a message such as "Filter matched 0 states." In **Show only filtered items** mode the graph area will be empty, and the message must be shown there so the user knows why.
37. The page must show a status line with the number of states and transitions currently visible out of the totals in the model, and, when a filter is active, the number of states that matched. Format with a filter: "Showing 12 of 40 states · 15 of 52 transitions · 3 matched filter". Format without a filter: "Showing 40 of 40 states · 52 of 52 transitions".

### 4.6 Saving

38. The menu must have a **Save As** item with two choices: **JPG** and **Mermaid**.
39. Saving must include the **whole graph as currently filtered**, regardless of the current zoom or pan position. (For example, if the user is zoomed into one corner, the saved image still contains every visible state.)
40. **JPG:** the saved image must look the same as the graph on screen, including node shapes, edge labels, and emphasis styling (red, bold), with a white background.
40a. Saving a JPG must offer a **Scale** setting (1×, 2× or 3×). The default is 2×, which keeps state IDs and edge labels readable. It is selected each time the dialog opens, whatever was chosen before. An image over 50 million pixels must be refused with a message that suggests a smaller scale, because larger ones can make the page hang.
41. **Mermaid:** the saved file must contain a Mermaid flowchart (`flowchart TD`) of the currently visible states and transitions, produced with the existing `MermaidExporter`. It must show the same information as the screen: each node drawn as an oval (Mermaid's stadium shape, because current Mermaid versions cannot draw an ellipse) and labeled with its **state ID only** (no variables or attributes), each edge labeled with its rule name, and the starting state marked.
42. Whenever matching states are emphasized on screen (**Emphasize filtered items** mode and both **Show only filtered items** options), the Mermaid output must also mark those states with a red, bold style (for example, using a Mermaid `classDef` and `class` statement), so the emphasis is kept when the file is rendered.
43. Saving must open the standard save dialog, where the user chooses the file name and location. The suggested file name must be based on the model file name, for example `machine.jpg` or `machine.mmd`. Cancelling the dialog must save nothing. In browsers that do not let a page open a save dialog (Firefox and Safari), the file is downloaded under the suggested name instead.
43a. **Save As** must be disabled when no model is loaded or the visible graph is empty. *(Replaced by requirement 43 of [prd-ui-load-build.md](./prd-ui-load-build.md).)*

## 5. Non-Goals (Out of Scope)

- **Build definition files:** The viewer will not load build definition files (such as the `build_*` and `genbuild_*` sample files) or build state machines. Only already-built state machine JSON files are supported. (Planned for a later revision.) *(Replaced by [prd-ui-load-build.md](./prd-ui-load-build.md), which adds this.)*
- **Variables in saved Mermaid labels:** Saved Mermaid files show state IDs only, to match the screen. Including variables in viewer exports may be added later.
- **Other input formats:** DOT, GraphML, and Mermaid files cannot be loaded.
- **Other save formats:** Only JPG and Mermaid are supported for saving. PNG, SVG, DOT, GraphML, and JSON are not included.
- **Editing:** The user cannot add, remove, move permanently, or change states, transitions, variables, or filter rules in the viewer. *(Replaced by [prd-viewer-editing.md](./prd-viewer-editing.md), which adds editing of filter rules and of the variables and rules of build files. The states and transitions of a machine still cannot be edited directly.)*
- **Writing filters in the UI:** Filters come only from filter files. There is no text box for typing conditions. (The filter screen shows the loaded rules read-only; see requirement 29c.) *(Replaced by [prd-viewer-editing.md](./prd-viewer-editing.md), which adds this.)*
- **Multiple filters at once:** Only one filter file can be loaded at a time.
- **Custom styling from attributes:** Filter attributes are shown in the detail view but do not change node styling. The only emphasis style is red and bold.
- **Remote access and multiple users:** The viewer is a local, single-user tool. It does not need authentication, and it must only listen on the local machine (`localhost`).
- **Saving or restoring the view:** Zoom, pan, and node positions are not saved between sessions.

## 6. Design Considerations

### Page Layout

```
+--------------------------------------------------------------+
| [Load Model] [Filter] [Save As ▾]  machine.json · Filter: f.json |
+--------------------------------------------------------------+
|                                               | State S3      |
|        ( S0 )                                 |---------------|
|          | Submit                             | Variables     |
|          v                                    |  Status='Err' |
|        ( S1 )----Retry---->( S3 )             |  Retries=4    |
|                                               | Attributes    |
|                                [+] [-] [Fit] |  severity=... |
+--------------------------------------------------------------+
| Showing 12 of 40 states · 15 of 52 transitions · 3 matched    |
+--------------------------------------------------------------+
```

- The menu bar sits across the top.
- The graph fills the main area. Zoom controls sit in a corner of the graph area.
- The state detail view opens as a side panel on the right, so the graph stays visible.
- The status line sits along the bottom.

### Filter Screen

```
+----------------------- Filter -----------------------+
| Filter file: undesired.json        [Choose file...]  |
|                                                      |
| Rules (a state matches if any rule is true):         |
|  1. Status == 'Error'                      3 states  |
|     severity="high"                                  |
|                                                      |
| Display mode:                                        |
|  ( ) Show only filtered items                        |
|        ( ) Show all paths to state                   |
|        ( ) Show shortest path only                   |
|  ( ) Hide filtered items                             |
|  (•) Emphasize filtered items (red, bold)            |
|  ( ) Show all items (no filter)                      |
|                                                      |
| [Clear filter]                 [Cancel]  [Apply]     |
+------------------------------------------------------+
```

- The display-mode options and **Clear filter** are disabled until a filter file is loaded.
- The sub-options under **Show only filtered items** are enabled only when that mode is selected.

### Visual Styles

| Element | Style |
|---------|-------|
| State node | Oval, light fill, dark outline, state ID as label |
| Starting state | Same as a state node, with a thicker outline |
| Emphasized (matching) state | Red outline, bold label text. Used in Emphasize mode and both Show Only options |
| Transition | Arrow from source to target, labeled with the rule name |
| Selected state (detail view open) | Highlighted outline (for example blue) so the user can see which node is open |

## 7. Technical Considerations

- **Architecture:** The viewer is a small local web application: a .NET web server plus a browser page. The server loads files and runs the existing StateMaker library code; the browser page draws the graph and handles interaction. This keeps filter evaluation (NCalc expressions) in one place, so the viewer always gives the same results as the console commands.
- **Where the code lives:** The viewer is a new project, `src/StateMaker.Viewer`, that builds its own executable and references the `StateMaker` library. It does not depend on `StateMaker.Console`, and the console application does not launch it. This keeps web-server dependencies out of the console application. The projects currently target `net6.0`; the viewer should match unless there is a reason to upgrade.
- **Reuse these existing classes:**
  - `JsonImporter` to read the state machine file.
  - `FilterDefinitionLoader.LoadFromJson` to read the filter file content (the browser uploads the file's content, not a path).
  - `FilterEngine.Apply` to find matching states and apply attributes. It returns `FilterResult.SelectedStateIds`.
  - `PathFilter.Filter` for the **Show all paths to state** option. The **Show shortest path only** option needs a new breadth-first shortest-path class in the `StateMaker` library.
  - `MermaidExporter` for saving Mermaid.
- **Do not modify the loaded model:** `FilterEngine.Apply` adds attributes to the states of the machine it is given, and `State.Equals` includes attributes. Keep the original model unchanged and run filters on a fresh copy (for example, re-import from the original JSON) every time a filter or mode is applied.
- **Mermaid output to match the screen:** `MermaidExporter` currently puts every variable and attribute in node labels and does not output node styles. Requirements 41 and 42 need new optional settings on `MermaidExporter`: state-ID-only labels, and a set of state IDs to style as emphasized. When these settings are not used, the exporter's output must stay exactly the same, so the console commands do not change.
- **Graph drawing in the browser:** Use an existing JavaScript graph library rather than drawing by hand. The library must support: oval nodes, labeled directed edges, multiple edges and loops between nodes, automatic layered layout, mouse pan/zoom, node click events, and exporting the full graph (not just the visible area) as a JPG. Cytoscape.js with the dagre layout extension is one library that meets all of these.
- **Hide mode and disconnected states:** In **Hide filtered items** mode, some remaining states may no longer be reachable from the starting state. They must still be shown; the layout must handle disconnected parts of the graph.
- **Large graphs:** Generated state machines can contain hundreds or thousands of states. The viewer should stay usable (pan and zoom without long pauses) with at least 500 states.
- **Security:** The web server must bind only to `localhost`. It reads only the files the user picks or passes on the command line.
- **Implementation order:** Build the application so it is usable immediately. Order the work so that the user can start the viewer after each step and see the most recent change in action.

## 8. Success Metrics

- Every sample state machine file in the repository (the `machine_*.json` files in `src/StateMaker.Tests/sampledata/`) loads and displays without errors.
- For a given model and filter file, the states shown in **Show all paths to state** mode are exactly the states in the output of `statemaker.console filter <model> <filter>`.
- For a given model and filter file, the states marked as matching in the viewer are exactly the states in the output of `statemaker.console filter <model> <filter> --list`.
- Switching to **Show all items (no filter)** after any other mode shows the same states, transitions, and variables as when the model was first loaded.
- A saved Mermaid file renders correctly in a standard Mermaid renderer and contains exactly the visible states and transitions.
- A saved JPG contains every visible state, even when the user was zoomed in when saving.
- A 500-state model can be loaded, filtered, panned, and zoomed without noticeable delays.
- All existing StateMaker tests continue to pass.

## 9. Open Questions

1. **Command or separate project:** Should the viewer be started with a new `statemaker.console view` command, or as its own executable (for example `statemaker.viewer machine.json`)?
ANSWER: its own executable
2. **Port:** Should the viewer use a fixed port, pick any free port, or accept a `--port` option?
ANSWER: accept a --port option with a default fixed port if not specified
3. **"Matching states only" edges:** In **Show only filtered items → Matching states only**, should the starting state always be shown for context, even if it does not match?
ANSWER: always show the starting state and any states necessary to get to the filtered state. This is now a user choice between "Show all paths to state" and "Show shortest path only" (requirements 30a and 30b).
4. **Node labels:** Should node labels show only the state ID, or also a short summary of key variables (as the DOT and Mermaid exports do)? Showing all variables on every node can make large graphs hard to read.
ANSWER: for now only show the state ID - user can drill in to see state variables
5. **JPG size limits:** Very large graphs can produce very large images. Should there be a maximum image size or a scale option when saving?
ANSWER: a scale option when saving with a default scale that keeps models readable at a reasonable level
