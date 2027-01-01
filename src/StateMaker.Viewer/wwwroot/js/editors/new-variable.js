// The form for a new variable. It adds nothing itself: the editor keeps the variable until the
// user confirms the rule.
(() => {
  'use strict';

  const editors = window.StateMakerEditors = window.StateMakerEditors || {};
  const noStartingValueNote = 'States before this rule runs will not have this variable.'
    + ' A filter that uses it will not work on those states.';

  // Options:
  //   name, kind            what the form starts with
  //   allowNoStartingValue  only for the variable that a change sets
  //   store                 to refuse the name of a variable that was added before the rule was saved
  //   check(variable)       asks the server. Returns { errors } or { warnings }
  //   onDone(variable)      gets { name, value }. The value is null without a starting value
  //   onCancel()
  editors.newVariable = function newVariable(options) {
    const { create, button, field, checkbox, errorsAt, errorsOutside, errorList, latestQuestion } = editors.tools;
    const question = latestQuestion();
    let isWarned = false;

    const nameInput = create('input', { type: 'text', value: options.name ?? '', spellcheck: false, autocomplete: 'off' });
    const nameErrors = errorList({ getInput: () => nameInput });
    const otherErrors = errorList();
    const warning = create('div', { className: 'editor-warning', hidden: true });
    warning.setAttribute('role', 'status');
    const value = editors.valueEditor({ value: { kind: options.kind ?? 'Text', content: '' }, onChange: changed });
    const noValue = checkbox('No starting value', () => {
      value.element.hidden = noValue.input.checked;
      changed();
    });
    const add = button('Add variable', submit);
    const cancel = button('Cancel', close);

    const element = create('div', { className: 'editor-new-variable' },
      field('Name', nameInput), nameErrors.element, value.element);
    if (options.allowNoStartingValue) {
      element.append(noValue.element, create('div', { className: 'editor-hint', textContent: noStartingValueNote }));
    }
    element.append(warning, otherErrors.element, create('div', { className: 'editor-buttons' }, add, cancel));
    element.setAttribute('role', 'group');
    element.setAttribute('aria-label', 'New variable');

    nameInput.addEventListener('input', () => {
      nameErrors.clear();
      changed();
    });
    element.addEventListener('keydown', (event) => {
      const isSubmit = event.key === 'Enter' && event.target.matches('input') && !event.isComposing;
      if (!isSubmit && event.key !== 'Escape') return;
      // Otherwise the key would also close the dialog around the form.
      event.preventDefault();
      event.stopPropagation();
      if (isSubmit) submit();
      else close();
    });

    // An answer about the previous input no longer counts.
    function changed() {
      question.cancel();
      otherErrors.clear();
      showWarnings([]);
    }

    function showWarnings(warnings) {
      isWarned = warnings.length > 0;
      warning.textContent = warnings.map(({ message }) => message).join(' ');
      warning.hidden = !isWarned;
      add.textContent = isWarned ? 'Add anyway' : 'Add variable';
    }

    function read() {
      return { name: nameInput.value, value: noValue.input.checked ? null : value.read().value };
    }

    function showErrors(errors) {
      const nameProblems = errorsAt(errors, 'name');
      const valueProblems = errorsAt(errors, 'value');
      nameErrors.show(nameProblems);
      value.showErrors(valueProblems);
      otherErrors.show(errorsOutside(errors, ['name', 'value']));
      if (nameProblems.length) nameInput.focus();
      else if (valueProblems.length) value.focusInput();
    }

    function submit() {
      const variable = read();
      if (options.store?.added().some(({ name }) => name === variable.name)) {
        showErrors([{ message: `There is already a variable named '${variable.name}'. Choose another name.`, input: 'name' }]);
        return;
      }
      if (isWarned) {
        options.onDone(variable);
        return;
      }
      question.ask(() => options.check(variable), ({ errors = [], warnings = [] }) => {
        showErrors(errors);
        if (errors.length) return;
        if (warnings.length) showWarnings(warnings);
        else options.onDone(variable);
      });
    }

    function close() {
      question.cancel();
      options.onCancel?.();
    }

    return { element, read, showErrors, focus: () => nameInput.focus() };
  };
})();
