# Zylafaun

Zylafaun is a **compositional playground** — a workbench for generating, auditioning, and assembling music from idiom-specific *generators* rather than by drawing every event one at a time. You describe the kind of material you want, the system produces musically well-formed assets, and you audition, judge, refine, and arrange them into a finished composition.

Crucially, generators are not fire-and-forget. Although a generator *can* run on its own, it is meant to be **configured and parametrized**, and much of the actual composing happens inside that process. Depending on the idiom you can supply concrete melodies and motifs, specify chord progressions and cadences, constrain rhythm, and otherwise steer the output — so the generator becomes an instrument of your intent rather than a slot machine.

The first idiom built into Zylafaun is **Gregorian chant** (the Modal Chant Generator). The architecture is deliberately idiom-agnostic, so other styles — tonal, modal, serial, gamelan, and beyond — can be added over time without rebuilding the foundation. And an idiom need not be built on pitch at all: its basis can be any class of sounds an idiom organizes — for example, the wide range of distinct timbres obtainable from a single woodblock, as exploited in some Chinese musical traditions.

---

## Goals

- **Generate, don't draw.** A composition is built from *assets* produced by both the user, and agents and generators that already understand the rules of their idiom (mode, cadence, voice-leading, rhythm), instead of being hand-entered event by event.
- **Compose inside the generator.** Generators are configurable and parametrized. You don't just press *go* — you feed in concrete melodies, motifs, progressions, and cadences (as the idiom allows), so a large part of the composing is the act of shaping the generator's input.
- **Audition and judge.** Material is meant to be heard and evaluated. You keep what convinces you, send back what doesn't, and ask for variations.
- **Stay reproducible.** Every generated asset is reproducible from its *recipe* plus its *seed*. The same recipe and seed always yield the same result.
- **Don't hardcode a theory — or even pitch.** Zylafaun is not limited to common-practice tonality. The organizational model is pluggable so that different systems can coexist, and an idiom's basis need not be pitch at all; it can be any class of sounds the idiom organizes.

---

## How pitch and time are organized

**Idiom** replaces the traditional "key + mode" idea with a three-part description of pitch:

1. a **pitch-class set**,
2. that set's **origin** (where it is anchored), and
3. an **organizational system** — how pitch is treated as the music unfolds.

During the current phase a composition uses a single global idiom. Multi-idiom pieces (for example, a different pitch organization in different channels at the same moment) are part of the design but not yet enabled.

**Time** is addressed by **chronons** — exact integer metric positions, not seconds or MIDI ticks. A **span** is a half-open region of the piece, `[Start, End)`, that says *where* in the score a rule, generator, or override applies. Think of a span as "this passage," not "this many seconds."

When you edit the surface by hand, the system can record an **override** for that span: a localized, provenance-carrying region that won't be regenerated automatically until you clear it.

---

## Deep structure: the underlying machinery

One of Zylafaun's most important compositional features is its **deep structure** — the layered abstractions of music theory that sit *beneath* the audible surface and both generate and support it. The notes you hear are the surface; the deep structure is the scaffolding of phrases, functions, cadential goals, motivic relationships, and temporal coordination that the surface is an expression of.

The **Navigator** view gives you direct access to that machinery. By exposing the deep structure rather than hiding it inside the generator, the Navigator makes the underlying theory something you can *see*, *operate*, *manipulate*, *parametrize*, and *regenerate* — fluently, and in coordination with the rest of the piece. It is also where the composition is organized in time: the deep structure coordinates the work temporally, so changes at the structural level propagate coherently to the surface.

---

## The main window

The menu bar across the top gives you everything. Each menu drops with its left side under the left side of its heading, and each submenu opens to the right of the menu it belongs to — the same for the program's right-click menus, which open to the right of the pointer. This holds even when Windows' own menu setting is "right-handed", which would otherwise hang the menus off to the left; that Windows setting is left as it is for every other program.

- **File** — create, open, save, and save-as compositions. **Open Recent** lists the last ten files opened or saved — compositions and MIDI files — the most recent first; point at one to see where it is, click it to open it as **Open...** would. A file no longer where it was is taken off the list when picked. **Clear Recent List** at its foot empties it. It is greyed while the list is empty.
- **Edit** — composition properties.
- **View** — open the working views (below). Views dock and float; layouts can be saved and reloaded under **Windows**.
- **Amanuenses** — its first item, **12-Tone Motivic Row Studio**, opens the Motivic Row Studio tab (below).
- **Asset Creation** — create the composition's assets. Its items, in menu order: **Musica Semina**, **Meters**, **Melodies**, **Rhythms**, **Counterpoint Agents**, **Harmonic Analyzers**, **Palettes**.
- **Tools** — **Harmonic Flow Analysis**, which plots the harmonic-flow measures of the composition in the piano roll (see [Harmonic Flow Analysis](harmonic-flow-analysis.md)).
- **Windows** — save and load window layouts. **Save Layout...** names a layout and keeps it, the Blackboard's place included — in its own window and where that stands, as a docking window, or closed; **Load Layout...** puts a kept layout back, the Blackboard where it was. A layout kept before the Blackboard's place was recorded leaves an open Blackboard open in its own window. **Save Layout With Composition**, ticked, writes the window layout, the Blackboard's place included, into the composition's file each time the composition is saved; opening that composition with **File ▸ Open** puts the layout back. Unticked, a save writes no layout. The layout the program keeps from one run to the next opens no Blackboard by itself.
- **Settings** — audio output and other application settings, plus **Asset Mode Note Colour**, which sets the colour the piano roll draws asset-mode notes in (see [Piano Roll](piano-roll.md)).
- **Help / About** — this window; the **Glossary**, a searchable reference of the musical terms and foreign words used across the program; plus licence and acknowledgments.

### Working views

- **Navigator** — a 3-D view of the composition's **deep structure** (above) as a tree of nested musical units, and the place where you read and reshape that structure. It has its own help (the **?** button inside the Navigator).
- **Assets** — the library of generated material you've kept and can reuse.
- **Blackboard** — where whole assets are commissioned, integrated, and judged. It hands a generator a recipe and a seed, receives a finished asset, and can reject one (carrying a handle to ask for a variation). It treats deterministic generators as sealed black boxes. It is not one of the side panels: **View ▸ Blackboard** opens it in a window of its own, over the main window, and brings that window forward when it is already open. Its **X** closes the window; what the Blackboard has gathered is kept, and while the program runs the window opens again where it stood, at the size it had. The audit trail of the goal stack is kept from launch on, even while no window shows it. Like the Notation window, it switches to a docking window and back: the button left of its **X** turns it into a floating docking window, with a tab, which can be docked at an edge of the main window, beside the side panels or in the Piano Roll's tab row, or left floating; the button left of that docking window's **X**, or holding **Ctrl** while pressing its title bar or tab, turns it back. The Blackboard keeps everything it holds through each change. The docking Blackboard's **X** closes it, and **View ▸ Blackboard** then opens the window again. Neither form comes back by itself at the next launch.
- **Inspector** — diagnostics and a running event log; the place to see *why* the system did what it did.
- **Piano Roll** — a surface view of the notes and rests themselves.
- **Notation** — whatever the piano roll is showing, engraved as a full score in standard staff notation, with a playback cursor that follows the roll's transport. It has its own help (the **?** button in its control lane). See [Notation](notation.md).
- **Motivic Row Studio** — a saved twelve-tone row written out in standard notation on two staves side by side, the row with its point markers at the left and its named spans in score at the right. It has its own help (the **?** button in its control lane); rows are built and saved in the 12 Tone Row Studio, opened from Asset Creation ▸ Musica Semina ▸ Rows. See [Motivic Row Studio](motivic-tone-row.md).

**Sketch** and **Piano Roll** are the standing tabs, present at every launch. Every launch opens with the **Piano Roll** in front. The **Sketch** tab is grey and takes no click until a composition holding sketch data — a section or a division on its form, or a channel defined in its channel drawer — is loaded, or **File ▸ New** begins one. A composition with no music channels yet (only its Tempo Function) counts as begun, so a piece saved from **File ▸ New** before any channel was defined opens its Sketch when it is opened again; **View ▸ Sketch** is greyed with it. When the Composition Initialization that **File ▸ New** opens is completed with **Save and Continue**, the **Sketch** comes to the front on its own, ready for the new composition's form. The **Piano Roll** is always in the main window: it has no **X** and cannot be dragged out to float. The **Sketch** has an **X**; closing it keeps what it holds, and **View ▸ Sketch** opens it again as it was. Every other tab in that strip — the Notation and Motivic Row Studio tabs today — is opened from a menu, carries an **X** at the right of its tab to close it, and does not reappear on the next launch.

The tabs in the Piano Roll's row keep a fixed order, whatever is dropped into the row or dragged along it: **Sketch** first, at the far left; **Piano Roll** next; **Notation** immediately right of the Piano Roll, with nothing between them; every other tab after those. A Sketch or Notation docked anywhere else — floating, among the side panels, or in a second tab row — stays where it is put.

Every other window has an **X**. The side panels are **Assets**, **Inspector** and **Navigator**, on tabs in the tabbed window at the right. A side panel's **X** — on its title bar, on its own floating window, or on its tab when it is docked in the tab row — hides it, and the **View** menu shows it again where it stood.

The tabbed window at the right can be collapsed to a narrow band at the main window's right side and restored at the width it had: click the double-chevron button at the right end of the Piano Roll's tab row, or press **Ctrl+B** anywhere in the main window. The same button or key restores it. The collapse is not kept when the program closes.

### Processes running

While a process that takes a while is running — today, opening a file, and a counterpoint agent composing in the Counterpoint Agent Studio — a small box shows inside the main window's bottom right corner, one line per process: a moving bar, the process's name, and how long it has run. A process that ends within half a second never shows. The bar keeps moving even while the main window cannot be used, which tells you the program is still at work. The box takes no clicks: the pointer passes through it to the window under it. It hides while the main window is minimized and while another program's window covers that corner.

---

## A typical workflow

1. Set up a composition and its idiom context.
2. Configure and run an **Asset Generator** (today, the Modal Chant Generator), supplying the melodies, motifs, progressions, or cadences the idiom lets you specify.
3. **Audition** the result and keep what works; ask for variations on what doesn't.
4. Use the **Navigator** to see and reshape the deep structure — the theoretical scaffolding that drives and coordinates the surface — and the **Blackboard** to commission and integrate whole assets.
5. Hand-edit the surface where you want something specific; those edits become span-bounded **overrides**.
6. Save. Incomplete compositions are fully saveable — this is meant to be picked up across many sessions.

---

## Where Zylafaun is headed

The current release centers on Gregorian chant because it is a complete, self-contained idiom with strict, well-documented rules — an ideal first test of the generator-and-assets approach. As further idioms are added, the same window, the same idiom/span/asset machinery, and the same audition-and-judge workflow will carry over. These descriptions will be refined as those idioms arrive.

---

## Credits / third-party notices

Free asset with attribution: Music Notes Vectors by Miguel Angel ([Vecteezy](https://www.vecteezy.com/free-vector/music-notes)).
