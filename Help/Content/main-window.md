# Zylafaun

Zylafaun is a program that aids the composer. Its aim is to give you **complete aesthetic control, at whatever level of detail you wish to work**: the form of a whole piece, the plan of a passage, the shape of one line, or a single note.

Where you want help, the program offers it. Assistants that know an idiom's practice — its modes, clausulae, voice-leading and rhythm — can propose material: a chant phrase, a passage of polyphony, a rhythm. You accept it, steer it, edit it or throw it away. Nothing proposed is final and nothing is imposed; every aesthetic decision stays with you. If you want to write every note by hand, you can do that too.

The idioms the assistants know so far are **Gregorian chant** and **Renaissance polyphony in the style of Palestrina**, with an experimental studio for **Byzantine chant**. The design is idiom-neutral, so other idioms — tonal, serial, gamelan, and beyond — can be added over time without rebuilding the foundation. And an idiom need not be built on pitch at all: its basis can be any class of sounds an idiom organizes — for example, the wide range of distinct timbres obtainable from a single woodblock, as exploited in some Chinese musical traditions.

---

## Goals

- **You have the last word.** Every note can be entered, changed or removed by hand. The assistants propose; you decide. A hand edit is kept as an **override**, and nothing regenerates over it until you clear it.
- **Work at any level of detail.** The form of the piece in the **Sketch**, its deep structure in the **Navigator**, its voices and notes in the **Piano Roll** and in **Notation**. Work at one level or move freely between them; a change at one level carries through to the others.
- **Assistants work within your limits.** The generators and agents are configured and steered by you: you can supply melodies, motifs and rhythmic constraints for them to work within. A composition is assembled from *assets* — melodies, rhythms, rows, motifs, passages — written by you or generated on request.
- **Audition and judge.** Material is meant to be heard and evaluated. You keep what convinces you, change or discard what doesn't, and ask for variations.
- **Stay reproducible.** Every generated asset is reproducible from its *recipe* plus its *seed*. The same recipe and seed always yield the same result, so a proposal can be recalled, and varied one input at a time to hear what each choice does.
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
- **Tools** — **Harmonic Flow Analysis**, which plots the harmonic-flow measures of the composition in the piano roll (see [Harmonic Flow Analysis](harmonic-flow-analysis.md)); **SynfulOrchestra**, whose one item, **Install SynfulOrchestra**, installs that free plug-in from its maker's website (see [Install SynfulOrchestra](install-synfulorchestra.md)).
- **Windows** — save and load window layouts. **Save Layout...** names a layout and keeps it, the Blackboard's place included — in its own window and where that stands, as a docking window, or closed; **Load Layout...** puts a kept layout back, the Blackboard where it was. A layout kept before the Blackboard's place was recorded leaves an open Blackboard open in its own window. **Save Layout With Composition**, ticked, writes the window layout, the Blackboard's place included, into the composition's file each time the composition is saved; opening that composition with **File ▸ Open** puts the layout back. Unticked, a save writes no layout. The layout the program keeps from one run to the next opens no Blackboard by itself.
- **Settings** — audio output and other application settings, plus **Asset Mode Note Colour**, which sets the colour the piano roll draws asset-mode notes in (see [Piano Roll](piano-roll.md)).
- **Help / About** — this window; the **Glossary**, a searchable reference of the musical terms and foreign words used across the program; plus licence and acknowledgments.

### Working views

- **Navigator** — a 3-D view of the composition's **deep structure** (above) as a tree of nested musical units, and the place where you read and reshape that structure. It has its own help (the **?** button inside the Navigator).
- **Assets** — the library of material, written or generated, that you've kept and can reuse.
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

1. Make the material first — motifs, melodies, rhythms, meters, rows — from the **Asset Creation** menu: melodies in the chant studios (**Melodies**), rhythms in the Rhythm Studio (**Rhythms**), meters (**Meters**), twelve-tone rows (**Musica Semina ▸ Rows**). Each is kept as an asset, whether you wrote it or an assistant generated it. Motifs have their place on the **Musica Semina** menu, but the window that makes them is still to come.
2. Build **palettes** of your material: **Asset Creation ▸ Palettes** opens the Palette Creation Studio, where each asset becomes a button. A palette saved to **System** is there for every composition. Cadences can be made there too, with **New Attribute**, for an idiom that leaves them to you; in chant, and for the most part in modal polyphony, the mode prescribes them and the assistants follow it.
3. Begin a composition with **File ▸ New** and set its idiom context.
4. Lay out the form in the **Sketch**, dragging asset buttons from its palette onto the timeline, or write notes directly in the **Piano Roll**.
5. Where you want more, ask an assistant from the **Asset Creation** menu — a counterpoint agent, a chant studio, the rhythm generator — supplying the melodies, motifs or rhythmic limits it should work within.
6. **Audition** what it proposes; keep it, change it, discard it, or ask for a variation.
7. Use the **Navigator** to see and reshape the deep structure — the theoretical scaffolding that coordinates the surface — and the **Blackboard** to commission and integrate whole assets.
8. Edit anything by hand; your edits become span-bounded **overrides** that nothing regenerates over.
9. Save. Incomplete compositions are fully saveable — this is meant to be picked up across many sessions.

---

## Where Zylafaun is headed

Gregorian chant came first because it is a complete, self-contained idiom with strict, well-documented rules; Renaissance polyphony, simulated in Palestrina's style, followed. As further idioms are added — tonal ones among them — the same windows, the same idiom/span/asset machinery, and the same way of working, with you deciding and the assistants proposing, will carry over. These descriptions will be refined as those idioms arrive.

---

## Credits / third-party notices

The program's credits and third-party notices are in **About ▸ Acknowledgments**, and its licence in **About ▸ Licence**.
