# StateMaker Viewer Usage

The StateMaker Viewer shows state machines as interactive graphs in your web browser. You can make a build file, or load one, change its rules in forms and build the state machine. You can also open a state machine you already have. You can then look at the variables of each state, make or load a filter to find the states you care about, and save the result as a state machine file, an image or a Mermaid diagram.

The viewer runs on your own computer and works offline. Your files are not sent anywhere.

## Quick Start

You need the .NET 9 SDK. From the root of the repository, start the viewer:

```
dotnet run --project src/StateMaker.Viewer
```

Your default browser opens. Then:

1. Choose **Load Build** and pick `samples/simple-build.json`. The page shows its rules.
2. Choose **Build**. The page shows the state machine.

To change something, choose **Rules**, click a rule, and then choose **Build** again. To start with nothing, see [Your First Build File](#your-first-build-file).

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

Loading a model removes the current filter and build file. The viewer first asks about [changes you have not saved](#changes-you-have-not-saved). If the file is not valid, the viewer shows an error and keeps the model you had.

## Building from a Build File

A build file describes a state machine: how it starts, and the rules that lead from one state to the next. Choose **New Build** to start an empty one, or choose **Load Build** and pick a [build definition file](./statemaker-console-usage.md#build-definition-file-format). Both remove the previous model, filter and build file. If the file is not valid, the viewer shows an error and keeps what you had.

The viewer shows the **Rules** view and does not build anything yet:

- Each rectangle is a rule, with its name, when it applies and what it changes, in plain words.
- The panel on the right shows the initial state, the configuration and a list of the rules. You can [change all of them](#editing-a-build-file).
- The bottom line shows the number of rules and the limits the build will use.

Choose **Build** to build the state machine and show it in the **Machine** view. It works like a model you loaded yourself. Building again replaces it, and removes the filter unless you [keep it](#keeping-the-filter-after-a-build). If the build fails, for example because of a mistake in a condition, the viewer shows the reason and keeps what you had.

Build files with rules of type `custom` are not supported. Build those with `statemaker.console build`, then open the result with **Load Model**.

### Build Limits

The viewer always limits a build, so that rules without an end cannot run forever:

| Setting | When the build file does not set it | Highest value |
|---------|-------------------------------------|---------------|
| `maxStates` | 100 | 1000 |
| `maxDepth` | 50 | no maximum |

You can set both limits in the viewer: in the Rules view, choose **Edit…** under **Configuration**.

- A limit in the build file replaces the default, whether it is higher or lower. Each setting is separate: a file that sets only `maxStates` still gets a `maxDepth` of 50.
- Each limit must be 1 or more. The viewer does not load a build file with a lower limit.
- The viewer never builds more than 1000 states. If the build file asks for more, 1000 is used, marked "(viewer maximum)".
- If a limit stopped the build early, a message above the graph says which one.

The console does not have these limits. To build a larger state machine, use `statemaker.console build` and open the result with **Load Model**. For example, the viewer builds 486 states from `samples/large-build.json`, because the file does not set `maxDepth`, and the console builds all 528.

### Switching Views

Use **Rules** and **Machine** in the menu bar to switch between the two. The machine, filter and display mode stay as they are. **Filter** and **Save As** work on the machine, so they are disabled in the Rules view. **Save Build File…** is in the Rules view.

## Editing a Build File

You change a build file in forms, in the Rules view. You do not need to know how the file is written: type values as they are, without quotes, and the viewer writes them in the right form.

Your changes stay in the viewer until you choose [**Save Build File…**](#saving-a-build-file-or-filter). There is no undo, but **Cancel** in the form of a rule or the configuration leaves everything as it was.

### Your First Build File

This example counts from 0 to 3.

1. Choose **New Build**.
2. Under **Initial state**, choose **Edit…** and then **Add variable…**. Enter the name `step`, choose the type **Number**, and enter the value `0`. Choose **Add variable**, and then **Close**.
3. Choose **Add rule** and enter the name `Next`.
4. Under **When**, choose **Add condition**. Choose `step`, **is less than**, and enter `3`.
5. Under **Then**, choose **Add change**. Choose the variable `step` and the action **calculate**. Leave **From** and **Operation** as they are, so that it says `step` **plus**, and enter `1`.
6. Choose **OK**, and then **Build**.

The machine has four states, one for each value of `step`.

### Rules

| To do this | Do this |
|------------|---------|
| Add a rule | Choose **Add rule**. The rule is placed last. |
| Change a rule | Click its rectangle, or choose **Edit** in the list on the right |
| Copy a rule | Choose **Duplicate** |
| Move a rule | Choose **↑** or **↓** |
| Delete a rule | Choose **Delete** |

The order of the rules can affect the numbers of the states, and which states are left out when a limit stops the build.

Each rule has:

- **Name**: the label of its arrows in the machine. Two rules can have the same name, but you then cannot tell their arrows apart.
- **When**: the conditions that a state must meet for the rule to apply.
- **Then**: what the rule changes.

### Conditions

Each condition compares a variable with a value, or with another variable. To compare with a variable, choose the type **Variable**. Text and true/false values can only be equal or not equal. A rule without conditions always applies.

- With more than one condition, choose whether **all** or **any** of them must be true.
- **Add group** adds a group with its own choice of **all** or **any**. Use one for a condition such as "`ui` equals alerts, and either `step` is less than 5 or `vha` is true".
- **not** turns the result of a group around.

The sentence below the conditions says in words what they mean. Read it to check that you chose what you meant.

### Changes

Each change sets one variable, in one of these ways:

| Action | Example |
|--------|---------|
| **set to a value** | `ui` becomes `blueai` |
| **copy a variable** | `previous` gets the value of `ui` |
| **calculate** | `step` becomes `step` plus 1. You can also use minus, times, divided by and remainder. |
| **advanced text** | See [Advanced Text](#advanced-text) |

All changes of a rule use the values from before the rule runs. If one change sets `step` to 5 and another copies `step`, the copy gets the old value.

### Values

Every value has a type:

- **Text** can have any characters, also quotes and line breaks. It can be empty.
- **Number** uses a point for decimals, as in `1.5`, whatever the language of your computer.
- **True/False** is chosen from a list.

Text `5` and the number `5` are not the same value. Compare a variable with a value of its own type, or the build can fail.

Some files have other kinds of values, such as lists. The viewer shows them and keeps them, but you can only delete them or replace them.

### Variables

Rules can use the variables of the initial state, and those that another rule sets. Upper and lower case matter: `Step` and `step` are two variables.

To make a new one while you edit a rule, choose **New variable…** at the end of any list of variables. Enter its name, its type and the value it starts with. It is added to the initial state when you choose **OK** for the rule. If you cancel the rule, the variable is not added.

When a change sets a new variable, you can also choose **No starting value**. States then have the variable only after the rule has run, and a filter that uses it may not work on the others.

To change the starting values, choose **Edit…** under **Initial state**. Each change there counts at once, and **Close** keeps it. Renaming a variable also renames it in every rule. The viewer does not delete a variable that a rule still needs.

### Configuration

Choose **Edit…** under **Configuration** to set the [limits](#build-limits), and the exploration strategy: whether the build goes through the states **Breadth first** or **Depth first**. If a limit is empty, the viewer uses its default, and the saved file has no limit.

### Advanced Text

Some conditions and changes cannot be shown as rows, for example `step % 2 == 0`. They are shown as **advanced text**, in the language of the file, and the viewer says why. You can keep them, or edit the text if you know the language; see [Expression Evaluation](./architecture/expression-evaluation.md). **Use advanced text** switches a condition to text, and **Use rows** switches it back when rows can show it.

### Building After a Change

**Build** uses your changes, saved or not. Until you build again, you still see the old machine, marked **Machine is out of date**. You can go on using and saving it.

## Reading the Graph

- Each oval is a state, labeled with its state ID. The starting state has a thicker outline.
- Each arrow is a transition, labeled with the name of its rule. Where lines cross, labels move along their lines so that they do not cover each other. In very crowded graphs, a few can still overlap; drag a state to make room.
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

A filter finds the states that match its rules. Build or load a machine first, and then choose **Filter**. Make a new filter with **New filter**, or open one with **Choose file…**. The format is the same as for the console's `filter` command; see [Filter Definition File Format](./statemaker-console-usage.md#filter-definition-file-format).

A file is applied as soon as you pick it. The Filter screen then lists its rules, with the number of states each rule matches. A state matches the filter if **any** of the rules is true.

### Editing a Filter

You can change a new filter and one from a file in the same way:

1. Choose **Add rule**, or **Edit** at a rule. The other buttons copy, delete and move a rule.
2. Under **A state matches when**, add [conditions](#conditions), as for a build rule. **State ID** is in the list of variables too, to find a state such as `S4`.
3. Under **Attributes for matching states**, add any notes that you want to see in the details of those states, such as `severity` with the value `high`. If two rules set the same attribute, the later rule wins.
4. Choose **OK**, and then **Apply**. The graph does not change before that, and the number of matching states of a rule you changed is unknown until then.

Variables marked "not in every state" or "not in the machine yet" can keep a filter from working. If it does not work, the viewer says why when you choose **Apply**, and your changes stay on the screen. Either use a variable that every state has, or put a condition before it, with **all**, that is true only for the states that have the variable.

### Display Modes

To change what is shown, pick a display mode and choose **Apply**:

| Display mode | What you see |
|--------------|--------------|
| **Show only filtered items → Show all paths to state** | The matching states, and every path to them from the starting state. This is the same result as `statemaker.console filter`. |
| **Show only filtered items → Show shortest path only** | The matching states, and one shortest path to each of them. |
| **Hide filtered items** | Everything except the matching states and their transitions. |
| **Emphasize filtered items** | Everything, with the matching states in red and bold. |
| **Show all items (no filter)** | Everything, as if there were no filter. The filter stays loaded, so you can switch back. |

Good to know:

- The first filter you load or make uses **Emphasize**. If you load another filter while one is loaded, the display mode stays as it is.
- Both **Show only** modes also show the matching states in red and bold.
- Both **Show only** modes leave out matching states that cannot be reached from the starting state. The number of matched states in the bottom line still includes them.
- If a rule adds attributes, they appear in the details of the matching states, except in **Show all items**.
- **Cancel** closes the screen without changing the display mode. If you changed rules and did not apply them, it asks first, because those changes are lost. It does not undo loading a filter file.
- **Clear filter** removes the filter.
- If a filter file is not valid, or refers to a variable the model does not have, the viewer shows an error and keeps the previous filter.

### Keeping the Filter After a Build

Building removes the filter. To keep it, select **Keep the filter after a build** on the Filter screen. This is useful when you change the rules and build several times. The setting works at once, without **Apply**, and lasts until you stop the viewer.

If the filter does not work on the new machine, the viewer shows the whole machine and says why. The filter stays loaded, so that you can correct it.

## Saving

### Saving a Build File or Filter

- **Save Build File…** is at the top of the panel in the Rules view.
- **Save filter…** is on the Filter screen. It saves the rules as you see them, and does not apply them.

You always choose the name and place, and the viewer suggests the current name. In Firefox and Safari, the file goes to your downloads instead. The console can use both files. The viewer keeps everything in the file that you did not change, but it can change the spaces and line breaks.

### Changes You Have Not Saved

**(unsaved)** after the name of a file means that it has changes you have not saved. Before you do something that would lose them, such as loading another file, the viewer asks:

- **Save** saves them first, and then goes on.
- **Discard** goes on without them.
- **Cancel** leaves everything as it is.

Building asks this about the filter, because it removes the filter, unless you [keep it](#keeping-the-filter-after-a-build). If you close or refresh the page, the browser shows a warning of its own. Refreshing does not lose changes you have confirmed with **OK**, and changes to a filter are kept once you choose **Apply**. Stopping the viewer loses everything that is not saved.

### Saving the Machine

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

A new graph is normally fitted to the screen. If it is so large that its states would be too small to recognize, it opens at the starting state instead, without empty space beside the graph, and a note in the corner says "Graph is larger than the screen". The same happens after you change the filter or display mode, or switch views. If the filter hides the starting state, the graph opens at its topmost state. The Rules view opens at the first rule.

To see the rest, drag an empty area, zoom out, or click **Fit** to show the whole graph. A very large graph then shows only its shape: states are dots, and a long chain is a single line. Zoom in to see the states again.

Saving a large graph as a JPG can take several seconds, and the page does not respond while it is working. Images are limited to 50 million pixels. If the graph is too large for the scale you chose, the viewer says so before asking for a file name. Choose a smaller scale, use a filter to show fewer states, or save as Mermaid.

## Troubleshooting

| Problem | What to do |
|---------|------------|
| "could not start the web server" | Another program, or another viewer, is using the port. Choose a different one with `--port`. |
| The browser does not open | Open the address printed in the console. |
| "The file is not a valid state machine" | Check that you picked a state machine file and not a filter. Open a build definition with **Load Build**. |
| "Custom rules are not supported in the viewer" | Build the file with `statemaker.console build`, then open the result with **Load Model**. |
| "'maxDepth' must be 1 or more" (or 'maxStates') | The viewer cannot open this file. Correct the limit in the build file, or remove it to use the default. See [Build Limits](#build-limits). |
| "uses the undefined variable" | A rule in the file uses a name that is not in `initialState` and that no rule sets. Correct it in the file, because the viewer cannot open it. Check the spelling, including upper and lower case. If you meant text, write it in single quotes: `"'done'"` and not `"done"`. |
| "There is no variable" | Advanced text uses a name that does not exist. Choose one of the corrections below the message: add it as a new variable, or write it as text. |
| "would not exist, because neither the initial state nor a rule sets it" | What you want to delete or change is still needed by the rules in the message. Change those rules first. |
| "cannot be renamed" in the initial state | The rules in the message use the variable in advanced text. Change the text first. |
| "Could not build" with an expression | Often, a rule compares a variable with a value of another type, such as the text `alerts` with the number `2`. Look for the rule with this condition and check the types. |
| "This condition does not work on this machine" | The filter uses a variable that not every state has, or compares different types. See [Editing a Filter](#editing-a-filter). |
| "The filter … is not applied" after a build | You kept the filter, but it does not work on the new machine. Open the Filter screen to correct or clear it. |
| **Use rows** is disabled | The text next to it says what rows cannot show. Go on with advanced text. |
| **Filter** is disabled | Filters need a machine. Choose **Build**, or **Machine** if you are in the Rules view. |
| "Machine is out of date" | You changed the build file after building. Choose **Build**. |
| "The browser needs another click to open a file" | Choose the same button again. |
| "The build stopped at the default limit" | Set a limit: in the Rules view, choose **Edit…** under **Configuration**. See [Build Limits](#build-limits). |
| "The build stopped at the viewer's maximum" | The viewer builds at most 1000 states. Use `statemaker.console build` for more. |
| "Graph is larger than the screen" | Part of the graph is off the screen. Drag to move around, or click **Fit** to see all of it. See [Large State Machines](#large-state-machines). |
| The graph is empty after filtering | Read the message in the graph area. The filter may match no states, or only states that cannot be reached. |

## Related Documentation

- [Console Usage Guide](./statemaker-console-usage.md)
- [Viewer Architecture](./architecture/viewer-architecture.md)
