# StateMaker Viewer Usage

The StateMaker Viewer shows state machines as interactive graphs in your web browser. You can load a build definition file, look at its rules and build the state machine, or open a state machine you already have. You can then look at the variables of each state, use a filter to find the states you care about, and save the result as a state machine file, an image or a Mermaid diagram.

The viewer runs on your own computer and works offline. Your files are not sent anywhere.

## Quick Start

You need the .NET 9 SDK. From the root of the repository, start the viewer:

```
dotnet run --project src/StateMaker.Viewer
```

Your default browser opens. Then:

1. Choose **Load Build** and pick `samples/simple-build.json`. The page shows its rules.
2. Choose **Build**. The page shows the state machine.

Press **Ctrl+C** in the console to stop the viewer.

There are more files to try in `src/StateMaker.Tests/sampledata/`: the `build_*.json` files are build definitions, the `machine_*.json` files are models and the `filter_*.json` files are filters. The files with `invalid` in their name, and `machine_empty_states.json`, are broken on purpose.

## Command Line

```
StateMaker.Viewer [<state-machine-file>] [--port <n>] [--no-browser]
```

| Argument or option | Description | Default |
|--------------------|-------------|---------|
| `<state-machine-file>` | State machine JSON file to show | none; load one from the page |
| `--port <n>` | Port of the local web server, from 1 to 65535 | `5000` |
| `--no-browser` | Start without opening a browser | off |

When you use `dotnet run`, put these after `--`:

```
dotnet run --project src/StateMaker.Viewer -- machine.json --port 5050
```

The console prints the address, for example `http://localhost:5050`. Open it yourself if the browser does not open. An invalid port or an unknown option prints a usage message and exits with code 1.

If the file cannot be loaded, the viewer still starts. The console and the page both show the reason, and you can load another file from the page.

## Loading a Model

Choose **Load Model** and pick a state machine JSON file. These are the files written by `statemaker.console build`, and by `export` or `filter` with `--format json`. A [build definition file](./statemaker-console-usage.md#build-definition-file-format) is not a state machine; open it with **Load Build** instead.

Loading a model removes the current filter and build file. If the file is not valid, the viewer shows an error and keeps the model you had.

## Building from a Build File

Choose **Load Build** and pick a [build definition file](./statemaker-console-usage.md#build-definition-file-format). This removes the previous model, filter and build file. If the file is not valid, the viewer shows an error and keeps what you had.

The viewer shows the **Rules** view and does not build anything yet:

- Each rectangle is a rule, with its name, condition and transformations.
- The panel on the right shows the initial state and the configuration.
- The bottom line shows the number of rules and the limits the build will use.

Choose **Build** to build the state machine and show it in the **Machine** view. It works like a model you loaded yourself. Building again replaces it and removes the filter. If the build fails, for example because of a mistake in a condition, the viewer shows the reason and keeps what you had.

Build files with rules of type `custom` are not supported. Build those with `statemaker.console build`, then open the result with **Load Model**.

### Build Limits

The viewer always limits a build, so that rules without an end cannot run forever:

| Setting | When the build file does not set it | Highest value |
|---------|-------------------------------------|---------------|
| `maxStates` | 100 | 1000 |
| `maxDepth` | 50 | no maximum |

- A limit in the build file replaces the default, whether it is higher or lower. Each setting is separate: a file that sets only `maxStates` still gets a `maxDepth` of 50.
- Each limit must be 1 or more. The viewer does not load a build file with a lower limit.
- The viewer never builds more than 1000 states. If the build file asks for more, 1000 is used, marked "(viewer maximum)".
- If a limit stopped the build early, a message above the graph says which one.

The console does not have these limits. To build a larger state machine, use `statemaker.console build` and open the result with **Load Model**. For example, the viewer builds 486 states from `samples/large-build.json`, because the file does not set `maxDepth`, and the console builds all 528.

### Switching Views

Use **Rules** and **Machine** in the menu bar to switch between the two. The machine, filter and display mode stay as they are. **Filter** and **Save As** work on the machine, so they are disabled in the Rules view.

## Reading the Graph

- Each oval is a state, labeled with its state ID. The starting state has a thicker outline.
- Each arrow is a transition, labeled with the name of its rule.
- The line at the bottom shows how many states and transitions are visible.

| To do this | Do this |
|------------|---------|
| See the variables of a state | Click the state |
| Close the details | Click the state again, click an empty area, or click **×** |
| Zoom | Turn the mouse wheel, or use **+** and **−** |
| Move around | Drag an empty area |
| Show the whole graph, whatever its size | Click **Fit** |
| Move a state | Drag it |

In the details, text is shown in quotes, so `"5"` is text and `5` is a number. States you have moved go back to their automatic positions when the graph is drawn again with different states.

## Filtering

Choose **Filter**, then **Choose file…**, and pick a filter definition. The format is the same as for the console's `filter` command; see [Filter Definition File Format](./statemaker-console-usage.md#filter-definition-file-format).

The filter is applied as soon as you pick the file. The Filter screen then lists its rules, with the number of states each rule matches. A state matches the filter if **any** of the rules is true.

To change what is shown, pick a display mode and choose **Apply**:

| Display mode | What you see |
|--------------|--------------|
| **Show only filtered items → Show all paths to state** | The matching states, and every path to them from the starting state. This is the same result as `statemaker.console filter`. |
| **Show only filtered items → Show shortest path only** | The matching states, and one shortest path to each of them. |
| **Hide filtered items** | Everything except the matching states and their transitions. |
| **Emphasize filtered items** | Everything, with the matching states in red and bold. |
| **Show all items (no filter)** | Everything, as if there were no filter. The filter stays loaded, so you can switch back. |

Good to know:

- The first filter you load uses **Emphasize**. If you load another filter while one is loaded, the display mode stays as it is.
- Both **Show only** modes also show the matching states in red and bold.
- Both **Show only** modes leave out matching states that cannot be reached from the starting state. The number of matched states in the bottom line still includes them.
- If a rule adds attributes, they appear in the details of the matching states, except in **Show all items**.
- **Cancel** closes the screen without changing the display mode. It does not undo loading a filter file.
- **Clear filter** removes the filter.
- If a filter file is not valid, or refers to a variable the model does not have, the viewer shows an error and keeps the previous filter.

## Saving

**Save As** is available in the Machine view.

- **State Machine (JSON)** saves a file that **Load Model** and the console's `export` and `filter` commands can read. If a filter is active, the viewer first asks what to save:
  - **Full Machine** ignores the filter and leaves out the attributes it added.
  - **Visible states only** saves what is on screen, with those attributes. `-filtered` is added to the suggested file name.
- **Mermaid** saves a Mermaid flowchart (`.mmd`) with the state IDs, the rule names, and the matching states in red and bold. States have rounded ends, because Mermaid cannot draw true ovals.
- **JPG** first asks for a scale, which is 2× each time unless you choose another. A larger scale gives a sharper and larger image. States you have moved are saved where you put them.

Mermaid and JPG save the whole visible graph, whatever the zoom. When the filter hides every state, only the full machine can be saved. A machine built from `my-build.json` is saved as `my-build-machine`, so that it does not replace the build file.

You then choose the file name and location. Firefox and Safari do not let a page open a save dialog, so there the file goes to your downloads instead.

## Large State Machines

The viewer was tried with 528 states and 992 transitions (`samples/large-build.json`). Drawing a new graph of that size takes a second or two; panning and zooming stay smooth. See [Performance](./architecture/viewer-architecture.md#performance) for the measurements.

A new graph is normally fitted to the screen. If it is so large that its states would be too small to recognize, it opens at the starting state instead, and a note in the corner says "Graph is larger than the screen". The same happens after you change the filter or display mode, or switch views. If the filter hides the starting state, the graph opens at its topmost state. The Rules view opens at the first rule.

To see the rest, drag an empty area, zoom out, or click **Fit** to show the whole graph. A very large graph then shows only its shape: states are dots, and a long chain is a single line. Zoom in to see the states again.

Saving a large graph as a JPG can take several seconds, and the page does not respond while it is working. Images are limited to 50 million pixels. If the graph is too large for the scale you chose, the viewer says so before asking for a file name. Choose a smaller scale, use a filter to show fewer states, or save as Mermaid.

## Troubleshooting

| Problem | What to do |
|---------|------------|
| "could not start the web server" | Another program, or another viewer, is using the port. Choose a different one with `--port`. |
| The browser does not open | Open the address printed in the console. |
| "The file is not a valid state machine" | Check that you picked a state machine file and not a filter. Open a build definition with **Load Build**. |
| "Custom rules are not supported in the viewer" | Build the file with `statemaker.console build`, then open the result with **Load Model**. |
| "'maxDepth' must be 1 or more" (or 'maxStates') | Correct the limit in the build file, or remove it to use the default. See [Build Limits](#build-limits). |
| "uses the undefined variable" | A rule uses a name that is not in `initialState` and that no rule sets. Check the spelling, including upper and lower case. If you meant text, write it in single quotes: `"'done'"` and not `"done"`. |
| "The build stopped at the default limit" | Set `maxStates` or `maxDepth` in the build file. See [Build Limits](#build-limits). |
| "The build stopped at the viewer's maximum" | The viewer builds at most 1000 states. Use `statemaker.console build` for more. |
| "Graph is larger than the screen" | Part of the graph is off the screen. Drag to move around, or click **Fit** to see all of it. See [Large State Machines](#large-state-machines). |
| The graph is empty after filtering | Read the message in the graph area. The filter may match no states, or only states that cannot be reached. |

## Related Documentation

- [Console Usage Guide](./statemaker-console-usage.md)
- [Viewer Architecture](./architecture/viewer-architecture.md)
