# Navigator Roadmap

Planned features for the 3D Deep Structure Navigator (`DeepStructureControl`).

---

## 1. Proportional Edge Heights

**Status:** Planned

Edge length (the vertical connector between parent and child nodes) should be proportional to the height of the upper node to which the edge connects. Currently edges use a fixed `HierarchySpacing` regardless of node size; taller nodes should produce longer edges, shorter nodes shorter edges.

**Affected area:** `DeepStructureControl.RenderNode` — edge Y-coordinates and `HierarchySpacing` calculation.

---

## 2. "Auto Complete" Context Menu Option on Timeline Elements

**Status:** Planned

The timeline element pop-up menu (which already has an option to apply defaults to the clicked node) should have an additional option: **"Auto Complete"** — which completes the subtree along all edges originating from the clicked node, populating children according to the current genre/formal-module defaults.

**Affected area:** `TimelineNodeControl` context menu, `StructuralTimelineViewModel` or `StructuralTimelineControl` — tree completion logic.

---

## 3. Realization Preference Propagation

**Status:** Planned

When a user selects a Realization Preference (the `RealizationHint` property) in a chant-level node editor (ChantUnitEditorDialog, PhraseEditorDialog, WordEditorDialog), the selection should **propagate downward** through all descendants:

- Walk every child, and each child's children, recursively.
- Set each descendant's `RealizationHint` to the selected value.
- **Stop propagating along a given branch** when a node already has a non-default `RealizationHint` set (i.e., it was explicitly configured by the user). That node and its subtree are left untouched.

This gives the user coarse-grained control at the top level while preserving fine-grained overrides deeper in the tree.

**Affected area:** `ChantTimelineNode` (add a `PropagateRealizationHint` method), editor dialog OK handlers.

---

*Last updated: 2025-06-13*
