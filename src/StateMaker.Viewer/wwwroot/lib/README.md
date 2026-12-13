# Third-party browser libraries

Local copies so the viewer works offline. All are MIT licensed.

| File | Package | Version | License |
|------|---------|---------|---------|
| `cytoscape.min.js` | [cytoscape](https://github.com/cytoscape/cytoscape.js) | 3.35.1 | [LICENSE-cytoscape.txt](LICENSE-cytoscape.txt) |
| `cytoscape-dagre.js` | [cytoscape-dagre](https://github.com/cytoscape/cytoscape.js-dagre) | 4.1.0 | [LICENSE-cytoscape-dagre.txt](LICENSE-cytoscape-dagre.txt) |
| (bundled in `cytoscape-dagre.js`) | [@dagrejs/dagre](https://github.com/dagrejs/dagre) | 3.x | [LICENSE-dagre.txt](LICENSE-dagre.txt) |

cytoscape-dagre 4.x bundles dagre, so no separate `dagre.min.js` is needed.
`cytoscape-dagre.js` registers itself with `window.cytoscape` when loaded after `cytoscape.min.js`.
