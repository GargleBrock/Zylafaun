# The paraphrase alterations — the design pass

**Status: DESIGN PASS FOR HIS WORD — nothing built; the measurement not yet run.** Written
2026-11-04 afternoon in the counterpoint thread at his "let's go to the paraphrase
alterations" (RULINGS C73 first amendment: this stage now comes before free invention and
parody). C73's limitation (d) binds: the stage changes what "the given material" of a piece
is and gets its own design pass with him before building. His standing rules bind too: the
practice is measured before any value is chosen; the defaults match the corpus; every
simplification of the practice is named to him before building.

## 1. What the stage is

Under the Subject source **Chant paraphrase** (the starting value) the chant is not sung; it
supplies the subjects. Today each chant phrase of five or more tones yields one subject: its
first four tones **as they stand** (ruling C42; the help page says so and names the
alterations as a later stage). The chant phrase's remaining tones become the silent
scaffold's material; the entering voices sing the four tones in a rhythm drawn from
Palestrina's head rhythms.

Palestrina's paraphrase, as the literature describes it (hypotheses, every one to be
measured before it binds):

- the borrowed melody — a hymn, an antiphon, a sequence, an ordinary chant — is the mass's
  thematic source; **each phrase of it supplies the subject of a point of imitation**, the
  mass's points taking the chant's phrases in order, successive movements taking successive
  phrases, the whole melody returning in each movement or spread over the mass;
- the melody is **recast in rhythm** (the chant has none); its tones are **ornamented** —
  passing tones and neighbours between them, a tone repeated, a leap filled — and some are
  **omitted**; the alteration is heavier in the phrase's middle than at its head and at its
  cadential turn;
- its **outline survives**: the opening tones, the goal tones, the contour — the melody
  stays recognizable, which is the point of the practice;
- the paraphrased phrase is **stated by every voice in turn**, the point's imitation being of
  its head, the voices continuing with the rest of the phrase or freely;
- the treatment varies by movement — close in the Kyrie, freer in the long texts — and by
  mass.

## 2. What exists

- **The chant-paraphrase path** (`FigureVocabularyPlanner`: the soggetto = the phrase head,
  `SoggettoToneCount` 4, its rhythm the chant tones' own; `FormPlanner`: subjects in chant
  order, repeats at the census rates; `ImitationPlanner`: the head rhythm, the interval of
  imitation and the gaps from the corpus tables; the scaffold emitter writes the whole figure).
- **The corpus holds his paraphrase masses.** On hymns: Aeterna Christi munera, Iste
  confessor, Jesu nostra redemptio, Sanctorum meritis, Te Deum laudamus, and the hymn masses
  whose sources the chant corpus lacks (Ad coenam Agni, Jam Christus astra ascenderat, Veni
  creator Spiritus). On antiphons: Alma Redemptoris mater, Ave regina coelorum, Salve regina,
  Regina coeli (source lacking), Veni sponsa Christi (the mass is on his own motet, which
  paraphrases the antiphon — the match will show how much of the chant reaches the mass). On
  sequences: Veni Sancte Spiritus, Lauda Sion (source lacking). On ordinary chants: De beata
  virgine 1567 and 1570, and the Mantuan masses In duplicibus, In majoribus, In minoribus,
  In semiduplicibus, In festis Apostolorum, De Beata Marie Virginis I–III. Which of these are
  paraphrase in fact, and how far, is what the measurement decides; the titles are the
  literature's.
- **The chant corpus holds the sources' melodies** (`E:\ZylaphonX\Corpora\Cantus`, the
  Cantus Database antiphoners and the Bellelay Gradual, volpiano; D294's verse corpus):
  Aeterna Christi munera (two strophes, two sources; the incipits show the tune differs by
  source — the match picks the one his follows), Iste confessor (five, one with every
  strophe), Jesu nostra redemptio (four), Sanctorum meritis (four), Te Deum (three, the whole
  Te Deum), Alma Redemptoris (seven), Ave regina caelorum (four), Salve regina (six, the long
  form), Veni sponsa Christi (antiphon and responsory, many), Veni Sancte Spiritus (the
  antiphon and the sequence, 123641), and a Kyriale in the Bellelay Gradual (Kyries 509501,
  Glorias 509502 — which is Mass IX, "Cum jubilo", the match decides). Not held: Regina
  caeli, Veni creator, Jam Christus astra, Ad coenam Agni, Lauda Sion, Pater noster.
- **The matching rule and its tools:** the imitation battery's modal-answer tolerance (same
  direction, sizes within a semitone) and its clustering of entries into points
  (`imitation_entries.csv`: File, Voice, Rank, Tick, Pitch, Head, HeadDurs, Cluster); the
  Palestrina tree's `SoggettoRecognition` (causal prefix matching of entries); the app's
  `CantusMelodyParser` (volpiano to notes); `CorpusLoader` for the masses.

## 3. The measurement, before any design choice

**Pair each paraphrase mass with its chant and read how the chant reaches the mass.** For
every chant melody in the chant corpus bearing the mass's title (every variant), and every
movement of the mass:

1. **Which chant phrase each point paraphrases.** For each point of imitation (the
   battery's cluster), match its leader's opening against every opening of every chant
   phrase (and against the chant from any tone, in case a point begins mid-phrase), under
   the tolerance; the best match names the phrase and the chant variant. Report the share of
   points matched, and whether the matched phrases follow the chant's order within a
   movement and across the mass.
2. **How the statement follows the chant.** Align the leader's statement (its notes until
   the match fails, up to the point's end) against the chant phrase, tone by tone: each
   chant tone **kept**, kept **with repeats**, **omitted**; each added tone **passing**
   (stepwise between two kept tones), **neighbour** (step away and back), **repeat**,
   **leap-fill**, **other**; the statement's **length in chant tones** (how much of the phrase
   a point states) and in notes; the **durations** of the kept tones (the paraphrase's
   rhythm) and where the added tones fall in the rhythm.
3. **How the alteration varies:** by place in the phrase (head, middle, cadential turn), by
   movement (Kyrie, Gloria, Credo, Sanctus, Agnus), by source kind (hymn, antiphon, sequence,
   ordinary), and between the leader and the followers (do the followers state the
   paraphrase as the leader did, or the chant's tones differently altered?).
4. **The outline:** which chant tones are never omitted (the phrase's first, its last, its
   highest, its goal tones), so the rule that keeps the melody recognizable is a measured
   one.

The output is a set of tables in the form the engine's other corpus tables take (C107, C108,
C110): per place in the phrase, the probability a chant tone is kept, repeated, omitted, and
the kinds and counts of added tones; the duration mix; the statement length. Every number
traceable to the pairing it came from. The tool belongs beside the other analyzers in
`Tools\PalestrinaCorpus` (a `ParaphraseAnalysis` project reading the corpus through
`CorpusLoader` and the chant corpus through the volpiano parser); its results go to
`Results\` and a `PARAPHRASE_ANALYSIS.md`.

**Who runs it** is the first question (§5): the corpus's measurements have been the Palestrina
thread's, asked for through `CORPUS_MEASUREMENTS_WANTED_<date>.md`; this thread wires the
numbers in. `CORPUS_MEASUREMENTS_WANTED_2026-11-04.md` states the request as above.

## 4. The design, in outline — to be settled from the measurement

A **ParaphrasePlanner** between the chant and the figure vocabulary: it takes the chant's
phrases and draws, from the tables of §3, each phrase's **paraphrased form** — which tones
are kept, where the ornaments go and of what kind, the rhythm — and hands a *paraphrased
chant* to `FigureVocabularyPlanner` and `FormPlanner` exactly where the plain chant goes
today. So the subjects, the scaffold and the vocabulary all derive from the paraphrase, and
nothing downstream changes. The draw is per point, so a subject restated later in the piece
can come back altered differently, as his do. The Subject source stays **Chant paraphrase**;
a plan setting keeps "as it stands" for the before side and for his comparison.

Decisions the measurement will frame (§5 puts them one at a time):

- **How much of the chant phrase a subject is.** Today four tones. If his points state the
  whole paraphrased phrase, the subject grows, or the subject stays the head and the rest of
  the phrase becomes the leader's planned continuation (a prescribed line after the head).
- **Where the alteration is drawn**: once per phrase for the piece, or afresh at each point.
- **The rhythm**: the paraphrase's durations from the measured mix, or the present head
  rhythm draw (C71) over the paraphrased tones.
- **Whether the followers** state the leader's paraphrase or their own.

## 5. The questions for him, in order

1. Who runs the measurement: the Palestrina thread, from `CORPUS_MEASUREMENTS_WANTED_2026-11-04.md`,
   or this thread? **His word, 2026-11-04: the Palestrina thread, through the wanted file;
   nothing built until he has looked at the results.**
2. (After the measurement) the subject's length: the head or the whole paraphrased phrase.
3. The draw: per phrase or per point.
4. The rhythm: measured durations or the C71 head rhythm.
5. The followers.

## 6. Limitations, stated up front

- **The pairing is by title**, from the literature; the match confirms or denies each.
  Some titled masses may prove cantus-firmus or parody treatments; they are then excluded,
  and the tables rest on fewer masses.
- **The chant corpus's melodies are manuscript variants**, not the Roman books Palestrina
  used; the match takes the nearest variant, and some alterations counted may be the
  variant's, not his. Six sources are not in the chant corpus at all.
- **The battery's entries are phrase starts of five or more notes** after a rest; a
  paraphrased statement that begins without a rest, or a point whose entries the clustering
  misses, is not seen. The share of points matched (§3.1) says how much is seen.
- **The chant's rhythm is Palestrina's invention**; the measured duration mix is his for
  these masses and will stand for all.
- **What changes when built:** every seeded piece under Chant paraphrase changes (the
  subjects, the scaffold, the vocabulary); the Subject tones setting's meaning may change
  (§4); his saved auditions of the paraphrase path become records of the old behaviour.
- **What stays unrepaired:** the open counterpoint questions of the day — the point count,
  the first-stretch floor, the entry on the arrival — are untouched by this stage.
- **Unknowable until measured:** how heavily he alters, how much of a phrase a point states,
  whether the followers vary; so no value in §4 can be chosen now.

## 7. Simplifications to be named before building (the C37.1 caveat applies to all)

- The alteration drawn from marginal tables per place in the phrase, not composed against
  the counterpoint the phrase will meet — the accepted interim for context-conditioned
  choice.
- The chant's phrase order kept as today (his masses mostly keep it; the measurement reports
  the exceptions).
- The scaffold stays silent material: the paraphrased phrase is the subject source, not a
  sounding voice.
