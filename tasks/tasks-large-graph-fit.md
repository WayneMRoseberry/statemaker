# Tasks: Graphs Too Large for the Screen

Product requirements: 25 to 26b of [prd-viewmachine-ui.md](prd-viewmachine-ui.md), and 15, 27 and 34 of [prd-ui-load-build.md](prd-ui-load-build.md). Test requirement: oracle A-20 of [prd-rich-ui-tests.md](prd-rich-ui-tests.md).

This came from finding A-20 of the rich UI tests: after a build of 1000 states in a chain, the viewer showed the middle of the graph, without the start state and without saying that states were off screen. **Fit** could not show the whole graph either.

## Relevant Files

- `src/StateMaker.Viewer/wwwroot/js/viewer.js` - `fitToScreen`, `renderGraph`, `zoomBy` and the `minZoom` option.
- `src/StateMaker.Viewer/wwwroot/index.html`, `css/viewer.css` - The note.
- `src/StateMaker.Viewer/UiElementIds.cs` - The ID of the note.
- `src/StateMaker.UITests/PageObjects/GraphArea.cs`, `PageSnapshot.cs` - Reading the note.
- `src/StateMaker.UITests/Helpers/Oracles/LayoutOracles.cs`, `StepContext.cs` - Oracle A-20.
- `src/StateMaker.UITests/Tests/Support/OracleTests.cs` - Good and bad examples for A-20.
- `src/StateMaker.UITests/Tests/RichStories/` - The browser tests.
- `docs/statemaker-viewer-usage.md`, `docs/architecture/viewer-architecture.md` - Documentation.

### Notes

- The status line and the message area must not change. Tests and oracles check their exact text, and a message would take space from the graph.

## Findings to Inspect

| Found by | What was seen | Status |
|---|---|---|
| Looking at a screenshot of the 1000-state chain after **Fit** | All 1000 states are inside the graph area, as requirement 25 says, but the zoom is 0.0047. Each state is about 0.3 pixels wide, so the area looks empty. Oracle A-20 cannot see this, because it checks places and not what is visible. | Closed. The product owner chose to draw states and lines thicker below a zoom of 0.05 (requirement 25a, tasks 1.6 and 3.6). |

## Tasks

- [x] 1.0 Change how the viewer fits graphs
  - [x] 1.1 Separate the automatic fit from the **Fit** button. Both use `fitToScreen` today.
  - [x] 1.2 **Fit** button: always show the whole graph (requirement 25). Cytoscape's `minZoom` of 0.05 prevents this today, so lower it when the graph needs it. Zooming out with the button or the mouse wheel must still stop at a sensible level.
  - [x] 1.3 Automatic fit: work out the zoom at which the whole graph fits. If it is 0.25 or more, fit as today. If it is less, set the zoom to 0.25, with the start state at the top and centered from left to right (requirement 26a). Keep 0.25 in one named constant.
  - [x] 1.4 If the start state is hidden, use the topmost visible state. In the Rules view, use the first rule.
  - [x] 1.5 Add the note "Graph is larger than the screen" in a corner of the graph area, clear of the zoom controls, with an ID in `UiElementIds` (requirement 26b). Hide it when **Fit** is clicked, and when the next graph fits or is empty.
  - [x] 1.6 Below a zoom of 0.05, draw states and lines thick enough to see, on a canvas over the graph (requirement 25a).

- [x] 2.0 Change oracle A-20 to the new rule
  - [x] 2.1 Add the note to the page object and the snapshot.
  - [x] 2.2 After **Fit**: the whole graph is on screen, whatever its size, and there is no note.
  - [x] 2.3 After an automatic fit: either the whole graph is on screen and there is no note, or the zoom is 0.25, the start state (or its replacement from 1.4) is on screen, and the note is shown.
  - [x] 2.4 Report a graph that is treated as too large although it would fit at 0.25 or more. Work this out from the drawn positions and sizes, not from the viewer's own decision. Edge labels also take space in the fit, so allow for them close to the limit.
  - [x] 2.5 Add good and bad examples for each case to `OracleTests`.

- [x] 3.0 Test the behavior in the browser
  - [x] 3.1 A 1000-state chain opens at the start state, with the note. **Fit** then shows all 1000 states and hides the note.
  - [x] 3.2 A small machine is fitted as before, without the note.
  - [x] 3.3 A filter that hides the start state of a large machine opens at the topmost visible state. A filter that leaves few states fits them and hides the note.
  - [x] 3.4 Run the rich suite. `LB06_ViewerMaximum_IsReported` must have no A-20 finding. Then close A-20 in "Findings to Inspect" of `tasks-rich-ui-tests.md`.
  - [x] 3.5 Run all tests in the solution without the environment variable.
  - [x] 3.6 After **Fit** on the 1000-state chain, check in a picture of the page that the chain can be seen. This test must fail without 1.6.

- [x] 4.0 Update the viewer's usage and architecture documents: how large graphs open, what the note means, and what **Fit** does.
