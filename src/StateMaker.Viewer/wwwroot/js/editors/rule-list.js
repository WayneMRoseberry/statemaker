// The rules of the build file, each with the buttons to edit it.
(() => {
  'use strict';

  const editors = window.StateMakerEditors = window.StateMakerEditors || {};

  // Options: onEdit(index), onDuplicate(index), onDelete(index) and onMove(from, to). onDuplicate and
  // onMove return a promise, which is false if nothing was done.
  // Starts empty; update(rules) shows the rules, which need only a name.
  editors.ruleList = function ruleList(options) {
    const { create, button } = editors.tools;
    const list = create('ol', { className: 'rule-list' });
    const none = create('p', { className: 'detail-empty', textContent: 'No rules yet. Choose Add rule.' });
    let rows = [];

    function createRow({ name }, index, rules) {
      const named = (text, label, onClick) => {
        const element = button(text, onClick);
        element.setAttribute('aria-label', label);
        element.title = label;
        return element;
      };
      const row = {
        edit: named('Edit', `Edit '${name}'`, () => options.onEdit(index)),
        duplicate: named('Duplicate', `Duplicate '${name}'`, async () => {
          if (await options.onDuplicate(index) !== false) focusRule(index + 1);
        }),
        remove: named('Delete', `Delete '${name}'`, () => options.onDelete(index)),
        up: named('\u2191', `Move '${name}' up`, () => move(index, index - 1)),
        down: named('\u2193', `Move '${name}' down`, () => move(index, index + 1)),
      };
      row.up.disabled = index === 0;
      row.down.disabled = index === rules.length - 1;
      row.element = create('li', {}, create('span', { className: 'rule-name', textContent: name }),
        create('div', { className: 'rule-buttons' }, row.edit, row.duplicate, row.remove, row.up, row.down));
      return row;
    }

    // The same button of the moved rule gets the focus, so that it can be moved on.
    async function move(from, to) {
      if (await options.onMove(from, to) === false || !rows[to]) return;
      const [same, other] = to < from ? [rows[to].up, rows[to].down] : [rows[to].down, rows[to].up];
      (same.disabled ? other : same).focus();
    }

    // Moves the focus to a rule, or to the last one if there are fewer. False if there is none.
    function focusRule(index) {
      const row = rows[Math.min(index, rows.length - 1)];
      row?.edit.focus();
      return Boolean(row);
    }

    return {
      element: create('div', {}, none, list),
      update(rules) {
        rows = rules.map(createRow);
        list.replaceChildren(...rows.map((row) => row.element));
        none.hidden = rows.length > 0;
      },
      focusRule,
    };
  };
})();
