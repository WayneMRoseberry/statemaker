/* StateMaker Viewer: draws the state machine returned by the server with Cytoscape.js. */
(function () {
  'use strict';

  const NODE_HEIGHT = 36;
  const NODE_MIN_WIDTH = 56;
  const FIT_PADDING = 30;
  // Rule nodes: the width at which their text wraps, and the space between nodes.
  const RULE_TEXT_WIDTH = 320;
  const RULE_GAP = 30;
  // Longer words can be split over lines. This many of the widest letters fit on one line.
  const RULE_MAX_WORD = 24;
  // Fitting a small graph would otherwise blow it up to a very large size.
  const FIT_MAX_ZOOM = 1.5;
  // A graph that fits only below this zoom is too large to open as a whole (PRD requirement
  // 26a). The Fit button still shows all of it.
  const AUTO_FIT_MIN_ZOOM = 0.25;
  // How far the user can zoom out, unless the whole graph needs less.
  const MIN_ZOOM = 0.05;
  // Below MIN_ZOOM, states and lines are drawn at least this thick, in pixels on the screen.
  const FAR_NODE_SIZE = 3;
  const FAR_LINE_WIDTH = 1.5;
  // How long nothing was drawn before the graph is drawn once more; see drawAgainAtRest.
  const DRAW_AGAIN_DELAY_MS = 250;
  // Directions for the 1st, 2nd, ... self-loop on a state: right, left, lower right, lower left.
  // Further ones go around these, each time larger by LOOP_SIZE_STEP.
  const LOOP_DIRECTIONS = ['90deg', '-90deg', '135deg', '-135deg'];
  const LOOP_SIZE = 50;
  const LOOP_SIZE_STEP = 45;
  const ZOOM_STEP = 1.25;
  // Largest JPG to save. Past the side limit, browsers return an empty image without an error.
  // The pixel limit is far below what browsers allow: images of 63 million pixels and more
  // sometimes never finished on a computer that was busy or short of memory.
  const MAX_IMAGE_SIDE = 32767;
  const MAX_IMAGE_PIXELS = 50e6;
  // File types offered in the browser's save dialog. The first extension is the default.
  const MERMAID_FILE = { description: 'Mermaid diagram', mime: 'text/vnd.mermaid', extensions: ['.mmd', '.mermaid'] };
  const JSON_FILE = { description: 'State machine', mime: 'application/json', extensions: ['.json'] };
  const BUILD_FILE = { ...JSON_FILE, description: 'Build file' };
  const FILTER_FILE = { ...JSON_FILE, description: 'Filter' };
  const JPG_FILE = { description: 'JPG image', mime: 'image/jpeg', extensions: ['.jpg', '.jpeg'] };

  // The components of the editors, from js/editors.
  const editors = window.StateMakerEditors;

  let cy = null;
  // ID of the state shown in the detail panel, or null when the panel is closed.
  let detailStateId = null;
  // The graph on screen, as last returned by the server.
  let currentGraph = null;
  // Settles when the last request that changes the graph has finished; see updateGraph.
  let lastUpdate = Promise.resolve();
  // How many requests and saves are running; see whileBusy.
  let running = 0;
  // Goes up when a file replaces everything, so that a save that was still running does not count
  // for the new file.
  let loadCount = 0;
  // The rules in the build panel, with the buttons to edit them.
  let ruleList = null;
  // The same for the rules on the Filter screen.
  let filterRuleList = null;

  // What boundingBox needs to measure only the label of an arrow.
  const LABEL_ONLY = { includeNodes: false, includeEdges: false, includeOverlays: false };

  // See drawAgainAtRest.
  let drawAgainTimer = null;
  let isDrawingAgain = false;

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
      // A rule of the build file. sizeRules makes the node fit its text.
      selector: 'node.rule',
      style: {
        'shape': 'rectangle',
        'label': 'data(label)',
        'text-wrap': 'wrap',
        'text-max-width': RULE_TEXT_WIDTH,
        'text-justification': 'left',
        'line-height': 1.3,
        'width': 'data(width)',
        'height': 'data(height)',
        'padding': 12
      }
    },
    {
      // States that match the filter, in every mode that emphasizes matches.
      selector: 'node.match',
      style: {
        'border-color': '#ff0000',
        'border-width': 3,
        'font-weight': 'bold'
      }
    },
    {
      selector: 'node.start.match',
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
        'text-max-width': 160,
        // See placeLabels.
        'text-margin-x': 'data(labelX)',
        'text-margin-y': 'data(labelY)'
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
        'control-point-step-size': 'data(loopSize)'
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
    },
    {
      // A matching state keeps its red outline while selected; the blue one goes around it.
      selector: 'node.match.selected',
      style: {
        'border-color': '#ff0000',
        'outline-color': '#0969da',
        'outline-width': 3,
        'outline-offset': 2
      }
    }
  ];

  const layoutOptions = {
    name: 'dagre',
    // Several times faster than dagre's default ('network-simplex') on large graphs, and it
    // draws the sample models the same.
    ranker: 'tight-tree',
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
      classes: [s.isStart ? 'start' : '', s.isMatch ? 'match' : ''].join(' ').trim()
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
      const data = { id: t.id, source: t.source, target: t.target, label: t.ruleName, labelX: 0, labelY: 0 };
      if (t.source === t.target) {
        const index = loopCounts.get(t.source) || 0;
        loopCounts.set(t.source, index + 1);
        data.loopDirection = LOOP_DIRECTIONS[index % LOOP_DIRECTIONS.length];
        data.loopSize = LOOP_SIZE + LOOP_SIZE_STEP * Math.floor(index / LOOP_DIRECTIONS.length);
        return { group: 'edges', data, classes: 'loop' };
      }
      const isSingle = pairCounts.get(pairKey(t.source, t.target)) === 1;
      return { group: 'edges', data, classes: isSingle ? 'single' : '' };
    });
    return nodes.concat(edges);
  }

  function isRulesView(graph) {
    return graph.view === 'Rules';
  }

  // Lets lines break inside long words, where possible after an operator, by adding invisible
  // zero-width spaces. Cytoscape's own option for this also splits words that would fit on
  // the next line.
  function addLineBreaks(text) {
    return text.replace(/\S+/g, (word) => (word.length <= RULE_MAX_WORD ? word : word
      .replace(/[^\p{L}\p{N}_]+/gu, '$&\u200b')
      .replace(new RegExp(`[^\\u200b]{${RULE_MAX_WORD}}`, 'gu'), '$&\u200b')));
  }

  // The text of a rule node: name, condition and transformations, in plain words.
  function ruleLabel(rule) {
    const { conditionText, changeTexts } = rule.editing;
    const changes = changeTexts.length > 0 ? changeTexts : ['No transformations'];
    return addLineBreaks([rule.name, '', `When: ${conditionText}`, ...changes].join('\n'));
  }

  function toRuleElements(rules) {
    return rules.map((rule) => ({
      group: 'nodes',
      data: { id: rule.id, label: ruleLabel(rule), width: 1, height: 1 },
      classes: 'rule'
    }));
  }

  // Makes each rule node as large as its text, after wrapping.
  function sizeRules() {
    const sizes = cy.nodes().map((n) => n.boundingBox({ includeNodes: false, includeOverlays: false }));
    cy.batch(() => cy.nodes().forEach((n, i) => {
      n.data({ width: sizes[i].w, height: sizes[i].h });
    }));
  }

  // Places the rules in rows, in file order. Every cell is as large as the largest node, so
  // the number of columns is chosen to give the whole grid the shape of the graph area.
  function layoutRules() {
    const nodes = cy.nodes();
    const cellWidth = Math.max(...nodes.map((n) => n.outerWidth())) + RULE_GAP;
    const cellHeight = Math.max(...nodes.map((n) => n.outerHeight())) + RULE_GAP;
    const areaShape = cy.width() / Math.max(1, cy.height());
    const cols = Math.ceil(Math.sqrt(nodes.length * areaShape * cellHeight / cellWidth));
    cy.layout({
      name: 'grid',
      cols: Math.min(nodes.length, Math.max(1, cols)),
      condense: true,
      avoidOverlap: true,
      avoidOverlapPadding: RULE_GAP,
      fit: false,
      animate: false
    }).run();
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

  // The points at which a label can be on its line, as parts of the line's length, best first.
  // Not at the ends, where the arrows are.
  const LABEL_PLACES = [0.5, 0.45, 0.55, 0.4, 0.6, 0.35, 0.65, 0.3, 0.7, 0.25, 0.75, 0.2, 0.8];

  // Cytoscape puts a label at the middle of its line, also where another label already is. This
  // moves such a label along its own line, to the first place where it covers no other label and
  // no state. If there is none, to the place where it covers the least.
  function placeLabels() {
    const edges = cy.edges().filter((edge) => edge.data('label'));
    // Measured in the middle of the line, where Cytoscape puts them.
    cy.batch(() => edges.forEach((edge) => edge.data({ labelX: 0, labelY: 0 })));
    const labels = edges.map((edge) => ({ edge, box: edge.boundingBox(LABEL_ONLY) }));

    const taken = createBoxIndex();
    cy.nodes().forEach((node) => taken.add(node.boundingBox({ includeLabels: false, includeOverlays: false })));
    const all = createBoxIndex();
    labels.forEach(({ box }) => all.add(box));
    // Labels that are in nobody's way stay, and the others go around them.
    const inTheWay = labels.filter(({ box }) => {
      const isFree = taken.covered(box) === 0 && all.covered(box) <= box.w * box.h + 1;
      return !isFree;
    });
    const moving = new Set(inTheWay);
    labels.filter((label) => !moving.has(label)).forEach(({ box }) => taken.add(box));

    cy.batch(() => inTheWay.forEach(({ edge, box }) => {
      const line = linePoints(edge);
      const middle = edge.midpoint();
      let best = null;
      for (const place of LABEL_PLACES) {
        const point = place === 0.5 ? middle : pointOnLine(line, place);
        const x = point.x - middle.x;
        const y = point.y - middle.y;
        const moved = { x1: box.x1 + x, x2: box.x2 + x, y1: box.y1 + y, y2: box.y2 + y };
        const covered = taken.covered(moved);
        if (!best || covered < best.covered) {
          best = { x, y, moved, covered };
        }
        if (covered === 0) {
          break;
        }
      }
      taken.add(best.moved);
      edge.data({ labelX: best.x, labelY: best.y });
    }));
  }

  // Finds the boxes near a box quickly. covered() is the area of a box that others cover, and
  // counts an area twice if two boxes cover it.
  function createBoxIndex() {
    const CELL = 200;
    const cells = new Map();
    const forCells = (box, action) => {
      for (let i = Math.floor(box.x1 / CELL); i <= Math.floor(box.x2 / CELL); i++) {
        for (let j = Math.floor(box.y1 / CELL); j <= Math.floor(box.y2 / CELL); j++) {
          action(`${i},${j}`);
        }
      }
    };
    return {
      add: (box) => forCells(box, (key) => {
        if (!cells.has(key)) {
          cells.set(key, []);
        }
        cells.get(key).push(box);
      }),
      covered: (box) => {
        const near = new Set();
        forCells(box, (key) => (cells.get(key) || []).forEach((other) => near.add(other)));
        let area = 0;
        for (const other of near) {
          area += Math.max(0, Math.min(box.x2, other.x2) - Math.max(box.x1, other.x1))
            * Math.max(0, Math.min(box.y2, other.y2) - Math.max(box.y1, other.y1));
        }
        return area;
      }
    };
  }

  // Points along the line of an edge. Cytoscape draws a curve for each control point, and the
  // curves meet halfway between two control points.
  function linePoints(edge) {
    const STEPS = 12;
    const controls = edge.controlPoints() || [];
    const points = [edge.sourceEndpoint()];
    controls.forEach((control, i) => {
      const from = points[points.length - 1];
      const next = controls[i + 1];
      const to = next ? { x: (control.x + next.x) / 2, y: (control.y + next.y) / 2 } : edge.targetEndpoint();
      for (let step = 1; step <= STEPS; step++) {
        const t = step / STEPS;
        const along = (axis) => (1 - t) ** 2 * from[axis] + 2 * t * (1 - t) * control[axis] + t ** 2 * to[axis];
        points.push({ x: along('x'), y: along('y') });
      }
    });
    if (controls.length === 0) {
      points.push(edge.targetEndpoint());
    }
    return points;
  }

  // The point at a part of the length of a line, from 0 (its start) to 1 (its end).
  function pointOnLine(points, part) {
    const lengths = points.slice(1).map((p, i) => Math.hypot(p.x - points[i].x, p.y - points[i].y));
    let rest = part * lengths.reduce((sum, length) => sum + length, 0);
    for (let i = 0; i < lengths.length; i++) {
      if (rest <= lengths[i] && lengths[i] > 0) {
        const t = rest / lengths[i];
        return {
          x: points[i].x + t * (points[i + 1].x - points[i].x),
          y: points[i].y + t * (points[i + 1].y - points[i].y)
        };
      }
      rest -= lengths[i];
    }
    return points[points.length - 1];
  }

  function setPlaceholder(text) {
    const el = document.getElementById('graph-placeholder');
    el.textContent = text || '';
    el.hidden = !text;
  }

  // Shows a message above the graph, and in the dialogs because an open dialog covers the
  // page. No text hides the message. The dialogs can show less than the page does.
  function showMessage(text, isError, dialogText = text) {
    for (const id of ['message-area', 'filter-message', 'jpg-message', 'json-message']) {
      const el = document.getElementById(id);
      const shown = id === 'message-area' ? text : dialogText;
      el.textContent = shown || '';
      el.hidden = !shown;
      el.classList.toggle('info', !isError);
    }
    // The graph area may have changed size; keep clicks and drawing aligned.
    cy.resize();
  }

  function showError(text) {
    showMessage(text, true);
  }

  // A filter is active when one is loaded, works on this machine, and the mode uses it.
  function isFilterActive(graph) {
    return Boolean(graph.filterFileName) && !graph.filterNotAppliedReason && graph.mode !== 'ShowAll';
  }

  function filterMark(graph) {
    if (graph.filterNotAppliedReason) {
      return ' (not applied)';
    }
    return isFilterActive(graph) ? '' : ' (off)';
  }

  function isShowOnlyMode(mode) {
    return mode.startsWith('ShowOnly');
  }

  // Explains a filter result that would otherwise look wrong, or returns ''.
  function filterNotice(graph) {
    if (!isFilterActive(graph) || graph.totalStateCount === 0) {
      return '';
    }
    if (graph.matchedCount === 0) {
      return 'Filter matched 0 states.';
    }
    if (graph.states.length === 0) {
      return isShowOnlyMode(graph.mode)
        ? `Filter matched ${graph.matchedCount} ${graph.matchedCount === 1 ? 'state' : 'states'},`
          + ' but none can be reached from the starting state.'
        : 'Filter matched every state, so all states are hidden.';
    }
    return '';
  }

  // Shows what the user should know about a graph the server just returned.
  function showGraphMessage(graph) {
    if (graph.error) {
      // The file given on the command line could not be loaded.
      showError(graph.error);
    } else {
      // The notices are about the machine, so the Rules view does not show them.
      const notice = isRulesView(graph) ? '' : filterNotice(graph);
      const pageNotices = [
        isRulesView(graph) ? '' : graph.buildNotice,
        isRulesView(graph) ? '' : graph.filterNotAppliedReason,
        // The empty graph area shows this one (see renderGraph); do not repeat it above.
        graph.states.length === 0 ? '' : notice
      ];
      showMessage(pageNotices.filter(Boolean).join(' '), false, notice);
    }
  }

  // "Showing 40 of 40 states · 52 of 52 transitions · 3 matched filter" (PRD requirement 37).
  // The last part appears only while a filter is active.
  function formatStatus(graph) {
    if (isRulesView(graph)) {
      return formatRulesStatus(graph.buildFile);
    }
    if (!graph.modelFileName) {
      return '';
    }
    return `Showing ${graph.visibleStateCount} of ${graph.totalStateCount} states`
      + ` \u00b7 ${graph.visibleTransitionCount} of ${graph.totalTransitionCount} transitions`
      + (isFilterActive(graph) ? ` \u00b7 ${graph.matchedCount} matched filter` : '');
  }

  // Says where a setting comes from when that is not simply the build file, or returns ''.
  function settingSource(setting) {
    if (setting.isCapped) {
      return ' (viewer maximum)';
    }
    return setting.isDefault ? ' (default)' : '';
  }

  // "2 rules · max states 1000 · max depth 50 (default)"
  function formatRulesStatus(buildFile) {
    const count = buildFile.rules.length;
    const limit = (name, setting) => `${name} ${setting.value}${settingSource(setting)}`;
    return [
      `${count} ${count === 1 ? 'rule' : 'rules'}`,
      limit('max states', buildFile.maxStates),
      limit('max depth', buildFile.maxDepth)
    ].join(' \u00b7 ');
  }

  // Whether both graphs have the same states and transitions, so the same layout.
  function hasSameShape(a, b) {
    return a.states.length === b.states.length
      && a.transitions.length === b.transitions.length
      && a.states.every((s, i) => s.id === b.states[i].id)
      && a.transitions.every((t, i) => t.source === b.transitions[i].source
        && t.target === b.transitions[i].target && t.ruleName === b.transitions[i].ruleName);
  }

  // Updates the states already drawn, without a new layout. Used when only the emphasis or
  // the attributes changed, for example between Emphasize and Show all.
  function updateStates(graph) {
    cy.batch(() => {
      for (const s of graph.states) {
        cy.getElementById(s.id).data('state', s).toggleClass('start', s.isStart).toggleClass('match', s.isMatch);
      }
    });
  }

  // Explains an empty graph area.
  function emptyText(graph) {
    if (isRulesView(graph)) {
      return 'This build file has no rules. Choose Add rule.';
    }
    if (!graph.modelFileName) {
      return 'No model loaded. Use Load Model to open a state machine file,'
        + ' or Load Build to open a build file.';
    }
    return filterNotice(graph) || 'The model has no states.';
  }

  function updateViewSwitch(graph) {
    const update = (id, view, hasContent) => {
      const button = document.getElementById(id);
      button.disabled = !hasContent;
      button.setAttribute('aria-pressed', String(hasContent && graph.view === view));
    };
    update('view-rules', 'Rules', Boolean(graph.buildFile));
    update('view-machine', 'Machine', Boolean(graph.modelFileName));
  }

  function renderGraph(graph) {
    const rulesView = isRulesView(graph);
    const keepLayout = !rulesView && currentGraph !== null && !isRulesView(currentGraph)
      && hasSameShape(currentGraph, graph);
    // After an edit, the user stays at the same place. A file that was just loaded is never
    // compared with the one before; see replaceContent.
    const keepViewport = rulesView && currentGraph !== null && isRulesView(currentGraph) && cy.elements().nonempty();
    currentGraph = graph;
    // Before drawing: a message or a panel changes the space the graph has to fit into.
    showGraphMessage(graph);
    updateBuildPanel(graph);
    document.getElementById('menu-build').disabled = !graph.buildFile;
    updateViewSwitch(graph);
    // Filters and saving work on the machine, so not in the Rules view.
    document.getElementById('menu-filter').disabled = rulesView || !graph.modelFileName;
    document.getElementById('menu-save-as').disabled = rulesView || !graph.modelFileName;
    // The full machine can be saved even when the filter hides every state.
    document.getElementById('save-mermaid').disabled = graph.states.length === 0;
    document.getElementById('save-jpg').disabled = graph.states.length === 0;
    document.getElementById('model-file-name').textContent =
      (graph.buildFile ? graph.buildFile.fileName : graph.modelFileName) || '';
    const filterName = document.getElementById('active-filter-name');
    filterName.hidden = rulesView || !graph.filterFileName;
    filterName.textContent = graph.filterFileName
      ? `Filter: ${graph.filterFileName}${filterMark(graph)}`
      : '';
    document.getElementById('build-unsaved-mark').hidden = !graph.hasUnsavedBuildChanges;
    document.getElementById('filter-unsaved-mark').hidden = filterName.hidden || !graph.hasUnsavedFilterChanges;
    document.getElementById('out-of-date-mark').hidden = !graph.isOutOfDate;
    document.getElementById('status-line').textContent = formatStatus(graph);

    if (keepLayout) {
      updateStates(graph);
    } else {
      cy.elements().remove();
      cy.add(rulesView ? toRuleElements(graph.buildFile.rules) : toElements(graph));
    }
    refreshDetailPanel();

    if (cy.elements().empty()) {
      setSizeNoteVisible(false);
      setPlaceholder(emptyText(graph));
      return;
    }

    setPlaceholder('');
    if (rulesView) {
      sizeRules();
      layoutRules();
    } else if (!keepLayout) {
      cy.layout(layoutOptions).run();
      applyEdgeRoutes();
      placeLabels();
    }
    if (!keepViewport) {
      openView();
    }
  }

  // The view of a graph that was just drawn: all of it, or its beginning if it is too large.
  function openView() {
    if (zoomThatFits() >= AUTO_FIT_MIN_ZOOM) {
      fitToScreen();
      return;
    }
    allowZoomThatFits();
    const zoom = AUTO_FIT_MIN_ZOOM;
    const box = cy.elements().boundingBox();
    const first = firstNode();
    cy.viewport({
      zoom,
      pan: {
        x: panWithoutEmptySpace(box.x1 * zoom, box.x2 * zoom, cy.width(),
          cy.width() / 2 - first.position('x') * zoom),
        y: panWithoutEmptySpace(box.y1 * zoom, box.y2 * zoom, cy.height(),
          FIT_PADDING - (first.position('y') - first.outerHeight() / 2) * zoom)
      }
    });
    setSizeNoteVisible(true);
  }

  // Where to put a graph that goes from start to end in one direction. If it fits, in the middle.
  // Otherwise as close to the wanted place as possible without empty space beside the graph.
  function panWithoutEmptySpace(start, end, areaSize, wanted) {
    const atStart = FIT_PADDING - start;
    const atEnd = areaSize - FIT_PADDING - end;
    return atStart <= atEnd ? (atStart + atEnd) / 2 : Math.max(atEnd, Math.min(atStart, wanted));
  }

  // The start state or the first rule. If the start state is hidden, the topmost state, and
  // the leftmost of those.
  function firstNode() {
    const first = cy.nodes('.start, .rule').first();
    return first.nonempty() ? first : cy.nodes().sort((a, b) =>
      a.position('y') - b.position('y') || a.position('x') - b.position('x')).first();
  }

  // The zoom at which the whole graph just fits. Cytoscape's own fit works it out the same way.
  function zoomThatFits() {
    const box = cy.elements().boundingBox();
    return Math.min((cy.width() - 2 * FIT_PADDING) / box.w, (cy.height() - 2 * FIT_PADDING) / box.h);
  }

  // Lets the user zoom out until the whole graph is on screen, however large it is.
  function allowZoomThatFits() {
    const zoom = zoomThatFits();
    // Not above 0 when the graph area is smaller than the padding.
    cy.minZoom(zoom > 0 ? Math.min(MIN_ZOOM, zoom) : MIN_ZOOM);
  }

  function setSizeNoteVisible(visible) {
    document.getElementById('graph-size-note').hidden = !visible;
  }

  // Sizes and centers the view so the whole graph fits, without zooming in past FIT_MAX_ZOOM.
  function fitToScreen() {
    if (cy.elements().empty()) {
      return;
    }
    setSizeNoteVisible(false);
    allowZoomThatFits();
    cy.fit(undefined, FIT_PADDING);
    if (cy.zoom() > FIT_MAX_ZOOM) {
      cy.zoom(FIT_MAX_ZOOM);
      cy.center();
    }
  }

  // Draws the graph once more when drawing has come to rest. Cytoscape draws states from stored
  // pictures. If it has only a small one, it shows that one enlarged, which is blurry, until it
  // has made a better one. When the style of a state changed just before, Cytoscape sometimes
  // does not draw again after that, and the states stay blurry.
  function drawAgainAtRest() {
    if (isDrawingAgain) {
      isDrawingAgain = false;
      return;
    }
    clearTimeout(drawAgainTimer);
    drawAgainTimer = setTimeout(() => {
      isDrawingAgain = true;
      cy.forceRender();
    }, DRAW_AGAIN_DELAY_MS);
  }

  // Below MIN_ZOOM, a very large graph would be too thin to see. This draws its shape again on
  // a canvas of its own, thick enough. Changing Cytoscape's styles instead would also change
  // the size of the graph, and so the fit and saved images.
  function drawFarView() {
    const canvas = document.getElementById('far-view');
    if (cy.zoom() >= MIN_ZOOM || cy.elements().empty()) {
      // Setting the size also clears the canvas.
      if (canvas.width > 0) {
        canvas.width = 0;
      }
      return;
    }
    const ratio = window.devicePixelRatio || 1;
    canvas.width = Math.round(cy.width() * ratio);
    canvas.height = Math.round(cy.height() * ratio);
    const context = canvas.getContext('2d');
    context.scale(ratio, ratio);

    context.lineWidth = FAR_LINE_WIDTH;
    cy.edges().forEach((edge) => {
      const from = edge.source().renderedPosition();
      const to = edge.target().renderedPosition();
      context.strokeStyle = edge.style('line-color');
      context.beginPath();
      context.moveTo(from.x, from.y);
      context.lineTo(to.x, to.y);
      context.stroke();
    });
    // Matches and the selected state last, so that no other state hides them.
    const special = cy.nodes('.match, .selected');
    for (const node of [...cy.nodes().not(special), ...special]) {
      const { x, y } = node.renderedPosition();
      const width = Math.max(FAR_NODE_SIZE, node.renderedOuterWidth());
      const height = Math.max(FAR_NODE_SIZE, node.renderedOuterHeight());
      context.fillStyle = node.style('border-color');
      context.fillRect(x - width / 2, y - height / 2, width, height);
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

  // Shows the initial state and configuration while the Rules view is on screen.
  function updateBuildPanel(graph) {
    const visible = isRulesView(graph);
    if (visible) {
      const { initialState, maxStates, maxDepth, explorationStrategy } = graph.buildFile;
      fillValueList(document.getElementById('build-initial-state'), initialState);
      document.getElementById('build-no-initial-state').hidden = Object.keys(initialState).length > 0;
      fillConfigList(document.getElementById('build-config'), { maxStates, maxDepth, explorationStrategy });
      ruleList.update(graph.buildFile.rules);
    }
    setPanelVisible('build-panel', visible);
  }

  // Like fillValueList, but marks the settings that differ from the file.
  function fillConfigList(listElement, settings) {
    fillValueList(listElement,
      Object.fromEntries(Object.entries(settings).map(([name, setting]) => [name, setting.value])));
    const cells = listElement.querySelectorAll('dd');
    Object.values(settings).forEach((setting, i) => {
      const source = settingSource(setting);
      if (source) {
        const mark = document.createElement('span');
        mark.className = 'value-default';
        mark.textContent = source;
        cells[i].append(mark);
      }
    });
  }

  function setPanelVisible(id, visible) {
    const panel = document.getElementById(id);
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

    setPanelVisible('detail-panel', true);
  }

  function closeDetailPanel() {
    cy.nodes('.selected').removeClass('selected');
    detailStateId = null;
    setPanelVisible('detail-panel', false);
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

  // Runs an action during which the page is not idle; see isIdle.
  async function whileBusy(action) {
    running++;
    try {
      return await action();
    } finally {
      running--;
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

  // Posts a request and returns the new graph. Throws an Error with a message for the user
  // when the server rejects the request or cannot be reached.
  async function postJson(url, body) {
    let response;
    try {
      response = await fetch(url, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(body)
      });
    } catch {
      throw new Error('Could not reach the viewer server. Check that it is still running.');
    }
    if (!response.ok) {
      const result = await response.json().catch(() => null);
      const error = new Error((result && result.error)
        || `The server returned ${response.status} ${response.statusText}`);
      // A refused edit also has its errors one by one, with their inputs.
      error.errors = result && result.errors;
      throw error;
    }
    return response.json();
  }

  async function postFile(url, file) {
    return postJson(url, { fileName: file.name, content: await file.text() });
  }

  // Runs a request that returns a new graph and draws it, or null to change nothing. On an error, shows the message and
  // keeps the current graph. Returns whether it worked. Requests run one at a time in the
  // order they were made, so a click while a file is still loading is not lost.
  function updateGraph(request, beforeRender) {
    const result = whileBusy(() => lastUpdate.then(() => runUpdate(request, beforeRender)));
    lastUpdate = result;
    return result;
  }

  async function runUpdate(request, beforeRender) {
    try {
      const graph = await request();
      if (graph === null) {
        return true;
      }
      if (beforeRender) {
        beforeRender();
      }
      renderGraph(graph);
      return true;
    } catch (err) {
      showError(err.message);
      return false;
    }
  }

  function loadModelFile(file) {
    return loadNewContent('/api/model', file);
  }

  function loadBuildFile(file) {
    return loadNewContent('/api/build-file', file);
  }

  // Builds the loaded build file and shows the machine.
  async function buildMachine() {
    const button = document.getElementById('menu-build');
    const status = document.getElementById('status-line');
    button.disabled = true;
    if (!await mayReplace(() => (currentGraph.keepFilter ? [] : [filterInUse]))) {
      button.disabled = false;
      button.focus();
      return;
    }
    button.textContent = 'Building\u2026';
    status.textContent = 'Building\u2026';
    try {
      await replaceContent(() => postJson('/api/build', {}));
    } finally {
      button.textContent = 'Build';
      button.disabled = !currentGraph.buildFile;
      status.textContent = formatStatus(currentGraph);
    }
  }

  function switchView(view) {
    // Choosing the view on screen must not undo zooming or dragged nodes. This is checked
    // when the request's turn comes, because the ones before it can change the view.
    return replaceContent(async () => (currentGraph.view === view ? null : postJson('/api/view', { view })));
  }

  function loadNewContent(url, file) {
    return replaceContent(() => postFile(url, file), () => { loadCount++; });
  }

  async function createBuildFile() {
    if (await mayReplace(() => [buildFile, filterInUse])) {
      await replaceContent(() => postJson('/api/build-file/new', {}), () => { loadCount++; });
    }
  }

  // Asks about unsaved changes before the user picks a file, and not after.
  async function chooseFile(inputId, command) {
    if (await mayReplace(() => [buildFile, filterInUse])) {
      openFilePicker(inputId, command);
    }
  }

  // The browser opens a picker only shortly after a click, and the save dialog uses up the click.
  function openFilePicker(inputId, command) {
    if (navigator.userActivation && !navigator.userActivation.isActive) {
      showMessage(`The browser needs another click to open a file. Choose ${command} again.`, false);
      return;
    }
    document.getElementById(inputId).click();
  }

  // Runs a request that replaces everything on screen.
  function replaceContent(request, beforeRender = () => {}) {
    // The same state ID in another model is a different state, so do not keep the panel open.
    // Forgetting the graph makes a reloaded model get a fresh layout, undoing dragged states.
    return updateGraph(request, () => {
      beforeRender();
      closeDetailPanel();
      currentGraph = null;
    });
  }

  // Calls onFile with the file the user picks in a hidden file input.
  function onFilePicked(inputId, onFile) {
    const input = document.getElementById(inputId);
    input.addEventListener('change', () => {
      const file = input.files[0];
      // Clear the picker so choosing the same file again (after editing it) still loads it.
      input.value = '';
      if (file) {
        onFile(file);
      }
    });
  }

  // ---- Editing the build file ----

  // Asks the server something that changes nothing. A refusal is a result with errors.
  async function ask(path, body) {
    try {
      return await postJson(path, body);
    } catch (err) {
      if (err.errors) {
        return { errors: err.errors };
      }
      throw err;
    }
  }

  // Sends an edit from a dialog and draws the result. The dialog shows the errors, because it
  // knows their inputs.
  function sendEdit(path, body) {
    return sendChange(`/api/build-file/${path}`, body);
  }

  // Sends a change and draws the result. Returns { errors } if it was refused.
  async function sendChange(url, body) {
    let errors = null;
    await updateGraph(async () => {
      try {
        return await postJson(url, body);
      } catch (err) {
        errors = err.errors || [{ message: err.message, input: null }];
        return null;
      }
    });
    return errors ? { errors } : {};
  }

  // Runs an action on the build file on screen once earlier requests have finished. Does nothing
  // if they changed it, because then the user saw other rules when choosing the action.
  async function withBuildFile(action) {
    const shown = currentGraph.buildFile;
    await lastUpdate;
    if (isRulesView(currentGraph) && currentGraph.buildFile === shown) {
      action(shown);
    }
  }

  const checkVariable = (variable) => ask('/api/build-file/variables/check', variable);
  const writeExpression = (condition) => ask('/api/expressions/write', { condition });
  const readExpression = (text) => ask('/api/expressions/read', { text });

  // A position of null is a new rule. The rectangle of the rule is selected while the editor is open.
  function openRuleEditor(position) {
    return withBuildFile((buildFile) => {
      if (position !== null) {
        cy.getElementById(buildFile.rules[position].id).addClass('selected');
      }
      const editing = position === null ? null : buildFile.rules[position].editing;
      editors.openRuleEditor({
        title: position === null ? 'Add rule' : 'Edit rule',
        rule: editing && editing.rule,
        warnings: editing && editing.nameWarning ? [editing.nameWarning] : [],
        knownVariables: buildFile.editing.knownVariables,
        checkVariable,
        checkRule: (request) => whileBusy(() => ask('/api/build-file/rules/check', { position, ...request })),
        saveRule: (request) => sendEdit(position === null ? 'rules/add' : 'rules/change', { position, ...request }),
        writeExpression,
        readExpression,
        writeAsText: (text, name) => ask('/api/expressions/write-variable-as-text', { text, name }),
        onClosed: () => {
          cy.nodes('.selected').removeClass('selected');
          if (position !== null) {
            ruleList.focusRule(position);
          }
        }
      });
    });
  }

  function confirmDeletingRule(position) {
    return withBuildFile((buildFile) => {
      editors.confirm({
        title: 'Delete rule',
        question: `Delete the rule '${buildFile.rules[position].name}'?`,
        okText: 'Delete',
        onConfirm: () => sendEdit('rules/delete', { position }),
        onClosed: () => ruleList.focusRule(position) || document.getElementById('build-add-rule').focus()
      });
    });
  }

  // Duplicates or moves a rule. Returns whether it was done.
  async function changeRuleOrder(path, body) {
    const shown = currentGraph.buildFile;
    let isSent = false;
    const worked = await updateGraph(() => {
      // As in withBuildFile: a second quick click must not act on another rule.
      isSent = currentGraph.buildFile === shown;
      return isSent ? postJson(`/api/build-file/${path}`, body) : null;
    });
    return worked && isSent;
  }

  function openInitialStateEditor() {
    return withBuildFile((buildFile) => {
      const save = async (path, body) => {
        const { errors } = await sendEdit(`variables/${path}`, body);
        return errors ? { errors } : { variables: currentGraph.buildFile.editing.initialState };
      };
      editors.openDialog({
        title: 'Initial state',
        cancelText: 'Close',
        createContent: () => editors.initialStateEditor({
          variables: buildFile.editing.initialState,
          checkVariable,
          addVariable: (variable) => save('add', variable),
          changeVariable: (change) => save('change', change),
          deleteVariable: (name) => save('delete', { name })
        })
      });
    });
  }

  function openConfigurationEditor() {
    return withBuildFile((buildFile) => {
      let editor;
      editors.openDialog({
        title: 'Configuration',
        createContent: (onChange) => {
          editor = editors.configurationEditor({ configuration: buildFile.editing.configuration, onChange });
          return editor;
        },
        save: () => sendEdit('configuration', editor.read())
      });
    });
  }

  // ---- Filter dialog ----

  // The filter on the Filter screen, or null without one. It starts as the filter in use, and
  // edits change only this copy until the user applies them.
  //   isNew     whether it starts from an empty filter, and not from the one in use
  //   isEdited  whether the user changed its rules
  //   rules     each has its model for the server, and what the list shows. The count is null if
  //             it is not known
  //   savedRules  the rules when they were last saved, as text to compare, or null if the filter in
  //             use already has unsaved changes
  //   saved     the name and content of a save that the server gets to know when the user applies
  let filterDraft = null;

  const getModels = (rules) => rules.map((rule) => rule.model);

  function hasUnsavedDraft() {
    return filterDraft !== null && JSON.stringify(getModels(filterDraft.rules)) !== filterDraft.savedRules;
  }

  function toDraftRule(rule) {
    return {
      model: rule.editing.rule,
      conditionText: rule.editing.conditionText,
      attributes: Object.entries(rule.attributes).map(([name, value]) =>
        [name, formatValue(typeof value === 'string' ? withoutJsonLayout(value) : value).text]),
      count: currentGraph.filterNotAppliedReason ? null : rule.matchCount
    };
  }

  // What the list shows for an attribute that was just edited. A list or an object is shown as
  // text, because that is what the states of the machine get.
  function formatAttribute({ name, value, otherJson }) {
    if (value) {
      return [name, value.kind === 'Text' ? JSON.stringify(value.content) : value.content];
    }
    return [name, isListOrObject(otherJson) ? JSON.stringify(withoutJsonLayout(otherJson)) : otherJson];
  }

  const isListOrObject = (json) => /^\s*[[{]/.test(json);

  // The server sends a list or an object as its text in the file, with the line breaks and
  // spaces between its parts. Leaves these out, so that it always looks the same in the list.
  function withoutJsonLayout(text) {
    if (!isListOrObject(text)) {
      return text;
    }
    try {
      JSON.parse(text);
    } catch {
      return text;
    }
    return text.replace(/("(?:[^"\\]|\\.)*")|\s+/g, '$1');
  }

  // The content of a rule in the list. Everything is inserted as text, never as HTML.
  function createFilterRuleContent(rule) {
    const condition = document.createElement('span');
    condition.className = 'rule-condition';
    condition.textContent = rule.conditionText;
    const count = document.createElement('span');
    count.className = 'rule-count';
    count.textContent = rule.count === null ? 'count unknown'
      : rule.count === 1 ? '1 state' : `${rule.count} states`;
    const main = document.createElement('div');
    main.className = 'rule-main';
    main.append(condition, count);
    if (rule.attributes.length === 0) {
      return [main];
    }
    const line = document.createElement('div');
    line.className = 'rule-attributes';
    line.textContent = rule.attributes.map(([name, text]) => `${name}=${text}`).join(', ');
    return [main, line];
  }

  function showFilterRules() {
    const rules = filterDraft && filterDraft.rules;
    document.getElementById('filter-rules-section').hidden = !rules;
    document.getElementById('filter-no-rules').hidden = !rules || rules.length > 0;
    filterRuleList.update(rules || []);
  }

  // Makes the dialog show the filter file, rules and display mode that are in use now.
  function syncFilterDialog() {
    const rules = (currentGraph.filterRules || []).map(toDraftRule);
    filterDraft = currentGraph.filterFileName
      ? {
        fileName: currentGraph.filterFileName,
        isNew: false,
        isEdited: false,
        rules,
        savedRules: currentGraph.hasUnsavedFilterChanges ? null : JSON.stringify(getModels(rules)),
        saved: null
      }
      : null;
    showFilterDraft(currentGraph.mode);
  }

  function showFilterName() {
    document.getElementById('filter-file-name').textContent =
      filterDraft ? filterDraft.fileName : 'No filter loaded';
    document.getElementById('filter-edits-mark').hidden = !hasUnsavedDraft();
  }

  function showFilterDraft(mode) {
    const hasFilter = filterDraft !== null;
    showFilterName();
    document.getElementById('filter-clear').disabled = !hasFilter;
    document.getElementById('filter-save').disabled = !hasFilter;
    document.getElementById('filter-keep').checked = currentGraph.keepFilter;
    showFilterRules();

    // 'ShowOnly' is the dialog's choice that has sub-options, not a mode of its own.
    const showOnly = isShowOnlyMode(mode);
    const choice = showOnly ? 'ShowOnly' : mode;
    const subChoice = showOnly ? mode : 'ShowOnlyAllPaths';
    for (const radio of document.querySelectorAll('#filter-modes input[name="mode"]')) {
      radio.disabled = !hasFilter;
      radio.checked = radio.value === choice;
    }
    for (const radio of document.querySelectorAll('#filter-modes input[name="show-only"]')) {
      radio.checked = radio.value === subChoice;
    }
    updateShowOnlyOptions();
  }

  function checkedValue(name) {
    return document.querySelector(`#filter-modes input[name="${name}"]:checked`).value;
  }

  // The sub-options can be used only while "Show only filtered items" is selected.
  function updateShowOnlyOptions() {
    const enabled = filterDraft !== null && checkedValue('mode') === 'ShowOnly';
    for (const radio of document.querySelectorAll('#filter-modes input[name="show-only"]')) {
      radio.disabled = !enabled;
    }
  }

  // Removes an older message, for example from loading a model, but still says why the filter in
  // use is not applied.
  function resetFilterMessage() {
    const message = document.getElementById('filter-message');
    message.textContent = currentGraph.filterNotAppliedReason || '';
    message.hidden = !currentGraph.filterNotAppliedReason;
    message.classList.add('info');
  }

  function openFilterDialog() {
    syncFilterDialog();
    resetFilterMessage();
    document.getElementById('filter-dialog').showModal();
  }

  function closeFilterDialog() {
    document.getElementById('filter-dialog').close();
  }

  // For Cancel: returns whether the edits on the screen may be lost. Asks only if there are any.
  function mayDiscardFilterEdits() {
    if (filterDraft === null || !filterDraft.isEdited) {
      return Promise.resolve(true);
    }
    return new Promise((resolve) => {
      let isConfirmed = false;
      editors.confirm({
        title: 'Discard changes',
        question: `Discard the changes to the filter '${filterDraft.fileName}'?`,
        okText: 'Discard',
        cancelText: 'Keep editing',
        onConfirm: async () => {
          isConfirmed = true;
          return {};
        },
        onClosed: () => resolve(isConfirmed)
      });
    });
  }

  async function cancelFilterDialog() {
    if (await mayDiscardFilterEdits()) {
      closeFilterDialog();
    }
  }

  async function chooseFilterFile() {
    if (await mayReplace(() => [filterOnScreen])) {
      openFilePicker('filter-file-input', 'Choose file');
    }
  }

  async function loadFilterFile(file) {
    if (await updateGraph(() => postFile('/api/filter', file))) {
      syncFilterDialog();
    }
  }

  async function clearFilter() {
    if (!await mayReplace(() => [filterOnScreen])) {
      return;
    }
    // A new filter that was never applied is only on the screen.
    if (!currentGraph.filterFileName || await updateGraph(() => postJson('/api/filter/clear', {}))) {
      syncFilterDialog();
    }
  }

  async function startNewFilter() {
    if (!await mayReplace(() => [filterOnScreen])) {
      return;
    }
    filterDraft = {
      fileName: 'new-filter.json', isNew: true, isEdited: false, rules: [], savedRules: '[]', saved: null
    };
    resetFilterMessage();
    // A first filter starts as Emphasize, as a loaded one does.
    showFilterDraft(currentGraph.filterFileName ? currentGraph.mode : 'Emphasize');
    document.getElementById('filter-add-rule').focus();
  }

  // Changes the rules on the screen only.
  function editFilterRules(edit) {
    edit(filterDraft.rules);
    filterDraft.isEdited = true;
    resetFilterMessage();
    showFilterName();
    showFilterRules();
  }

  // A position of null is a new rule.
  function openFilterRuleEditor(position) {
    const { isNew, rules } = filterDraft;
    const forRule = (errors) => errors && [
      ...editors.tools.errorsAt(errors, 'rules[0]'), ...editors.tools.errorsOutside(errors, ['rules[0]'])];
    editors.openFilterRuleEditor({
      title: position === null ? 'Add filter rule' : 'Edit filter rule',
      rule: position === null ? null : rules[position].model,
      variables: currentGraph.filterVariables,
      writeExpression,
      readExpression,
      checkRule: async (rule) => {
        const { errors, warnings } = await whileBusy(() => ask('/api/filter/check', { isNew, rules: [rule] }));
        return { errors: forRule(errors), warnings: forRule(warnings) };
      },
      saveRule: async (rule, isEdited) => {
        if (!isEdited) {
          return {};
        }
        const { errors, description } = await writeExpression(rule.condition);
        if (errors) {
          return { errors };
        }
        const edited = {
          model: rule, conditionText: description, attributes: rule.attributes.map(formatAttribute), count: null
        };
        editFilterRules((list) => list.splice(position === null ? list.length : position, 1, edited));
        return {};
      },
      onClosed: () => position !== null && filterRuleList.focusRule(position)
    });
  }

  function deleteFilterRule(position) {
    editFilterRules((rules) => rules.splice(position, 1));
    if (!filterRuleList.focusRule(position)) {
      document.getElementById('filter-add-rule').focus();
    }
  }

  async function applyFilterRules(mode) {
    const { isNew, rules, saved } = filterDraft;
    try {
      return await postJson('/api/filter/apply', { isNew, rules: getModels(rules), mode, saved });
    } catch (err) {
      // Says which rule each error belongs to.
      if (err.errors) {
        err.message = err.errors.map(({ message, input }) => {
          const rule = /^rules\[(\d+)\]/.exec(input || '');
          return rule ? `Rule ${Number(rule[1]) + 1}: ${message}` : message;
        }).join(' ');
      }
      throw err;
    }
  }

  async function applyFilter() {
    const choice = checkedValue('mode');
    const mode = choice === 'ShowOnly' ? checkedValue('show-only') : choice;
    // A filter that is still loading can change the current mode.
    await lastUpdate;
    const hasNewRules = filterDraft !== null && (filterDraft.isNew || filterDraft.isEdited);
    const isDone = hasNewRules
      ? await updateGraph(() => applyFilterRules(mode))
      : mode === currentGraph.mode || await updateGraph(() => postJson('/api/mode', { mode }));
    if (isDone) {
      closeFilterDialog();
    }
  }

  // Used at once, and not with Apply, because it is about later builds and not about this filter.
  async function changeKeepFilter() {
    const box = document.getElementById('filter-keep');
    if (await updateGraph(() => postJson('/api/filter/keep', { keep: box.checked }))) {
      resetFilterMessage();
    }
    box.checked = currentGraph.keepFilter;
  }

  // ---- Saving ----

  function setSaveMenuOpen(open) {
    document.getElementById('save-as-items').hidden = !open;
    document.getElementById('menu-save-as').setAttribute('aria-expanded', String(open));
  }

  function toggleSaveMenu() {
    setSaveMenuOpen(document.getElementById('save-as-items').hidden);
  }

  // Saves a file as saveFileAs does. Returns false if the user cancels.
  async function saveFile(type, suggestedName, getBlob) {
    return await saveFileAs(type, suggestedName, getBlob) !== null;
  }

  // Asks where to save, then saves what getBlob returns. Returns the name that the user chose, or
  // null if the user cancels. Browsers without a save dialog for pages (Firefox, Safari) download
  // the file instead, and do not report its name: then it is the suggested one.
  async function saveFileAs(type, suggestedName, getBlob) {
    if (!window.showSaveFilePicker) {
      downloadBlob(await getBlob(), suggestedName);
      return suggestedName;
    }

    let file;
    try {
      file = await window.showSaveFilePicker({
        id: 'statemaker-save',
        suggestedName,
        types: [{ description: type.description, accept: { [type.mime]: type.extensions } }]
      });
    } catch (err) {
      if (err.name === 'AbortError') {
        return null;
      }
      throw err;
    }

    const blob = await getBlob();
    const writable = await file.createWritable();
    await writable.write(blob);
    // An existing file is only replaced here, once everything has been written.
    await writable.close();
    return file.name;
  }

  function downloadBlob(blob, fileName) {
    const link = document.createElement('a');
    link.href = URL.createObjectURL(blob);
    link.download = fileName;
    link.click();
    // The browser needs the URL until the download has started.
    setTimeout(() => URL.revokeObjectURL(link.href), 60000);
  }

  async function fetchExport(url, options) {
    const response = await fetch(url, options);
    if (!response.ok) {
      const result = await response.json().catch(() => null);
      throw new Error((result && result.error) || `the server returned ${response.status}`);
    }
    return response;
  }

  // Saves a file that the server creates, under the name the server suggests. Returns false if
  // the user cancels.
  async function saveExport(type, url) {
    const response = await fetchExport(url);
    // The server always sends the name in this form, which allows any character.
    const [, name] = response.headers.get('Content-Disposition').match(/filename\*=UTF-8''([^;]+)/);
    const blob = await response.blob();
    return saveFile(type, decodeURIComponent(name), () => blob);
  }

  // ---- Saving build files and filters ----

  // A file that can have unsaved changes:
  //   kind        what the question calls it
  //   getName()
  //   isUnsaved()
  //   save()      returns whether it was saved, which is false if the user cancels. Throws if it fails
  const buildFile = {
    kind: 'build file',
    getName: () => currentGraph.buildFile.fileName,
    isUnsaved: () => currentGraph.hasUnsavedBuildChanges,
    save: saveBuildFile
  };
  const filterInUse = {
    kind: 'filter',
    getName: () => currentGraph.filterFileName,
    isUnsaved: () => currentGraph.hasUnsavedFilterChanges,
    save: saveFilterInUse
  };
  const filterOnScreen = {
    kind: 'filter',
    getName: () => filterDraft.fileName,
    isUnsaved: hasUnsavedDraft,
    save: saveFilterDraft
  };

  // Returns whether an action may replace the files that getFiles returns. Asks about each one with
  // unsaved changes. Earlier requests finish first, because they can change what is unsaved.
  async function mayReplace(getFiles) {
    await lastUpdate;
    for (const file of getFiles().filter(({ isUnsaved }) => isUnsaved())) {
      const mayGoOn = await editors.askToSave({
        question: `The ${file.kind} '${file.getName()}' has unsaved changes. Save them first?`,
        onSave: () => whileBusy(file.save)
      });
      if (!mayGoOn) {
        return false;
      }
    }
    return true;
  }

  // Saves the JSON of a response. Returns what was saved, or null if the user cancels.
  async function saveJsonFile(type, suggestedName, response) {
    const blob = await response.blob();
    const fileName = await saveFileAs(type, suggestedName, () => blob);
    return fileName === null ? null : { fileName, content: await blob.text() };
  }

  async function recordSave(url, saved) {
    const { errors } = await sendChange(url, saved);
    if (errors) {
      throw new Error(errors[0].message);
    }
  }

  async function saveBuildFile() {
    await lastUpdate;
    const loaded = loadCount;
    const { fileName } = currentGraph.buildFile;
    const saved = await saveJsonFile(BUILD_FILE, fileName, await fetchExport('/api/build-file/json'));
    if (saved && loaded === loadCount) {
      await recordSave('/api/build-file/saved', saved);
    }
    return saved !== null;
  }

  async function saveFilterRules(fileName, isNew, rules) {
    return saveJsonFile(FILTER_FILE, fileName, await fetchExport('/api/filter/json', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ isNew, rules })
    }));
  }

  async function saveFilterInUse() {
    const rules = currentGraph.filterRules.map((rule) => rule.editing.rule);
    const saved = await saveFilterRules(currentGraph.filterFileName, false, rules);
    if (saved) {
      await recordSave('/api/filter/saved', saved);
    }
    return saved !== null;
  }

  // Saves the filter on the Filter screen, without applying it.
  async function saveFilterDraft() {
    const draft = filterDraft;
    const isInUse = !draft.isNew && !draft.isEdited;
    const rules = getModels(draft.rules);
    const saved = await saveFilterRules(draft.fileName, draft.isNew, rules);
    if (!saved) {
      return false;
    }
    if (isInUse) {
      await recordSave('/api/filter/saved', saved);
    } else {
      draft.saved = saved;
    }
    draft.fileName = saved.fileName;
    draft.savedRules = JSON.stringify(rules);
    showFilterName();
    return true;
  }

  // Runs a save from its own button. The messages about earlier problems go away when it is done.
  async function saveFromButton(id, file, onSaved) {
    const button = document.getElementById(id);
    button.disabled = true;
    try {
      if (await file.save()) {
        onSaved();
      }
    } catch (err) {
      showError(`Could not save the ${file.kind}: ${err.message}`);
    } finally {
      button.disabled = false;
      button.focus();
    }
  }

  // The browser shows its own warning, and only after the user has done something on the page.
  function warnBeforeClosing(event) {
    const isEditing = document.getElementById('filter-dialog').open && hasUnsavedDraft();
    if (isEditing || (currentGraph && (buildFile.isUnsaved() || filterInUse.isUnsaved()))) {
      event.preventDefault();
    }
  }

  // ---- Save As: state machines and images ----

  async function saveMermaid() {
    setSaveMenuOpen(false);
    try {
      if (await saveExport(MERMAID_FILE, '/api/export/mermaid')) {
        showGraphMessage(currentGraph);
      }
    } catch (err) {
      showError(`Could not save the Mermaid file: ${err.message}`);
    }
  }

  // Saves the full machine, or asks what to save when a filter is active.
  function startJsonSave() {
    setSaveMenuOpen(false);
    if (!isFilterActive(currentGraph)) {
      whileBusy(() => saveJson('full'));
      return;
    }
    document.querySelector('#json-scope input[value="full"]').checked = true;
    document.querySelector('#json-scope input[value="visible"]').disabled = currentGraph.states.length === 0;
    document.getElementById('json-message').hidden = true;
    document.getElementById('json-dialog').showModal();
  }

  function closeJsonDialog() {
    document.getElementById('json-dialog').close();
  }

  async function saveJson(scope) {
    const button = document.getElementById('json-save');
    button.disabled = true;
    try {
      if (await saveExport(JSON_FILE, `/api/export/json?scope=${scope}`)) {
        closeJsonDialog();
        showGraphMessage(currentGraph);
      }
    } catch (err) {
      showError(`Could not save the state machine: ${err.message}`);
    } finally {
      button.disabled = false;
    }
  }

  function openJpgDialog() {
    setSaveMenuOpen(false);
    // Each save starts with the default, and not with the scale of the one before.
    document.querySelector('#jpg-scale input[value="2"]').checked = true;
    document.getElementById('jpg-message').hidden = true;
    document.getElementById('jpg-dialog').showModal();
  }

  function closeJpgDialog() {
    document.getElementById('jpg-dialog').close();
  }

  function tooLargeError(scale) {
    return new Error(`The graph is too large to save at ${scale}\u00d7.`
      + (scale > 1 ? ' Choose a smaller scale.' : ' Use a filter to show fewer states, or save as Mermaid.'));
  }

  function isJpgTooLarge(scale) {
    const box = cy.elements().boundingBox();
    const width = box.w * scale;
    const height = box.h * scale;
    return Math.max(width, height) > MAX_IMAGE_SIDE || width * height > MAX_IMAGE_PIXELS;
  }

  function showJpgError(err) {
    showError(`Could not save the JPG: ${err.message}`);
  }

  // Draws the whole graph as a JPG, without the outline of the selected state.
  function drawJpg(scale) {
    const selected = cy.nodes('.selected');
    selected.removeClass('selected');
    try {
      const blob = cy.jpg({ full: true, scale, bg: '#ffffff', output: 'blob' });
      if (!blob || blob.size === 0) {
        throw tooLargeError(scale);
      }
      return blob;
    } finally {
      selected.addClass('selected');
    }
  }

  async function saveJpg() {
    const button = document.getElementById('jpg-save');
    const scale = Number(document.querySelector('#jpg-scale input:checked').value);
    // Checked first, so that the user is not asked for a location that cannot be used.
    if (isJpgTooLarge(scale)) {
      showJpgError(tooLargeError(scale));
      return;
    }
    button.disabled = true;
    try {
      // For example machine.jpg for machine.json.
      const suggestedName = currentGraph.modelFileName.replace(/\.[^.]*$/, '') + JPG_FILE.extensions[0];
      const saved = await saveFile(JPG_FILE, suggestedName, async () => {
        // Drawing a large graph takes seconds and blocks the page; let the label show first.
        button.textContent = 'Saving\u2026';
        await new Promise((resolve) => setTimeout(resolve, 50));
        return drawJpg(scale);
      });
      if (saved) {
        closeJpgDialog();
        showGraphMessage(currentGraph);
        // The server does not see JPG files, so its log cannot show them.
        console.info(`Saved a JPG at ${scale}\u00d7. Suggested name: '${suggestedName}'.`);
      }
    } catch (err) {
      showJpgError(err);
      console.error('Could not save the JPG:', err);
    } finally {
      button.textContent = 'Save\u2026';
      button.disabled = false;
    }
  }

  // ---- Test hook ----

  // Whether nothing is running and everything is drawn. The first graph counts as running from
  // the start. Cytoscape draws in the next animation frame, and has no public way to ask whether
  // one is due; check requestedFrame when updating the library.
  function isIdle() {
    return running === 0 && !cy.renderer().requestedFrame;
  }

  // Whether a node or arrow can be seen at all.
  function isDrawn(ele) {
    return ele.visible() && ele.numericStyle('opacity') > 0;
  }

  function isColor(ele, property, [r, g, b]) {
    return ele.style(property).replace(/\s/g, '') === `rgb(${r},${g},${b})`;
  }

  // The text of the label on screen, without the line breaks that addLineBreaks allows.
  function drawnLabel(ele) {
    return ele.style('label').replace(/\u200b/g, '');
  }

  // The center and the size of an arrow's label on the page.
  function drawnLabelBox(edge, area) {
    const box = edge.renderedBoundingBox(LABEL_ONLY);
    return { edgeId: edge.id(), x: area.left + (box.x1 + box.x2) / 2, y: area.top + (box.y1 + box.y2) / 2, width: box.w, height: box.h };
  }

  // Returns what is drawn, for UI tests; the page itself does not use it. Everything comes from
  // the drawn elements and their styles, and not from the server's answer or from CSS classes,
  // so that tests can find drawing faults. Returns only copies, so a caller cannot change the page.
  // Positions and sizes are in CSS pixels on the page, so that a test can click them.
  function getDrawnGraph() {
    const area = cy.container().getBoundingClientRect();
    const nodes = cy.nodes().filter(isDrawn).map((n) => {
      const center = n.renderedPosition();
      const isRule = n.style('shape') === 'rectangle';
      const hasBlueBorder = isColor(n, 'border-color', [9, 105, 218]);
      const hasBlueRing = n.numericStyle('outline-width') > 0 && isColor(n, 'outline-color', [9, 105, 218]);
      return {
        id: n.id(),
        kind: isRule ? 'rule' : 'state',
        label: drawnLabel(n),
        // The center of the node.
        x: area.left + center.x,
        y: area.top + center.y,
        width: n.renderedOuterWidth(),
        height: n.renderedOuterHeight(),
        // The starting state has the thickest border.
        isStart: !isRule && n.numericStyle('border-width') >= 4,
        // The two signs of a match are separate, so that a test can see when one is missing.
        hasRedBorder: isColor(n, 'border-color', [255, 0, 0]),
        hasBoldLabel: n.style('font-weight') === 'bold',
        // A selected match keeps its red border and gets a blue ring around it.
        isSelected: hasBlueBorder || hasBlueRing
      };
    });
    const edges = cy.edges().filter(isDrawn).map((e) => ({
      id: e.id(),
      source: e.source().id(),
      target: e.target().id(),
      label: drawnLabel(e)
    }));
    const labels = cy.edges().filter((e) => isDrawn(e) && drawnLabel(e)).map((e) => drawnLabelBox(e, area));
    const pan = cy.pan();
    return { nodes, edges, labels, view: { zoom: cy.zoom(), panX: pan.x, panY: pan.y, isIdle: isIdle() } };
  }

  function init() {
    cy = cytoscape({
      container: document.getElementById('cy'),
      style: graphStyle,
      elements: [],
      minZoom: MIN_ZOOM,
      maxZoom: 5,
      boxSelectionEnabled: false,
      // The viewer tracks the selected state itself (the "selected" class), so Cytoscape's
      // own selection is turned off.
      autounselectify: true
    });

    // After each time that Cytoscape has drawn.
    cy.on('render', drawFarView);
    cy.on('render', drawAgainAtRest);
    cy.on('dragfree', 'node', placeLabels);

    const onClick = (id, handler) => document.getElementById(id).addEventListener('click', handler);
    onClick('menu-load-model', () => chooseFile('model-file-input', 'Load Model'));
    onFilePicked('model-file-input', loadModelFile);

    onClick('menu-new-build', createBuildFile);
    onClick('menu-load-build', () => chooseFile('build-file-input', 'Load Build'));
    onFilePicked('build-file-input', loadBuildFile);
    onClick('menu-build', buildMachine);
    onClick('view-rules', () => switchView('Rules'));
    onClick('view-machine', () => switchView('Machine'));

    ruleList = editors.ruleList({
      onEdit: openRuleEditor,
      onDuplicate: (position) => changeRuleOrder('rules/duplicate', { position }),
      onDelete: confirmDeletingRule,
      onMove: (position, newPosition) => changeRuleOrder('rules/move', { position, newPosition })
    });
    document.getElementById('build-rules').append(ruleList.element);
    onClick('build-save', () => whileBusy(
      () => saveFromButton('build-save', buildFile, () => showGraphMessage(currentGraph))));
    onClick('build-add-rule', () => openRuleEditor(null));
    onClick('build-edit-initial-state', openInitialStateEditor);
    onClick('build-edit-config', openConfigurationEditor);

    onClick('menu-filter', openFilterDialog);
    filterRuleList = editors.ruleList({
      list: document.getElementById('filter-rules'),
      hasIcons: true,
      createContent: createFilterRuleContent,
      getLabel: (_, index) => `rule ${index + 1}`,
      onEdit: openFilterRuleEditor,
      onDuplicate: (position) => editFilterRules((rules) => rules.splice(position + 1, 0, rules[position])),
      onDelete: deleteFilterRule,
      onMove: (from, to) => editFilterRules((rules) => rules.splice(to, 0, ...rules.splice(from, 1)))
    });
    onClick('filter-new', startNewFilter);
    onClick('filter-choose', chooseFilterFile);
    onClick('filter-add-rule', () => openFilterRuleEditor(null));
    onFilePicked('filter-file-input', loadFilterFile);
    onClick('filter-clear', clearFilter);
    onClick('filter-save', () => whileBusy(() => saveFromButton('filter-save', filterOnScreen, resetFilterMessage)));
    onClick('filter-cancel', cancelFilterDialog);
    onClick('filter-apply', applyFilter);
    document.getElementById('filter-keep').addEventListener('change', changeKeepFilter);
    // Escape does the same as Cancel. Closing the file picker sends this event too, from its input.
    document.getElementById('filter-dialog').addEventListener('cancel', (event) => {
      if (event.target === event.currentTarget) {
        event.preventDefault();
        cancelFilterDialog();
      }
    });
    document.getElementById('filter-modes').addEventListener('change', updateShowOnlyOptions);

    onClick('menu-save-as', toggleSaveMenu);
    onClick('save-mermaid', () => whileBusy(saveMermaid));
    onClick('save-jpg', openJpgDialog);
    onClick('save-json', startJsonSave);
    onClick('json-cancel', closeJsonDialog);
    onClick('json-save', () => whileBusy(
      () => saveJson(document.querySelector('#json-scope input:checked').value)));
    onClick('jpg-cancel', closeJpgDialog);
    onClick('jpg-save', () => whileBusy(saveJpg));
    // The Save As menu closes on Escape and on a click anywhere else.
    document.addEventListener('pointerdown', (event) => {
      if (!event.target.closest('.menu-dropdown')) {
        setSaveMenuOpen(false);
      }
    }, true);
    document.addEventListener('keydown', (event) => {
      if (event.key === 'Escape') {
        setSaveMenuOpen(false);
      }
    });

    // Clicking a state selects it. Clicking it again, or anywhere outside a state, deselects.
    // Dragging to pan is not a tap, so it keeps the selection.
    cy.on('tap', (event) => {
      const isNode = event.target !== cy && event.target.isNode();
      if (isNode && event.target.hasClass('rule')) {
        openRuleEditor(currentGraph.buildFile.rules.findIndex((rule) => rule.id === event.target.id()));
        return;
      }
      if (isNode && event.target.id() !== detailStateId) {
        showStateDetails(event.target);
      } else {
        closeDetailPanel();
      }
    });
    onClick('detail-close', closeDetailPanel);
    onClick('zoom-in', () => zoomBy(ZOOM_STEP));
    onClick('zoom-out', () => zoomBy(1 / ZOOM_STEP));
    onClick('zoom-fit', fitToScreen);

    window.addEventListener('beforeunload', warnBeforeClosing);

    window.stateMakerViewer = Object.freeze({ getDrawnGraph });
    whileBusy(loadGraph);
  }

  document.addEventListener('DOMContentLoaded', init);
})();
