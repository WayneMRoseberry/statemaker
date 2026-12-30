/* StateMaker Viewer: draws the state machine returned by the server with Cytoscape.js. */
(function () {
  'use strict';

  const NODE_HEIGHT = 36;
  const NODE_MIN_WIDTH = 56;
  const FIT_PADDING = 30;
  // Fitting a small graph would otherwise blow it up to a very large size.
  const FIT_MAX_ZOOM = 1.5;
  // Directions for the 1st, 2nd, ... self-loop on a state: right, left, lower right, lower left.
  const LOOP_DIRECTIONS = ['90deg', '-90deg', '135deg', '-135deg'];
  const ZOOM_STEP = 1.25;

  let cy = null;
  // ID of the state shown in the detail panel, or null when the panel is closed.
  let detailStateId = null;

  // Styles. Classes such as "emphasized" and "selected" are added by later features,
  // so all node styling lives here in one place.
  const graphStyle = [
    {
      selector: 'node',
      style: {
        'shape': 'ellipse',
        'label': 'data(id)',
        'text-valign': 'center',
        'text-halign': 'center',
        'font-size': 13,
        'color': '#1f2328',
        'background-color': '#eef4fb',
        'border-color': '#24292f',
        'border-width': 1.5,
        'width': (ele) => Math.max(NODE_MIN_WIDTH, ele.data('id').length * 8 + 28),
        'height': NODE_HEIGHT
      }
    },
    {
      selector: 'node.start',
      style: {
        'border-width': 4
      }
    },
    {
      selector: 'edge',
      style: {
        'curve-style': 'bezier',
        'control-point-step-size': 90,
        'width': 1.5,
        'line-color': '#57606a',
        'target-arrow-shape': 'triangle',
        'target-arrow-color': '#57606a',
        'arrow-scale': 1.1,
        'label': 'data(label)',
        'font-size': 11,
        'color': '#1f2328',
        'text-rotation': 'none',
        'text-background-color': '#ffffff',
        'text-background-opacity': 0.85,
        'text-background-padding': 2,
        'text-wrap': 'wrap',
        'text-max-width': 160
      }
    },
    {
      // Self-transitions are drawn as loops beside the node, away from the incoming and
      // outgoing edges of the top-to-bottom layout. Several loops on one state point in
      // different directions (see LOOP_DIRECTIONS) so their labels do not overlap.
      selector: 'edge.loop',
      style: {
        'loop-direction': (ele) => ele.data('loopDirection'),
        'loop-sweep': '-30deg',
        'control-point-step-size': 50
      }
    },
    {
      // Edges that are the only link between two states follow the route dagre computed,
      // so edges that skip ranks or loop back curve around other states instead of
      // running straight through them.
      selector: 'edge.routed',
      style: {
        'curve-style': 'unbundled-bezier',
        'control-point-weights': (ele) => ele.scratch('controlPointWeights'),
        'control-point-distances': (ele) => ele.scratch('controlPointDistances'),
        'edge-distances': 'intersection'
      }
    },
    {
      // The state shown in the detail panel. Listed last so the blue outline wins over
      // other node styles; the starting state keeps its thicker outline.
      selector: 'node.selected',
      style: {
        'border-color': '#0969da',
        'border-width': 3
      }
    },
    {
      selector: 'node.start.selected',
      style: {
        'border-width': 4
      }
    }
  ];

  const layoutOptions = {
    name: 'dagre',
    rankDir: 'TB',
    nodeSep: 60,
    rankSep: 80,
    edgeSep: 30,
    padding: FIT_PADDING,
    fit: true,
    animate: false,
    useDagreEdgeControlPoints: true,
    automaticDagreEdgeStyle: false
  };

  function pairKey(a, b) {
    return a < b ? `${a}\u0000${b}` : `${b}\u0000${a}`;
  }

  function toElements(graph) {
    const nodes = graph.states.map((s) => ({
      group: 'nodes',
      data: { id: s.id, state: s },
      classes: s.isStart ? 'start' : ''
    }));

    // Count transitions per pair of states (either direction). Pairs with more than one
    // transition keep Cytoscape's bezier style, which draws each one separately.
    const pairCounts = new Map();
    for (const t of graph.transitions) {
      const key = pairKey(t.source, t.target);
      pairCounts.set(key, (pairCounts.get(key) || 0) + 1);
    }

    const loopCounts = new Map();
    const edges = graph.transitions.map((t) => {
      const data = { id: t.id, source: t.source, target: t.target, label: t.ruleName };
      if (t.source === t.target) {
        const index = loopCounts.get(t.source) || 0;
        loopCounts.set(t.source, index + 1);
        data.loopDirection = LOOP_DIRECTIONS[index % LOOP_DIRECTIONS.length];
        return { group: 'edges', data, classes: 'loop' };
      }
      const isSingle = pairCounts.get(pairKey(t.source, t.target)) === 1;
      return { group: 'edges', data, classes: isSingle ? 'single' : '' };
    });
    return nodes.concat(edges);
  }

  // After the layout, switch single edges with a non-straight dagre route to that route.
  function applyEdgeRoutes() {
    cy.batch(() => {
      cy.edges('.single').forEach((edge) => {
        const distances = edge.scratch('controlPointDistances');
        const bends = Array.isArray(distances) && distances.some((d) => Math.abs(d) > 1);
        edge.toggleClass('routed', bends);
      });
    });
  }

  function setPlaceholder(text) {
    const el = document.getElementById('graph-placeholder');
    el.textContent = text || '';
    el.hidden = !text;
  }

  // Shows an error above the graph, or hides the message area when there is no text.
  function showError(text) {
    const el = document.getElementById('message-area');
    el.textContent = text || '';
    el.hidden = !text;
    // The graph area may have changed size; keep clicks and drawing aligned.
    cy.resize();
  }

  // "Showing 40 of 40 states · 52 of 52 transitions" (PRD requirement 37).
  function formatStatus(graph) {
    if (!graph.modelFileName) {
      return '';
    }
    return `Showing ${graph.visibleStateCount} of ${graph.totalStateCount} states`
      + ` \u00b7 ${graph.visibleTransitionCount} of ${graph.totalTransitionCount} transitions`;
  }

  function renderGraph(graph) {
    document.getElementById('model-file-name').textContent = graph.modelFileName || '';
    document.getElementById('status-line').textContent = formatStatus(graph);

    cy.elements().remove();
    cy.add(toElements(graph));
    refreshDetailPanel();

    if (graph.states.length === 0) {
      setPlaceholder(graph.modelFileName
        ? 'The model has no states.'
        : 'No model loaded. Use Load Model to open a state machine file.');
      return;
    }

    setPlaceholder('');
    cy.layout(layoutOptions).run();
    applyEdgeRoutes();
    fitToScreen();
  }

  // Sizes and centers the view so the whole graph fits, without zooming in past FIT_MAX_ZOOM.
  function fitToScreen() {
    if (cy.elements().empty()) {
      return;
    }
    cy.fit(undefined, FIT_PADDING);
    if (cy.zoom() > FIT_MAX_ZOOM) {
      cy.zoom(FIT_MAX_ZOOM);
      cy.center();
    }
  }

  // Zooms by the given factor around the middle of the graph area.
  function zoomBy(factor) {
    const level = Math.min(cy.maxZoom(), Math.max(cy.minZoom(), cy.zoom() * factor));
    cy.zoom({ level, renderedPosition: { x: cy.width() / 2, y: cy.height() / 2 } });
  }

  // ---- State detail panel ----

  // Shows a value so its type is clear: strings in quotes, numbers and booleans as they are,
  // and null as null. Returns the text and a CSS class for the type.
  function formatValue(value) {
    if (value === null || value === undefined) {
      return { text: 'null', type: 'null' };
    }
    switch (typeof value) {
      case 'string':
        return { text: JSON.stringify(value), type: 'string' };
      case 'number':
        return { text: String(value), type: 'number' };
      case 'boolean':
        return { text: String(value), type: 'boolean' };
      default:
        return { text: JSON.stringify(value), type: 'other' };
    }
  }

  // Fills a <dl> with name/value pairs. Names and values are inserted as text, never as HTML.
  function fillValueList(listElement, values) {
    listElement.replaceChildren();
    for (const [name, value] of Object.entries(values)) {
      const formatted = formatValue(value);
      const dt = document.createElement('dt');
      dt.textContent = name;
      const dd = document.createElement('dd');
      dd.textContent = formatted.text;
      dd.className = `value-${formatted.type}`;
      listElement.append(dt, dd);
    }
  }

  function setPanelVisible(visible) {
    const panel = document.getElementById('detail-panel');
    if (panel.hidden === !visible) {
      return;
    }
    panel.hidden = !visible;
    // The graph area changed size; tell Cytoscape so clicks and drawing stay aligned.
    cy.resize();
  }

  function showStateDetails(node) {
    cy.nodes('.selected').removeClass('selected');
    node.addClass('selected');
    detailStateId = node.id();

    const state = node.data('state');
    const variables = state.variables || {};
    const attributes = state.attributes || {};

    document.getElementById('detail-title').textContent = `State ${state.id}`;

    fillValueList(document.getElementById('detail-variables'), variables);
    document.getElementById('detail-no-variables').hidden = Object.keys(variables).length > 0;

    const hasAttributes = Object.keys(attributes).length > 0;
    fillValueList(document.getElementById('detail-attributes'), attributes);
    document.getElementById('detail-attributes-section').hidden = !hasAttributes;

    setPanelVisible(true);
  }

  function closeDetailPanel() {
    cy.nodes('.selected').removeClass('selected');
    detailStateId = null;
    setPanelVisible(false);
  }

  // After the graph is redrawn: close the panel if its state is gone, otherwise refresh it
  // with the state's new data (PRD requirement 22a).
  function refreshDetailPanel() {
    if (detailStateId === null) {
      return;
    }
    const node = cy.getElementById(detailStateId);
    if (node.empty()) {
      closeDetailPanel();
    } else {
      showStateDetails(node);
    }
  }

  async function loadGraph() {
    try {
      const response = await fetch('/api/graph');
      if (!response.ok) {
        throw new Error(`Server returned ${response.status} ${response.statusText}`);
      }
      const graph = await response.json();
      // Set when the file given on the command line could not be loaded.
      showError(graph.error);
      renderGraph(graph);
    } catch (err) {
      showError(`Could not load the graph: ${err.message}`);
    }
  }

  // Posts a file the user picked and returns the new graph. Throws an Error with a message
  // for the user when the server rejects the file or cannot be reached.
  async function postFile(url, file) {
    const content = await file.text();
    let response;
    try {
      response = await fetch(url, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ fileName: file.name, content })
      });
    } catch {
      throw new Error('Could not reach the viewer server. Check that it is still running.');
    }
    if (!response.ok) {
      const body = await response.json().catch(() => null);
      throw new Error((body && body.error)
        || `Could not load '${file.name}': the server returned ${response.status} ${response.statusText}`);
    }
    return response.json();
  }

  // Loads the picked model file. On an error the current graph stays on screen.
  async function loadModelFile(file) {
    const button = document.getElementById('menu-load-model');
    button.disabled = true;
    try {
      const graph = await postFile('/api/model', file);
      showError('');
      // The same state ID in another model is a different state, so do not keep the panel open.
      closeDetailPanel();
      renderGraph(graph);
    } catch (err) {
      showError(err.message);
    } finally {
      button.disabled = false;
    }
  }

  function init() {
    cy = cytoscape({
      container: document.getElementById('cy'),
      style: graphStyle,
      elements: [],
      minZoom: 0.05,
      maxZoom: 5,
      boxSelectionEnabled: false,
      // The viewer tracks the selected state itself (the "selected" class), so Cytoscape's
      // own selection is turned off. Clicking empty space then leaves the panel open.
      autounselectify: true
    });

    const modelInput = document.getElementById('model-file-input');
    document.getElementById('menu-load-model').addEventListener('click', () => modelInput.click());
    modelInput.addEventListener('change', () => {
      const file = modelInput.files[0];
      // Clear the picker so choosing the same file again (after editing it) still loads it.
      modelInput.value = '';
      if (file) {
        loadModelFile(file);
      }
    });

    cy.on('tap', 'node', (event) => showStateDetails(event.target));
    document.getElementById('detail-close').addEventListener('click', closeDetailPanel);
    document.getElementById('zoom-in').addEventListener('click', () => zoomBy(ZOOM_STEP));
    document.getElementById('zoom-out').addEventListener('click', () => zoomBy(1 / ZOOM_STEP));
    document.getElementById('zoom-fit').addEventListener('click', fitToScreen);

    loadGraph();
  }

  document.addEventListener('DOMContentLoaded', init);
})();
