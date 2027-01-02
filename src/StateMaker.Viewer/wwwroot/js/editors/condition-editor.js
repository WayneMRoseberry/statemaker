// A condition as rows and nested groups, or as advanced text.
(() => {
  'use strict';

  const editors = window.StateMakerEditors = window.StateMakerEditors || {};
  const comparisonNames = {
    Equals: 'equals',
    DoesNotEqual: 'does not equal',
    IsLessThan: 'is less than',
    IsAtMost: 'is at most',
    IsGreaterThan: 'is greater than',
    IsAtLeast: 'is at least',
  };
  const allComparisons = Object.keys(comparisonNames);
  const equalityOnly = ['Equals', 'DoesNotEqual'];

  function conditionRow(item, context) {
    const { create, button, field, option, errorsAt, errorsOutside, errorList } = editors.tools;
    const { store, newVariable, onChange } = context;
    const comparison = create('select');
    const comparisonErrors = errorList({ getInput: () => comparison });
    const otherErrors = errorList();

    const variable = editors.variableList({
      label: 'Variable',
      store,
      newVariable,
      selected: item?.variable,
      onChange() {
        otherErrors.clear();
        showComparisons(comparison.value, false);
        value.setKind(getKind());
        onChange();
      },
    });
    const value = editors.valueEditor({
      value: item?.value?.value,
      variable: item?.value?.variable,
      store,
      newVariable,
      onChange() {
        otherErrors.clear();
        onChange();
      },
    });
    comparison.addEventListener('change', () => {
      comparisonErrors.clear();
      onChange();
    });

    function getKind() {
      return store.find(variable.read())?.kind;
    }

    // A loaded comparison stays, even if it is not offered for the type of the variable.
    function showComparisons(selected, isLoaded) {
      const kind = getKind();
      const offered = allComparisons.filter((name) => !kind || kind === 'Number' || equalityOnly.includes(name)
        || (isLoaded && name === selected));
      comparison.replaceChildren(...offered.map((name) => option(name, comparisonNames[name])));
      comparison.value = offered.includes(selected) ? selected : 'Equals';
    }

    const remove = button('Delete', () => context.onDelete(row));
    const row = {
      element: create('div', { className: 'condition-row' }, variable.element,
        create('div', {}, field('Comparison', comparison), comparisonErrors.element), value.element, remove, otherErrors.element),
      setNumber(number) {
        row.element.setAttribute('aria-label', `Condition ${number}`);
        remove.setAttribute('aria-label', `Delete condition ${number}`);
      },
      read() {
        const { value: typed, variable: other } = value.read();
        return {
          type: 'row',
          variable: variable.read(),
          comparison: comparison.value,
          value: { value: typed, variable: other },
        };
      },
      showErrors(errors) {
        variable.showErrors(errorsAt(errors, 'variable'));
        comparisonErrors.show(errorsAt(errors, 'comparison'));
        value.showErrors(errorsAt(errors, 'value'));
        otherErrors.show(errorsOutside(errors, ['variable', 'comparison', 'value']));
      },
      focus: variable.focus,
    };
    row.element.setAttribute('role', 'group');
    showComparisons(item?.comparison ?? 'Equals', true);
    return row;
  }

  // The outer group has no number, no frame and no Delete button.
  function conditionGroup(group, context, isOuter) {
    const { create, button, field, checkbox, option, errorsAt, errorsOutside, errorList } = editors.tools;
    const errors = errorList();
    const list = create('div', { className: 'condition-items' });
    const always = create('p', { className: 'editor-hint', textContent: 'Always' });
    const title = create('span', { className: 'condition-title' });
    const match = create('select', {}, option('All', 'all'), option('Any', 'any'));
    match.value = group.match ?? 'All';
    match.addEventListener('change', changed);
    const not = checkbox('not', changed);
    not.input.checked = group.isNegated ?? false;
    let number = '';

    const itemContext = { ...context, onChange: changed, onDelete: removeItem };
    const items = (group.items ?? []).map(createItem);

    const addRow = button('Add condition', () => addItem({ type: 'row' }));
    const addGroup = button('Add group', () => addItem({ type: 'group', items: [{ type: 'row' }] }));
    const remove = button('Delete', () => context.onDelete(self));
    const header = create('div', { className: 'condition-header' }, title, not.element, field('Match', match),
      create('span', { textContent: 'of these:' }));
    if (!isOuter) header.append(remove);

    function createItem(item) {
      return item.type === 'group' ? conditionGroup(item, itemContext, false) : conditionRow(item, itemContext);
    }

    function changed() {
      errors.clear();
      showAlways();
      context.onChange();
    }

    function showAlways() {
      always.hidden = !isOuter || items.length > 0 || not.input.checked;
    }

    function renumber() {
      items.forEach((item, index) => item.setNumber(`${number}${index + 1}`));
      showAlways();
    }

    function addItem(item) {
      const added = createItem(item);
      items.push(added);
      list.append(added.element);
      renumber();
      // A new group starts with a row, which is what the user fills in next.
      (added.firstItem?.() ?? added).focus();
      changed();
    }

    function removeItem(item) {
      const index = items.indexOf(item);
      items.splice(index, 1);
      item.element.remove();
      renumber();
      (items[index] ?? items[index - 1] ?? addRow).focus();
      changed();
    }

    const self = {
      element: create('div', { className: isOuter ? 'condition-outer' : 'condition-group' },
        header, errors.element, always, list, create('div', { className: 'editor-buttons' }, addRow, addGroup)),
      setNumber(newNumber) {
        number = `${newNumber}.`;
        title.textContent = `Group ${newNumber}`;
        self.element.setAttribute('role', 'group');
        self.element.setAttribute('aria-label', title.textContent);
        remove.setAttribute('aria-label', `Delete group ${newNumber}`);
        renumber();
      },
      read: () => ({
        type: 'group', // The server needs this property first.
        match: match.value,
        isNegated: not.input.checked,
        items: items.map((item) => item.read()),
      }),
      showErrors(newErrors) {
        const paths = items.map((_, index) => `items[${index}]`);
        items.forEach((item, index) => item.showErrors(errorsAt(newErrors, paths[index])));
        errors.show(errorsOutside(newErrors, paths));
      },
      firstItem: () => items[0],
      focus: () => not.input.focus(),
    };
    list.append(...items.map((item) => item.element));
    renumber();
    return self;
  }

  // An expression as the user types it. Options: text, onChange, and store, newVariable and
  // writeAsText as for the condition editor. Reads as the text.
  editors.advancedText = function advancedText(options) {
    const { create, field, errorList, latestQuestion } = editors.tools;
    const { store, newVariable, writeAsText, onChange = () => {} } = options;
    const question = latestQuestion();
    const text = create('textarea', { rows: 3, spellcheck: false, value: options.text ?? '' });
    const errors = errorList({ getInput: () => text, getCorrections });
    const otherErrors = errorList();
    const formArea = create('div');

    text.addEventListener('input', () => {
      errors.clear();
      changed();
    });
    store.onAdd((name) => errors.removeUnknown(name));

    function changed() {
      question.cancel();
      otherErrors.clear();
      onChange();
    }

    function getCorrections({ unknownVariable: name }) {
      if (!name) return [];
      const corrections = [];
      if (newVariable) corrections.push({ text: `Add '${name}' as a new variable`, run: () => openForm(name) });
      if (writeAsText) corrections.push({ text: `Write '${name}' as text`, run: () => replaceWithText(name) });
      return corrections;
    }

    function openForm(name) {
      const close = () => {
        formArea.replaceChildren();
        text.focus();
      };
      const form = editors.newVariable({
        ...newVariable,
        name,
        store,
        onDone(variable) {
          close();
          store.add(variable);
          changed();
        },
        onCancel: close,
      });
      formArea.replaceChildren(form.element);
      form.focus();
    }

    function replaceWithText(name) {
      question.ask(() => writeAsText(text.value, name), (answer) => {
        if (answer.errors) {
          otherErrors.show(answer.errors);
          return;
        }
        text.value = answer.expression;
        errors.removeUnknown(name);
        text.focus();
        changed();
      });
    }

    return {
      element: create('div', {}, field('Advanced text', text), errors.element, otherErrors.element, formArea),
      read: () => text.value,
      setText(newText) {
        question.cancel();
        text.value = newText;
        errors.clear();
        otherErrors.clear();
        formArea.replaceChildren();
      },
      showErrors: errors.show,
      focus: () => text.focus(),
    };
  };

  // Options:
  //   condition              { group, advancedText }. One of them is null
  //   store, newVariable     see variableList
  //   writeExpression(condition)  returns { expression, description }
  //   readExpression(text)        returns { condition, reason }
  //   writeAsText(text, name)     returns { expression }, with the variable written as text
  //   delay                  how long to wait for a pause in typing, in milliseconds
  //   onChange
  // Reads in the form of "condition".
  editors.conditionEditor = function conditionEditor(options) {
    const { create, button, giveId, errorsAt, errorsOutside, errorList, latestQuestion } = editors.tools;
    const { store, newVariable, writeExpression, readExpression, writeAsText, delay = 300, onChange = () => {} } = options;
    const description = latestQuestion(); // For the sentence, or for whether rows can show the text.
    const action = latestQuestion(); // For a button that changes the condition.
    const otherErrors = errorList();

    let group = null; // Null for advanced text.
    let rowsCondition = null; // What "Use rows" switches to.
    const groupArea = create('div');
    const sentence = create('p', { className: 'condition-sentence' });
    const rowsPart = create('div', {}, groupArea, sentence,
      create('div', { className: 'editor-buttons' }, button('Use advanced text', switchToText)));

    const text = editors.advancedText({ store, newVariable, writeAsText, onChange: changed });
    const useRows = button('Use rows', () => {
      showGroup(rowsCondition.group);
      group.focus();
      changed();
    });
    const reason = create('span', { className: 'editor-hint' });
    useRows.setAttribute('aria-describedby', giveId(reason));
    const textPart = create('div', {}, text.element,
      create('div', { className: 'editor-buttons' }, useRows, reason));

    function read() {
      return group ? { group: group.read(), advancedText: null } : { group: null, advancedText: text.read() };
    }

    function changed() {
      action.cancel();
      otherErrors.clear();
      describe();
      onChange();
    }

    function describe() {
      if (group) {
        description.ask(() => writeExpression(read()), showSentence, delay);
        return;
      }
      rowsCondition = null;
      useRows.disabled = true;
      reason.textContent = '';
      description.ask(() => readExpression(text.read()), (answer) => {
        rowsCondition = answer.condition?.group ? answer.condition : null;
        useRows.disabled = !rowsCondition;
        reason.textContent = answer.failure ?? answer.reason ?? '';
      }, delay);
    }

    // Errors are only shown when the user confirms. Until then, rows can be incomplete.
    function showSentence(answer) {
      const ofGroup = answer.errors?.find(({ input }) => input === 'group');
      sentence.textContent = answer.failure ?? ofGroup?.message
        ?? (answer.errors ? 'Complete every condition to see it in words.' : answer.description);
    }

    function showGroup(newGroup) {
      group = conditionGroup(newGroup, { store, newVariable, onChange: changed }, true);
      groupArea.replaceChildren(group.element);
      showPart();
    }

    function showText(newText) {
      group = null;
      text.setText(newText);
      showPart();
    }

    function showPart() {
      rowsPart.hidden = !group;
      textPart.hidden = !!group;
    }

    function switchToText() {
      action.ask(() => writeExpression(read()), (answer) => {
        if (answer.errors) {
          showErrors(answer.errors);
          return;
        }
        showText(answer.expression);
        text.focus();
        changed();
      });
    }

    function showErrors(errors) {
      const path = group ? 'group' : 'advancedText';
      if (group) group.showErrors(errorsAt(errors, path));
      else text.showErrors(errorsAt(errors, path));
      otherErrors.show(errorsOutside(errors, [path]));
    }

    if (options.condition.group) showGroup(options.condition.group);
    else showText(options.condition.advancedText);
    describe();
    return {
      element: create('div', { className: 'condition-editor' }, rowsPart, textPart, otherErrors.element),
      read,
      showErrors,
      focus: () => (group ? group.focus() : text.focus()),
    };
  };
})();
