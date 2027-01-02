# Tasks: Traversals in the Viewer

Source PRD: [prd-viewer-traversals.md](prd-viewer-traversals.md)

"PRD 22" refers to a numbered requirement in the source PRD, "PRD 7.3" to a section, and "Answer 1" to an answer in its section 9. Where an answer differs from a requirement, the answer applies: answer 1 adds a largest limit to PRD 11, and answer 2 replaces the rule about attributes in PRD 47.

## Relevant Files

New file names are suggestions.

### Library: `src/StateMaker/`

- `TraversalGenerator.cs` - Add a way to generate with a limit and learn whether the set is complete.
- `TraversalSet.cs` - New. The traversals, and why the set is incomplete if it is.
- `ExportType.cs` - Only read: the list of types comes from here.
- `JsonExporter.cs`, `MermaidExporter.cs` - Share their value writing and escaping. Their output must not change.

### Viewer server: `src/StateMaker.Viewer/`

- `Traversals/TraversalResult.cs` - New. What was generated, and the states it was generated from. Never changes after it is created.
- `Traversals/TraversalJsonWriter.cs` - New. The JSON format of PRD 7.1.
- `Traversals/TraversalMermaidWriter.cs` - New. The left-to-right flowchart.
- `Traversals/TraversalTypes.cs` - New. The types to offer, with their explanations.
- `TraversalEndpoints.cs` - New. The endpoints, called from `Program.cs` as `EditingEndpoints.cs` is.
- `BuildFile.cs` - Has the enum `ViewerView`, which needs the value `Traversals`.
- `ViewerSession.cs` - Generate, keep, mark and remove traversals.
- `Program.cs`, `ApiMessages.cs`, `GraphDto.cs`, `ViewerLog.cs` - New endpoints, messages and log entries.
- `UiElementIds.cs` - The ID of every new element in `index.html`.

### Viewer page: `src/StateMaker.Viewer/wwwroot/`

- `js/traversals/traversal-controls.js` - New. Type, limit and **Generate**.
- `js/traversals/traversal-layout.js` - New. Turns traversals into nodes and arrows with positions. Does not need Cytoscape.
- `js/viewer.js`, `index.html`, `css/viewer.css` - The third view, drawing, details and saving.

### Tests

- `src/StateMaker.Tests/TraversalLimitTests.cs` - New. Limits and completeness in the generator.
- `src/StateMaker.Tests/Traversals/TraversalJsonWriterTests.cs`, `TraversalMermaidWriterTests.cs`, `TraversalTypesTests.cs` - New.
- `src/StateMaker.Tests/ViewerTraversalTests.cs` - New. Traversals with `ViewerSession`.
- `src/StateMaker.Tests/ViewerTraversalHttpTests.cs` - New. The new endpoints.
- `src/StateMaker.Tests/ViewerTraversalConsistencyTests.cs` - New. Comparison with the console.
- `src/StateMaker.UITests/Tests/Components/TraversalControlsTests.cs`, `TraversalLayoutTests.cs` - New. Page components without the viewer.
- `src/StateMaker.UITests/Tests/Traversals/` - New. Simple end-to-end tests.
- `src/StateMaker.UITests/PageObjects/TraversalView.cs` - New page object.

### Documentation

- `docs/statemaker-viewer-usage.md`, `docs/architecture/viewer-architecture.md`, `docs/architecture/export-formats.md`, `README.md`, `docs/README.md`
- `tasks/prd-viewer-traversals.md`

### Notes

**How to work**

- **Test first (PRD 7.6).** Sub-tasks that start with "Tests" come before the code they cover. Run them, see them fail for the expected reason, and then write the code.
- **What to cover.** Every branch and condition; every error; loops that run zero, one and many times, and that stop early; every value of an enumeration; and invalid input.
- **Do not change existing tests.** At the end of each parent task, every existing test must pass without modification. If one fails, the new code is probably wrong. Never relax a check to make it pass: report the conflict and ask.
- **End-to-end tests stay simple.** One plain path for each feature. Put detailed cases in unit and component tests.
- `TestBattery` has a time check (100 ms for each state) that fails now and then on untouched code. Read the reason of a failure before blaming a change.

**Commands**, run in the root folder of the repository

- Unit tests: `dotnet test src/StateMaker.Tests`. One class: add `--filter "FullyQualifiedName~TraversalLimitTests"`.
- UI tests: `dotnet test src/StateMaker.UITests`.
- Rich UI tests, which are skipped unless asked for: `$env:STATEMAKER_RICH_UI = "1"`, then `dotnet test src/StateMaker.UITests --filter "Suite=RichStories"`.
- CI builds with `--warnaserror` and requires 80% line coverage.

**Design rules**

- The page never calculates traversals. It sends a type and a limit, and draws what the server returns.
- The screen, the JSON file and the Mermaid file come from the same stored `TraversalResult`. Saving never generates again.
- A refused request returns status 400 with `{ "error": "..." }` and changes nothing.
- Insert text into the page with `textContent` or `value`, never as HTML.
- `UiElementIdsTests` compares the `id`s in `index.html` with `UiElementIds.cs`.
- Do not change the console or its output.

**Machines to test with (PRD 7.6)**

A single state; a chain; a cycle; a self-loop; two transitions between the same two states; states that cannot be reached; no starting state. Make them once in a shared helper.

## Instructions for Completing Tasks

**IMPORTANT:** As you complete each task, you must check it off in this markdown file by changing `- [ ]` to `- [x]`. This helps track progress and ensures you don't skip any steps.

Example:
- `- [ ] 1.1 Read file` → `- [x] 1.1 Read file` (after completing)

Update the file after completing each sub-task, not just after completing an entire parent task.

## Tasks

- [ ] 0.0 Create feature branch
  - [ ] 0.1 Check out the branch for this feature (`feature/traversals-in-viewer` already exists)
  - [ ] 0.2 Run the unit tests and UI tests before changing anything, and note any test that already fails

- [ ] 1.0 Let the library's traversal generator stop at a limit and report whether the set is complete, with no change for the console (PRD 12 to 15, 20, 7.3)
  - [ ] 1.1 Define `TraversalSet`: the traversals, whether the limit stopped generation, whether a path was cut at 100 transitions, and how many states cannot be reached. The set is complete only if none of these applies.
  - [ ] 1.2 Tests that fix today's behavior of `TraversalGenerator.Generate` where the existing tests do not: AllPaths returns more than 1024 traversals for a machine that has them, and AllStatePairs stops at 1024. These must pass before and after the change.
  - [ ] 1.3 Tests for the limit, for each of the four types: one below, exactly at and one above the number of traversals; a limit of 1; a limit below 1, which must be refused. Exactly at the number means complete (PRD 14). The traversals must be the first ones of the full set, with the same IDs and names.
  - [ ] 1.4 Test that AllPaths stops early: a machine with a huge number of paths, such as 40 layers of two states each, and a limit of 10 must finish at once (PRD 12).
  - [ ] 1.5 Add a new method, for example `GenerateUpTo(stateMachine, exportType, limit)`, that returns a `TraversalSet`. Leave the signature and the result of `Generate` as they are. Share the code inside, and do not copy the algorithms. To know whether more traversals exist, look for one more than the limit and do not return it.
  - [ ] 1.6 Tests for the path length, with AllPaths: a chain of 100 transitions is complete, and one of 101 is not (PRD 15). Two starts of a path can be the same after the cut; do not remove either.
  - [ ] 1.7 Report a cut path. `DfsAllPaths` stops at the length without looking further, so check there whether a transition to a state that was not visited is left.
  - [ ] 1.8 Tests and code for counting states that cannot be reached: none, one and several, and an unreachable cycle.
  - [ ] 1.9 Run all existing tests. Compare the console's output before and after for some sample machines, for every export type and format. It must be identical.

- [ ] 2.0 Write traversals as JSON, with the option to include or leave out filter attributes, and as left-to-right Mermaid (PRD 44 to 48, 50 to 52, 7.1, 7.4, answer 2)
  - [ ] 2.1 Define `TraversalResult`: the type, the limit, the `TraversalSet`, the states with their variables and attributes, the IDs of the matching states, the starting state and the model's file name. Copy what can change, because the filter and the machine may change later (PRD 23).
  - [ ] 2.2 Write one method that turns a traversal into its steps: the starting state without an action, and then one step for each transition. Test it with no transitions, one, several, and a state that is visited twice. The JSON, the Mermaid file and the page must all use these steps.
  - [ ] 2.3 Tests for the JSON: the format of PRD 7.1; no traversals, one and several; an empty `variables` object; a variable named `stateId` or `action`; text, whole and decimal numbers, `true`, `false` and `null` keep their type; the name starts with the number of transitions, as in the console's file; `isComplete` is `false` for each of the three reasons.
  - [ ] 2.4 Tests for attributes: with the option on, a state that has attributes gets an `attributes` object beside `variables`, and a state without any does not. With the option off, no step has one. An attribute with the same name as a variable must not replace it.
  - [ ] 2.5 Write `TraversalJsonWriter`, with the option as a parameter. Reuse `JsonExporter.WriteJsonValue`: it is private, so make it `internal` or move it, without changing what it does. Check how lists and objects are written, and keep the same behavior as the state machine file.
  - [ ] 2.6 Tests for Mermaid: `flowchart LR`; one subgraph for each traversal, with its ID and name; a state visited twice is two nodes; node IDs are unique in the file; state IDs without variables; matching states are red and bold; the starting state is marked; names with `"`, `|`, `<`, `&`, brackets and line breaks.
  - [ ] 2.7 Write `TraversalMermaidWriter`. Use node IDs made of the traversal ID and the step number, such as `T1_0`, and never of state IDs, which can have characters that Mermaid refuses. Share the escaping of `MermaidExporter`.
  - [ ] 2.8 Paste results into a real Mermaid renderer and check that the rows run from left to right and are stacked with T1 at the top. Mermaid can place subgraphs that are not connected side by side or ignore their direction. If it does, try `direction LR` in each subgraph, or invisible links between the subgraphs. Note the result here.

- [ ] 3.0 Add traversals to the server: types, generating from the visible machine, the out-of-date mark, removing them on load, and saving (PRD 4.2 to 4.5, 4.8, 7.5)
  - [ ] 3.1 Tests and code for the list of types: every value of `ExportType` except `Default`, in order, each with an explanation (PRD 5). A type without an explanation, for example one added later, must still be listed (PRD 6).
  - [ ] 3.2 Add `Traversals` to `ViewerView`. Tests for `SetView`: refused without a machine, and the traversals stay when the view changes and changes back (PRD 1, 4). Check every place that compares with `ViewerView.Machine` or `ViewerView.Rules`, so that filters work in the new view (PRD 17).
  - [ ] 3.3 Tests for generating with `ViewerSession`, for every type with every display mode (PRD 16): no traversal has a hidden state or transition, and matching states are marked only in the modes that mark them.
  - [ ] 3.4 Tests for refusals, each with a message in plain words: no machine, no visible states, no starting state, an unknown type, `Default`, and a limit that is 0 or negative (PRD 11, 18, 19). Earlier traversals must still be there, unchanged, after a refusal (PRD 24).
  - [ ] 3.5 Add generating to `ViewerSession`, from `_view?.StateMachine ?? _model`. Generating can take long, and the session's lock would stop all other requests. See how `Build` handles this, and do the same if measurements show that it is needed.
  - [ ] 3.6 Tests for the out-of-date mark (PRD 21, 22). Set by: loading, applying and clearing a filter, changing the display mode, and building. Not set by: changing the view, editing the build file, choosing the same mode again, and a request that is refused. Removed by generating. Not shown if there are no traversals.
  - [ ] 3.7 Tests that out-of-date traversals do not change: compare the JSON and Mermaid output, attributes included, before and after each change in 3.6 (PRD 23).
  - [ ] 3.8 Tests that **Load Model**, **Load Build** and **New Build** remove the traversals and reset the type and limit, and that a file that is refused does not (PRD 25).
  - [ ] 3.9 Add the mark and the removal to `ViewerSession`. Put each in one private method that the other methods call.
  - [ ] 3.10 Define what the page gets. Add only a short summary to `GraphDto` (available types, type, limit, counts, mark), because the whole graph is sent after almost every request. Send the traversals themselves from their own endpoint. Send each state once, and let the steps refer to it by ID, or the answer repeats the same variables thousands of times.
  - [ ] 3.11 HTTP tests and endpoints: generate, get the traversals, save as JSON with the option for attributes, and save as Mermaid. Follow `EditingEndpoints.cs` for errors, and check that an unexpected body gets status 400.
  - [ ] 3.12 Tests and code for file names: `cart-traversals-AllStates.json` and `.mmd`, with the type of the stored traversals and not the one selected (PRD 42). Saving without traversals is refused (PRD 41), and saving an incomplete or out-of-date set is allowed (PRD 43).
  - [ ] 3.13 Add log entries to `ViewerLog.cs`: the type, limit, counts, time and whether the set is complete. No variable values or state IDs (PRD 7.5). Follow `ViewerLoggingTests`.

- [ ] 4.0 Add the Traversals view to the page: view button, type, limit, Generate, messages and status line (PRD 4.1 to 4.5)
  - [ ] 4.1 Component tests for the controls: types and explanations from the given list; the first type selected; the limit starts at 1024; empty, `0`, negative, decimal and letters are refused with a message next to the box; valid input gives the type and the number; **Generate** works with Enter; every input has a label.
  - [ ] 4.2 Write `traversal-controls.js` in the style of the components in `js/editors`, and load it in `index.html`.
  - [ ] 4.3 Add the **Traversals** button to the view switch, and the bar with the controls above the graph, shown only in this view. Call `cy.resize()` when it appears or goes away, as `setPanelVisible` does. Add the new IDs to `UiElementIds.cs`.
  - [ ] 4.4 Change `updateViewSwitch` and `renderGraph` for three views. Much of the code asks only `isRulesView`, and treats everything else as the machine: go through each use. In the new view, the filter name, the filter's marks and **Filter** must work as in the Machine view.
  - [ ] 4.5 Get the traversals from the server when they are needed: after generating, and when the page is refreshed in this view. Use `whileBusy` and `updateGraph`, so that the busy state and the order of requests stay correct (PRD 9). Ignore an answer that belongs to an earlier set.
  - [ ] 4.6 Show the text for the empty view: how to start, or why nothing could be generated (PRD 3, 18, 19).
  - [ ] 4.7 Show the messages for an incomplete set: the limit, the path length and states that cannot be reached (PRD 13, 15, 20). They must stay while the set is shown, and several can apply at once. Existing notices, such as the one about the filter, must not replace them.
  - [ ] 4.8 Show the out-of-date mark of the traversals (PRD 22) and the existing mark of the machine in this view (PRD 25). The texts must make clear which is which.
  - [ ] 4.9 Write the status line: type, traversals and transitions, with "1 traversal" and "1 transition" in the singular (PRD 10).
  - [ ] 4.10 Add the page object `TraversalView` and simple end-to-end tests: generate and read the status line; change the filter and see the mark; generate again and see it go away; switch views and back.

- [ ] 5.0 Draw the traversals as stacked left-to-right rows, with zoom, scrolling and state details (PRD 4.6, 4.7)
  - [ ] 5.1 Tests for the layout: no traversals, one and several; a single state (PRD 33); rows in order from top to bottom; the same left edge; each step to the right of the one before; a repeated state gives two nodes; no two rows share a node; node IDs are unique (PRD 26 to 29).
  - [ ] 5.2 Write `traversal-layout.js`. Calculate the positions from the row and step numbers, without dagre (PRD 7.4). Make the columns wide enough for the longest state ID and action name, so that names do not cover each other or a node (PRD 31). `viewer.js` has the widths it uses for nodes and labels.
  - [ ] 5.3 Draw each row's label, such as "T3: 4 steps - Reach S7", above the row (PRD 30). Draw it in Cytoscape, for example as a node without a border, so that it zooms along and appears in the JPG. It must not react to clicks.
  - [ ] 5.4 Draw the states with the existing styles for the start and for matches (PRD 32). The label must be the state ID and not the node ID: the style uses `data(id)` for both the label and the width, so give state nodes a label of their own without changing the Machine view. Mark only the first node of a row as the start, unless users expect the mark on later visits too.
  - [ ] 5.5 Make sure that states cannot be moved in this view, so that rows stay in order. Dragging must always scroll. The Machine view must keep its behavior.
  - [ ] 5.6 Check zoom, **Fit**, the mouse wheel and `drawFarView`, which must not draw the row labels as states. Long sets are tall and narrow, so check that the zoom can go far enough out.
  - [ ] 5.7 Open large sets at the first traversal, with its label visible and the "Graph is larger than the screen" note (PRD 35). `firstNode` and `openView` start from the first state of the machine, in a layout from top to bottom.
  - [ ] 5.8 Show details of a clicked node: state ID, variables, attributes, traversal and step (PRD 36, 37). `showStateDetails` and `refreshDetailPanel` use the node ID as the state ID; separate the two. Only the clicked node is marked (PRD 38).
  - [ ] 5.9 Close the panel after generating again (PRD 39) and when the view changes. It must stay open when only the out-of-date mark changes, and show the values from when the traversals were generated (PRD 23).
  - [ ] 5.10 Extend the test hook `getDrawnGraph()` with the row labels and the state ID of each node. Add properties only: the UI tests and oracles use the existing ones.
  - [ ] 5.11 Simple end-to-end tests: rows are stacked and run from left to right; labels do not overlap; clicking the second visit of a state shows the right step; zoom and **Fit** work.
  - [ ] 5.12 Look at the result yourself with several sample machines, with long rule names, and with a filter in Emphasize mode.

- [ ] 6.0 Save traversals from the page as JSON, JPG and Mermaid (PRD 4.8, answer 2)
  - [ ] 6.1 In the Traversals view, offer **Traversals (JSON)**, **JPG…** and **Mermaid** under **Save As**, and in the Machine view what it offers now (PRD 40). Disable **Save As** if there are no traversals (PRD 41).
  - [ ] 6.2 Add the option for attributes: a small dialog before saving the JSON, with a check box "Include attributes added by the filter". It is on by default. Show the dialog only if the traversals have attributes, as the existing JSON dialog appears only with a filter.
  - [ ] 6.3 Save JSON and Mermaid with the existing `saveExport`, so that the save dialog, cancelling, and Firefox and Safari work as for other files.
  - [ ] 6.4 Save the JPG with the existing dialog, scale and size checks. Use the file name of PRD 42, and change the message for an image that is too large: a smaller scale, a lower limit, a filter or Mermaid (PRD 49). Change "Saves the whole visible graph" in the dialog if it does not fit.
  - [ ] 6.5 Check that the JPG has all rows and their labels, and no mark on the selected state.
  - [ ] 6.6 End-to-end tests: save each format and check the name and the content; the option on and off; cancel; save an out-of-date set; the menu of the Machine view is unchanged.

- [ ] 7.0 Find a reasonable largest limit by measuring how long generating, drawing and saving take, agree on it with the user, and enforce it (PRD 11, 7.4, answer 1)
  - [ ] 7.1 Choose test cases: limits of 100, 500, 1024, 2000, 5000 and 10000, with short traversals (about 5 steps), long ones (about 50) and very long ones (100). Include a real sample and a machine with 1000 states, which is the most that the viewer builds. Write the cases as a script or a skipped test, so that they can be run again.
  - [ ] 7.2 Measure for each case, in a Release build: the time to generate, the size of the answer, the time until the rows are drawn, the response of zooming and scrolling, the memory of the browser tab, the time to save each format, and whether the JPG fits the size limits. Note the computer and the browser.
  - [ ] 7.3 Write a table of the results here. The total number of steps may matter more than the number of traversals. If so, say so, and consider a limit on the steps as well.
  - [ ] 7.4 If 1024 traversals, the first value, are already too slow, find the slow part and improve it before choosing a limit. For example, leave out arrow names when zoomed far out.
  - [ ] 7.5 **Stop and ask the user.** Show the table, recommend a largest limit, say what happens above it, and wait for the decision. Ask also if the first value of 1024 should change. Note the decision here and under answer 1 in the PRD.
  - [ ] 7.6 Tests and code for the decision, on the server and in the controls: at the largest limit, and one above it, which is refused with a message that names the largest limit. Keep the number in one place, on the server, and send it to the page.
  - [ ] 7.7 The message for an incomplete set must not say "Raise the limit" when the limit is already the largest (PRD 13).

- [ ] 8.0 Verify against the console and the success metrics, and update the documentation (PRD 7.5, 7.6, 8)
  - [ ] 8.1 Add `ViewerTraversalConsistencyTests`: for every valid sample model and every type, compare the viewer's JSON with `statemaker.console export` (metric 1). IDs, names and transitions must be the same. Leave out cases that a limit cuts short, and list them in the test, so that none is skipped without notice.
  - [ ] 8.2 Compare filtered traversals with the console's export with the same filter, for the mode "Show only: all paths". The order can differ, because `ViewFilter` puts the states back in the order of the model: compare the sets, and note any real difference here.
  - [ ] 8.3 Tests for coverage (metric 2): AllStates visits every reachable visible state, and AllTransitions uses every transition from one. AllPaths never visits a state twice, so it does not use self-loops; do not test it for transition coverage.
  - [ ] 8.4 Check metrics 3, 4 and 5 against the tests from the earlier tasks, and add what is missing. For metric 4, compare the JSON file, the Mermaid file and `getDrawnGraph()` for one set.
  - [ ] 8.5 Check coverage of the new code, and add tests for branches that are not covered.
  - [ ] 8.6 Try the whole feature by hand in Chrome and Firefox, and once with only the keyboard.
  - [ ] 8.7 Update `docs/statemaker-viewer-usage.md`: the view, the types, the limit, filters, the mark, saving, and entries under Troubleshooting. Write for people who test software and do not know the code.
  - [ ] 8.8 Update `docs/architecture/viewer-architecture.md` (components, endpoints, why traversals are stored with their states, the measurements of 7.3) and `docs/architecture/export-formats.md` (both JSON formats and how they differ, and both Mermaid forms). Update `README.md` and `docs/README.md` if needed.
  - [ ] 8.9 Update the PRD, so that it matches what was built: PRD 11 (largest limit), PRD 47 and 7.1 (attributes).
  - [ ] 8.10 Build in Release with `--warnaserror`, and run all tests a last time, including the rich UI tests (metric 6).

- [ ] 9.0 Bugs found along the way. Add each bug here when it is found. Finish this task before the last full test run (8.10).
