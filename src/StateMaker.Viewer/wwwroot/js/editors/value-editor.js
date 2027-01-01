// A value with its type: text, a number, true or false or, with a store, another variable.
(() => {
  'use strict';

  const editors = window.StateMakerEditors = window.StateMakerEditors || {};
  const kindNames = { Text: 'Text', Number: 'Number', TrueFalse: 'True/False' };

  // A text box has only \n. The other kinds of line breaks come back when the value is read.
  function findLineBreak(text) {
    const kinds = new Set(text.match(/\r\n|\r|\n/g));
    return kinds.size === 1 ? [...kinds][0] : '\n';
  }

  function describeSpaces(text) {
    if (text === '') return 'Empty text';
    if (text.trim() === '') return 'Only spaces or line breaks';
    const places = [];
    if (text !== text.trimStart()) places.push('at the start');
    if (text !== text.trimEnd()) places.push('at the end');
    return places.length ? `Space or line break ${places.join(' and ')}` : '';
  }

  // Options:
  //   value        { kind, content }, or null
  //   variable     the name of another variable that is the value
  //   otherJson    the JSON of a value that cannot be edited, such as null or a list
  //   kinds        the types to offer. Default: all three
  //   store        the variables that can be the value. Without it, a variable cannot be
  //   newVariable  see variableList
  //   onChange
  // Reads as { value, variable, otherJson }. At most one of them is not null.
  editors.valueEditor = function valueEditor(options) {
    const { create, button, field, option, errorList } = editors.tools;
    const { store, kinds = Object.keys(kindNames), onChange = () => {} } = options;
    const element = create('div', { className: 'editor-value' });
    let otherJson = options.value || options.variable ? null : options.otherJson ?? null;
    let kind = options.variable ? 'Variable' : options.value?.kind ?? kinds[0];
    let content = options.value?.content ?? '';
    let isTrue = true;
    let input = null;

    const lineBreak = findLineBreak(content);
    const errors = errorList({ getInput: () => input });
    const hint = create('div', { className: 'editor-hint', hidden: true });
    const inputArea = create('div', { className: 'editor-value-input' });
    const kindSelect = create('select', {}, ...kinds.map((name) => option(name, kindNames[name])));
    if (store) kindSelect.append(option('Variable', 'Variable'));
    const kindField = field('Type', kindSelect);
    const variables = store && editors.variableList({
      label: 'Value',
      store,
      selected: options.variable,
      newVariable: options.newVariable,
      onChange,
      onWriteAsText: kinds.includes('Text') ? writeAsText : null,
    });

    kindSelect.addEventListener('change', () => {
      setKind(kindSelect.value);
      onChange();
    });

    function writeAsText(name) {
      content = name;
      setKind('Text');
      focusInput();
      onChange();
    }

    function changed() {
      errors.clear();
      showHint();
      onChange();
    }

    function showHint() {
      hint.textContent = kind === 'Text' ? describeSpaces(content) : '';
      hint.hidden = hint.textContent === '';
    }

    function setKind(newKind) {
      kind = newKind;
      errors.clear();
      render();
    }

    function createInput() {
      if (kind === 'TrueFalse') {
        if (content === 'true' || content === 'false') isTrue = content === 'true';
        const select = create('select', {}, option('true', 'true'), option('false', 'false'));
        select.value = String(isTrue);
        select.addEventListener('change', () => {
          isTrue = select.value === 'true';
          if (content === 'true' || content === 'false') content = select.value;
          changed();
        });
        return select;
      }

      // An ordinary text box would remove line breaks.
      const box = kind === 'Text' ? create('textarea') : create('input', { type: 'text', inputMode: 'decimal' });
      box.value = content;
      box.spellcheck = false;
      box.autocomplete = 'off';
      const fitRows = () => { if (kind === 'Text') box.rows = Math.min(box.value.split('\n').length, 8); };
      box.addEventListener('input', () => {
        content = kind === 'Text' ? box.value.replaceAll('\n', lineBreak) : box.value;
        fitRows();
        changed();
      });
      fitRows();
      return box;
    }

    function render() {
      if (otherJson !== null) {
        input = null;
        const replace = button('Replace value', () => {
          otherJson = null;
          errors.clear();
          render();
          kindSelect.focus();
          onChange();
        });
        element.replaceChildren(
          create('code', { className: 'editor-other-value', textContent: otherJson }), replace, errors.element);
        return;
      }

      kindSelect.value = kind;
      input = kind === 'Variable' ? null : createInput();
      inputArea.replaceChildren(input ? field('Value', input) : variables.element);
      showHint();
      // Only once, because putting the list on the page again would take the focus from it.
      if (kindField.parentNode !== element) {
        element.replaceChildren(kindField, inputArea, hint, errors.element);
      }
    }

    function focusInput() {
      if (input) input.focus();
      else if (kind === 'Variable') variables.focus();
    }

    render();
    return {
      element,
      read() {
        if (otherJson !== null) return { value: null, variable: null, otherJson };
        if (kind === 'Variable') return { value: null, variable: variables.read(), otherJson: null };
        return {
          value: { kind, content: kind === 'TrueFalse' ? String(isTrue) : content },
          variable: null,
          otherJson: null,
        };
      },
      showErrors(newErrors) {
        const isVariable = otherJson === null && kind === 'Variable';
        errors.show(isVariable ? [] : newErrors);
        variables?.showErrors(isVariable ? newErrors : []);
      },
      focus: () => (otherJson === null ? kindSelect.focus() : element.querySelector('button').focus()),
      focusInput,
      // The type of a variable that was chosen elsewhere. Null if it is not known.
      setKind(newKind) {
        if (newKind && newKind !== kind && kind !== 'Variable' && otherJson === null) setKind(newKind);
      },
    };
  };
})();
