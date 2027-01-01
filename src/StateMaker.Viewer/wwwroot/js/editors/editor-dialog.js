// The dialog around an editor. It exists only while it is open.
(() => {
  'use strict';

  const editors = window.StateMakerEditors = window.StateMakerEditors || {};

  // Options:
  //   title
  //   createContent(onChange)  returns the component to show
  //   warnings                 messages to show from the start
  //   check()                  before saving. Returns { errors } or { warnings }. Optional
  //   save()                   returns { errors } to keep the dialog open. Without it, there is no OK
  //   okText, cancelText
  //   onClosed()               after the dialog has closed, in every way
  // The user has to choose OK again after a warning that was not shown before.
  editors.openDialog = function openDialog(options) {
    const { create, button, giveId, latestQuestion } = editors.tools;
    const { warnings = [], check = () => ({}), save, okText = 'OK', cancelText = 'Cancel', onClosed = () => {} } = options;
    const question = latestQuestion();
    const seenWarnings = new Set();
    let isChecking = false;
    let isSaving = false;
    let isClosed = false;

    const content = options.createContent(() => {
      // The answer would be about what was there before.
      if (isSaving) return;
      question.cancel();
      isChecking = false;
    });
    const title = create('h2', { textContent: options.title });
    const warning = create('div', { className: 'editor-warning', hidden: true });
    warning.setAttribute('role', 'status');
    const buttons = create('div', { className: 'dialog-buttons' },
      create('span', { className: 'spacer' }), button(cancelText, cancel));
    if (save) buttons.append(button(okText, confirm));
    const dialog = create('dialog', { className: 'dialog editor-dialog' }, title, content.element, warning, buttons);
    dialog.setAttribute('aria-labelledby', giveId(title));

    function showWarnings(messages) {
      messages.forEach((message) => seenWarnings.add(message));
      warning.replaceChildren(...messages.map((message) => create('div', { textContent: message })));
      warning.hidden = messages.length === 0;
    }

    function confirm() {
      if (isChecking || isSaving) return;
      isChecking = true;
      question.ask(check, ({ errors = [], warnings: found = [] }) => {
        isChecking = false;
        content.showErrors(errors);
        if (errors.length) return;
        const messages = found.map(({ message }) => message);
        const isNew = messages.some((message) => !seenWarnings.has(message));
        showWarnings(messages);
        if (isNew) warning.append(create('div', { textContent: `Choose ${okText} again to keep it.` }));
        else saveAndClose();
      });
    }

    async function saveAndClose() {
      isSaving = true;
      let errors;
      try {
        ({ errors = [] } = await save());
      } catch (error) {
        errors = [{ message: error.message, input: null }];
      }
      isSaving = false;
      if (errors.length) content.showErrors(errors);
      else close();
    }

    // What is being saved can no longer be cancelled.
    function cancel() {
      if (!isSaving) close();
    }

    function close() {
      if (isClosed) return;
      isClosed = true;
      question.cancel();
      dialog.close();
      dialog.remove();
      onClosed();
    }

    dialog.addEventListener('cancel', (event) => {
      event.preventDefault();
      cancel();
    });
    // The browser can also close it by itself, for example when Escape is pressed repeatedly.
    dialog.addEventListener('close', close);
    document.body.append(dialog);
    showWarnings(warnings);
    dialog.showModal();
    return { showErrors: content.showErrors, close };
  };

  // Asks a question before something that cannot be undone. Options: title, question, okText,
  // onConfirm(), which returns { errors } if it was refused, and onClosed().
  editors.confirm = function confirm({ title, question, okText, onConfirm, onClosed }) {
    const { create, errorList } = editors.tools;
    return editors.openDialog({
      title,
      okText,
      save: onConfirm,
      onClosed,
      createContent() {
        const errors = errorList();
        return { element: create('div', {}, create('p', { textContent: question }), errors.element), showErrors: errors.show };
      },
    });
  };
})();
