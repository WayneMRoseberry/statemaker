# Viewer Architecture

## Overview

The viewer (`src/StateMaker.Viewer`) is a local web application with two parts:

- A **server** (ASP.NET Core minimal API) that loads files, builds state machines, runs filters and keeps the current state.
- A **browser page** (plain JavaScript and [Cytoscape.js](https://js.cytoscape.org/)) that draws the graph and handles clicks, menus and dialogs.

Filters are evaluated only on the server, with the same library code as the console. The viewer therefore cannot disagree with `statemaker.console filter` about which states match. `ViewerConsistencyTests` checks this for every sample model with every sample filter. Builds also use the library, and `ViewerBuildConsistencyTests` compares them with `statemaker.console build` for every sample build file.

```mermaid
flowchart LR
    page["Browser page<br/>wwwroot/js/viewer.js"]
    api["Endpoints<br/>Program.cs"]
    session["ViewerSession<br/>build file, model, filter, mode, view"]
    filter["ViewFilter<br/>StateMaker library"]

    page -->|"JSON request"| api
    api --> session
    session --> filter
    session --> builder["StateMachineBuilder<br/>StateMaker library"]
    api -->|"whole visible graph"| page
```

The server listens on `localhost` only. It is meant for one user: there is one `ViewerSession` per process, so two browser tabs share the same model and filter. Every public member of `ViewerSession` takes a lock.

## Components

| File | Role |
|------|------|
| `Program.cs` | Starts the server, opens the browser, maps the endpoints, handles unexpected exceptions |
| `ViewerLog.cs` | Every message that the viewer logs |
| `ViewerOptions.cs` | Parses the command line |
| `ViewerSession.cs` | Holds the build file, model, filter, display mode and active view; runs builds; makes the graph and the JSON and Mermaid exports |
| `BuildFile.cs` | Reads and checks a build file, and applies the viewer's build limits |
| `GraphDto.cs`, `ApiMessages.cs` | Data sent to and from the page |
| `wwwroot/js/viewer.js` | Everything on the page |
| `wwwroot/lib/` | Local copies of the graph libraries, so the viewer works offline |
| `StateMaker/ViewFilter.cs` | Works out what is visible in each display mode |
| `StateMaker/ShortestPathFilter.cs` | The shortest-path mode |

`ViewFilter` is in the library and not in the viewer so that it can be tested without a server or a browser.

## API Endpoints

| Endpoint | Body | Purpose |
|----------|------|---------|
| `GET /api/graph` | | The current graph |
| `POST /api/model` | `{ fileName, content }` | Load a model and unload any filter |
| `POST /api/build-file` | `{ fileName, content }` | Load a build file and unload the model and filter |
| `POST /api/build` | | Build the loaded build file and unload any filter |
| `POST /api/view` | `{ view }` | Switch views; `view` is `Rules` or `Machine` |
| `POST /api/filter` | `{ fileName, content }` | Load a filter |
| `POST /api/filter/clear` | | Unload the filter |
| `POST /api/mode` | `{ mode }` | Change the display mode; `mode` is the name of a `ViewMode` value |
| `GET /api/export/mermaid` | | The visible graph as a `.mmd` file |
| `GET /api/export/json?scope=full\|visible` | | The full machine, or its visible part, as a state machine file |

All except the exports return the whole visible graph (`GraphDto`), and the page redraws from it. The page keeps no filter logic of its own, so the two sides cannot get out of step.

A request that cannot be carried out returns status 400 with `{ "error": "..." }` and leaves the session unchanged. An unexpected exception returns status 500 with a general message, and the details are only in the log. The page sends the *content* of a file and not its path, because browsers do not reveal paths.

The page runs requests that change the graph one at a time, in order. Without this, choosing **Apply** while a filter file was still loading could be lost.

JPG files are made in the browser, because only the browser has the drawing.

## Building

`ViewerSession.Build` exports the new machine with `JsonExporter` and stores that text in the same way as a loaded file. Filters, display modes and exports therefore need no code of their own for built machines. The build file is kept, so the user can go back to the rules.

A build can take long, so it runs outside the session's lock. The lock is taken again to store the result. If another file was loaded in the meantime, the result is discarded.

**Limits.** `BuildFile` decides the limits:

1. A value in the build file wins over the viewer's default (`maxStates` 100, `maxDepth` 50). Each setting is separate.
2. `AbsoluteMaxStates` (1000) wins over everything.

These are in the viewer and not in `BuilderConfig` or `BuildDefinitionLoader`, because the console uses those too and must keep building without limits.

**Checks on build files.** `BuildFile.Parse` refuses two things that the console accepts, so they are not checked in the library either:

- **A limit below 1.**
- **An undefined variable in a rule.** A variable is defined if it is in `initialState` or if any rule sets it, also a later one. NCalc finds the names, because a search in the text would mistake quoted text and function names for variables. NCalc also reports `null` as a name, which the check leaves out. An expression with invalid syntax is skipped, and the build reports it.

**Reporting limits.** The number of states does not show whether a limit cut the machine short: a complete machine can have exactly that many. `StateMachineBuilder.BuildWithReport` reports it instead. `maxStates` was reached if a new state was dropped, and `maxDepth` if a state at the maximum depth has a rule that applies. Only `BuildWithReport` does the second check, because `Build` never evaluates rules for those states.

**Custom rules.** `RuleFileLoader` loads the DLL of a custom rule while it reads the file. `BuildFile.Parse` therefore looks for custom rules in the JSON first, and refuses the file before any DLL is opened.

## Display Modes

`ViewFilter.Apply(modelJson, filter, mode)` returns the visible state machine, the IDs of the visible matching states, and the number of matching states in the whole model.

| `ViewMode` | Visible states | Matches emphasized |
|------------|----------------|--------------------|
| `ShowAll` | All; the filter is not evaluated | No |
| `Emphasize` | All | Yes |
| `ShowOnlyAllPaths` | Result of the existing `PathFilter` | Yes |
| `ShowOnlyShortestPath` | Result of `ShortestPathFilter` | Yes |
| `Hide` | All except the matches; may leave no starting state | No |

**Unreachable matches.** Both Show Only modes leave out matching states that cannot be reached from the starting state. The status line still counts them, and when no match can be reached the page says so.

**Shortest path ties.** `ShortestPathFilter` runs one breadth-first search from the starting state and remembers the transition that first reached each state. It then walks back from each match. When two paths are equally short, the one found first wins, following transitions in the order they have in the model. The result is therefore the same on every run.

**Order.** `PathFilter` returns states in search order. `ViewFilter` puts them back in model order, because the layout uses the order to decide which transition of a cycle points backwards. Without this, the starting state could be drawn away from the top.

## Why Filters Run on a Fresh Copy

`FilterEngine` adds attributes directly to the states it is given. If it ran on the loaded model, attributes from one filter would still be there after switching to another filter or to Show All.

So `ViewerSession` keeps the original JSON text, and `ViewFilter` imports it again on every call. Importing is fast compared with drawing, and it is simpler than copying or undoing changes. `ViewerConsistencyTests` checks that going from any mode to `ShowAll` gives back exactly the loaded model.

## Filter Loading Rules

- The first filter sets the mode to `Emphasize`, so the user sees an effect without losing any states.
- Loading a filter while another is loaded keeps the current mode.
- **Clear filter**, building, or loading a model or build file, removes the filter and returns to `ShowAll`. The next filter counts as the first again.
- A new filter is always evaluated once when it is loaded, even in `ShowAll`. A bad condition is then reported at once and not on a later mode change.
- If loading fails, the previous filter and mode stay.

## Drawing

Dagre lays the graph out in rows from the starting state down. Two choices keep large graphs responsive:

- **`ranker: 'tight-tree'`.** Dagre's default ranking method took most of the drawing time on large graphs. `tight-tree` was about six times faster on the 528-state model, and gave the same positions for all the sample models. The other fast method, `longest-path`, made some of them wider.
- **No new layout for the same graph.** When a request returns the same states and transitions, for example between Emphasize and Show All, the page only updates colors and data.

Rules have no connections, so the Rules view uses a plain grid in file order.

### Fitting the Graph to the Screen

There are two ways to fit, and both are in `viewer.js`:

- **`openView`** runs after every drawing. If the whole graph fits at a zoom of `AUTO_FIT_MIN_ZOOM` (0.25) or more, it shows all of it. If not, it uses that zoom, puts the starting state at the top, and shows the note `graph-size-note`.
- **`fitToScreen`** runs when the user clicks **Fit**. It always shows the whole graph and hides the note. Cytoscape.js does not zoom out past its `minZoom`, normally `MIN_ZOOM` (0.05), so both ways lower it when the whole graph needs less.

The note is not in the message area, because a message there makes the graph area smaller.

**Far view.** At a zoom below `MIN_ZOOM`, Cytoscape.js draws states and lines thinner than a pixel, and a chain of 1000 states cannot be seen at all. `drawFarView` then draws them again, a few pixels thick, on the canvas `far-view` over the graph. Making them larger with Cytoscape.js styles would also change the size of the graph, and so the fit and saved images. Lines go straight from state to state, because their routes cannot be told apart at that zoom.

The test hook does not report the far view, so the test of it looks at a picture of the page.

## Logging

The server uses the standard .NET logging, and shows its entries in the console. `Program.CreateApp` lets the viewer's own messages (category `StateMaker.Viewer`) through from Information, and those of ASP.NET from Warning. The viewer's messages are kept out of the Windows event log.

| Level | Meaning | Examples |
|-------|---------|----------|
| Information | Something was done | A file was loaded, a build finished, the view or display mode was set, a file was created |
| Warning | A file, build or request was refused. The user can cause this | A bad file, a failed build, a command-line file that does not exist |
| Error | A fault in the viewer | An unexpected exception |

- **One entry for each exception.** `HandleExceptions` is the outermost step of every request that the viewer adds. It logs an unexpected exception and answers the request, so ASP.NET never sees the exception and cannot log it again.
- **No contents.** Entries have file names and counts, but no file contents or variable values. The reason for a refusal is the text that the user sees, which can quote an expression from the file.
- **JPG files.** The browser makes these, so the page writes to the browser console instead: a message when a JPG is saved, and an error when it cannot be. An image that is over the size limit, or a cancelled save, is not an error.

## Test Hook

`window.stateMakerViewer.getDrawnGraph()` tells UI tests what is on screen, because they cannot look inside the drawing. The page itself does not use it.

| Part | Contents |
|------|----------|
| `nodes` | `id`, `kind` (`state` or `rule`), `label`, `x` and `y` of the center, `width`, `height`, `isStart`, `hasRedBorder`, `hasBoldLabel`, `isSelected` |
| `edges` | `id`, `source`, `target`, `label` |
| `view` | `zoom`, `panX`, `panY`, `isIdle` |

- **What is drawn.** The values come from the graph library's elements and their current styles, and not from the server's answer or CSS classes. Otherwise a test could not find a drawing fault. Elements that are not visible are left out. If a color or border in `graphStyle` changes, change the hook too.
- **Positions** are in CSS pixels on the page, so a test can click them.
- **Matches.** The red border and the bold label are separate, so that a test can see when one is missing. A match that is selected keeps both, and gets a blue ring around it.
- **Labels** have no zero-width spaces, which the page adds to the text of rules so that long words can wrap.
- **`isIdle`** is true when no request or save is running and nothing is left to draw. It is false until the first graph is drawn. It reads `requestedFrame`, which is internal to Cytoscape.js; check it when updating the library.
- **Read-only.** The hook returns copies, so nothing a caller does with them changes the page.

## JSON Export

Filters run on copies, so the loaded model never has attributes from a filter. The full export uses that model and the visible export uses the filtered copy. The server chooses the file name, and the page reads it from the `Content-Disposition` header.

## Mermaid Export

The viewer uses the library's `MermaidExporter` with `MermaidExportOptions`: state IDs only, oval states, quoted rule names and emphasized states. The options are off by default, so the console's output is unchanged.

Two of them work around Mermaid itself. Its ellipse shape fails to render in version 11, so ovals use the "stadium" shape. Rule names with characters such as `(` or `|` break the diagram unless they are quoted.

## Performance

Measured on December 30, 2026 with `samples/large-build.json` (528 states, 992 transitions), in headless Chrome on Windows 10 with 4 logical processors and 16 GB of memory. Other programs were using most of the processor, so an idle computer should do better.

| Action | Before the drawing changes | Now |
|--------|------|-----|
| Load the model | 4.4–5.2 s | 1.4–2.3 s |
| Change mode, same states visible | up to 7.4 s | 0.5 s or less |
| Change mode, 392–528 states visible, new layout | 0.9–5.2 s | 0.9–2.1 s |
| Pan and zoom (typical time per frame) | not measured (pan), 17 ms (zoom) | 17 ms or less |

Panning with the whole graph on screen had some slower frames, up to about 0.2 s.

These times are from picking the file, or choosing **Apply**, to the finished drawing. Nearly all of it is the browser: the server took under 0.1 s per request for a 500-state model.

**JPG size limit:** saving a JPG blocks the page while the image is drawn. A 210-state sample took 2–8 s, but at 2× (63 million pixels) and 3× it sometimes never finished when the computer was busy and short of memory. The viewer therefore refuses images over 50 million pixels (`MAX_IMAGE_PIXELS` in `viewer.js`).

## Related Documentation

- [Viewer Usage Guide](../statemaker-viewer-usage.md)
- [State Filtering](./state-filtering.md)
- [Export Formats](./export-formats.md)
- [Viewer PRD](../../tasks/prd-viewmachine-ui.md)
- [Build Files PRD](../../tasks/prd-ui-load-build.md)
