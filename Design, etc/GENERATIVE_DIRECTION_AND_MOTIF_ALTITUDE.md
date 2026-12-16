# Generative Direction, Motif Altitude, and Promotion

A model statement for the derivation tree: which direction composition runs, where
the motif lives, and how concrete material gets planted near the root. This is a
foundation document for the system and for the serious user; it states the model in
plain terms and marks where it agrees with, and departs from, the standard theories.

## 1. Orientation

The composition tree has its **root at the bottom** — the most abstract object, the
whole composition — and its **leaves at the top** — the most concrete object, the
note surface. The tree **grows upward**. Derivation runs from root to leaves: a
parent constrains what its children may become, and each step upward is a step
toward the concrete. Everything in this document uses that orientation.

- **Upward** = toward the surface, toward the notes, toward the concrete.
- **Downward** = toward the root, toward the whole, toward the abstract.

Composition, in this system, runs upward. Analysis runs downward: it starts from a
finished surface at the leaves and recovers the structure beneath it. These are the
same tree traversed in opposite directions, and the system composes in only one of
them.

## 2. "Level" means two different things

Most confusion about where something "belongs" in the tree comes from one word,
*level*, covering two different hierarchies:

1. **The span hierarchy** — which stretches of sounding music contain which. A
   motif is a short span of actual notes, so in span terms it is small and
   surface-near: it lives at the top, among the leaves.

2. **The dependency hierarchy** — the order in which compositional commitments
   constrain one another. A commitment made early, that everything else must answer
   to, sits near the root regardless of how small its sounding footprint is.

A motif is small in span and can be deep in dependency at the same time. There is
no contradiction: one object, two addresses. The commitment lives low; the notes
live high.

## 3. Where the standard theories put the motif

The literature splits along exactly this line.

- **Schoenberg and Réti** (the *Grundgestalt*, developing variation, thematic
  process): the motif is a germ cell stated once, from which the whole work unfolds.
  This is a dependency-hierarchy claim — the motif near the root, its consequences
  cascading upward.

- **Schenker and GTTM** (Lerdahl and Jackendoff, *A Generative Theory of Tonal
  Music*): the deep structure is *not* motivic. Schenker's background is the
  Ursatz, a contrapuntal-harmonic frame with no motivic identity; motives arise
  nearer the surface as diminutions. GTTM is starker still: its trees are
  hierarchies of sounding events — every node is a note — and motivic identity is
  deliberately left outside the tree, treated as a lateral similarity relation
  between branches that the formal system does not capture. These are
  span-hierarchy theories.

Both traditions are right about their own hierarchy. Our tree is a dependency
hierarchy — a derivation cascade — so on the question of where the motif *belongs*,
the Schoenberg answer applies: near the root, as a seed.

## 4. Generative, not analytic

Schenker and GTTM were built to run downward: finished surface in at the leaves,
structure recovered toward the root. GTTM's authors were explicit that the theory
describes the experienced *listener's* hearing, not a composing procedure —
"generative" in their title is Chomsky's sense, a formal specification of which
structures are well-formed, not a recipe for producing them.

This system repurposes that machinery to run upward, literally generatively. The
known cost of running a well-formedness grammar in the producing direction is
**under-determination**: the grammar licenses an enormous space of derivations; it
says what *may* be written, never what *should* be. The choice among licensed
derivations is a separate component — the decision policy. In this system that
policy is the stochastic machinery with its weights, styles, and seeds. The grammar
licenses; the policy chooses. Composing craft lives in the policy.

## 5. Chronology is not dependency

Real composers do not proceed root-first on the clock. They hop: sketch a surface
fragment, sense the scaffolding it implies, firm up the scaffolding, derive more
surface from it. The tree records **dependency** — what constrains what — not the
temporal order of invention. A seed is not always *temporally* first; it becomes
*logically* first. The finished derivation presents everything as if the root came
first, but that is the logic of the finished object, not a diary of the work.

So "composition runs upward" is a claim about the dependency structure, and it
stays true even though the composer's actual timeline wanders freely around the
tree.

## 6. Promotion: how concrete material gets to the root

A motif is a token — concrete, a handful of actual intervals. What lets it live
near the root is being re-read as a **type**: stripped of its instantiating detail
(register, voice, exact rhythmic surface) and retained as an intervallic or
scale-degree identity that everything above must answer to.

**Promotion** is that operation: the same material, re-addressed from leaf-token to
root-ward constraint. Placing a motif "deeper toward the root" means promoting it.

The historical warrant is strong, and it comes from the repertoire this system
cares about:

- The **soggetto** is precisely a concrete little melody functioning as an
  abstraction — chosen before the point of imitation that deploys it, and taken as
  given by everything derived from it. Zarlino's account of composing proceeds this
  way: first the soggetto, then the counterpoint made upon it.

- The **parody Mass** is promotion at maximum scale: an entire finished composition
  is abstracted into its points, cadence plan, and ordering, and installed at the
  root of a new derivation. Note what this implies about direction: the model is
  analyzed *in order to plant it*, and the new work is then derived upward from it.
  Nobody composes in the analytic direction; they analyze in order to plant, then
  derive.

## 7. Analytic intake: a sketched surface implies its supports

When a composer sketches a fragment, they simultaneously understand — analytically
and intuitively — what must sit beneath it: the mode, ambitus, cadence-degree
hierarchy, and eventually the sectional placement that could support it. That
understanding is a small, local run in the analytic direction: from a leaf fragment,
downward, inferring the root-ward commitments the fragment demands.

This is the legitimate job for the analytic machinery inside a generative system —
not composing, but **intake**. The pattern:

1. Concrete material arrives at the surface (a sketched motif, a supplied melody).
2. An analytic pass infers the commitments it demands beneath it.
3. Those commitments are installed at the appropriate depth (promotion).
4. Ordinary upward derivation resumes, with the fragment's supports in place.

The system as a whole still composes in one direction; the analytic pass is the
door through which concrete material enters at the right altitude.

The architecture already contains one instance of this pattern: a **cantus firmus**
is a concrete melody, supplied as an asset, that functions as a root-ward
constraint for everything derived above it. The intake model generalizes that: any
surface material — motif included — can arrive concrete and be promoted, provided
the intake step infers and installs what it needs underneath.

## 8. Consequences for the system

- **The tree records dependency, not chronology.** Authoring must therefore be
  possible at any altitude, in any order; the tree's job is to keep the dependency
  structure honest, not to enforce a work sequence.
- **Promotion is a first-class operation.** Concrete material must be able to be
  re-addressed as a root-ward constraint (token → type), with its instantiating
  detail shed or retained deliberately.
- **Intake requires a local analytic pass.** Accepting sketched or supplied
  material means inferring its implied supports and installing them before
  derivation resumes. This is the one place the analytic direction runs.
- **The grammar licenses; the policy chooses.** Well-formedness rules and the
  stochastic decision machinery are separate components with separate
  responsibilities, and the composing craft — style, weightings, taste — lives in
  the second.
