# Tasks: Edit Build Files and Filters in the Viewer

Source PRD: [prd-viewer-editing.md](prd-viewer-editing.md)

## Relevant Files

New file names are suggestions.

### Viewer server: `src/StateMaker.Viewer/`

- `Editing/ConditionModel.cs`, `Editing/ChangeModel.cs`, `Editing/EditorValue.cs` - New. Rows, groups, changes and typed values, as the page sends and receives them.
- `Editing/ExpressionReader.cs` - New. Turns an expression into rows or a change, or says why it cannot.
- `Editing/ExpressionWriter.cs` - New. Turns rows, changes, values and variable names into an expression.
- `Editing/ExpressionDescriber.cs` - New. Describes conditions and changes in plain words.
- `Editing/BuildDocument.cs`, `Editing/FilterDocument.cs` - New. The JSON of a build file or filter, and the edits to it.
- `Editing/EditException.cs` - New. An edit that is refused, with a message for the user and the input it belongs to.
- `BuildFile.cs` - Keep the document that the build file was read from.
- `ViewerSession.cs` - Edits, the out-of-date mark, the keep-filter setting and unsaved changes.
- `EditingEndpoints.cs` - New. The endpoints for editing, called from `Program.cs`.
- `Program.cs`, `ApiMessages.cs`, `GraphDto.cs`, `ViewerLog.cs` - New endpoints, messages and log entries.
- `UiElementIds.cs` - The ID of every new element in `index.html`.

### Viewer page: `src/StateMaker.Viewer/wwwroot/`

- `js/editors/value-editor.js`, `variable-list.js`, `new-variable.js`, `condition-editor.js`, `change-list.js`, `attribute-list.js` - New. Page components, one per file.
- `js/editors/editor-tools.js` - New. What the components share, with a description of their common shape. Must be loaded before the other files in `js/editors`.
- `js/editors/editor-dialog.js`, `rule-editor.js`, `rule-list.js`, `initial-state-editor.js`, `configuration-editor.js`, `filter-rule-editor.js` - New. The dialog around an editor, and the editors of the build file and the filter.
- `js/viewer.js`, `index.html`, `css/viewer.css` - Use the components in the Rules view and the Filter screen.

### Tests

- `src/StateMaker.Tests/Editing/*Tests.cs` - New. One class for each class in `Editing/`.
- `src/StateMaker.Tests/ViewerBuildEditingTests.cs`, `ViewerFilterEditingTests.cs`, `ViewerUnsavedChangesTests.cs` - New. Editing with `ViewerSession`.
- `src/StateMaker.Tests/ViewerEditingHttpTests.cs` - New. The new endpoints.
- `src/StateMaker.Tests/ViewerEditingConsistencyTests.cs` - New. Sample files and comparison with the console.
- `src/StateMaker.UITests/Tests/Components/` - New. Tests of each page component without the viewer.
- `src/StateMaker.UITests/Infrastructure/ComponentTest.cs` - New. Base class of the component tests.
- `src/StateMaker.UITests/Tests/Editing/` - New. Simple end-to-end tests.
- `src/StateMaker.UITests/PageObjects/` - New page objects for the editors. Existing ones change only in task 9.0.

### Documentation

- `docs/statemaker-viewer-usage.md`, `docs/architecture/viewer-architecture.md`, `docs/test/ui-test-design.md`, `README.md`, `docs/README.md`
- `tasks/prd-viewmachine-ui.md`, `tasks/prd-ui-load-build.md`

### Notes

**How to work**

- **Test first (PRD 7.5).** Sub-tasks that start with "Tests" come before the code they cover. Run them, see them fail for the expected reason, and then write the code.
- **What to cover.** Every branch and condition; every error; loops that run zero, one and many times, and that stop early where they can; every value of an enumeration; invalid input; and input that needs special handling.
- **Add first, change later (PRD 7.5).** Tasks 1.0 to 8.0 only add behavior. At the end of each, every existing test must pass without modification. If one fails, the new code is wrong, or the change belongs in task 9.0.
- **Never relax an existing check to make it pass.** Report the conflict and ask.
- **End-to-end tests stay simple.** One plain path for each feature. Put detailed cases in unit and component tests.

**Commands**

- Unit tests: `dotnet test src/StateMaker.Tests`. One class: add `--filter "FullyQualifiedName~ExpressionReaderTests"`.
- UI tests: `dotnet test src/StateMaker.UITests`.
- Rich UI tests, which are skipped unless asked for: `$env:STATEMAKER_RICH_UI = "1"`, then `dotnet test src/StateMaker.UITests --filter "Suite=RichStories"`.
- CI builds with `--warnaserror` and requires 80% line coverage.

**Design rules**

- The page never builds or reads an expression. It sends and receives rows, changes and values, and the server does the rest.
- A successful request that changes the session returns the whole `GraphDto`. A refused one returns status 400 and changes nothing.
- Insert text into the page with `textContent` or `value`, never as HTML.
- `UiElementIdsTests` compares the `id`s in `index.html` with `UiElementIds.cs`. Components that appear more than once must not have fixed IDs. Connect labels by putting the input inside the `<label>`.
- Do not change the console, the library's loaders or the evaluator.

"PRD 22" refers to a numbered requirement in the source PRD. "Answer 1" refers to an answer in its section 9.

## Instructions for Completing Tasks

**IMPORTANT:** As you complete each task, you must check it off in this markdown file by changing `- [ ]` to `- [x]`. This helps track progress and ensures you don't skip any steps.

Example:
- `- [ ] 1.1 Read file` → `- [x] 1.1 Read file` (after completing)

Update the file after completing each sub-task, not just after completing an entire parent task.

## Tasks

- [x] 0.0 Create feature branch
  - [x] 0.1 Create and check out a branch for this feature (`feature/editing-in-viewer` already exists)

- [x] 1.0 Translate between expressions and the rows, groups and changes of the editors, and describe them in plain words (PRD 4.5, 4.6, 4.7, 7.3)
  - [x] 1.1 Define the models. A value has a kind (Text, Number, True/False) and its content; keep a number as text, so that `5` and `5.0` stay different. A condition is a group or advanced text. A group has all/any, not, and a list of rows and groups. A change has a variable and an action: set, copy, calculate or advanced text.
  - [x] 1.2 Tests for writing values and names: empty text, `'`, `"`, `\`, line breaks, non-English letters, text that looks like a number; whole, decimal and negative numbers; `true` and `false`; plain names, and names that need brackets (spaces, `-`, a leading digit, words such as `and`, `not` and `true`). Evaluate each result with `ExpressionEvaluator` and check that the original value comes back.
  - [x] 1.3 Write values and names in `ExpressionWriter`. Escape `\` first and then `'`. Use the invariant culture for numbers.
  - [x] 1.4 Tests for number input: valid whole, decimal and negative numbers; empty, letters, `1,5`, and numbers that are too large. Run one test with a culture that uses a decimal comma.
  - [x] 1.5 Check number input, with a message in plain words (PRD 46).
  - [x] 1.6 Tests for writing conditions: no rows (`true`); one row; several rows with all and any; nested groups; not on the outer and on a nested group; every comparison; a variable as the value; an empty nested group, which must be refused.
  - [x] 1.7 Write conditions. Put brackets around every nested group (PRD 7.1).
  - [x] 1.8 Tests for reading conditions: everything that 1.6 writes; older spellings (`=`, `<>`, `and`, `or`, `not`); extra brackets; `a && b || c`; `true` as "Always". These must be refused with a reason: arithmetic, functions, a value on the left, a variable on its own, `null`, and invalid syntax.
  - [x] 1.9 Read conditions in `ExpressionReader` with NCalc's parser. Facts about its result: brackets leave no trace, `a && b && c` is nested to the left, `-7` is a "negate" around `7`, and `5.0` is a `Double` with the value 5, which must be written as `5.0` again.
  - [x] 1.10 After reading, write the rows, parse the result and compare the two parsed structures. If they differ, use advanced text (PRD 7.1). Ignore the `Id` of identifiers, which is different each time.
  - [x] 1.11 Tests for reading and writing changes: every action and every operation; both kinds of second operand; and expressions that must stay advanced text, such as `(a + 1) * 2`.
  - [x] 1.12 Read and write changes, with the simplest action that is exact (PRD 41).
  - [x] 1.13 Tests for the plain words: every comparison, action and operation; all, any, not and nested groups; "Always"; empty text and spaces at the ends; `_stateId` as "State ID"; advanced text as typed.
  - [x] 1.14 Write `ExpressionDescriber` (PRD 35, 48). Nested groups must read without doubt, as in "ui equals alerts, and either step is less than 5 or vha is true".
  - [x] 1.15 Test over every valid sample file: each condition that uses only comparisons, AND, OR and NOT opens as rows (PRD 8, metric 4). Reading and writing it gives the same parsed structure.

- [x] 2.0 Edit build files and filters in memory and write them as JSON, without losing anything the user did not edit (PRD 4.2, 4.3, 4.4, 4.8, 73, 7.2)
  - [x] 2.1 Tests for reading and writing without edits: every valid sample build file and filter gives the same JSON content. Add files with unknown properties at every level, `5.0`, `null`, lists, objects, no `config`, and the same property twice.
  - [x] 2.2 Write the common part of `BuildDocument` and `FilterDocument`: keep a `JsonNode`, and write indented UTF-8 without a byte order mark. Use `JavaScriptEncoder.UnsafeRelaxedJsonEscaping`; otherwise `'` is saved as `\u0027`. `JsonNode` fails on a property that occurs twice, while the loaders use the last one, so keep the last one.
  - [x] 2.3 Make edits return a new document and leave the old one unchanged, so that a refused edit cannot leave a half-changed file.
  - [x] 2.4 Tests for rules: add, change, delete, duplicate, move up and down; first, last and only rule; a position that does not exist; an empty name; two rules with the same name.
  - [x] 2.5 Edit rules in `BuildDocument`. If the submitted rows or change equal what the original text reads as, keep the original text (PRD 73, answer 3). Keep unknown properties of a changed rule, and copy them to a duplicate.
  - [x] 2.6 Tests for variables: add, change value and type, rename, delete; order kept after a rename; a rename that updates conditions, changes and copied variables; a rename refused because of advanced text; a delete refused because a rule uses the variable; a delete allowed because a rule sets it; text that contains the variable's name must not change.
  - [x] 2.7 Edit variables in `BuildDocument` (PRD 12–14). Refusals list the rules by name.
  - [x] 2.8 Tests and code for known variables: those in the initial state, then those that rules set, each with its type if known, and whether it has a starting value (PRD 18, 44).
  - [x] 2.9 Tests and code for checking new names (PRD 23): empty, in use, contains `]`, and different only in upper and lower case (a warning). Write the name and read it back, and refuse it if the result differs. Also refuse `null`, `_stateId` and `attributes`, which have a special meaning in expressions, filters and machine files.
  - [x] 2.10 Tests for a rule with new variables: none, one and several; with and without a starting value; a refused rule must add no variables.
  - [x] 2.11 Add a rule and its new variables in one edit (PRD 19–22).
  - [x] 2.12 Tests and code for the configuration: set and clear each setting, both strategies, 0, 1, negative, not a whole number, above 1000, and no `config` at all. Never write a default. Leave out `config` if it becomes empty, unless the file had it (PRD 15–17).
  - [x] 2.13 Refuse an edit that leaves a variable used but defined nowhere, for example deleting the only rule that sets it. Name the variable and the rules that use it.
  - [x] 2.14 Tests for filters: add, change, delete, duplicate and move rules; add, change, rename and delete attributes; keep attribute values that are `null`, a list or an object; an empty or repeated attribute name.
  - [x] 2.15 Create a filter document from a list of edited rules. Each rule has its position in the original document, or none if it is new, so that unknown properties and unedited text can be kept.
  - [x] 2.16 Add the two empty documents: a build file with an empty `initialState` and no rules, and a filter with no rules (PRD 1, 49, 71).

- [x] 3.0 Add build file editing to the server: new file, rules, variables, configuration, checks, building and the out-of-date mark (PRD 4.1 to 4.4, 4.9, 4.10)
  - [x] 3.1 Let `BuildFile` keep its `BuildDocument`, and create the edited `BuildFile` by passing the new JSON to `BuildFile.Parse`. Every edit then gets the same checks as a loaded file (PRD 62).
  - [x] 3.2 Tests in `ViewerBuildEditingTests`: a new build file replaces everything; each edit changes the session; a refused edit changes nothing; an edit without a build file is refused; files with custom rules are still refused.
  - [x] 3.3 Add the edits and **New Build** to `ViewerSession`, under its lock.
  - [x] 3.4 Tests for building: unsaved edits are used; an edit marks the machine as out of date; the filter, exports and display modes still work on such a machine; building, loading and **New Build** remove the mark; a failed build keeps the edits, the machine and the mark (PRD 63–66).
  - [x] 3.5 Add the out-of-date mark. An edit during a build already discards the result, because `Build` compares references. Correct the message so that it also fits an edit (PRD 7.2), and keep the existing message for a loaded file, which tests may check.
  - [x] 3.6 Tests and code for checking rules (PRD 11, 59, 60): each error names the input it belongs to. An unknown variable in advanced text gives its name, so that the page can offer the two corrections. A repeated rule name gives a warning and not an error.
  - [x] 3.7 Extend `GraphDto` with what the editors need: each rule as rows and changes, its description in plain words, the known variables, typed initial values and the mark. Only add properties; the page and existing tests use the current ones.
  - [x] 3.8 Tests in `ViewerEditingHttpTests` for each new endpoint: success, refused input, missing fields and an invalid position.
  - [x] 3.9 Add the endpoints for the new build file and for editing rules, variables and the configuration. Let `ErrorResponse` optionally carry a list of errors with their inputs.
  - [x] 3.10 Tests and code for two endpoints that do not change the session: one turns rows into an expression and plain words, and the other turns advanced text into rows, or says why it cannot (PRD 32, 33, 35).
  - [x] 3.11 Tests and code for new log messages. Log names and counts only, with no values or expressions.

- [x] 4.0 Add filter editing to the server, including variables from the edited rules and the setting that keeps the filter after a build (PRD 4.8, 4.9, answers 1 and 2)
  - [x] 4.1 Tests for applying an edited filter: new and loaded filters; rules and display mode together; the first filter starts as **Emphasize**; correct counts for each rule; no rules; a failure keeps the previous filter, mode and graph (PRD 53–58).
  - [x] 4.2 Apply an edited filter in `ViewerSession`. Share the code of `LoadFilter`, and keep its behavior.
  - [x] 4.3 Tests and code for the variables a filter can use: those of the machine, "State ID", and those of the loaded build file with its edits (answer 2). Mark the ones that are "not in every state" and "not in the machine yet". A variable that is `null` in a state counts as missing there.
  - [x] 4.4 Tests and code for the warning about such variables (PRD 61). It is a warning only, because `&&` and `||` can skip the part with the missing variable. If applying does fail, replace the evaluator's message, which mentions quotes, with one in plain words (PRD 59).
  - [x] 4.5 Tests for the keep-filter setting (PRD 77, 78): off by default, and building then removes the filter as before; on, and the filter and mode are applied to the new machine; on, and the filter does not work on the new machine.
  - [x] 4.6 Add the setting, which lasts until the viewer stops. If the filter does not work on the new machine, keep it loaded but not applied, show the whole machine, and give the reason. Send "not applied" as a separate property, so that the page shows no old counts.
  - [x] 4.7 Make sure that changing the display mode of a filter that is not applied gives status 400 with the reason, and not an unexpected error. Write the test first.
  - [x] 4.8 Tests and code for the endpoints: apply an edited filter, change the setting, and create the JSON of a filter that has not been applied (PRD 69). Add the log messages.
  - [x] 4.9 Extend `GraphDto` with the filter rules as rows, their typed attributes and plain words, the filter variables and the setting. Only add properties.

- [x] 5.0 Make the page components that both editors share: value, variable list, new variable and condition editor (PRD 4.4, 4.5, 4.7, 6)
  - [x] 5.1 Set up component tests in `Tests/Components`: an empty page in Playwright that loads only the component's script and `viewer.css`, with no viewer server. Add one trivial component test to prove that it works, also in CI.
  - [x] 5.2 Decide the shape that all components share, and describe it in a comment: a plain script, as the page uses now, that adds a function to one global object. The function gets its data and callbacks, and returns an element with a way to read the value and to show errors. Calls to the server are passed in as callbacks, so that tests can replace them.
  - [x] 5.3 Tests for the value editor: each type; changing the type; a True/False choice; empty text; spaces at the ends; line breaks; `'`, `"` and `\`; a read-only `null`, list or object that can be replaced (PRD 42–47).
  - [x] 5.4 Write the value editor. Use a text box that can hold several lines, because an ordinary one removes line breaks.
  - [x] 5.5 Tests for the variable list: no, one and many variables; "not in every state" and "not in the machine yet"; with and without **New variable…**; a selected variable that is no longer known.
  - [x] 5.6 Write the variable list (PRD 18, 19, 24).
  - [x] 5.7 Tests for **New variable…**: name, type and starting value; cancel; a refused name; the upper and lower case warning; **No starting value** only for the variable that a change sets, off by default, with its note (PRD 20, 21, 23).
  - [x] 5.8 Write the new variable form. It returns the variable to the editor and sends nothing to the server.
  - [x] 5.9 Tests for condition rows: add and delete; no rows; every comparison; only two comparisons for text and true/false; a loaded comparison outside that list is kept; a default type that follows the variable; a variable as the value (PRD 25–28, 44).
  - [x] 5.10 Write the rows of the condition editor.
  - [x] 5.11 Tests for groups: add, delete, nest to three levels, all/any, and not (PRD 29, 30).
  - [x] 5.12 Write the groups, and make deep nesting readable.
  - [x] 5.13 Tests for advanced text: switching to it starts with the current expression; switching back works, or is disabled with the reason; a slow answer from the server must not replace newer input (PRD 32, 33).
  - [x] 5.14 Write the switch and the sentence in plain words (PRD 35). Wait for a short pause in typing before asking the server.
  - [x] 5.15 Tests and code for errors next to the input they belong to, and for the two corrections for an unknown variable (PRD 59, 60).
  - [x] 5.16 Test every component with only the keyboard, and check that every input has a label. After a row is deleted, the focus must go to a sensible place.

- [x] 6.0 Add build file editing to the Rules view (PRD 4.1, 4.2, 4.3, 4.6, 4.9, 4.10)
  - [x] 6.1 Component tests and code for the change list: add, change and delete; every action; variables that are already changed are left out; the note that all changes use the values from before the rule runs (PRD 36–41).
  - [x] 6.2 Component tests and code for the rule editor: name, condition and changes; **OK** and **Cancel**; the warning for a repeated name; errors keep it open. Use a `<dialog>`, as the page does for its other dialogs. Escape must do the same as **Cancel**.
  - [x] 6.3 Keep new variables in the editor until **OK**, offer them in its other lists, and send them together with the rule (PRD 20).
  - [x] 6.4 Add a list of rules to the build panel, with **Add rule** and buttons to edit, duplicate, delete and move each rule. The drawing cannot be used with the keyboard, so this list is needed in any case. Clicking a rectangle comes in task 9.0. Disable moving the first rule up and the last one down.
  - [x] 6.5 Ask before deleting a rule, and name it in the question (PRD 8).
  - [x] 6.6 Component tests and code for editing the initial state: add, change, rename and delete, and refusals with their list of rules (PRD 12–14). Leave the existing `build-initial-state` list as it is, because tests read it.
  - [x] 6.7 Component tests and code for editing the configuration (PRD 15–17). Leave the existing `build-config` list as it is.
  - [x] 6.8 Add **New Build** to the menu bar (PRD 1).
  - [x] 6.9 Show the out-of-date mark in both views, in an element of its own, because tests read the text of `model-file-name` (PRD 64).
  - [x] 6.10 Send every edit through `updateGraph`, so that requests stay in order. Keep the zoom and position of the Rules view after an edit.
  - [x] 6.11 Add the page objects, and simple end-to-end tests: make a new build file with one variable and one rule, and build it; edit a rule of `samples/simple-build.json`; add a new variable while editing a rule; see the out-of-date mark come and go.

- [x] 7.0 Add filter editing and the keep-filter setting to the Filter screen (PRD 4.8, 4.9, answers 1 and 2)
  - [x] 7.1 Component tests and code for the attribute list: add, change, rename and delete; each type; read-only values; empty and repeated names (PRD 51).
  - [x] 7.2 Component tests and code for the filter rule editor: a condition and the attribute list, without **New variable…**.
  - [x] 7.3 Keep the edited rules in the page until **Apply**. Show the count of an edited rule as unknown (PRD 53, 55).
  - [x] 7.4 Add **New filter**, **Add rule** and buttons to edit, duplicate, delete and move each rule (PRD 49, 50). Existing tests compare the exact text of each item in `filter-rules` and count its list items. Draw the buttons' icons with CSS, give them an `aria-label`, and do not put lists inside the items.
  - [x] 7.5 Make **Apply** send the edited rules and the display mode together. Without edits, it must do exactly what it does now. Enable the display modes for a new filter.
  - [x] 7.6 Make **Cancel** and Escape discard the edits, and ask first if there are any (PRD 54). If applying fails, keep the screen and the edits open, with the reason (PRD 56).
  - [x] 7.7 Add the note that later rules replace attributes of earlier ones (PRD 52), and the setting "Keep the filter after a build" (PRD 77).
  - [x] 7.8 Show why a kept filter is not applied, in the Machine view and on the Filter screen.
  - [x] 7.9 Add the page objects, and simple end-to-end tests: make a new filter with one rule and apply it; edit a loaded filter; cancel an edit; build with the setting on and off; write a filter for a variable that is not in the machine yet, and see why it cannot be applied.

- [ ] 8.0 Save build files and filters, and protect unsaved changes (PRD 4.11)
  - [x] 8.1 Tests for unsaved changes on the server: none after loading, creating or saving; some after an edit; none after an edit that is changed back. Compare the current JSON with the JSON that was loaded, created or last saved.
  - [x] 8.2 Track unsaved changes in `ViewerSession` for the build file and the filter, and add them to `GraphDto`.
  - [x] 8.3 Tests and code for the endpoints that return the build file's JSON, and that record a save with the name and content that were saved. Recording the content matters, because the user can make an edit while the save dialog is open. The filter's JSON comes from 4.8.
  - [x] 8.4 Let `saveFile` in `viewer.js` also report the chosen name. Without a save dialog (Firefox and Safari), use the suggested name. Keep its result for the existing callers (PRD 68, 70).
  - [x] 8.5 Add **Save Build File** to the Rules view and **Save filter** to the Filter screen. **Save filter** saves what is on the screen and does not apply it (PRD 67, 69).
  - [x] 8.6 Show the mark for unsaved changes in elements of its own, next to the file names (PRD 74). Count edits that have not been applied as unsaved too.
  - [x] 8.7 Component tests and code for the **Save / Discard / Cancel** question: each answer, Escape as **Cancel**, a cancelled save and a failed save.
  - [x] 8.8 Ask the question before each action in PRD 75. If both the build file and the filter have unsaved changes, ask about each. Building needs the question only when the keep-filter setting is off.
  - [ ] 8.9 Ask before opening the file picker. After **Save**, the browser may refuse to open the picker without a new click. Try this in Chrome and Firefox; if it is refused, tell the user to choose the command again. **Done in code and tested with a stand-in for the save dialog. Still to do: try it by hand in Chrome and Firefox.**
  - [x] 8.10 Show the browser's own warning when the tab is closed with unsaved changes, and only then (PRD 76).
  - [x] 8.11 UI tests: save a build file and a filter and load them again; every action in PRD 75 with each of the three answers, as one test with a table of cases (PRD 8, metric 6); closing the tab.

- [x] 9.0 Change existing behavior on purpose, and update the tests that check the old behavior (PRD 5, 48, 6)
  - [x] 9.1 Before any change, run all tests, including the rich UI tests, and record the result. Everything must pass.
  - [x] 9.2 For each change below, change the tests first and see them fail. Change only the checks that the PRD makes wrong, and keep a list of them for the pull request.
  - [x] 9.3 Show conditions and changes in plain words in the rule rectangles and on the Filter screen (PRD 48). This affects `GraphOracles`, `LB02_EveryRule_IsShownInFileOrder`, `LB02_RuleWithoutTransformations_SaysSo`, `LB02_LongCondition_WrapsInsideItsRectangle` and `CheckDialogAsync` in `FilteringStoriesTests`. Write the expected words in the tests, and do not call `ExpressionDescriber` from them: a check that uses the product's code cannot find its faults.
  - [x] 9.4 Clicking a rule rectangle selects the rule and opens the editor (PRD 5). The open dialog blocks the rest of the page, so the random walks must close it after a click (`ExploreGuide.ClickRuleAsync`). Check that `LB02_ClickingARule_DoesNotOpenDetails` still passes as it is.
  - [x] 9.5 Change the text for a build file without rules to "This build file has no rules. Choose Add rule." This affects `LB02_BuildFileWithoutRules_SaysSo`.
  - [x] 9.6 Update `src/StateMaker.UITests/docs/view-build-ui-stories.md`, including the tables that say that clicking a rule "Has no effect". The walks read its flowcharts.
  - [x] 9.7 Run all tests again, including the rich UI tests, and compare with 9.1.

  **Results before (9.1):** unit 2,016 passed; UI 367 passed and 78 skipped; rich UI 135 passed. These are the runs at the end of 8.0, on the same code. **After (9.7):** unit 2,016 passed; UI 369 passed and 78 skipped; rich UI 135 passed. The two more are the new checks below.

  **Existing checks that changed (9.2), for the pull request:**

  | Check | Change | Reason |
  |---|---|---|
  | Oracle S-17 (`GraphOracles.RulesAsInFile`), and `CheckRulesAsync`, used by `LB02_EveryRule_IsShownInFileOrder`, `LB02_RulesOfTheSameName_AreAllShown` and `LB02_LongCondition_WrapsInsideItsRectangle` | Expect the words in `Helpers/PlainWords.cs`, written by hand, and not the text of the file | PRD 48 |
  | Oracle A-05 (`GraphOracles.DrawnAsServerSays`), and the page that `OracleTests` draws | Compare with the plain words that the server sends | PRD 48 |
  | `LB02_RuleWithoutTransformations_SaysSo` | `When: Always`, was `When: true` | PRD 48 |
  | `BuildFilterAndSave_WorkTogether` | `When: ui equals alerts` and `set ui to blueai` | PRD 48 |
  | `CheckDialogAsync` in the VM03 tests, `FilterEditingTests`, `SavingTests` | Conditions in plain words. `step % 2 == 0` is advanced text and stays | PRD 48 |
  | `LB02_BuildFileWithoutRules_SaysSo` | The new message | PRD 6 |
  | `ExploreGuide.ClickRuleAsync`, `ViewerPage.HasOpenDialogAsync` | The walks close the rule editor after a click, and every open dialog is recognized | PRD 5 |
  | Flowchart C2, in the stories document and in `Flowcharts.cs` | A clicked rule opens in the editor | PRD 5 |

  New checks: `PlainWordsOfTheBuildPool_AgreeWithTheViewer` and `ClickedRule_IsSelectedAndOpensInTheEditor`. `LB02_ClickingARule_DoesNotOpenDetails` is unchanged.

- [ ] 10.0 Verify against the console and the success metrics, and update the documentation (PRD 7.4, 8)
  - [x] 10.1 Add `ViewerEditingConsistencyTests`: edit sample build files, build them in the viewer, and compare with `statemaker.console build` of the saved file, with the same limits (metric 3). Do the same for edited filters and `statemaker.console filter`.
    - Ten kinds of edits on every sample build file, one by one and all together. Six kinds of edits on every sample filter, with five models; `ViewerConsistencyTests` already compares every model with every filter.
  - [x] 10.2 Check metrics 2, 4 and 5 against the tests from tasks 1.0 and 2.0, and add what is missing.
    - Metric 2: `ToJson_OfEverySampleBuildFile_HasTheSameContent` and `ToJson_OfEverySampleFilter_HasTheSameContent`. Added: the same for build files through the session, as the viewer does it.
    - Metric 4: `Conditions_ThatUseOnlyComparisonsAndOrNot_OpenAsRows`, for build files and filters. Nothing was missing.
    - Metric 5: the unit tests only checked single expressions and documents. Added: `TextValue_IsTheSameInMachineFilterAndSavedFiles`, with 24 texts in the initial state, a condition, a change, a filter condition and an attribute, in the machine, in the saved files and in the console.
  - [x] 10.3 Check coverage of the new code, and add tests for branches that are not covered.
    - Server: every line of `Editing/` is covered. What is left are fallbacks for input that is refused earlier, and the answer to a `BuildFileLoadException` during an edit, which no edit is known to cause.
    - Page: measured once with the coverage tool of Chromium, on the UI tests without the rich suite. Every editor had at least 96% of its lines covered. Added 10 tests, mostly for refused deletes, advanced text and failed saves in the whole viewer.
  - [ ] 10.4 Try the whole feature by hand in Chrome and Firefox: metric 1 from beginning to end, and once with only the keyboard. Ask someone who does not know the file format to try metric 1.
    - Still to do by people: Firefox, the real save dialog and file picker (also 8.9), and the person who does not know the file format.
    - Done by a script, which does not replace the trial: metric 1 with only the keyboard, in Chromium and in the installed Chrome, and the build and filter editing tests in the installed Chrome.
  - [x] 10.5 Edit `samples/large-build.json`, and check that the editors stay quick.
    - Every action took at most 0.5 s. This file has only 2 rules, so a file with 200 rules was tried too: at most 1 s. The times are in `viewer-architecture.md`, under Performance.
  - [x] 10.6 Update `docs/statemaker-viewer-usage.md`: editing, new variables, saving, the setting, and new entries under Troubleshooting. Write for people who do not know JSON.
  - [x] 10.7 Update `docs/architecture/viewer-architecture.md` (components, endpoints, documents, unsaved changes) and `docs/test/ui-test-design.md` (component tests). Update the descriptions in `README.md` and `docs/README.md` if needed.
  - [x] 10.8 Mark the "Editing" non-goals in the two earlier PRDs as replaced.
  - [ ] 10.9 Build in Release with `--warnaserror`, and run all tests a last time, including the rich UI tests. (11.3 stays open, so a run of the unit tests can still fail because of its time check. After 11.1, 11.2, 11.4 and 11.6, a full run of the rich tests had 27 failures of 135: 25 because of a mistake in the new test data, which is corrected, and 2 timeouts of 30 seconds on a click, whose cause is not known. All 27 passed when run again. The whole rich suite has not run again since.)

- [ ] 11.0 Bugs found along the way. Add each bug here when it is found. Finish this task before the last full test run (10.9).
  - [x] 11.1 After loading `src/StateMaker.Tests/sampledata/machine_cart_3options_select_buy_2loopback.json` with **Load Model**, the graph is not centered: it goes far off the right side of the screen. Expected: a graph of this size is fitted and centered (usage guide, "Large State Machines").
    - [x] 11.1.1 Reproduce it, and find the cause. Note the browser, the window size, and whether another graph or the Rules view was shown before. Start with `renderGraph` and `fitToScreen` in `viewer.js`.
      - It happens every time, in Chromium, at 1280×720 and 1920×950, whatever was shown before. The machine has 210 states and is so wide that it fits only at a zoom of about 0.13. Below 0.25, requirement 26a of `prd-viewmachine-ui.md` applies: the graph opens at 0.25 with the starting state in the middle. Here that state is at the far left, so the left half of the screen was empty.
    - [x] 11.1.2 Write a UI test that loads this file and checks that every state is inside the graph area and that the graph is centered. See it fail for the expected reason. Find out why the existing checks of the automatic fit did not report this.
      - `DrawingTests.WideGraph_OpensWithoutEmptySpaceBesideIt`. It does not check that every state is inside, because of the limit in 26a. Oracle A-20 asks only that the starting state is on the screen, and the exact tests use a chain, which is narrow.
    - [x] 11.1.3 Fix it, and check that large graphs still open at the starting state.
      - The graph is now centered from top to bottom, and starts at the left edge. The right part is still off the screen, because the zoom stays at 0.25; **Fit** shows all of it. Requirement 26a is changed to match. To fit this whole machine automatically, the limit itself would have to be lower. Decided: the limit stays.
  - [x] 11.2 After clicking states, the borders of the other states become blurry. Seen once, with the machine built from `src/StateMaker.Tests/sampledata/build_5actions_5deep.json` and the filter `filter_state_id_s4.json` from the same folder. Expected: every border stays sharp. In the picture, S0 was just clicked and is sharp; S1 to S5 are blurry, including the filter match S4. Lines and text look sharp.

    ![S0 is selected and sharp. The borders of S1 to S5 are blurry.](images/bug-11.2-blurry-state-borders.png)

    - [x] 11.2.1 Find steps that reproduce it. The exact clicks are not known: at one point the root state (S0) was clicked. Try several orders of clicks, closing the details panel, zooming, and different zoom levels and display scaling. Note the steps here.
      - Open the viewer in a low window (700×260) with `machine_5actions_5deep.json` loaded, so that the states are first drawn small. Make the window large, click S3, and then click **Fit** and S0 before the page has drawn again. In about half of the tries, all states but S0 stay blurry. By hand, this needs a busy computer, so these are probably not the user's exact steps, but the result looks the same.
    - [x] 11.2.2 Find the cause. An idea that has not been checked: Cytoscape draws unchanged states from saved pictures, and may use one that was made for a smaller zoom, while S0 is drawn again because its style changed.
      - The idea is right, and the reason that it stays blurry is a fault in Cytoscape 3.35.1. It makes the sharp pictures, but then does not draw again. See "Sharp states" in `docs/architecture/viewer-architecture.md`.
    - [x] 11.2.3 Write a UI test that fails because of it, if the steps can be repeated reliably. The existing checks read places and styles, which are correct here, so the test probably has to look at a picture of the page.
      - `DrawingTests.StatesAfterFitAndAClick_AreSharp` repeats the steps 8 times, because one try fails only about half of the time.
    - [x] 11.2.4 Fix it, and check that panning and zooming `samples/large-build.json` stay smooth.
      - The page draws once more when drawing has come to rest (`drawAgainAtRest`). Panning and zooming take 17 ms for a picture, as before.
  - [ ] 11.3 Tests in `TestBatteryTests` fail now and then, also without the changes of this feature. This can make a CI run fail at random.
    - Seen several times: `RunAll_AllGeneratedDefinitions_PassOracleChecks`, with "Performance: 119.27ms/state exceeds threshold of 100ms/state" for a definition that builds very few states. It also failed on a clean checkout of commit `00c17dc`.
    - Seen once: `ReverseGenerator_Cycle_SplitRules_ProduceSameShape(length: 2)`. The reason was not recorded. It uses the same time checks, so timing is likely but not proven.
    - [x] 11.3.1 Find the cause. Run the whole unit test project repeatedly with `--logger "console;verbosity=normal"`, so that the reason is in the output. An idea that has not been checked: `TestBatteryExecutor.Run` also measures the time that `Task.Run` waits for a free thread while other tests run, and with few states that wait alone can exceed the limit.
      - Measured with a copy of the project that also recorded the waiting times, in 8 runs of the whole unit test project. 5 runs failed. Of 43,752 builds, 8 were over the limit, all with a single state, and none because of the build: the slowest took 75 ms, and five of the 8 took less than 0.3 ms.
      - The idea is right, but it is only one of two causes. The build waited up to 136 ms for a free thread, or the test was woken up to 207 ms after the build was done. `TestBatteryExecutor.Run` counts both as build time.
    - [ ] 11.3.2 Propose a fix, and agree on it before changing the check. Do not just raise the limit or remove the check. Possible fixes: measure only the build itself, or do not run these tests at the same time as others.
      - Proposed: measure only the build, and if it is over the limit, build up to two more times and fail only if every try is too slow. Left open for now by decision of the user; the check is not changed.
    - [ ] 11.3.3 Fix it, show that the check still fails for a build that is really too slow, and run the whole unit test project at least 20 times without a failure.
  - [x] 11.4 The labels of transitions overlap and cannot be read. Seen with a small machine of 4 states (S0 to S3) whose rules include "Make Var1 True", "Make Var1 false", "Add food" and "remove food". Expected: every label can be read.

    ![Between S0 and the states below it, "Add food" covers another label. Above S3, "remove food" covers another one.](images/bug-11.4-overlapping-labels.png)

    In the picture, "Add food" covers a label that seems to be "Make Var1 false" below S0, and "remove food" covers one that seems to be "Make Var1 True" above S3. In both places, two lines between different pairs of states cross or run close together, and their labels are in the same spot.

    The user made the rules in the editor (see the second picture). `images/bug-11.4-build.json` has the same rules, written from that picture, because **Save Build File** does not exist yet. Both variables start as `false`, which is worked out from the first picture.

    ![The four rules. Make Var1 True and Make Var1 false have the same condition and the same change.](images/bug-11.4-rules.png)

    - [x] 11.4.1 Reproduce it in the viewer with `images/bug-11.4-build.json`.
    - [x] 11.4.2 Find the cause. An idea that has not been checked: when two states have more than one transition between them, `viewer.js` does not use the route of the dagre layout but bends the lines by a fixed amount (`control-point-step-size`), so dagre's spacing does not keep these lines and labels apart from the others.
      - That is part of it, but single transitions have the problem too: `machine_2branch_merge_10deep.json` had 16 overlaps. Each label is at the middle of its line, and nothing keeps the middles of two lines apart.
    - [x] 11.4.3 Write a UI test that loads this machine and checks that no two labels overlap. See it fail for the expected reason. `getDrawnGraph()` gives the text of labels but not their place, so it needs to return that too.
    - [x] 11.4.4 Fix it, and check the sample machines, self-transitions, and saved JPG files, which use the same drawing.
      - A label that is in the way moves along its own line (`placeLabels`). No labels overlap in any sample machine, except in `machine_cart_3options_select_buy_2loopback.json` (210 states): 6 overlaps, and 177 before. A fifth self-transition was drawn exactly over the first one, and is now a larger loop.
  - [x] 11.5 A change to a variable of the initial state is lost when the user chooses **Close**. The user saw no way to change a variable, except to delete it and add it again. Expected: the change persists.

    Steps: choose **New Build** and **Add rule**. Add a condition with **New variable…**: "Var1", True/False, `false`. Complete the rule and choose **OK**. At "Initial state", choose **Edit…**, then **Change** for Var1, set the value to `true`, and choose **Close**. Var1 is still `false`.

    Cause, confirmed by running these steps: the form is saved only by its own button, **Change variable**. **Close** closes the dialog without looking at an open form (`editor-dialog.js`, `initial-state-editor.js`), and gives no warning. **Add variable…** has the same problem, and so does opening the form of another variable.

    - [x] 11.5.1 Reproduce it with the steps above, in an end-to-end test that fails for the expected reason. **Change variable** itself does save the change in the real page; keep that in the test.
    - [x] 11.5.2 Component tests and code: **Close** first saves an open form that was edited, both for changing and for adding a variable. If the server refuses it or gives a warning, the dialog stays open and shows it. A form without edits just closes. Opening the form of another variable must not lose edits either.
    - [x] 11.5.3 Keep what Escape does now: in an open form it discards only that form, like its **Cancel**, and the dialog stays open. A second Escape closes the dialog. Add a component test for it.
    - [x] 11.5.4 Check the same mistake in the rule editor: **OK** while a **New variable…** form is still open drops that variable without a message.
  - [x] 11.6 On the Filter screen, an attribute with a list or an object as its value is shown differently after its rule was edited. Loaded: `list="[1,2]"`, with quotes, because the filter loader of the library turns it into text. After **OK** in the rule editor: `list=[1,2]`. After **Apply**: with quotes again. Expected: always the same. The saved file is correct. Found while writing tests for 10.3.
    - [x] 11.6.1 Decide which of the two to show. The states of the machine have the text, so the quotes are what the user gets. Decided: with quotes.
    - [x] 11.6.2 Write a UI test that fails because of it, and fix `formatAttribute` in `viewer.js`.
      - `FilterEditingTests.AttributeWithAList_IsAlwaysShownTheSame`. The list leaves out line breaks and spaces between the parts of the value; see 11.7.
  - [x] 11.7 After any edit of a filter, a list or an object in an attribute gets line breaks in the states of the machine. Loaded from a file with `"list": [1,2]`, the states get the text `[1,2]`. After an edit and **Apply**, they get `[`, `1,`, `2` and `]` on separate lines, also if the edit was in another rule. Expected: the text does not change. Found while fixing 11.6.

    Cause, from reading the code: `EditableJson.Write` writes the whole filter with indents, and the filter loader of the library uses the text of a list exactly as it is in the file. The console does the same with the saved file, so the viewer and the console agree.

    - [x] 11.7.1 Decide whether to fix it. Keeping lists and objects on one line in the written filter would be enough, unless the original file had spaces or line breaks in them. Decided: fix it.
      - Lists and objects keep the exact text that they have in the file, instead of always being on one line. One line would have changed values that are spread over several lines in the file, as in `filter_attribute_types.json`.
      - Build files had the same mistake: a list in the initial state is also used as its text, and a condition can compare it. This is fixed as well.
      - What is left: if a file has the same list twice with different spaces, both get the spaces of the first one after an edit.
    - [x] 11.7.2 Write a test that fails because of it, and fix it.
      - `FilterDocumentTests.WithRules_ListOrObject_KeepsItsText` and `BuildDocumentTests.Edit_ListOrObjectInInitialState_KeepsItsText`.
