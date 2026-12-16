# Surface-Level (Motivic) Data for the Contrapuntal Generator
### Palestrina · Byrd · Lassus

## 0. How to read this document

This is a **sourced rule-set**, not a parameter dump. An honest statement of what the
literature does and does not contain:

- The cited works (Jeppesen, Zarlino, Meier, Burmeister/Rivera, Morley, Neighbour, Berger)
  supply **rules and categories** — what is licit, what is idiomatic, what is reserved.
- They almost never supply **numbers** — interval-frequency distributions, dissonance rates
  per metric level, cadence density per phrase, entry-interval distributions, subject-length
  distributions, composer-specific tolerance thresholds. Even Jeppesen, the most empirical,
  reasons from counted evidence but does not print the frequency tables a weighted generator
  needs.
- Therefore: **encode the grammar from the sources; derive the weights from a score corpus.**
  Section 10 lists exactly which quantities must be corpus-derived and where the scores live.

### Provenance tags (applied to every substantive item)

- **[COUNTABLE]** — directly observable and countable in the scores; textbook-standard
  common knowledge; safe to encode as a hard or near-hard rule.
- **[SOURCE:xxx]** — attributable to a specific verified source (see Register, §11).
- **[CORPUS]** — the qualitative rule is known/sourced, but any threshold, weight, frequency,
  or distribution must be derived from scores. The treatises do not give the number.
- **[DISPUTED]** — genuinely underdetermined; theorists disagree, or it is an editorial
  reconstruction. A deterministic engine must make an **explicit, logged** choice here.
- **[LEGEND]** — widely repeated but historically dubious. Do **not** encode as fact.

### Reference asymmetry across the three (the load-bearing meta-fact)

- **Palestrina** — best-codified surface, but retrospectively, via Jeppesen. The dissonance
  rules are empirically grounded (countable), which tempers the usual reification caution.
- **Lassus** — the only one of the three with a **contemporary** analyst working at the
  motivic surface: Burmeister (1606) analyses Lasso's *In me transierunt* in chapter 15.
  Strongest footing for word-figure work. [SOURCE:Burmeister]
- **Byrd** — a contemporary pedagogue (Morley, 1597, his own pupil) for English conventions,
  plus a first-rate modern study of the instrumental surface (Neighbour, 1978); thinner in
  period *vocal* theory, so more of his vocal-surface description is modern-analytic.

---

## 1. The single melodic line

### 1.1 Permitted melodic intervals (Palestrina baseline) [COUNTABLE] [SOURCE:Jeppesen-Cpt]

Ascending and descending, within a voice:
- Unison, m2, M2, m3, M3, P4, P5, P8 — freely.
- Ascending **m6** — permitted but sparing, conventionally followed by descent.
- Descending m6 — rare; M6 (either direction) — effectively avoided.
- 7ths, any augmented/diminished interval (esp. melodic tritone, aug 2nd), and intervals
  larger than an octave — avoided.

### 1.2 Leap treatment [COUNTABLE] [SOURCE:Jeppesen-Cpt]

- A leap larger than a third is typically **recovered**: change direction, proceed by step.
- Two successive leaps in the same direction: acceptable mainly when they outline a triad;
  avoid stacking large leaps.
- The melodic tritone across several notes (outlined mi–fa) is avoided; resolve by inflection
  (see §8) or reroute the line.

### 1.3 Contour and apex [COUNTABLE] [CORPUS]

- One melodic **climax** (high point) per phrase; approached and quit with care, not repeated
  within the phrase. [COUNTABLE]
- Stepwise motion predominates; the leap-to-step ratio is idiomatic but its **value is
  corpus-derived**. [CORPUS]
- Line ambitus per phrase typically within a 9th–10th. [COUNTABLE]

### 1.4 Differentiation across the three

- **Palestrina** — the baseline above; smoothest line, strict recovery. [COUNTABLE]
- **Byrd** — more angular subjects, wider leaps, weaker/looser recovery, harmonically charged
  contours; instrumental subjects the most abstract. [SOURCE:Neighbour] [CORPUS]
- **Lassus** — deliberately distorts the line for the word: a leap or chromatic step placed
  for meaning, not smoothness. Treat §1.1–1.2 as violable under a text-image trigger. [CORPUS]

> **Generator note.** §1.1 is a clean interval whitelist per composer. §1.2 is a
> state-machine rule (last-interval → permitted-next-interval set). §1.3 apex logic is a
> per-phrase constraint. Every *frequency* here is [CORPUS].

---

## 2. Dissonance treatment — the core of the surface

Jeppesen's empirical account of Palestrina's dissonance is the single best surface reference
in the field, and it is *countable*, not merely asserted. [SOURCE:Jeppesen-Diss]

### 2.1 Consonance/dissonance classification [COUNTABLE] [SOURCE:Zarlino-III]

- Consonances: unison, m3, M3, P5, m6, M6, P8 (+ compounds).
- The **P4** is dissonant against the lowest voice but consonant between upper voices; the
  "consonant fourth" is a special licensed case (see §2.2, consonant-fourth entry).

### 2.2 Licensed dissonance figures and their **metric gating** [COUNTABLE] [SOURCE:Jeppesen-Diss]

The gating principle is central: which dissonance is licensed depends on **rhythmic level**.
On shorter values (semiminim) more is allowed; on longer values essentially only the prepared
suspension.

| Figure | Approach / leave | Metric placement | Notes |
|---|---|---|---|
| Passing tone | step / step, same direction | weak (unaccented); accented PT rarer, restricted | freer at semiminim level |
| Neighbor tone | step / step, returns | weak | lower NT more common |
| Suspension | prepared (tied consonance) → dissonance → **down by step** to consonance | **dissonance on the strong beat** | see 2.3 |
| Nota cambiata | the "changing-note" figure: down a step, **leap down a third** (the dissonant 2nd note left by leap), up a step, up a step | weak-beat entry | the Palestrina cambiata |
| Consonant fourth | prepared, resolved within the cadential formula | strong, in cadential context | licensed 4th |
| Échappée (escape) | step approach, **leap away** | weak | rare |
| Anticipation (portamento) | anticipates the coming consonance | weak | short |

### 2.3 Suspension inventory [COUNTABLE] [SOURCE:Jeppesen-Diss]

- Upper-voice dissonant suspensions: **7–6, 4–3, 9–8 (2–1)**. Bass suspension: **2–3**.
- Resolution is **always downward by step** to a consonance; ornamented resolutions occur
  (a decorated descent) but the structural resolution is down-by-step.
- Chains of suspensions drive toward cadence (see §5).

### 2.4 Differentiation across the three

- **Palestrina** — the gated system above; departures are rare and deliberate. [COUNTABLE]
- **Byrd** — admits **exposed / less-prepared dissonance**, cross-relations, and the false
  relation as deliberate friction; the surface tolerates clashes Palestrina would smooth.
  [CORPUS] [SOURCE:Berger]
- **Lassus** — expressive and chromatic dissonance keyed to affect; wider licence, esp. under
  a pathopoeia trigger (see §6). [CORPUS] [SOURCE:Burmeister]

> **Generator note.** §2.2 is directly encodable as a table keyed by (interval-class,
> approach-interval, leave-interval, metric-position). The **metric-level thresholds** that
> decide "how strong a beat still tolerates a passing dissonance" are stated qualitatively by
> Jeppesen; the exact placement grid is encodable, but each composer's **tolerance rate** is
> [CORPUS]. Byrd's and Lassus's extra licences are best modeled as *added* permitted
> transitions with corpus-tuned probabilities, not as removal of the Palestrina rules.

---

## 3. Rhythm at the note level

### 3.1 Framework [COUNTABLE]

- Mensural values breve–semibreve–minim–semiminim–fusa over a tactus.
- Shortest values approached and quit by step; isolated very-short notes on strong beats
  avoided (Palestrina). Syncopation is realized primarily **as the suspension**.

### 3.2 Differentiation [CORPUS]

- **Palestrina** — famously even flow; low rhythmic entropy. [COUNTABLE]
- **Byrd** — admits hemiola and cross-rhythm, pronounced in the dance and keyboard music.
  [SOURCE:Neighbour]
- **Lassus** — rhythm tracks **speech-declamation** and shifts abruptly with the text image.
  [SOURCE:Burmeister]

> **Generator note.** The value-transition rules are encodable; rhythmic *density* and the
> rate of syncopation are [CORPUS]. Model Lassus's rhythm as text-accent-driven, not as an
> autonomous rhythmic grammar.

---

## 4. Soggetto construction and text underlay

Zarlino gives the actual period rules for fitting words to notes — real, citable, and
directly encodable. [SOURCE:Zarlino-III]

### 4.1 Underlay rules (Zarlino, paraphrased) [SOURCE:Zarlino-III] [COUNTABLE]

- Default **one syllable per note**.
- Melisma permitted on the penultimate syllable of a phrase, at cadences, and on long notes.
- No new syllable on a note shorter than a defined value (Zarlino restricts syllable changes
  on the shortest note-values / within runs).
- The note immediately after a ligature, and the note immediately after a dot, carry **no new
  syllable**.
- Align **accented/long syllables** with longer notes, higher pitches, and metrically strong
  positions.

### 4.2 Differentiation

- **Palestrina** — syllabic, homorhythmic clarity serving Counter-Reformation intelligibility.
  [COUNTABLE]
  - Note: the *Missa Papae Marcelli* "saved polyphony / mandated intelligibility" story is
    **[LEGEND]** — do not encode as a compositional cause.
- **Byrd** — English underlay conventions per Morley; the verse/full alternation shapes
  declamation. [SOURCE:Morley]
- **Lassus** — motif built *from the word-image*; underlay subordinate to depiction. [CORPUS]

> **Generator note.** §4.1 is a deterministic underlay filter (given a syllable stream and a
> rhythm, place syllables legally). Accent-to-strong-position alignment is a scoring function.

---

## 5. Cadential formulae at the voice-leading surface

Meier established the standard vocabulary of cadential voice-functions for exactly this
repertoire; his cadence discussion is the reference. [SOURCE:Meier]

### 5.1 Clausula (voice-function) inventory [SOURCE:Meier] [COUNTABLE]

- **Cantizans** — the "soprano" cadential motion, ascending by semitone to the final
  (ti → do); often ornamented with an under-third dip before resolving.
- **Tenorizans** — the suspending voice, 2 → 1 descent (the 7–6 or 4–3 suspension pair-half).
- **Bassizans** — the bass, leaping down a fifth / up a fourth at the close.
- **Altizans** — the filler voice (commonly holding or 5-degree motion).
- A structural cadence = **cantizans + tenorizans** (the essential suspension pair), with
  bassizans present when there is a true bass. [COUNTABLE]

### 5.2 Cadence types [COUNTABLE] [SOURCE:Meier]

- **Suspension cadence** (the norm): 7–6 or 4–3 into the close.
- **Phrygian cadence**: the half-step *descent* in the lower voice (fa → mi) characteristic of
  mode 3/4; the semitone is above, not below, the final.
- **Under-third (ornamented) cadence**: cantizans decorated with a dip to the 6th before the
  leading-tone resolution.
- **Plagal** motion — real in this repertoire but its theory is later; for Byrd/Morley
  specifically, see modern scholarship on the plagal cadence. [SOURCE:MTO-Plagal]

### 5.3 Cadence-degree hierarchy by mode [SOURCE:Meier] [DISPUTED-edges]

- Cadences privilege the **final**, then the **cofinal / reciting-tone (repercussa)**, then
  mediants. The ranked set of licit cadence degrees is mode-specific.
- The *exact* permissible-degree list per mode is given differently by different sources;
  treat the periphery as [DISPUTED] and log the chosen scheme.

### 5.4 The English cadence (Byrd-specific) [COUNTABLE] [SOURCE:Berger] [SOURCE:Neighbour]

- The **false-relation cadence**: sharpened and natural forms of the 7th degree sound in
  near-simultaneity across voices (the cross-relation), a Tallis/Byrd/Tomkins signature.
- Arises partly from **conflicting ficta** between voices (see §8). [SOURCE:Berger]

> **Generator note.** Cadences are the strongest, most encodable part of the surface: model
> each as a **voice-function assembly** (assign cantizans/tenorizans/bassizans/altizans to
> available voices, apply the suspension, inflect per mode). The English cadence is a
> composer-gated *option* at the cantizans, not a default.

---

## 6. Word-painting and rhetorical figures (the Lassus stronghold)

Burmeister (1606, trans. Rivera 1993) is the contemporary source and it is literally built on
Lasso; his chapter-15 analysis of *In me transierunt* is the founding worked example of the
figure tradition. **Take the exact roster and definitions from Rivera 1993 or from the modern
compendium Bartel 1997 — not from any summary, including this one.** [SOURCE:Burmeister]
[SOURCE:Bartel]

### 6.1 Figures securely in Burmeister's own roster [SOURCE:Burmeister]

Named here for orientation only; verify definitions in Rivera 1993:
- **Hypotyposis** — the umbrella figure of vivid text-depiction (word-painting).
- **Pathopoeia** — the affective figure using semitones/chromatic notes foreign to the mode.
- **Noema** — a homophonic/chordal insertion into a polyphonic texture, for emphasis/clarity.
- **Fuga (realis / imaginaria)** — imitation (real answer vs. "imaginary"/free).
- **Anaphora / repetitio**, **climax (gradatio)**, **hyperbole / hypobole** (exceeding the
  ambitus above / below), and further repetition and imitation figures.

### 6.2 Broader Figurenlehre terms — **later theorists, not Burmeister** [SOURCE:Bartel] [CAUTION]

These recur in generative discussion but come from **Nucius (1613), Kircher (1650),
Bernhard (c.1660), Walther (1708)** and others; Bartel 1997 compiles them. Attribute to the
Figurenlehre tradition, **not** to Burmeister or to Lassus's own practice:
- **Anabasis / catabasis** — ascent for rising/heaven, descent for falling/death/hell.
- **Saltus duriusculus** — the "harsh leap," a dissonant/diminished melodic leap for painful
  words.
- **Suspiratio (tmesis)** — a rest as sigh/breath.
- **Circulatio** — a circling melodic figure.
- **Eye-music** — black notation for night/darkness/death (notational, not audible).

### 6.3 Differentiation

- **Lassus** — saturated with these; the concatenation of figures across a piece *is* the
  large-scale contour. [SOURCE:Burmeister]
- **Byrd** — selective (recusant motets, madrigalian anthems). [CORPUS]
- **Palestrina** — sparing, under liturgical restraint. [COUNTABLE]

> **Generator note.** Model figures as **text-triggered local rewrite rules**: a lexical/
> semantic trigger in the text licenses a specific motivic transformation (e.g. "descendit"
> → catabasis contour; a lament word → pathopoeia semitone). Keep a hard boundary in the data
> between *Burmeister's own figures* (period, Lassus-grounded) and *later Figurenlehre*
> (retrospective) — this is exactly where invented attributions creep in.

---

## 7. Instrumental figuration (Byrd-specific; no vocal counterpart)

Neighbour is the reference. [SOURCE:Neighbour]

- **Division / diminution** technique over grounds; the variation-set figuration trajectory
  (accumulating density, registral ascent, rhythmic diminution across the cycle). [COUNTABLE]
- **Ornament signs** (single- and double-stroke) — their precise realization is genuinely
  **[DISPUTED]**; do not encode a definite interpretation. [DISPUTED]
- Neighbour catalogues the instrumental works with a numbering (e.g. **Neighbour F1** = the
  six-part fantasia); use as stable identifiers if referencing pieces. [SOURCE:Neighbour]

> **Generator note.** The actual figuration vocabulary is not in the prose sources — it is in
> the scores. Derive it from **Musica Britannica** (Byrd keyboard, ed. Alan Brown) and the
> consort volumes; see §10/§11. [CORPUS]

---

## 8. Musica ficta / accidental inflection

Berger is the verified reference for the theory from Marchetto to Zarlino. [SOURCE:Berger]

### 8.1 Principles [SOURCE:Berger] [COUNTABLE-as-principle]

- **Cadential leading tone**: raise the 7th to a semitone below the final at cadences
  (except Phrygian, where the structural semitone is above the final).
- **Una nota super la**: the note a step above *la* is sung *fa* — soften to avoid exceeding
  the hexachord (e.g. B→B♭ above A), part of the mi–fa / tritone-avoidance rule.
- **Avoid mi-against-fa**: inflect to remove melodic and vertical tritones.
- Increasingly, a **raised third at the final chord** (Picardy-like) at full closes.

### 8.2 Status — flag hard [DISPUTED]

- Ficta is an **editorial reconstruction**: the sources give *principles*, not a deterministic
  algorithm, and scholars disagree on specific applications.
- Byrd's cross-relations arise partly from **conflicting ficta** resolved differently in
  different voices. [SOURCE:Berger]

> **Generator note.** This is the point in the pipeline where determinism must make an
> **explicit, logged, seed-stable** choice. Encode the principles as an ordered rule cascade
> (cadential inflection → tritone avoidance → una-nota-super-la), and record every applied
> inflection in provenance so the decision is reproducible and auditable. Do not present ficta
> output as "the" correct reading.

---

## 9. Affect ↔ mode associations (sourced, but internally contested)

Useful as **annotated defaults**, not universals — theorists disagree, so log the chosen
scheme. [DISPUTED]

- **Mode 3 (Phrygian) = lamentation / mournful subjects**: categorized so by multiple period
  sources — Glarean (1547), Zarlino (1558), and others — per Anne Smith, *The Performance of
  16th-Century Music* (2011), pp. 179–185. [SOURCE:Smith-2011]
- Zarlino, *Le istitutioni harmoniche* Book IV (On the Modes, ch. 21, Cohen trans.) discusses
  modes suited to sad / mournful / supplicatory texts. [SOURCE:Zarlino-IV]
- The **full** mode-ethos table varies substantially between Glarean and Zarlino and later
  writers; do **not** encode a single clean table as fact. Point the engine at Zarlino IV +
  Smith 2011 for the contested fuller scheme. [DISPUTED]

---

## 10. What NO source gives you — must be corpus-derived

The treatises give the **grammar**; a weighted/stochastic generator needs the **statistics**,
which live only in the scores. Derive these per composer (and ideally per genre/mode):

1. **Interval-frequency distribution** of the melodic line (size and direction). [CORPUS]
2. **Leap-size probabilities** and post-leap recovery rates. [CORPUS]
3. **Dissonance rate per metric level** (how often each licensed figure actually occurs, and
   the true tolerance on stronger beats). [CORPUS]
4. **Suspension-type frequencies** (7–6 vs 4–3 vs 2–3 vs 9–8) and chaining lengths. [CORPUS]
5. **Cadence density** (cadences per phrase / per section) and cadence-type frequencies,
   including how often cadences are evaded vs. articulated (the P vs. B contrast, quantified).
   [CORPUS]
6. **Imitative entry-interval distribution** (time and pitch interval between successive point
   entries) and **subject-length distribution**. [CORPUS]
7. **Rhythmic density / value-transition** statistics; syncopation rate. [CORPUS]
8. **Figure incidence** (Lassus): frequency and text-trigger mapping of each rhetorical figure.
   [CORPUS]
9. **Byrd instrumental figuration** vocabulary and division patterns. [CORPUS]
10. **Ficta application rates** and the specific conflict-resolution choices (for reproducing
    English cross-relations at the right frequency). [CORPUS]

### Where the notes live (for corpus derivation)

- **Palestrina** — Breitkopf *Werke* (Haberl et al.) and the Casimiri edition; much on
  IMSLP/CPDL (public domain). [verify per-piece edition]
- **Lassus** — *Sämtliche Werke*, ed. F. X. Haberl & A. Sandberger (Breitkopf, 1894–1926) —
  this edition is named in Rivera's Burmeister volume. [SOURCE:Burmeister]
- **Byrd** — *The Byrd Edition* (Stainer & Bell, ed. Philip Brett et al.) for vocal;
  *Musica Britannica* (keyboard ed. Alan Brown) for instrumental. [verify volume per piece]

> **Honesty flag for the build.** Any parameter file that puts *numbers* against items
> 1–10 must cite the corpus and method used to derive them. Numbers not so derived are
> placeholders and must be labeled as such — never presented as sourced from the treatises.

---

## 11. Source register (verified this session)

**Period / primary**
- **[Zarlino-III]** Gioseffo Zarlino, *The Art of Counterpoint: Part Three of Le istitutioni
  harmoniche* (1558), trans. Guy A. Marco & Claude V. Palisca (New Haven: Yale Univ. Press,
  1968; also Norton).
- **[Zarlino-IV]** Gioseffo Zarlino, *On the Modes: Part Four of Le istitutioni harmoniche*
  (1558), trans. Vered Cohen, ed. Claude V. Palisca (New Haven: Yale Univ. Press, 1983).
- **[Burmeister]** Joachim Burmeister, *Musica poetica* (Rostock, 1606); ed. & trans. Benito
  V. Rivera as *Musical Poetics* (New Haven: Yale Univ. Press, Music Theory Translation
  Series, 1993). The Lasso *In me transierunt* analysis is chapter 15. (Motet source: Lasso,
  *Sacrae cantiones quinque vocum*, Nuremberg, 1562.)
- **[Morley]** Thomas Morley, *A Plaine and Easie Introduction to Practicall Musicke* (London:
  Peter Short, 1597); modern ed. R. Alec Harman (London: Dent, 1952); facs. Da Capo, 1969.

**Modern scholarship**
- **[Jeppesen-Diss]** Knud Jeppesen, *The Style of Palestrina and the Dissonance* (orig.
  Danish, *Palestrinastil med særligt henblik paa dissonansbehandlingen*; Eng. Oxford Univ.
  Press, 2nd ed. 1946; Dover reprint 1970). The empirical dissonance study.
- **[Jeppesen-Cpt]** Knud Jeppesen, *Counterpoint: The Polyphonic Vocal Style of the
  Sixteenth Century*, trans. Glen Haydon (Prentice-Hall, 1939; Dover reprint). — melodic/line
  norms. [bibliographic details not re-verified this session; confirm translator/date before
  citing in print]
- **[Meier]** Bernhard Meier, *The Modes of Classical Vocal Polyphony: Described According to
  the Sources*, trans. Ellen S. Beebe (New York: Broude Brothers, 1988; orig. *Die Tonarten
  der klassischen Vokalpolyphonie*, Utrecht, 1974). Cadential-voice vocabulary ~pp. 90–101.
- **[Neighbour]** Oliver Neighbour, *The Consort and Keyboard Music of William Byrd* (=*The
  Music of William Byrd*, vol. 3; London: Faber & Faber; Berkeley: Univ. of California Press,
  1978). Companion: Joseph Kerman, *The Masses and Motets of William Byrd* (vol. 1; Faber,
  1981).
- **[Berger]** Karol Berger, *Musica Ficta: Theories of Accidental Inflections in Vocal
  Polyphony from Marchetto da Padova to Gioseffo Zarlino* (Cambridge Univ. Press, 1987).
- **[Bartel]** Dietrich Bartel, *Musica Poetica: Musical-Rhetorical Figures in German Baroque
  Music* (Univ. of Nebraska Press, 1997). — modern compendium of the figures; use for the
  broader Figurenlehre roster (§6.2).
- **[Smith-2011]** Anne Smith, *The Performance of 16th-Century Music* (Oxford Univ. Press,
  2011), esp. pp. 144, 179–185. — mode-affect associations; Burmeister's sectioning.
- **[MTO-Plagal]** Megan Kaes Long, "Reassessing the Plagal Cadence in Byrd and Morley,"
  *Music Theory Online* 28.3 (2022) — Byrd/Morley cadential surface, modern.

**Do-not-encode / caution flags recorded above**
- *Missa Papae Marcelli* intelligibility narrative — [LEGEND] (§4.2).
- Full mode-ethos table — [DISPUTED] (§9).
- Byrd ornament-sign realization — [DISPUTED] (§7).
- Ficta specific applications — [DISPUTED] (§8.2).
- Later Figurenlehre terms attributed to Burmeister/Lassus — [CAUTION] (§6.2).

---

*Compiled with bibliography verified against library/publisher records and treatise-edition
data. Musical conventions stated are standard, countable-from-score practice except where
tagged otherwise; no numeric parameters are asserted as coming from the treatises, because
the treatises do not contain them.*
