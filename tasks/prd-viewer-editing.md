# PRD: Edit Build Files and Filters in the Viewer

## 1. Introduction/Overview

The StateMaker Viewer (`src/StateMaker.Viewer`) can load a build file, show its rules, build the machine and apply a filter. It cannot change any of them. To change a rule or a filter today, a user must edit JSON in a text editor and know its special rules, such as writing text values in single quotes inside double quotes (`"ui": "'blueai'"`).

This feature lets the user create, view, change and delete build rules and filter rules in the viewer, and save them as files. The user works with forms: lists, text boxes and buttons. The viewer writes the JSON and the expressions.

**Goal:** Let a user who knows neither JSON nor the expression syntax create, edit and save working build files and filters.

This PRD extends [prd-viewmachine-ui.md](./prd-viewmachine-ui.md) and [prd-ui-load-build.md](./prd-ui-load-build.md). Everything in them still applies unless this document says otherwise. It replaces the "Editing" non-goal in both.

### Terms

| Term | Meaning |
|------|---------|
| Build file | A JSON file with `initialState`, `rules` and optional `config`. See [Build Definition File Format](../docs/statemaker-console-usage.md#build-definition-file-format). |
| Filter | A JSON file with a list of filter rules. See [Filter Definition File Format](../docs/statemaker-console-usage.md#filter-definition-file-format). |
| Machine | The state machine shown in the Machine view. |
| Condition | The expression that decides whether a build rule can run, or whether a filter rule matches a state. |
| Transformation | One change that a build rule makes: a variable and its new value. The page calls it a "change". |
| Row | One comparison in a condition: a variable, a comparison and a value. |
| Group | Rows and other groups, joined by "all" (AND) or "any" (OR). |
| Advanced text | An expression that the user types, such as `(step + 1) * 2 < limit`. |

## 2. Goals

1. Let the user create, view, change, delete, duplicate and reorder build rules.
2. Let the user edit the initial state and the configuration, and create a build file from nothing.
3. Let the user create, view, change, delete, duplicate and reorder filter rules, and create a filter from nothing.
4. Save build files and filters that the console and the viewer can both load, **with no change to either file format**.
5. Never require the user to type JSON, quotes, escape characters or operators such as `&&`. Only a user who chooses advanced text needs the syntax.
6. Never change or lose a part of a file that the user did not edit.

## 3. User Stories

- **US1:** As a tester, I want to add a rule by filling in a form, so that I can extend a model without learning the file format.
- **US2:** As a tester, I want to type `alerts` and not `'alerts'`, so that quoting mistakes cannot break my build.
- **US3:** As a modeler, I want to introduce a new variable while I write a rule, so that I do not have to stop and edit another part of the file.
- **US4:** As a modeler, I want to build my edited rules before I save them, so that I can see whether they work.
- **US5:** As a modeler, I want to start from an empty build file, so that I can make a model entirely in the viewer.
- **US6:** As a tester, I want to create and adjust a filter while I look at the machine, so that I can quickly find the states I care about.
- **US7:** As a tester, I want to combine conditions such as "A, and either B or C" without typing an expression.
- **US8:** As an experienced user, I want to type an expression when the form cannot express what I need.
- **US9:** As any user, I want a warning before I lose unsaved changes.

## 4. Functional Requirements

### 4.1 Creating and opening build files

1. The menu bar must have a **New Build** command. It must create a build file named `new-build.json` with no variables, no rules and no configuration settings, and show it in the Rules view. Like **Load Build**, it removes the previous machine, filter and build file.
2. A build file opened with **Load Build** must be editable at once. There is no separate edit mode.
3. Build files with `custom` rules must still be refused, as they are now.

### 4.2 Editing build rules

4. The Rules view must have an **Add rule** button. It must open the rule editor with an empty rule. The new rule is added at the end of the list.
5. Clicking a rule in the Rules view must select it and open it in the rule editor.
6. The rule editor must show the rule's name, its condition (4.5) and its list of changes (4.6).
7. The rule editor must have **OK** and **Cancel**. **OK** checks the rule (4.9) and stores it in the build file in the viewer. **Cancel** leaves the build file as it was. Neither writes a file to disk.
8. The user must be able to delete a selected rule. The viewer must ask for confirmation and name the rule in the question.
9. The user must be able to duplicate a selected rule. The copy is placed after the original, and its name is the original name followed by ` copy`.
10. The user must be able to move a selected rule earlier or later. The Rules view shows rules in file order, and that order can affect state IDs and which states a limit cuts off.
11. A rule must have a name. Two rules may have the same name, because existing files allow it, but the editor must show a warning that their transitions will have the same label.

### 4.3 Editing the initial state and the configuration

12. In the build panel, the user must be able to add, change, rename and delete variables of the initial state. Each variable has a name, a type and a value (4.7).
13. Renaming a variable must update every row and change in the build file that uses it. If advanced text uses it, the viewer must refuse the rename and list the rules concerned.
14. The viewer must refuse to delete a variable from the initial state if a rule uses it and no rule sets it. The message must list the rules that use it.
15. The user must be able to set or clear `maxStates` and `maxDepth`, and to choose the exploration strategy from a list. The list shows "Breadth first" and "Depth first", and the file gets `BreadthFirstSearch` or `DepthFirstSearch`.
16. A setting that is cleared must be left out of the saved file. The panel must then show the viewer's default, marked as a default, as it does now. The viewer's defaults must never be written to the file unless the user enters them.
17. Limits must be whole numbers of 1 or more. A `maxStates` above 1000 must be accepted and saved, with the existing note that the viewer builds at most 1000.

### 4.4 Choosing and introducing variables

18. Wherever a build rule needs a variable, the user must choose it from a list of known variables. Known variables are those in the initial state and those that any rule sets. Names must be shown exactly as written, because upper and lower case matter.
19. In the build rule editor, every such list must end with **New variable…**. This is available in conditions, in changes and when a value is another variable.
20. **New variable…** must ask for a name, a type and a starting value. It must then add the variable to the initial state and select it in the list. If the user cancels the rule editor, the new variable must not be kept.
21. When the new variable is the one that a *change* sets, the user must also be offered the choice **No starting value**. The variable then exists only after a rule sets it, and nothing is added to the initial state. The choice must be off by default and must carry this note: "States before this rule runs will not have this variable. A filter that uses it will not work on those states."
22. Introducing a variable must use only the existing format: an entry in `initialState`, or an entry in a rule's `transformations`. No list of variables or types may be added to the file.
23. The viewer must refuse a new variable name that is empty, already in use, or cannot be written in an expression (see 7.3). Names that differ only in upper and lower case must be allowed, with a warning.
24. In the filter editor, the list must contain every variable that occurs in the machine, and `_stateId`, shown as "State ID". If a build file is loaded, the list must also contain its known variables (requirement 18), including unsaved edits, even if the machine does not have them yet. Variables that only some states have must be marked "not in every state", and variables that no state has must be marked "not in the machine yet". The list has no **New variable…**, because new variables are introduced in the build file.

### 4.5 Editing conditions

Build rules and filter rules must use the same condition editor.

25. A row must have a variable, a comparison and a value. The comparisons must be shown in words:

    | Shown | Written |
    |-------|---------|
    | equals | `==` |
    | does not equal | `!=` |
    | is less than | `<` |
    | is at most | `<=` |
    | is greater than | `>` |
    | is at least | `>=` |

26. For text and true/false variables, only "equals" and "does not equal" must be offered. If a loaded condition already uses another comparison, it must be shown and kept.
27. The value of a row must be either a typed value (4.7) or another variable.
28. The user must be able to add and delete rows, and to choose whether **all** or **any** of them must be true.
29. The user must be able to add a group inside a group, to any depth. Each group has its own "all" or "any" choice.
30. Each group must have a **not** option, which reverses its result.
31. A condition with no rows must be shown as "Always" and written as `true`.
32. The user must be able to switch a condition to **advanced text**. The text box must start with the expression that the rows produce.
33. The user must be able to switch from advanced text back to rows if rows can represent the expression exactly. If not, the switch must be disabled, with the reason shown.
34. When a condition is opened, it must be shown as rows if they can represent it exactly, and otherwise as advanced text. Older spellings such as `=`, `and`, `or` and `not` must be recognized.
35. Under the rows, the editor must show a read-only sentence in plain words, for example: "ui equals alerts, and either step is less than 5 or vha is true."

### 4.6 Editing changes (transformations)

36. The rule editor must list the changes the rule makes. The user must be able to add, change and delete them. A rule with no changes is allowed.
37. Each change must have a variable and one of these actions:

    | Action | Example | Written |
    |--------|---------|---------|
    | Set to a value | `ui` to `blueai` | `"ui": "'blueai'"` |
    | Copy another variable | `previous` from `ui` | `"previous": "ui"` |
    | Calculate: a variable, an operation, and a value or variable | `step` is `step` plus `1` | `"step": "step + 1"` |
    | Advanced text | | as typed |

38. The operations must be plus, minus, times, divided by and remainder.
39. A rule must not change the same variable twice. The list for a change must leave out variables that the rule already changes.
40. The editor must say that all changes in a rule use the values from *before* the rule runs.
41. When a rule is opened, each change must be shown with the simplest action that represents it exactly, and otherwise as advanced text.

### 4.7 Values and formatting

42. The user must type values as they are, without quotes or escape characters. The viewer must add them where the format needs them.
43. Every value must have a visible type: **Text**, **Number** or **True/False**. True/False values must be chosen and not typed.
44. When a variable is chosen, the type must default to the type of that variable in the initial state (build rules) or in the machine (filters). The user must be able to change it. Text `5` and number `5` must stay different.
45. Text may contain any character, including `'`, `"`, `\`, line breaks and non-English letters, and may be empty. After saving and loading, it must be exactly the same.
46. Numbers must use `.` as the decimal mark, whatever the language of the computer. An invalid number must be refused, with an explanation.
47. If a loaded file has a value of another kind, such as `null`, a list or an object, the viewer must show it read-only and keep it when saving. The user must be able to delete it or replace it with one of the three types.
48. Lists and details that show expressions, including the rule rectangles in the Rules view and the rules on the Filter screen, must use the plain words of 4.5 and 4.6. Advanced text is shown as typed.

### 4.8 Editing filters

49. **Filter** must still need a machine. The Filter screen must have a **New filter** button, which starts a filter named `new-filter.json` with no rules.
50. On the Filter screen, the user must be able to add, change, delete, duplicate and reorder filter rules, whether the filter is new or was loaded from a file.
51. Each filter rule must have a condition (4.5) and a list of attributes. The user must be able to add, change, rename and delete attributes. An attribute has a name, which the user types, and a value (4.7).
52. The screen must say that later rules replace attributes of the same name from earlier rules.
53. Edits must not affect the graph until the user chooses **Apply**. **Apply** applies the filter and the display mode together.
54. **Cancel** must discard all edits made since the screen was opened or since the last **Apply**. If there are any, it must ask first.
55. After **Apply**, the number of states that each rule matches must be correct for the edited rules. Before that, the count of an edited rule must be shown as unknown and not as its old number.
56. If a filter cannot be applied, the viewer must show the reason, keep the screen and the edits open, and leave the graph as it was.
57. Choosing a file on the Filter screen must still apply it at once, as it does now. If there are unsaved changes, 4.11 applies first.
58. When the first filter is a new one, its display mode must start as **Emphasize**, as for a loaded filter.

### 4.9 Checking input

59. The viewer must check input when the user chooses **OK** or **Apply**. Each message must be next to the input concerned, in plain words, and say how to correct it. Messages about rows and values must not mention JSON, quotes or expression syntax.
60. Advanced text must be refused if its syntax is invalid or, in a build rule, if it uses an unknown variable. For an unknown variable in a build rule, the message must offer two corrections: add it as a new variable, or write it as text.
61. Filter conditions that use a variable that some or all states do not have must show a warning that the filter may not work on this machine. The user must still be able to keep and save the filter. If **Apply** then fails, requirement 56 applies.
62. An edited build file must pass the same checks as a loaded one (`BuildFile.Parse`).

### 4.10 Building after edits

63. **Build** must use the edited rules, initial state and configuration, whether or not they have been saved.
64. When the build file changes after a machine was built from it, the machine must be kept and marked **out of date**. The mark must be visible in both views.
65. An out-of-date machine must work as before, including filters and **Save As**. The mark must go away only when the user builds again or loads something else.
66. If a build fails, the viewer must show the reason and keep the edits and the previous machine.

### 4.11 Saving and unsaved changes

67. The Rules view must have a **Save Build File** command, and the Filter screen a **Save filter** command.
68. Both must always open the standard save dialog, with the current file name as the suggestion. Cancelling must save nothing. Firefox and Safari download the file instead, as they do for other files.
69. **Save filter** must save the rules as they are on the screen, including edits that have not been applied. It must not apply them.
70. After saving, the viewer must use the name the user chose, where the browser reports it, and consider the changes saved.
71. A build file with no rules, or a filter with no rules, may be saved.
72. Saved files must be indented JSON in UTF-8.
73. Everything the user did not edit must keep its meaning in the saved file, including unknown properties, the order of rules and variables, and values such as `5.0`. An unedited expression must be saved exactly as it was written. Indentation may change.
74. While a build file or filter has unsaved changes, the viewer must show a mark next to its name.
75. Before an action that would lose unsaved changes, the viewer must ask whether to **Save**, **Discard** or **Cancel**. If a save is cancelled or fails, the action must not go ahead. This applies to:
    - **Load Model**, **Load Build** and **New Build**, for the build file and the filter.
    - **Build**, for the filter, but only when the keep-filter setting (requirement 77) is off, because building then removes the filter.
    - **New filter**, **Choose file…** and **Clear filter**, for the filter.
76. Closing the browser tab with unsaved changes must show the browser's own warning.

### 4.12 Keeping the filter after a build

77. The Filter screen must have a setting, "Keep the filter after a build". It must be off at first, so that building removes the filter as it does now. It lasts until the viewer stops.
78. When the setting is on, **Build** must keep the filter, its unsaved changes and the display mode, and apply them to the new machine. If the filter does not work on the new machine, the viewer must keep it loaded but not applied, show the whole machine, and give the reason.

## 5. Non-Goals (Out of Scope)

- **File format changes.** Neither format gets new properties or rules.
- **Editing the machine.** States and transitions cannot be edited directly; the user changes the rules and builds again.
- **Custom rules.** They cannot be loaded, created or edited.
- **Overwriting without asking.** There is no command that saves to the original location without a dialog.
- **Automatic rebuilding** after an edit.
- **Undo and redo.** **Cancel** in an editor is the only way back.
- **A JSON text editor** in the viewer.
- **Functions in rows.** Functions of the expression language are available only in advanced text.
- **Several users or tabs.** The viewer still has one session, which all tabs share.
- **Changes to the console's commands or to how expressions are evaluated.**

## 6. Design Considerations

**Rule editor.** A suggestion, not a fixed layout:

```
Edit rule
  Name   [ User_Schedules        ]

  When   ( all v ) of these are true               [ ] not
         [ ui    v ] [ equals       v ] [ Text   v ] [ alerts ]   x
         ( any v ) of these are true               [ ] not
             [ step v ] [ is less than v ] [ Number v ] [ 5     ]   x
             [ vha  v ] [ equals      v ] [ True/False v ] [ true v ]   x
             + Add condition   + Add group
         + Add condition   + Add group             Use advanced text

  Then   [ ui    v ] [ set to      v ] [ Text   v ] [ blueai ]    x
         [ step  v ] [ calculate   v ] [ step v ] [ plus v ] [ Number v ] [ 1 ]   x
         + Add change

                                              [ Cancel ]  [ OK ]
```

- Follow the style of the existing side panels and dialogs in `wwwroot/index.html` and `viewer.css`.
- All editors must be usable with only the keyboard, and every input must have a label.
- An empty Rules view should say how to start: "This build file has no rules. Choose Add rule."
- Show text values in a way that makes empty text and spaces at the ends visible.

## 7. Technical Considerations

### 7.1 Where the work belongs

- The server must convert between expressions and rows, and write the JSON. The page sends and receives structured data and never builds an expression. This follows the existing design, where the page has no filter logic of its own, and it can be tested without a browser.
- Use NCalc's own parser (package `NCalcSync`, already used) to read expressions. Do not search the text with regular expressions: quoted text can look like a variable or an operator.
- "Represent exactly" (requirements 33, 34 and 41) means that the rows produce an expression with the same parsed structure as the original, apart from different spellings of an operator and extra brackets. If in doubt, use advanced text.
- NCalc gives `&&` priority over `||`. Put brackets around each nested group, so that the result does not depend on this.

### 7.2 Keeping what the user did not edit

The loaders (`BuildDefinitionLoader`, `FilterDefinitionLoader`) drop unknown properties and turn lists and objects into text. Writing a file from their results would lose data. Keep the original JSON, for example as a `JsonNode`, and change only the edited parts.

`BuildFile` cannot be changed after it is created. `ViewerSession.Build` uses this: it compares references to detect that another file was loaded during a build. If each edit creates a new `BuildFile`, this check also covers edits made during a build, but its message ("another file was loaded") must then be corrected.

### 7.3 Facts about expressions

These were checked by running the current `ExpressionEvaluator`:

| Fact | Consequence |
|------|-------------|
| Inside single quotes, `'` is written `\'` and `\` is written `\\`. Doubling the quote (`''`) is a syntax error. | Escape the backslash first and then the quote. The JSON library then adds its own escaping. |
| `my var` is a syntax error, and `a-b` means "a minus b". `[my var]` and `[a-b]` work. | Put brackets around any name that is not only letters, digits and `_`, that starts with a digit, or that is a word of the language. |
| `[a]b]` is a syntax error. | Refuse a new variable name that contains `]`. |
| `s == 5` is true when `s` is the text `5`. | Keep the types apart in the file even though comparisons do not. |
| `'1' + '2'` gives the number 3, while `'x' + 'y'` gives `xy`. | Offer calculations only for numbers. Joining text needs advanced text. |
| `4 / 2` gives the decimal number 2. | Nothing to do, but do not expect a whole number in tests. |
| `null` works in a build but not in a filter. | This is why `null` is not offered as a type. |
| A filter fails on a state that does not have the variable, or where it is `null`. | This is the reason for requirements 21, 24 and 61. |

### 7.4 Other code to change

- Add API endpoints to `Program.cs`. They must return status 400 with `{ "error": "..." }` for refused input and leave the session unchanged, as the existing ones do.
- Add new log messages to `ViewerLog.cs`. Log names and counts only, and no values or expressions.
- Add the ID of every new page element to `UiElementIds.cs`. `UiElementIdsTests` fails otherwise.
- `UiElementIds`, the page objects in `src/StateMaker.UITests/PageObjects` and the test hook `getDrawnGraph()` are used by the UI tests. The labels of rule rectangles change (requirement 48), so the tests that read them must be updated on purpose.
- Update `docs/statemaker-viewer-usage.md`, `docs/architecture/viewer-architecture.md` and the non-goals in the two earlier PRDs.

### 7.5 Testing
- Use a strict red/green test-driven design approach. Write the automated checks first in the same task as the product changes they cover.
- Implement lowest level of abstraction first at the unit level to cover business logic. This includes UI components which ought to be testable even when not using a fully loaded app.
- Do not modify any existing automation. Do not regress any prior behaviors in any single task. Instead, add new behaviors, cover them in one task. Once that task is complete, changes to existing behavior to accomodate new behaviors can happen.
- End-to-end UI tests based on the existing Playwright suite should remain simple in this work. Complexe end-to-end scenarios for editing will come later.
- During unit test writing, attempt to cover all of the following:
  - all branches in the new code
  - all conditional evaluations
  - error handling
  - looping covers loop iterations of zero, once, multiple, abort mid-loop (if it makes sense)
  - each of any special values (e.g. enumerations, etc.)
  - invalid inputs the UI is meant to handle
  - valid values the input is meant to handle specially

## 8. Success Metrics

1. **No syntax needed.** A person who has never seen the file format can create a build file with three rules and a new variable, build it, filter it and save both files, without help and without using advanced text.
2. **Nothing is lost.** Every valid sample build file and filter in `samples/` and `src/StateMaker.Tests/sampledata/` can be loaded and saved without edits, and the result has the same JSON content.
3. **Same result.** A machine built from an edited file in the viewer is the same as the one `statemaker.console build` makes from the saved file, when both use the same limits.
4. **Forms cover real use.** Every valid condition in the sample files that uses only comparisons, AND, OR and NOT opens as rows and not as advanced text.
5. **Any text works.** Automated tests save and load text values with `'`, `"`, `\`, line breaks, non-English letters, number-like text and empty text, and get back exactly the same values.
6. **No lost work.** UI tests cover every action in requirement 75, with each of the three answers.
7. All existing tests pass, apart from the ones changed on purpose for requirement 48.

## 9. Open Questions

1. **Filters after a rebuild.** Building removes the filter, as it does now. Someone who edits a rule, builds and looks at the result again and again must reload the filter each time. Should the viewer keep the filter and apply it to the new machine when it can?
Answer: add a new setting to keep the filter or not
2. **Filters for variables that do not exist yet.** Requirement 24 allows only variables that the machine has. Should a user also be able to write a filter for a variable that is in the edited rules but not yet in the built machine? It could be saved but not applied.
Answer: Allow variables so long as they are in the edited rules. This allows user exploration of possibilities of implied rules.
3. **Sample files with `=`.** Some sample conditions use `=` and not `==`. Both work. An unedited condition keeps `=`, and an edited one gets `==`. Is that acceptable?
Answer: yes
4. **Size of the work.** Nested groups and advanced text are the largest part. If the work must be split, should the first release have build rule editing, filter editing, or both with simple rows only?
Answer: We are not splitting the work. All of it happens in this release.
