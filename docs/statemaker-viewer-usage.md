# StateMaker Viewer Usage

The StateMaker Viewer shows a generated state machine as an interactive graph in your web browser. You can look at the variables of each state, use a filter to find the states you care about, and save the result as an image or a Mermaid diagram.

The viewer runs on your own computer and works offline. Your files are not sent anywhere.

## Quick Start

You need the .NET 9 SDK. From the root of the repository, build a state machine and open it:

```
dotnet run --project src/StateMaker.Console -- build samples/large-build.json -o machine.json
dotnet run --project src/StateMaker.Viewer -- machine.json
```

Your default browser opens with the graph. Press **Ctrl+C** in the console to stop the viewer.

There are smaller state machines to try in `src/StateMaker.Tests/sampledata/`: the `machine_*.json` files are models and the `filter_*.json` files are filters. The files with `invalid` in their name, and `machine_empty_states.json`, are broken on purpose.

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

Choose **Load Model** and pick a state machine JSON file. These are the files written by `statemaker.console build`, and by `export` or `filter` with `--format json`. A [build definition file](./statemaker-console-usage.md#build-definition-file-format) is not a state machine; run `build` on it first.

Loading a model removes the current filter. If the file is not valid, the viewer shows an error and keeps the model you had.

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
| Show the whole graph | Click **Fit** |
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

**Save As** saves the whole visible graph, whatever the zoom. It is disabled when no states are visible.

- **Mermaid** saves a Mermaid flowchart (`.mmd`) with the state IDs, the rule names, and the matching states in red and bold. States have rounded ends, because Mermaid cannot draw true ovals.
- **JPG** first asks for a scale. A larger scale gives a sharper and larger image. States you have moved are saved where you put them.

You then choose the file name and location. Firefox and Safari do not let a page open a save dialog, so there the file goes to your downloads instead.

## Large State Machines

The viewer was tried with 528 states and 992 transitions (`samples/large-build.json`). Drawing a new graph of that size takes a second or two; panning and zooming stay smooth. See [Performance](./architecture/viewer-architecture.md#performance) for the measurements.

Saving a large graph as a JPG can take several seconds, and the page does not respond while it is working. Images are limited to 50 million pixels. If the graph is too large for the scale you chose, the viewer says so before asking for a file name. Choose a smaller scale, use a filter to show fewer states, or save as Mermaid.

## Troubleshooting

| Problem | What to do |
|---------|------------|
| "could not start the web server" | Another program, or another viewer, is using the port. Choose a different one with `--port`. |
| The browser does not open | Open the address printed in the console. |
| "The file is not a valid state machine" | Check that you picked a state machine file and not a build definition or a filter. |
| The graph is empty after filtering | Read the message in the graph area. The filter may match no states, or only states that cannot be reached. |

## Related Documentation

- [Console Usage Guide](./statemaker-console-usage.md)
- [Viewer Architecture](./architecture/viewer-architecture.md)
