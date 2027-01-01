// The rules of a build file or a filter, each with the buttons to edit it.
(() => {
  'use strict';

  const editors = window.StateMakerEditors = window.StateMakerEditors || {};

  // Options: onEdit(index), onDuplicate(index), onDelete(index) and onMove(from, to). onDuplicate and
  // onMove return a promise, which is false if nothing was done.
  // For a list that differs from the one of the build file:
  //   list                 the <ol> on the page to use
  //   createContent(rule)  returns what an item shows. Default: the name
  //   getLabel(rule, index)  what the buttons call the rule. Default: its name
  //   hasIcons             draws the buttons with CSS, so that the items have no other text
  // Starts empty; update(rules) shows the rules, which need only a name by default.
  editors.ruleList = function ruleList(options) {
    const { create, button } = editors.tools;
    const {
      list = create('ol', { className: 'rule-list' }),
      createContent = ({ name }) => [create('span', { className: 'rule-name', textContent: name })],
      getLabel = ({ name }) => `'${name}'`,
      hasIcons = false,
    } = options;
    const none = create('p', { className: 'detail-empty', textContent: 'No rules yet. Choose Add rule.' });
    let rows = [];

    function createRow(rule, index, rules) {
      const name = getLabel(rule, index);
      const named = (icon, text, label, onClick) => {
        const element = button(hasIcons ? '' : text, onClick);
        if (hasIcons) element.className = `icon-${icon}`;
        element.setAttribute('aria-label', label);
        element.title = label;
        return element;
      };
      const row = {
        edit: named('edit', 'Edit', `Edit ${name}`, () => options.onEdit(index)),
        duplicate: named('duplicate', 'Duplicate', `Duplicate ${name}`, async () => {
          if (await options.onDuplicate(index) !== false) focusRule(index + 1);
        }),
        remove: named('delete', 'Delete', `Delete ${name}`, () => options.onDelete(index)),
        up: named('up', '\u2191', `Move ${name} up`, () => move(index, index - 1)),
        down: named('down', '\u2193', `Move ${name} down`, () => move(index, index + 1)),
      };
      row.up.disabled = index === 0;
      row.down.disabled = index === rules.length - 1;
      row.element = create('li', {}, ...createContent(rule),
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
      // Not used for a list that is already on the page.
      element: options.list ? null : create('div', {}, none, list),
      update(rules) {
        rows = rules.map(createRow);
        list.replaceChildren(...rows.map((row) => row.element));
        none.hidden = rows.length > 0;
      },
      focusRule,
    };
  };
})();
