# Idiom (Musician Guide)

This system replaces the traditional "key + mode" concept with the **idiom**, a foundational pitch-organization triple:

1. **Pitch-class set**
2. **Pitch-class set origin**
3. **Organizational system** (how pitch is treated over time)

During the current development phase, compositions are assumed to have **exactly one** idiom.
The framework includes explicit stubs for future multi-idiom support.

---

## 1) "Time" here means *metric position* (chronons)

Internally, the score is addressed by **chronons** (exact integer metric positions), not seconds and not MIDI ticks.

- A **Span** is a half-open interval: `[Start, End)`.
- Spans delimit **where in the score** a rule applies.

You can think of a span as "this passage of the piece," not "this many seconds."

---

## 2) How an idiom applies: spans + channels (future)

An idiom is intended to be applicable over:

- a **span** (a region of the piece), and optionally
- a **selection of channels**.

This is what will eventually enable situations like:

- a jazz-harmony texture in one channel
- against a row-driven line in another channel

in the **same** time region.

For now, only the **single global idiom** case is supported.

---

## 3) Default behavior: one global idiom

Most compositions are expected to use a single global idiom.

Operationally, that means:

- one idiom is chosen for the whole piece (or a very large span), and
- everything else (progressions, cadences, motifs, voice-leading) is generated/validated relative to that context.

---

## 4) Overrides

When you edit the surface (notes/rests) by hand, the system can record **override regions**.

Conceptually:

- Overrides are **localized**, span-bounded, and carry provenance.
- Overrides prevent automatic regeneration inside that span unless you explicitly clear them.

---

## 5) Multi-idiom pieces (stubbed design)

Some pieces genuinely need more than one pitch organization at once.

The intended model (not implemented yet):

- choose a **dominant** idiom for the span
- treat other idioms as **lateral**

This prevents the system from degenerating into "everything conflicts with everything."

---

## 6) What this guide does *not* assume

Zylafaun is designed as a musical playground.

An idiom:

- is **not** limited to common-practice tonality,
- does **not** hardcode a harmonic paradigm,
- is meant to support multiple coexisting organizational theories.

Semantics live in the generators/abstractions you run over the spans.
