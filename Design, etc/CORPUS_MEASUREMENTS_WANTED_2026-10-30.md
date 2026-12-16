# Corpus measurements the counterpoint thread needs (2026-10-30)

Written for the PALESTRINA thread (`Branches\Zylafaun-palestrina`, `wip/palestrina-statistics`),
at his word ("yes", 2026-10-30, to the question whether to add these to the list). The
2026-10-27 list (`CORPUS_MEASUREMENTS_WANTED_2026-10-27.md`) is done; this is a new list.
Items 1 and 2 are for the counterpoint AGENT, which fills a span of an existing score
around voices already standing in it (RULINGS C62 first amendment). They were raised by the
per-piece range draw (RULINGS C62 fourth amendment; `Design, etc\WRITING_THE_VOICES_TOGETHER_PLAN.md`
§3.7–§3.8, the counterpoint tree). Item 3 was added later the same day at his "yes"; it
tests the engine's rules against Palestrina's own notes (plan §3.11) and WAITS on a rule
check the counterpoint thread has to supply first (see the item).

**Conventions, the same as the 2026-10-27 list and report §21:** voice positions as §21
names them (outer-top, internal above the tenor, the tenor, internal below the tenor,
outer-bottom; the tenor chosen as §21 chooses it); a voice's compass is its lowest and
highest note, its 80% band the duration-weighted 10th and 90th percentile pitch; the final is
the lowest note of the concluding sonority, as a pitch; pitches in semitones; distributions as
decile rows plus a median and n; by mode where n allows, and pooled. Add the rows to
`PALESTRINA_ANALYSIS.md` as new sections, the CSVs to `Results`.

## Item 1. Every pair of voice positions against each other, and one row per movement

(a) For every ORDERED PAIR of positions present in a movement (not only each position
against the tenor, which §21a already gives): low − low, high − high, p10 − p10,
p90 − p90; medians, deciles, n; pooled and by mode. Where a movement has two voices in one
position (two internal voices above the tenor), report the pair within the position too.

(b) A CSV with ONE ROW PER VOICE PER MOVEMENT: file, mode (as `CorpusModel.Mode` names it),
the final as a pitch, the voice, its position, whether it is the tenor, its lowest, highest,
p10 and p90. (`Results\ambitus.csv` has every voice's compass but neither the mode nor the
final; this row joins them.) From it the counterpoint thread can draw a whole movement's set
of compasses at once, keeping how the voices vary together, which no table of medians and
deciles keeps.

**Grounds:** in agent mode a voice that has no notes elsewhere in the score is placed against
the voices that stand in the span. §21a measures each position against the tenor only; when
the voice to be written IS the tenor, or the soprano and bass are given and the alto is
written, the agent would have to reach the missing voice through the tenor, adding two
spreads together. The pair rows (a) and the joint rows (b) remove that.

## Item 2. A voice's compass over a stretch shorter than the movement

For stretches of 1, 2, 4, 8 and 16 measures (as the source bars them), laid end to end
across each movement, and separately for each phrase (the corpus's phrase rule, phrases of
≥ 4 notes), per position and per voice:

- (a) the stretch's span (its highest note − its lowest), and that span as a share of the
  voice's movement span;
- (b) where the stretch's compass sits in the movement's: stretch lowest − movement lowest,
  and movement highest − stretch highest;
- (c) the stretch's lowest and highest note against the final.

A stretch in which the voice is silent throughout is left out; count them. Medians, deciles,
n, by stretch length.

**Grounds:** the engine's voices fill whatever range they are given to both of its edges
(plan §3.7 and §3.8: in nearly every piece each voice touches both edges of its window). The
corpus's ranges are whole-movement ranges. Given a whole-movement range over a span of four
bars, the agent would carry the voice across its whole movement range inside those four bars.
The agent needs how much of its range Palestrina's voice uses over a span of a given length,
and where in its range that span sits.

## Item 3. The engine's rules run over Palestrina's own notes

His question (2026-10-30): "How often does Palestrina leave the unison as the only pitch?"
"The only legal pitch" belongs to the engine's rules, not to Palestrina, so the measure is
to put his music through those rules. At each note of each voice, the other voices standing
as his score has them and the voice's own preceding notes as he wrote them:

- (a) the set of pitches the engine's rules would allow for that note (the same refusals
  the four-voice search applies when it chooses a pitch: mode, banned melodic intervals,
  the vertical dissonance gate, the high-note law, chromatic steps and the rest);
- (b) how often that set holds ONE pitch only, and how often that one pitch is a unison with
  another voice; by position and pooled;
- (c) how often the set does NOT hold the note he wrote, and which rule refused it, counted
  per rule.

**It waits on the counterpoint thread, in part.** The engine's refusals were written inside
the search's decision step and read the search's own state. The counterpoint thread is
separating them into stand-alone rules (RULINGS C98), in stages:

- STAGE ONE EXISTS (2026-10-30, reaching the Palestrina tree at the next full merge):
  `Services\Generators\Counterpoint\JointVoiceSearch\LineRefusalRules.cs`. The six line
  rules — out of mode (with the cadential ficta exception), the banned melodic intervals,
  the high-note law, the piece's last bass note, the arrival leap at a close, the chromatic
  step. Build one `LineNoteFacts` per note and call `LineRefusalRules.Refusals(facts,
  pitch)` (every rule refusing that pitch, by name) or `AllowedPitches(facts, low, high)`.
  For a finished score the counterpoint thread suggests: the phrase = the stretch ending at
  one of report §22's structural cadences; the phrase final = the pitch that cadence
  resolves to; the closing attack = the voice's note sounding at the arrival; "last or
  penultimate given note" = the last two semibreves before the arrival; the bottom voice =
  the outer-bottom position; `PhraseHasActivePlan` false (his scores carry no plans);
  value classes from `MelodicValueClasses.ClassOf` on the note's length in engine
  chronons; "on the minim grid" = attacked on a minim of the semibreve (the corpus's
  quarter is the engine's minim). Say in the report which equivalents were used.
- STAGE TWO EXISTS (2026-10-30, same day): `DissonanceRefusalRules.cs` (the pair gate of
  the treatment grammar, the consonance ceiling, the preparation and resolution of a
  suspended tone, the resolution a voice owes) and — the entry point to use —
  `FinishedScoreRuleCheck.cs`. Build a `FinishedScore` per movement: the voices top to
  bottom, each its notes as `ScoreNote(Start, Length, Pitch)` in engine chronons
  (`ChrononTime.CHRONONS_PER_WHOLE_NOTE` per semibreve; the corpus's quarter is the engine's
  minim); the movement's mode as a `ModeContext`; and the cadence arrivals (report §22's
  structural cadences: the arrival instant and the pitch it resolves to). Give it the
  Palestrina style: `new TreatmentGrammarDissonanceJudge()`, `new
  SonorityTensionOracle(mode).CreatePolicy()`, `PalestrinaCorpusProfiles.Sonority`,
  `PalestrinaCorpusProfiles.Melodic`. Then `FinishedScoreRuleCheck.Check(score, style,
  voice, noteIndex, lowest, highest)` gives the refusals of his written pitch and every
  pitch in the range no rule refuses; `Refusals(...)` gives one pitch's refusals by name.
  It replaces the line-rule suggestions above (it builds those facts itself). The ways it
  reads a score are listed in the class's summary and in RULINGS C98; say in the report
  if any of them misfit his music.

Parts (a), (b) and (c) can all be measured now. For (a) and (b) a sensible range is the
voice's own compass in the movement; report the share of his notes where only one pitch
is allowed, and of those, the share where that pitch is a unison with another voice. It
is slow per note (the tension of each vertical is computed afresh); a sample of movements
is enough if the whole corpus takes too long — say which.

**Grounds:** the four-voice search now writes about 10 unisons per piece where its rules
leave the unison as the only legal pitch (plan §3.11, after rulings C96 and C97). If
Palestrina's notes rarely meet that situation, the rules corner the voices more than his
practice does. If the rules often refuse his own notes, those rules are stricter than he
is, which is worth knowing in any case.

## What the counterpoint thread does with them

Item 1 → placing a voice the agent writes against the voices already standing in the span,
and drawing a whole piece's set of ranges at once in the test bed. Item 2 → the range an
agent's voice is given over a span of a given length. Item 3 → which rules to loosen, and
the remaining unison gap. Nothing is wired until the numbers exist.
