# Corpus measurements wanted — 2026-11-04 (the paraphrase alterations)

Written in the counterpoint thread for the Palestrina thread, at his "let's go to the
paraphrase alterations" (RULINGS C73 first amendment). The design pass that needs these is
`PARAPHRASE_ALTERATIONS_PLAN.md`, §3; this file states the request. **Assigned to the
Palestrina thread at his word, 2026-11-04 afternoon** ("go ahead and request it through the
measurements wanted file. Don't build anything until we've looked at the results"). The
counterpoint thread builds nothing of this stage until he has looked at the results.

## 1. Pair Palestrina's paraphrase masses with their chants

The masses, by title (the match confirms or denies each): hymns — Aeterna Christi munera,
Iste confessor, Jesu nostra redemptio, Sanctorum meritis, Te Deum laudamus; antiphons — Alma
Redemptoris mater, Ave regina coelorum, Salve regina, Veni sponsa Christi; sequence — Veni
Sancte Spiritus; ordinary chants — De beata virgine (1567, 1570), In duplicibus minoribus I–II,
In majoribus duplicibus, In minoribus duplicibus, In semiduplicibus majoribus I–II, In festis
Apostolorum I–II, De Beata Marie Virginis I–III.

The chants: every melody in `E:\ZylaphonX\Corpora\Cantus` (volpiano; `CantusMelodyParser`)
whose incipit bears the title — every manuscript variant, since the tune differs by source
(Aeterna Christi munera has at least three); the Kyriale of the Bellelay Gradual (638308:
Kyries 509501, Glorias 509502) for the ordinary masses, Mass IX to be identified by the match.
Not in the chant corpus: Regina caeli, Veni creator Spiritus, Jam Christus astra ascenderat,
Ad coenam Agni, Lauda Sion, Pater noster — those masses wait.

## 2. For each mass movement, which chant phrase each point paraphrases

Points = the imitation battery's clusters (`imitation_entries.csv`). Match each point's
leader's opening against every chant phrase's opening, and against the chant from any tone,
under the battery's tolerance (same direction, sizes within a semitone). Report: the share of
points matched; the matched phrase's index; whether the phrases run in the chant's order
within the movement and across the mass; which variant matched.

## 3. How the statement follows the chant

Align the leader's statement (until the match fails, up to the point's end) with the chant
phrase, tone by tone. Count per chant tone: kept, kept with repeats, omitted. Count per added
tone: passing (stepwise between two kept tones), neighbour (a step away and back), repeat,
leap-fill, other. Report the statement's length in chant tones and in notes, the durations of
the kept tones and where the added tones fall in the rhythm.

## 4. How the alteration varies

By place in the chant phrase (head, middle, cadential turn); by movement (Kyrie, Gloria,
Credo, Sanctus, Agnus); by source kind (hymn, antiphon, sequence, ordinary); and between the
leader and its followers (the same paraphrase, or the chant altered differently).

## 5. The outline

Which chant tones are never omitted: the phrase's first, its last, its highest, its goal
tones — the measured rule that keeps the melody recognizable.

## Output wanted

Tables in the engine's corpus-table form (as C107/C108/C110's): per place in the phrase, the
probability a chant tone is kept, repeated, omitted; the kinds and counts of added tones; the
duration mix; the statement length — each number traceable to its pairing. A
`Results\PARAPHRASE_ANALYSIS.md` beside the other results.
