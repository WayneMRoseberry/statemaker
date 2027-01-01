// The variables of the initial state. Unlike in the rule editor, every edit is saved at once.
(() => {
  'use strict';

  const editors = window.StateMakerEditors = window.StateMakerEditors || {};

  // Text in quotes, so that empty text and spaces at the ends can be seen.
  function describeValue({ value, otherJson }) {
    if (!value) return otherJson;
    return value.kind === 'Text' ? JSON.stringify(value.content) : value.content;
  }

  // Options:
  //   variables                 a list of { name, value, otherJson }
  //   checkVariable(variable)   returns { errors } or { warnings }
  //   addVariable(variable), changeVariable({ name, newName, value }) and deleteVariable(name)
  //     return { errors } or { variables }, the new list. A value of null keeps the value
  // Reads as the list.
  editors.initialStateEditor = function initialStateEditor(options) {
    const { create, button, errorList } = editors.tools;
    let variables = options.variables;
    let rows = [];
    let form = null;
    let isBusy = false;

    const list = create('ul', { className: 'variable-items' });
    const none = create('p', { className: 'detail-empty', textContent: 'The initial state has no variables.' });
    const errors = errorList();
    const addArea = create('div');
    const add = button('Add variable\u2026', () => openForm(addArea, {
      check: options.checkVariable,
      onDone: (variable) => run(() => options.addVariable(variable), form.showErrors, () => add.focus()),
      onCancel: () => add.focus(),
    }));

    function createRow(variable) {
      const { name } = variable;
      const rowErrors = errorList();
      const formArea = create('div');
      const change = button('Change', () => openForm(formArea, {
        title: 'Change variable',
        verb: 'Change',
        ...variable,
        check: (edited) => checkName(name, edited.name),
        onDone: (edited) => save(variable, edited),
        onCancel: () => change.focus(),
      }));
      change.setAttribute('aria-label', `Change '${name}'`);
      const remove = button('Delete', () => {
        closeForm();
        const index = variables.indexOf(variable);
        run(() => options.deleteVariable(name), rowErrors.show,
          () => (rows[index] ?? rows[index - 1] ?? { change: add }).change.focus());
      });
      remove.setAttribute('aria-label', `Delete '${name}'`);
      const element = create('li', {},
        create('div', { className: 'variable-item' },
          create('span', { className: 'variable-text', textContent: `${name}: ${describeValue(variable)}` }), change, remove),
        rowErrors.element, formArea);
      return { name, element, change };
    }

    // The server would say that the variable itself has a similar name.
    function checkName(name, newName) {
      return newName.toLowerCase() === name.toLowerCase() ? { warnings: [] } : options.checkVariable({ name: newName });
    }

    function save(original, edited) {
      const { value: old } = original;
      const isSameValue = !edited.value || (old?.kind === edited.value.kind && old.content === edited.value.content);
      const focus = () => rows.find(({ name }) => name === edited.name)?.change.focus();
      if (isSameValue && edited.name === original.name) {
        closeForm();
        focus();
        return;
      }
      run(() => options.changeVariable({
        name: original.name,
        newName: edited.name,
        value: isSameValue ? null : edited.value,
      }), form.showErrors, focus);
    }

    // One edit at a time. The answer counts even if the form was closed in the meantime.
    async function run(edit, showErrors, focus) {
      if (isBusy) return;
      isBusy = true;
      let answer;
      try {
        answer = await edit();
      } catch (error) {
        answer = { errors: [{ message: error.message, input: null }] };
      }
      isBusy = false;
      if (answer.errors) {
        showErrors(answer.errors);
        return;
      }
      variables = answer.variables;
      closeForm();
      render();
      focus();
    }

    function openForm(area, formOptions) {
      closeForm();
      const opened = editors.newVariable({
        ...formOptions,
        // The answer to a check can come after another form was opened.
        onDone(variable) {
          if (form === opened) formOptions.onDone(variable);
        },
        onCancel() {
          closeForm();
          formOptions.onCancel();
        },
      });
      form = opened;
      area.append(form.element);
      form.focus();
    }

    function closeForm() {
      form?.element.remove();
      form = null;
    }

    function render() {
      errors.clear();
      rows = variables.map(createRow);
      list.replaceChildren(...rows.map((row) => row.element));
      none.hidden = rows.length > 0;
    }

    render();
    return {
      element: create('div', {}, none, list, errors.element, create('div', { className: 'editor-buttons' }, add), addArea),
      read: () => variables,
      showErrors: errors.show,
      focus: () => (rows[0]?.change ?? add).focus(),
    };
  };
})();
