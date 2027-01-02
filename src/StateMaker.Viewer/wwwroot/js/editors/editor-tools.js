// What the components of the build and filter editors share.
//
// Every component is a function of StateMakerEditors. It gets one object with its data and
// callbacks, and returns an object with at least:
//   element             the element to put on the page
//   read()              the current value, in the form that the server uses
//   showErrors(errors)  shows errors of the server next to their inputs, and removes old ones.
//                       Each is { message, input, unknownVariable }, and "input" is the path
//                       within this component, or null for the component itself
//   focus()             moves the focus to the first input
// The callback onChange() is called after each change by the user.
//
// A component never calls the server and never reads or writes an expression. It gets functions
// for that, which return a promise. A refusal is a result with "errors", and any other failure
// rejects the promise.
//
// Components can appear more than once, so they have no fixed IDs. Text goes into the page with
// textContent and value, never as HTML.
(() => {
  'use strict';

  const editors = window.StateMakerEditors = window.StateMakerEditors || {};
  let lastId = 0;

  function create(tag, properties, ...children) {
    const element = Object.assign(document.createElement(tag), properties);
    element.append(...children);
    return element;
  }

  function button(text, onClick) {
    const element = create('button', { type: 'button', textContent: text });
    element.addEventListener('click', onClick);
    return element;
  }

  // IDs made here are unique, and only connect elements for screen readers.
  function giveId(element) {
    element.id = element.id || `editor-part-${++lastId}`;
    return element.id;
  }

  // Names the input by the text only. The label also contains the input, with all its options.
  function nameInput(label, input) {
    input.setAttribute('aria-labelledby', giveId(label));
  }

  function field(text, input) {
    const label = create('span', { className: 'editor-label', textContent: text });
    nameInput(label, input);
    return create('label', { className: 'editor-field' }, label, input);
  }

  function checkbox(text, onChange) {
    const input = create('input', { type: 'checkbox' });
    const label = create('span', { textContent: text });
    nameInput(label, input);
    input.addEventListener('change', onChange);
    return { input, element: create('label', { className: 'editor-checkbox' }, input, label) };
  }

  function option(value, text) {
    return create('option', { value, textContent: text });
  }

  // The errors that belong to a part, with their paths within that part.
  function errorsAt(errors, path) {
    return errors
      .filter(({ input }) => input === path || input?.startsWith(`${path}.`) || input?.startsWith(`${path}[`))
      .map((error) => ({ ...error, input: error.input.slice(path.length).replace(/^\./, '') || null }));
  }

  function errorsOutside(errors, paths) {
    return errors.filter((error) => !paths.some((path) => errorsAt([error], path).length));
  }

  // The errors of one input. getInput returns the input, or null if there is none now.
  // getCorrections returns the buttons for an error, as { text, run }.
  function errorList({ getInput = () => null, getCorrections = () => [] } = {}) {
    const messages = create('div', { className: 'editor-error', hidden: true });
    messages.setAttribute('role', 'alert');
    const corrections = create('div', { className: 'editor-corrections', hidden: true });
    const element = create('div', { className: 'editor-errors' }, messages, corrections);
    let shown = [];

    function show(errors) {
      shown = errors;
      messages.replaceChildren(...errors.map((error) => create('div', { textContent: error.message })));
      messages.hidden = errors.length === 0;
      const buttons = errors.flatMap(getCorrections).map(({ text, run }) => button(text, run));
      corrections.replaceChildren(...buttons);
      corrections.hidden = buttons.length === 0;
      update();
    }

    // Connects the messages to the input, also after the input was replaced.
    function update() {
      const input = getInput();
      if (!input) return;
      if (shown.length) {
        input.setAttribute('aria-invalid', 'true');
        input.setAttribute('aria-describedby', giveId(messages));
      } else {
        input.removeAttribute('aria-invalid');
        input.removeAttribute('aria-describedby');
      }
    }

    return {
      element,
      show,
      update,
      clear: () => show([]),
      // After the variable was added or written as text.
      removeUnknown: (name) => show(shown.filter((error) => error.unknownVariable !== name)),
      hasErrors: () => shown.length > 0,
    };
  }

  function replaceOrPush(list, variable) {
    const index = list.findIndex(({ name }) => name === variable.name);
    list.splice(index < 0 ? list.length : index, 1, variable);
  }

  // The variables that all lists of one editor offer. Each has a name, and optionally label,
  // kind, isInMachine and isInEveryState. New ones are only added to the file with the rule.
  function variableStore(variables) {
    const known = [...variables];
    const added = [];
    const listeners = [];
    const forms = [];
    return {
      list: () => known,
      find: (name) => known.find((variable) => variable.name === name),
      added: () => added,
      onAdd: (listener) => listeners.push(listener),
      addForm: (form) => forms.push(form),
      // Adds the variables of the forms that are still open, as the user expects from OK. False
      // if one was refused. A form that was deleted with its row, or has no input, does not count.
      async finishForms() {
        for (const form of forms) {
          if (form.element.checkVisibility() && form.hasEdits() && !await form.submit()) return false;
        }
        return true;
      },
      // A variable that was added before is replaced, for example to give it a starting value.
      add(variable) {
        replaceOrPush(added, variable);
        replaceOrPush(known, { name: variable.name, kind: variable.value?.kind ?? null });
        listeners.forEach((listener) => listener(variable.name));
      },
    };
  }

  // Asks the server, and drops an answer if ask or cancel was called after the question.
  function latestQuestion() {
    let current = 0;
    let timer;

    function cancel() {
      current++;
      clearTimeout(timer);
    }

    function ask(question, onAnswer, delay = 0) {
      cancel();
      const mine = current;
      const run = async () => {
        let answer;
        try {
          answer = await question();
        } catch (error) {
          answer = { failure: error.message, errors: [{ message: error.message, input: null }] };
        }
        if (mine === current) onAnswer(answer);
      };
      if (delay) timer = setTimeout(run, delay);
      else run();
    }

    return { ask, cancel };
  }

  editors.tools = {
    create, button, giveId, field, checkbox, option, errorsAt, errorsOutside, errorList, variableStore, latestQuestion,
  };
})();
