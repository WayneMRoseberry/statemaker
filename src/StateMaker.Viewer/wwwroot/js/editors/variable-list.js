// A list to choose a variable from, which can end with "New variable…".
(() => {
  'use strict';

  const editors = window.StateMakerEditors = window.StateMakerEditors || {};

  function describe({ name, label, isInMachine, isInEveryState }) {
    const text = label ?? name;
    if (isInMachine === false) return `${text} (not in the machine yet)`;
    return isInEveryState === false ? `${text} (not in every state)` : text;
  }

  // Options:
  //   label
  //   store          see tools.variableStore
  //   selected       the name of the variable, or null
  //   newVariable    offers "New variable…", with { check, allowNoStartingValue } for its form
  //   isOffered(name)  leaves out variables, except the selected one. Call refresh() when it changes
  //   onWriteAsText  called with the name, where an unknown variable can become text instead
  //   onChange
  // Reads as the name, or null.
  editors.variableList = function variableList(options) {
    const { create, field, option, errorList } = editors.tools;
    const { store, newVariable, onWriteAsText, isOffered = () => true, onChange = () => {} } = options;
    const select = create('select');
    const newOption = option('', 'New variable…');
    const formArea = create('div', { className: 'editor-new-variable-area' });
    let selected = options.selected || null;
    let form = null;

    const errors = errorList({
      getInput: () => select,
      getCorrections({ unknownVariable: name }) {
        if (!name) return [];
        const corrections = [];
        if (newVariable) corrections.push({ text: `Add '${name}' as a new variable`, run: () => openForm(name) });
        if (onWriteAsText) corrections.push({ text: `Write '${name}' as text`, run: () => onWriteAsText(name) });
        return corrections;
      },
    });

    function render() {
      const choices = store.list()
        .filter(({ name }) => name === selected || isOffered(name))
        .map((variable) => option(variable.name, describe(variable)));
      if (!selected) choices.unshift(option('', 'Choose a variable…'));
      else if (!store.find(selected)) choices.push(option(selected, `${selected} (unknown)`));
      if (newVariable) choices.push(newOption);
      select.replaceChildren(...choices);
      showSelected();
    }

    // Not by value, because "New variable…" and "Choose a variable…" both have none.
    function showSelected() {
      select.selectedIndex = [...select.options].findIndex((choice) => choice.value === (selected ?? ''));
    }

    function choose(name) {
      selected = name;
      errors.clear();
      onChange();
    }

    function openForm(name) {
      closeForm();
      form = editors.newVariable({
        ...newVariable,
        name,
        store,
        onDone(variable) {
          closeForm();
          selected = variable.name;
          store.add(variable);
          select.focus();
          choose(variable.name);
        },
        onCancel() {
          closeForm();
          select.focus();
        },
      });
      formArea.append(form.element);
      form.focus();
    }

    function closeForm() {
      form = null;
      formArea.replaceChildren();
    }

    select.addEventListener('change', () => {
      if (select.selectedOptions[0] !== newOption) {
        closeForm();
        choose(select.value || null);
        return;
      }
      showSelected();
      if (form) form.focus();
      else openForm('');
    });

    store.onAdd((name) => {
      render();
      errors.removeUnknown(name);
    });

    render();
    return {
      element: create('div', { className: 'editor-variable' }, field(options.label, select), errors.element, formArea),
      read: () => selected,
      showErrors: errors.show,
      focus: () => select.focus(),
      refresh: render,
      select(name) {
        selected = name;
        render();
      },
    };
  };
})();
