// The dialog around an editor. It exists only while it is open.
(() => {
  'use strict';

  const editors = window.StateMakerEditors = window.StateMakerEditors || {};

  // Options:
  //   title
  //   createContent(onChange)  returns the component to show. It can also have
  //                            finish(), which accepts input that is still open before the dialog
  //                            saves or closes, and returns a promise, which is false if it was refused, and
  //                            discardForm(), which drops that input and returns whether there was any
  //   warnings                 messages to show from the start
  //   check()                  before saving. Returns { errors } or { warnings }. Optional
  //   save()                   returns { errors } to keep the dialog open. Without it, there is no OK
  //   okText, cancelText
  //   otherText, onOther()    one more button, which closes the dialog without saving. Optional
  //   onClosed()               after the dialog has closed, in every way
  // The user has to choose OK again after a warning that was not shown before.
  editors.openDialog = function openDialog(options) {
    const { create, button, giveId, latestQuestion } = editors.tools;
    const { warnings = [], check = () => ({}), save, okText = 'OK', cancelText = 'Cancel', otherText, onOther, onClosed = () => {} } = options;
    const question = latestQuestion();
    const seenWarnings = new Set();
    let isFinishing = false;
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
      create('span', { className: 'spacer' }), button(cancelText, save ? cancel : finishAndClose));
    if (otherText) buttons.append(button(otherText, chooseOther));
    if (save) buttons.append(button(okText, confirm));
    const dialog = create('dialog', { className: 'dialog editor-dialog' }, title, content.element, warning, buttons);
    dialog.setAttribute('aria-labelledby', giveId(title));

    function showWarnings(messages) {
      messages.forEach((message) => seenWarnings.add(message));
      warning.replaceChildren(...messages.map((message) => create('div', { textContent: message })));
      warning.hidden = messages.length === 0;
    }

    // Whether the dialog can go on.
    async function finish() {
      if (!content.finish) return true;
      if (isFinishing) return false;
      isFinishing = true;
      const isDone = await content.finish();
      isFinishing = false;
      return isDone && !isClosed;
    }

    async function finishAndClose() {
      if (await finish()) close();
    }

    async function confirm() {
      if (isChecking || isSaving || !await finish()) return;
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

    function chooseOther() {
      if (isSaving) return;
      onOther();
      close();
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
      if (!save && content.discardForm?.()) return;
      cancel();
    });
    // The browser can also close it by itself, for example when Escape is pressed repeatedly.
    dialog.addEventListener('close', close);
    document.body.append(dialog);
    showWarnings(warnings);
    dialog.showModal();
    return { showErrors: content.showErrors, close };
  };

  // The content of a dialog that only asks something.
  function questionContent(question) {
    const { create, errorList } = editors.tools;
    const errors = errorList();
    return { element: create('div', {}, create('p', { textContent: question }), errors.element), showErrors: errors.show };
  }

  // Asks a question before something that cannot be undone. Options: title, question, okText,
  // cancelText, onConfirm(), which returns { errors } if it was refused, and onClosed().
  editors.confirm = function confirm({ title, question, okText, cancelText, onConfirm, onClosed }) {
    return editors.openDialog({
      title,
      okText,
      cancelText,
      save: onConfirm,
      onClosed,
      createContent: () => questionContent(question),
    });
  };

  // Asks whether to save changes before something that would lose them. onSave() returns a promise,
  // which is false if the user cancelled the save. If it fails, the question stays, with the reason.
  // Returns a promise of whether to go on, which means that the changes were saved or discarded.
  editors.askToSave = function askToSave({ question, onSave }) {
    return new Promise((resolve) => {
      let mayGoOn = false;
      editors.openDialog({
        title: 'Unsaved changes',
        createContent: () => questionContent(question),
        okText: 'Save',
        async save() {
          mayGoOn = await onSave();
          return {};
        },
        otherText: 'Discard',
        onOther: () => { mayGoOn = true; },
        onClosed: () => resolve(mayGoOn),
      });
    });
  };
})();
