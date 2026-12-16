# Motif Emanation and Global Coherence

How the derivation tree answers the global-coherence problem, and the emanation-node
model for motifs that follows from it. This document extends
`GENERATIVE_DIRECTION_AND_MOTIF_ALTITUDE.md` and uses its vocabulary throughout:
root at the bottom (abstract, the whole composition), leaves at the top (concrete,
the note surface), derivation running upward, **promotion** as the token→type
re-addressing operation, **intake** as the local analytic pass that infers a surface
fragment's implied supports.

Design settled in discussion 2026-07-07; §10 (the user-access purpose) added
2026-07-16. **Nothing here is built.** Tracked as ISS-096.

## 1. The problem: global coherence

Left-to-right, note-by-note generation — each note chosen from local context — is
locally grammatical and globally amnesiac. Nothing ties bar 3 to bar 40; the result
has no reason to cohere as a whole. This is the central difficulty of algorithmic
composition, and it resisted the composer of this system for decades.

The brute-force answer is simulated annealing: make the whole piece one state,
define an energy function over all pairwise and global relations, and let every note
influence every other note. It was considered and rejected. The search is not the
obstacle; **the energy function is** — writing a single scalar that correctly prices
every global relation in a composition may simply not be possible. No path through
was found, and none is proposed. That avenue is closed.

## 2. The answer: mediated coherence through the tree

The tree is not a compromise substitute for annealing; it is a different and better
theory of what global coherence *is*.

Annealing says coherence means every note directly negotiates with every other note
— an O(n²) web of mutual influence. The tree says two distant notes do not need to
know about each other at all; they need to be **answerable to common ancestors**.
The last note of the composition and the first are coordinated because both trace
down to the root, and the point where their paths merge is the level of structure at
which they share a commitment. Near neighbors share a shallow ancestor (a
phrase-level plan); the opening and closing notes share only the deepest one (the
whole-composition plan). The influence between any two notes is exactly as abstract
as their distance warrants. This is the claim of the generative theories of musical
structure (Schenker informally, GTTM formally): coherence heard across a whole work
is *mediated* coherence, carried through hierarchy, not pairwise.

This dissolves what made annealing intractable. The unwritable global energy
function **decomposes**: each node asks only "am I a legitimate realization of my
parent's commitment?" — a small, local, writable judgment. The global property
emerges from local checks against a shared plan. Everything connects to everything
through the root; no note ever has to price its relation to any other note directly.

## 3. The load-bearing caveat: paths must carry commitments

"Everything connects through the root" is necessary, not sufficient. The mediation
is only as strong as what the path actually carries. If the root knows only "Dorian,
this many chronons," two distant notes are coordinated only that weakly — a
connected graph with almost no information flowing through it. The tree's global
awareness is real to exactly the degree that each division makes **substantive
commitments** — cadential goals, registral plans, proportional weights, where the
climax sits — that its children are genuinely constrained by. The inheritance /
override system is the vocabulary of what the paths carry, and the standing design
question at every level is not "does everything connect" (it does) but "what,
concretely, does this level commit to."

## 4. The emanation node: motifs are hierarchical, not lateral

GTTM deliberately leaves motivic identity outside its trees, treating it as a
lateral similarity relation between branches that the formal system does not
capture. This system does better, because its tree is a **dependency** hierarchy,
not a span hierarchy (see the foundation document, §2–3): the recurrence relation
between two motif statements is not stored laterally between them — it is stored
**once, at their common ancestor**, and both statements are derivations of it.

- A motif lives at its **emanation node**.
- Its **scope of recurrence is exactly that node's subtree** — the region of the
  composition above it (surface-ward) in which statements of the motif may occur.
- The **depth of the emanation node is the motif's structural significance**. A
  motif emanating from the root is a germinal, cyclic idea (the *idée fixe* /
  *Grundgestalt* case — it may appear anywhere in the work). A motif emanating from
  a phrase-level division is a local figure whose domain is that phrase.

This falls out of the tree design with no additional machinery, which is the usual
sign of a right design. It also settles the relationship to the associative-memory
line of work (FormulaMemory, the recurring-melodic-shapes endgoal): those remain
useful as *statistical* recall of shapes, but motif identity and scope are carried
by the tree, not by a lateral store bolted on beside it.

## 5. Distribution is not ubiquity

The commitment at emanation node N says "this motif belongs to N's domain." It does
**not** say the motif sounds everywhere above N. Which of N's children actually
state it, how often, at what prominence, in which transformations — those are
placement decisions made **level by level at the intermediate nodes**, exactly like
every other inherited property, inside the ordinary seed-deterministic stochastic
machinery. The grammar licenses; the policy chooses. Motif distribution is therefore
reproducible from the seed like everything else, and motif insertion is not a
special case threaded around the generator.

## 6. Surface insertion: promotion with a user-chosen emanation node

A composer working on a partially finished piece will insert a motif directly at the
note surface — earlier or later in the work, wherever she is working. That insertion
must be integrated with the whole, not left as an orphan the tree knows nothing
about. The operation is the foundation document's **intake/promotion** pattern run
on demand:

1. The motif arrives concrete at a leaf (surface insertion).
2. The user **specifies the emanation node** — where in the tree the motif emanates
   from.
3. The motif is promoted (token → type) and installed at that node.
4. The node's subtree now carries the commitment; distribution proceeds per §5.

Two properties of step 2 matter:

- **The candidate nodes are exactly the stations on that leaf's path to the root.**
  Every leaf has a unique downward path, so the trace is mechanically trivial, and
  the interface follows from it: the user picks a node **from that path**, not from
  the whole tree.
- **The choice is the one genuinely creative decision the system cannot make.** It
  is the answer to "how important is this idea?" Emanate it from the root and he has
  declared it germinal to the whole work; emanate it from the section at hand and it
  is a local thought. The system supplies the path; the composer supplies the
  judgment.

## 7. Reconciliation policy — DECIDED

When a motif is promoted to node N in a partially finished work, N's subtree may
already contain generated or hand-edited surface that is now un-derived from the new
commitment. The policy, decided 2026-07-07:

- **Default: opportunity-with-weight.** The motif commitment is a weighted
  preference. Regeneration within N's subtree *favors* stating the motif; existing
  material — generated or authored — **stands untouched** until the user chooses to
  re-roll it. Locked nodes are simply respected.
- **Explicit stronger setting: obligation.** Chosen deliberately by the user, never
  the default. Non-conforming unlocked regions regenerate to satisfy the commitment;
  locked regions that conflict are **flagged for the user's attention**, never
  overwritten.

This ordering follows from three standing invariants: locks are honored, incomplete
trees are saveable working states, and the system never destroys the user's work
silently.

## 8. Realized-surface feedback stays outside the tree

Derivation carries information root-upward: plan constrains realization. Full global
awareness also wants a trickle the other way — what a branch *actually realized*
(its final cadence tone, its registral high point) sometimes should condition a
sibling branch realized later. That feedback does **not** go into the tree proper;
it is whole-asset judgment, which is the blackboard's territory. The blackboard
stands outside the sealed generators, evaluates finished assets, and is positioned
to commission or condition sibling work accordingly. The tree records dependency;
the blackboard observes outcomes.

## 9. The gesture generalizes

"Insert at the surface, assign an emanation node, install the commitment,
re-propagate" is not motif-specific. It is the **general editing gesture for making
a local decision structural**, and it is the same operation the override system
already performs — authored from the opposite end:

> **any surface-authored fact + a chosen scope node = a commitment attached at that
> node, propagating to its subtree.**

A mode inflection, a registral ceiling, a rhythmic profile, a dynamic shape — each
can be authored at the surface and promoted to the altitude at which it should
govern. Motifs are the first and most vivid instance of the gesture, not the only
one. Any implementation should keep the promotion/scope machinery generic and treat
the motif as its first client.

## 10. The tree as the user's access to its abstractions (purpose, added 2026-07-16)

One of the purposes of the derivation tree — recorded 2026-07-16 as a governing
design intent — is to give the user access to the abstractions that build the higher
levels, so that they can be manipulated through their parameters. Concretely:

- **Each division's commitments are user-facing objects, not internal machinery.** A
  commitment exposes a set of adjustable parameters; adjusting one changes what that
  division's subtree — everything above it, toward the surface — may become, under the
  reconciliation policy of §7.
- **This is the second of a pair of directions.** §6 designs the planting direction:
  author concrete material at the surface, promote it to a chosen node. This purpose
  adds the browsing/editing direction: select an existing division, be shown the
  commitments it carries, and adjust them in place. The rhythm assignment placeable at
  any division (a standing architecture invariant) is the one built instance of this
  direction today.
- **The first concrete parameter vocabulary is the ISS-093 style set.** §3 leaves open,
  at every level, "what, concretely, does this level commit to." The ISS-093
  triangle parameters — the twelve continuous knobs (cadence evasion, alternation rate
  and regularity, chromatic intensity, the leap-recovery and dissonance floors, …) and
  the categorical section policies (point of imitation vs bounded section vs affective
  tableau; join hidden / marked / text-decided) — are the first concrete answer.
  Locating these on divisions (for example, one subtree weighted toward the Lassus
  corner inside a piece otherwise weighted toward Palestrina) extends ISS-093's current
  agent-level agreement and is NOT yet designed there; it is named here as the intended
  join between ISS-096 and ISS-093.
- **The access surface is undesigned.** How a selected division presents its parameters
  for editing is a UI design to be made with the user. Build nothing unasked.

## 11. Consequences for the system

- **Coherence machinery = commitments on paths.** Enriching what divisions commit to
  is the direct lever on global coherence; no pairwise/global search component is
  ever needed.
- **Motif storage is a node property** with subtree scope; no lateral motif store
  for identity/scope purposes.
- **Placement is ordinary inheritance-plus-policy**, seed-deterministic, level by
  level.
- **Promotion UI**: emanation-node choice offered as the stations on the insertion
  leaf's path to the root.
- **Two commitment strengths**: opportunity-with-weight (default) and obligation
  (explicit), with lock-respecting, non-destructive reconciliation.
- **Sibling conditioning via the blackboard**, not via the tree.
- **The tree is a user access surface** (§10): each division's commitments expose
  parameters the user can browse and adjust in place; the ISS-093 style vocabulary is
  the first concrete parameter set.
- **Build nothing unasked.** This document pins the design; implementation waits for
  the user's go-ahead (ISS-096).
