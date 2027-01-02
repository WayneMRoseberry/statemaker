// The settings of a build file. A setting that is not set is left out of the file.
(() => {
  'use strict';

  const editors = window.StateMakerEditors = window.StateMakerEditors || {};

  // Options: configuration, with maxStates, maxDepth and explorationStrategy, and onChange.
  // Reads in the same form, with null for a setting that is not set.
  editors.configurationEditor = function configurationEditor({ configuration, onChange = () => {} }) {
    const { create, field, option, errorsAt, errorsOutside, errorList } = editors.tools;
    const limit = (name) => create('input', { type: 'text', inputMode: 'numeric', autocomplete: 'off', value: configuration[name] ?? '' });
    const strategy = create('select', {}, option('', 'Not set'),
      option('BreadthFirstSearch', 'Breadth first'), option('DepthFirstSearch', 'Depth first'));
    strategy.value = configuration.explorationStrategy ?? '';

    const settings = [
      ['maxStates', 'Maximum number of states', limit('maxStates')],
      ['maxDepth', 'Maximum depth', limit('maxDepth')],
      ['explorationStrategy', 'Exploration strategy', strategy],
    ].map(([name, label, input]) => {
      const errors = errorList({ getInput: () => input });
      input.addEventListener('input', () => {
        errors.clear();
        otherErrors.clear();
        onChange();
      });
      return { name, input, errors, element: create('div', {}, field(label, input), errors.element) };
    });
    const otherErrors = errorList();

    return {
      element: create('div', { className: 'configuration-editor' }, ...settings.map(({ element }) => element),
        create('p', { className: 'editor-hint', textContent: 'The viewer uses its default for a setting that is empty or not set.' }),
        otherErrors.element),
      read: () => Object.fromEntries(settings.map(({ name, input }) => [name, input.value.trim() || null])),
      showErrors(errors) {
        settings.forEach((setting) => setting.errors.show(errorsAt(errors, setting.name)));
        otherErrors.show(errorsOutside(errors, settings.map(({ name }) => name)));
      },
      focus: () => settings[0].input.focus(),
    };
  };
})();
