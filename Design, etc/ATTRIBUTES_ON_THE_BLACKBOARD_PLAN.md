# Attributes on the blackboard — build plan (prepared 2026-12-16)

**Status: stages 1 to 3 BUILT 2026-12-16 at his order "yes, build stages 1 to 3" (ruling
D589); stages 4 and 5 are not ordered and not built.** His order
2026-12-16: "Prepare a plan to implement what's missing," after a check found that
attributes are not connected to the blackboard.

Governing rulings: D534, D534 first amendment, D535 (the blackboard); A6, A11, A15, A20,
A21 (attributes and the coordinator); D461 (an attribute applies to the whole of its
section); D473, D476 first amendment (where the mode comes from); D544 (each leaf of the
sketch holds bars). The tree's root is at the BOTTOM, the surface at the TOP.

## What changed since the BLACKBOARD card was written (2026-11-20)

1. **The span needs no new data.** An attribute in the Sketch applies to the whole section,
   division or composition it was dropped on (`FormTimelineMember.TimelineAttributes`), and
   every leaf of the sketch now holds its own bars (D544). `SketchLeafBars.Spans` gives each
   leaf's first and last bar. A section's span is therefore read from the score.
2. **The mode is meant to come from the Sketch's key-mode signature.** D476 first amendment
   (2026-11-18) moved the mode out of the idiom's definition into the Sketch, "when we assign
   it channels and key-mode signatures". `CounterpointAgentApplication.ModeOf` was never
   changed: it still reads only the idiom's Mode attribute. The card's first case speaks of a
   placed attribute alone, and must take in the signature (`SketchKeySignature`).
3. **An attribute may carry a value of its own** (D533 second amendment, 2026-12-15), so a Mode
   attribute may hold its mode there as well as in an atom.

## Stage 1 — the store, on the blackboard

Files: `Models/Attributes/SharedAttributeStore.cs`, `Models/Abstraction.cs`, their tests.

- `Eat` is deleted. Its tests are replaced, not kept.
- An entry is one PLACEMENT: the attribute, its source, its span in chronons (null = the whole
  composition) and the place holding it (composition, idiom, or sketch member by its id).
  Today the store refuses a second attribute of the same name, so the same attribute dropped
  on two sections would be lost; identity becomes name plus place.
- `RecordRecognition` is replaced by `RecordUse(entry, process)` and
  `RecordDecline(entry, process, reason)`. The reason is required.
- New query: the entries carrying any of a set of symbols (`PrimarySymbol`) over a span.
- The end-of-pass report gives each entry's users, its decliners with their reasons, and the
  entries nobody used.
- `IBlackboard` gains `Attributes`, the store of the current pass. `InMemoryBlackboard` is its
  only implementer. A new pass starts a new store.

## Stage 2 — filling the store

File: `Services/Composing/CompositionAttributePass.cs`.

- Published at the start of a pass: the composition's attributes, each assigned idiom's
  attributes, and every sketch member's placed attributes with the member's span (a member
  holding members runs from its first leaf's first bar to its last leaf's last bar).
- Each key-mode signature set in the Sketch is published as a Mode attribute over its member's
  span, its place naming the signature. This is how the signature reaches the processes
  without any of them reading the Sketch directly.
- A member with no bars is not published; one Inspector line says so.

## Stage 3 — the first process that recognizes an attribute: the agent's mode

Files: `Services/Composing/CounterpointAgentApplication.cs`,
`Views/ContrapuntalStylesWindow.xaml.cs`, and `IdiomModeFor` in `Views/SketchView.xaml.cs`.

- A process declares the symbols it acts on in its own code. The mode reader declares Mode and
  the names of the modes.
- `Prepare` asks the store for the mode over the span and calls `ModeOf` no longer. It runs
  once, before the search and before "try other seeds" starts its parallel searches, so the
  store need not be thread-safe.
- `IdiomModeFor` uses the same reader, so the clef's key and the agent cannot disagree.
- After Apply the Inspector lists what the agent used, and what it declined with the reason.

Choices made here, his to change:

- **(a) Both forms of a mode attribute are recognized:** the symbol Mode carrying a value, and
  a mode's own symbol (Dorian) with no value. This settles the card's open design point.
- **(b) The nearest level wins.** The section's mode over its division's, that over the
  composition's, and the idiom's Mode attribute last, so today's pieces still work.
- **(c) On one and the same section, the key-mode signature wins over a placed Mode
  attribute**, because D476 first amendment names the signature as the mode's place. The
  other is declined, with that reason.
- **(d) A mode the agent does not write (Locrian, Major, Minor) stops the Apply** with the
  message it gives today. It does not fall through to a mode farther toward the root.
- **(e) A span crossing two sections of different modes writes nothing** and names both. The
  tree (stage 5) is what handles that case.

**First usable point: he can hear it here.** Two sections with different modes, the agent
applied to each.

**Amended 2026-12-17 (D589 first amendment).** The pass also publishes the score's own
key-signature events, at `AttributePlace.ScoreLevel`, nearest the surface of all: one entry
where the voices agree ("the score at measure 7"), one for each voice where they disagree, and
the reader refuses a span over which the voices disagree. A mode change entered in the score
across all voices therefore reaches the agent without the Sketch.

**Amended 2026-12-17, midday (D589 second amendment).** His principle: the Sketch is not a
blueprint; it adjusts itself to the score. `Services/Editing/SketchKeyMirror.cs` keeps the
Sketch's key signatures and the score's key-signature events as one truth, the score's: a key
set in the Sketch goes into the score at once, a key entered in the score reaches the Sketch's
member at its first bar, and a composition's install reconciles the two. The Sketch-first order
of D589 (1) thereby always agrees with the score.

## Stage 4 — the coordinator

New file, proposed `Services/Composing/RealizationCoordinator.cs`. In-house loop (A15); NRules
is not added; `SymbolicInferenceArbiter` is not the template, since it centralizes meaning.

- The agenda holds (process, entry, span) wherever a process's declared symbols match.
- A process fires once on a given attribute over a given span, and never on its own post.
- The loop ends when a pass changes nothing. A hard limit on passes is a safety stop and is
  logged as an error if reached.
- Every firing is logged to the Inspector. Ties draw from the arbitration seed (A5).
- The mode reader moves onto it unchanged in result, which is the stage's test.

## Stage 5 — the tree built through the blackboard, first case

One section with one mode, holding a given melody, and one final cadence.

1. The section's sheaf is seeded from the Sketch.
2. Toward the surface: a phrase process expresses the sheaf into phrases, at the melody's rests
   (`PhrasesByRests` exists). A cadence process posts the final cadence, on the mode's final,
   to the last phrase.
3. The counterpoint agent writes each phrase.
4. Back toward the root: the section completes after its phrases and judges each join.
5. Failure: a phrase that cannot be written goes to its parent, which tries a new seed, then
   joins the phrase with its neighbour; if that fails at the root, he is told.

**Two risks, both in the counterpoint agent:**

- **The agent has no way to be told what cadence a span should end on.** `CounterpointRequest`
  has no such field, and the agent treats the end of its span as the piece's last cadence. Written
  phrase by phrase, every phrase would close like the end of a piece. The request needs a
  cadence wanted at the end: its tone, and whether it is final or intermediate.
- **The agent now plans the whole span at once**, with its cadences, entries and rests fitted to
  Palestrina. Phrase by phrase may be worse. So stage 5 is built on a switch, off by default,
  and measured against the Palestrina corpus in all eight modes, beside the whole-span way,
  before he is asked to listen.

## Whose files

Stages 1, 2 and 4 are this thread's. Stage 3 touches the counterpoint thread's two files and
the Sketch's one; stage 5's cadence field is the counterpoint thread's. On 2026-12-16 no tree
had unmerged or uncommitted work in stage 3's files; the counterpoint tree had uncommitted
work in its search engine and cadence formulas, which stage 5 must wait for. Check again
before building, and bring this branch level with `master` first (it was one commit behind).

## Tests

- Stage 1: the same attribute on two sections gives two entries; a decline without a reason is
  refused; used, declined and unused are reported apart.
- Stage 2: spans of nested sections, of a section with no bars, and of an undivided composition.
- Stage 3: each of choices (a) to (e); a piece with only an idiom's Mode attribute gives the
  same notes for the same seed as before.
- Stage 4: two processes posting to each other stop; the mode comes out the same as in stage 3.
- Stage 5: the corpus measurement above, and one forced failure carried to the parent.

## Not in this plan

Other processes that could recognize attributes (tempo, meter, texture, the chant generators),
attribute types as a recognition path (ISS-116), and the region tree's negotiation in full.
