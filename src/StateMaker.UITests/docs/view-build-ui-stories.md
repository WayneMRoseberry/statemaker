# Viewer UI Stories: View and Build

Gherkin stories, flowcharts, and input/output tables for the StateMaker Viewer, made from the user stories in two PRDs:

- **Viewer PRD**: `tasks/prd-viewmachine-ui.md`, section 3 (9 stories, `VM-01` to `VM-09`)
- **Build PRD**: `tasks/prd-ui-load-build.md`, section 3 (8 stories, `LB-01` to `LB-08`)

The PRDs do not number their user stories. The IDs here follow the order of the stories in each PRD. "Req" numbers are the PRDs' own functional requirement numbers.

This file uses Markdown with Mermaid diagrams. To see the diagrams drawn, open it in a Markdown preview that supports Mermaid.

**Contents**

1. Story index
2. How to read the flowcharts
3. Shared data definitions
4. Stories from the viewer PRD
5. Stories from the build PRD
6. Clustered flowcharts
7. Gaps and differences found


## 1. Story Index

| ID | Story | Requirements | Cluster |
|---|---|---|---|
| VM-01 | See a state machine as a graph | Viewer 1-8, 9-17, 37 | C1 Load a file |
| VM-02 | See the variables of a state | Viewer 18-22a, 34 | C2 Explore |
| VM-03 | Emphasize undesirable states | Viewer 27-32, 34-37 | C3 Filter |
| VM-04 | Show only the paths to matching states | Viewer 30, 30a-30d, 36, 37 | C3 Filter |
| VM-05 | Hide matching states | Viewer 30, 30e, 36, 37 | C3 Filter |
| VM-06 | Turn the filter off | Viewer 29b, 29d, 30, 33 | C3 Filter |
| VM-07 | Zoom and pan | Viewer 22-26 | C2 Explore |
| VM-08 | Save as JPG or Mermaid | Viewer 38-43; Build 43 | C5 Save |
| VM-09 | Open a different state machine | Viewer 5-8; Build 7 | C1 Load a file |
| LB-01 | Load a build file | Build 1-7 | C1 Load a file |
| LB-02 | See the rules | Build 8-16, 18 | C2 Explore |
| LB-03 | See the initial state and configuration | Build 17, 17a, 21-22a | C2 Explore |
| LB-04 | Build the machine | Build 19-23, 26-30 | C4 Build |
| LB-05 | Switch between rules and machine | Build 31-36 | C2 Explore |
| LB-06 | Be told that a limit stopped the build | Build 21-25 | C4 Build |
| LB-07 | Save the built machine | Build 37, 38, 40-42 | C5 Save |
| LB-08 | Choose the full machine or the visible part | Build 39, 41-43 | C5 Save |


## 2. How to Read the Flowcharts

| Element | Meaning |
|---|---|
| Rectangle, `A1` | An action by the user |
| Diamond, `D1` | A decision: a choice by the user, or a condition the viewer evaluates |
| Rounded box, `C1` | A result to check |
| Dashed border and `OPT` | An optional action or decision. A path may leave it out |
| Dotted arrow, `skip` | Goes around an optional step |
| Thick arrow, `repeat` | Goes back, so that steps can be done again any number of times |

Node IDs are unique within one flowchart. To name a test path, give the flowchart and its nodes in order, for example `VM-02: A1, C1, A2, C2, End`. When a path uses a repeat arrow, list the repeated nodes again.

Useful coverage for each flowchart: every arrow at least once, each optional step both used and skipped, and each repeat arrow taken zero times, once, and more than once.


## 3. Shared Data Definitions

The input/output tables refer to these definitions by ID instead of repeating them.

### F1: Machine file

JSON text, as written by `statemaker.console build`.

| Field | Type | Expected values | Constraints and validation |
|---|---|---|---|
| (whole file) | JSON object | A state machine | Rejected when empty or not valid JSON |
| `states` | Object: state ID to variables | Zero or more states, such as `S0` | Required |
| Variable value | String, integer, decimal, boolean, or null | Any | A list or nested object is kept as its JSON text |
| `startingStateId` | String | The ID of a state | Must be in `states` when given |
| `transitions` | Array of `{sourceStateId, targetStateId, ruleName}` | Zero or more | All three fields are required strings. Both states must exist |

Valid samples, in `src/StateMaker.Tests/sampledata/`: `machine_cart_3options_select_buy.json` (9 states, 10 transitions), `machine_empty_transition_list.json` (3 states, 0 transitions).
Invalid samples: `machine_empty_states.json` (its starting state does not exist), `machine_invalid_nonexistent_nodes_in_transitions.json`.

### F2: Build file

JSON text, as read by `statemaker.console build`.

| Field | Type | Expected values | Constraints and validation |
|---|---|---|---|
| (whole file) | JSON object | A build definition | Rejected when empty or not valid JSON |
| `initialState` | Object: variable to value | Zero or more variables | Required. `{}` is valid |
| `rules` | Array of rules | Zero or more | Required. `[]` is valid |
| Rule `type` | String | `declarative`, or left out | `custom` in any letter case is refused, and its DLL is never loaded. Any other value is refused |
| Rule `name` | String | Any text | Required. Need not be unique |
| Rule `condition` | String | An expression with a true or false result | Required. An undefined variable is refused on load. Its syntax is checked by the build, not by the load |
| Rule `transformations` | Object: variable to expression string | Zero or more | Optional. Each value must be a string. An undefined variable is refused on load. The syntax is checked by the build, not by the load |
| `config.maxStates` | Integer | 1 to 1000; default 100 | Optional. Must be a whole number. Below 1 is refused. Above 1000, 1000 is used |
| `config.maxDepth` | Integer | 1 or more; default 50 | Optional. Must be a whole number. Below 1 is refused. The viewer has no maximum |
| `config.explorationStrategy` | String | `BreadthFirstSearch` (default) or `DepthFirstSearch` | Optional. Any other value is refused |

A variable is undefined when it is not in `initialState` and no rule in the file sets it. Names are case-sensitive. `null` is a value, not a variable. The console accepts limits below 1 and undefined variables; only the viewer refuses them.

Valid samples: `samples/simple-build.json` (1 rule; builds 2 states and 1 transition), `samples/large-build.json` (stops at the default depth limit with 486 states), and `build_*.json` in `sampledata`.

### F3: Filter file

JSON text, as read by `statemaker.console filter`.

| Field | Type | Expected values | Constraints and validation |
|---|---|---|---|
| (whole file) | JSON object | A filter definition | Rejected when empty or not valid JSON |
| `filters` | Array of rules | Zero or more | Required. `[]` is valid and matches no states |
| Rule `condition` | String | An expression with a true or false result | Required. Evaluated when the filter is loaded. Bad syntax, an undefined variable, or a result that is not true or false is an error |
| Rule `attributes` | Object: name to value | Zero or more | Optional |

A state matches when **at least one** rule is true for it.

Results for `machine_cart_3options_select_buy.json` (9 states, 10 transitions), shown as visible states / visible transitions:

| Filter sample | Matched | Emphasize | All paths | Shortest path | Hide |
|---|---|---|---|---|---|
| `filter_cart_fish.json` | 1 | 9 / 10 | 4 / 3 | 4 / 3 | 8 / 8 |
| `filter_cart_bought.json` | 1 | 9 / 10 | 9 / 10 | 5 / 4 | 8 / 7 |
| `filter_even_steps.json` | 5 | 9 / 10 | 9 / 10 | 7 / 6 | 4 / 0 |
| `filter_all_states.json` | 9 | 9 / 10 | 9 / 10 | 9 / 8 | 0 / 0 |
| `filter_no_match.json` | 0 | 9 / 10 | 0 / 0 | 0 / 0 | 9 / 10 |
| `filter_empty_rules.json` | 0 | 9 / 10 | 0 / 0 | 0 / 0 | 9 / 10 |

Invalid samples: `filter_invalid_*.json`.

### T1: Status line

| View | Format |
|---|---|
| Machine, no active filter | `Showing 9 of 9 states · 10 of 10 transitions` |
| Machine, active filter | `Showing 4 of 9 states · 3 of 10 transitions · 1 matched filter` |
| Rules | `1 rule · max states 20 · max depth 50 (default)` |

A filter is *active* when one is loaded and the display mode is not **Show all items (no filter)**. The matched count covers the whole machine, including matches that are not visible.

### T2: Value display

Strings are in quotes (`"5"`). Numbers, booleans and `null` are plain (`5`, `true`, `null`).

### T3: Load error

`Could not load '<file name>': <reason>`. Everything that was loaded before stays loaded.


## 4. Stories from the Viewer PRD

### VM-01: See a state machine as a graph

Source: `tasks/prd-viewmachine-ui.md`, section 3, story 1. *"As a tester, I want to open a generated state machine and see it as a graph, so I can understand its shape without reading JSON."*

```gherkin
Feature: See a state machine as a graph
  As a tester
  I want to open a generated state machine and see it as a graph
  So that I can understand its shape without reading JSON

  Scenario: Open a machine from the command line
    Given a valid machine file
    When I start the viewer with that file
    Then the page shows the machine as a graph
    And there is one oval for each state, labeled with its state ID
    And there is one arrow for each transition, labeled with its rule name
    And the starting state has a thicker outline
    And the whole graph fits on the screen
    And the status line shows all states and transitions

  Scenario: Open a machine from the menu
    Given I started the viewer without a file
    And the page tells me to load a model
    When I choose Load Model and pick "machine_cart_3options_select_buy.json"
    Then the status line shows "Showing 9 of 9 states · 10 of 10 transitions"

  Scenario: Start with a file that cannot be loaded
    When I start the viewer with an invalid or missing file
    Then the console prints the error
    And the page opens and shows the same error
    And I can still load a valid file from the menu
```

```mermaid
flowchart TD
    S([Start]) --> D1{"D1: Give a file on the command line?"}
    D1 -->|yes| A1["A1: Start the viewer with a file"]
    D1 -->|no| A2["A2: Start the viewer without a file"]
    A2 --> C1("C1: Empty page asks for a model")
    C1 --> A3["A3: Choose Load Model and pick a file"]
    A1 --> D2{"D2: Is the file valid?"}
    A3 --> D2
    D2 -->|no| C2("C2: Error is shown")
    C2 ==>|repeat with another file| A3
    C2 -->|stop| Z([End])
    D2 -->|yes| C3("C3: Whole graph is shown and fits the screen")
    C3 --> A4["OPT A4: Refresh the page"]
    C3 -.->|skip| Z
    A4 --> C4("C4: Same graph is shown")
    C4 ==>|repeat| A4
    C4 --> Z
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class A4 opt
```

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | Command-line file | Path string | A1 | Path to a machine file | Optional. At most one; a second one prints the usage message and exits with code 1 |
| In | `--port` | Integer | A1, A2 | 1 to 65535; default 5000 | Optional. Not a number or out of range prints the usage message and exits with code 1 |
| In | `--no-browser` | Flag | A1, A2 | Present or absent | Optional. An unknown option prints the usage message and exits with code 1 |
| In | Machine file | File, F1 | A1, A3 | Valid or invalid F1 | See F1. The file picker offers `.json` files |
| Out | Address in the console | URL string | A1, A2 | `http://localhost:<port>` | Always printed when the server starts |
| Out | Empty page message | String | C1 | `No model loaded. Use Load Model to open a state machine file, or Load Build to open a build file.` | Only when nothing is loaded |
| Out | Load error | String, T3 | C2 | Names the file and the reason | After a bad command-line file, it is on both the console and the page |
| Out | Graph | Directed graph | C3, C4 | One oval per state, one labeled arrow per transition | Ovals do not overlap. Parallel transitions are separate arrows. A self-transition is a loop |
| Out | Status line | String, T1 | C3, C4 | All of all states and transitions | Counts equal those in the file |
| Out | File name in the menu bar | String | C3, C4 | Name of the loaded file, without its folder | Exact file name |

### VM-02: See the variables of a state

Source: `tasks/prd-viewmachine-ui.md`, section 3, story 2. *"As a tester, I want to click a state and see all of its variables, so I can understand what each state represents."*

```gherkin
Feature: See the variables of a state
  As a tester
  I want to click a state and see all of its variables
  So that I can understand what each state represents

  Background:
    Given a machine is shown

  Scenario: Open the details of a state
    When I click a state
    Then the detail panel shows its state ID
    And it lists every variable with its name and value
    And the state is highlighted

  Scenario: Go from one state to another
    Given the details of a state are open
    When I click a different state
    Then the panel shows the details of that state instead

  Scenario Outline: Close the details
    Given the details of a state are open
    When I <close action>
    Then the panel closes
    And no state is highlighted

    Examples:
      | close action                       |
      | click the same state again         |
      | click the graph area off any state |
      | click the close button             |

  Scenario: Moving around keeps the details open
    Given the details of a state are open
    When I pan or zoom
    Then the panel still shows the same state

  Scenario: See attributes from a filter
    Given an active filter adds attributes to a state
    When I click that state
    Then the attributes are listed under their own heading, apart from the variables
```

```mermaid
flowchart TD
    S([Start: a machine is shown]) --> D1{"OPT D1: Apply a filter with attributes first?"}
    S -.->|skip| A2
    D1 -->|yes| A1["OPT A1: Load the filter"]
    D1 -->|no| A2["A2: Click a state"]
    A1 --> A2
    A2 --> C1("C1: Panel shows the state and its variables")
    C1 ==>|repeat with a different state| A2
    C1 --> A3["OPT A3: Pan or zoom"]
    C1 -.->|skip| D2
    A3 --> C2("C2: Panel still shows the same state")
    C2 ==>|repeat| A3
    C2 --> D2{"D2: Close the panel how?"}
    D2 -->|same state| A4["A4: Click the state again"]
    D2 -->|graph area| A5["A5: Click off any state"]
    D2 -->|button| A6["A6: Click the close button"]
    A4 --> C3("C3: Panel is closed, nothing is highlighted")
    A5 --> C3
    A6 --> C3
    C3 ==>|repeat| A2
    C3 --> Z([End])
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class D1,A1,A3 opt
```

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | Machine | F1 | Start | States with string, number, boolean and null variables, and with none | Must be loaded |
| In | Filter file | File, F3 | A1 | A filter with `attributes`, such as `filter_attribute_types.json` | Optional. See F3 |
| In | Clicked state | State ID | A2, A4 | Any visible state | A click on a state that is already open closes the panel |
| In | Click off a state | Click position | A5 | Empty area or an arrow | A drag is a pan, not a click, and does not close the panel |
| Out | Panel title | String | C1, C2 | `State S3` | The clicked state's ID |
| Out | Variables | List of name and value, T2 | C1, C2 | Every variable of the state | With none: `This state has no variables.` |
| Out | Attributes | List of name and value, T2 | C1, C2 | Attributes added by the rules that match the state, and any in the machine file | The section is hidden when there are none. Filter attributes are absent in **Show all items** |
| Out | Highlight | Outline | C1 to C3 | On the open state only; none when closed | At most one state |

### VM-03: Emphasize undesirable states

Source: `tasks/prd-viewmachine-ui.md`, section 3, story 3. *"As a tester, I want to load a filter that describes undesirable states and highlight those states in red and bold, so I can see where they sit in the overall machine."*

```gherkin
Feature: Emphasize undesirable states
  As a tester
  I want to load a filter that describes undesirable states and highlight those states in red and bold
  So that I can see where they sit in the overall machine

  Background:
    Given "machine_cart_3options_select_buy.json" is shown

  Scenario: The first filter emphasizes its matches
    Given no filter is loaded
    When I open the Filter screen and pick "filter_cart_fish.json"
    Then the display mode is "Emphasize filtered items"
    And the matching state has a red outline and a bold label
    And every state and transition is still shown
    And the status line ends with "1 matched filter"
    And the Filter screen lists each rule with its condition, number of matches and attributes

  Scenario: Replacing a filter keeps the display mode
    Given a filter is loaded and the display mode is "Hide filtered items"
    When I pick another filter file
    Then the new filter is applied in "Hide filtered items" mode

  Scenario: A filter that cannot be used
    When I pick a filter file that is invalid or refers to an undefined variable
    Then I see an error message
    And the previous filter and display mode are unchanged

  Scenario: A filter that matches nothing
    When I pick "filter_no_match.json"
    Then I see "Filter matched 0 states."
    And every state is shown in its normal style
```

```mermaid
flowchart TD
    S([Start: a machine is shown]) --> A1["A1: Open the Filter screen"]
    A1 --> A2["A2: Choose a filter file"]
    A2 --> D1{"D1: Is the filter valid for this machine?"}
    D1 -->|no| C1("C1: Error is shown, previous filter is kept")
    C1 ==>|repeat with another file| A2
    C1 -->|stop| Z([End])
    D1 -->|yes| D2{"D2: Was a filter already loaded?"}
    D2 -->|no| C2("C2: Mode is Emphasize")
    D2 -->|yes| C3("C3: Mode is the same as before")
    C2 --> C4("C4: Rules are listed with match counts")
    C3 --> C4
    C4 ==>|repeat with another file| A2
    C4 --> D3{"OPT D3: Is another mode selected?"}
    C4 -.->|skip| A4
    D3 -->|yes| A3["OPT A3: Select Emphasize"]
    D3 -->|no| A4["A4: Choose Apply or Cancel"]
    A3 --> A5["A5: Choose Apply"]
    A4 --> D4{"D4: Any matches?"}
    A5 --> D4
    D4 -->|yes| C5("C5: Matches are marked as the mode requires")
    D4 -->|no| C6("C6: Message says 0 states matched")
    C5 ==>|repeat| A1
    C6 ==>|repeat| A1
    C5 --> Z
    C6 --> Z
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class D3,A3 opt
```

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | Filter file | File, F3 | A2 | Valid, invalid, no match, no rules | See F3. Applied as soon as it is picked |
| In | Previous filter and mode | F3 and mode | D2 | None, or any filter in any mode | Decides whether the mode becomes Emphasize or is kept |
| In | Display mode | One of four choices | A3 | **Emphasize filtered items** | Disabled until a filter is loaded |
| In | Dialog button | Choice | A4, A5 | Apply, Cancel | Apply sets the selected mode. Cancel drops a changed mode but does **not** undo loading the file |
| Out | Load error | String, T3 | C1 | Names the file and the reason | Shown in the dialog too, because the dialog covers the page |
| Out | Rule list | List | C4 | Condition in plain words, number of matching states, attributes (T2) | File order. Each rule is counted on its own. With none: `This filter has no rules.` |
| Out | Emphasis | Red outline, bold label | C5 | Exactly the matching states, when the mode is Emphasize | Same states as `statemaker.console filter <model> <filter> --list` |
| Out | Status line | String, T1 | C5, C6 | In Emphasize: all of all, plus the matched count | Matched count is 0 or more |
| Out | Filter name in the menu bar | String | C5, C6 | `Filter: filter_cart_fish.json` | `(off)` is added in **Show all items** |
| Out | No-match message | String | C6 | `Filter matched 0 states.` | Only when the filter is active and nothing matches |

### VM-04: Show only the paths to matching states

Source: `tasks/prd-viewmachine-ui.md`, section 3, story 4. *"As a business analyst, I want to load a filter and show only the paths that lead to the matching states, so I can focus on the sequences of actions that reach important outcomes."*

```gherkin
Feature: Show only the paths to matching states
  As a business analyst
  I want to load a filter and show only the paths that lead to the matching states
  So that I can focus on the sequences of actions that reach important outcomes

  Background:
    Given "machine_cart_3options_select_buy.json" is shown
    And the filter "filter_cart_bought.json" is loaded

  Scenario Outline: Show the paths
    When I select "Show only filtered items" with "<option>" and choose Apply
    Then the status line shows "<status>"
    And the matching state is red and bold
    And states that are only on the way to a match have the normal style

    Examples:
      | option                  | status                                                         |
      | Show all paths to state | Showing 9 of 9 states · 10 of 10 transitions · 1 matched filter |
      | Show shortest path only | Showing 5 of 9 states · 4 of 10 transitions · 1 matched filter  |

  Scenario: The shortest path is part of all paths
    When I compare the two options for the same machine and filter
    Then every state in "Show shortest path only" is also in "Show all paths to state"

  Scenario: No path to show
    Given the filter matches no states, or only states that cannot be reached
    When I apply "Show only filtered items"
    Then the graph area is empty
    And a message there says why
```

```mermaid
flowchart TD
    S([Start: a machine is shown]) --> D1{"D1: Is a filter loaded?"}
    D1 -->|no| A1["A1: Open the Filter screen and choose a file"]
    D1 -->|yes| A2["A2: Open the Filter screen"]
    A1 --> A3["A3: Select Show only filtered items"]
    A2 --> A3
    A3 --> D2{"OPT D2: Change the path option?"}
    A3 -.->|skip, All paths is preselected| A6
    D2 -->|all paths| A4["OPT A4: Select Show all paths to state"]
    D2 -->|shortest| A5["OPT A5: Select Show shortest path only"]
    A4 ==>|repeat, change again| D2
    A5 ==>|repeat, change again| D2
    A4 --> A6["A6: Choose Apply"]
    A5 --> A6
    A6 --> D3{"D3: Can any match be reached?"}
    D3 -->|yes| C1("C1: Only the paths are shown, matches are red and bold")
    D3 -->|no| C2("C2: Graph is empty and a message says why")
    C1 ==>|repeat with another option| A2
    C2 ==>|repeat with another file| A1
    C1 --> Z([End])
    C2 --> Z
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class D2,A4,A5 opt
```

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | Filter file | File, F3 | A1 | Matches that can be reached, matches that cannot, no matches | See F3 |
| In | Display mode | One of four choices | A3 | **Show only filtered items** | Disabled until a filter is loaded |
| In | Path option | One of two choices | A4, A5 | **Show all paths to state** (preselected), **Show shortest path only** | Enabled only while **Show only filtered items** is selected. The dialog keeps the option in use |
| Out | Visible graph | Directed graph | C1 | The starting state, reachable matches, and the states and transitions on the paths | All paths equals the output of `statemaker.console filter`. Shortest path is a subset of it, and the same every time |
| Out | Emphasis | Red outline, bold label | C1 | Matching states only | States that are only on a path keep the normal style |
| Out | Status line | String, T1 | C1, C2 | See the results table in F3 | The matched count includes matches that cannot be reached |
| Out | Empty graph message | String | C2 | `Filter matched 0 states.` or `Filter matched 2 states, but none can be reached from the starting state.` | Shown in the graph area |

### VM-05: Hide matching states

Source: `tasks/prd-viewmachine-ui.md`, section 3, story 5. *"As a tester, I want to hide states that match a filter, so I can remove noise (for example, error states) from a large graph."*

```gherkin
Feature: Hide matching states
  As a tester
  I want to hide states that match a filter
  So that I can remove noise from a large graph

  Background:
    Given "machine_cart_3options_select_buy.json" is shown

  Scenario: Hide the matches
    Given the filter "filter_cart_fish.json" is loaded
    When I select "Hide filtered items" and choose Apply
    Then the matching state is not shown
    And no transition to or from it is shown
    And the status line shows "Showing 8 of 9 states · 8 of 10 transitions · 1 matched filter"

  Scenario: States that can no longer be reached stay visible
    Given hiding the matches cuts other states off from the starting state
    When I apply "Hide filtered items"
    Then the states that were cut off are still shown

  Scenario: Hide the starting state
    Given the starting state matches the filter
    When I apply "Hide filtered items"
    Then the starting state is hidden
    And no state is marked as the start

  Scenario: Hide everything
    Given the filter "filter_all_states.json" is loaded
    When I apply "Hide filtered items"
    Then the graph area is empty
    And a message there says that all states are hidden
```

```mermaid
flowchart TD
    S([Start: a machine is shown]) --> A1["OPT A1: Click a state to open its details"]
    S -.->|skip| D1
    A1 --> D1{"D1: Is a filter loaded?"}
    D1 -->|no| A2["A2: Open the Filter screen and choose a file"]
    D1 -->|yes| A3["A3: Open the Filter screen"]
    A2 --> A4["A4: Select Hide filtered items"]
    A3 --> A4
    A4 --> D2{"D2: Apply or Cancel?"}
    D2 -->|Cancel| C1("C1: Graph and mode are unchanged")
    C1 ==>|repeat| A3
    C1 --> Z([End])
    D2 -->|Apply| D3{"D3: How many states match?"}
    D3 -->|none| C2("C2: All states are shown with a 0 matches message")
    D3 -->|some| C3("C3: Matches and their transitions are hidden")
    D3 -->|all| C4("C4: Graph is empty and a message says why")
    C2 --> D4{"OPT D4: Were details open?"}
    C3 --> D4
    C4 --> D4
    C2 -.->|skip| Z
    C3 -.->|skip| Z
    C4 -.->|skip| Z
    D4 -->|state is hidden| C5("C5: Detail panel is closed")
    D4 -->|state is visible| C6("C6: Detail panel is still open")
    C5 ==>|repeat with another filter| A2
    C6 ==>|repeat with another filter| A2
    C5 --> Z
    C6 --> Z
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class A1,D4 opt
```

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | Clicked state | State ID | A1 | A state that will match, or one that will not | Optional |
| In | Filter file | File, F3 | A2 | Matches none, some, all, or the starting state | See F3 |
| In | Display mode | One of four choices | A4 | **Hide filtered items** | Disabled until a filter is loaded |
| In | Dialog button | Choice | D2 | Apply, Cancel | Cancel keeps the mode that was in use |
| Out | Visible graph | Directed graph | C1 to C4 | All states that do not match, and the transitions between them | A state that is cut off is still shown. Nothing is red or bold |
| Out | Start marker | Thick outline | C2, C3 | On the starting state | Absent when the starting state is hidden |
| Out | Status line | String, T1 | C2 to C4 | See the results table in F3 | Visible states + matched states = total states |
| Out | Message | String | C2, C4 | `Filter matched 0 states.` or `Filter matched every state, so all states are hidden.` | C2 is above the graph, C4 is in the empty graph area |
| Out | Detail panel | Panel | C5, C6 | Closed when its state is hidden, otherwise open | When open, it shows the state's current data |

### VM-06: Turn the filter off

Source: `tasks/prd-viewmachine-ui.md`, section 3, story 6. *"As a user, I want to turn the filter off and see every state again without reloading the model."*

```gherkin
Feature: Turn the filter off
  As a user
  I want to turn the filter off and see every state again
  So that I do not have to reload the model

  Background:
    Given a machine is shown with an active filter

  Scenario: Turn the filter off but keep it loaded
    When I select "Show all items (no filter)" and choose Apply
    Then every state and transition is shown in its normal style
    And the menu bar marks the filter name with "(off)"
    And the status line does not show a matched count
    And the filter's attributes are gone from the state details

  Scenario: Turn the filter on again
    Given I turned the filter off with "Show all items (no filter)"
    When I select another display mode and choose Apply
    Then the filter is applied without picking the file again

  Scenario: Remove the filter
    When I choose "Clear filter"
    Then every state and transition is shown in its normal style
    And the Filter screen shows that no filter is loaded
    And the display modes and "Clear filter" are disabled
```

```mermaid
flowchart TD
    S([Start: a filter is active]) --> A1["A1: Open the Filter screen"]
    A1 --> D1{"D1: Keep the filter loaded?"}
    D1 -->|yes| A2["A2: Select Show all items and choose Apply"]
    D1 -->|no| A3["A3: Choose Clear filter"]
    A2 --> C1("C1: Whole machine is shown, filter is marked off")
    C1 --> D2{"OPT D2: Turn the filter on again?"}
    C1 -.->|skip| Z([End])
    D2 -->|yes| A4["OPT A4: Open the Filter screen, select another mode, choose Apply"]
    D2 -->|no| Z
    A4 --> C2("C2: Filter is applied again")
    C2 ==>|repeat| A1
    C2 --> Z
    A3 --> C3("C3: Whole machine is shown, no filter is loaded")
    C3 --> A5["OPT A5: Choose a filter file"]
    C3 -.->|skip| A6["A6: Close the Filter screen"]
    A5 --> C4("C4: Mode is Emphasize")
    C4 ==>|repeat| D1
    C4 --> A6
    A6 --> Z
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class D2,A4,A5 opt
```

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | Display mode | One of four choices | A2, A4 | **Show all items (no filter)** in A2; any other mode in A4 | Needs a loaded filter |
| In | **Clear filter** | Button | A3 | Click | Enabled only while a filter is loaded. Takes effect at once, and the dialog stays open |
| In | Filter file | File, F3 | A5 | A valid filter | See F3. After Clear filter, it counts as the first filter |
| Out | Graph | Directed graph | C1, C3 | Same states, transitions and variables as when the machine was loaded | No emphasis and no filter attributes |
| Out | Status line | String, T1 | C1 to C4 | C1, C3: no matched count. C2, C4: with a matched count | Visible equals total in C1 and C3 |
| Out | Filter name in the menu bar | String | C1 to C4 | C1: `Filter: <name> (off)`. C2, C4: `Filter: <name>`. C3: not shown | |
| Out | File name in the dialog | String | C3 | `No filter loaded` | See section 7 for a difference from the PRD |

### VM-07: Zoom and pan

Source: `tasks/prd-viewmachine-ui.md`, section 3, story 7. *"As a user, I want to zoom and pan, so I can move around a graph that is too large to fit on screen."*

```gherkin
Feature: Zoom and pan
  As a user
  I want to zoom and pan
  So that I can move around a graph that is too large to fit on screen

  Background:
    Given a graph is shown

  Scenario Outline: Zoom
    When I <action>
    Then the graph is drawn <size>

    Examples:
      | action                             | size    |
      | turn the mouse wheel to zoom in    | larger  |
      | turn the mouse wheel to zoom out   | smaller |
      | click Zoom In                      | larger  |
      | click Zoom Out                     | smaller |

  Scenario: Pan
    When I drag an empty part of the graph area
    Then the view moves with the pointer
    And the zoom level does not change

  Scenario: Fit to screen
    Given I zoomed in and moved part of the graph off the screen
    When I click Fit
    Then the whole visible graph is centered on the screen

  Scenario: A new graph fits automatically
    Given I changed the zoom
    When I load a machine or change the display mode
    Then the whole visible graph fits on the screen
```

```mermaid
flowchart TD
    S([Start: a graph is shown]) --> D1{"D1: Move the view how?"}
    D1 -->|zoom| D2{"D2: Wheel or button?"}
    D1 -->|pan| A3["A3: Drag an empty area"]
    D2 -->|wheel| A1["A1: Turn the wheel in or out"]
    D2 -->|button| A2["A2: Click Zoom In or Zoom Out"]
    A1 --> C1("C1: Zoom level changed, within its limits")
    A2 --> C1
    A3 --> C2("C2: View moved, zoom level is the same")
    C1 ==>|repeat| D1
    C2 ==>|repeat| D1
    C1 --> D3{"OPT D3: Show the whole graph again?"}
    C2 --> D3
    C1 -.->|skip| Z([End])
    C2 -.->|skip| Z
    D3 -->|yes| A4["OPT A4: Click Fit"]
    D3 -->|by a new graph| A5["OPT A5: Load a file or change the display mode"]
    D3 -->|no| Z
    A4 --> C3("C3: Whole visible graph is on the screen")
    A5 --> C3
    C3 ==>|repeat| D1
    C3 --> Z
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class D3,A4,A5 opt
```

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | Wheel | Direction and amount | A1 | In, out | The pointer must be over the graph area |
| In | Zoom buttons | Click | A2 | **+**, **−** | Each click changes the zoom by a factor of 1.25 * |
| In | Drag | Start and end position | A3 | Any distance | Must start on an empty area. A drag that starts on a state moves the state |
| In | **Fit** | Click | A4 | Click | Does nothing when the graph is empty |
| Out | Zoom level | Decimal | C1 to C3 | 0.05 to 5 * | Stays at the limit when zooming further. After Fit it is at most 1.5 * |
| Out | View position | x, y | C2, C3 | C2: moved with the pointer. C3: graph is centered | Panning does not change the zoom level |
| Out | Visible graph | Directed graph | C1 to C3 | Same states and transitions | Zooming and panning never change the content or the status line |

\* From the current code (`viewer.js`). The PRD does not give these numbers.

### VM-08: Save as JPG or Mermaid

Source: `tasks/prd-viewmachine-ui.md`, section 3, story 8. *"As a user, I want to save what I am looking at as a JPG or Mermaid file, so I can put it in a document or share it."*

```gherkin
Feature: Save as JPG or Mermaid
  As a user
  I want to save what I am looking at as a JPG or Mermaid file
  So that I can put it in a document or share it

  Background:
    Given "machine.json" is shown

  Scenario: Save as Mermaid
    When I choose Save As, then Mermaid, and accept the suggested name
    Then "machine.mmd" is saved
    And it holds exactly the visible states and transitions
    And states that are emphasized on screen are marked in the file

  Scenario Outline: Save as JPG
    When I choose Save As, then JPG, select scale <scale>, and accept the suggested name
    Then "machine.jpg" is saved at <scale> size, with a white background

    Examples:
      | scale |
      | 1×    |
      | 2×    |
      | 3×    |

  Scenario: The scale starts at 2× each time
    Given I saved a JPG at 1×
    When I choose Save As, then JPG
    Then the scale 2× is selected

  Scenario: The zoom does not matter
    Given I zoomed in so that some states are off the screen
    When I save as JPG or Mermaid
    Then the file holds every visible state, including those off the screen

  Scenario: The image would be too large
    Given the graph is over 50 million pixels at the selected scale
    When I choose Save
    Then I see a message that suggests a smaller scale
    And nothing is saved

  Scenario: Cancel the save
    When I cancel the save dialog
    Then nothing is saved

  Scenario: Nothing is visible
    Given the filter hides every state
    When I open Save As
    Then JPG and Mermaid are disabled
```

```mermaid
flowchart TD
    S([Start: a machine is shown]) --> A1["OPT A1: Apply a filter, zoom, or pan"]
    S -.->|skip| A2
    A1 ==>|repeat| A1
    A1 --> A2["A2: Open Save As"]
    A2 --> D1{"D1: Are any states visible?"}
    D1 -->|no| C1("C1: JPG and Mermaid are disabled")
    C1 ==>|repeat with another filter| A1
    C1 --> Z([End])
    D1 -->|yes| D2{"D2: Which format?"}
    D2 -->|Mermaid| A6["A6: Answer the save dialog"]
    D2 -->|JPG| A3["A3: Choose JPG"]
    A3 --> A4["OPT A4: Select a scale"]
    A3 -.->|skip, 2x is preselected| A5
    A4 --> A5["A5: Choose Save"]
    A5 --> D3{"D3: Is the image too large?"}
    D3 -->|yes| C2("C2: Message suggests what to do")
    C2 ==>|repeat with a smaller scale| A4
    C2 -->|stop| Z
    D3 -->|no| A6
    A6 --> D4{"D4: Saved or cancelled?"}
    D4 -->|cancelled| C3("C3: Nothing is saved")
    D4 -->|saved| C4("C4: File holds the whole visible graph")
    C3 ==>|repeat| A2
    C4 ==>|repeat with another format| A2
    C3 --> Z
    C4 --> Z
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class A1,A4 opt
```

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | View before saving | Filter, mode, zoom, pan | A1 | Any | Optional. The filter and mode change the file; zoom and pan do not |
| In | Format | Menu choice | D2 | **Mermaid**, **JPG** | Disabled when no states are visible |
| In | Scale | One of three choices | A4 | 1×, 2× (default), 3× | JPG only. Refused above 50 million pixels, or above 32,767 pixels on a side * |
| In | Save dialog answer | File name and folder, or cancel | A6 | Suggested name, own name, cancel | Firefox and Safari have no save dialog for this; the file is downloaded |
| Out | Suggested name | String | A6 | `machine.mmd`, `machine.jpg` | Base name of the machine file. For a built machine, `<build file>-machine` |
| Out | Mermaid file | Text, `.mmd` | C4 | `flowchart TD` with state IDs, rule names and the start marked | Exactly the visible states and transitions. No variables or attributes. Emphasized states have a red, bold style |
| Out | JPG file | Image, `.jpg` | C4 | Every visible state, as on the screen | White background. The highlight of the selected state is left out |
| Out | Too-large message | String | C2 | `Could not save the JPG: The graph is too large to save at 3×. Choose a smaller scale.` | At 1×, suggests a filter or Mermaid instead. Comes before the save dialog |

\* The limit on the side is from the current code. The PRD gives only the pixel limit.

### VM-09: Open a different state machine

Source: `tasks/prd-viewmachine-ui.md`, section 3, story 9. *"As a user, I want to open a different state machine from a menu, without restarting the viewer."*

```gherkin
Feature: Open a different state machine
  As a user
  I want to open a different state machine from a menu
  So that I do not have to restart the viewer

  Background:
    Given a machine is shown

  Scenario: Replace the machine
    When I choose Load Model and pick another valid machine file
    Then the new machine replaces the old one and fits on the screen
    And no filter is loaded
    And no build file is loaded
    And the state details are closed

  Scenario: The new file is not valid
    Given a filter is loaded
    When I choose Load Model and pick a file that is not a valid machine
    Then I see an error message
    And the previous machine and filter are still shown

  Scenario: Load the same file again
    Given I changed the machine file on disk
    When I choose Load Model and pick the same file
    Then the changed machine is shown
```

```mermaid
flowchart TD
    S([Start: a machine is shown]) --> A1["OPT A1: Load a filter or open state details"]
    S -.->|skip| A2
    A1 ==>|repeat| A1
    A1 --> A2["A2: Choose Load Model"]
    A2 --> D1{"D1: Pick a file or cancel?"}
    D1 -->|cancel| C1("C1: Nothing changed")
    D1 -->|pick| D2{"D2: Is the file valid?"}
    D2 -->|no| C2("C2: Error is shown, everything is kept")
    D2 -->|yes| C3("C3: New machine is shown, filter and details are gone")
    C1 ==>|repeat| A2
    C2 ==>|repeat with another file| A2
    C3 ==>|repeat with another file| A1
    C1 --> Z([End])
    C2 --> Z
    C3 --> Z
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class A1 opt
```

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | Session before the load | Machine, filter, details, build file | Start, A1 | With and without each of them | Decides what must be removed or kept |
| In | File picker answer | File, or cancel | D1 | Another file, the same file, cancel | Offers `.json` files |
| In | Machine file | File, F1 | D2 | Valid, invalid, a build file, a filter file | See F1. A build file or filter file is not a machine and is refused |
| Out | Graph | Directed graph | C1 to C3 | C3: the new machine. C1, C2: as before | C3 fits on the screen |
| Out | File name in the menu bar | String | C1 to C3 | C3: the new name. C1, C2: as before | |
| Out | Filter, build file, details | Session state | C1 to C3 | C3: all removed. C1, C2: all kept | The Rules button is disabled after C3 |
| Out | Load error | String, T3 | C2 | Names the file and the reason | |


## 5. Stories from the Build PRD

### LB-01: Load a build file

Source: `tasks/prd-ui-load-build.md`, section 3, story 1. *"As a tester, I want to load a build file in the viewer, so I can work with it without using the console."*

```gherkin
Feature: Load a build file
  As a tester
  I want to load a build file in the viewer
  So that I can work with it without using the console

  Scenario: Load a valid build file
    When I choose Load Build and pick "simple-build.json"
    Then the Rules view shows its rules
    And the menu bar shows "simple-build.json"
    And Build is enabled
    And no machine has been built

  Scenario: A build file replaces what was loaded
    Given a machine and a filter are loaded
    When I load a valid build file
    Then the machine and the filter are removed

  Scenario Outline: The build file is not valid
    Given something is already loaded
    When I choose Load Build and pick a file with <fault>
    Then I see an error message
    And everything that was loaded is kept

    Examples:
      | fault                                   |
      | no content                              |
      | invalid JSON                            |
      | no initialState                         |
      | no rules                                |
      | a rule without a name                   |
      | a rule without a condition              |
      | an unknown explorationStrategy          |
      | a maxStates that is not a whole number  |
      | a maxStates of 0                        |
      | a maxStates of -1                       |
      | a maxDepth of 0                         |
      | a maxDepth of -1                        |
      | an undefined variable in a condition    |
      | an undefined variable in a transformation |

  Scenario: The build file has a custom rule
    When I pick a build file with a rule of type "custom"
    Then I see that custom rules are not supported in the viewer
    And the DLL named in the file is not loaded
```

```mermaid
flowchart TD
    S([Start: the viewer is open]) --> A1["OPT A1: Load a machine, filter or build file"]
    S -.->|skip| A2
    A1 ==>|repeat| A1
    A1 --> A2["A2: Choose Load Build"]
    A2 --> D1{"D1: Pick a file or cancel?"}
    D1 -->|cancel| C1("C1: Nothing changed")
    D1 -->|pick| D2{"D2: Any custom rules?"}
    D2 -->|yes| C2("C2: Refused, DLL is not loaded, everything is kept")
    D2 -->|no| D3{"D3: Is the file valid?"}
    D3 -->|no| C3("C3: Error is shown, everything is kept")
    D3 -->|yes| C4("C4: Rules are shown, machine and filter are gone")
    C1 ==>|repeat| A2
    C2 ==>|repeat with another file| A2
    C3 ==>|repeat with another file| A2
    C4 ==>|repeat with another file| A2
    C1 --> Z([End])
    C2 --> Z
    C3 --> Z
    C4 --> Z
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class A1 opt
```

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | Session before the load | Machine, filter, build file | A1 | None, or any combination | Optional |
| In | File picker answer | File, or cancel | D1 | A file, cancel | Offers `.json` files |
| In | Build file | File, F2 | D2, D3 | Valid, each fault in the scenario above, custom rule | See F2. The check for custom rules comes first and ignores letter case |
| Out | Rules view | Graph of rectangles | C4 | One rectangle per rule | The machine is **not** built |
| Out | File name in the menu bar | String | C1 to C4 | C4: the build file. Otherwise as before | |
| Out | Menu state | Enabled or disabled | C4 | Build and Rules enabled; Machine, Filter and Save As disabled | |
| Out | Load error | String, T3 | C2, C3 | C2: `Could not load 'my-build.json': Custom rules are not supported in the viewer. Use statemaker.console to build this file.` | Everything loaded before is kept |

### LB-02: See the rules

Source: `tasks/prd-ui-load-build.md`, section 3, story 2. *"As a tester, I want to see each rule with its condition and transformations, so I can check the rules without reading JSON."*

```gherkin
Feature: See the rules
  As a tester
  I want to see each rule with its condition and transformations
  So that I can check the rules without reading JSON

  Scenario: Every rule is shown
    When I load a valid build file
    Then the Rules view has one rectangle for each rule, in file order
    And each one shows the rule's name, its condition and its transformations in plain words
    And there are no lines between the rules

  Scenario: Rules with the same name
    Given a build file has two rules with the same name
    When I load it
    Then both rules are shown

  Scenario: A rule without transformations
    Given a build file has a rule without transformations
    When I load it
    Then that rule shows "No transformations"

  Scenario: A rule with long text
    Given a build file has a rule with a very long condition
    When I load it
    Then the text wraps inside the rectangle and none of it is cut off
    And the rectangles do not overlap

  Scenario: A build file without rules
    Given a build file has an empty list of rules
    When I load it
    Then the graph area shows "This build file has no rules. Choose Add rule."

  Scenario: Click a rule
    When I click a rule
    Then that rule is selected
    And it opens in the rule editor
    And the state detail panel does not open
```

```mermaid
flowchart TD
    S([Start: the viewer is open]) --> A1["A1: Load a valid build file"]
    A1 --> D1{"D1: Does it have rules?"}
    D1 -->|no| C1("C1: Message says there are no rules")
    C1 ==>|repeat with another file| A1
    C1 --> Z([End])
    D1 -->|yes| C2("C2: One rectangle per rule, in file order")
    C2 --> A2["OPT A2: Zoom, pan or Fit"]
    C2 -.->|skip| A3
    A2 ==>|repeat| A2
    A2 --> A3["A3: Read a rule"]
    A3 --> D2{"D2: Does it have transformations?"}
    D2 -->|yes| C3("C3: Name, condition and transformations are shown")
    D2 -->|no| C4("C4: Name, condition and No transformations are shown")
    C3 ==>|repeat with the next rule| A3
    C4 ==>|repeat with the next rule| A3
    C3 --> A4["OPT A4: Click the rule"]
    C4 --> A4
    C3 -.->|skip| Z
    C4 -.->|skip| Z
    A4 --> C5("C5: Rule opens in the editor, state detail panel does not open")
    C5 ==>|repeat with the next rule| A3
    C5 --> Z
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class A2,A4 opt
```

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | Build file | File, F2 | A1 | No rules, one, many; repeated names; long text; no transformations | Must be valid. See F2 |
| In | Zoom, pan, Fit | See VM-07 | A2 | Any | Optional. Works as in the Machine view |
| In | Clicked rule | Rule | A4 | Any rule | Selects the rule and opens it in the rule editor. The editor covers the page until it is closed |
| Out | Rule rectangles | Graph of rectangles | C2 | As many as there are rules | File order, left to right and then top to bottom. No lines and no overlap. Fits on the screen |
| Out | Rule name | String | C3, C4 | `name` from the file | |
| Out | Condition | String | C3, C4 | `When: packed is less than 31` | In plain words. `true` is `Always`. An expression that the editor cannot show as rows stays as written in the file |
| Out | Transformations | Lines of text | C3, C4 | `set packed to packed plus 1`, or `No transformations` | One per line, in plain words, with the same exception |
| Out | Empty message | String | C1 | `This build file has no rules. Choose Add rule.` | Only when `rules` is empty. Build stays enabled |

### LB-03: See the initial state and configuration

Source: `tasks/prd-ui-load-build.md`, section 3, story 3. *"As a tester, I want to see the initial state and configuration next to the rules, so I can see everything that decides what gets built."*

```gherkin
Feature: See the initial state and configuration
  As a tester
  I want to see the initial state and configuration next to the rules
  So that I can see everything that decides what gets built

  Scenario: The panel is shown with the rules
    When I load "simple-build.json"
    Then a panel beside the rules shows the initial state with ui "alerts" and vha true
    And it shows maxStates 20, maxDepth 50 (default) and explorationStrategy "BreadthFirstSearch", in quotes
    And the status line shows "1 rule · max states 20 · max depth 50 (default)"

  Scenario Outline: Where a limit comes from
    Given a build file where maxStates is <in file>
    When I load it
    Then the panel shows maxStates as "<shown>"

    Examples:
      | in file | shown                 |
      | not set | 100 (default)         |
      | 20      | 20                    |
      | 1000    | 1000                  |
      | 1001    | 1000 (viewer maximum) |

  Scenario: No initial variables
    Given a build file where initialState is empty
    When I load it
    Then the panel shows "The initial state has no variables."

  Scenario: The panel belongs to the Rules view
    Given I built the machine
    When I switch to the Machine view
    Then the panel is not shown
```

```mermaid
flowchart TD
    S([Start: the viewer is open]) --> A1["A1: Load a valid build file"]
    A1 --> C1("C1: Build file panel is open beside the rules")
    C1 --> D1{"D1: Any initial variables?"}
    D1 -->|yes| C2("C2: Every variable is listed with its value")
    D1 -->|no| C3("C3: Message says there are no variables")
    C2 --> A2["A2: Read a configuration setting"]
    C3 --> A2
    A2 --> D2{"D2: Where does the value come from?"}
    D2 -->|file| C4("C4: Value has no mark")
    D2 -->|not in the file| C5("C5: Value is marked default")
    D2 -->|above the maximum| C6("C6: Value is marked viewer maximum")
    C4 ==>|repeat with the next setting| A2
    C5 ==>|repeat with the next setting| A2
    C6 ==>|repeat with the next setting| A2
    C4 --> D3{"OPT D3: Look at the machine?"}
    C5 --> D3
    C6 --> D3
    C4 -.->|skip| Z([End])
    C5 -.->|skip| Z
    C6 -.->|skip| Z
    D3 -->|yes| A3["OPT A3: Build, or switch to Machine"]
    D3 -->|no| Z
    A3 --> C7("C7: Panel is not shown")
    C7 --> A4["OPT A4: Switch to Rules"]
    C7 -.->|skip| Z
    A4 ==>|repeat| C1
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class D3,A3,A4 opt
```

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | `initialState` | Object, F2 | A1 | No variables; string, number, boolean and null values | Required in the file |
| In | `maxStates` | Integer, F2 | A1 | Not set, 1, 99, 100, 101, 999, 1000, 1001 | See F2 |
| In | `maxDepth` | Integer, F2 | A1 | Not set, 1, 49, 50, 51, a large number | See F2 |
| In | `explorationStrategy` | String, F2 | A1 | Not set, `BreadthFirstSearch`, `DepthFirstSearch` | See F2 |
| Out | Initial state list | List of name and value, T2 | C2, C3 | Every variable, or `The initial state has no variables.` | |
| Out | Configuration list | List of name and value | C4 to C6 | The three settings, with the values the build will use | ` (default)` when the file does not set it. ` (viewer maximum)` when `maxStates` is lowered to 1000 |
| Out | Status line | String, T1 | C1 | `1 rule · max states 20 · max depth 50 (default)` | Same limits and marks as the panel |
| Out | Panel | Visible or not | C1, C7 | Visible in the Rules view only | Cannot be closed in the Rules view |

### LB-04: Build the machine

Source: `tasks/prd-ui-load-build.md`, section 3, story 4. *"As a tester, I want to build the machine from a menu, so I can see right away what the rules produce."*

```gherkin
Feature: Build the machine
  As a tester
  I want to build the machine from a menu
  So that I can see right away what the rules produce

  Background:
    Given "simple-build.json" is loaded

  Scenario: Build
    When I choose Build
    Then the Machine view shows the new machine, fitted to the screen
    And the status line shows "Showing 2 of 2 states · 1 of 1 transitions"

  Scenario: Only one build at a time
    When I choose Build and the build is still running
    Then the page shows "Building…"
    And I cannot start another build

  Scenario: Build again
    Given I built the machine and loaded a filter
    When I choose Build
    Then a new machine replaces the previous one
    And the filter is removed

  Scenario: The build fails
    Given a build file has a condition that is not a valid expression
    When I load it and choose Build
    Then I see an error message
    And the view does not change

  Scenario: No build file
    Given no build file is loaded
    Then Build is disabled
```

```mermaid
flowchart TD
    S([Start: the viewer is open]) --> A1["A1: Load a valid build file"]
    A1 --> A2["OPT A2: Look at the rules"]
    A1 -.->|skip| A3
    A2 ==>|repeat| A2
    A2 --> A3["A3: Choose Build"]
    A3 --> C1("C1: Page shows Building, Build is disabled")
    C1 --> D1{"D1: Did the build succeed?"}
    D1 -->|no| C2("C2: Error is shown, view and machine are kept")
    C2 ==>|repeat with another file| A1
    C2 --> Z([End])
    D1 -->|yes| C3("C3: Machine view shows the new machine")
    C3 --> D2{"OPT D2: Work with the machine?"}
    C3 -.->|skip| Z
    D2 -->|yes| A4["OPT A4: Open details, filter or save"]
    D2 -->|no| Z
    A4 ==>|repeat| A4
    A4 --> D3{"OPT D3: Build again?"}
    A4 -.->|skip| Z
    D3 -->|same file| A3
    D3 -->|another file| A1
    D3 -->|no| Z
    C3 ==>|repeat the build| A3
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class A2,D2,A4,D3 opt
```

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | Build file | File, F2 | A1 | One that builds; no rules; one with a bad expression | See F2. A bad expression loads, and fails when it is built |
| In | **Build** | Button | A3 | Click | Enabled only while a build file is loaded, in both views. Disabled while a build runs |
| Out | Progress | String | C1 | `Building…` on the button and the status line | Gone when the build ends |
| Out | Machine | Directed graph | C3 | Same states, variables and transitions as `statemaker.console build` with the same limits | At most 1000 states. A file without rules gives only the starting state |
| Out | Status line | String, T1 | C3 | All of all states and transitions | |
| Out | Filter | Session state | C2, C3 | C3: removed. C2: kept | |
| Out | Build error | String | C2 | `Could not build 'my-build.json': Error in expression 'c <': Invalid syntax.` | The active view and the previous machine are kept |

### LB-05: Switch between rules and machine

Source: `tasks/prd-ui-load-build.md`, section 3, story 5. *"As a tester, I want to switch between the rules and the machine, so I can work out which rule caused something I see in the machine."*

```gherkin
Feature: Switch between rules and machine
  As a tester
  I want to switch between the rules and the machine
  So that I can work out which rule caused something I see in the machine

  Scenario Outline: Which views can be used
    Given <loaded>
    Then the Rules button is <rules> and the Machine button is <machine>

    Examples:
      | loaded                              | rules    | machine  |
      | nothing is loaded                   | disabled | disabled |
      | a build file is loaded, not built   | enabled  | disabled |
      | a build file is loaded and built    | enabled  | enabled  |
      | a machine is loaded with Load Model | disabled | enabled  |

  Scenario: Switching changes nothing else
    Given I built a machine and applied a filter
    When I switch to Rules and back to Machine
    Then the same states and transitions are shown, with the same emphasis
    And the graph fits on the screen
    And the state details are closed

  Scenario: Filter and Save As work on the machine only
    Given I built a machine
    When I switch to Rules
    Then Filter and Save As are disabled

  Scenario: Refresh the page
    Given I built a machine and applied a filter
    When I refresh the page
    Then the build file, machine, filter and active view are the same as before
```

```mermaid
flowchart TD
    S([Start: a machine was built]) --> C1("C1: Machine view is active")
    C1 --> A1["OPT A1: Filter the machine or open state details"]
    C1 -.->|skip| A2
    A1 ==>|repeat| A1
    A1 --> A2["A2: Choose Rules"]
    A2 --> C2("C2: Rules are shown, details are closed, Filter and Save As are disabled")
    C2 --> A3["OPT A3: Refresh the page"]
    C2 -.->|skip| D1
    A3 --> C3("C3: Rules view is still shown")
    C3 ==>|repeat| A3
    C3 --> D1{"OPT D1: Go back to the machine?"}
    C2 -.->|skip| Z([End])
    D1 -->|yes| A4["A4: Choose Machine"]
    D1 -->|no| Z
    A4 --> C4("C4: Same machine, filter and mode as before")
    C4 ==>|repeat| A1
    C4 ==>|repeat| A2
    C4 --> Z
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class A1,A3,D1 opt
```

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | What is loaded | Session state | Start | Nothing; build file; build file and machine; machine only | Decides which buttons are enabled. The flowchart starts from build file and machine |
| In | View | Choice | A2, A4 | **Rules**, **Machine** | Choosing the view that is already active changes nothing, not even the zoom |
| In | Filter and mode | F3 and mode | A1 | None, or any filter in any mode | Optional |
| Out | Active view | Pressed state of the buttons | C1 to C4 | Exactly one is pressed when something is loaded | |
| Out | Graph | Rules or directed graph | C1 to C4 | C4 has the same states, transitions and emphasis as C1 or A1 | The machine is not rebuilt. The graph fits on the screen |
| Out | Menu state | Enabled or disabled | C2, C4 | Filter and Save As: disabled in Rules, enabled in Machine. Build: enabled in both | |
| Out | Detail panel | Panel | C2, C4 | Closed | |
| Out | Filter name in the menu bar | String | C2, C4 | Hidden in Rules, shown again in Machine | |

### LB-06: Be told that a limit stopped the build

Source: `tasks/prd-ui-load-build.md`, section 3, story 6. *"As a tester, I want to be told when a limit stopped the build early, so I do not mistake a partial machine for a complete one."*

```gherkin
Feature: Be told that a limit stopped the build
  As a tester
  I want to be told when a limit stopped the build early
  So that I do not mistake a partial machine for a complete one

  Scenario: A default limit
    When I load "large-build.json" and choose Build
    Then the machine has 486 states
    And I see "The build stopped at the default depth limit of 50. The machine may be incomplete. To change this, set maxDepth in the build file."

  Scenario: A limit from the build file
    When I load "build_20deep_linear.json" and choose Build
    Then I see "The build stopped at the build file's depth limit of 20."
    And the message does not say that the machine may be incomplete

  Scenario: The viewer's maximum
    Given a build file sets maxStates to 1001 and its rules produce more than 1000 states
    When I load it and choose Build
    Then the machine has 1000 states
    And I see "The build stopped at the viewer's maximum of 1000 states. The machine may be incomplete. Use statemaker.console to build more states."

  Scenario: Both limits
    Given both limits cut the machine short
    When the build ends
    Then the message names both limits

  Scenario: A complete machine as large as the limit
    Given the rules produce exactly 100 states and maxStates is not set
    And no other limit is reached
    When the build ends
    Then there is no message about a limit
```

```mermaid
flowchart TD
    S([Start: the viewer is open]) --> A1["A1: Load a valid build file"]
    A1 --> A2["OPT A2: Read the limits in the panel"]
    A1 -.->|skip| A3
    A2 --> A3["A3: Choose Build"]
    A3 --> D1{"D1: Did a limit cut the machine short?"}
    D1 -->|no| C1("C1: No message about a limit")
    D1 -->|yes| D2{"D2: Where does the limit come from?"}
    D2 -->|build file| C2("C2: Message names the limit only")
    D2 -->|default| C3("C3: Message says incomplete, names the setting")
    D2 -->|maximum| C4("C4: Message says incomplete, names the console")
    C2 --> D3{"D3: Did the other limit cut it short too?"}
    C3 --> D3
    C4 --> D3
    D3 ==>|yes, repeat for that limit| D2
    D3 -->|no| D4{"OPT D4: Build with other limits?"}
    D3 -.->|skip| Z([End])
    C1 --> Z
    D4 -->|yes| A4["OPT A4: Change the limits in the file on disk"]
    D4 -->|no| Z
    A4 ==>|repeat| A1
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class A2,D4,A4 opt
```

The viewer shows **one** message that covers both limits. The repeat at D3 means checking that message once for each limit.

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | `maxStates` | Integer, F2 | A1, A4 | Not set (100), below, equal to and above the size of the machine; 1000; 1001 | See F2. Above 1000, 1000 is used |
| In | `maxDepth` | Integer, F2 | A1, A4 | Not set (50); below, equal to and above the depth of the machine | See F2 |
| In | Rules | F2 | A1 | Rules that end, and rules that never end | For exactly 100 states: `c + 1` while `c < 99`, starting at 0, with `maxDepth` 200 |
| Out | Machine | Directed graph | C1 to C4 | At most `maxStates` states | Never more than 1000 |
| Out | Limit message | String | C2 to C4 | The texts in the scenarios above | One message, which names each limit that was reached, its value and its source. Machine view only |
| Out | No limit message | Absent | C1 | Nothing | Also when the size equals the limit but the machine is complete |

### LB-07: Save the built machine

Source: `tasks/prd-ui-load-build.md`, section 3, story 7. *"As a user, I want to save the machine I built, so I can use it later or with the console."*

```gherkin
Feature: Save the built machine
  As a user
  I want to save the machine I built
  So that I can use it later or with the console

  Background:
    Given I built the machine from "simple-build.json"
    And no filter is active

  Scenario: Save the machine
    When I choose Save As, then State Machine (JSON)
    Then the suggested name is "simple-build-machine.json"
    And I am not asked what to save
    And the saved file holds every state and transition

  Scenario: Use the saved file
    Given I saved the machine
    When I open the file with Load Model
    Then the same states and transitions are shown
    And the console's export and filter commands can read the file

  Scenario: Save a machine that was loaded
    Given I loaded "machine.json" with Load Model
    When I choose Save As, then State Machine (JSON)
    Then the suggested name is "machine.json"

  Scenario: Cancel the save
    When I cancel the save dialog
    Then nothing is saved
```

```mermaid
flowchart TD
    S([Start: the viewer is open]) --> D1{"D1: Where does the machine come from?"}
    D1 -->|build file| A1["A1: Load a build file and choose Build"]
    D1 -->|machine file| A2["A2: Load a machine file"]
    A1 --> A3["A3: Choose Save As, State Machine JSON"]
    A2 --> A3
    A3 --> C1("C1: Suggested name fits the source")
    C1 --> A4["OPT A4: Type another name or folder"]
    C1 -.->|skip| D2
    A4 --> D2{"D2: Save or cancel?"}
    D2 -->|cancel| C2("C2: Nothing is saved")
    D2 -->|save| C3("C3: File holds the full machine")
    C2 ==>|repeat| A3
    C2 --> Z([End])
    C3 ==>|repeat| A3
    C3 --> D3{"OPT D3: Use the saved file?"}
    C3 -.->|skip| Z
    D3 -->|in the viewer| A5["OPT A5: Open it with Load Model"]
    D3 -->|in the console| A6["OPT A6: Run export or filter on it"]
    D3 -->|no| Z
    A5 --> C4("C4: Same machine")
    A6 --> C4
    C4 ==>|repeat| D3
    C4 --> Z
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class A4,D3,A5,A6 opt
```

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | Build file | File, F2 | A1 | A file that builds | See F2 |
| In | Machine file | File, F1 | A2 | A valid file | See F1 |
| In | Save dialog answer | File name and folder, or cancel | A4, D2 | Suggested name, own name, cancel | Firefox and Safari download the file instead |
| Out | Suggested name | String | C1 | Built: `<name>-machine.json`. Loaded: `<name>.json` | The name of a built machine never equals that of its build file |
| Out | Machine file | File, F1 | C3 | Every state, variable and transition | Can be read by Load Model and by the console |
| Out | Machine after loading again | Directed graph | C4 | Same states and transitions as the machine that was saved | |

### LB-08: Choose the full machine or the visible part

Source: `tasks/prd-ui-load-build.md`, section 3, story 8. *"As a user, I want to choose between saving the full machine and only the part my filter shows, so I can share just the part that matters."*

```gherkin
Feature: Choose the full machine or the visible part
  As a user
  I want to choose between saving the full machine and only the part my filter shows
  So that I can share just the part that matters

  Background:
    Given "machine.json" is loaded and a filter is active

  Scenario: Save the full machine
    When I choose Save As, then State Machine (JSON)
    Then I am asked what to save, and "Full Machine" is selected
    When I choose Save
    Then the suggested name is "machine.json"
    And the file holds every state and transition, without the filter's attributes

  Scenario: Save the visible part
    When I choose Save As, then State Machine (JSON)
    And I select "Visible states only" and choose Save
    Then the suggested name is "machine-filtered.json"
    And the file holds only the states and transitions on screen, with the filter's attributes

  Scenario: The filter is off
    Given the display mode is "Show all items (no filter)"
    When I choose Save As, then State Machine (JSON)
    Then the full machine is saved without asking what to save

  Scenario: Nothing is visible
    Given the filter hides every state
    When I choose Save As, then State Machine (JSON)
    Then "Visible states only" is disabled
    And I can still save the full machine
```

```mermaid
flowchart TD
    S([Start: a machine is shown]) --> A1["OPT A1: Load a filter or change the mode"]
    S -.->|skip| A2
    A1 ==>|repeat| A1
    A1 --> A2["A2: Choose Save As, State Machine JSON"]
    A2 --> D1{"D1: Is a filter active?"}
    D1 -->|no| A6["A6: Answer the save dialog"]
    D1 -->|yes| C1("C1: Asked what to save, Full Machine is selected")
    C1 --> D2{"D2: Are any states visible?"}
    D2 -->|no| C2("C2: Visible states only is disabled")
    C2 --> D3{"D3: Save or Cancel?"}
    D2 -->|yes| A3["OPT A3: Select Visible states only"]
    D2 -.->|skip| D3
    A3 --> D3
    A3 ==>|repeat, change again| A4["OPT A4: Select Full Machine"]
    A4 ==>|repeat, change again| A3
    A4 --> D3
    D3 -->|Cancel| C3("C3: Nothing is saved")
    D3 -->|Save| A6
    A6 --> D4{"D4: Saved or cancelled?"}
    D4 -->|cancelled| C3
    D4 -->|saved| C4("C4: File holds the chosen part")
    C3 ==>|repeat| A2
    C4 ==>|repeat with another filter or choice| A1
    C3 --> Z([End])
    C4 --> Z
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class A1,A3,A4 opt
```

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | Filter and mode | F3 and mode | A1 | No filter; a filter in each mode; a filter that hides everything | The question is asked only when the filter is active |
| In | What to save | One of two choices | A3, A4 | **Full Machine** (default), **Visible states only** | Visible states only is disabled when nothing is visible. Full Machine is selected each time the dialog opens |
| In | Save dialog answer | File name and folder, or cancel | A6 | Suggested name, own name, cancel | Cancelling returns to the dialog from C1, if it was open |
| Out | Suggested name | String | A6 | Full: `machine.json`. Visible: `machine-filtered.json` | For a built machine: `<name>-machine.json` and `<name>-machine-filtered.json` |
| Out | Machine file, full | File, F1 | C4 | Every state and transition | No attributes from the filter |
| Out | Machine file, visible | File, F1 | C4 | Exactly the states and transitions on screen | Includes attributes from the filter |


## 6. Clustered Flowcharts

Several of the flowcharts above have the same shape and differ only in a choice or an input. Each cluster below has one flowchart that represents all of its stories. Every story is in exactly one cluster.

| Cluster | Stories | What they have in common | What differs |
|---|---|---|---|
| C1 Load a file | VM-01, VM-09, LB-01 | Pick a file; it is accepted or refused; the previous content is replaced or kept | Kind of file; command line or menu; what is shown |
| C2 Explore | VM-02, VM-07, LB-02, LB-03, LB-05 | Look at what is loaded, in a loop, without changing it | Which view is active; what is looked at |
| C3 Filter | VM-03, VM-04, VM-05, VM-06 | Filter screen, optional file, display mode, Apply, new graph | Which display mode is chosen |
| C4 Build | LB-04, LB-06 | Load a build file, Build, check the result | Whether a limit was reached, and which |
| C5 Save | VM-08, LB-07, LB-08 | Save As, optional setting, save dialog, file | Format and its setting |

In short, a full session is C1, then C4 for a build file, then any mix of C2, C3 and C5.

### C1: Load a file (VM-01, VM-09, LB-01)

```mermaid
flowchart TD
    S([Start]) --> D1{"D1: Give a file on the command line?"}
    D1 -->|yes| A1["A1: Start the viewer with a machine file"]
    D1 -->|no| A2["A2: Start the viewer without a file"]
    A2 --> C1("C1: Empty page says what to load")
    C1 --> D2{"D2: Which kind of file?"}
    D2 -->|machine| A3["A3: Choose Load Model"]
    D2 -->|build file| A4["A4: Choose Load Build"]
    A3 --> D3{"D3: Pick a file or cancel?"}
    A4 --> D3
    D3 -->|cancel| C2("C2: Nothing changed")
    D3 -->|pick| D4{"D4: Is the file valid for this command?"}
    A1 --> D4
    D4 -->|no| C3("C3: Error is shown, everything is kept")
    D4 -->|machine is valid| C4("C4: Machine view, no filter, no build file")
    D4 -->|build file is valid| C5("C5: Rules view, no machine, no filter")
    C4 --> A5["OPT A5: Filter, build, or open details"]
    C5 --> A5
    C4 -.->|skip| D5
    C5 -.->|skip| D5
    A5 ==>|repeat| A5
    A5 --> D5{"OPT D5: Load another file?"}
    C2 --> D5
    C3 --> D5
    D5 ==>|yes, repeat| D2
    D5 -->|no| Z([End])
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class A5,D5 opt
```

| Story | Path through this flowchart |
|---|---|
| VM-01 | `D1, A1, D4, C4` or `D1, A2, C1, D2, A3, D3, D4, C4` |
| VM-09 | From C4: `D5, D2, A3, D3, D4, C4` |
| LB-01 | `D2, A4, D3, D4, C5` |

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | Command-line file | Path string | A1 | Path to a machine file | Optional, at most one. Build files are not accepted here |
| In | `--port`, `--no-browser` | Integer, flag | A1, A2 | 1 to 65535 (default 5000); present or absent | A bad value or an unknown option prints the usage message and exits with code 1 |
| In | Kind of file | Menu choice | D2 | **Load Model**, **Load Build** | |
| In | File picker answer | File, or cancel | D3 | A file, the same file again, cancel | Offers `.json` files |
| In | Chosen file | File, F1 or F2 | D4 | Valid, invalid, the wrong kind | F1 for Load Model and the command line, F2 for Load Build. Custom rules are refused |
| In | Session before the load | Machine, filter, build file, details | A5 | None, or any combination | Optional |
| Out | Empty page message | String | C1 | `No model loaded. Use Load Model to open a state machine file, or Load Build to open a build file.` | Only when nothing is loaded |
| Out | Load error | String, T3 | C3 | Names the file and the reason | Everything loaded before is kept. A command-line error is also on the console |
| Out | Graph | Directed graph or rules | C4, C5 | C4: the whole machine. C5: one rectangle per rule | Fits on the screen. A build file is not built |
| Out | Status line | String, T1 | C4, C5 | Machine or Rules format | |
| Out | File name in the menu bar | String | C2 to C5 | The new file in C4 and C5, otherwise as before | |
| Out | Menu state | Enabled or disabled | C4, C5 | C4: Machine, Filter, Save As enabled; Rules, Build disabled. C5: the reverse | |

### C2: Explore (VM-02, VM-07, LB-02, LB-03, LB-05)

```mermaid
flowchart TD
    S([Start: something is loaded]) --> D1{"D1: Which view is active?"}
    D1 -->|Machine| D2{"D2: What next in the Machine view?"}
    D1 -->|Rules| D3{"D3: What next in the Rules view?"}
    D2 -->|look at a state| A1["OPT A1: Click a state"]
    A1 --> C1("C1: Panel shows its variables and attributes")
    C1 --> A2["OPT A2: Close the panel"]
    A2 --> C2("C2: Panel is closed")
    C1 -.->|skip| D4
    C2 --> D4
    D3 -->|look at a rule| A3["OPT A3: Read or click a rule"]
    A3 --> C3("C3: Rule text is complete, a clicked rule opens in the editor, no detail panel")
    C3 --> D4
    D3 -->|look at the panel| A4["OPT A4: Read the Build file panel"]
    A4 --> C4("C4: Initial state and configuration are shown")
    C4 --> D4
    D2 -->|move the view| A5["OPT A5: Zoom, pan or Fit"]
    D3 -->|move the view| A5
    A5 ==>|repeat| A5
    A5 --> C5("C5: Same content, open panel stays open")
    C5 --> D4
    D2 -->|switch| D5{"D5: Is the other view available?"}
    D3 -->|switch| D5
    D5 -->|no| C6("C6: Its button is disabled")
    D5 -->|yes| A6["OPT A6: Choose the other view"]
    C6 --> D4
    A6 --> C7("C7: Other view fits the screen, nothing else changed")
    C7 --> D4
    D4{"OPT D4: Look at something else?"}
    D4 ==>|yes, repeat| D1
    D4 -->|no| Z([End])
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class A1,A2,A3,A4,A5,A6,D4 opt
```

| Story | Path through this flowchart |
|---|---|
| VM-02 | `D1, D2, A1, C1, A2, C2` |
| VM-07 | `D1, D2, A5, C5` or `D1, D3, A5, C5` |
| LB-02 | `D1, D3, A3, C3` |
| LB-03 | `D1, D3, A4, C4` |
| LB-05 | `D1, D2, D5, A6, C7`, repeated through `D3` to come back |

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | What is loaded | Session state | Start | Build file; build file and machine; machine only | Decides the views that are available |
| In | Clicked state | State ID | A1, A2 | Any visible state | Clicking the open state closes the panel |
| In | Clicked rule | Rule | A3 | Any rule | Selects the rule and opens it in the rule editor. Close the editor to go on |
| In | Zoom, pan, Fit | Wheel, drag, buttons | A5 | In, out, any distance | Zoom level stays within 0.05 to 5 (current code) |
| In | View | Choice | A6 | **Rules**, **Machine** | Rules needs a build file. Machine needs a machine |
| Out | State details | Title and lists, T2 | C1, C2 | State ID, all variables, attributes if any | At most one state. Closed by a switch of view |
| Out | Rule text | Lines of text | C3 | Name, condition, transformations or `No transformations` | In plain words. Never cut off |
| Out | Build file panel | Lists, T2 | C4 | Initial state; `maxStates`, `maxDepth`, `explorationStrategy` | Rules view only. Marks: `(default)`, `(viewer maximum)` |
| Out | Zoom and position | Decimal; x, y | C5, C7 | C5: changed. C7: the graph fits | Content does not change |
| Out | View buttons | Enabled, disabled, pressed | C6, C7 | See the table in LB-05 | One is pressed when something is loaded |
| Out | Machine, filter, mode | Session state | C1 to C7 | Same as at the start | Exploring never changes them |

### C3: Filter (VM-03, VM-04, VM-05, VM-06)

```mermaid
flowchart TD
    S([Start: Machine view is active]) --> A1["A1: Open the Filter screen"]
    A1 --> D1{"D1: Is a filter loaded?"}
    D1 -->|no| A2["A2: Choose a filter file"]
    D1 -->|yes| D2{"OPT D2: Change the filter?"}
    D1 -.->|skip, keep the loaded filter| D4
    D2 -->|replace| A2
    D2 -->|clear| A3["OPT A3: Choose Clear filter"]
    D2 -->|no| D4
    A3 --> C1("C1: Whole machine is shown, no filter is loaded")
    C1 ==>|repeat with a new filter| A2
    C1 --> A9["A9: Close the Filter screen"]
    A9 --> Z([End])
    A2 --> D3{"D3: Is the filter valid for this machine?"}
    D3 -->|no| C2("C2: Error is shown, previous filter is kept")
    C2 ==>|repeat with another file| A2
    C2 --> A9
    D3 -->|yes| C3("C3: First filter sets Emphasize, a later one keeps the mode")
    C3 --> D4{"OPT D4: Which display mode?"}
    C3 -.->|skip, keep the mode| D6
    D4 -->|Emphasize| A4["OPT A4: Select Emphasize"]
    D4 -->|Show only| A5["OPT A5: Select Show only and a path option"]
    D4 -->|Hide| A6["OPT A6: Select Hide"]
    D4 -->|Show all| A7["OPT A7: Select Show all items"]
    A4 --> D6
    A5 --> D6
    A6 --> D6
    A7 --> D6
    D6{"D6: Apply or Cancel?"}
    D6 -->|Cancel| C4("C4: Mode is unchanged")
    D6 -->|Apply| D7{"D7: Are any states visible?"}
    D7 -->|yes| C5("C5: Graph and status line fit the mode")
    D7 -->|no| C6("C6: Graph is empty and a message says why")
    C4 ==>|repeat| A1
    C5 ==>|repeat| A1
    C6 ==>|repeat| A1
    C4 --> Z
    C5 --> Z
    C6 --> Z
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class D2,A3,D4,A4,A5,A6,A7 opt
```

| Story | Path through this flowchart |
|---|---|
| VM-03 | `A1, D1, A2, D3, C3, D6, D7, C5` (add `D4, A4` when another mode is in use) |
| VM-04 | `A1, D1, A2, D3, C3, D4, A5, D6, D7, C5` |
| VM-05 | `A1, D1, A2, D3, C3, D4, A6, D6, D7, C5` |
| VM-06 | `A1, D1, D4, A7, D6, D7, C5` or `A1, D1, D2, A3, C1, A9` |

What each display mode shows (C5):

| Display mode | Visible states | Red and bold | Filter attributes in details | Matched count |
|---|---|---|---|---|
| Emphasize | All | Matches | Yes | Yes |
| Show only, all paths | Reachable matches and every path to them | Matches | Yes | Yes |
| Show only, shortest path | Reachable matches and one shortest path to each | Matches | Yes | Yes |
| Hide | All that do not match | None | None visible, because the matches are hidden | Yes |
| Show all items | All | None | No | No |

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | Filter file | File, F3 | A2 | Valid, invalid, and matching none, some, all, or only states that cannot be reached | See F3. Applied as soon as it is picked |
| In | **Clear filter** | Button | A3 | Click | Enabled only while a filter is loaded. Takes effect at once |
| In | Display mode | One of four choices | A4 to A7 | Emphasize, Show only, Hide, Show all | Disabled until a filter is loaded |
| In | Path option | One of two choices | A5 | All paths (preselected), shortest path | Enabled only with Show only |
| In | Dialog button | Choice | D6, A9 | Apply, Cancel | Cancel drops a changed mode. It does not undo a loaded or cleared filter |
| Out | Load error | String, T3 | C2 | Names the file and the reason | Previous filter and mode are kept |
| Out | Rule list | List | C3 | Condition, number of matches, attributes | File order. Shown in every mode |
| Out | Visible graph | Directed graph | C1, C4 to C6 | See the display mode table | The machine itself never changes |
| Out | Emphasis | Red outline, bold label | C5 | See the display mode table | Visible matches only |
| Out | Status line | String, T1 | C1, C4 to C6 | See the results table in F3 | |
| Out | Filter name in the menu bar | String | C1, C4 to C6 | `Filter: <name>`, with ` (off)` in Show all; hidden after Clear filter | |
| Out | Message | String | C5, C6 | `Filter matched 0 states.`, `Filter matched 2 states, but none can be reached from the starting state.`, `Filter matched every state, so all states are hidden.` | In the empty graph area for C6, above the graph for C5. None when the filter is off |

### C4: Build (LB-04, LB-06)

```mermaid
flowchart TD
    S([Start: the viewer is open]) --> A1["A1: Load a valid build file"]
    A1 --> A2["OPT A2: Check the rules and limits"]
    A1 -.->|skip| A3
    A2 ==>|repeat| A2
    A2 --> A3["A3: Choose Build"]
    A3 --> C1("C1: Page shows Building, Build is disabled")
    C1 --> D1{"D1: Did the build succeed?"}
    D1 -->|no| C2("C2: Error is shown, view and machine are kept")
    D1 -->|yes| C3("C3: Machine view shows the new machine, no filter")
    C3 --> D2{"D2: Did a limit cut the machine short?"}
    D2 -->|no| C4("C4: No message about a limit")
    D2 -->|yes| C5("C5: Message names each limit, its value and source")
    C4 --> A4["OPT A4: Filter, save or explore"]
    C5 --> A4
    C4 -.->|skip| D3
    C5 -.->|skip| D3
    A4 ==>|repeat| A4
    A4 --> D3{"OPT D3: Build again?"}
    C2 --> D3
    D3 ==>|same file, repeat| A3
    D3 ==>|changed or other file, repeat| A1
    D3 -->|no| Z([End])
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class A2,A4,D3 opt
```

| Story | Path through this flowchart |
|---|---|
| LB-04 | `A1, A3, C1, D1, C3, D2, C4` or `A1, A3, C1, D1, C2` |
| LB-06 | `A1, A3, C1, D1, C3, D2, C5` |

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | Build file | File, F2 | A1 | Rules that end, never end, or fail; no rules | See F2. To use a file changed on disk, load it again |
| In | `maxStates` | Integer, F2 | A1 | Not set (100), below, equal to and above the size of the machine; 1000; 1001 | Above 1000, 1000 is used |
| In | `maxDepth` | Integer, F2 | A1 | Not set (50); below, equal to and above the depth of the machine | The viewer has no maximum |
| In | **Build** | Button | A3 | Click | Needs a build file. Disabled while a build runs |
| Out | Progress | String | C1 | `Building…` | Gone when the build ends |
| Out | Build error | String | C2 | `Could not build '<file>': <reason>` | View, machine and filter are kept |
| Out | Machine | Directed graph | C3 | Same as `statemaker.console build` with the same limits | At most 1000 states |
| Out | Status line | String, T1 | C3 | All of all states and transitions | |
| Out | Limit message | String | C4, C5 | C4: none. C5: `The build stopped at ...` | For a default or the viewer's maximum, adds that the machine may be incomplete and what to do. For a limit in the file, adds nothing |

### C5: Save (VM-08, LB-07, LB-08)

```mermaid
flowchart TD
    S([Start: Machine view is active]) --> A1["OPT A1: Filter, zoom or pan"]
    S -.->|skip| A2
    A1 ==>|repeat| A1
    A1 --> A2["A2: Open Save As"]
    A2 --> D1{"D1: Which format?"}
    D1 -->|Mermaid or JPG| D2{"D2: Are any states visible?"}
    D1 -->|State Machine JSON| D3{"D3: Is a filter active?"}
    D2 -->|no| C1("C1: Both formats are disabled")
    D2 -->|yes, Mermaid| A6["A6: Answer the save dialog"]
    D2 -->|yes, JPG| A3["OPT A3: Select a scale"]
    D2 -.->|skip, JPG at 2x| A5
    A3 --> A5["A5: Choose Save"]
    D3 -->|no| A6
    D3 -->|yes| A4["OPT A4: Select Full Machine or Visible states only"]
    D3 -.->|skip, full machine| A5
    A3 ==>|repeat, change again| A3
    A4 ==>|repeat, change again| A4
    A4 --> A5
    A5 --> D4{"D4: Is it a JPG that is too large?"}
    D4 -->|yes| C2("C2: Message suggests what to do")
    C2 ==>|repeat with a smaller scale| A3
    D4 -->|no| A6
    A6 --> D5{"D5: Saved or cancelled?"}
    D5 -->|cancelled| C3("C3: Nothing is saved")
    D5 -->|saved| C4("C4: File holds what was chosen")
    C4 --> A7["OPT A7: Open the file again"]
    C4 -.->|skip| D6
    A7 --> C5("C5: Content is the same")
    C1 --> D6
    C2 --> D6
    C3 --> D6
    C5 --> D6
    D6{"OPT D6: Save again?"}
    D6 ==>|yes, repeat| A1
    D6 -->|no| Z([End])
    classDef opt stroke-dasharray:6 4,stroke-width:2px
    class A1,A3,A4,A7,D6 opt
```

| Story | Path through this flowchart |
|---|---|
| VM-08 | `A2, D1, D2, A6, D5, C4` (Mermaid) or `A2, D1, D2, A3, A5, D4, A6, D5, C4` (JPG) |
| LB-07 | `A2, D1, D3, A6, D5, C4, A7, C5` |
| LB-08 | `A1, A2, D1, D3, A4, A5, D4, A6, D5, C4` |

What each choice saves (C4):

| Choice | Content | Suggested name: loaded machine | Suggested name: built machine |
|---|---|---|---|
| Mermaid | Visible graph, state IDs only | `machine.mmd` | `simple-build-machine.mmd` |
| JPG | Visible graph, as on the screen | `machine.jpg` | `simple-build-machine.jpg` |
| JSON, full machine | Whole machine, no filter attributes | `machine.json` | `simple-build-machine.json` |
| JSON, visible states only | Visible graph, with filter attributes | `machine-filtered.json` | `simple-build-machine-filtered.json` |

| In/Out | Item | Type | Used at | Expected values | Constraints and validation |
|---|---|---|---|---|---|
| In | View before saving | Filter, mode, zoom, pan | A1 | Any | Optional. Zoom and pan never change a file |
| In | Format | Menu choice | D1 | **Mermaid**, **JPG**, **State Machine (JSON)** | Save As needs a machine and the Machine view. Mermaid and JPG need a visible state |
| In | Scale | One of three choices | A3 | 1×, 2× (default), 3× | JPG only. At most 50 million pixels |
| In | What to save | One of two choices | A4 | **Full Machine** (default), **Visible states only** | JSON with an active filter only. The second needs a visible state |
| In | Save dialog answer | File name and folder, or cancel | A6 | Suggested name, own name, cancel | Firefox and Safari download the file instead |
| Out | Suggested name | String | A6 | See the table above | |
| Out | Mermaid file | Text, `.mmd` | C4 | Visible states and transitions, start marked, emphasis kept | Must be valid Mermaid. No variables or attributes |
| Out | JPG file | Image, `.jpg` | C4 | Every visible state | White background |
| Out | Machine file | File, F1 | C4, C5 | Full machine or visible part | Can be read by Load Model and by the console |
| Out | Too-large message | String | C2 | Suggests a smaller scale; at 1×, a filter or Mermaid | Comes before the save dialog |


## 7. Gaps and Differences Found

These came up while comparing the PRDs with the viewer as it is now. Findings 1, 2 and 6 have been decided, and the stories include the result. The others do not change the stories, but each needs a decision before a test can say what is right.

| # | Finding | Affects |
|---|---|---|
| 1 | **Decided:** the viewer refuses a build file with a `maxStates` or `maxDepth` below 1 (build Req 4a). Before, it accepted them and built only the starting state. | LB-01, LB-03, LB-06 |
| 2 | **Decided:** the viewer refuses a build file with a rule that uses an undefined variable (build Req 4b). Before, the variable counted as `null`, and nothing was reported. | LB-01, LB-04 |
| 3 | Viewer Req 29 gives the text "No filter loaded." The page shows it without the period. | VM-06 |
| 4 | The JPG limit of 32,767 pixels on a side is in the viewer but not in the PRD, which gives only the limit of 50 million pixels (viewer Req 40a). | VM-08 |
| 5 | Viewer Req 43a (Save As is disabled when the graph is empty) was replaced by build Req 43. These stories follow the newer rule. | VM-08, LB-08 |
| 6 | **Decided:** the build file panel shows `explorationStrategy` in quotes, `"BreadthFirstSearch"`, like other strings (T2). The viewer already did this. The LB-03 scenario showed it without quotes and has been corrected. | LB-03 |
