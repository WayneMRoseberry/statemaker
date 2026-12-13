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

  let cy = null;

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

  function showError(text) {
    const el = document.getElementById('message-area');
    el.textContent = text || '';
    el.hidden = !text;
  }

  function renderGraph(graph) {
    document.getElementById('model-file-name').textContent = graph.modelFileName || '';

    cy.elements().remove();
    cy.add(toElements(graph));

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
    cy.fit(undefined, FIT_PADDING);
    if (cy.zoom() > FIT_MAX_ZOOM) {
      cy.zoom(FIT_MAX_ZOOM);
      cy.center();
    }
  }

  async function loadGraph() {
    try {
      const response = await fetch('/api/graph');
      if (!response.ok) {
        throw new Error(`Server returned ${response.status} ${response.statusText}`);
      }
      renderGraph(await response.json());
    } catch (err) {
      showError(`Could not load the graph: ${err.message}`);
    }
  }

  function init() {
    cy = cytoscape({
      container: document.getElementById('cy'),
      style: graphStyle,
      elements: [],
      minZoom: 0.05,
      maxZoom: 5,
      boxSelectionEnabled: false
    });
    loadGraph();
  }

  document.addEventListener('DOMContentLoaded', init);
})();
