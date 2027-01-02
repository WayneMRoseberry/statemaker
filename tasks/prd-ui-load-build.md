# PRD: Load and Build from Build Files in the Viewer

## 1. Introduction/Overview

The StateMaker Viewer (`src/StateMaker.Viewer`) shows state machines that have already been built. To look at a machine described by a **build definition file** (called a "build file" below), a user must first run `statemaker.console build`, save the result, and then load that result in the viewer. The viewer cannot show the rules the machine came from.

This feature lets the user do all of this in the viewer: load a build file, see its rules as a graph along with its initial state and configuration, build the state machine, look at it, switch between the rules and the machine, and save the machine as a JSON file.

**Goal:** Let a user go from a build file to a saved state machine without leaving the viewer.

This PRD extends [prd-viewmachine-ui.md](./prd-viewmachine-ui.md), called "the viewer PRD" below. Everything in that document still applies unless this one says otherwise.

### Terms

| Term | Meaning |
|------|---------|
| Build file | A JSON file with `initialState`, `rules` and optional `config`. See [Build Definition File Format](../docs/statemaker-console-usage.md#build-definition-file-format). |
| Machine | A state machine, either built from a build file or loaded with **Load Model**. |
| Rules view | The new view, which shows the rules, initial state and configuration of the loaded build file. |
| Machine view | The existing view, which shows the machine as a graph of states and transitions. |

## 2. Goals

1. Load any build file that uses only declarative rules, and show one node for each rule, together with the initial state and configuration.
2. Build a machine from the loaded build file with one menu command.
3. Produce the same machine as `statemaker.console build` when both use the same limits.
4. Prevent a build file without limits from running forever, and tell the user when a limit cut the machine short.
5. Let the user switch between the rules and the machine without losing either one.
6. Let the user save the machine as a JSON file that the viewer and the console can load again.

## 3. User Stories

- **As a tester**, I want to load a build file in the viewer, so I can work with it without using the console.
- **As a tester**, I want to see each rule with its condition and transformations, so I can check the rules without reading JSON.
- **As a tester**, I want to see the initial state and configuration next to the rules, so I can see everything that decides what gets built.
- **As a tester**, I want to build the machine from a menu, so I can see right away what the rules produce.
- **As a tester**, I want to switch between the rules and the machine, so I can work out which rule caused something I see in the machine.
- **As a tester**, I want to be told when a limit stopped the build early, so I do not mistake a partial machine for a complete one.
- **As a user**, I want to save the machine I built, so I can use it later or with the console.
- **As a user**, I want to choose between saving the full machine and only the part my filter shows, so I can share just the part that matters.

## 4. Functional Requirements

### 4.1 Loading a Build File

1. The menu must have a **Load Build** item, separate from **Load Model**. Selecting it must open a file picker for `.json` files.
2. When a valid build file is chosen, the viewer must load it and show its rules in the Rules view. It must **not** build the machine automatically.
3. Loading a build file must remove the previous build file, the previous machine and any filter.
4. If the file cannot be loaded, the viewer must show a clear error message and keep everything that was loaded before. This covers at least:
   - an empty file or invalid JSON
   - a missing `initialState` or `rules`
   - a rule without a `name` or `condition`
   - an invalid `config` value, such as an unknown `explorationStrategy` or a `maxStates` that is not a whole number
   - a `maxStates` or `maxDepth` that is less than 1 (requirement 4a)
   - a rule that uses an undefined variable (requirement 4b)
4a. `maxStates` and `maxDepth` must each be 1 or more when the file sets them. The message must name the setting and its value, for example: "Could not load 'my-build.json': 'maxDepth' must be 1 or more, but is 0."
4b. A variable is **undefined** when it is used in the condition or a transformation of a rule, but is not in `initialState` and is not set by a transformation of any rule in the file. The message must name the rule, the expression and the variable. Because a common cause is text without quotes, it must also suggest single quotes. For example: "Could not load 'my-build.json': Rule 'Go' uses the undefined variable 'done' in 'done'. If you meant text, write it in single quotes: 'done'."
    - A variable that another rule sets is **not** an error, even if it has no value at the start. Rules may depend on each other in this way.
    - An expression with invalid syntax cannot be checked for variables. It is still reported when the machine is built (requirement 28).
4c. Requirements 4a and 4b apply only in the viewer. `statemaker.console` must not change. This makes the two inconsistent; see open question 4.
5. A build file that contains any rule of type `custom` must be refused with a message such as: "Could not load 'my-build.json': custom rules are not supported in the viewer. Use statemaker.console to build this file." The viewer must refuse the file **before** any DLL named in it is loaded.
6. The menu bar must show the name of the loaded build file.
7. Loading a file with **Load Model** must remove the loaded build file, because the new machine does not come from it. If **Load Model** fails, the build file must be kept.

### 4.2 Rules View

8. The Rules view must show exactly one node for each rule in the build file, in file order (left to right, then top to bottom).
9. Each node must show, as text inside the node:
   - the rule's name
   - its condition, exactly as written in the file
   - its transformations, one per line, as `variable = expression` with the expression exactly as written in the file
10. A rule with no transformations must show "No transformations" in place of the list.
11. Rule nodes must be rectangles, so they are easy to tell apart from the oval state nodes.
12. No arrows or lines may be drawn between rule nodes.
13. Long text must wrap inside the node. Text must not be cut off, and nodes must not overlap.
14. Two rules with the same name must still be shown as two separate nodes.
15. Zoom, pan and **Fit** must work as they do in the Machine view. The view must fit all nodes on screen when the build file is loaded. If they are too large for that, requirements 26a and 26b of the viewer PRD (`prd-viewmachine-ui.md`) apply, with the first rule in place of the start state.
16. Clicking a rule node must not open the state detail panel. The node already shows everything about the rule.
17. In the Rules view, the status line must show the number of rules and the limits the build will use, marking each limit that comes from a viewer default or from the absolute maximum (requirement 22a). For example: "2 rules · max states 1000 · max depth 50 (default)".
17a. The Rules view must show the build file's **initial state** and **configuration** in a side panel to the right of the rules. The panel must be open whenever the Rules view is shown, and must not be shown in the Machine view.
    - **Initial state:** every variable with its value, shown so that its type is clear (viewer PRD, requirement 21). If there are none, show "The initial state has no variables."
    - **Configuration:** `maxStates`, `maxDepth` and `explorationStrategy`, with the values the build will use. Each one that the file does not set must be marked "(default)". A `maxStates` lowered to the absolute maximum must be marked "(viewer maximum)".
18. If the build file has no rules, the graph area must show "This build file has no rules." The user can still build it; the machine then has only the starting state.

### 4.3 Building the Machine

19. The menu must have a **Build** item. It must be enabled only when a build file is loaded, and must be available in both views.
20. Selecting **Build** must build the machine from the loaded build file, using its `initialState`, `rules` and `config`.
21. The viewer must use these defaults for limits that are missing from the build file:

    | Setting | Default in the viewer |
    |---------|-----------------------|
    | `maxStates` | 100 |
    | `maxDepth` | 50 |

22. Each default must apply separately. For example, a file that sets only `maxStates` still gets a `maxDepth` of 50. A limit that is set in the file must be used as written, even if it is higher than the default, except as requirement 22a says.
22a. The viewer must never build more than 1000 states. This absolute maximum is separate from the default and always wins: if the build file sets a higher `maxStates`, the viewer must use 1000.
23. The defaults and the absolute maximum must apply only in the viewer. `statemaker.console build` must keep having no limits by default.
24. If a limit cut the machine short, the viewer must show a message that names the limit, its value, and whether it was a viewer default. If both limits cut the machine short, the message must name both.
    - **Limit set in the build file:** the message must only name the limit, because the user chose it and may want the build to stop there. For example: "The build stopped at the build file's depth limit of 5."
    - **Viewer default:** the message must also say that the machine may be incomplete, and which setting changes the limit. For example: "The build stopped at the default limit of 100 states. The machine may be incomplete. To change this, set maxStates in the build file."
    - **Absolute maximum:** the message must say that the machine may be incomplete, and that the console can build more states. For example: "The build stopped at the viewer's maximum of 1000 states. The machine may be incomplete. Use statemaker.console to build more states."
25. The message in requirement 24 must **not** appear when the machine is complete, even if its size happens to equal a limit (for example, a machine that has exactly 100 states and no more to find). See "Detecting that a limit was reached" in section 7.
26. While the build runs, the page must show that it is working (for example, "Building…"), and the user must not be able to start a second build.
27. If the build succeeds, the viewer must switch to the Machine view and show the new machine, fitted to the screen as in requirements 26 to 26b of the viewer PRD.
28. If the build fails (for example, because a condition is not a valid expression), the viewer must show the error message, stay in the current view, and keep the previous machine and filter, if any.
29. Building again must replace the previous machine and remove any filter, in the same way as loading a new model does.
30. A built machine must support everything a loaded machine supports: state details, filters, display modes, and saving.

### 4.4 Switching Between Views

31. The page must have a control to switch between **Rules** and **Machine**, which shows which view is active.
32. The control must behave as follows:

    | What is loaded | Rules | Machine |
    |----------------|-------|---------|
    | Nothing | Disabled | Disabled |
    | Build file, not built yet | Enabled | Disabled |
    | Build file, built | Enabled | Enabled |
    | Machine from **Load Model** | Disabled | Enabled |

33. Switching views must not rebuild the machine, and must not change the machine, the filter or the display mode. Going from Machine to Rules and back must show the same states and transitions, with the same emphasis.
34. Switching views must fit the shown graph to the screen, as in requirements 15 and 27, and close the state detail panel.
35. **Filter** and **Save As** must be disabled in the Rules view, because both work on the machine.
36. Refreshing the browser page must keep the loaded build file, the machine, the filter and the active view.

### 4.5 Saving the Machine as a File

37. The **Save As** menu must have a new item, **State Machine (JSON)**, next to **Mermaid** and **JPG**.
38. It must work for both built machines and machines loaded with **Load Model**.
39. When a filter is loaded and the display mode is anything other than **Show all items (no filter)**, selecting the item must first ask what to save:
    - **Full Machine** (selected by default): every state and transition, ignoring the filter. Attributes added by the filter must not be included.
    - **Visible states only**: only the states and transitions currently shown, including attributes added by the filter.
40. When no filter is active, the viewer must save the full machine without asking.
41. The file must use the same JSON format as `statemaker.console build`, so that **Load Model** and the console's `export` and `filter` commands can read it.
42. Saving must use the standard save dialog, with the same behavior as the other formats (viewer PRD, requirement 43). The suggested file name must be:

    | What is saved | Suggested name | Example |
    |---------------|----------------|---------|
    | Machine built from `<name>.json` | `<name>-machine.json` | `simple-build-machine.json` |
    | Machine loaded from `<name>.json` | `<name>.json` | `machine.json` |
    | Visible states only | As above, with `-filtered` added | `simple-build-machine-filtered.json` |

    The `-machine` part prevents the user from overwriting the build file by accident. Mermaid and JPG files saved from a built machine must use the same base name, for example `simple-build-machine.mmd`.
43. **This changes requirement 43a of the viewer PRD.** In the Machine view, **Save As** must be enabled whenever a machine is loaded, even if the filter hides every state, because the full machine can still be saved. When no states are visible, **Mermaid**, **JPG** and the **Visible states only** choice must be disabled.

## 5. Non-Goals (Out of Scope)

- **Editing:** The user cannot add, change, reorder or delete rules, the initial state or the limits in the viewer. *(Replaced by [prd-viewer-editing.md](./prd-viewer-editing.md), which adds this.)*
- **Custom rules:** Build files with `custom` rules are not supported in this version. They may be added later.
- **Connections between rules:** The Rules view does not show which rules can follow each other or which variables they share.
- **Saving the Rules view:** The rules cannot be saved as JPG, Mermaid or JSON. *(Replaced by [prd-viewer-editing.md](./prd-viewer-editing.md) for JSON: the build file can be saved. JPG and Mermaid are still not possible.)*
- **Filtering rules:** Filters apply only to the machine.
- **Cancelling a build:** There is no Cancel button. The default limits keep builds short unless the build file sets high limits itself.
- **Loading a build file from the command line:** `StateMaker.Viewer <file>` still accepts only a state machine file.
- **Watching for changes:** If the build file changes on disk, the user must load it again.
- **Console changes:** The commands, options and output of `statemaker.console` do not change.

## 6. Design Considerations

### Rules View

```
+--------------------------------------------------------------------+
| [Load Model] [Load Build] [Build] [Filter] [Save As ▾]             |
| View: [•Rules] [ Machine]                        large-build.json  |
+--------------------------------------------------------------------+
|                                              | Build file          |
| +-------------------+ +--------------------+ |---------------------|
| | Pack              | | Ship               | | Initial state       |
| |                   | |                    | |  packed   0         |
| | When: packed < 31 | | When: shipped <    | |  shipped  0         |
| | packed = packed+1 | | packed             | | Configuration       |
| +-------------------+ | shipped = shipped+1| |  maxStates  1000    |
|                       +--------------------+ |  maxDepth   50      |
|                                              |     (default)       |
|                              [+] [-] [Fit]   |  exploration...     |
+--------------------------------------------------------------------+
| 2 rules · max states 1000 · max depth 50 (default)                 |
+--------------------------------------------------------------------+
```

In this picture, **Filter**, **Save As** and **Machine** are disabled, because nothing has been built yet.

### Save State Machine Dialog

```
+------------ Save State Machine ------------+
|  (•) Full Machine                          |
|  ( ) Visible states only                   |
|                                            |
|                      [Cancel]  [Save...]   |
+--------------------------------------------+
```

Follow the style of the existing JPG and Filter dialogs in `wwwroot/index.html`.

## 7. Technical Considerations

Read [viewer-architecture.md](../docs/architecture/viewer-architecture.md) first. The main design rule there also applies here: the server does the work and holds the state, and the page only draws what the server sends.

- **Reuse these existing classes:**
  - `BuildDefinitionLoader.LoadFromJson` to read the build file. The page sends the file's content, not its path.
  - `StateMachineBuilder.Build` to build the machine.
  - `JsonExporter` to write the machine as JSON.
- **Treat a built machine like a loaded one:** `ViewerSession` keeps the machine's JSON text and runs filters on a fresh copy of it. The simplest approach is to export the built machine with `JsonExporter` and pass that text through the same code that loads a model. Filters, display modes and exports then work without changes. Note that the method that loads a model will also need to remove the build file (requirement 7), and a build must not do that.
- **Check for custom rules first:** `RuleFileLoader` loads the DLL of a custom rule while it reads the file. To meet requirement 5, check the `type` of every rule in the JSON *before* calling `BuildDefinitionLoader`. The loader ignores upper and lower case in `type`, so the check must too.
- **Reading rule details:** `DeclarativeRule` keeps its condition and transformations in private fields. Add read-only properties for them, so the Rules view shows what the loader actually read.
- **Applying the defaults:** After loading, `BuilderConfig.MaxStates` and `MaxDepth` are `null` when the file does not set them. Fill in the defaults in the viewer, not in `BuilderConfig` or `BuildDefinitionLoader`, because the console uses those too. Keep a record of which values were defaults for requirements 17 and 24.
- **Detecting that a limit was reached:** `StateMachineBuilder` does not report this today, other than in log messages. Comparing the number of states with the limit is not enough, because a complete machine can have exactly that many. The builder needs a way to report it without changing the machines it builds:
  - `maxStates` cut the machine short if a rule produced a new state that was not added.
  - `maxDepth` cut the machine short if a state at the maximum depth had at least one rule available. The builder currently skips such a state without checking its rules.
- **Error types:** Loading can throw `JsonParseException` and `InvalidOperationException`, and also `FormatException` for a value such as `"maxStates": 1.5`. Building can throw `ExpressionEvaluationException`. All of them must become a readable message (status 400), as in the existing endpoints.
- **Rule node IDs:** Use the rule's position in the file as the node ID, not its name, because names can repeat.
- **Layout:** With no arrows, the layered layout used for machines does not suit rules. A simple grid is enough.
- **Threads:** Every public member of `ViewerSession` takes a lock. A long build that holds the lock blocks every other request, so consider building outside the lock and taking it only to store the result.
- **Documentation:** Update `docs/statemaker-viewer-usage.md` and `docs/architecture/viewer-architecture.md`. The usage guide currently tells users to run `build` in the console first.
- **Implementation order:** Each step should leave the viewer usable. A suggested order is: load a build file and show rules, build, switch views, then save as JSON.

## 8. Success Metrics

- Every `build_*.json` and `genbuild_*.json` file in `src/StateMaker.Tests/sampledata/`, and every file in `samples/`, loads and shows one node per rule.
- For each of those files, the built machine has the same states, variables and transitions as the output of `statemaker.console build` when the console is given the same limits (with the viewer's defaults written into the file where a limit is missing).
- A build file with a rule that never stops applying (for example, `count = count + 1` with the condition `true`) and no limits finishes, and shows the message from requirement 24.
- A machine saved with **Full Machine** and loaded again with **Load Model** has the same states and transitions, whichever filter was active when it was saved.
- A build file with a custom rule is refused, and a test confirms that its DLL was not loaded.
- A build file with a limit below 1, or with an undefined variable, is refused on load, and what was loaded before is kept.
- All existing StateMaker tests continue to pass.

## 9. Open Questions

1. **Should a default limit apply when the file already sets the other one?** Requirement 22 says yes. One effect is that the repository's own `samples/large-build.json` is cut short: it sets `maxStates` to 1000 but not `maxDepth`, so the viewer builds 486 states where the console builds all 528. The user is told about this (requirement 24). The alternative is to use the defaults only when the file sets **neither** limit; since either limit alone is enough to stop a build, that is still safe. If requirement 22 stays, consider adding a `maxDepth` to that sample.
ANSWER: requirement 22 stays. A limit in the build file wins over the default, and an absolute maximum of 1000 states wins over both (requirement 22a).
2. **Should the Rules view show the initial state?**
ANSWER: yes, and the configuration too (requirement 17a).
3. **What should limits below 1 and undefined variables do?** Found while designing the rich UI tests ([prd-rich-ui-tests.md](./prd-rich-ui-tests.md)). The viewer accepted both without a message.
ANSWER: both are errors when the build file is loaded (requirements 4a to 4c). `samples/simple-build.json` has an undefined variable (`blueai`, which was meant as text) and must be corrected.
4. **Should the console refuse the same build files as the viewer?** With requirements 4a and 4b, a build file can be refused by the viewer and still build in the console:

    | Build file | Viewer | `statemaker.console build` today |
    |---|---|---|
    | `maxStates` or `maxDepth` below 1 | Refused | Builds only the starting state. No message, exit code 0 |
    | Undefined variable in a condition | Refused | The variable counts as `null`, so the rule may never apply. No message, exit code 0 |
    | Undefined variable in a transformation | Refused | The variable is set to `null`, or to what the expression gives with `null`. No message, exit code 0 |

    The console also differs from its own guide: `docs/statemaker-console-usage.md` says that an undefined variable is an error with exit code 1. When this is addressed, use the definition of "undefined" in requirement 4b for both, and consider moving the checks into the library so that they exist only once. Existing library tests build with limits of 0, so they would need to be considered too.
ANSWER: deferred. The inconsistency is accepted for now and will be addressed later.
