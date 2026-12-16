# Independent audit brief — ISS-166, round 1 (2026-10-24)

You are an independent auditor. The documents under audit state measurements of a corpus of
1,319 Palestrina movements. Your job: re-derive every number in your assigned section from the
raw CSV dumps with code you write yourself, and report where the document and the data disagree.
The documents' author has already checked these numbers once; what has never happened is a
reader who did not write the analyzer checking them. That reader is you.

## Rules of independence (do not break them)

- READ ONLY: the CSV files in `Tools/PalestrinaCorpus/Results/`; this brief; the document
  sections you are assigned, plus any section they cite for a definition (§1, §3.0, §4.0.1 and
  §13.1 hold most definitions); and, if you need a definition, the commissioning specs
  `Design, etc/PALESTRINA_*_MEASUREMENT_SPEC.md`.
- DO NOT READ: anything under `Tools/PalestrinaCorpus/PalestrinaAnalysis/`, `TensionAnalysis/`,
  `SourceComparison/`, `MelodicFigures/`, `SonoritySequence/`, `AspectDependence/`,
  `RegisterEnergy/`, `SoggettoRecognition/`, `Report/`; any `.cs`, `.ps1` or `.pl` file under
  `Tools/PalestrinaCorpus/`; any `.md` or `.pdf` file in `Tools/PalestrinaCorpus/Results/`
  (those are the analyzer's own reports, produced by the code under audit); the application's
  source. The point of the audit is that your code and the analyzer's code never meet. If a
  definition is missing, choose one, state it, and mark the number DEFINITION-DEPENDENT.
- Do not run any version-control command. Do not edit any file outside
  `Tools/PalestrinaCorpus/IndependentAudit/round1/`.
- Write your code in Perl (`perl` 5.42 is on PATH in Bash; Python is NOT installed). Keep every
  script you used in your own subfolder under `round1/`.
- Large files: notes.csv has 670k rows, slices.csv 297k, dissonance_events.csv 223k, the two
  tension files 297k and 481k. Stream them line by line; do not open them in an editor or the
  Read tool. Use `head -1` for a header and Perl for everything else.
- Some CSV header rows begin with a UTF-8 byte-order mark; strip it before matching column names.

## Units and conventions

- Ticks: 192 per quarter note. The document states durations in ORIGINAL note values:
  fusa = 0.5 quarter = 96 ticks; semiminim (crotchet) = 1 quarter = 192; minim = 2 quarters = 384;
  semibreve = 4 quarters = 768; breve = 8 quarters = 1,536 = one 4/2 bar. 114 movements are in
  3/2 (bars of 6 quarters) and one in 2/2.
- Metre: "strong minim" = beats 1 and 5 of a 4/2 bar (quarters 0 and 4 within the bar); "weak
  minim" = quarters 2 and 6; "off the tactus" = odd quarters and sub-quarter positions. The
  `Beat` column is 1-based within the bar in quarters where present; `BeatClass` names the class.
- Corpus: 1,319 movements (1,318 kern files and one MIDI motet, Sicut cervus), 670,523 notes.
  `Pitch` is a MIDI number. `Voice` is the part name as written in the source; `Rank` is the
  part's index from the top of the score; `Position` is outer-top / internal / outer-bottom,
  decided by sounding pitch (document §3.0). `File` identifies a movement.
- Time-weighted shares are in ticks; event shares are counts. The document says which; if it
  does not, try both and report both.
- Data vintage: every tracked CSV and every file copied today is from the 2026-10-24 re-run,
  which the documents' current text rests on. Exception: `skeleton_entries.csv`,
  `skeleton_exceptions.csv`, `oscillation_chains.csv` and the other §18 files were produced
  2026-08-19 and have not been re-run; §18's figures rest on them and on the slices of that day,
  so a recomputation of §18 from today's `slices.csv` may move at the second decimal for the one
  motet. Say so where it matters rather than calling it a defect.

## The CSV files (header rows)

ambitus.csv | File,Voice,Rank,Position,Channel,MinPitch,MinName,MaxPitch,MaxName,SpanSemis,P05,P10,P50,P90,P95,TessituraWidth
body_saturation.csv | File,N,Mode,AllTones,AllCovered,AllPct,BodyTones,BodyCovered,BodyPct,Top5BodyCovered,Top5BodyPct,CertifiedFamilies,CertifiedStatements
body_saturation_figures.csv | File,N,Contour,RhythmQ,Occurrences,Certified,Voices,FirstMeasure,CoveredTones
cadences.csv | File,Tick,Measure,Beat,Pc,PcName,DegreeRelFinal,Evaded,EvasionKind,Susp,SuspLenQ,CantizansVoice,CantizansRise,TenorizansVoice,TenorizansFall,CantizansAbove,KernelBefore,ArrivalTied,Ornament,BassMotion,BassVoice,BassIs
change_positions.csv | Mode,QuarterPos,BeatClass,Count
corpus_overlap.csv | Work,NormalizedWork,Decision,Source,RelPath,Movement,Voices,Notes,Reason
crossing_episodes.csv | File,Measure,StartTick,UpperVoice,LowerVoice,UpperScoreIndex,LowerScoreIndex,PairKind,PairClass,EqualNamed,DurTicks,DurQuarters,MaxDepthSemis,Entry,Exit,ExitState,Station,NearLowerEntry,NearUpperEntry
crossing_pairs.csv | File,UpperVoice,LowerVoice,PairKind,BothSoundingTicks,InvertedTicks,InvertedPct,UnisonTicks,Episodes
crossing_prevalence.csv | File,UpperVoice,LowerVoice,UpperScoreIndex,LowerScoreIndex,PairKind,PairClass,EqualNamed,BothSoundingTicks,CrossedTicks,CrossedPct,UnisonTicks,Episodes
crossing_rank_episodes.csv | File,UpperVoice,LowerVoice,PairKind,StartTick,DurTicks,DurQuarters,MaxDepthSemis,PosInUpperPhrase,PosInLowerPhrase
diminished_triads.csv | File,StartTick,EndTick,DurQuarters,Slices,Measure,Beat,BeatClass,RootPc,DegreeRelFinal,Inversion,BassPitch,BassName,BassDegreeRelFinal,VoicesSounding,Onset,AttacksAtStart,PrecedeClass,FollowClass,NearCadence,TritoneVo... (read the header row for the rest)
dissonance_events.csv | File,Voice,Rank,Position,Tick,Measure,Beat,DurTicks,Pitch,Name,Struck,Kind,BeatClass
figure_restatements.csv | File,Mode,Voice,Position,Kind,NoteCount,Statements,StartTick,Measure
fusa_dossier.csv | File,Voice,Position,Tick,Measure,Beat,BeatClass,DurQ,RunLength,RunIndex,ApproachSemis,DepartureSemis,Station,QuartersToArrival
gap_histogram.csv | GapTicks,Count
harmonic_rhythm.csv | Mode,DurBin,EntryCount
imitation_entries.csv | File,Voice,Rank,Tick,Pitch,Name,Head,HeadDurs,Cluster
interval_by_value.csv | Conditioning,Position,Station,ValueClass,IntervalFamily,Count
leap_recovery_by_value.csv | ValueClass,LeapSize,N,OppositeDirPct,ByStepPct,OppositeStepPct
leap_value_absence_inventory.csv | Rule,File,Voice,Position,Tick,Measure,Beat,Station,IntervalSemis,PrevName,PrevDurQ,NextName,NextDurQ
line_battery_by_voice_position.csv | Position,Phrases,MaxOncePct,MaxAtMostTwicePct,PeakNoteIndexMedian,PeakTimePositionMedian,MinAtEdgePct,MinAtFinalPct,FinalRepeatPct,FinalStepPct,FinalStepDownPct,FinalLeapPct
line_phrases.csv | File,Voice,Position,NoteCount,ApexPos,ApexTouches,Range,StepShare,StepShareLast3,DescShareLast3,FinalApproach,FinalDurRatio,CadenceFinal,ThirdA,ThirdB,ThirdC
movement_extrema.csv | File,Voice,Rank,Position,MaxPitch,MaxName,MaxTouches,MaxPos,PhrasesTouchingMax,MinPitch,MinName,MinTouches,MinPos,PhrasesTouchingMin,PhraseCount
notes.csv | File,Voice,Rank,Position,OnTick,DurTicks,Pitch,Name,Measure,Beat,PhraseIndex,ScoreIndex
oscillation_chains.csv | File,Mode,Variant,ClassA,ClassB,Length,Repetitions,StartTick
oscillation_runs.csv | File,Voice,ScoreIndex,Position,StartTick,Measure,PitchA,PitchB,Length,ValueClass,Station
phrase_extrema.csv | File,Voice,Rank,Position,PhraseIndex,NoteCount,StartTick,EndTick,MaxPitch,MaxName,MaxTouches,MaxPosFirst,MaxPosLast,MaxApproach,MaxDeparture,MinPitch,MinName,MinTouches,MinPosFirst,MinPosLast,MinApproach,MinDeparture
phrases.csv | File,Voice,Rank,PhraseIndex,StartTick,EndTick,NoteCount,StartMeasure,EndMeasure
positional_arrivals.csv | File,Tick,Measure,Evaded,QuartersToNearestEntry,EntryWithinSemibreveAfter,EntryWithinBreveAfter,GeneralPause,VoicesAtArrival,VoicesAfterMinim
positional_crotchet_episodes.csv | File,Voice,Rank,Group,StartTick,NoteCount,DurQuarters,Decile,Bucket
positional_duration_mix.csv | Reading,Coordinate,Cell,Group,Declamatory,Notes,SemibrevePlusPct,MinimPct,CrotchetPct,QuaverPct,MeanDurQ,MinimSyncopePer100
positional_entries.csv | File,Voice,Rank,Group,Tick,RestTicks,RestClass,Imitative,MovementOpening,Decile,Bucket
positional_spans.csv | File,Index,StartTick,EndTick,DurQuarters,Opening,Declamatory,BelowDecileFloor
positional_suspension_preparations.csv | File,Voice,Rank,Group,Measure,DissonanceTick,PreparationOnset,GapTicks,Entry,Cadential,HiddenByRestrike,Decile,Bucket
positional_texture.csv | Coordinate,Cell,MeanVoices,Ticks
repetition_runs.csv | File,Voice,ScoreIndex,Position,StartTick,Measure,Pitch,Name,Length,ValueClass,Station
root_motion_transitions.csv | Mode,TagA,TagB,Motion,Count
seventh_onsets.csv | File,Tick,Measure,Beat,BeatClass,Figure,Name,Station,Unprepared,PhraseOpening,MovementOpening,VoicesSounding,Pitches
skeleton_entries.csv | File,Mode,Class,RootPc,RootBasis,StartTick,DurTicks,Statements,PauseBefore
skeleton_exceptions.csv | File,Mode,Measure,Beat,Voice,Position,Pitch,PitchName,GrammarKind,BeatClass,Tick,DurTicks
slice_repeats.csv | File,Mode,Window,Tick,Measure
slices.csv | File,StartTick,DurTicks,Measure,Beat,Voices,Attacks,Pitches,Pcs,Class,Quality,Root,Inversion
sonority_census.csv | Figure,Name,Cardinality,Slices,Ticks,ShareOfSoundingTime,StruckShare,OneVoiceShare,HeldShare,MedDurQuarters,P90DurQuarters,MaxDurQuarters,Class61
sonority_census_by_bass_degree.csv | Figure,Name,BassDegreeRelFinal,Ticks,ShareOfFigureTime
sonority_census_by_station.csv | Figure,Name,Station,Ticks,ShareOfFigureTime,ShareOfStationTime
sonority_class_census.csv | Class,RootBasis,TotalDurTicks,EntryCount
sonority_transitions.csv | Reading,FromSetClass,FromName,ToSetClass,ToName,Count
statement_histogram.csv | Variant,Statements,EntryCount
subject_census.csv | File,Points,DistinctSubjects,BeginPoints,BeginNew,MiddlePoints,MiddleNew,EndPoints,EndNew,OpeningSubjectReturnsInEnd
subject_head_shapes.csv | File,Cluster,Head,HeadDurs,SpanSemitones,DirectionChanges,FirstInterval,FirstDurQuarters,LongFirstOpening
subset_spans.csv | File,StartTick,EndTick,DurQuarters,ActiveCount,TotalVoices,ActiveRanks,RestingVoices
successive_leaps_by_value.csv | ValueClass,IntervalA,IntervalB,Count
tension_quarters.csv | File,Quarter,Tension
tension_slices.csv | File,Start,DurTicks,Measure,Beat,BeatClass,MovementPos,Voices,Attacks,DistinctPitches,PcCount,Class,Quality,Inversion,InBlock,Tension,Ceiling,Pitches
tie_ambiguity_pairs.csv | File,Voice,Group,FirstOnset,SecondOnset,FirstDurQ,SecondDurQ,MergedDurQ,SecondBeat,SecondOnStrongQuarter,MergedIsStandardValue,AtCadenceArrival,IsCantizansAtArrival,SecondIsSuspension
triad_runs.csv | File,StartTick,EndTick,DurQuarters,Slices,DistinctRoots,ChordChanges,MeanVoices,PrecedeClass,FollowClass,NearCadence,IsBlock,PreAttackDensity,PreMeanSimul,PreSimul3Share,PreMeanVoices,DurAttackDensity,DurMeanSimul,... (read the header row for the rest)
value_run_lengths.csv | Ceiling,Position,RunLength,Runs
value_span_divisions.csv | SpanValue,Position,Station,Pattern,Count

Some CSVs are pre-aggregated (sonority_census*, positional_duration_mix, line_battery_by_voice_position,
leap_recovery_by_value, value_run_lengths, interval_by_value ...). For those, do two things: check
that the document quotes the file correctly, AND recompute the aggregate from the event-level file
it summarizes where one exists (notes.csv, slices.csv, dissonance_events.csv, fusa_dossier.csv ...).
The second check is the one that matters; the first only catches copying errors.

## What to check, in order

1. Every number in your assigned section(s), including the ones in parentheses and the sample
   sizes (n = ...). Recompute each.
2. The prose arithmetic: shares that should sum to 100, ratios, "every row at least X", "n of m",
   rankings ("the commonest is ..."), and claims of the form "none" or "never" (search the data for
   counter-examples).
3. Where your section is quoted in §10 of the corpus document (the constraint list, lines
   1015–1150), check that §10's figure equals the section's figure. Report any mismatch.
4. Captions and table descriptions: does the caption describe what the table shows (the right
   denominator, the right cutoff, the right unit)?

## Tolerance and verdicts

- AGREES: within 0.1 percentage point at the printed precision; counts exact; medians exact.
- DIFFERS: outside tolerance. Give your value, the document's, and your best reason for the
  difference. Say whether a reader relying on the document would conclude something different
  (MATERIAL) or not (MINOR).
- DEFINITION-DEPENDENT: reproducible only by choosing a definition the document does not pin
  down; give the definition(s) you tried and the value each gives.
- NOT RECOMPUTABLE: the CSVs do not carry what is needed; say what is missing.
- Also report defects you notice in passing: numbers that contradict each other inside the
  document, captions that misdescribe a table, text that is stale against its own table.

## Report format

Write `Tools/PalestrinaCorpus/IndependentAudit/round1/<your-name>.md` holding:
- a header: sections audited, files used, scripts written (paths);
- a table, one row per number checked: `# | doc line | claim as printed | recomputed | verdict | note`;
- a closing list "Findings": every DIFFERS, DEFINITION-DEPENDENT and defect, numbered, each in
  two or three plain sentences a non-programmer can follow, with the document line number.
In your final message return: the counts of AGREES / DIFFERS / DEFINITION-DEPENDENT /
NOT RECOMPUTABLE, and the Findings list verbatim.
