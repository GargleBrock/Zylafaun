# Configure Style Refinement

The home for the controls that refine the chosen style of the counterpoint
agent. Its title names the style currently selected in the Idiom/Style bar,
and it is available once both an idiom and a style are chosen.

## Realization

The **Realization manner** decides HOW the agent's free voices realize rhythm
against the given voice. Two manners exist. They share the machinery that
turns a rhythm shape into notes and differ in what CHOOSES the shape:

- **Style approximation** writes the rhythm fabric of the school or composer selected on the style wheel, drawn from a per-style table of weights over the note-value shapes. A style whose fabric has not been researched yet — today every style except Late Renaissance polyphony, Roman school and Stile antico — realizes exactly as it did before this control existed, and the Inspector log says so at each audit.
- **Fux (pedagogical)** writes a classical species exercise instead: the way the style was taught, kept as a permanent option. The species each free voice writes is picked **per voice, on the texture unit** — open the unit's detail under the timeline, where one row per voice offers one note per given note, two, four, the syncopated tie, or the fifth species. The fifth species mixes the note values under Fux's own named rules: it opens without the fastest value and without a tie, closes each phrase on one note approached by a suspension, never writes two undivided given notes in a row, and uses the fastest value sparingly. Nothing in that mixture is decided by a hidden weight; the Inspector can report which rule excluded what.

Choosing a style sets each voice's species row to the species nearest that
style's own surface — the fifth species for the styles with a researched
fabric, first species otherwise — and the pick is yours after that, voice by
voice. Under Style approximation the species rows read N/A — the pick is not
in effect; the style's fabric decides the rhythm.

Free voices under either manner breathe with the given voice — a note stops at
its given note's rest — and a tie is written only where the next given note
begins exactly where the current one ends.

Agents saved before this control existed carry no manner and realize exactly
as they always have, until the section is touched and the agent re-saved or
audited.

The first group below is **dissonance treatment**: the **Dissonance method**
list, the **Interval table** list under it, and the treatment-rule sliders.

The **dissonance method** decides WHICH way of telling consonance from
dissonance the style uses:

- **SimpleLookup** looks each interval up in the interval table at the instant it sounds, and no more. It ignores the sliders.
- **GrammarParser** reads the same table and then works out which device each dissonance is — a suspension, a passing or neighbour tone, a cambiata, an anticipation. A dissonance no device fits is unlicensed. It is the method the sliders apply to.
- **Experimental** is a placeholder awaiting its definition; for now it behaves as the SimpleLookup does.

The **interval table** says which intervals, sounding together, the style
holds to be perfect consonances, imperfect consonances or dissonances. It is a
value of the style: either method reads whichever table is chosen, and knows
no interval by name. There are four:

- **Renaissance**: the fourth is dissonant; thirds and sixths imperfect.
- **Medieval**: the fourth is a perfect consonance — the sustained-tenor vocabulary.
- **Franconian**: the fourth is a concord but the SIXTHS are discords. The Ars antiqua table.
- **Enchiriadis**: only the fourth, fifth and octave (and unison) are consonant; thirds are not yet consonances. Early organum's table.

Until 2026-11-20 one list held both choices, as "judgment methods" (the
"species table" and four "treatment grammars", one for each table). Agents and
audit records saved before then hold those older names, which the program no
longer reads. When it starts and finds such files, a box says so, with a count
of the agents and records, and offers to rewrite them under the new names;
rewritten, each has the method and the table it had.

What the two lists decide today, as measured on 2026-11-20 over every style:
they change the notes of a **two-voice** piece (one free voice above or below
the given voice) from an agent saved **without a realization manner**. In the
Fux manner, in the style approximation, and in any piece of three voices or
more, the search reads tables of its own (the Renaissance table against the
lowest voice, the medieval table between upper voices), and the notes are the
same whatever is chosen here.

The sliders are built from the modal rule catalogue, grouped by treatment: a
license rule's slider reads as its cost of use, every other rule's slider as
how strongly it is enforced.

Two devices the **Late Renaissance polyphony** and **Roman school** presets refuse
outright, whatever their sliders say: the **cambiata** (a leap of a third down
out of a dissonance entered by step down) and the **anticipation** (a
dissonant note repeated as the note it clashes with resolves). In Palestrina's
four-voice music each is about one crotchet dissonance in a hundred, and no
slider value reaches that: a licence's cost has a ceiling, past which the
grammar refuses rather than prices. Their sliders still show and still price
the devices in every other preset. No control turns a preset's refusals off.

Three sliders are **shares, not costs**. They are the three rules of the
**weak minim** (the place halfway through a semibreve), carried by the
**Late Renaissance polyphony** and **Roman school** presets and fitted to Palestrina's
music. Each slider is the percentage of weak minims where its figure is
withheld: at 0 the figure may be written at every weak minim, at 100 at none.

- **Consonant fourth (share withheld)**: a note longer than a minim, struck on the weak minim a fourth above the lowest voice, which is holding its note and holds it on past the next strong minim. The fourth is reached by step, sounds on across that strong minim (where it is a 4-3 suspension) and then steps down. Palestrina writes about 1.3 in every 1,000 notes.
- **Passing crotchet, weak minim (share withheld)**: a crotchet struck on the weak minim, dissonant with a held note, reached by a step down and left by a step down. With this rule no other dissonant crotchet may stand on the weak minim. Palestrina's dissonant crotchets there are this figure 621 times in 623.
- **Ascending passing minim (share refused)**: a minim struck on the weak minim, dissonant with a held note, reached and left by a step up. Palestrina writes it about a quarter as often as the same figure going down, which this rule does not touch.

The three have no effect in a preset that does not carry them. Where a rule
withholds its figure is drawn from the seed, so the same seed gives the same
piece.

A voice that sounds its phrase's highest note **again** pays a small price for
it, more at each further touch, so a line climbs to its peak once and comes
down rather than sitting on it. The price is fitted to Palestrina's top voice,
which touches its peak once in fifty-eight phrases of a hundred, twice in
twenty-five, three times or more in seventeen. No control sets it.

## Style presets

Choosing a style in the Idiom/Style bar **seeds** this drawer with that
style's researched baseline: its dissonance method, its interval table and its slider values, drawn
from the settings research for the diatonic-modality styles (medieval through
Palestrina). The seeded numbers are starting points for your correction, not
doctrine — adjust freely.

Since 2026-08-06 the baseline shared by **Late Renaissance polyphony** and **Roman
school** carries values measured from a 37-movement Palestrina corpus (five
masses and Sicut cervus, 35,448 notes): where a rule's practice was measured,
the measured figure replaced the earlier estimate, and the rhythm fabric's
note-value weights were refitted to the corpus's own duration mix. One row
exists because of that measurement alone: **struck dissonance on the weak
minim**, the one metric position where the corpus almost never strikes a
dissonance.

**Saving** an agent under a preset-bearing style stores only your
**deviations** from the style's baseline; the baseline itself stays in the
program, so a later correction to a style's baseline reaches every agent that
never deviated from it. Auditing applies whatever the drawer shows, exactly as
before. Agents saved before presets existed keep their stored values
unchanged, forever.

A style's preset can also set rules beyond this group's sliders — melodic
and motion rules such as stepwise preference, leap recovery, the harmonic
tritone, mi-contra-fa, and the parallel-imperfects limit. Those rules charge
only when a style (or a hand-edited agent) values them explicitly, and they do
not yet have sliders in this drawer; sections for them join below as they are
decided.

Later sections (sonority valuation, cadence vocabulary, melodic preferences,
ficta policy) join below as they are decided.
