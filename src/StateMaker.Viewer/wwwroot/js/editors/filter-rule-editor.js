// The editor of a filter rule, with its dialog.
(() => {
  'use strict';

  const editors = window.StateMakerEditors = window.StateMakerEditors || {};

  // Options: rule, or null for a new one, variables, onChange, and writeExpression and
  // readExpression of the condition editor. Variables are introduced in the build file, so the
  // lists have no "New variable…". Reads in the form of "rule".
  editors.filterRuleEditor = function filterRuleEditor({ rule, variables, writeExpression, readExpression, onChange = () => {} }) {
    const { create, errorsAt, errorsOutside, errorList, variableStore } = editors.tools;
    const otherErrors = errorList();
    const condition = editors.conditionEditor({
      condition: rule?.condition ?? { group: { match: 'All', isNegated: false, items: [] }, advancedText: null },
      store: variableStore(variables),
      writeExpression,
      readExpression,
      onChange: changed,
    });
    const attributes = editors.attributeList({ attributes: rule?.attributes ?? [], onChange: changed });

    function changed() {
      otherErrors.clear();
      onChange();
    }

    return {
      element: create('div', {},
        create('h3', { textContent: 'A state matches when' }), condition.element,
        create('h3', { textContent: 'Attributes for matching states' }), attributes.element, otherErrors.element),
      read: () => ({
        originalPosition: rule?.originalPosition ?? null,
        condition: condition.read(),
        attributes: attributes.read(),
      }),
      showErrors(errors) {
        condition.showErrors(errorsAt(errors, 'condition'));
        attributes.showErrors(errorsAt(errors, 'attributes'));
        otherErrors.show(errorsOutside(errors, ['condition', 'attributes']));
      },
      focus: condition.focus,
    };
  };

  // Options: those of filterRuleEditor, title and onClosed of openDialog, checkRule(rule), and
  // saveRule(rule, isEdited), where isEdited is false if the user changed nothing.
  editors.openFilterRuleEditor = function openFilterRuleEditor({ title, checkRule, saveRule, onClosed, ...options }) {
    let editor;
    let start;
    return editors.openDialog({
      title,
      createContent(onChange) {
        editor = editors.filterRuleEditor({ ...options, onChange });
        start = JSON.stringify(editor.read());
        return editor;
      },
      check: () => checkRule(editor.read()),
      save: () => saveRule(editor.read(), !options.rule || JSON.stringify(editor.read()) !== start),
      onClosed,
    });
  };
})();
