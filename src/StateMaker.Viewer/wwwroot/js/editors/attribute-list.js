// The attributes that a filter rule gives to the states it matches.
(() => {
  'use strict';

  const editors = window.StateMakerEditors = window.StateMakerEditors || {};

  function attributeItem(attribute, { onChange, onDelete }) {
    const { create, button, field, errorsAt, errorsOutside, errorList } = editors.tools;
    const name = create('input', { type: 'text', value: attribute.name ?? '', spellcheck: false, autocomplete: 'off' });
    const nameErrors = errorList({ getInput: () => name });
    const otherErrors = errorList();
    const changed = () => {
      otherErrors.clear();
      onChange();
    };
    const value = editors.valueEditor({ value: attribute.value, otherJson: attribute.otherJson, onChange: changed });
    name.addEventListener('input', () => {
      nameErrors.clear();
      changed();
    });

    const remove = button('Delete', () => onDelete(item));
    const item = {
      element: create('div', { className: 'change-item' },
        create('div', {}, field('Name', name), nameErrors.element), value.element, remove, otherErrors.element),
      setNumber(number) {
        item.element.setAttribute('aria-label', `Attribute ${number}`);
        remove.setAttribute('aria-label', `Delete attribute ${number}`);
      },
      read() {
        const { value: typed, otherJson } = value.read();
        return { name: name.value, value: typed, otherJson };
      },
      showErrors(errors) {
        nameErrors.show(errorsAt(errors, 'name'));
        value.showErrors(errorsAt(errors, 'value'));
        otherErrors.show(errorsOutside(errors, ['name', 'value']));
      },
      focus: () => name.focus(),
    };
    item.element.setAttribute('role', 'group');
    return item;
  }

  // Options: attributes, a list of { name, value, otherJson }, and onChange.
  // Reads in the form of "attributes".
  editors.attributeList = function attributeList({ attributes, onChange = () => {} }) {
    const { create, button, errorsAt, errorsOutside, errorList } = editors.tools;
    const otherErrors = errorList();
    const list = create('div', { className: 'change-items' });
    const none = create('p', { className: 'editor-hint', textContent: 'This rule sets no attributes.' });
    const add = button('Add attribute', () => {
      const item = attributeItem({}, context);
      items.push(item);
      list.append(item.element);
      changed();
      item.focus();
    });
    const context = {
      onChange: changed,
      onDelete(item) {
        const index = items.indexOf(item);
        items.splice(index, 1);
        item.element.remove();
        changed();
        (items[index] ?? items[index - 1] ?? add).focus();
      },
    };
    const items = attributes.map((attribute) => attributeItem(attribute, context));

    function changed() {
      otherErrors.clear();
      update();
      onChange();
    }

    function update() {
      none.hidden = items.length > 0;
      items.forEach((item, index) => item.setNumber(index + 1));
    }

    list.append(...items.map((item) => item.element));
    update();
    return {
      element: create('div', {}, none, list, otherErrors.element, create('div', { className: 'editor-buttons' }, add)),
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
