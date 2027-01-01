// The changes that a build rule makes.
(() => {
  'use strict';

  const editors = window.StateMakerEditors = window.StateMakerEditors || {};
  const actionNames = {
    Set: 'set to a value',
    Copy: 'copy a variable',
    Calculate: 'calculate',
    Advanced: 'advanced text',
  };
  const operationNames = {
    Plus: 'plus',
    Minus: 'minus',
    Times: 'times',
    DividedBy: 'divided by',
    Remainder: 'remainder of division by',
  };

  function choiceList(names, selected) {
    const { create, option } = editors.tools;
    const select = create('select', {}, ...Object.entries(names).map(([value, text]) => option(value, text)));
    select.value = selected;
    return select;
  }

  // The inputs of every action exist all the time, so that switching the action loses nothing.
  function changeItem(change, context) {
    const { create, button, field, errorsAt, errorsOutside, errorList } = editors.tools;
    const { store, newVariable, writeAsText } = context;
    const otherErrors = errorList();
    const changed = () => {
      otherErrors.clear();
      context.onChange();
    };

    const variable = editors.variableList({
      label: 'Variable',
      store,
      // This change can be what introduces the variable, so it needs no starting value.
      newVariable: newVariable && { ...newVariable, allowNoStartingValue: true },
      selected: change.variable,
      isOffered: (name) => !context.isChanged(name),
      onChange() {
        value.setKind(store.find(variable.read())?.kind);
        changed();
      },
    });
    const action = choiceList(actionNames, change.action ?? 'Set');
    const value = editors.valueEditor({ value: change.value, onChange: changed });
    const source = editors.variableList({ label: 'From', store, newVariable, selected: change.source, onChange: changed });
    const operation = choiceList(operationNames, change.operation ?? 'Plus');
    const operationErrors = errorList({ getInput: () => operation });
    const operand = editors.valueEditor({
      value: change.operand?.value,
      variable: change.operand?.variable,
      kinds: ['Number'], // Plus would join texts only if they do not look like numbers.
      store,
      newVariable,
      onChange: changed,
    });
    const text = editors.advancedText({ text: change.advancedText, store, newVariable, writeAsText, onChange: changed });

    const parts = {
      Set: [value.element],
      Copy: [source.element],
      Calculate: [source.element, create('div', {}, field('Operation', operation), operationErrors.element), operand.element],
      Advanced: [text.element],
    };
    const partArea = create('div', { className: 'change-parts' });
    const showParts = () => partArea.replaceChildren(...parts[action.value]);

    action.addEventListener('change', () => {
      // Most calculations start with the variable itself, as in "step plus 1".
      if (action.value === 'Calculate' && !source.read()) source.select(variable.read());
      showParts();
      changed();
    });
    operation.addEventListener('change', () => {
      operationErrors.clear();
      changed();
    });

    function readParts() {
      switch (action.value) {
        case 'Set':
          return { value: value.read().value };
        case 'Copy':
          return { source: source.read() };
        case 'Calculate': {
          const { value: number, variable: other } = operand.read();
          return { source: source.read(), operation: operation.value, operand: { value: number, variable: other } };
        }
        default:
          return { advancedText: text.read() };
      }
    }

    const remove = button('Delete', () => context.onDelete(item));
    const item = {
      element: create('div', { className: 'change-item' },
        variable.element, field('Action', action), partArea, remove, otherErrors.element),
      setNumber(number) {
        item.element.setAttribute('aria-label', `Change ${number}`);
        remove.setAttribute('aria-label', `Delete change ${number}`);
      },
      variable,
      read: () => ({ variable: variable.read(), action: action.value, ...readParts() }),
      showErrors(errors) {
        const inputs = { variable, value, source, operation: { showErrors: operationErrors.show }, operand, advancedText: text };
        Object.entries(inputs).forEach(([path, input]) => input.showErrors(errorsAt(errors, path)));
        otherErrors.show(errorsOutside(errors, Object.keys(inputs)));
      },
      focus: variable.focus,
    };
    item.element.setAttribute('role', 'group');
    showParts();
    return item;
  }

  // Options:
  //   changes             the changes as the server sends them
  //   store, newVariable  see variableList
  //   writeAsText         see conditionEditor
  //   onChange
  // Reads in the form of "changes", each with only the parts that its action uses.
  editors.changeList = function changeList(options) {
    const { create, button, errorsAt, errorsOutside, errorList } = editors.tools;
    const { onChange = () => {} } = options;
    const otherErrors = errorList();
    const list = create('div', { className: 'change-items' });
    const none = create('p', { className: 'editor-hint', textContent: 'This rule changes nothing.' });
    const add = button('Add change', () => {
      const item = changeItem({}, context);
      items.push(item);
      list.append(item.element);
      changed();
      item.focus();
    });
    const context = {
      ...options,
      onChange: changed,
      onDelete(item) {
        const index = items.indexOf(item);
        items.splice(index, 1);
        item.element.remove();
        changed();
        (items[index] ?? items[index - 1] ?? add).focus();
      },
      isChanged: (name) => items.some((item) => item.variable.read() === name),
    };
    const items = [];

    function changed() {
      otherErrors.clear();
      update();
      onChange();
    }

    // A rule cannot change a variable twice, so each list depends on all the others.
    function update() {
      none.hidden = items.length > 0;
      items.forEach((item, index) => {
        item.setNumber(index + 1);
        item.variable.refresh();
      });
    }

    items.push(...options.changes.map((change) => changeItem(change, context)));
    list.append(...items.map((item) => item.element));
    update();
    return {
      element: create('div', {},
        create('p', { className: 'editor-hint', textContent: 'All changes use the values from before the rule runs.' }),
        none, list, otherErrors.element, create('div', { className: 'editor-buttons' }, add)),
      read: () => items.map((item) => item.read()),
      showErrors(errors) {
        const paths = items.map((_, index) => `[${index}]`);
        items.forEach((item, index) => item.showErrors(errorsAt(errors, paths[index])));
        otherErrors.show(errorsOutside(errors, paths));
      },
      focus: () => (items[0] ?? add).focus(),
    };
  };
})();
