// The editor of a build rule, with its dialog.
(() => {
  'use strict';

  const editors = window.StateMakerEditors = window.StateMakerEditors || {};

  // Options: rule, or null for a new one, knownVariables, checkVariable, onChange, and
  // writeExpression, readExpression and writeAsText of the condition editor.
  // Reads as { rule, newVariables }. The new variables exist only here until it is saved.
  editors.ruleEditor = function ruleEditor(options) {
    const { create, field, errorsAt, errorsOutside, errorList, variableStore } = editors.tools;
    const { writeExpression, readExpression, writeAsText, onChange = () => {} } = options;
    const rule = options.rule ?? {};
    const store = variableStore(options.knownVariables);
    const newVariable = { check: options.checkVariable };
    const shared = { store, newVariable, writeAsText, onChange: changed };

    const name = create('input', { type: 'text', value: rule.name ?? '', autocomplete: 'off' });
    const nameErrors = errorList({ getInput: () => name });
    const condition = editors.conditionEditor({
      ...shared,
      condition: rule.condition ?? { group: { match: 'All', isNegated: false, items: [] }, advancedText: null },
      writeExpression,
      readExpression,
    });
    const changes = editors.changeList({ ...shared, changes: rule.changes ?? [] });
    const otherErrors = errorList();
    name.addEventListener('input', () => {
      nameErrors.clear();
      changed();
    });

    function changed() {
      otherErrors.clear();
      onChange();
    }

    return {
      element: create('div', {}, field('Name', name), nameErrors.element,
        create('h3', { textContent: 'When' }), condition.element,
        create('h3', { textContent: 'Then' }), changes.element, otherErrors.element),
      read: () => ({
        rule: { name: name.value, condition: condition.read(), changes: changes.read() },
        newVariables: store.added(),
      }),
      finish: store.finishForms,
      showErrors(errors) {
        nameErrors.show(errorsAt(errors, 'name'));
        condition.showErrors(errorsAt(errors, 'condition'));
        changes.showErrors(errorsAt(errors, 'changes'));
        otherErrors.show(errorsOutside(errors, ['name', 'condition', 'changes']));
      },
      focus: () => name.focus(),
    };
  };

  // Options: those of ruleEditor, title, warnings and onClosed of openDialog, and
  // checkRule and saveRule, which get what the editor reads.
  editors.openRuleEditor = function openRuleEditor({ title, warnings, checkRule, saveRule, onClosed, ...options }) {
    let editor;
    return editors.openDialog({
      title,
      warnings,
      createContent: (onChange) => (editor = editors.ruleEditor({ ...options, onChange })),
      check: () => checkRule(editor.read()),
      save: () => saveRule(editor.read()),
      onClosed,
    });
  };
})();
