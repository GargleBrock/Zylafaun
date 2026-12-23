# Two-Sided Counterpoint Tree — the structural shape for CF + composed voices

**Status:** BUILT 2026-07-01 (design locked earlier the same day). Supersedes the flat
form-tree that `Services/Composing/FormTreeBuilder.cs` builds AS THE STRUCTURE (that builder
is retained only as the internal phrase partition used to fill free-voice leaves). Now live:
`Services/Composing/TwoSidedTreeBuilder.cs` builds the tree; `CantusFirmusPiece.StructureTree`
carries it; Inspector btn 3 raises it; MainWindow pushes it to the Navigator via the
`CompositionFormTreeRoot` adapter. Tests in `CantusFirmusPieceComposerTests` assert the
two-sided shape, the CF-side Unit→Phrase→Word depth, and contiguous tiling.

**Update 2026-07-02:** the composed side now carries its own **Phrase level** — one node per
span the free voice was commissioned over (the form-leaf partition, i.e. **generation
provenance**, never analysis of the realized surface, which IDIOM_FORM_SURFACE_MODEL §0
forbids) — with the note leaves seated beneath. First slice of the larger-temporal-structure
work (representation only; phrase-level generative contracts — drive-to-cadence, join type —
are the next, separate step). Today the phrase spans coincide with the CF's phrase runs
because the naive caller is commissioned leaf-by-leaf; the division belongs to the composed
side and is free to diverge later (dovetailed joins crossing the CF's cadence — the
Palestrina seamless join is the standing case for why the divisions must remain separate).

**RESHAPED 2026-12-20 (D597). Section 1's picture no longer holds.** The given melody is not
a lateral branch in front of the voices any more: it is the TRUNK. The voices are generated
from it, so they grow from it.

```
        voice   voice   voice   voice      (each its own lateral tree, behind)
           \      |       |      /
     [1] [2] [3] ... the sections cut from the Cantus ... [15]
                         |
                      the Cantus           (on the root's own plane; a colour of its own)
                         |
                        root  ---------- a fixed voice that already stood in the score
```

The root stays a junction. The plan of the sections is recorded on the Cantus, the voices'
parent. A cantus firmus that keeps its own phrases keeps its units, phrases and words on the
trunk. The voices are still not divided section by section: the link between a voice's phrase
and its section is the phrase's own record. One file knows the shape,
`Services/Composing/CantusTrunk.cs`; `TwoSidedTreeBuilder` builds it. A piece saved before that
day keeps the two-sided tree it was saved with. What follows is the record as first locked.

**RESHAPED AGAIN 2026-12-23 (D597 first amendment, on trial). A voice made from the Cantus has
no node of its own; each of its phrases stands on the section it was made from.** So a phrase's
parent is what the phrase was made from, and no link runs across the tree.

```
     Alto 1  Soprano 1  Tenor 1  Bass 1     Alto 2  Soprano 2  Tenor 2  Bass 2     (each voice
          \      |        |      /               \      |        |      /           in a plane
           ----- Section 1 -----                  ----- Section 2 -----             of its own)
                        \                          /
                         ------ the Cantus -------      (holds each voice's name, role,
                                    |                    range and place: its Voices list)
                                   root  ---------- a fixed voice that already stood in the
                                                    score, on a node of its own
```

`Services/Composing/TreeVoice.cs` is one voice of a tree, however that tree holds it: its phrases
in time order, its name and role, its range and place. `CantusTrunk.VoicesOf` gives them for all
three shapes: this one, the one of 20 to 23 December (a node for each voice on the Cantus), and
a tree without a Cantus (the voices on the root). A phrase covers its section; one whose last
note is held past the section ends with that note, and the voice's next phrase begins there. A
voice silent through a whole section has no phrase on it. In depth, the root, the Cantus and
its sections stand under the middle of the voices made from the Cantus (second amendment, the
same day). The root, the Cantus and the sections are the ROOT TREE; its TOP is where the first
lateral branches begin, and the voices' phrases stand 1.5 times as far above it as the other
levels stand apart (third amendment, the same day).

**Orientation (CORRECTED 2026-07-02, adopted consistently):** the tree stands like a plant:
the **root is at the BOTTOM** (most abstract), the **leaves/surface are at the TOP** (most
concrete); derivation grows **upward** (root → surface). "Above" a node = closer to the
surface; "below" = closer to the root. A terminal node has "nothing above it." (An earlier
version of this file recorded the opposite — root above, surface below — which repeatedly
seeded inversions in discussion. That wording is retired.)

---

## 0. What this replaces, and why

The first composition (ISS-084) built a **single tree**: root → flat phrase-run leaves read
from the CF, with the free voice **collapsed** into the CF's division (seated as shared-
division surface, no tree node of its own). Inspected in the Navigator, it shows root +
phrases on one spine, **no lateral branch** — both voices in one tree. That is the degenerate
monody shape and violates the general-multi-voice invariant (IDIOM_FORM_SURFACE_MODEL §3.5.1):
two voices that cannot share a division are **two lateral trees**, mutually aware.

**No universal central spine here.** A voice-neutral generative *form* spine (root → sections
→ phrases, both voices as branches of it) is right for **classical** music, where the
generative tree IS the backbone — and possibly some other idioms. It is **not** right for
chant: ModalChant is not built on that generative spine, so imposing one would fabricate a
structure the idiom does not have. This document is the **chant-CF + counterpoint** shape,
not the universal one.

---

## 1. The shape (locked)

```
              CF SIDE               COMPOSED SIDE
       given-melody lateral      composed-voices lateral
       tree                      tree(s)
       = the chant asset's       = ONE free-voice lateral tree now,
         OWN ModalChant            with its OWN Phrase level (one node
         generator tree            per commissioned span) carrying the
         (Suite → Units →          note leaves; N voices later, EACH
          Phrases → Words),        its own lateral tree, each fitted
         imported WHOLE from       to the given side.
         Recipe.Suite,
         INVIOLABLE / source
         of truth.
                        \        /
                         \      /
                         root  (junction only — carries NO phrase/section content)
```
*(Diagram drawn in the corrected orientation: root at the bottom, surface at the top.)*

- **One root**, a pure junction. It has no phrase or section structure of its own; it is the
  shared origin above the two sides. (This is the point that distinguishes the shape from a
  central-spine form: nothing lives *on* the root's own line.) When the CLASSICAL TONALITY
  idiom arrives, this same root sprouts a genuine CENTRAL tree (the generative spine) — the
  contentless-root junction is the chant/counterpoint case, not the universal one.
- **Two lateral trees**, one to each side of the root. **Neither side is a main spine** — both
  are lateral branches. The sides are separated on the **Z-axis (depth, front/back in the
  face-on view)**, NOT left/right: **+Z is toward the user.** The **given/dominant tree** always
  branches to the **FRONT** (+Z, toward the user — it is the face-on tree you look at first);
  **all other composed voices/channels** branch **BEHIND** it (−Z, extending away).
  - Working assumption: **there is always a given dominant tree**, and it always takes the
    front branch.
  - The Navigator renders depth as `z = -BranchIndex * spacing`, so front (+Z) requires a
    NEGATIVE branch index. Convention (`TwoSidedTreeBranches`): dominant/CF side = **−1**
    (z = +spacing, front); composed side = **+1** (z = −spacing, behind). Root = 0. Extra
    composed voices take +2, +3… (further behind); hypothetical extra given strata −2, −3…
    (further front). `HasLateralBranches` tests `BranchIndex != 0` (either side counts).
- **CF side = the chant's own generator tree**, imported whole from `MelodyAsset.Recipe.Suite`
  (a `ChantSuiteNodeSnapshot` tree: Suite → Units → Phrases → Words, with `NodeId`s, durations,
  holes). **Inviolable, source of truth.** NOT the flat phrase-run spine the old builder derived.
- **Composed side = the fitted voice(s).** For this piece, one free-voice lateral tree. Designed
  so N voices can each be their own lateral tree later, each fitted to the given side.

## 2. Cross-influence

"The composed voices fit to the given melody" is the **inter-tree obligation** between the two
sides (IDIOM_FORM_SURFACE_MODEL §3.5.2 layer 1 — static, idiom-supplied). The given side is
read-only (inviolable); the composed side solves against it. Existing types already name this:
`InterTreeObligation`, `LateralTreeNode`, `TextureTopology`.

## 3. The counterpoint-STYLE agent (reframing, to do WITH or AFTER the tree)

"Counterpoint generator" is a misleading name and has confused the design: it implies a sealed
box that emits a whole counterpoint asset at the surface. What is wanted is a counterpoint-
**style agent** whose *application* is **managed from layers below the surface** (selection of
it, the spans it governs, how deep it reaches) — commissioned **from a node on the composed
side over a span**, possibly **well below the surface**, depending on the piece. It realizes a
lateral voice-branch; it is not a surface note-factory. Preserves the sealed-boundary /
blackboard-commission discipline (contrapuntal-generator-contract), but corrects WHERE it is
commissioned from: a structural node, not the surface.

## 4. Build implications (not yet done)

1. **Import the CF-side tree from `Recipe.Suite`.** Project the `ChantSuiteNodeSnapshot` tree
   into `DeepStructureNode`s (the way `ChantTimelineTreeRoot` projects the *live* timeline —
   here we project the *snapshot*). Attach under the root as a lateral branch (`BranchIndex`
   for the CF side). Inviolable.
2. **Build the composed-side lateral tree** for the free voice, fitted to the given side, as a
   sibling lateral branch on the other side of the root. General over N voices in design.
3. **Retire / repurpose `FormTreeBuilder`'s flat shape** — the phrase-run partition it derives
   is provenance for slicing the CF, not the CF's tree. Its output stops being the composition's
   structural tree.
4. The Navigator already renders `BranchIndex ≥ 1` laterals (the chant path does), so no
   Navigator change is needed to SEE the two sides once the tree is built that way.

## 5. Open (reason out when we get there)

- Exact geometry of "one side vs the other" in the Navigator (which BranchIndex / sign convention
  puts the given melody left and composed voices right).
- How the composed side's tree divisions relate to the given side's — they must NOT re-collapse
  into a shared division (that was the original defect); the fit-to-CF is an obligation between
  two divisions, not one shared division.
- When the counterpoint-style-agent reframing lands relative to the tree build (user leaned
  "tree shape first, agent after" is acceptable; the two are close).
