# Hosting Third-Party Synth Plugins from C# — Investigation (deferred)

**Status:** Abandoned for now (2026-06-23), parked on the farthest back burner. This doc is the
full reference so the work can resume without redoing the research. Tracked as **ISS-077**.

## Goal

Let the C# app **host** third-party instrument plugins (Surge XT is the immediate target) and
drive them with Zylafaun's generated notes — including **individual per-note aftertouch**. Must be
**forward-looking**, not tied to a dying format.

Note: this is the *host* direction. **AudioPlugSharp is the wrong tool** — it is for *building*
plugins in C#, not hosting them.

## Format decision

- **VST2 (e.g. VST.NET 2)** — ruled out. Deprecated, unlicensed SDK; and it has no per-note
  expression at all except MPE channel tricks. Forward-looking requirement kills it.
- **VST3** — the mainstream forward-looking target.
- **CLAP** — the natively-expressive option. Surge XT is a **flagship CLAP synth** (the Surge team
  co-created CLAP); CLAP has first-class per-note expression and a cleaner, less COM-painful C ABI
  than VST3. Worth weighing as the primary target if rich per-note expression is the real goal.

## Key finding — the pin-down (how Surge XT actually receives per-note aftertouch)

Surge XT is a **JUCE** plugin, so JUCE's VST3 wrapper decides what reaches it:

- JUCE's VST3 wrapper **does not expose `INoteExpressionController`** — it does **not** consume
  native VST3 Note Expression or note-`noteId`s. (That gap is why the Surge team uses
  CLAP/clap-juce-extensions for advanced expression.)
- Surge receives per-note pressure as a VST3 **`kPolyPressureEvent`** — i.e. plain **MIDI
  Polyphonic Key Pressure**. Its handler reads `channel`, `pitch`, `pressure`. Pressure is a
  **0–1 float** in VST3, scaled to 0–127 (the `value01ToMidi7Bit` fix in Surge issue #1610).
- The note is identified by **(channel, pitch)**, **not** a `noteId`.

**Therefore the host sends `kPolyPressureEvent`, NOT `NoteExpressionValueEvent`.** This is
*simpler* than the note-expression path: no `INoteExpressionController` query, no expression-type
discovery, no `noteId` bookkeeping.

### Consequence for Zylafaun's note model

Per-note aftertouch maps directly onto the existing note abstraction extended with an aftertouch
value — emitted as poly pressure keyed to (channel, pitch). No `noteId`+stream architecture needed
for the aftertouch case.

**Limitation:** two simultaneous notes of the **same pitch on the same channel** can't get
independent aftertouch. If that matters, or if **richer per-note expression** is wanted later
(per-note pitch-bend, timbre/CC74 — not just pressure), the scalable path on a JUCE-based VST3
synth is **MPE** (one MIDI channel per active note). Design the event layer around MPE channel
allocation from the start if fuller expression is on the roadmap.

## Recommended approach

**Do NOT write the VST3 layer in C#.** There is no nice C# hosting API, and exposing host callback
vtables to native code is exactly what C# is worst at. The nice API exists — **in C++**: the VST3
SDK ships hosting helper classes (`Module`, `PlugProvider`, `HostApplication`, `EventList`,
`ParameterChanges`, `HostProcessData`) and sample hosts.

So:
1. Thin **C++ shim** over the SDK hosting classes.
2. Expose a **narrow C ABI** (create/destroy host, load plugin, setup processing, process a block
   taking a flat event array incl. poly pressure, return audio buffer).
3. **P/Invoke** it from C#.

**Audio output:** start with **offline render to WAV** (simple — process blocks, write a file).
Real-time live playback (audio device via NAudio/CSCore/PortAudio + a real-time audio thread,
ring buffers, glitch-free timing) is a separate, later effort.

**Alternatives:**
- **CLAP hosting** — cleaner C ABI, native per-note expression, Surge is flagship CLAP. Same
  DIY-in-C# caveat but a simpler/more expressive boundary.
- **JUCE render-server** (small JUCE host process driven over a socket/stdin) — friendlier hosting
  API than the raw SDK, but routes expression as MPE/MIDI rather than native VST3 note expression.

## Estimate

Offline slice = load Surge XT, play a short sequence with per-note poly aftertouch, render to WAV,
verify pressure measurably changes the output:

- **Human dev:** ~**2–3 weeks** focused work (spike/build → C ABI+P/Invoke → poly-pressure events →
  WAV output → glue/lifetimes/x64 packaging).
- **AI-assisted (Claude doing it here):** ~**3–5 days of collaboration** — gated not by typing speed
  but by VST3 SDK/CMake build friction, native interop (refcount/struct-layout) debug cycles, and
  the fact that final "does it sound right" needs the user's ears (objective evidence first via WAV
  + numeric/spectral checks).
- **Real-time live playback:** **+1–3 weeks** (own class of bugs; keep off the critical path).

**Prereqs that swing the estimate:** MSVC + CMake present; VST3 SDK obtainable; Surge XT installed
(and its `.vst3` path); scope = offline-render-first; VST3 vs CLAP chosen. First concrete
de-risking step is a **spike**: get a tiny C++ host to load Surge XT and render one hard-coded note
to a WAV (proves toolchain + bundle-load + instantiation, ~80% of the risk).

## The cheap alternative that defers all of this

If the real need is just to **audition** generated music: **export the per-note expression as an
MPE MIDI file** and let the user open it in Surge standalone or their own DAW. MPE carries per-note
pressure, so individual-note aftertouch survives — at near-zero hosting cost. Embedded hosting only
becomes worth building when it is genuinely the thing standing in the way.

## Sources

- Surge issue #1610 — VST3 polyphonic aftertouch (poly pressure as 0–1 float):
  https://github.com/surge-synthesizer/surge/issues/1610
- JUCE forum — Polyphonic aftertouch / polypressure across DAWs (VST3, `kPolyPressureEvent`):
  https://forum.juce.com/t/support-for-polyphonic-aftertouch-polypressure-across-daws-vst3/40577
- JUCE forum — VST3 Note Expression etc. (JUCE not prepared for note expression / noteIDs):
  https://forum.juce.com/t/vst3-note-expression-etc/31544
- clap-juce-extensions (note expression / poly modulation outside JUCE):
  https://github.com/free-audio/clap-juce-extensions
