# Palestrina corpus analysis

Statistical measurement of a 37-file Palestrina corpus, and the results that measurement
produced. The numbers here are the corpus evidence behind ISS-093 and the two heuristics
documents in `Design, etc\`:

- `PALESTRINA_CORPUS_HEURISTICS.md` — heuristics 1–35
- `PALESTRINA_TENSION_HEURISTICS.md` — heuristics T1–T15

## The MIDI files are NOT in this repository, and that is deliberate

**Palestrina's music is public domain.** He died in 1594, so the compositions themselves
are out of copyright everywhere.

**The MIDI files are not the compositions.** They are score-derived realizations made by a
third party — Learn Choral Music (`learnchoralmusic.co.uk`), which publishes them as
rehearsal aids. A transcription is a separate piece of work from the music it transcribes,
and this project has no permission to redistribute those files. So it does not: no MIDI is
committed here, and none is bundled with Zylafaun.

**What this project does keep is measurements.** Counting how often a suspension resolves
by step, or where a phrase's highest note falls, produces numbers about the music — not a
copy of anyone's file. That is why `Results\` is committed while `Corpus\` is not, and why
the corpus is used for statistical analysis only. Nothing derived from these files is
incorporated into Zylafaun's shipped content.

If you obtain the files, you are downloading them from the publisher yourself, under
whatever terms that site sets. Check them.

## Getting the corpus

There are two sources. Both are fetched into `Corpus\`, both are gitignored, and the
analyzers read whichever are present.

```powershell
powershell -ExecutionPolicy Bypass -File .\Corpus\download_palestrina_curated.ps1   # 37 MIDI movements
powershell -ExecutionPolicy Bypass -File .\Corpus\fetch_palestrina_kern.ps1         # 1,318 kern movements
```

### The kern source, and why its licence position is worse than the MIDI's

`fetch_palestrina_kern.ps1` writes `Corpus\Palestrina_Kern\` — 1,318 movements across 101
Masses, encoded by **John Miller**, converted to Humdrum by **Bret Aarden**, distributed
inside music21 at `music21/corpus/palestrina`. Every file states:

```
!!!YEC: Copyright 2000, John Miller
!!!YEM: Rights to all derivative electronic formats reserved.
!!!YEM: This file must be accompanied by the licensing agreement.
!!!YEM: A copy of the licensing agreement may be found at
        http://www.music-cog.ohio-state.edu/HumdrumDatabases/Palestrina/license.txt
```

**That address no longer resolves.** The agreement was recovered from the Internet Archive on
2026-10-20 (captured March 2005 from `csml.som.ohio-state.edu`, a second hostname of the same
laboratory); the copy and its provenance are in `GatheredSourceMaterial\ArchivedLicence-2005\`.
Its terms: non-commercial individual use without further agreement; no redistribution of the
data or any subset "in any derivative format"; acknowledge John Miller in publications. This
corpus is measured and nothing derived from it is redistributed. See ISS-161.

The script does one sparse git clone rather than 1,318 separate requests, and writes
`kern_manifest.csv` with a SHA-256 per file, the work and movement titles read out of each
file's own reference records, and a per-file check that it is kern and names its parent work.

### What the kern encoding carries, measured rather than assumed

Every claim here was counted across all 1,318 files:

- **Only `**kern` spines.** No `**text`, `**dynam` or other exclusive interpretations.
- **No spine splits or joins** (`*^`, `*v`) anywhere — which is why the reader can walk each
  spine independently.
- **No chords.** Not one data token in the corpus contains a space.
- **Durations** 0 (breve), 1, 1., 2, 2., 3, 3., 4, 4., 6, 8 — all landing on whole ticks at
  192 per quarter, so nothing rounds.
- **Meters** 4/2, 3/2, 2/2. **Voice counts** 3 to 8.
- **No editorial-accidental marking of any kind.** Not one `i`, `X`, `x` or `y` signifier in
  any data token, and no `!!!RDF` record defining one. The corpus spells every note and says
  nothing about which accidentals stood in the print and which an editor supplied. So every
  altered note it produces carries `AccidentalSource.Unknown`, and **`Written` is never
  emitted by any reader in this tool**. Reading `Unknown` as "not ficta" asserts something the
  data does not support.

### Merging the two, and the overlap report

All five curated Masses are in the kern corpus, so the two sources overlap almost completely.
`Merge.cs` resolves it before anything is measured.

**The unit is the work, not the movement**, because the two sources segment differently —
Missa Brevis is 7 movements in MIDI and 8 in kern, since kern separates sections the MIDI
transcription runs together. Matching movement to movement would leave a MIDI Sanctus standing
beside a kern Sanctus that had been split in two, counting the same music twice. So a work is
contested or it is not, and the losing source's movements all go.

**Kern wins a contested work** because it carries note spelling, which cannot be recovered
afterwards. Where spelling does not separate two sources, the one with more movements wins.

**Work titles are normalized before matching**, because two hands do not spell alike: case,
diacritics, punctuation, a leading "missa", and the i/j alternation are all stripped. The MIDI
corpus writes *Missa Nasce la gio**j**a mia* where kern writes *gio**i**a*; without the i/j
rule that Mass would be counted twice.

**Nothing is dropped silently.** Every movement of every contested work is listed in the report
section of `PALESTRINA_ANALYSIS.md` and in `corpus_overlap.csv`, with the decision and its
reason. On the present corpus that is 5 contested works, 36 MIDI movements and 34,325 notes
dropped, leaving `Motets\Sicut_cervus_and_Sitivit_anima_mea.mid` as the one MIDI movement the
kern corpus does not hold.

### Reproducing the committed results

**The committed `Results\` are the MERGED corpus** — 1,319 movements, 670,523 notes — measured
by the official merged run of 2026-08-15 (commit 5dd4ab9, ISS-161) and re-measured 2026-10-24
after the MIDI reader began normalizing its source on read (see **What a substitute MIDI corpus
must look like** below). A default run over the whole `Corpus\` folder with both sources present
reproduces them: verified 2026-10-24, every tracked file byte-identical but the report's
timestamp line. Re-run again the evening of 2026-10-24 after the positional span-lookup fix
(`Positional.cs`, ISS-166 audit row PS-7): only `positional_duration_mix.csv`, the report and three
untracked positional CSVs changed. Re-run once more 2026-10-25 after the general-pause test
stopped counting a movement's own end (`Positional.cs`, ISS-166 audit row PS-22): only the report
(its two general-pause lines, 0.7% → 0.6% and 0.3% → 0.1%) and the untracked
`positional_arrivals.csv` changed, so the committed results are that run. §18's tool,
`SonoritySequence` (`dotnet run --project .\SonoritySequence`), was re-run the same day for the
first time since 2026-08-19; it references `Zylafaun.dll` in this folder's own `bin\Debug`, so
build the app here first or it measures with a stale analyzer. That run moved every §18 file but
`slice_repeats.csv`, for two reasons: the motet in original values, and the app's harmonic analyzer
now naming every sonority class (heuristics §18.1, "Vintage"). Until 2026-10-24 this section said the committed results were the 37-movement
MIDI measurements and the merged run had not been made; that was written on 2026-08-15 before
the run and never corrected.

The 37-movement baseline the heuristics documents were first written from is in git history at
commit 5dd4ab9 and before. A MIDI-only run today —

```powershell
dotnet run --project .\PalestrinaAnalysis -- .\Corpus\Palestrina_Curated_MIDI
```

— measures the 37 movements in original values with today's thresholds and is NOT that
baseline; it is the same music under the enlarged corpus's conventions.

It fetches 37 files into `Corpus\Palestrina_Curated_MIDI\`, which is where the analyzers
look by default and which `.gitignore` keeps out of version control. Each file is checked
for a standard MIDI `MThd` header, and a `download_manifest.csv` is written recording the
work, filename, byte size, SHA-256 hash, source URL and status of every one.

**A copy of that manifest is committed beside the script.** It is the record of exactly
which bytes produced the results in `Results\` — 37 rows with their hashes. Compare your
freshly downloaded manifest against it. If a hash differs, the publisher has changed that
file since the measurements were taken, and your numbers will differ from the committed
ones.

To use a copy you already have, or a different corpus altogether, either pass the folder as
the first argument or set the environment variable `ZYLAFAUN_PALESTRINA_CORPUS`. Precedence
is argument, then environment variable, then the default folder above.

### What the corpus contains

| Work | Files |
|---|---|
| Missa Brevis | 7 movements |
| Missa Papae Marcelli | 7 movements |
| Missa Nigra sum | 8 |
| Missa Nasce la gioja mia | 7 movements |
| Missa Sicut lilium inter spinas | 7 |
| Sicut cervus / Sitivit anima mea | 1 combined file |

These are the balanced versions rather than the rehearsal variants that emphasize one voice.
They are symbolic score transcriptions, not audio-to-MIDI conversions. They have not been
collated note-for-note against the Haberl or Casimiri collected editions, so treat them as a
strong working corpus rather than a critical edition.

## What a substitute MIDI corpus must look like

Any MIDI you point these analyzers at is read by the MIDI reader on the assumptions below. A
corpus that breaks them will still produce numbers, but wrong ones. A corpus in another
format is read by another reader on its own terms — see **Corpus sources** below.

- One voice per track **and** per channel, strictly monophonic.
- 192 ticks per quarter note.
- **In the curated set's own convention: a 4/4 transcription whose quarter is the original
  minim, with some notes cut short.** Since 2026-10-24 (ISS-161, his decision) the reader
  normalizes that on read: every tick is doubled and every time signature's denominator halved,
  so the movement enters the corpus in original values like the kern Masses; and every gap
  shorter than a semiminim between consecutive notes of a voice is closed, because the kern
  corpus writes no such gap and the cut-short notes moved time-weighted shares by about 1.5
  points. The evidence is `Results\SOURCE_COMPARISON.md`. **A substitute corpus already in
  original values would be read at twice its length** — set
  `MidiCorpusReader.OriginalValuesPerTranscribedQuarter` to 1 for it.
- Voices are ordered by MIDI channel, top to bottom:

  | Channel | Voice |
  |---|---|
  | 1 | Treble |
  | 2, 11 | second Treble (11 is the Missa Nasce second soprano) |
  | 3 | Countertenor |
  | 4 | second Countertenor |
  | 5 | Tenor |
  | 6 | second Tenor |
  | 7 | Bass |
  | 8 | second Bass |

  Any other channel sorts last.

### Known caveats in the present corpus

- Individual files carry performing-key transpositions. Anything relative — intervals,
  contour, ambitus in semitones, tension — is unaffected; absolute pitch statements are not.
- Missa Nigra sum's Sanctus closes on G where the mass closes on D.
- Missa Sicut lilium's Benedictus closes on B where the mass closes on F#.

## Corpus sources, and how to remove one

The analyzers never read a file. They are handed `List<Movement>` and do not know what format
produced it. Three files carry the whole of that arrangement:

| File | Holds |
|---|---|
| `PalestrinaAnalysis\CorpusModel.cs` | the format-agnostic model — `CorpusNote`, `NoteSpelling`, `Phrase`, `VoicePart`, `Movement`. Nothing in it knows a file format. |
| `PalestrinaAnalysis\CorpusSources.cs` | `ICorpusReader`, the provenance record, the registry, and `CorpusLoader.LoadAll` |
| `PalestrinaAnalysis\Midi.cs` | one reader — the curated MIDI set |
| `PalestrinaAnalysis\Kern.cs` | one reader — the Miller/Aarden Humdrum kern Masses |
| `PalestrinaAnalysis\Merge.cs` | overlap resolution between sources, and its report |

**To add a source:** write a class implementing `ICorpusReader`, add one line to
`CorpusRegistry.Readers` in `CorpusSources.cs`, and add its file to the `<Compile Include>`
lists in `TensionAnalysis\TensionAnalysis.csproj` and `SourceComparison\SourceComparison.csproj`,
which link these sources by source rather than referencing the assembly.

**To remove one:** delete its reader file and delete its one line from
`CorpusRegistry.Readers`. Nothing else refers to it. That is why the arrangement exists: the
Humdrum kern Palestrina corpus is held under John Miller's licensing agreement, which the
files cite at a long-dead URL and which was recovered from the Internet Archive on
2026-10-20 (`GatheredSourceMaterial\ArchivedLicence-2005\license.txt`, with its provenance
beside it). It allows non-commercial individual use and forbids redistribution. Should the
position ever change, that reader is deleted and a manually collected corpus is pointed at
the same folder.

A folder counts as a corpus if it holds files any registered reader can read, so a folder
holding two formats loads as one corpus with every movement stamped with the source that
produced it. `PALESTRINA_ANALYSIS.md` opens with a **Corpus sources** section listing what was
actually read, so no committed number is anonymous about the encodings behind it. The three
expected counts in **Verification** (37 files, 191 voices, 35448 notes) describe the curated
MIDI set alone and are asserted only when that is the whole of what loaded.

### Note spelling

`CorpusNote.Spelling` carries the letter, octave, alteration, and where the accidental came
from — written in the source, supplied by an editor as musica ficta, or absent. **It is null
for everything read from MIDI**, which records a pitch number and cannot say how that pitch
was written.

Any analysis that reads spelling must handle null and report how many notes it could not
classify. Treating an absent accidental as a written natural would be a silent error, and in
Palestrina dissonance analysis a consequential one. `Movement.HasSpelling` is the test, and
`CorpusNote.IsEditorialAccidental` is false on every MIDI-read note whether or not the
original had ficta.

## Running the analyzers

Two console tools. **Order matters** — the tension tool reads `cadences.csv` and
`dissonance_events.csv` out of `Results\`, so the corpus analyzer must run first.

```powershell
dotnet run --project .\PalestrinaAnalysis          # writes PALESTRINA_ANALYSIS.md + 18 CSVs
dotnet run --project .\TensionAnalysis             # writes TENSION_ANALYSIS.md + 2 CSVs
```

Both write into `Results\`, overwriting what is committed. Both are deterministic, so
`git diff` after a run tells you whether your corpus matches the one the committed results
came from. Verified 2026-08-07 against this worktree's own build: all 16 CSVs then in
`Results\` and `TENSION_ANALYSIS.md` come back byte-identical. The one expected difference
is line 2 of `PALESTRINA_ANALYSIS.md`, which records the generation time and the corpus
path — that line changes on every run. Any difference beyond it means your corpus differs.
The body-saturation outputs (report section 14 and two further CSVs) were added 2026-08-08;
`BODY_SATURATION_RUNBOOK.md` is the procedure for their first official run (ISS-142) and
carries their determinism checkpoints.

`TensionAnalysis` has extra modes: `-- probe`, `-- diag`, `-- triads`.

A third tool, `SourceComparison` (net10.0, added 2026-10-24 for ISS-161's pooling question),
reads the corpus UNMERGED and measures every work that two sources both hold in each
encoding separately, with the analyzer's own code linked by source. It detects from the music
itself the time-frame factor between the encodings and any transposition, reports both, and
measures a "healed" copy with sub-semiminim gaps closed beside the encoding as read. Since the
MIDI reader normalizes its source on read (2026-10-24), the factor it finds must be **1** on
every work and the as-read column must equal the healed one — which makes this tool the
reader's verification (it passed that day: ratios 0.97–1.02). It writes
`Results\SOURCE_COMPARISON.md`, `source_comparison.csv` and `source_comparison_movements.csv`,
and touches nothing else in `Results\`.

```powershell
dotnet run --project .\SourceComparison            # the five contested Masses, kern against MIDI
```

### How the two tools relate

`PalestrinaAnalysis` (net10.0) is self-contained and reads nothing but MIDI.

`TensionAnalysis` (net10.0-windows) measures the corpus **through Zylafaun's own**
`SonorityTensionOracle`, so it reports what the shipped analyzer would say about these
sonorities. It therefore references the built `Zylafaun.dll` from the containing worktree's
`bin\Debug\net10.0-windows`, resolved relatively — build Zylafaun first. It also links
`Midi.cs`, `Sonorities.cs` and `Paths.cs` from `PalestrinaAnalysis` by source, so both tools
build identical slices from identical files.

Because it links the live oracle, its numbers move when the engine's tension model changes.
That is the point of it, and it is also the trap: a tension number is only meaningful
alongside the engine build that produced it.

All path resolution lives in `PalestrinaAnalysis\Paths.cs`. It finds the worktree by walking
up from the running tool until it sees `Zylafaun.csproj`, so both tools work in any worktree
with no absolute path in the source.

## Results

`Results\` holds the two analysis documents and 25 CSVs, about 9 MB. They are committed
because they are the evidence the heuristics rest on, and regenerating them requires a
corpus the repository cannot carry.

| File | Contents |
|---|---|
| `PALESTRINA_ANALYSIS.md` | the corpus analyzer's written report |
| `TENSION_ANALYSIS.md` | the tension analyzer's written report |
| `notes.csv` | every note, all voices |
| `slices.csv` | 15,857 vertical sonorities |
| `cadences.csv` | cadences by exact clausula form |
| `dissonance_events.csv` | 11,715 dissonance events, classified |
| `phrases.csv`, `phrase_extrema.csv`, `movement_extrema.csv` | phrase spans and their high/low points |
| `ambitus.csv` | per-voice compass |
| `crossing_pairs.csv`, `crossing_rank_episodes.csv` | voice crossing in the RANK frame (report §3), with phrase positions; the episodes file was `crossing_episodes.csv` until 2026-08-19 |
| `crossing_prevalence.csv`, `crossing_episodes.csv` | the C55 battery: voice crossing in WRITTEN SCORE ORDER (report §19, heuristics §17) — per-pair prevalence, and one row per episode with entry/exit shape, station and entry-proximity flags |
| `repetition_runs.csv`, `oscillation_runs.csv` | Battery R: same-pitch repetition runs and two-pitch step oscillations (report §19g–19h, heuristics §16.10) |
| `imitation_entries.csv` | imitative entries, lags and answer intervals |
| `subset_spans.csv` | which voices are active over each span |
| `triad_runs.csv` | triad quality and position runs |
| `gap_histogram.csv` | rest-length distribution |
| `body_saturation.csv` | per-movement recurring-figure coverage, per window length and mode (ISS-142) |
| `body_saturation_figures.csv` | every certified figure family, its contour, rhythm and statement count (ISS-142) |
| `tension_slices.csv`, `tension_quarters.csv` | per-slice and per-quarter tension |
| `positional_spans.csv` | the 489 inter-cadence spans, their length and whether they clear the decile floor (ISS-143) |
| `positional_duration_mix.csv` | duration mix and syncope rate per cell, under both the written and the tie-merged reading (ISS-143) |
| `positional_suspension_preparations.csv` | every suspension, cadential and body, and how its preparation was entered — ISS-139's permanent number |
| `positional_entries.csv` | every phrase entry with the rest before it, imitative or free (ISS-143) |
| `positional_arrivals.csv` | every arrival with its elision, general-pause and voice-count measurements (ISS-143) |
| `positional_texture.csv` | time-weighted sounding voices per cell of the span coordinate (ISS-143) |
| `positional_crotchet_episodes.csv` | every run of 3+ notes a quarter or shorter, placed on the span coordinate (ISS-143) |
| `diminished_triads.csv` | every diminished-triad run: position, degree, metre, doubling, both tritone tones' approach and departure, adjacent sonorities, cadence proximity (ISS-135) |
| `tie_ambiguity_pairs.csv` | every same-pitch contiguous note pair, with the four discriminators that settled the restruck-versus-tied reading (D171 amendment) |
| `paired_passages.csv`, `paired_pairs.csv`, `paired_phrases.csv` | paired passages (report §20, heuristics §8.4, 2026-10-26): every passage two voices sing in thirds or sixths on the minim grid, with its pair, family, length and rhythm; every registral pair of every movement with its both-sounding time and its event-by-event chains; every voice phrase of four notes or more with the passages it holds. Untracked (over 1 MB), rebuilt by the analyzer |
| `voice_compass_vs_tenor.csv` | each voice's compass against the tenor's and against the final (report §21, heuristics §3.5.1, 2026-10-27): one row per voice per movement — which voice was taken as the tenor and by which rule, the voice's lowest, highest and 80%-band edges, the same for the tenor, the final, and the differences. Untracked (over 1 MB), rebuilt by the analyzer |
| `phrase_peak_above_final.csv` | the phrase peak above the phrase's final note, and where the final sits in the voice's range (report §22 and §23, heuristics §3.3.1 and §3.3.2, 2026-10-28): one row per phrase of four notes or more — its voice, position and four-voice slot, its highest and last pitch and their difference, whether it ends at a structural cadence (a suspension cadence, or a plain arrival ending a kernel voice's phrase or followed by a stop), a suspension cadence, and in which role, and the voice's lowest and highest note in the movement with the final's distance below that ceiling and its share of that compass. Untracked (over 1 MB), rebuilt by the analyzer |
| `edge_crossings.csv` | crossing past the soprano and the bass (report §27, heuristics §17.8, 2026-10-28): one row per episode of one voice sounding above the written soprano or below the written bass — the crosser, its score distance from the edge and its average register against the edge voice (inner voice or same register), depth, how it began and ended, station, place in the edge voice's phrase, and the gamut (highest minus lowest sounding pitch) at its first instant and the instant before, with the written soprano-to-bass distance there. Untracked (over 1 MB), rebuilt by the analyzer |
| `phrase_contour_on_extremum.csv` | the contour conditioned on the peak (report §28, heuristics §3.3.4, 2026-10-29): one row per phrase of four notes or more (section 22's phrases) — the peak's first touch as a share of the phrase's time and of its notes, its place class (first note, a tenth, last note), how many times it is touched, the contour class (arch, falls-from-first, rises-to-last, level-ends), the first move's direction, the final approach (repeat, step or leap with its direction), the peak above the final and its bin, and the cadence flag. Untracked (over 1 MB), rebuilt by the analyzer |
| `texture_edge_owners.csv` | which voice sings the texture's highest and lowest note (report §29, heuristics §17.9, 2026-10-29): one row per frame (the movement, each phrase of the top or bottom voice, each span between structural cadences) and side (ceiling, floor) — the texture's extreme pitch, the edge voice's own extreme and how far beyond it the texture's lies, the class (the edge voice alone, with another, another voice only, the edge voice silent), the owners, the other owner's position and whether it is an inner voice, and whether the written edge voice owns it. Untracked (over 1 MB), rebuilt by the analyzer |
| `outer_contrary.csv` | soprano–bass contrary motion (report §30, heuristics §8.2.1, 2026-10-29): one row per frame (the movement, the movement's written top and bottom staves, each phrase of the top voice, each span between structural cadences) — the outer pair's transitions (section 10's), oblique, both-moved, contrary (and of it expanding), parallel thirds and sixths in the ordinary sense, parallel perfect, other similar, the contrary share, and whether the phrase ends at a cadence. Untracked (over 1 MB), rebuilt by the analyzer |
| `bass_phrase_minima.csv` | the lowest voice's successive phrase minima (report §25, heuristics §3.3.3, 2026-10-28): one row per phrase of four notes or more of each movement's lowest voice — its order, length, lowest pitch, the move from the previous phrase's lowest pitch, and whether it holds the voice's lowest pitch in the movement. Committed (under 1 MB) |
| `cadence_close_by_voice.csv` | the cadence close by voice position (report §24, heuristics §2.10, 2026-10-28): one row per voice per structural cadence — its role, its note at the arrival or resting, that note's pitch class above the cadence's final, its distance from the reference (the tenorizans's arrival note, or the cantizans's), the class, and whether the note ends the voice's phrase. Untracked (over 1 MB), rebuilt by the analyzer |

Note: `subset_spans.csv` alone cannot re-derive the activity shares quoted in the heuristics
document — those come from the analyzer's own aggregation.

Note: the `positional_*.csv` files carry the raw rows, not the aggregation. The percentages
quoted in §13 of the heuristics document are computed by the analyzer from these rows and were
re-derived independently from the CSVs before publication.

## The PDF report

`Results\PALESTRINA_ANALYSIS_REPORT.pdf` is both analyses as one 21-page printable
document — title page, contents, then the two reports. It is committed, and it is
regenerated by:

```powershell
.\Report\build-report-pdf.ps1
```

Run it after the analyzers, so it picks up current numbers. Both analyzers end by saying
so — the PDF is built from the `.md` files, so any analyzer run leaves the committed PDF
stale, and nothing rebuilds it for you. Add `-KeepIntermediate` to leave the combined
markdown and the generated HTML in `%TEMP%` when the output looks wrong and you need to
see what was actually rendered.

**How it is built, and why in two steps.** pandoc converts the markdown to one standalone
HTML; headless Microsoft Edge prints that HTML to PDF. pandoc parses the markdown
correctly — including the tension document's pipe tables — but its own PDF writers need a
LaTeX or Typst installation. Edge is already on any Windows machine and takes its layout
from `Report\report.css`, which is where the page box, the table page-breaking rules and
the repeating header rows are defined. So pandoc stops at HTML and Edge finishes the job.

The only prerequisite beyond Edge is pandoc:

```powershell
winget install --id JohnMacFarlane.Pandoc
```

**The charts (2026-10-29, his order: "wherever possible, add graphs, histograms, etc. to
clarify the numeric data for human consumption").** Before pandoc runs, the script runs
`ReportCharts\` (a small C# console project, no dependencies), which reads the three `.md`
documents as they stand and draws about 77 charts as SVG: bars, stacked 100% bars,
columns, lines, heat grids, and range bars (10th to 90th percentile with the median). Each
chart sits directly under its section's heading, above the numbers it draws, so it can
never show other numbers than the text beside it. A chart is drawn from the printed lines
of its section; if a section changes shape the chart is skipped with a message naming it,
and the build goes on. Colors follow one fixed order everywhere — the top voice blue, the
inner voices orange, the bottom voice aqua. `dotnet run --project ReportCharts -c Release --
<Results> <folder> --sheets` writes the charts with contact sheets of six to look them over.

Two details in `report.css` are load-bearing and should not be undone:

- `body { max-width: none; padding: 0 }` overrides pandoc's built-in stylesheet, which
  otherwise caps the text at 36em and leaves a narrow column down the left of the page.
- `pre { white-space: pre-wrap }` rather than `pre`. About 101 monospace characters fit
  across the page, and a dozen of the corpus analyzer's lines run to 187. Plain `pre`
  clips them off the edge of the paper and loses the numbers; wrapping keeps every value,
  and the ~230 lines that do fit keep their alignment exactly.

The script also fences the analyzer's space-aligned numeric blocks before handing them to
pandoc. Markdown treats a two-space indent as ordinary text and collapses runs of spaces,
which would destroy those columns. Only runs that genuinely contain aligned columns are
fenced — the tension document indents a few list continuations the same way, and those
must stay prose.

## Where this work is committed

Measuring the corpus happens in the `Zylafaun-palestrina` worktree on
`wip/palestrina-statistics`. Wiring measured numbers into the counterpoint engine — the C25
ruling series, the style presets, the profile blocks — happens in `Zylafaun-ctp` on
`wip/counterpoint-agent-studio`. Numbers cross between them at the periodic full merge.
