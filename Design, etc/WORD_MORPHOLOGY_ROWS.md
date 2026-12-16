# Word morphology rows — ISS-226 Phase 1 (D294 first amendment)

Measured per word kind × mode over the embedded Cantus corpus, under his
Phase-0 ruling: C1–C10 to measurement wherever measurement can decide them;
every measurable dimension measured; dimension 10 with stated statistics.
Aggregate statistics only (D288/D220). Nothing here has changed a default;
his review of this report is the Phase-1 gate. Degrees are diatonic,
relative to the modal final (0 = final) unless a row's anchor says otherwise.

Vocabulary (D296): a MORPHEME is a note group bounded by the Volpiano
word-boundary marks of the source chant's text underlay (a dash run of three
or more) — the corpus's sub-word unit. WORD is reserved for the studio's
MelodicSegmentKind unit. A row's UNITS are classified word-evidence units:
one morpheme each, except the Initium unit (leading morphemes merged to the
first tenor contact, per the D294 second amendment), Tenor units (merged
morpheme runs) and the terminal-melisma units (one syllable).

## Population

- Corpus entries 2132; full melodies (ductus and sub-3-note
  entries excluded) 1407.
- Stored-degrees-vs-fresh-reparse check (ISS-228/D295): 0 incomplete
  entries excluded (0 means the regenerated corpus is complete against the
  current parser).
- Off-final endings (D294 twenty-sixth amendment): 58 known-mode
  melodies whose last note is not the modal final excluded from every row
  (transposed or misassigned modes with a shifted frame, and a few open
  endings); 0 when ExcludeOffFinalEndings is off.
- Cut incipits (D294 thirty-fifth amendment): 19 Schlager Alleluia
  strings that filled their 51-character incipit field (fewer than
  5 trailing dashes) excluded from every row — the string may stop
  inside its jubilus, so its last note is not its final; 0 when
  ExcludeCutIncipits is off.
- Measured: 600 known-mode (modes 1–8) + 730 mode-0 (annex only, final = last note assumed).
- Positionally classified (≥ 3 morphemes): 552 known-mode, 139 mode-0;
  the rest contribute only the terminal-melisma observable.
- Genres: Alleluia 508, BenedicamusDomino 304, Hymn 290, Unknown 142, Antiphon 85, Communion 1.
- Modes: mode 0 730, mode 1 208, mode 2 53, mode 3 73, mode 4 50, mode 5 27, mode 6 13, mode 7 76, mode 8 100.

## Options ([DESIGNER] values of this pipeline; none corpus-derived)

- ExcludeTruncatedMelodies = True (ISS-228); ExcludeOffFinalEndings = True (D294 twenty-sixth amendment); ExcludeCutIncipits = True (D294 thirty-fifth amendment; CutIncipitIdPrefix = "msch", CutIncipitMinTrailingPadding = 5); IncludeModeZeroAnnex = True
- MinMorphemesForPositionalRoles = 3; MinUnitsPerRow = 30 (thin rows marked FALLBACK-TO-GLOBAL)
- InitiumUnitExtendsToTenorContact = True (leading morphemes merge to the first tenor contact; when false, the first morpheme alone)
- TenorMorphemeAxisShare = 0.6; TenorUnitMinNotes = 4
- InternalMelismaMinSyllableNotes = 6; TerminalMelismaMinSyllableNotes = 6
- ChainedMelismaMinSyllableNotes = 4; ChainedMelismaMinSyllables = 2
- LevelAmbitusMax = 1; ContourMinRise = 2
- RegisterLowMax = 1; RegisterMidMax = 3 (mean degree bands)
- MinShapeCount = 3; TopShapesReported = 8; TopShapeCoverageK = 5
- FlexaMaxDipDegrees = 3
- Tests: MinCellForTest = 20; MinExpectedPerBin = 5; alpha = 0.05 (Holm within each kind × dimension family); MinEffectSize (Cramér's V) = 0.1
- Bands P10/P90; note-count bin uppers 1,2,3,4,5,8,12; window half-width ±3

Classification rules ([DESIGNER], the inferred mapping of limitation 7c):
the leading morphemes up to the first tenor contact merge into ONE Initium
unit — through the morpheme holding the first note on the recitation axis,
stopping before the first Tenor unit, the first Mediatio, and the last
morpheme; a melody that never touches the axis keeps the first morpheme
alone (InitiumUnitExtendsToTenorContact). The last morpheme = Termination;
an interior morpheme ending a cadence-matched D232 phrase = Mediatio when it
lands OFF the final, and InternalTermination — a Termination unit interior to
its melody, the close of a verse, stanza or statement — when it lands ON the
final (D294 eleventh amendment, 2026-10-18); maximal runs of
consecutive interior morphemes with axis share ≥ TenorMorphemeAxisShare
merge into one Tenor unit (a morpheme is one TEXT word of the source —
recitation spans several); the rest = Body. The final morpheme's final
syllable, when ≥ TerminalMelismaMinSyllableNotes, is ALSO a terminal-melisma
unit — TerminalMelismaAppendage for the Alleluia genre, Cauda elsewhere — so
those rows overlap the Termination rows' tails.

The melisma kinds are OVERLAYS: every word keeps its own kind and the
melismas are measured on top (D294 twentieth to twenty-second amendments,
2026-10-19). InternalMelisma = one syllable's notes alone, any syllable of
≥ InternalMelismaMinSyllableNotes except the melody's last; ChainedMelisma =
each maximal run of ≥ ChainedMelismaMinSyllables consecutive syllables of
≥ ChainedMelismaMinSyllableNotes, word boundaries ignored, in every position,
tagged Interior / InLastWord / EndsMelody. Both overlays are read for every
melody, positional or not.

## Measurability — what this corpus can and cannot decide

MEASURED (10 rows): Initium, Tenor, Body, Mediatio, InternalTermination (an
interior word closing on the final — a Termination unit interior to its
melody, D294 eleventh amendment; not a studio kind of its own), InternalMelisma
and ChainedMelisma (syllable overlays, D294 fifteenth to twenty-second
amendments), Termination, Cauda, TerminalMelismaAppendage — plus Flexa as a FIGURE
observable inside Tenor units (a flexa is a dip in recitation, not a
separable morpheme in this corpus).

UNMEASURED, with the reason (the corpus is office-dominated — antiphons,
hymns, BD, Alleluia responds — with no text, no verse marks, no differentiae,
no tracts, no mass propers):

| kind | why measurement cannot reach it |
|---|---|
| HighOpening | verse structure is unmarked in this catalogue; the Cantus Database folder's gradual and Alleluia verses are measured as WideBody units in VERSE_MORPHOLOGY_ROWS.md |
| WideBody | not in this catalogue; MEASURED over the Cantus Database folder (the Mass soloist verses) in VERSE_MORPHOLOGY_ROWS.md — D294 forty-sixth and forty-seventh amendments |
| Preparatio | registry-only kind, no documentary or corpus counterpart (C11) |
| ConjunctiveClosure | differentiae are not in the corpus (no psalmody, no EUOUAE) |
| SoftDescentClosure | gradual verses absent |
| FinalisLandingClosure | tracts absent (corpus has no Tract genre) |
| EmphaticFinalisLandingClosure | Amens unidentifiable — the corpus carries no text (C7) |
| CadentialExtension | Ordinary genres exist only as ~10-note incipit stubs |
| Inventio | deliberate free slot; no corpus counterpart (C11) |
| Transitus | connective family only; no corpus counterpart (C11) |

## Initium

Entry anchor: final; exit anchor: final.

| scope | units | melodies | notes P10/med/P90 | entry med | exit med | ambitus P10/med/P90 |
|---|---:|---:|---|---:|---:|---|
| global | 552 | 552 | 3/7/20 | 0.0 | 2.0 | 1/4/6 |
| mode 1 | 190 | 190 | 2/7/19 | 0.0 | 3.0 | 1/4/5 |
| mode 2 | 47 | 47 | 3/5/13 | 0.0 | 0.0 | 1/3/6 |
| mode 3 | 69 | 69 | 3/8/22 | 0.0 | 3.0 | 2/5/7 |
| mode 4 | 48 | 48 | 4/10/27 | 0.0 | 2.0 | 2/4/5 |
| mode 5 ⌄ | 22 | 22 | 2/6/15 | 0.0 | 2.0 | 2/4/6 |
| mode 6 ⌄ | 10 | 10 | 2/6/14 | 0.0 | 1.5 | 1/3/5 |
| mode 7 | 75 | 75 | 3/7/22 | 0.0 | 3.0 | 2/4/7 |
| mode 8 | 91 | 91 | 3/6/23 | 0.0 | 1.0 | 2/3/6 |
| mode 0 annex | 139 | 139 | 5/9/19 | 0.0 | 0.0 | 2/4/6 |

(⌄ = below MinUnitsPerRow: FALLBACK-TO-GLOBAL.)

| scope | Level | Ascent | Descent | Arch | Trough | Oscillation | apex E/M/L |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 12.3 % | 39.1 % | 6.2 % | 33.0 % | 9.2 % | 0.2 % | 65/138/271 |
| mode 1 | 17.9 % | 43.2 % | 5.3 % | 30.5 % | 3.2 % | 0.0 % | 23/40/89 |
| mode 2 | 17.0 % | 36.2 % | 8.5 % | 27.7 % | 10.6 % | 0.0 % | 7/14/17 |
| mode 3 | 8.7 % | 39.1 % | 7.2 % | 40.6 % | 4.3 % | 0.0 % | 7/18/37 |
| mode 4 | 6.2 % | 39.6 % | 6.2 % | 29.2 % | 18.8 % | 0.0 % | 4/8/32 |
| mode 5 | 9.1 % | 45.5 % | 9.1 % | 27.3 % | 9.1 % | 0.0 % | 2/5/12 |
| mode 6 | 20.0 % | 50.0 % | 0.0 % | 0.0 % | 30.0 % | 0.0 % | 2/0/6 |
| mode 7 | 8.0 % | 50.7 % | 2.7 % | 28.0 % | 10.7 % | 0.0 % | 4/16/47 |
| mode 8 | 7.7 % | 19.8 % | 8.8 % | 46.2 % | 16.5 % | 1.1 % | 16/37/31 |
| mode 0 annex | 8.6 % | 30.9 % | 10.8 % | 41.0 % | 7.2 % | 1.4 % | 43/48/34 |

| scope | Unison | Step | Third | Fourth | Fifth+ | asc share | register L/M/U | B♭ m/i/u |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| global | 22.8 % | 55.8 % | 16.2 % | 3.7 % | 1.5 % | 55 % | 282/210/60 | 36/56/115 |
| mode 1 | 23.5 % | 53.4 % | 17.0 % | 3.5 % | 2.7 % | 55 % | 64/87/39 | 13/12/10 |
| mode 2 | 22.8 % | 60.6 % | 13.2 % | 3.0 % | 0.3 % | 53 % | 37/9/1 | 2/2/3 |
| mode 3 | 17.7 % | 57.3 % | 18.8 % | 5.2 % | 1.0 % | 56 % | 19/39/11 | 0/6/20 |
| mode 4 | 24.5 % | 58.0 % | 16.5 % | 0.7 % | 0.3 % | 55 % | 32/16/0 | 2/0/1 |
| mode 5 | 17.5 % | 65.1 % | 13.9 % | 1.2 % | 2.4 % | 57 % | 8/11/3 | 7/3/0 |
| mode 6 | 32.9 % | 48.8 % | 12.2 % | 6.1 % | 0.0 % | 56 % | 10/0/0 | 0/0/0 |
| mode 7 | 20.2 % | 61.1 % | 13.2 % | 4.0 % | 1.6 % | 57 % | 33/36/6 | 4/20/58 |
| mode 8 | 26.8 % | 49.3 % | 17.7 % | 5.4 % | 0.8 % | 53 % | 79/12/0 | 8/13/23 |
| mode 0 annex | 19.6 % | 61.6 % | 14.6 % | 1.9 % | 2.3 % | 51 % | 68/53/18 | 13/18/57 |

Licensed leap (ascending ≥ fourth landing on the tenor axis): 15.0 % of initium units (global).

| scope | seam ↓3rd+ | ↓step | same | ↑step | ↑3rd+ | shapes distinct | top-5 coverage |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 9.6 % | 23.6 % | 28.3 % | 22.8 % | 15.8 % | 479 | 5.4 % |
| mode 1 | 10.0 % | 20.0 % | 29.5 % | 24.2 % | 16.3 % | 164 | 11.1 % |
| mode 2 | 17.0 % | 21.3 % | 19.1 % | 25.5 % | 17.0 % | 46 | 12.8 % |
| mode 3 | 10.1 % | 24.6 % | 27.5 % | 26.1 % | 11.6 % | 60 | 15.9 % |
| mode 4 | 2.1 % | 33.3 % | 33.3 % | 14.6 % | 16.7 % | 47 | 12.5 % |
| mode 5 | 13.6 % | 13.6 % | 27.3 % | 22.7 % | 22.7 % | 20 | 31.8 % |
| mode 6 | 20.0 % | 10.0 % | 20.0 % | 40.0 % | 10.0 % | 10 | 50.0 % |
| mode 7 | 9.3 % | 34.7 % | 25.3 % | 22.7 % | 8.0 % | 73 | 9.3 % |
| mode 8 | 6.6 % | 20.9 % | 31.9 % | 18.7 % | 22.0 % | 77 | 18.7 % |
| mode 0 annex | 7.9 % | 16.5 % | 31.7 % | 18.0 % | 25.9 % | 137 | 5.0 % |

Entry/exit histograms (degree:count, relative to the anchors above):

- global entry: -4:5, -3:11, -2:16, -1:88, 0:300, 1:48, 2:36, 3:13, 4:32, 5:2, 7:1
  global exit: -4:2, -3:10, -2:4, -1:41, 0:92, 1:75, 2:101, 3:98, 4:95, 5:29, 6:4, 7:1
- mode 1 entry: -2:5, -1:42, 0:92, 1:3, 2:17, 3:7, 4:23, 7:1
  mode 1 exit: -2:1, -1:17, 0:19, 1:20, 2:28, 3:36, 4:62, 5:4, 6:2, 7:1
- mode 2 entry: -3:4, -1:7, 0:26, 1:3, 2:6, 4:1
  mode 2 exit: -3:2, -1:6, 0:16, 1:9, 2:9, 3:5
- mode 3 entry: -2:2, -1:12, 0:31, 1:7, 2:11, 3:2, 4:2, 5:2
  mode 3 exit: -1:7, 0:6, 1:2, 2:11, 3:16, 4:5, 5:21, 6:1
- mode 4 entry: -2:6, -1:11, 0:12, 1:16, 2:2, 3:1
  mode 4 exit: -1:4, 0:8, 1:7, 2:18, 3:9, 4:2
- mode 7 entry: -4:4, -3:1, -1:2, 0:57, 1:7, 3:1, 4:3
  mode 7 exit: -2:2, -1:1, 0:11, 1:5, 2:17, 3:16, 4:21, 5:2
- mode 8 entry: -4:1, -3:5, -2:2, -1:13, 0:58, 1:10, 3:2
  mode 8 exit: -4:2, -3:7, -2:1, -1:6, 0:27, 1:27, 2:6, 3:15
- mode 0 annex entry: -4:7, -3:4, -2:7, -1:11, 0:77, 1:4, 2:7, 3:4, 4:13, 5:3, 7:2
  mode 0 annex exit: -3:6, -2:2, -1:12, 0:50, 1:15, 2:18, 3:9, 4:24, 5:1, 6:1, 7:1

Top shapes (count ≥ 3; degrees relative to the final):

- global: (0,0,3,1)×9, (4)×8, (2,3,4,4)×5, (0)×4, (0,4)×4, (4,4)×4, (-1,0)×3, (-1,0,0,4,6,4)×3
- mode 1: (2,3,4,4)×5, (4)×5, (0,4)×4, (4,4)×4, (-1,0)×3, (-1,0,0,4,6,4)×3
- mode 2: none reached the count floor
- mode 3: (0,-1,2,3,5)×3
- mode 4: none reached the count floor
- mode 7: none reached the count floor
- mode 8: (0,0,3,1)×9
- mode 0 annex: none reached the count floor

## Tenor

Entry anchor: tenor axis; exit anchor: tenor axis.

| scope | units | melodies | notes P10/med/P90 | entry med | exit med | ambitus P10/med/P90 |
|---|---:|---:|---|---:|---:|---|
| global | 98 | 85 | 4/5/9 | 0.0 | 0.0 | 1/2/3 |
| mode 1 | 38 | 30 | 4/5/9 | 0.0 | 0.0 | 1/2/3 |
| mode 2 ⌄ | 7 | 6 | 4/5/13 | 0.0 | 0.0 | 1/2/2 |
| mode 3 ⌄ | 9 | 9 | 4/5/9 | -2.0 | -1.0 | 1/2/3 |
| mode 4 ⌄ | 10 | 8 | 4/5/6 | 0.0 | 0.0 | 1/2/5 |
| mode 5 ⌄ | 2 | 2 | 4/4/5 | -0.5 | 0.0 | 1/1/2 |
| mode 6 ⌄ | 1 | 1 | 4/4/4 | 0.0 | 0.0 | 1/1/1 |
| mode 7 ⌄ | 15 | 14 | 4/5/7 | 0.0 | 0.0 | 1/1/1 |
| mode 8 ⌄ | 16 | 15 | 4/5/10 | 0.0 | 0.0 | 1/2/4 |
| mode 0 annex ⌄ | 0 | 0 | 0/0/0 | 0.0 | 0.0 | 0/0/0 |

(⌄ = below MinUnitsPerRow: FALLBACK-TO-GLOBAL.)

| scope | Level | Ascent | Descent | Arch | Trough | Oscillation | apex E/M/L |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 45.9 % | 20.4 % | 3.1 % | 18.4 % | 7.1 % | 5.1 % | 21/21/11 |
| mode 1 | 42.1 % | 15.8 % | 0.0 % | 36.8 % | 0.0 % | 5.3 % | 6/10/6 |
| mode 2 | 42.9 % | 0.0 % | 0.0 % | 0.0 % | 42.9 % | 14.3 % | 3/1/0 |
| mode 3 | 11.1 % | 66.7 % | 11.1 % | 0.0 % | 11.1 % | 0.0 % | 5/2/1 |
| mode 4 | 40.0 % | 20.0 % | 0.0 % | 40.0 % | 0.0 % | 0.0 % | 0/6/0 |
| mode 5 | 50.0 % | 0.0 % | 0.0 % | 0.0 % | 0.0 % | 50.0 % | 0/0/1 |
| mode 6 | 100.0 % | 0.0 % | 0.0 % | 0.0 % | 0.0 % | 0.0 % | 0/0/0 |
| mode 7 | 93.3 % | 0.0 % | 6.7 % | 0.0 % | 0.0 % | 0.0 % | 1/0/0 |
| mode 8 | 31.2 % | 37.5 % | 6.2 % | 0.0 % | 18.8 % | 6.2 % | 6/2/3 |
| mode 0 annex | — | — | — | — | — | — | 0/0/0 |

| scope | Unison | Step | Third | Fourth | Fifth+ | asc share | register L/M/U | B♭ m/i/u |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| global | 46.3 % | 37.6 % | 14.6 % | 0.4 % | 1.1 % | 54 % | 0/27/71 | 8/8/14 |
| mode 1 | 43.6 % | 36.2 % | 19.7 % | 0.0 % | 0.5 % | 57 % | 0/0/38 | 5/5/2 |
| mode 2 | 41.2 % | 44.1 % | 14.7 % | 0.0 % | 0.0 % | 45 % | 0/7/0 | 0/0/0 |
| mode 3 | 44.7 % | 36.8 % | 18.4 % | 0.0 % | 0.0 % | 52 % | 0/0/9 | 0/1/6 |
| mode 4 | 45.0 % | 27.5 % | 20.0 % | 0.0 % | 7.5 % | 55 % | 0/7/3 | 1/1/0 |
| mode 5 | 42.9 % | 42.9 % | 14.3 % | 0.0 % | 0.0 % | 50 % | 0/0/2 | 0/1/1 |
| mode 6 | 33.3 % | 66.7 % | 0.0 % | 0.0 % | 0.0 % | 50 % | 0/1/0 | 1/0/0 |
| mode 7 | 59.4 % | 40.6 % | 0.0 % | 0.0 % | 0.0 % | 50 % | 0/0/15 | 0/0/0 |
| mode 8 | 46.4 % | 39.3 % | 10.7 % | 2.4 % | 1.2 % | 53 % | 0/12/4 | 1/0/5 |
| mode 0 annex | — | — | — | — | — | 0 % | 0/0/0 | 0/0/0 |

| scope | seam ↓3rd+ | ↓step | same | ↑step | ↑3rd+ | shapes distinct | top-5 coverage |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 24.5 % | 31.6 % | 29.6 % | 9.2 % | 5.1 % | 61 | 28.6 % |
| mode 1 | 18.4 % | 31.6 % | 42.1 % | 2.6 % | 5.3 % | 27 | 42.1 % |
| mode 2 | 57.1 % | 0.0 % | 28.6 % | 14.3 % | 0.0 % | 7 | 71.4 % |
| mode 3 | 11.1 % | 55.6 % | 22.2 % | 0.0 % | 11.1 % | 7 | 77.8 % |
| mode 4 | 10.0 % | 60.0 % | 10.0 % | 20.0 % | 0.0 % | 7 | 80.0 % |
| mode 5 | 100.0 % | 0.0 % | 0.0 % | 0.0 % | 0.0 % | 2 | 100.0 % |
| mode 6 | 0.0 % | 100.0 % | 0.0 % | 0.0 % | 0.0 % | 1 | 100.0 % |
| mode 7 | 20.0 % | 20.0 % | 26.7 % | 20.0 % | 13.3 % | 12 | 53.3 % |
| mode 8 | 37.5 % | 25.0 % | 25.0 % | 12.5 % | 0.0 % | 16 | 31.2 % |
| mode 0 annex | — | — | — | — | — | 0 | 0.0 % |

Entry/exit histograms (degree:count, relative to the anchors above):

- global entry: -4:4, -3:3, -2:8, -1:20, 0:61, 1:2
  global exit: -4:1, -1:19, 0:73, 1:2, 2:3
- mode 1 entry: -4:1, -1:12, 0:25
  mode 1 exit: -1:4, 0:31, 2:3

Top shapes (count ≥ 3; degrees relative to the tenor axis):

- global: (-1,0,0,0)×7, (0,1,0,0)×6, (0,2,0,0)×6, (0,-1,0,0)×5, (-2,0,0,0,-1)×4, (-1,0,0,0,-1)×3, (-1,0,0,0,0)×3, (-4,0,1,0,0)×3
- mode 1: (-1,0,0,0)×6, (0,-1,0,0)×3, (0,2,0,0)×3

## Body

Entry anchor: final; exit anchor: final.

| scope | units | melodies | notes P10/med/P90 | entry med | exit med | ambitus P10/med/P90 |
|---|---:|---:|---|---:|---:|---|
| global | 5546 | 546 | 1/3/6 | 2.0 | 1.0 | 0/2/3 |
| mode 1 | 2162 | 190 | 1/3/6 | 2.0 | 2.0 | 0/2/3 |
| mode 2 | 362 | 47 | 2/3/6 | 1.0 | 1.0 | 0/2/3 |
| mode 3 | 773 | 68 | 1/3/6 | 2.0 | 2.0 | 0/2/3 |
| mode 4 | 462 | 48 | 1/3/6 | 1.0 | 1.0 | 0/2/3 |
| mode 5 | 158 | 21 | 1/3/5 | 3.0 | 2.0 | 0/2/4 |
| mode 6 | 79 | 10 | 1/3/6 | 1.0 | 0.0 | 0/1/3 |
| mode 7 | 650 | 74 | 1/3/6 | 2.0 | 2.0 | 0/2/3 |
| mode 8 | 900 | 88 | 1/3/6 | 1.0 | 1.0 | 0/2/3 |
| mode 0 annex | 214 | 115 | 2/5/12 | 2.0 | 0.0 | 1/3/5 |

(⌄ = below MinUnitsPerRow: FALLBACK-TO-GLOBAL.)

| scope | Level | Ascent | Descent | Arch | Trough | Oscillation | apex E/M/L |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 45.0 % | 18.1 % | 26.8 % | 6.5 % | 2.8 % | 0.7 % | 1421/789/549 |
| mode 1 | 45.7 % | 17.2 % | 27.1 % | 7.1 % | 2.3 % | 0.6 % | 554/327/201 |
| mode 2 | 41.4 % | 24.0 % | 25.4 % | 5.8 % | 2.2 % | 1.1 % | 100/50/38 |
| mode 3 | 43.2 % | 17.9 % | 26.0 % | 8.0 % | 3.8 % | 1.2 % | 210/115/79 |
| mode 4 | 45.2 % | 16.5 % | 28.4 % | 5.0 % | 3.9 % | 1.1 % | 126/57/47 |
| mode 5 | 37.3 % | 19.0 % | 33.5 % | 7.0 % | 3.2 % | 0.0 % | 46/18/19 |
| mode 6 | 53.2 % | 13.9 % | 26.6 % | 3.8 % | 2.5 % | 0.0 % | 19/8/7 |
| mode 7 | 42.8 % | 20.8 % | 26.8 % | 5.1 % | 3.8 % | 0.8 % | 154/103/70 |
| mode 8 | 48.0 % | 17.4 % | 25.3 % | 6.2 % | 2.3 % | 0.7 % | 212/111/88 |
| mode 0 annex | 18.7 % | 13.6 % | 39.3 % | 20.1 % | 7.9 % | 0.5 % | 103/41/23 |

| scope | Unison | Step | Third | Fourth | Fifth+ | asc share | register L/M/U | B♭ m/i/u |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| global | 16.8 % | 66.5 % | 13.8 % | 2.1 % | 0.8 % | 43 % | 2218/2249/1079 | 108/340/691 |
| mode 1 | 16.8 % | 66.7 % | 13.6 % | 2.0 % | 0.9 % | 42 % | 662/1003/497 | 43/65/94 |
| mode 2 | 14.7 % | 68.2 % | 14.1 % | 2.5 % | 0.5 % | 44 % | 216/121/25 | 3/0/11 |
| mode 3 | 15.4 % | 68.9 % | 13.1 % | 1.6 % | 1.0 % | 43 % | 180/324/269 | 3/61/202 |
| mode 4 | 18.9 % | 66.8 % | 12.2 % | 1.3 % | 0.8 % | 42 % | 254/185/23 | 6/17/20 |
| mode 5 | 13.5 % | 67.3 % | 15.1 % | 3.8 % | 0.3 % | 40 % | 34/74/50 | 25/30/20 |
| mode 6 | 20.7 % | 56.3 % | 19.5 % | 2.9 % | 0.6 % | 45 % | 58/21/0 | 2/13/0 |
| mode 7 | 15.9 % | 65.6 % | 14.8 % | 2.8 % | 1.0 % | 45 % | 231/253/166 | 12/73/181 |
| mode 8 | 19.0 % | 64.3 % | 14.2 % | 2.2 % | 0.3 % | 45 % | 583/268/49 | 14/81/163 |
| mode 0 annex | 10.9 % | 67.3 % | 17.9 % | 2.5 % | 1.3 % | 43 % | 90/88/36 | 8/46/59 |

| scope | seam ↓3rd+ | ↓step | same | ↑step | ↑3rd+ | shapes distinct | top-5 coverage |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 10.6 % | 24.0 % | 24.1 % | 26.0 % | 15.3 % | 1653 | 13.3 % |
| mode 1 | 10.3 % | 25.0 % | 22.8 % | 26.3 % | 15.5 % | 748 | 15.1 % |
| mode 2 | 12.4 % | 23.8 % | 22.1 % | 26.5 % | 15.2 % | 196 | 14.4 % |
| mode 3 | 10.5 % | 24.8 % | 23.4 % | 27.0 % | 14.2 % | 380 | 16.4 % |
| mode 4 | 9.3 % | 25.8 % | 23.4 % | 29.9 % | 11.7 % | 241 | 15.8 % |
| mode 5 | 9.5 % | 25.9 % | 13.3 % | 26.6 % | 24.7 % | 116 | 14.6 % |
| mode 6 | 8.9 % | 19.0 % | 31.6 % | 20.3 % | 20.3 % | 60 | 21.5 % |
| mode 7 | 11.7 % | 26.0 % | 23.8 % | 24.5 % | 14.0 % | 344 | 14.5 % |
| mode 8 | 10.7 % | 18.9 % | 30.6 % | 23.7 % | 16.2 % | 382 | 19.2 % |
| mode 0 annex | 12.1 % | 15.9 % | 22.4 % | 20.1 % | 29.4 % | 189 | 7.5 % |

Entry/exit histograms (degree:count, relative to the anchors above):

- global entry: -4:18, -3:51, -2:86, -1:435, 0:1007, 1:830, 2:1169, 3:1015, 4:574, 5:206, 6:113, 7:39, 8:1, 9:2
  global exit: -4:26, -3:72, -2:100, -1:599, 0:971, 1:1048, 2:1036, 3:924, 4:463, 5:178, 6:79, 7:48, 8:2
- mode 1 entry: -3:2, -2:2, -1:138, 0:369, 1:199, 2:581, 3:416, 4:340, 5:33, 6:64, 7:18
  mode 1 exit: -3:5, -2:2, -1:228, 0:352, 1:343, 2:465, 3:443, 4:213, 5:48, 6:40, 7:23
- mode 2 entry: -3:5, -2:2, -1:57, 0:87, 1:55, 2:86, 3:55, 4:15
  mode 2 exit: -3:7, -2:3, -1:61, 0:83, 1:101, 2:39, 3:45, 4:21, 6:2
- mode 3 entry: -2:8, -1:55, 0:63, 1:64, 2:222, 3:176, 4:45, 5:107, 6:29, 7:2, 9:2
  mode 3 exit: -4:2, -2:16, -1:57, 0:74, 1:83, 2:212, 3:158, 4:69, 5:75, 6:22, 7:5
- mode 4 entry: -3:1, -2:19, -1:56, 0:79, 1:100, 2:130, 3:61, 4:10, 5:6
  mode 4 exit: -2:35, -1:57, 0:83, 1:129, 2:98, 3:41, 4:13, 5:5, 6:1
- mode 5 entry: -2:1, -1:2, 0:25, 1:19, 2:30, 3:21, 4:27, 5:17, 6:7, 7:9
  mode 5 exit: -3:2, -2:1, -1:4, 0:25, 1:26, 2:42, 3:16, 4:16, 5:13, 6:5, 7:6, 8:2
- mode 6 entry: -3:4, -2:6, -1:3, 0:26, 1:24, 2:8, 3:6, 4:2
  mode 6 exit: -3:5, -2:10, -1:7, 0:21, 1:26, 2:6, 3:2, 4:2
- mode 7 entry: -4:5, -3:13, -2:14, -1:31, 0:104, 1:117, 2:60, 3:157, 4:86, 5:41, 6:13, 7:8, 8:1
  mode 7 exit: -4:8, -3:7, -2:11, -1:42, 0:126, 1:99, 2:91, 3:129, 4:82, 5:35, 6:8, 7:12
- mode 8 entry: -4:13, -3:26, -2:34, -1:93, 0:254, 1:252, 2:52, 3:123, 4:49, 5:2, 7:2
  mode 8 exit: -4:16, -3:46, -2:22, -1:143, 0:207, 1:241, 2:83, 3:90, 4:47, 5:2, 6:1, 7:2
- mode 0 annex entry: -3:5, -2:3, -1:21, 0:41, 1:28, 2:27, 3:39, 4:34, 5:5, 6:5, 7:6
  mode 0 annex exit: -4:5, -3:4, -2:8, -1:29, 0:72, 1:18, 2:28, 3:18, 4:24, 6:4, 7:4

Top shapes (count ≥ 3; degrees relative to the final):

- global: (2)×177, (1)×163, (0)×155, (3)×140, (0,0)×104, (-1)×95, (2,1)×91, (3,2)×88
- mode 1: (2)×86, (4,3)×67, (3)×66, (0)×61, (0,0)×46, (4)×43, (2,1)×42, (2,3)×42
- mode 2: (2,1)×13, (-1)×11, (3,2,1)×10, (0,-1)×9, (0,1)×9, (2,1,0)×8, (1)×7, (1,1)×7
- mode 3: (2)×45, (3)×27, (2,3)×26, (3,2)×15, (5,4,3,2)×14, (2,2)×12, (5)×11, (0,0)×10
- mode 4: (1)×22, (2)×16, (2,1)×15, (0)×10, (2,3,2)×10, (3,2)×10, (0,1)×9, (1,1,1)×9
- mode 5: (2)×7, (0)×6, (5)×4, (0,1)×3, (3,2)×3, (4,2,0)×3, (4,5)×3, (5,4,3,2)×3
- mode 6: (1)×7, (0)×3, (0,0)×3
- mode 7: (0)×24, (3)×23, (1)×22, (3,2)×14, (2)×11, (0,1)×10, (3,3)×10, (4,4)×10
- mode 8: (1)×56, (0)×41, (-1)×27, (0,0)×26, (1,0,-1)×23, (0,1)×18, (3,2)×17, (3,1)×16
- mode 0 annex: (-1,0,0)×5, (0)×5

## Mediatio

Entry anchor: own landing; exit anchor: final.

(Interior cadence-matched words landing OFF the final — in this corpus on the
tenor, by construction of the cutter. A Mediatio never lands on the final:
D294 eleventh amendment, 2026-10-18.)

| scope | units | melodies | notes P10/med/P90 | entry med | exit med | ambitus P10/med/P90 |
|---|---:|---:|---|---:|---:|---|
| global | 332 | 232 | 2/4/6 | -1.0 | 4.0 | 1/2/4 |
| mode 1 | 138 | 95 | 1/4/6 | -1.0 | 4.0 | 0/2/4 |
| mode 2 ⌄ | 29 | 19 | 2/3/5 | 0.0 | 2.0 | 1/2/3 |
| mode 3 ⌄ | 24 | 18 | 2/2/5 | -1.0 | 5.0 | 1/1/3 |
| mode 4 ⌄ | 22 | 18 | 2/4/5 | -1.0 | 3.0 | 1/2/5 |
| mode 5 ⌄ | 20 | 14 | 2/4/7 | 0.0 | 4.0 | 1/2/3 |
| mode 6 ⌄ | 4 | 4 | 3/3/8 | -2.0 | 2.0 | 1/2/5 |
| mode 7 | 59 | 40 | 2/4/7 | 0.0 | 4.0 | 1/2/4 |
| mode 8 | 36 | 24 | 1/4/8 | 0.0 | 3.0 | 0/2/3 |
| mode 0 annex ⌄ | 25 | 18 | 3/6/14 | 0.0 | 4.0 | 1/3/5 |

(⌄ = below MinUnitsPerRow: FALLBACK-TO-GLOBAL.)

| scope | Level | Ascent | Descent | Arch | Trough | Oscillation | apex E/M/L |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 36.7 % | 36.1 % | 14.2 % | 4.5 % | 5.1 % | 3.3 % | 68/47/95 |
| mode 1 | 29.7 % | 41.3 % | 15.2 % | 8.0 % | 4.3 % | 1.4 % | 33/22/42 |
| mode 2 | 41.4 % | 24.1 % | 27.6 % | 3.4 % | 0.0 % | 3.4 % | 7/4/6 |
| mode 3 | 62.5 % | 29.2 % | 4.2 % | 0.0 % | 0.0 % | 4.2 % | 1/2/6 |
| mode 4 | 40.9 % | 45.5 % | 4.5 % | 0.0 % | 4.5 % | 4.5 % | 2/5/6 |
| mode 5 | 35.0 % | 30.0 % | 25.0 % | 5.0 % | 5.0 % | 0.0 % | 6/2/5 |
| mode 6 | 25.0 % | 50.0 % | 0.0 % | 0.0 % | 25.0 % | 0.0 % | 0/0/3 |
| mode 7 | 39.0 % | 33.9 % | 11.9 % | 3.4 % | 11.9 % | 0.0 % | 11/7/18 |
| mode 8 | 38.9 % | 30.6 % | 11.1 % | 0.0 % | 2.8 % | 16.7 % | 8/5/9 |
| mode 0 annex | 12.0 % | 28.0 % | 28.0 % | 20.0 % | 12.0 % | 0.0 % | 12/4/6 |

| scope | Unison | Step | Third | Fourth | Fifth+ | asc share | register L/M/U | B♭ m/i/u |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| global | 7.9 % | 80.5 % | 8.7 % | 2.0 % | 0.9 % | 58 % | 9/123/200 | 21/40/83 |
| mode 1 | 7.1 % | 78.4 % | 11.1 % | 2.6 % | 0.9 % | 59 % | 0/35/103 | 14/22/25 |
| mode 2 | 10.1 % | 84.1 % | 2.9 % | 1.4 % | 1.4 % | 45 % | 5/23/1 | 0/1/0 |
| mode 3 | 6.2 % | 85.4 % | 8.3 % | 0.0 % | 0.0 % | 71 % | 0/0/24 | 0/1/16 |
| mode 4 | 5.0 % | 86.7 % | 3.3 % | 0.0 % | 5.0 % | 70 % | 2/19/1 | 4/4/0 |
| mode 5 | 6.2 % | 87.5 % | 4.7 % | 1.6 % | 0.0 % | 50 % | 0/4/16 | 2/6/3 |
| mode 6 | 13.3 % | 80.0 % | 0.0 % | 6.7 % | 0.0 % | 69 % | 2/2/0 | 0/1/0 |
| mode 7 | 9.0 % | 77.8 % | 10.2 % | 2.4 % | 0.6 % | 57 % | 0/18/41 | 1/0/20 |
| mode 8 | 10.5 % | 80.7 % | 7.9 % | 0.9 % | 0.0 % | 57 % | 0/22/14 | 0/5/19 |
| mode 0 annex | 13.5 % | 61.9 % | 21.9 % | 1.9 % | 0.6 % | 51 % | 5/3/17 | 0/8/7 |

| scope | seam ↓3rd+ | ↓step | same | ↑step | ↑3rd+ | shapes distinct | top-5 coverage |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 24.7 % | 27.7 % | 26.2 % | 14.8 % | 6.6 % | 170 | 21.7 % |
| mode 1 | 29.7 % | 24.6 % | 31.2 % | 2.9 % | 11.6 % | 71 | 33.3 % |
| mode 2 | 17.2 % | 10.3 % | 20.7 % | 48.3 % | 3.4 % | 20 | 41.4 % |
| mode 3 | 29.2 % | 8.3 % | 20.8 % | 41.7 % | 0.0 % | 12 | 70.8 % |
| mode 4 | 4.5 % | 59.1 % | 31.8 % | 0.0 % | 4.5 % | 15 | 54.5 % |
| mode 5 | 30.0 % | 40.0 % | 10.0 % | 15.0 % | 5.0 % | 16 | 45.0 % |
| mode 6 | 0.0 % | 50.0 % | 25.0 % | 0.0 % | 25.0 % | 4 | 100.0 % |
| mode 7 | 15.3 % | 40.7 % | 18.6 % | 22.0 % | 3.4 % | 34 | 39.0 % |
| mode 8 | 36.1 % | 16.7 % | 33.3 % | 13.9 % | 0.0 % | 25 | 41.7 % |
| mode 0 annex | 20.0 % | 8.0 % | 36.0 % | 20.0 % | 16.0 % | 23 | 28.0 % |

Entry/exit histograms (degree:count, relative to the anchors above):

- global entry: -5:3, -4:14, -3:19, -2:63, -1:72, 0:96, 1:34, 2:22, 3:9
  global exit: 2:33, 3:58, 4:217, 5:24
- mode 1 entry: -5:3, -4:8, -3:7, -2:28, -1:28, 0:42, 1:5, 2:12, 3:5
  mode 1 exit: 4:138
- mode 7 entry: -4:2, -3:2, -2:9, -1:16, 0:18, 1:10, 3:2
  mode 7 exit: 4:59
- mode 8 entry: -3:4, -2:7, -1:1, 0:16, 1:6, 2:2
  mode 8 exit: 3:36

Top shapes (count ≥ 3; degrees relative to the final):

- global: (2,3,4)×19, (4)×19, (3,4)×14, (4,3,4)×10, (4,5)×10, (4,5,4)×9, (3)×7, (3,3,4)×6
- mode 1: (4)×14, (2,3,4)×9, (3,4)×9, (4,3,4)×9, (2,4,3,4)×5, (3,3,4)×5, (2,3,3,4)×3, (3,5,4)×3
- mode 7: (2,3,4)×7, (4)×5, (3,4)×4, (4,5,4)×4, (3,2,3,4)×3, (3,4,5,4)×3, (5,4)×3
- mode 8: (3)×5, (4,3)×4

## InternalTermination

Entry anchor: own landing; exit anchor: final.

(Interior cadence-matched words landing ON the final: a Termination unit
interior to its melody — the close of a verse, stanza or Benedicamus
statement. Not a studio word kind of its own: its kind is Termination in a
phrase that is last at its own level. D294 eleventh amendment, 2026-10-18.)

| scope | units | melodies | notes P10/med/P90 | entry med | exit med | ambitus P10/med/P90 |
|---|---:|---:|---|---:|---:|---|
| global | 541 | 333 | 2/4/7 | 1.0 | 0.0 | 1/2/4 |
| mode 1 | 182 | 118 | 1/3/7 | 2.0 | 0.0 | 0/2/4 |
| mode 2 | 40 | 25 | 1/3/6 | 0.0 | 0.0 | 0/1/3 |
| mode 3 | 49 | 34 | 2/4/7 | 1.0 | 0.0 | 1/3/4 |
| mode 4 | 35 | 24 | 2/3/7 | 1.0 | 0.0 | 1/2/3 |
| mode 5 ⌄ | 18 | 11 | 3/4/6 | 1.5 | 0.0 | 1/2/3 |
| mode 6 ⌄ | 8 | 7 | 2/3/12 | 0.5 | 0.0 | 1/1/5 |
| mode 7 | 73 | 47 | 2/4/7 | 2.0 | 0.0 | 1/3/4 |
| mode 8 | 136 | 67 | 2/4/7 | 1.0 | 0.0 | 1/2/4 |
| mode 0 annex | 34 | 28 | 4/7/22 | 2.0 | 0.0 | 2/4/7 |

(⌄ = below MinUnitsPerRow: FALLBACK-TO-GLOBAL.)

| scope | Level | Ascent | Descent | Arch | Trough | Oscillation | apex E/M/L |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 35.7 % | 6.8 % | 42.9 % | 9.8 % | 1.7 % | 3.1 % | 257/65/26 |
| mode 1 | 35.7 % | 0.0 % | 53.3 % | 8.2 % | 0.5 % | 2.2 % | 97/20/0 |
| mode 2 | 52.5 % | 10.0 % | 22.5 % | 10.0 % | 0.0 % | 5.0 % | 9/6/4 |
| mode 3 | 26.5 % | 10.2 % | 46.9 % | 14.3 % | 2.0 % | 0.0 % | 26/7/3 |
| mode 4 | 37.1 % | 14.3 % | 37.1 % | 2.9 % | 2.9 % | 5.7 % | 17/3/2 |
| mode 5 | 16.7 % | 0.0 % | 61.1 % | 11.1 % | 5.6 % | 5.6 % | 12/3/0 |
| mode 6 | 50.0 % | 12.5 % | 25.0 % | 0.0 % | 12.5 % | 0.0 % | 2/0/2 |
| mode 7 | 19.2 % | 5.5 % | 61.6 % | 11.0 % | 1.4 % | 1.4 % | 49/6/4 |
| mode 8 | 44.1 % | 13.2 % | 23.5 % | 11.8 % | 2.2 % | 5.1 % | 45/20/11 |
| mode 0 annex | 8.8 % | 2.9 % | 41.2 % | 35.3 % | 11.8 % | 0.0 % | 28/1/2 |

| scope | Unison | Step | Third | Fourth | Fifth+ | asc share | register L/M/U | B♭ m/i/u |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| global | 8.8 % | 80.3 % | 9.5 % | 1.2 % | 0.2 % | 32 % | 382/158/1 | 12/43/62 |
| mode 1 | 8.2 % | 83.4 % | 7.1 % | 1.1 % | 0.2 % | 30 % | 134/47/1 | 0/0/0 |
| mode 2 | 5.6 % | 75.8 % | 16.9 % | 1.6 % | 0.0 % | 45 % | 37/3/0 | 0/0/1 |
| mode 3 | 5.6 % | 80.7 % | 12.4 % | 1.2 % | 0.0 % | 32 % | 30/19/0 | 0/1/0 |
| mode 4 | 10.2 % | 73.5 % | 14.3 % | 1.0 % | 1.0 % | 38 % | 30/5/0 | 0/0/0 |
| mode 5 | 6.7 % | 86.7 % | 6.7 % | 0.0 % | 0.0 % | 30 % | 9/9/0 | 4/3/0 |
| mode 6 | 10.3 % | 69.0 % | 20.7 % | 0.0 % | 0.0 % | 38 % | 6/2/0 | 2/0/0 |
| mode 7 | 6.4 % | 86.0 % | 6.8 % | 0.8 % | 0.0 % | 22 % | 36/37/0 | 2/25/33 |
| mode 8 | 12.8 % | 75.7 % | 9.5 % | 1.8 % | 0.2 % | 37 % | 100/36/0 | 4/14/28 |
| mode 0 annex | 7.2 % | 70.0 % | 19.3 % | 2.8 % | 0.7 % | 39 % | 16/15/3 | 3/8/9 |

| scope | seam ↓3rd+ | ↓step | same | ↑step | ↑3rd+ | shapes distinct | top-5 coverage |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 2.8 % | 17.9 % | 26.2 % | 25.0 % | 28.1 % | 187 | 40.9 % |
| mode 1 | 0.0 % | 12.1 % | 25.3 % | 13.2 % | 49.5 % | 68 | 45.6 % |
| mode 2 | 0.0 % | 37.5 % | 20.0 % | 7.5 % | 35.0 % | 23 | 52.5 % |
| mode 3 | 2.0 % | 32.7 % | 16.3 % | 26.5 % | 22.4 % | 33 | 36.7 % |
| mode 4 | 2.9 % | 37.1 % | 25.7 % | 22.9 % | 11.4 % | 23 | 42.9 % |
| mode 5 | 5.6 % | 5.6 % | 27.8 % | 27.8 % | 33.3 % | 16 | 38.9 % |
| mode 6 | 0.0 % | 12.5 % | 50.0 % | 25.0 % | 12.5 % | 6 | 87.5 % |
| mode 7 | 2.7 % | 9.6 % | 17.8 % | 43.8 % | 26.0 % | 38 | 50.7 % |
| mode 8 | 7.4 % | 16.2 % | 36.0 % | 35.3 % | 5.1 % | 69 | 39.0 % |
| mode 0 annex | 5.9 % | 11.8 % | 38.2 % | 20.6 % | 23.5 % | 32 | 20.6 % |

Entry/exit histograms (degree:count, relative to the anchors above):

- global entry: -3:10, -2:6, -1:61, 0:134, 1:113, 2:106, 3:87, 4:19, 5:4, 7:1
  global exit: 0:541
- mode 1 entry: -1:23, 0:44, 1:23, 2:62, 3:22, 4:7, 7:1
  mode 1 exit: 0:182
- mode 2 entry: -3:1, -2:1, -1:6, 0:17, 1:9, 2:4, 3:2
  mode 2 exit: 0:40
- mode 3 entry: -2:2, -1:8, 0:9, 1:9, 2:8, 3:10, 5:3
  mode 3 exit: 0:49
- mode 4 entry: -2:1, -1:7, 0:6, 1:11, 2:7, 3:3
  mode 4 exit: 0:35
- mode 7 entry: -3:3, -1:1, 0:9, 1:15, 2:13, 3:24, 4:8
  mode 7 exit: 0:73
- mode 8 entry: -3:5, -2:2, -1:16, 0:42, 1:39, 2:6, 3:22, 4:3, 5:1
  mode 8 exit: 0:136
- mode 0 annex entry: -3:2, 0:9, 1:4, 2:7, 3:6, 4:3, 5:2, 7:1
  mode 0 annex exit: 0:34

Top shapes (count ≥ 3; degrees relative to the final):

- global: (1,0)×52, (0)×47, (2,1,0)×47, (3,2,1,0)×43, (-1,0)×32, (0,-1,0)×17, (0,1,0)×16, (1,1,0)×11
- mode 1: (2,1,0)×24, (-1,0)×19, (0)×19, (3,2,1,0)×11, (1,0)×10, (0,-1,0)×9, (1,2,1,0)×5, (2,1,0,1,0)×5
- mode 2: (0)×7, (-1,0)×4, (2,1,0)×4, (0,-1,0)×3, (1,0)×3
- mode 3: (3,2,1,0)×5, (1,0)×4, (-1,0)×3, (0)×3, (2,1,0)×3
- mode 4: (1,0)×4, (0)×3, (1,-1,0)×3, (2,1,0)×3
- mode 7: (3,2,1,0)×15, (2,1,0)×9, (1,0)×6, (4,3,2,1,0)×4, (0)×3
- mode 8: (1,0)×22, (0)×12, (0,1,0)×9, (3,2,1,0)×6, (-1,0)×4, (-1,0,1,0)×4, (1,1,0)×4, (-3,-3,-1,0,1,0)×3
- mode 0 annex: none reached the count floor

## InternalMelisma

Entry anchor: final; exit anchor: final.

(One syllable's notes alone, any syllable of ≥ 6 notes except the
melody's last — an overlay; the word carrying it keeps its own kind. D294
twenty-first and twenty-second amendments, 2026-10-19.)

| scope | units | melodies | notes P10/med/P90 | entry med | exit med | ambitus P10/med/P90 |
|---|---:|---:|---|---:|---:|---|
| global | 180 | 129 | 6/8/22 | 2.0 | 0.0 | 2/3/6 |
| mode 1 | 74 | 53 | 6/7/16 | 2.0 | 1.0 | 2/3/5 |
| mode 2 ⌄ | 28 | 16 | 6/11/27 | 0.0 | 0.0 | 3/4/7 |
| mode 3 ⌄ | 8 | 8 | 6/6/22 | 4.0 | 1.5 | 3/4/7 |
| mode 4 ⌄ | 5 | 3 | 6/7/28 | 1.0 | 0.0 | 2/3/4 |
| mode 5 ⌄ | 10 | 8 | 7/9/20 | 3.0 | 1.5 | 3/5/7 |
| mode 6 ⌄ | 9 | 7 | 6/7/20 | 0.0 | 0.0 | 2/5/7 |
| mode 7 ⌄ | 10 | 8 | 6/6/9 | 2.5 | -0.5 | 2/3/4 |
| mode 8 | 36 | 26 | 6/7/23 | 1.0 | 0.0 | 2/3/6 |
| mode 0 annex | 701 | 523 | 6/8/15 | 0.0 | 0.0 | 2/4/6 |

(⌄ = below MinUnitsPerRow: FALLBACK-TO-GLOBAL.)

| scope | Level | Ascent | Descent | Arch | Trough | Oscillation | apex E/M/L |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 0.0 % | 10.0 % | 25.6 % | 52.2 % | 11.1 % | 1.1 % | 82/82/16 |
| mode 1 | 0.0 % | 10.8 % | 25.7 % | 54.1 % | 9.5 % | 0.0 % | 29/39/6 |
| mode 2 | 0.0 % | 10.7 % | 10.7 % | 67.9 % | 10.7 % | 0.0 % | 12/13/3 |
| mode 3 | 0.0 % | 0.0 % | 25.0 % | 50.0 % | 25.0 % | 0.0 % | 4/4/0 |
| mode 4 | 0.0 % | 0.0 % | 20.0 % | 40.0 % | 20.0 % | 20.0 % | 1/4/0 |
| mode 5 | 0.0 % | 10.0 % | 20.0 % | 50.0 % | 20.0 % | 0.0 % | 6/2/2 |
| mode 6 | 0.0 % | 22.2 % | 11.1 % | 44.4 % | 22.2 % | 0.0 % | 4/3/2 |
| mode 7 | 0.0 % | 0.0 % | 60.0 % | 30.0 % | 10.0 % | 0.0 % | 6/4/0 |
| mode 8 | 0.0 % | 11.1 % | 33.3 % | 47.2 % | 5.6 % | 2.8 % | 20/13/3 |
| mode 0 annex | 0.1 % | 16.8 % | 17.0 % | 52.9 % | 12.1 % | 1.0 % | 323/270/107 |

| scope | Unison | Step | Third | Fourth | Fifth+ | asc share | register L/M/U | B♭ m/i/u |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| global | 10.2 % | 69.4 % | 16.5 % | 2.9 % | 1.0 % | 44 % | 58/84/38 | 23/69/48 |
| mode 1 | 11.7 % | 69.5 % | 15.4 % | 2.3 % | 1.1 % | 45 % | 21/30/23 | 7/17/9 |
| mode 2 | 6.8 % | 67.0 % | 21.8 % | 4.1 % | 0.3 % | 48 % | 9/15/4 | 2/3/2 |
| mode 3 | 8.1 % | 67.6 % | 13.5 % | 6.8 % | 4.1 % | 38 % | 1/4/3 | 0/3/6 |
| mode 4 | 7.7 % | 80.8 % | 9.6 % | 1.9 % | 0.0 % | 48 % | 4/1/0 | 1/0/0 |
| mode 5 | 11.5 % | 68.5 % | 14.6 % | 3.8 % | 1.5 % | 42 % | 1/5/4 | 6/9/4 |
| mode 6 | 9.5 % | 70.3 % | 18.9 % | 1.4 % | 0.0 % | 46 % | 3/6/0 | 2/3/0 |
| mode 7 | 6.6 % | 85.2 % | 8.2 % | 0.0 % | 0.0 % | 33 % | 5/4/1 | 0/8/5 |
| mode 8 | 12.5 % | 67.7 % | 16.3 % | 2.4 % | 1.2 % | 44 % | 14/19/3 | 5/26/22 |
| mode 0 annex | 10.1 % | 69.5 % | 16.6 % | 2.8 % | 0.9 % | 47 % | 355/290/56 | 34/232/308 |

| scope | seam ↓3rd+ | ↓step | same | ↑step | ↑3rd+ | shapes distinct | top-5 coverage |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 10.0 % | 36.1 % | 26.1 % | 15.6 % | 12.2 % | 159 | 10.6 % |
| mode 1 | 13.5 % | 32.4 % | 29.7 % | 8.1 % | 16.2 % | 59 | 25.7 % |
| mode 2 | 17.9 % | 50.0 % | 14.3 % | 7.1 % | 10.7 % | 26 | 25.0 % |
| mode 3 | 0.0 % | 37.5 % | 12.5 % | 50.0 % | 0.0 % | 8 | 62.5 % |
| mode 4 | 0.0 % | 40.0 % | 40.0 % | 20.0 % | 0.0 % | 5 | 100.0 % |
| mode 5 | 0.0 % | 40.0 % | 30.0 % | 30.0 % | 0.0 % | 10 | 50.0 % |
| mode 6 | 0.0 % | 22.2 % | 55.6 % | 22.2 % | 0.0 % | 8 | 66.7 % |
| mode 7 | 10.0 % | 20.0 % | 20.0 % | 40.0 % | 10.0 % | 10 | 50.0 % |
| mode 8 | 5.6 % | 38.9 % | 22.2 % | 16.7 % | 16.7 % | 35 | 16.7 % |
| mode 0 annex | 8.0 % | 36.7 % | 26.8 % | 16.8 % | 11.7 % | 678 | 2.3 % |

Entry/exit histograms (degree:count, relative to the anchors above):

- global entry: -3:3, -2:2, -1:7, 0:55, 1:20, 2:28, 3:23, 4:31, 5:7, 6:4
  global exit: -4:1, -3:3, -2:4, -1:26, 0:59, 1:23, 2:23, 3:25, 4:9, 5:6, 6:1
- mode 1 entry: -1:1, 0:24, 1:4, 2:14, 3:8, 4:21, 6:2
  mode 1 exit: -3:1, -1:12, 0:19, 1:7, 2:11, 3:15, 4:6, 5:3
- mode 8 entry: -3:2, -2:1, -1:1, 0:8, 1:10, 2:4, 3:8, 5:1, 6:1
  mode 8 exit: -4:1, -2:2, -1:5, 0:14, 1:7, 2:3, 3:4
- mode 0 annex entry: -7:1, -6:2, -5:14, -4:32, -3:38, -2:55, -1:64, 0:197, 1:89, 2:85, 3:54, 4:48, 5:14, 6:1, 7:7
  mode 0 annex exit: -7:2, -5:7, -4:33, -3:34, -2:48, -1:71, 0:242, 1:92, 2:71, 3:42, 4:47, 5:10, 6:1, 8:1

Top shapes (count ≥ 3; degrees relative to the final):

- global: (4,3,4,5,4,3,3)×6, (0,2,0,0,0,-1)×5, (4,3,4,6,4,3)×4
- mode 1: (4,3,4,5,4,3,3)×6, (0,2,0,0,0,-1)×5, (4,3,4,6,4,3)×4
- mode 8: none reached the count floor
- mode 0 annex: (1,0,3,2,1,1)×5, (0,1,2,3,2,1,0)×4, (2,3,4,5,3,4,1,2,3)×3

## ChainedMelisma

Entry anchor: final; exit anchor: final.

(A run of ≥ 2 consecutive syllables of ≥ 4 notes each, word
boundaries ignored, measured in every position — an overlay. D294 fifteenth
to twentieth amendments, 2026-10-19. The note count is the whole run's.)

Positions: modes 1–8 Interior 26, InLastWord 16, EndsMelody 1; mode-0 annex Interior 34, InLastWord 62, EndsMelody 314.

| scope | units | melodies | notes P10/med/P90 | entry med | exit med | ambitus P10/med/P90 |
|---|---:|---:|---|---:|---:|---|
| global | 43 | 37 | 8/11/35 | 2.0 | 0.0 | 3/4/7 |
| mode 1 ⌄ | 17 | 15 | 8/11/35 | 2.0 | 1.0 | 2/4/6 |
| mode 2 ⌄ | 5 | 5 | 9/12/43 | 2.0 | 0.0 | 4/5/5 |
| mode 3 ⌄ | 4 | 4 | 8/9/16 | 2.5 | 0.0 | 3/5/7 |
| mode 4 ⌄ | 2 | 2 | 12/12/33 | 2.5 | -0.5 | 4/4/5 |
| mode 5 ⌄ | 1 | 1 | 12/12/12 | 0.0 | -1.0 | 3/3/3 |
| mode 6 ⌄ | 1 | 1 | 24/24/24 | 0.0 | -1.0 | 8/8/8 |
| mode 7 ⌄ | 1 | 1 | 10/10/10 | 2.0 | -1.0 | 4/4/4 |
| mode 8 ⌄ | 12 | 8 | 9/11/35 | 1.5 | 1.5 | 3/4/7 |
| mode 0 annex | 410 | 397 | 13/31/37 | 0.0 | 0.0 | 4/5/7 |

(⌄ = below MinUnitsPerRow: FALLBACK-TO-GLOBAL.)

| scope | Level | Ascent | Descent | Arch | Trough | Oscillation | apex E/M/L |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 0.0 % | 9.3 % | 25.6 % | 48.8 % | 14.0 % | 2.3 % | 28/8/7 |
| mode 1 | 0.0 % | 11.8 % | 23.5 % | 47.1 % | 11.8 % | 5.9 % | 10/2/5 |
| mode 2 | 0.0 % | 0.0 % | 40.0 % | 60.0 % | 0.0 % | 0.0 % | 3/2/0 |
| mode 3 | 0.0 % | 25.0 % | 25.0 % | 50.0 % | 0.0 % | 0.0 % | 3/1/0 |
| mode 4 | 0.0 % | 0.0 % | 50.0 % | 0.0 % | 50.0 % | 0.0 % | 2/0/0 |
| mode 5 | 0.0 % | 0.0 % | 0.0 % | 100.0 % | 0.0 % | 0.0 % | 1/0/0 |
| mode 6 | 0.0 % | 0.0 % | 0.0 % | 100.0 % | 0.0 % | 0.0 % | 1/0/0 |
| mode 7 | 0.0 % | 0.0 % | 100.0 % | 0.0 % | 0.0 % | 0.0 % | 0/1/0 |
| mode 8 | 0.0 % | 8.3 % | 16.7 % | 50.0 % | 25.0 % | 0.0 % | 8/2/2 |
| mode 0 annex | 0.0 % | 8.0 % | 5.1 % | 79.3 % | 7.6 % | 0.0 % | 196/160/54 |

| scope | Unison | Step | Third | Fourth | Fifth+ | asc share | register L/M/U | B♭ m/i/u |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| global | 11.3 % | 67.7 % | 17.1 % | 2.9 % | 0.9 % | 47 % | 15/23/5 | 0/26/18 |
| mode 1 | 13.4 % | 67.5 % | 14.6 % | 3.3 % | 1.2 % | 47 % | 3/11/3 | 0/7/1 |
| mode 2 | 9.4 % | 66.7 % | 22.9 % | 1.0 % | 0.0 % | 47 % | 1/3/1 | 0/0/0 |
| mode 3 | 2.6 % | 74.4 % | 17.9 % | 2.6 % | 2.6 % | 37 % | 2/2/0 | 0/2/2 |
| mode 4 | 11.6 % | 72.1 % | 11.6 % | 2.3 % | 2.3 % | 39 % | 2/0/0 | 0/0/0 |
| mode 5 | 0.0 % | 100.0 % | 0.0 % | 0.0 % | 0.0 % | 45 % | 1/0/0 | 0/0/0 |
| mode 6 | 4.3 % | 65.2 % | 30.4 % | 0.0 % | 0.0 % | 50 % | 0/1/0 | 0/1/0 |
| mode 7 | 22.2 % | 77.8 % | 0.0 % | 0.0 % | 0.0 % | 29 % | 0/1/0 | 0/3/1 |
| mode 8 | 12.3 % | 64.2 % | 18.7 % | 4.3 % | 0.5 % | 50 % | 6/5/1 | 0/13/14 |
| mode 0 annex | 13.4 % | 65.2 % | 16.8 % | 3.4 % | 1.3 % | 48 % | 207/182/21 | 45/359/569 |

| scope | seam ↓3rd+ | ↓step | same | ↑step | ↑3rd+ | shapes distinct | top-5 coverage |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 11.9 % | 45.2 % | 14.3 % | 26.2 % | 2.4 % | 42 | 14.0 % |
| mode 1 | 23.5 % | 35.3 % | 5.9 % | 29.4 % | 5.9 % | 17 | 29.4 % |
| mode 2 | 25.0 % | 25.0 % | 50.0 % | 0.0 % | 0.0 % | 5 | 100.0 % |
| mode 3 | 0.0 % | 75.0 % | 0.0 % | 25.0 % | 0.0 % | 4 | 100.0 % |
| mode 4 | 0.0 % | 50.0 % | 50.0 % | 0.0 % | 0.0 % | 2 | 100.0 % |
| mode 5 | 0.0 % | 0.0 % | 0.0 % | 100.0 % | 0.0 % | 1 | 100.0 % |
| mode 6 | 0.0 % | 0.0 % | 0.0 % | 100.0 % | 0.0 % | 1 | 100.0 % |
| mode 7 | 0.0 % | 0.0 % | 0.0 % | 100.0 % | 0.0 % | 1 | 100.0 % |
| mode 8 | 0.0 % | 66.7 % | 16.7 % | 16.7 % | 0.0 % | 11 | 50.0 % |
| mode 0 annex | 4.2 % | 42.7 % | 18.8 % | 28.1 % | 6.2 % | 410 | 1.2 % |

Entry/exit histograms (degree:count, relative to the anchors above):

- global entry: -2:1, -1:3, 0:10, 1:4, 2:7, 3:9, 4:7, 5:1, 6:1
  global exit: -1:8, 0:16, 1:5, 2:7, 3:4, 4:2, 5:1
- mode 0 annex entry: -7:1, -6:2, -5:8, -4:25, -3:33, -2:39, -1:47, 0:114, 1:48, 2:37, 3:23, 4:20, 5:6, 6:2, 7:5
  mode 0 annex exit: -7:1, -4:3, -3:3, -2:4, -1:13, 0:345, 1:16, 2:18, 3:4, 4:2, 6:1

Top shapes (count ≥ 3; degrees relative to the final):

- global: none reached the count floor
- mode 0 annex: none reached the count floor

## Termination

Entry anchor: own landing; exit anchor: final.

| scope | units | melodies | notes P10/med/P90 | entry med | exit med | ambitus P10/med/P90 |
|---|---:|---:|---|---:|---:|---|
| global | 552 | 552 | 2/4/7 | 1.0 | 0.0 | 0/2/3 |
| mode 1 | 190 | 190 | 2/5/7 | 1.0 | 0.0 | 0/2/4 |
| mode 2 | 47 | 47 | 2/4/13 | 0.0 | 0.0 | 0/2/4 |
| mode 3 | 69 | 69 | 2/5/8 | 1.0 | 0.0 | 0/2/4 |
| mode 4 | 48 | 48 | 2/4/7 | 0.0 | 0.0 | 0/2/3 |
| mode 5 ⌄ | 22 | 22 | 3/4/9 | 1.0 | 0.0 | 1/3/5 |
| mode 6 ⌄ | 10 | 10 | 2/3/12 | 0.0 | 0.0 | 0/1/5 |
| mode 7 | 75 | 75 | 2/4/7 | 1.0 | 0.0 | 0/2/3 |
| mode 8 | 91 | 91 | 2/4/7 | 0.0 | 0.0 | 0/1/3 |
| mode 0 annex | 139 | 139 | 4/10/18 | 0.0 | 0.0 | 1/4/6 |

(⌄ = below MinUnitsPerRow: FALLBACK-TO-GLOBAL.)

| scope | Level | Ascent | Descent | Arch | Trough | Oscillation | apex E/M/L |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 39.3 % | 4.9 % | 40.4 % | 13.8 % | 0.7 % | 0.9 % | 231/94/8 |
| mode 1 | 32.1 % | 0.0 % | 48.4 % | 17.9 % | 0.0 % | 1.6 % | 97/31/0 |
| mode 2 | 42.6 % | 4.3 % | 27.7 % | 23.4 % | 2.1 % | 0.0 % | 17/8/2 |
| mode 3 | 21.7 % | 5.8 % | 58.0 % | 13.0 % | 0.0 % | 1.4 % | 38/16/0 |
| mode 4 | 47.9 % | 2.1 % | 39.6 % | 8.3 % | 2.1 % | 0.0 % | 18/6/0 |
| mode 5 | 27.3 % | 4.5 % | 45.5 % | 22.7 % | 0.0 % | 0.0 % | 9/5/2 |
| mode 6 | 60.0 % | 0.0 % | 30.0 % | 10.0 % | 0.0 % | 0.0 % | 2/2/0 |
| mode 7 | 44.0 % | 4.0 % | 42.7 % | 6.7 % | 1.3 % | 1.3 % | 30/11/1 |
| mode 8 | 58.2 % | 17.6 % | 15.4 % | 7.7 % | 1.1 % | 0.0 % | 20/15/3 |
| mode 0 annex | 10.1 % | 2.9 % | 23.7 % | 51.1 % | 11.5 % | 0.7 % | 71/51/3 |

| scope | Unison | Step | Third | Fourth | Fifth+ | asc share | register L/M/U | B♭ m/i/u |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| global | 22.9 % | 67.6 % | 8.5 % | 0.9 % | 0.1 % | 39 % | 469/82/1 | 7/38/22 |
| mode 1 | 21.2 % | 68.4 % | 9.5 % | 0.7 % | 0.1 % | 34 % | 147/43/0 | 0/0/0 |
| mode 2 | 17.3 % | 66.1 % | 14.1 % | 2.4 % | 0.0 % | 45 % | 44/3/0 | 0/0/2 |
| mode 3 | 20.8 % | 71.9 % | 6.9 % | 0.3 % | 0.0 % | 36 % | 54/15/0 | 0/3/0 |
| mode 4 | 25.0 % | 66.7 % | 7.1 % | 1.2 % | 0.0 % | 40 % | 47/1/0 | 0/0/0 |
| mode 5 | 17.0 % | 74.0 % | 7.0 % | 0.0 % | 2.0 % | 36 % | 15/6/1 | 5/2/0 |
| mode 6 | 30.2 % | 60.5 % | 7.0 % | 2.3 % | 0.0 % | 40 % | 9/1/0 | 0/1/0 |
| mode 7 | 21.6 % | 71.6 % | 6.7 % | 0.0 % | 0.0 % | 39 % | 67/8/0 | 0/20/14 |
| mode 8 | 33.3 % | 59.5 % | 5.9 % | 1.2 % | 0.0 % | 48 % | 86/5/0 | 2/12/6 |
| mode 0 annex | 12.8 % | 74.0 % | 10.6 % | 1.8 % | 0.8 % | 45 % | 97/42/0 | 10/40/38 |

| scope | seam ↓3rd+ | ↓step | same | ↑step | ↑3rd+ | shapes distinct | top-5 coverage |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | — | — | — | — | — | 208 | 29.2 % |
| mode 1 | — | — | — | — | — | 82 | 34.2 % |
| mode 2 | — | — | — | — | — | 35 | 31.9 % |
| mode 3 | — | — | — | — | — | 48 | 30.4 % |
| mode 4 | — | — | — | — | — | 29 | 47.9 % |
| mode 5 | — | — | — | — | — | 19 | 36.4 % |
| mode 6 | — | — | — | — | — | 8 | 70.0 % |
| mode 7 | — | — | — | — | — | 47 | 30.7 % |
| mode 8 | — | — | — | — | — | 43 | 50.5 % |
| mode 0 annex | — | — | — | — | — | 133 | 7.9 % |

Entry/exit histograms (degree:count, relative to the anchors above):

- global entry: -3:2, -2:13, -1:57, 0:203, 1:137, 2:97, 3:33, 4:9, 5:1
  global exit: 0:552
- mode 1 entry: -1:14, 0:73, 1:36, 2:41, 3:22, 4:4
  mode 1 exit: 0:190
- mode 2 entry: -3:2, -1:9, 0:19, 1:7, 2:9, 4:1
  mode 2 exit: 0:47
- mode 3 entry: -2:1, -1:9, 0:15, 1:15, 2:25, 3:4
  mode 3 exit: 0:69
- mode 4 entry: -2:1, -1:8, 0:16, 1:15, 2:7, 3:1
  mode 4 exit: 0:48
- mode 7 entry: -2:1, -1:7, 0:21, 1:34, 2:9, 3:3
  mode 7 exit: 0:75
- mode 8 entry: -2:8, -1:10, 0:48, 1:19, 2:2, 3:2, 4:2
  mode 8 exit: 0:91
- mode 0 annex entry: -4:1, -3:2, -2:5, -1:23, 0:40, 1:32, 2:12, 3:8, 4:14, 5:2
  mode 0 annex exit: 0:139

Top shapes (count ≥ 3; degrees relative to the final):

- global: (0,0)×83, (0,-1,0,0)×28, (-1,0,0)×17, (0,-1,0)×17, (1,0,-1,0,0)×16, (2,1,0,0)×16, (1,0,-1,0)×15, (0,2,1,0,0)×13
- mode 1: (0,0)×25, (0,-1,0,0)×13, (0,2,1,0,0)×10, (2,1,0)×9, (3,2,1,0,0)×8, (-1,0,0)×7, (1,2,1,0,0)×6, (2,1,0,0)×6
- mode 2: (0,0)×5, (-1,0)×3, (0,-1,0)×3
- mode 3: (0,0)×8, (1,0,-1,0,0)×5, (1,0,-1,0)×4
- mode 4: (0,0)×10, (1,0,-1,0,0)×6, (-1,0,0)×3
- mode 7: (0,0)×8, (0,-1,0)×5, (1,0,0)×4, (-1,0,0)×3, (0,1,1,0,0)×3, (2,1,0,0)×3
- mode 8: (0,0)×22, (0,-1,0,0)×9, (0,1,1,0,0)×7, (-2,-1,0,0,0)×4, (1,0,0)×4
- mode 0 annex: (-1,0,0)×3

## Cauda

Entry anchor: final; exit anchor: final.

| scope | units | melodies | notes P10/med/P90 | entry med | exit med | ambitus P10/med/P90 |
|---|---:|---:|---|---:|---:|---|
| global ⌄ | 3 | 3 | 6/19/32 | 1.0 | 0.0 | 2/5/6 |
| mode 1 ⌄ | 0 | 0 | 0/0/0 | 0.0 | 0.0 | 0/0/0 |
| mode 2 ⌄ | 2 | 2 | 19/19/32 | 2.0 | 0.0 | 5/5/6 |
| mode 3 ⌄ | 0 | 0 | 0/0/0 | 0.0 | 0.0 | 0/0/0 |
| mode 4 ⌄ | 0 | 0 | 0/0/0 | 0.0 | 0.0 | 0/0/0 |
| mode 5 ⌄ | 0 | 0 | 0/0/0 | 0.0 | 0.0 | 0/0/0 |
| mode 6 ⌄ | 0 | 0 | 0/0/0 | 0.0 | 0.0 | 0/0/0 |
| mode 7 ⌄ | 0 | 0 | 0/0/0 | 0.0 | 0.0 | 0/0/0 |
| mode 8 ⌄ | 1 | 1 | 6/6/6 | 1.0 | 0.0 | 2/2/2 |
| mode 0 annex ⌄ | 4 | 4 | 7/9/15 | 1.0 | 0.0 | 3/5/7 |

(⌄ = below MinUnitsPerRow: FALLBACK-TO-GLOBAL.)

| scope | Level | Ascent | Descent | Arch | Trough | Oscillation | apex E/M/L |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | 0.0 % | 0.0 % | 66.7 % | 33.3 % | 0.0 % | 0.0 % | 2/1/0 |
| mode 1 | — | — | — | — | — | — | 0/0/0 |
| mode 2 | 0.0 % | 0.0 % | 50.0 % | 50.0 % | 0.0 % | 0.0 % | 1/1/0 |
| mode 3 | — | — | — | — | — | — | 0/0/0 |
| mode 4 | — | — | — | — | — | — | 0/0/0 |
| mode 5 | — | — | — | — | — | — | 0/0/0 |
| mode 6 | — | — | — | — | — | — | 0/0/0 |
| mode 7 | — | — | — | — | — | — | 0/0/0 |
| mode 8 | 0.0 % | 0.0 % | 100.0 % | 0.0 % | 0.0 % | 0.0 % | 1/0/0 |
| mode 0 annex | 0.0 % | 0.0 % | 0.0 % | 75.0 % | 25.0 % | 0.0 % | 2/2/0 |

| scope | Unison | Step | Third | Fourth | Fifth+ | asc share | register L/M/U | B♭ m/i/u |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| global | 11.1 % | 70.4 % | 16.7 % | 1.9 % | 0.0 % | 46 % | 1/2/0 | 0/1/3 |
| mode 1 | — | — | — | — | — | 0 % | 0/0/0 | 0/0/0 |
| mode 2 | 10.2 % | 71.4 % | 16.3 % | 2.0 % | 0.0 % | 45 % | 1/1/0 | 0/0/2 |
| mode 3 | — | — | — | — | — | 0 % | 0/0/0 | 0/0/0 |
| mode 4 | — | — | — | — | — | 0 % | 0/0/0 | 0/0/0 |
| mode 5 | — | — | — | — | — | 0 % | 0/0/0 | 0/0/0 |
| mode 6 | — | — | — | — | — | 0 % | 0/0/0 | 0/0/0 |
| mode 7 | — | — | — | — | — | 0 % | 0/0/0 | 0/0/0 |
| mode 8 | 20.0 % | 60.0 % | 20.0 % | 0.0 % | 0.0 % | 50 % | 0/1/0 | 0/1/1 |
| mode 0 annex | 7.5 % | 62.5 % | 25.0 % | 5.0 % | 0.0 % | 46 % | 2/2/0 | 0/1/0 |

| scope | seam ↓3rd+ | ↓step | same | ↑step | ↑3rd+ | shapes distinct | top-5 coverage |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | — | — | — | — | — | 3 | 100.0 % |
| mode 1 | — | — | — | — | — | 0 | 0.0 % |
| mode 2 | — | — | — | — | — | 2 | 100.0 % |
| mode 3 | — | — | — | — | — | 0 | 0.0 % |
| mode 4 | — | — | — | — | — | 0 | 0.0 % |
| mode 5 | — | — | — | — | — | 0 | 0.0 % |
| mode 6 | — | — | — | — | — | 0 | 0.0 % |
| mode 7 | — | — | — | — | — | 0 | 0.0 % |
| mode 8 | — | — | — | — | — | 1 | 100.0 % |
| mode 0 annex | — | — | — | — | — | 4 | 100.0 % |

Entry/exit histograms (degree:count, relative to the anchors above):

- global entry: 1:2, 3:1
  global exit: 0:3

Top shapes (count ≥ 3; degrees relative to the final):

- global: none reached the count floor

## TerminalMelismaAppendage

Entry anchor: final; exit anchor: final.

| scope | units | melodies | notes P10/med/P90 | entry med | exit med | ambitus P10/med/P90 |
|---|---:|---:|---|---:|---:|---|
| global ⌄ | 0 | 0 | 0/0/0 | 0.0 | 0.0 | 0/0/0 |
| mode 1 ⌄ | 0 | 0 | 0/0/0 | 0.0 | 0.0 | 0/0/0 |
| mode 2 ⌄ | 0 | 0 | 0/0/0 | 0.0 | 0.0 | 0/0/0 |
| mode 3 ⌄ | 0 | 0 | 0/0/0 | 0.0 | 0.0 | 0/0/0 |
| mode 4 ⌄ | 0 | 0 | 0/0/0 | 0.0 | 0.0 | 0/0/0 |
| mode 5 ⌄ | 0 | 0 | 0/0/0 | 0.0 | 0.0 | 0/0/0 |
| mode 6 ⌄ | 0 | 0 | 0/0/0 | 0.0 | 0.0 | 0/0/0 |
| mode 7 ⌄ | 0 | 0 | 0/0/0 | 0.0 | 0.0 | 0/0/0 |
| mode 8 ⌄ | 0 | 0 | 0/0/0 | 0.0 | 0.0 | 0/0/0 |
| mode 0 annex | 508 | 508 | 16/22/29 | 0.0 | 0.0 | 4/5/7 |

(⌄ = below MinUnitsPerRow: FALLBACK-TO-GLOBAL.)

| scope | Level | Ascent | Descent | Arch | Trough | Oscillation | apex E/M/L |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | — | — | — | — | — | — | 0/0/0 |
| mode 1 | — | — | — | — | — | — | 0/0/0 |
| mode 2 | — | — | — | — | — | — | 0/0/0 |
| mode 3 | — | — | — | — | — | — | 0/0/0 |
| mode 4 | — | — | — | — | — | — | 0/0/0 |
| mode 5 | — | — | — | — | — | — | 0/0/0 |
| mode 6 | — | — | — | — | — | — | 0/0/0 |
| mode 7 | — | — | — | — | — | — | 0/0/0 |
| mode 8 | — | — | — | — | — | — | 0/0/0 |
| mode 0 annex | 0.0 % | 9.6 % | 13.2 % | 67.1 % | 10.0 % | 0.0 % | 329/123/56 |

| scope | Unison | Step | Third | Fourth | Fifth+ | asc share | register L/M/U | B♭ m/i/u |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| global | — | — | — | — | — | 0 % | 0/0/0 | 0/0/0 |
| mode 1 | — | — | — | — | — | 0 % | 0/0/0 | 0/0/0 |
| mode 2 | — | — | — | — | — | 0 % | 0/0/0 | 0/0/0 |
| mode 3 | — | — | — | — | — | 0 % | 0/0/0 | 0/0/0 |
| mode 4 | — | — | — | — | — | 0 % | 0/0/0 | 0/0/0 |
| mode 5 | — | — | — | — | — | 0 % | 0/0/0 | 0/0/0 |
| mode 6 | — | — | — | — | — | 0 % | 0/0/0 | 0/0/0 |
| mode 7 | — | — | — | — | — | 0 % | 0/0/0 | 0/0/0 |
| mode 8 | — | — | — | — | — | 0 % | 0/0/0 | 0/0/0 |
| mode 0 annex | 14.3 % | 63.8 % | 16.7 % | 3.5 % | 1.7 % | 47 % | 263/225/20 | 35/309/556 |

| scope | seam ↓3rd+ | ↓step | same | ↑step | ↑3rd+ | shapes distinct | top-5 coverage |
|---|---:|---:|---:|---:|---:|---:|---:|
| global | — | — | — | — | — | 0 | 0.0 % |
| mode 1 | — | — | — | — | — | 0 | 0.0 % |
| mode 2 | — | — | — | — | — | 0 | 0.0 % |
| mode 3 | — | — | — | — | — | 0 | 0.0 % |
| mode 4 | — | — | — | — | — | 0 | 0.0 % |
| mode 5 | — | — | — | — | — | 0 | 0.0 % |
| mode 6 | — | — | — | — | — | 0 | 0.0 % |
| mode 7 | — | — | — | — | — | 0 | 0.0 % |
| mode 8 | — | — | — | — | — | 0 | 0.0 % |
| mode 0 annex | — | — | — | — | — | 505 | 1.6 % |

Entry/exit histograms (degree:count, relative to the anchors above):

- global entry: —
  global exit: —
- mode 0 annex entry: -5:3, -4:31, -3:37, -2:28, -1:45, 0:159, 1:66, 2:40, 3:44, 4:44, 5:10, 6:1
  mode 0 annex exit: 0:508

Top shapes (count ≥ 3; degrees relative to the final):

- global: none reached the count floor
- mode 0 annex: none reached the count floor

## Flexa figures (the C5 observable: below-axis dips inside Tenor units)

| scope | figures | flexa-eligible | returns | drops | depth degrees (d:n) | depth semitones (s:n) | length notes (l:n) |
|---|---:|---:|---:|---:|---|---|---|
| global | 53 | 52 | 33 | 19 | 1:45, 2:7 | 1:14, 2:31, 3:7 | 1:45, 2:7 |
| mode 1 | 19 | 19 | 15 | 4 | 1:19 | 2:19 | 1:18, 2:1 |
| mode 2 | 6 | 6 | 5 | 1 | 1:3, 2:3 | 1:3, 3:3 | 1:4, 2:2 |
| mode 3 | 7 | 7 | 2 | 5 | 1:6, 2:1 | 1:6, 3:1 | 1:6, 2:1 |
| mode 4 | 4 | 4 | 2 | 2 | 1:4 | 2:4 | 1:2, 2:2 |
| mode 5 | 1 | 1 | 1 | 0 | 1:1 | 2:1 | 1:1 |
| mode 7 | 7 | 7 | 3 | 4 | 1:7 | 2:7 | 1:6, 2:1 |
| mode 8 | 9 | 8 | 5 | 3 | 1:5, 2:3 | 1:5, 3:3 | 1:8 |

Length counts the notes below the axis, from the departure to the last
note before the line comes back up to the axis or the Tenor unit ends.

Semitone depths use the modal contract's scale (B natural where the contract
says so); marked/inferred flats are NOT applied to depths — the B♭ modes'
depth-3 counts may therefore overstate minor thirds where a flat governed.

## CONFLICT FINDINGS (C1–C10, per the D294 first amendment)

### C1 + C8 — initium length model and note counts

Initium units (known-mode): 552. Note counts P10/med/P90: 3/7/20; histogram 1:16, 2:32, 3:34, 4:62, 5:65, 6:55, 7:32, 8:24, 9:27, 10:18, 11:17, 12:19, 13:17, 14:17, 15:15, 16:14, 17:12, 18:7, 19:10, 20:4, 21:8, 22:5, 23:8, 24:6, 25:2, 26:2, 27:3, 28:4, 29:2, 30:1, 31:3, 32:1, 34:1, 35:3, 36:1, 37:1, 41:1, 43:1, 44:1, 45:1.
- Two-note initium units: 32 (5.8 %), of which rising a fourth/fifth 4.
- Beyond 5 notes: 343 (62.1 %); beyond 12: 151 (27.4 %).

Reading: a mass inside 3–5 supports the fixed-array claim (C1 first horn, C8
document side); a substantial 6–12 tail supports the stabilization state; the
2-note share tests the encoded 2-note license. Population caveat: these are
office-genre initium units (the corpus has no mass propers). The unit spans
the leading morphemes to the first tenor contact (his 2b answer), so short
units here are genuinely short intonations, not first morphemes of longer
ones.

### C2 + C3 — documented initium figures against the corpus

Prefix = initium units beginning with the figure; exact = whole-unit equality.
SD → degree conversion is stated in the pipeline (SD−1; an SD 7 adjacent to
SD 1 is the subfinal −1). Population caveat as C1: office genres stand in for
the Propers these tables describe.

| mode | figure | source | doc weight | degrees | prefix | exact | mode units | prefix share |
|---:|---|---|---:|---|---:|---:|---:|---:|
| 1 | 1.P.A [1,5,5,6,5] | PC2 Proper Map | 0.50 | (0,4,4,5,4) | 1 | 1 | 190 | 0.5 % |
| 1 | 1.P.B [1,2,4,3,2] | PC2 Proper Map | 0.35 | (0,1,3,2,1) | 0 | 0 | 190 | 0.0 % |
| 1 | 1.P.C [4,5,4,3,2] | PC2 Proper Map | 0.15 | (3,4,3,2,1) | 0 | 0 | 190 | 0.0 % |
| 1 | introit initium [1,4,5,5] | MS1/MS2 Introit Map | — | (0,3,4,4) | 0 | 0 | 190 | 0.0 % |
| 1 | psalm-tone [4,5] | PTIR table | — | (3,4) | 0 | 0 | 190 | 0.0 % |
| 1 | psalm-tone F–G | PTIR other table | — | (2,3) | 7 | 0 | 190 | 3.7 % |
| 1 | office D–F–A | MS1 office set | — | (0,2,4) | 0 | 0 | 190 | 0.0 % |
| 2 | 2.P.A [1,3,2,1] | PC2 Proper Map | 0.45 | (0,2,1,0) | 1 | 0 | 47 | 2.1 % |
| 2 | 2.P.B [1,2,1,7,1] | PC2 Proper Map | 0.40 | (0,1,0,-1,0) | 0 | 0 | 47 | 0.0 % |
| 2 | 2.P.C [2,3,2,1] | PC2 Proper Map | 0.15 | (1,2,1,0) | 0 | 0 | 47 | 0.0 % |
| 2 | verse formula [7,1,2,3] | MS2/PC2 (verses) | — | (-1,0,1,2) | 1 | 1 | 47 | 2.1 % |
| 3 | 3.P.A [4,5,6,5] | PC2 Proper Map | 0.60 | (3,4,5,4) | 0 | 0 | 69 | 0.0 % |
| 3 | 3.P.B [3,4,5,3] | PC2 Proper Map | 0.40 | (2,3,4,2) | 0 | 0 | 69 | 0.0 % |
| 3 | introit initium [4,5,6] | MS1/MS2 Introit Map | — | (3,4,5) | 0 | 0 | 69 | 0.0 % |
| 4 | 4.P.A [1,3,4,3] | PC2 Proper Map | 0.55 | (0,2,3,2) | 0 | 0 | 48 | 0.0 % |
| 4 | 4.P.B [3,4,6,5] | PC2 Proper Map | 0.45 | (2,3,5,4) | 0 | 0 | 48 | 0.0 % |
| 4 | introit initium [3,4,5,6] | MS1/MS2 Introit Map | — | (2,3,4,5) | 0 | 0 | 48 | 0.0 % |
| 5 | 5.P.A [1,3,5,5] | PC2 Proper Map | 0.80 | (0,2,4,4) | 1 | 0 | 22 | 4.5 % |
| 5 | 5.P.B [5,4,6,5] | PC2 Proper Map | 0.20 | (4,3,5,4) | 0 | 0 | 22 | 0.0 % |
| 5 | introit initium [1,3,5] | MS1/MS2 Introit Map | — | (0,2,4) | 2 | 0 | 22 | 9.1 % |
| 6 | 6.P.A [1,3,4,3] | PC2 Proper Map | 0.70 | (0,2,3,2) | 0 | 0 | 10 | 0.0 % |
| 6 | 6.P.B [4,3,2,1] | PC2 Proper Map | 0.30 | (3,2,1,0) | 0 | 0 | 10 | 0.0 % |
| 6 | introit initium [3,4,5,4] | MS1/MS2 Introit Map | — | (2,3,4,3) | 0 | 0 | 10 | 0.0 % |
| 7 | 7.P.A [1,5,6,5] | PC2 Proper Map | 0.65 | (0,4,5,4) | 0 | 0 | 75 | 0.0 % |
| 7 | 7.P.B [5,8,7,5] | PC2 Proper Map | 0.35 | (4,7,6,4) | 0 | 0 | 75 | 0.0 % |
| 7 | introit initium [1,5,5,6] | MS1/MS2 Introit Map | — | (0,4,4,5) | 1 | 0 | 75 | 1.3 % |
| 8 | 8.P.A [1,4,3,2,1] | PC2 Proper Map | 0.50 | (0,3,2,1,0) | 0 | 0 | 91 | 0.0 % |
| 8 | 8.P.B [1,2,4,4] | PC2 Proper Map | 0.50 | (0,1,3,3) | 0 | 0 | 91 | 0.0 % |
| 8 | introit initium [1,4,4] | MS1/MS2 Introit Map | — | (0,3,3) | 0 | 0 | 91 | 0.0 % |

### C4 — mode III tenor (B vs C) and mode VII (D vs E)

Per melody, the most frequent above-final degree; pooled above-final note
counts beside it. Mode 3: B = degree 4, C = degree 5. Mode 7: D = degree 4,
E = degree 5. All modes shown for context.

| mode | melodies | per-melody dominant (deg:n) | pooled above-final notes (deg:n) |
|---:|---:|---|---|
| 1 | 208 | 1:24, 2:105, 3:28, 4:50, 6:1 | 1:1496, 2:2514, 3:2075, 4:1746, 5:316, 6:278, 7:77, 8:4 |
| 2 | 53 | 1:18, 2:27, 3:5, 4:3 | 1:433, 2:485, 3:276, 4:133, 5:10, 6:6, 7:2 |
| 3 | 73 | 1:9, 2:28, 3:27, 4:5, 5:4 | 1:523, 2:901, 3:817, 4:334, 5:465, 6:82, 7:16, 9:2 |
| 4 | 50 | 1:23, 2:20, 3:7 | 1:593, 2:531, 3:345, 4:55, 5:33, 6:1 |
| 5 | 27 | 1:7, 2:11, 3:2, 4:6, 5:1 | 1:198, 2:235, 3:130, 4:168, 5:82, 6:38, 7:29, 8:3 |
| 6 | 13 | 1:13 | 1:135, 2:66, 3:24, 4:14, 5:2 |
| 7 | 76 | 1:32, 2:8, 3:18, 4:18 | 1:702, 2:466, 3:686, 4:518, 5:184, 6:50, 7:34, 8:2 |
| 8 | 100 | 1:80, 2:3, 3:14, 4:3 | 1:1236, 2:426, 3:713, 4:219, 5:53, 6:14, 7:10 |

### C5 — flexa shape and depth

See the flexa table above. The return-vs-drop shares answer PTIR-return
against MS2/PC2-drop-only; the per-mode semitone depths answer the
mode-group claim (modes 1/4/6/7 a major second = 2 semitones, modes 2/3/5/8
a minor third = 3) and PTIR's mode-3 whole-step flex.

### C6 — the Mediatio landing (CLOSED by ruling: D294 eleventh amendment, 2026-10-18)

RULED, not measured: a Mediatio never lands on the final; the tenor is its
default landing (as every built-in Mediatio cell has it); other intermediate
degrees per mode are a knob; an interior word that closes on the final is an
INTERNAL TERMINATION — the close of a verse, stanza or Benedicamus statement —
a Termination unit interior to its melody, rendered above as its own
InternalTermination row. The two routes that showed measurement could not
decide it are kept for the record:

1. **Via the D232 segmentation (CIRCULAR — the cadence table's own targets,
   not a free landing distribution):** an interior cut exists only where a
   FINAL- or TENOR-cadence pattern matched, so every interior cadence landing
   is one of those two by construction. Of 873 interior cadence-matched morphemes: on the final 541 (62.0 %) — the InternalTermination row; on the tenor 332 (38.0 %) — the Mediatio rows; elsewhere 0.

2. **Via the interior division marks (the ISS-228 raw strings):** the pitch
   before each interior mark, read directly off the raw string for the
   known-mode melodies. 21 melodies, 21 interior landings (degree:count): -3:1, 0:19, 4:1.
   Sanity: 19/21 of those melodies' TERMINAL notes are degree 0.
   READ WITH CARE: inspection of these BD raw strings shows the interior
   mark standing between the complete statement and its repeat or variant,
   both ending on the final — so these landings are FULL internal closes,
   not medial cadences, which is exactly what the concentration on degree 0
   says. This route does not decide the mediatio landing either.

VERDICT: measurement could not decide C6 with this corpus (route 1's landings
are the cadence table's own targets; route 2's marks divide statements, not
verse halves); his ruling decided it. What the routes established stands:
interior FULL closes on the final are real practice here (every unambiguous
BD statement close lands the final), and under the ruling they are internal
terminations, not mediatio landings — the centos document's final-landing
mediant rows (mode 2; the mode-8 Tract mediant) read the same way. The Mediatio
rows' exit column is the tenor degree by construction of the cutter; the
InternalTermination row's is 0 by definition. A corpus with true phrase marks
inside verses would show whether OTHER intermediate degrees occur; none does
here (elsewhere = 0).

### C7 — Emphatic vs plain finalis-landing strength

NOT MEASURABLE in this corpus: Amens cannot be identified (no text) and the
Tract genre is absent, so neither closure kind has a population. The conflict
(prose "stronger" vs encoded −0.45 against −0.6) stays his to rule, or to
route to a future corpus that carries the genres.

### C9 — closing anchors populated now vs "stay None until stage 6c"

NOT A CORPUS QUESTION: this is a code-consistency conflict between the
property documentation and the registry. No measurement bears on it; his
ruling stands owed as filed.

### C10 — Cauda length (4–8 stochastic vs 5–15 tooltip)

Cauda units (final-syllable melismas ≥ 6 notes, non-Alleluia genres), known-mode global: 3 units, notes P10/med/P90 = 6/19/32; histogram 6:1, 19:1, 32:1.
TerminalMelismaAppendage (Alleluia, mode-0 annex): 508 units, 16/22/29.
Caveat: the observable starts at the melisma threshold, so the low tail below
it is invisible by construction; read the histogram, not the floor.

## DIMENSION 10 — mode dependence (stated statistics, never impression)

Each test: one mode's binned distribution against the other modes pooled,
likelihood-ratio G-test; bins merged until every expected count ≥ the floor;
Holm step-down within each kind × dimension family; effect size Cramér's V;
JSD = Jensen–Shannon divergence in bits. Maneria rows pool each
authentic+plagal pair. A verdict is PER-MODE only when Holm-significant AND
V ≥ the effect floor. d8 carries no test — its mode evidence is the per-mode
shape tables; d10 is this section itself.

### Verdicts

| kind | dimension | verdict | basis |
|---|---|---|---|
| Initium | d1 note count | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (7 mode + 4 maneria tests ran) |
| Initium | d2 entry window | **PER-MODE** | mode 1: Holm-p <.0001, V 0.34 (7 mode tests ran) |
| Initium | d3 exit window | **PER-MODE** | mode 8: Holm-p <.0001, V 0.33 (7 mode tests ran) |
| Initium | d4 contour | **PER-MODE** | mode 8: Holm-p 0.0001, V 0.22 (7 mode tests ran) |
| Initium | d4 apex position | **PER-MODE** | mode 8: Holm-p 0.0012, V 0.19 (6 mode tests ran) |
| Initium | d5 ambitus | **PER-MODE** | mode 3: Holm-p <.0001, V 0.31 (7 mode tests ran) |
| Initium | d5 register band | **PER-MODE** | mode 8: Holm-p <.0001, V 0.35 (7 mode tests ran) |
| Initium | d6/d7 interval classes | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (8 mode + 4 maneria tests ran) |
| Initium | d9 seam | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (7 mode + 4 maneria tests ran) |
| Tenor | d1 note count | **PER-MODE** | mode 1: Holm-p 0.0448, V 0.25 (1 mode tests ran) |
| Tenor | d2 entry window | **PER-MODE** | mode 1: Holm-p 0.0025, V 0.35 (1 mode tests ran) |
| Tenor | d3 exit window | **PER-MODE** | mode 1: Holm-p 0.0451, V 0.20 (1 mode tests ran) |
| Tenor | d4 contour | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (1 mode + 2 maneria tests ran) |
| Tenor | d4 apex position | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (1 mode + 1 maneria tests ran) |
| Tenor | d5 ambitus | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (1 mode + 2 maneria tests ran) |
| Tenor | d5 register band | **PER-MODE** | mode 1: Holm-p <.0001, V 0.58 (1 mode tests ran) |
| Tenor | d6/d7 interval classes | **PER-MODE** | mode 7: Holm-p <.0001, V 0.23 (6 mode tests ran) |
| Tenor | d9 seam | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (1 mode + 2 maneria tests ran) |
| Body | d1 note count | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (8 mode + 4 maneria tests ran) |
| Body | d2 entry window | **PER-MODE** | mode 8: Holm-p <.0001, V 0.30 (8 mode tests ran) |
| Body | d3 exit window | **PER-MODE** | mode 8: Holm-p <.0001, V 0.25 (8 mode tests ran) |
| Body | d4 contour | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (8 mode + 4 maneria tests ran) |
| Body | d4 apex position | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (8 mode + 4 maneria tests ran) |
| Body | d5 ambitus | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (8 mode + 4 maneria tests ran) |
| Body | d5 register band | **PER-MODE** | mode 8: Holm-p <.0001, V 0.24 (8 mode tests ran) |
| Body | d6/d7 interval classes | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (8 mode + 4 maneria tests ran) |
| Body | d9 seam | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (8 mode + 4 maneria tests ran) |
| Mediatio | d1 note count | **PER-MODE** | mode 3: Holm-p 0.0222, V 0.20 (7 mode tests ran) |
| Mediatio | d2 entry window | **PER-MODE** | mode 8: Holm-p 0.0283, V 0.20 (7 mode tests ran) |
| Mediatio | d3 exit window | **PER-MODE** | mode 1: Holm-p <.0001, V 0.34 (2 mode tests ran) |
| Mediatio | d4 contour | **PER-MANERIA** | modes 1+2 (protus): Holm-p 0.044, V 0.21 (4 maneria tests ran) |
| Mediatio | d4 apex position | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (3 mode + 3 maneria tests ran) |
| Mediatio | d5 ambitus | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (7 mode + 4 maneria tests ran) |
| Mediatio | d5 register band | **PER-MODE** | mode 2: Holm-p <.0001, V 0.38 (7 mode tests ran) |
| Mediatio | d6/d7 interval classes | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (7 mode + 4 maneria tests ran) |
| Mediatio | d9 seam | **PER-MODE** | mode 1: Holm-p <.0001, V 0.35 (7 mode tests ran) |
| InternalTermination | d1 note count | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (6 mode + 4 maneria tests ran) |
| InternalTermination | d2 entry window | **PER-MODE** | mode 1: Holm-p <.0001, V 0.31 (6 mode tests ran) |
| InternalTermination | d3 exit window | **THIN** | no cell reached n ≥ 20 |
| InternalTermination | d4 contour | **PER-MODE** | mode 1: Holm-p <.0001, V 0.27 (6 mode tests ran) |
| InternalTermination | d4 apex position | **PER-MODE** | mode 1: Holm-p <.0001, V 0.26 (5 mode tests ran) |
| InternalTermination | d5 ambitus | **PER-MODE** | mode 7: Holm-p 0.0033, V 0.18 (6 mode tests ran) |
| InternalTermination | d5 register band | **PER-MODE** | mode 7: Holm-p 0.0002, V 0.18 (6 mode tests ran) |
| InternalTermination | d6/d7 interval classes | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (7 mode + 4 maneria tests ran) |
| InternalTermination | d9 seam | **PER-MODE** | mode 1: Holm-p <.0001, V 0.38 (6 mode tests ran) |
| InternalMelisma | d1 note count | **PER-MODE** | mode 2: Holm-p 0.0003, V 0.29 (3 mode tests ran) |
| InternalMelisma | d2 entry window | **PER-MANERIA** | modes 1+2 (protus): Holm-p 0.005, V 0.30 (2 maneria tests ran) |
| InternalMelisma | d3 exit window | **PER-MANERIA** | modes 7+8 (tetrardus): Holm-p 0.0447, V 0.25 (2 maneria tests ran) |
| InternalMelisma | d4 contour | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (3 mode + 2 maneria tests ran) |
| InternalMelisma | d4 apex position | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (3 mode + 2 maneria tests ran) |
| InternalMelisma | d5 ambitus | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (3 mode + 2 maneria tests ran) |
| InternalMelisma | d5 register band | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (3 mode + 2 maneria tests ran) |
| InternalMelisma | d6/d7 interval classes | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (8 mode + 4 maneria tests ran) |
| InternalMelisma | d9 seam | **PER-MANERIA** | modes 1+2 (protus): Holm-p 0.0055, V 0.30 (2 maneria tests ran) |
| ChainedMelisma | d1 note count | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (0 mode + 1 maneria tests ran) |
| ChainedMelisma | d2 entry window | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (0 mode + 1 maneria tests ran) |
| ChainedMelisma | d3 exit window | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (0 mode + 1 maneria tests ran) |
| ChainedMelisma | d4 contour | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (0 mode + 1 maneria tests ran) |
| ChainedMelisma | d4 apex position | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (0 mode + 1 maneria tests ran) |
| ChainedMelisma | d5 ambitus | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (0 mode + 1 maneria tests ran) |
| ChainedMelisma | d5 register band | **PER-MANERIA** | modes 1+2 (protus): Holm-p 0.017, V 0.36 (1 maneria tests ran) |
| ChainedMelisma | d6/d7 interval classes | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (5 mode + 4 maneria tests ran) |
| ChainedMelisma | d9 seam | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (0 mode + 1 maneria tests ran) |
| Termination | d1 note count | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (7 mode + 4 maneria tests ran) |
| Termination | d2 entry window | **PER-MODE** | mode 8: Holm-p <.0001, V 0.25 (7 mode tests ran) |
| Termination | d3 exit window | **THIN** | no cell reached n ≥ 20 |
| Termination | d4 contour | **PER-MODE** | mode 1: Holm-p <.0001, V 0.25 (7 mode tests ran) |
| Termination | d4 apex position | **GLOBAL** | no Holm-significant difference at V ≥ 0.10 (6 mode + 4 maneria tests ran) |
| Termination | d5 ambitus | **PER-MODE** | mode 8: Holm-p 0.0025, V 0.18 (7 mode tests ran) |
| Termination | d5 register band | **PER-MODE** | mode 1: Holm-p 0.0024, V 0.15 (6 mode tests ran) |
| Termination | d6/d7 interval classes | **PER-MODE** | mode 8: Holm-p 0.0001, V 0.10 (8 mode tests ran) |
| Termination | d9 seam | **THIN** | no cell reached n ≥ 20 |
| Cauda | d1 note count | **THIN** | no cell reached n ≥ 20 |
| Cauda | d2 entry window | **THIN** | no cell reached n ≥ 20 |
| Cauda | d3 exit window | **THIN** | no cell reached n ≥ 20 |
| Cauda | d4 contour | **THIN** | no cell reached n ≥ 20 |
| Cauda | d4 apex position | **THIN** | no cell reached n ≥ 20 |
| Cauda | d5 ambitus | **THIN** | no cell reached n ≥ 20 |
| Cauda | d5 register band | **THIN** | no cell reached n ≥ 20 |
| Cauda | d6/d7 interval classes | **THIN** | no cell reached n ≥ 20 |
| Cauda | d9 seam | **THIN** | no cell reached n ≥ 20 |
| TerminalMelismaAppendage | d1 note count | **THIN** | no observations |
| TerminalMelismaAppendage | d2 entry window | **THIN** | no observations |
| TerminalMelismaAppendage | d3 exit window | **THIN** | no observations |
| TerminalMelismaAppendage | d4 contour | **THIN** | no observations |
| TerminalMelismaAppendage | d4 apex position | **THIN** | no observations |
| TerminalMelismaAppendage | d5 ambitus | **THIN** | no observations |
| TerminalMelismaAppendage | d5 register band | **THIN** | no observations |
| TerminalMelismaAppendage | d6/d7 interval classes | **THIN** | no observations |
| TerminalMelismaAppendage | d9 seam | **THIN** | no observations |

### Mode tests (only cells that reached the test floor)

| kind | dimension | group | n | rest n | G | dof | p | Holm p | sig | V | JSD | bins |
|---|---|---|---:|---:|---:|---:|---:|---:|---|---:|---:|---:|
| Initium | d1 note count | mode 1 | 190 | 362 | 4.7 | 7 | 0.6909 | 1 | no | 0.09 | 0.007 | 8 |
| Initium | d1 note count | mode 2 | 47 | 505 | 12.0 | 5 | 0.0348 | 0.2088 | no | 0.15 | 0.053 | 6 |
| Initium | d1 note count | mode 3 | 69 | 483 | 7.0 | 5 | 0.2222 | 0.8888 | no | 0.11 | 0.020 | 6 |
| Initium | d1 note count | mode 4 | 48 | 504 | 15.8 | 5 | 0.0073 | 0.0514 | no | 0.17 | 0.071 | 6 |
| Initium | d1 note count | mode 5 | 22 | 530 | 1.2 | 2 | 0.5562 | 1 | no | 0.05 | 0.010 | 3 |
| Initium | d1 note count | mode 7 | 75 | 477 | 5.8 | 5 | 0.3307 | 0.992 | no | 0.10 | 0.016 | 6 |
| Initium | d1 note count | mode 8 | 91 | 461 | 11.7 | 6 | 0.0685 | 0.3425 | no | 0.15 | 0.028 | 7 |
| Initium | d2 entry window | mode 1 | 190 | 362 | 64.6 | 6 | <.0001 | <.0001 | YES | 0.34 | 0.097 | 7 |
| Initium | d2 entry window | mode 2 | 47 | 505 | 0.2 | 2 | 0.8925 | 1 | no | 0.02 | 0.001 | 3 |
| Initium | d2 entry window | mode 3 | 69 | 483 | 5.6 | 3 | 0.1332 | 0.3996 | no | 0.10 | 0.016 | 4 |
| Initium | d2 entry window | mode 4 | 48 | 504 | 18.7 | 2 | <.0001 | 0.0005 | YES | 0.18 | 0.079 | 3 |
| Initium | d2 entry window | mode 5 | 22 | 530 | 0.4 | 1 | 0.5077 | 1 | no | 0.03 | 0.004 | 2 |
| Initium | d2 entry window | mode 7 | 75 | 477 | 21.6 | 3 | <.0001 | 0.0005 | YES | 0.20 | 0.064 | 4 |
| Initium | d2 entry window | mode 8 | 91 | 461 | 24.1 | 5 | 0.0002 | 0.0008 | YES | 0.21 | 0.068 | 6 |
| Initium | d3 exit window | mode 1 | 190 | 362 | 34.3 | 5 | <.0001 | <.0001 | YES | 0.25 | 0.051 | 6 |
| Initium | d3 exit window | mode 2 | 47 | 505 | 26.1 | 3 | <.0001 | <.0001 | YES | 0.22 | 0.117 | 4 |
| Initium | d3 exit window | mode 3 | 69 | 483 | 20.8 | 4 | 0.0003 | 0.0014 | YES | 0.19 | 0.066 | 5 |
| Initium | d3 exit window | mode 4 | 48 | 504 | 13.4 | 3 | 0.0038 | 0.0113 | YES | 0.16 | 0.053 | 4 |
| Initium | d3 exit window | mode 5 | 22 | 530 | 3.0 | 2 | 0.2215 | 0.2215 | no | 0.07 | 0.027 | 3 |
| Initium | d3 exit window | mode 7 | 75 | 477 | 11.3 | 4 | 0.0233 | 0.0466 | YES | 0.14 | 0.033 | 5 |
| Initium | d3 exit window | mode 8 | 91 | 461 | 61.1 | 4 | <.0001 | <.0001 | YES | 0.33 | 0.145 | 5 |
| Initium | d4 contour | mode 1 | 190 | 362 | 23.5 | 4 | 0.0001 | 0.0006 | YES | 0.21 | 0.035 | 5 |
| Initium | d4 contour | mode 2 | 47 | 505 | 1.0 | 2 | 0.6118 | 1 | no | 0.04 | 0.004 | 3 |
| Initium | d4 contour | mode 3 | 69 | 483 | 5.0 | 3 | 0.173 | 0.6918 | no | 0.10 | 0.016 | 4 |
| Initium | d4 contour | mode 4 | 48 | 504 | 2.2 | 2 | 0.3292 | 0.9875 | no | 0.06 | 0.010 | 3 |
| Initium | d4 contour | mode 5 | 22 | 530 | 0.1 | 1 | 0.7666 | 1 | no | 0.01 | 0.001 | 2 |
| Initium | d4 contour | mode 7 | 75 | 477 | 6.0 | 3 | 0.1093 | 0.5464 | no | 0.10 | 0.017 | 4 |
| Initium | d4 contour | mode 8 | 91 | 461 | 27.3 | 4 | <.0001 | 0.0001 | YES | 0.22 | 0.065 | 5 |
| Initium | d4 apex position | mode 1 | 152 | 322 | 1.0 | 2 | 0.6036 | 1 | no | 0.05 | 0.002 | 3 |
| Initium | d4 apex position | mode 2 | 38 | 436 | 2.6 | 2 | 0.2731 | 0.8193 | no | 0.07 | 0.013 | 3 |
| Initium | d4 apex position | mode 3 | 62 | 412 | 0.4 | 2 | 0.8189 | 1 | no | 0.03 | 0.001 | 3 |
| Initium | d4 apex position | mode 4 | 44 | 430 | 5.0 | 2 | 0.0811 | 0.3245 | no | 0.10 | 0.023 | 3 |
| Initium | d4 apex position | mode 7 | 67 | 407 | 7.1 | 2 | 0.0283 | 0.1413 | no | 0.12 | 0.024 | 3 |
| Initium | d4 apex position | mode 8 | 84 | 390 | 17.1 | 2 | 0.0002 | 0.0012 | YES | 0.19 | 0.044 | 3 |
| Initium | d5 ambitus | mode 1 | 190 | 362 | 42.5 | 5 | <.0001 | <.0001 | YES | 0.28 | 0.061 | 6 |
| Initium | d5 ambitus | mode 2 | 47 | 505 | 28.4 | 4 | <.0001 | <.0001 | YES | 0.23 | 0.123 | 5 |
| Initium | d5 ambitus | mode 3 | 69 | 483 | 54.1 | 5 | <.0001 | <.0001 | YES | 0.31 | 0.149 | 6 |
| Initium | d5 ambitus | mode 4 | 48 | 504 | 15.0 | 4 | 0.0047 | 0.0141 | YES | 0.16 | 0.061 | 5 |
| Initium | d5 ambitus | mode 5 | 22 | 530 | 0.1 | 1 | 0.7539 | 0.7539 | no | 0.01 | 0.001 | 2 |
| Initium | d5 ambitus | mode 7 | 75 | 477 | 6.8 | 5 | 0.2351 | 0.4702 | no | 0.11 | 0.019 | 6 |
| Initium | d5 ambitus | mode 8 | 91 | 461 | 30.3 | 5 | <.0001 | <.0001 | YES | 0.23 | 0.071 | 6 |
| Initium | d5 register band | mode 1 | 190 | 362 | 46.1 | 2 | <.0001 | <.0001 | YES | 0.29 | 0.065 | 3 |
| Initium | d5 register band | mode 2 | 47 | 505 | 17.7 | 2 | 0.0001 | 0.0006 | YES | 0.18 | 0.079 | 3 |
| Initium | d5 register band | mode 3 | 69 | 483 | 18.0 | 2 | 0.0001 | 0.0006 | YES | 0.18 | 0.055 | 3 |
| Initium | d5 register band | mode 4 | 48 | 504 | 13.5 | 2 | 0.0012 | 0.0035 | YES | 0.16 | 0.070 | 3 |
| Initium | d5 register band | mode 5 | 22 | 530 | 2.0 | 1 | 0.1565 | 0.3117 | no | 0.06 | 0.017 | 2 |
| Initium | d5 register band | mode 7 | 75 | 477 | 3.7 | 2 | 0.1558 | 0.3117 | no | 0.08 | 0.010 | 3 |
| Initium | d5 register band | mode 8 | 91 | 461 | 67.7 | 2 | <.0001 | <.0001 | YES | 0.35 | 0.176 | 3 |
| Initium | d6/d7 interval classes | mode 1 | 1522 | 3272 | 23.2 | 4 | 0.0001 | 0.0007 | YES | 0.07 | 0.004 | 5 |
| Initium | d6/d7 interval classes | mode 2 | 302 | 4492 | 5.7 | 3 | 0.1295 | 0.2862 | no | 0.03 | 0.004 | 4 |
| Initium | d6/d7 interval classes | mode 3 | 616 | 4178 | 17.2 | 4 | 0.0018 | 0.009 | YES | 0.06 | 0.006 | 5 |
| Initium | d6/d7 interval classes | mode 4 | 593 | 4201 | 34.0 | 4 | <.0001 | <.0001 | YES | 0.08 | 0.014 | 5 |
| Initium | d6/d7 interval classes | mode 5 | 166 | 4628 | 6.4 | 3 | 0.0954 | 0.2862 | no | 0.04 | 0.007 | 4 |
| Initium | d6/d7 interval classes | mode 6 | 82 | 4712 | 4.5 | 2 | 0.106 | 0.2862 | no | 0.03 | 0.010 | 3 |
| Initium | d6/d7 interval classes | mode 7 | 758 | 4036 | 12.8 | 4 | 0.0121 | 0.0482 | YES | 0.05 | 0.004 | 5 |
| Initium | d6/d7 interval classes | mode 8 | 755 | 4039 | 24.5 | 4 | <.0001 | 0.0004 | YES | 0.07 | 0.007 | 5 |
| Initium | d9 seam | mode 1 | 190 | 362 | 2.1 | 4 | 0.7197 | 1 | no | 0.06 | 0.003 | 5 |
| Initium | d9 seam | mode 2 | 47 | 505 | 2.3 | 3 | 0.5147 | 1 | no | 0.06 | 0.010 | 4 |
| Initium | d9 seam | mode 3 | 69 | 483 | 1.4 | 4 | 0.8484 | 1 | no | 0.05 | 0.004 | 5 |
| Initium | d9 seam | mode 4 | 48 | 504 | 2.3 | 3 | 0.5055 | 1 | no | 0.07 | 0.010 | 4 |
| Initium | d9 seam | mode 5 | 22 | 530 | 0.5 | 2 | 0.7683 | 1 | no | 0.03 | 0.005 | 3 |
| Initium | d9 seam | mode 7 | 75 | 477 | 8.3 | 4 | 0.0816 | 0.5712 | no | 0.12 | 0.023 | 5 |
| Initium | d9 seam | mode 8 | 91 | 461 | 5.3 | 4 | 0.2618 | 1 | no | 0.10 | 0.012 | 5 |
| Tenor | d1 note count | mode 1 | 38 | 60 | 6.2 | 2 | 0.0448 | 0.0448 | YES | 0.25 | 0.049 | 3 |
| Tenor | d2 entry window | mode 1 | 38 | 60 | 12.0 | 2 | 0.0025 | 0.0025 | YES | 0.35 | 0.096 | 3 |
| Tenor | d3 exit window | mode 1 | 38 | 60 | 4.0 | 1 | 0.0451 | 0.0451 | YES | 0.20 | 0.032 | 2 |
| Tenor | d4 contour | mode 1 | 38 | 60 | 2.2 | 2 | 0.3413 | 0.3413 | no | 0.15 | 0.017 | 3 |
| Tenor | d4 apex position | mode 1 | 22 | 31 | 2.4 | 1 | 0.1176 | 0.1176 | no | 0.21 | 0.035 | 2 |
| Tenor | d5 ambitus | mode 1 | 38 | 60 | 1.0 | 2 | 0.5971 | 0.5971 | no | 0.10 | 0.008 | 3 |
| Tenor | d5 register band | mode 1 | 38 | 60 | 32.8 | 1 | <.0001 | <.0001 | YES | 0.58 | 0.273 | 2 |
| Tenor | d6/d7 interval classes | mode 1 | 188 | 270 | 3.8 | 2 | 0.1461 | 0.599 | no | 0.09 | 0.006 | 3 |
| Tenor | d6/d7 interval classes | mode 2 | 34 | 424 | 0.7 | 2 | 0.7173 | 1 | no | 0.04 | 0.004 | 3 |
| Tenor | d6/d7 interval classes | mode 3 | 38 | 420 | 0.2 | 2 | 0.9261 | 1 | no | 0.02 | 0.001 | 3 |
| Tenor | d6/d7 interval classes | mode 4 | 40 | 418 | 4.2 | 2 | 0.1198 | 0.599 | no | 0.10 | 0.020 | 3 |
| Tenor | d6/d7 interval classes | mode 7 | 64 | 394 | 25.0 | 2 | <.0001 | <.0001 | YES | 0.23 | 0.103 | 3 |
| Tenor | d6/d7 interval classes | mode 8 | 84 | 374 | 0.3 | 2 | 0.8557 | 1 | no | 0.03 | 0.001 | 3 |
| Tenor | d9 seam | mode 1 | 38 | 60 | 6.1 | 3 | 0.1078 | 0.1078 | no | 0.25 | 0.047 | 4 |
| Body | d1 note count | mode 1 | 2162 | 3384 | 3.4 | 6 | 0.7611 | 1 | no | 0.02 | 0.000 | 7 |
| Body | d1 note count | mode 2 | 362 | 5184 | 27.1 | 6 | 0.0001 | 0.0011 | YES | 0.07 | 0.015 | 7 |
| Body | d1 note count | mode 3 | 773 | 4773 | 16.1 | 6 | 0.0135 | 0.0942 | no | 0.05 | 0.004 | 7 |
| Body | d1 note count | mode 4 | 462 | 5084 | 6.9 | 6 | 0.3302 | 1 | no | 0.04 | 0.003 | 7 |
| Body | d1 note count | mode 5 | 158 | 5388 | 4.4 | 5 | 0.4989 | 1 | no | 0.03 | 0.005 | 6 |
| Body | d1 note count | mode 6 | 79 | 5467 | 4.9 | 5 | 0.4301 | 1 | no | 0.03 | 0.011 | 6 |
| Body | d1 note count | mode 7 | 650 | 4896 | 6.2 | 6 | 0.4017 | 1 | no | 0.03 | 0.002 | 7 |
| Body | d1 note count | mode 8 | 900 | 4646 | 15.9 | 6 | 0.0144 | 0.0942 | no | 0.05 | 0.004 | 7 |
| Body | d2 entry window | mode 1 | 2162 | 3384 | 297.1 | 6 | <.0001 | <.0001 | YES | 0.23 | 0.042 | 7 |
| Body | d2 entry window | mode 2 | 362 | 5184 | 66.1 | 5 | <.0001 | <.0001 | YES | 0.11 | 0.035 | 6 |
| Body | d2 entry window | mode 3 | 773 | 4773 | 168.9 | 6 | <.0001 | <.0001 | YES | 0.17 | 0.049 | 7 |
| Body | d2 entry window | mode 4 | 462 | 5084 | 116.3 | 6 | <.0001 | <.0001 | YES | 0.14 | 0.051 | 7 |
| Body | d2 entry window | mode 5 | 158 | 5388 | 30.0 | 4 | <.0001 | <.0001 | YES | 0.07 | 0.039 | 5 |
| Body | d2 entry window | mode 6 | 79 | 5467 | 45.2 | 4 | <.0001 | <.0001 | YES | 0.09 | 0.109 | 5 |
| Body | d2 entry window | mode 7 | 650 | 4896 | 116.4 | 6 | <.0001 | <.0001 | YES | 0.14 | 0.038 | 7 |
| Body | d2 entry window | mode 8 | 900 | 4646 | 493.0 | 6 | <.0001 | <.0001 | YES | 0.30 | 0.118 | 7 |
| Body | d3 exit window | mode 1 | 2162 | 3384 | 206.4 | 6 | <.0001 | <.0001 | YES | 0.19 | 0.030 | 7 |
| Body | d3 exit window | mode 2 | 362 | 5184 | 69.8 | 6 | <.0001 | <.0001 | YES | 0.11 | 0.038 | 7 |
| Body | d3 exit window | mode 3 | 773 | 4773 | 174.1 | 6 | <.0001 | <.0001 | YES | 0.18 | 0.049 | 7 |
| Body | d3 exit window | mode 4 | 462 | 5084 | 158.6 | 6 | <.0001 | <.0001 | YES | 0.17 | 0.067 | 7 |
| Body | d3 exit window | mode 5 | 158 | 5388 | 23.9 | 5 | 0.0002 | 0.0002 | YES | 0.07 | 0.031 | 6 |
| Body | d3 exit window | mode 6 | 79 | 5467 | 51.0 | 4 | <.0001 | <.0001 | YES | 0.10 | 0.130 | 5 |
| Body | d3 exit window | mode 7 | 650 | 4896 | 56.0 | 6 | <.0001 | <.0001 | YES | 0.10 | 0.018 | 7 |
| Body | d3 exit window | mode 8 | 900 | 4646 | 335.4 | 6 | <.0001 | <.0001 | YES | 0.25 | 0.076 | 7 |
| Body | d4 contour | mode 1 | 2162 | 3384 | 9.6 | 5 | 0.0875 | 0.606 | no | 0.04 | 0.001 | 6 |
| Body | d4 contour | mode 2 | 362 | 5184 | 8.6 | 4 | 0.0716 | 0.5726 | no | 0.04 | 0.004 | 5 |
| Body | d4 contour | mode 3 | 773 | 4773 | 8.0 | 5 | 0.1577 | 0.7884 | no | 0.04 | 0.002 | 6 |
| Body | d4 contour | mode 4 | 462 | 5084 | 5.8 | 4 | 0.2184 | 0.8736 | no | 0.03 | 0.002 | 5 |
| Body | d4 contour | mode 5 | 158 | 5388 | 5.0 | 4 | 0.2895 | 0.8736 | no | 0.03 | 0.006 | 5 |
| Body | d4 contour | mode 6 | 79 | 5467 | 3.3 | 3 | 0.347 | 0.8736 | no | 0.02 | 0.008 | 4 |
| Body | d4 contour | mode 7 | 650 | 4896 | 8.1 | 4 | 0.0866 | 0.606 | no | 0.04 | 0.003 | 5 |
| Body | d4 contour | mode 8 | 900 | 4646 | 4.6 | 5 | 0.4622 | 0.8736 | no | 0.03 | 0.001 | 6 |
| Body | d4 apex position | mode 1 | 1082 | 1677 | 3.2 | 2 | 0.1979 | 1 | no | 0.03 | 0.001 | 3 |
| Body | d4 apex position | mode 2 | 188 | 2571 | 0.4 | 2 | 0.8149 | 1 | no | 0.01 | 0.000 | 3 |
| Body | d4 apex position | mode 3 | 404 | 2355 | 0.1 | 2 | 0.9744 | 1 | no | 0.00 | 0.000 | 3 |
| Body | d4 apex position | mode 4 | 230 | 2529 | 1.9 | 2 | 0.3902 | 1 | no | 0.03 | 0.002 | 3 |
| Body | d4 apex position | mode 5 | 83 | 2676 | 2.2 | 2 | 0.3374 | 1 | no | 0.03 | 0.005 | 3 |
| Body | d4 apex position | mode 6 | 34 | 2725 | 0.5 | 2 | 0.7938 | 1 | no | 0.01 | 0.003 | 3 |
| Body | d4 apex position | mode 7 | 327 | 2432 | 2.9 | 2 | 0.233 | 1 | no | 0.03 | 0.002 | 3 |
| Body | d4 apex position | mode 8 | 411 | 2348 | 1.0 | 2 | 0.6131 | 1 | no | 0.02 | 0.001 | 3 |
| Body | d5 ambitus | mode 1 | 2162 | 3384 | 6.5 | 5 | 0.2622 | 1 | no | 0.03 | 0.001 | 6 |
| Body | d5 ambitus | mode 2 | 362 | 5184 | 4.7 | 4 | 0.3146 | 1 | no | 0.03 | 0.003 | 5 |
| Body | d5 ambitus | mode 3 | 773 | 4773 | 9.5 | 4 | 0.0501 | 0.4007 | no | 0.04 | 0.003 | 5 |
| Body | d5 ambitus | mode 4 | 462 | 5084 | 5.9 | 4 | 0.2045 | 1 | no | 0.03 | 0.003 | 5 |
| Body | d5 ambitus | mode 5 | 158 | 5388 | 4.1 | 3 | 0.2502 | 1 | no | 0.03 | 0.005 | 4 |
| Body | d5 ambitus | mode 6 | 79 | 5467 | 3.6 | 3 | 0.305 | 1 | no | 0.03 | 0.009 | 4 |
| Body | d5 ambitus | mode 7 | 650 | 4896 | 4.2 | 4 | 0.3746 | 1 | no | 0.03 | 0.001 | 5 |
| Body | d5 ambitus | mode 8 | 900 | 4646 | 8.7 | 4 | 0.0679 | 0.475 | no | 0.04 | 0.002 | 5 |
| Body | d5 register band | mode 1 | 2162 | 3384 | 132.3 | 2 | <.0001 | <.0001 | YES | 0.15 | 0.018 | 3 |
| Body | d5 register band | mode 2 | 362 | 5184 | 79.1 | 2 | <.0001 | <.0001 | YES | 0.12 | 0.044 | 3 |
| Body | d5 register band | mode 3 | 773 | 4773 | 164.0 | 2 | <.0001 | <.0001 | YES | 0.17 | 0.044 | 3 |
| Body | d5 register band | mode 4 | 462 | 5084 | 101.1 | 2 | <.0001 | <.0001 | YES | 0.14 | 0.048 | 3 |
| Body | d5 register band | mode 5 | 158 | 5388 | 28.6 | 2 | <.0001 | <.0001 | YES | 0.07 | 0.034 | 3 |
| Body | d5 register band | mode 6 | 79 | 5467 | 53.3 | 2 | <.0001 | <.0001 | YES | 0.10 | 0.147 | 3 |
| Body | d5 register band | mode 7 | 650 | 4896 | 17.2 | 2 | 0.0002 | 0.0002 | YES | 0.06 | 0.005 | 3 |
| Body | d5 register band | mode 8 | 900 | 4646 | 321.6 | 2 | <.0001 | <.0001 | YES | 0.24 | 0.080 | 3 |
| Body | d6/d7 interval classes | mode 1 | 5129 | 7966 | 2.0 | 4 | 0.7309 | 0.7309 | no | 0.01 | 0.000 | 5 |
| Body | d6/d7 interval classes | mode 2 | 885 | 12210 | 5.2 | 4 | 0.2677 | 0.5531 | no | 0.02 | 0.001 | 5 |
| Body | d6/d7 interval classes | mode 3 | 1890 | 11205 | 9.5 | 4 | 0.0488 | 0.2526 | no | 0.03 | 0.001 | 5 |
| Body | d6/d7 interval classes | mode 4 | 1098 | 11997 | 9.9 | 4 | 0.0421 | 0.2526 | no | 0.03 | 0.002 | 5 |
| Body | d6/d7 interval classes | mode 5 | 364 | 12731 | 5.0 | 3 | 0.1682 | 0.5531 | no | 0.02 | 0.003 | 4 |
| Body | d6/d7 interval classes | mode 6 | 174 | 12921 | 8.1 | 2 | 0.0171 | 0.1197 | no | 0.02 | 0.008 | 3 |
| Body | d6/d7 interval classes | mode 7 | 1476 | 11619 | 7.0 | 4 | 0.1383 | 0.5531 | no | 0.02 | 0.001 | 5 |
| Body | d6/d7 interval classes | mode 8 | 2079 | 11016 | 18.0 | 4 | 0.0013 | 0.01 | YES | 0.04 | 0.002 | 5 |
| Body | d9 seam | mode 1 | 2162 | 3384 | 4.4 | 4 | 0.3556 | 1 | no | 0.03 | 0.001 | 5 |
| Body | d9 seam | mode 2 | 362 | 5184 | 2.0 | 4 | 0.7445 | 1 | no | 0.02 | 0.001 | 5 |
| Body | d9 seam | mode 3 | 773 | 4773 | 1.4 | 4 | 0.8371 | 1 | no | 0.02 | 0.000 | 5 |
| Body | d9 seam | mode 4 | 462 | 5084 | 8.8 | 4 | 0.0653 | 0.3917 | no | 0.04 | 0.004 | 5 |
| Body | d9 seam | mode 5 | 158 | 5388 | 17.9 | 4 | 0.0013 | 0.009 | YES | 0.06 | 0.021 | 5 |
| Body | d9 seam | mode 6 | 79 | 5467 | 5.1 | 4 | 0.2729 | 1 | no | 0.03 | 0.012 | 5 |
| Body | d9 seam | mode 7 | 650 | 4896 | 3.5 | 4 | 0.4777 | 1 | no | 0.03 | 0.001 | 5 |
| Body | d9 seam | mode 8 | 900 | 4646 | 32.7 | 4 | <.0001 | <.0001 | YES | 0.08 | 0.008 | 5 |
| Mediatio | d1 note count | mode 1 | 138 | 194 | 14.1 | 5 | 0.0153 | 0.0917 | no | 0.21 | 0.032 | 6 |
| Mediatio | d1 note count | mode 2 | 29 | 303 | 3.9 | 3 | 0.2748 | 1 | no | 0.11 | 0.027 | 4 |
| Mediatio | d1 note count | mode 3 | 24 | 308 | 13.8 | 3 | 0.0032 | 0.0222 | YES | 0.20 | 0.104 | 4 |
| Mediatio | d1 note count | mode 4 | 22 | 310 | 0.0 | 1 | 0.9045 | 1 | no | 0.01 | 0.000 | 2 |
| Mediatio | d1 note count | mode 5 | 20 | 312 | 0.0 | 1 | 0.876 | 1 | no | 0.01 | 0.000 | 2 |
| Mediatio | d1 note count | mode 7 | 59 | 273 | 2.9 | 4 | 0.5816 | 1 | no | 0.09 | 0.011 | 5 |
| Mediatio | d1 note count | mode 8 | 36 | 296 | 3.2 | 4 | 0.5264 | 1 | no | 0.10 | 0.018 | 5 |
| Mediatio | d2 entry window | mode 1 | 138 | 194 | 15.4 | 5 | 0.0088 | 0.0525 | no | 0.22 | 0.035 | 6 |
| Mediatio | d2 entry window | mode 2 | 29 | 303 | 9.3 | 3 | 0.0253 | 0.1267 | no | 0.17 | 0.060 | 4 |
| Mediatio | d2 entry window | mode 3 | 24 | 308 | 6.1 | 2 | 0.0467 | 0.1868 | no | 0.14 | 0.048 | 3 |
| Mediatio | d2 entry window | mode 4 | 22 | 310 | 1.3 | 1 | 0.2521 | 0.5041 | no | 0.06 | 0.011 | 2 |
| Mediatio | d2 entry window | mode 5 | 20 | 312 | 1.1 | 1 | 0.3046 | 0.5041 | no | 0.06 | 0.010 | 2 |
| Mediatio | d2 entry window | mode 7 | 59 | 273 | 8.9 | 5 | 0.1115 | 0.3345 | no | 0.16 | 0.034 | 6 |
| Mediatio | d2 entry window | mode 8 | 36 | 296 | 13.3 | 3 | 0.004 | 0.0283 | YES | 0.20 | 0.086 | 4 |
| Mediatio | d3 exit window | mode 1 | 138 | 194 | 38.0 | 1 | <.0001 | <.0001 | YES | 0.34 | 0.091 | 2 |
| Mediatio | d3 exit window | mode 7 | 59 | 273 | 13.7 | 1 | 0.0002 | 0.0002 | YES | 0.20 | 0.063 | 2 |
| Mediatio | d4 contour | mode 1 | 138 | 194 | 13.4 | 4 | 0.0094 | 0.066 | no | 0.20 | 0.030 | 5 |
| Mediatio | d4 contour | mode 2 | 29 | 303 | 2.2 | 2 | 0.3343 | 1 | no | 0.08 | 0.015 | 3 |
| Mediatio | d4 contour | mode 3 | 24 | 308 | 8.8 | 2 | 0.0122 | 0.0729 | no | 0.16 | 0.074 | 3 |
| Mediatio | d4 contour | mode 4 | 22 | 310 | 2.5 | 2 | 0.2807 | 1 | no | 0.09 | 0.024 | 3 |
| Mediatio | d4 contour | mode 5 | 20 | 312 | 0.7 | 2 | 0.7036 | 1 | no | 0.05 | 0.007 | 3 |
| Mediatio | d4 contour | mode 7 | 59 | 273 | 0.8 | 3 | 0.8595 | 1 | no | 0.05 | 0.003 | 4 |
| Mediatio | d4 contour | mode 8 | 36 | 296 | 0.6 | 2 | 0.7458 | 1 | no | 0.04 | 0.003 | 3 |
| Mediatio | d4 apex position | mode 1 | 97 | 113 | 0.3 | 2 | 0.8578 | 1 | no | 0.04 | 0.001 | 3 |
| Mediatio | d4 apex position | mode 7 | 36 | 174 | 0.4 | 2 | 0.8061 | 1 | no | 0.05 | 0.003 | 3 |
| Mediatio | d4 apex position | mode 8 | 22 | 188 | 0.2 | 1 | 0.6757 | 1 | no | 0.03 | 0.002 | 2 |
| Mediatio | d5 ambitus | mode 1 | 138 | 194 | 8.2 | 4 | 0.0857 | 0.514 | no | 0.16 | 0.018 | 5 |
| Mediatio | d5 ambitus | mode 2 | 29 | 303 | 3.2 | 2 | 0.1989 | 0.9947 | no | 0.10 | 0.023 | 3 |
| Mediatio | d5 ambitus | mode 3 | 24 | 308 | 8.2 | 2 | 0.0162 | 0.1133 | no | 0.16 | 0.068 | 3 |
| Mediatio | d5 ambitus | mode 4 | 22 | 310 | 0.3 | 2 | 0.8603 | 1 | no | 0.03 | 0.003 | 3 |
| Mediatio | d5 ambitus | mode 5 | 20 | 312 | 0.2 | 2 | 0.925 | 1 | no | 0.02 | 0.001 | 3 |
| Mediatio | d5 ambitus | mode 7 | 59 | 273 | 2.4 | 3 | 0.4943 | 1 | no | 0.08 | 0.009 | 4 |
| Mediatio | d5 ambitus | mode 8 | 36 | 296 | 0.2 | 2 | 0.902 | 1 | no | 0.02 | 0.001 | 3 |
| Mediatio | d5 register band | mode 1 | 138 | 194 | 21.0 | 1 | <.0001 | <.0001 | YES | 0.25 | 0.047 | 2 |
| Mediatio | d5 register band | mode 2 | 29 | 303 | 47.8 | 1 | <.0001 | <.0001 | YES | 0.38 | 0.358 | 2 |
| Mediatio | d5 register band | mode 3 | 24 | 308 | 25.6 | 1 | <.0001 | <.0001 | YES | 0.28 | 0.257 | 2 |
| Mediatio | d5 register band | mode 4 | 22 | 310 | 33.7 | 1 | <.0001 | <.0001 | YES | 0.32 | 0.324 | 2 |
| Mediatio | d5 register band | mode 5 | 20 | 312 | 3.8 | 1 | 0.0516 | 0.1032 | no | 0.11 | 0.038 | 2 |
| Mediatio | d5 register band | mode 7 | 59 | 273 | 2.6 | 1 | 0.1047 | 0.1047 | no | 0.09 | 0.010 | 2 |
| Mediatio | d5 register band | mode 8 | 36 | 296 | 7.5 | 1 | 0.0062 | 0.0185 | YES | 0.15 | 0.042 | 2 |
| Mediatio | d6/d7 interval classes | mode 1 | 425 | 537 | 6.8 | 3 | 0.0793 | 0.5548 | no | 0.08 | 0.005 | 4 |
| Mediatio | d6/d7 interval classes | mode 2 | 69 | 893 | 3.2 | 2 | 0.202 | 1 | no | 0.06 | 0.010 | 3 |
| Mediatio | d6/d7 interval classes | mode 3 | 48 | 914 | 0.6 | 1 | 0.4436 | 1 | no | 0.02 | 0.002 | 2 |
| Mediatio | d6/d7 interval classes | mode 4 | 60 | 902 | 0.7 | 1 | 0.3888 | 1 | no | 0.03 | 0.002 | 2 |
| Mediatio | d6/d7 interval classes | mode 5 | 64 | 898 | 2.7 | 2 | 0.2588 | 1 | no | 0.05 | 0.009 | 3 |
| Mediatio | d6/d7 interval classes | mode 7 | 167 | 795 | 0.9 | 2 | 0.6518 | 1 | no | 0.03 | 0.001 | 3 |
| Mediatio | d6/d7 interval classes | mode 8 | 114 | 848 | 2.0 | 2 | 0.3629 | 1 | no | 0.05 | 0.004 | 3 |
| Mediatio | d9 seam | mode 1 | 138 | 194 | 41.8 | 4 | <.0001 | <.0001 | YES | 0.35 | 0.096 | 5 |
| Mediatio | d9 seam | mode 2 | 29 | 303 | 15.8 | 3 | 0.0012 | 0.0075 | YES | 0.22 | 0.102 | 4 |
| Mediatio | d9 seam | mode 3 | 24 | 308 | 9.2 | 3 | 0.0265 | 0.106 | no | 0.17 | 0.077 | 4 |
| Mediatio | d9 seam | mode 4 | 22 | 310 | 12.9 | 2 | 0.0016 | 0.0081 | YES | 0.20 | 0.116 | 3 |
| Mediatio | d9 seam | mode 5 | 20 | 312 | 2.7 | 1 | 0.0988 | 0.1976 | no | 0.09 | 0.027 | 2 |
| Mediatio | d9 seam | mode 7 | 59 | 273 | 9.1 | 3 | 0.0284 | 0.106 | no | 0.17 | 0.034 | 4 |
| Mediatio | d9 seam | mode 8 | 36 | 296 | 5.9 | 3 | 0.1187 | 0.1976 | no | 0.13 | 0.033 | 4 |
| InternalTermination | d1 note count | mode 1 | 182 | 359 | 3.7 | 6 | 0.7228 | 1 | no | 0.08 | 0.005 | 7 |
| InternalTermination | d1 note count | mode 2 | 40 | 501 | 6.8 | 3 | 0.0789 | 0.3846 | no | 0.11 | 0.033 | 4 |
| InternalTermination | d1 note count | mode 3 | 49 | 492 | 0.7 | 4 | 0.9553 | 1 | no | 0.04 | 0.003 | 5 |
| InternalTermination | d1 note count | mode 4 | 35 | 506 | 2.6 | 3 | 0.4649 | 1 | no | 0.07 | 0.014 | 4 |
| InternalTermination | d1 note count | mode 7 | 73 | 468 | 12.8 | 5 | 0.0254 | 0.1525 | no | 0.15 | 0.037 | 6 |
| InternalTermination | d1 note count | mode 8 | 136 | 405 | 11.4 | 6 | 0.0769 | 0.3846 | no | 0.15 | 0.020 | 7 |
| InternalTermination | d2 entry window | mode 1 | 182 | 359 | 52.9 | 5 | <.0001 | <.0001 | YES | 0.31 | 0.080 | 6 |
| InternalTermination | d2 entry window | mode 2 | 40 | 501 | 15.1 | 4 | 0.0045 | 0.0134 | YES | 0.17 | 0.079 | 5 |
| InternalTermination | d2 entry window | mode 3 | 49 | 492 | 3.6 | 4 | 0.4605 | 0.4605 | no | 0.08 | 0.014 | 5 |
| InternalTermination | d2 entry window | mode 4 | 35 | 506 | 5.0 | 3 | 0.1686 | 0.3372 | no | 0.10 | 0.029 | 4 |
| InternalTermination | d2 entry window | mode 7 | 73 | 468 | 29.9 | 4 | <.0001 | <.0001 | YES | 0.24 | 0.083 | 5 |
| InternalTermination | d2 entry window | mode 8 | 136 | 405 | 37.0 | 4 | <.0001 | <.0001 | YES | 0.26 | 0.071 | 5 |
| InternalTermination | d4 contour | mode 1 | 182 | 359 | 40.4 | 4 | <.0001 | <.0001 | YES | 0.27 | 0.067 | 5 |
| InternalTermination | d4 contour | mode 2 | 40 | 501 | 5.9 | 2 | 0.0513 | 0.1539 | no | 0.10 | 0.029 | 3 |
| InternalTermination | d4 contour | mode 3 | 49 | 492 | 2.1 | 2 | 0.3583 | 0.7166 | no | 0.06 | 0.008 | 3 |
| InternalTermination | d4 contour | mode 4 | 35 | 506 | 0.3 | 2 | 0.8514 | 0.8514 | no | 0.02 | 0.002 | 3 |
| InternalTermination | d4 contour | mode 7 | 73 | 468 | 12.3 | 2 | 0.0021 | 0.0085 | YES | 0.15 | 0.036 | 3 |
| InternalTermination | d4 contour | mode 8 | 136 | 405 | 33.9 | 4 | <.0001 | <.0001 | YES | 0.25 | 0.060 | 5 |
| InternalTermination | d4 apex position | mode 1 | 117 | 231 | 23.5 | 2 | <.0001 | <.0001 | YES | 0.26 | 0.061 | 3 |
| InternalTermination | d4 apex position | mode 3 | 36 | 312 | 0.1 | 1 | 0.8154 | 1 | no | 0.01 | 0.000 | 2 |
| InternalTermination | d4 apex position | mode 4 | 22 | 326 | 0.1 | 1 | 0.7019 | 1 | no | 0.02 | 0.001 | 2 |
| InternalTermination | d4 apex position | mode 7 | 59 | 289 | 3.4 | 1 | 0.067 | 0.2011 | no | 0.10 | 0.013 | 2 |
| InternalTermination | d4 apex position | mode 8 | 76 | 272 | 11.2 | 2 | 0.0037 | 0.0148 | YES | 0.18 | 0.032 | 3 |
| InternalTermination | d5 ambitus | mode 1 | 182 | 359 | 3.8 | 4 | 0.4334 | 0.4334 | no | 0.08 | 0.006 | 5 |
| InternalTermination | d5 ambitus | mode 2 | 40 | 501 | 9.6 | 3 | 0.0222 | 0.1109 | no | 0.13 | 0.050 | 4 |
| InternalTermination | d5 ambitus | mode 3 | 49 | 492 | 7.7 | 3 | 0.0533 | 0.2133 | no | 0.12 | 0.030 | 4 |
| InternalTermination | d5 ambitus | mode 4 | 35 | 506 | 4.3 | 2 | 0.1141 | 0.3197 | no | 0.09 | 0.024 | 3 |
| InternalTermination | d5 ambitus | mode 7 | 73 | 468 | 17.5 | 3 | 0.0006 | 0.0033 | YES | 0.18 | 0.050 | 4 |
| InternalTermination | d5 ambitus | mode 8 | 136 | 405 | 7.6 | 4 | 0.1066 | 0.3197 | no | 0.12 | 0.013 | 5 |
| InternalTermination | d5 register band | mode 1 | 182 | 359 | 1.2 | 1 | 0.2702 | 0.5405 | no | 0.05 | 0.002 | 2 |
| InternalTermination | d5 register band | mode 2 | 40 | 501 | 12.5 | 1 | 0.0004 | 0.002 | YES | 0.15 | 0.069 | 2 |
| InternalTermination | d5 register band | mode 3 | 49 | 492 | 2.2 | 1 | 0.1396 | 0.4189 | no | 0.06 | 0.009 | 2 |
| InternalTermination | d5 register band | mode 4 | 35 | 506 | 4.7 | 1 | 0.0305 | 0.122 | no | 0.09 | 0.028 | 2 |
| InternalTermination | d5 register band | mode 7 | 73 | 468 | 17.0 | 1 | <.0001 | 0.0002 | YES | 0.18 | 0.047 | 2 |
| InternalTermination | d5 register band | mode 8 | 136 | 405 | 0.8 | 1 | 0.3844 | 0.5405 | no | 0.04 | 0.001 | 2 |
| InternalTermination | d6/d7 interval classes | mode 1 | 548 | 1175 | 6.5 | 3 | 0.0886 | 0.3545 | no | 0.06 | 0.003 | 4 |
| InternalTermination | d6/d7 interval classes | mode 2 | 124 | 1599 | 8.1 | 2 | 0.0177 | 0.1064 | no | 0.07 | 0.012 | 3 |
| InternalTermination | d6/d7 interval classes | mode 3 | 161 | 1562 | 3.5 | 2 | 0.17 | 0.5099 | no | 0.05 | 0.005 | 3 |
| InternalTermination | d6/d7 interval classes | mode 4 | 98 | 1625 | 3.3 | 2 | 0.1948 | 0.5099 | no | 0.04 | 0.006 | 3 |
| InternalTermination | d6/d7 interval classes | mode 5 | 60 | 1663 | 1.9 | 2 | 0.3958 | 0.5099 | no | 0.03 | 0.006 | 3 |
| InternalTermination | d6/d7 interval classes | mode 7 | 250 | 1473 | 6.5 | 2 | 0.0383 | 0.1915 | no | 0.06 | 0.006 | 3 |
| InternalTermination | d6/d7 interval classes | mode 8 | 453 | 1270 | 13.3 | 3 | 0.0041 | 0.0288 | YES | 0.09 | 0.007 | 4 |
| InternalTermination | d9 seam | mode 1 | 182 | 359 | 76.4 | 4 | <.0001 | <.0001 | YES | 0.38 | 0.114 | 5 |
| InternalTermination | d9 seam | mode 2 | 40 | 501 | 13.3 | 3 | 0.004 | 0.0119 | YES | 0.16 | 0.068 | 4 |
| InternalTermination | d9 seam | mode 3 | 49 | 492 | 7.3 | 3 | 0.0622 | 0.0622 | no | 0.12 | 0.029 | 4 |
| InternalTermination | d9 seam | mode 4 | 35 | 506 | 10.2 | 3 | 0.0173 | 0.0345 | YES | 0.14 | 0.056 | 4 |
| InternalTermination | d9 seam | mode 7 | 73 | 468 | 16.1 | 3 | 0.0011 | 0.0043 | YES | 0.17 | 0.045 | 4 |
| InternalTermination | d9 seam | mode 8 | 136 | 405 | 60.6 | 3 | <.0001 | <.0001 | YES | 0.33 | 0.117 | 4 |
| InternalMelisma | d1 note count | mode 1 | 74 | 106 | 7.1 | 2 | 0.0288 | 0.0576 | no | 0.20 | 0.030 | 3 |
| InternalMelisma | d1 note count | mode 2 | 28 | 152 | 15.2 | 1 | <.0001 | 0.0003 | YES | 0.29 | 0.117 | 2 |
| InternalMelisma | d1 note count | mode 8 | 36 | 144 | 1.5 | 2 | 0.4691 | 0.4691 | no | 0.09 | 0.010 | 3 |
| InternalMelisma | d2 entry window | mode 1 | 74 | 106 | 6.5 | 3 | 0.0901 | 0.1801 | no | 0.19 | 0.027 | 4 |
| InternalMelisma | d2 entry window | mode 2 | 28 | 152 | 7.6 | 2 | 0.0223 | 0.0669 | no | 0.21 | 0.057 | 3 |
| InternalMelisma | d2 entry window | mode 8 | 36 | 144 | 3.4 | 2 | 0.1827 | 0.1827 | no | 0.14 | 0.021 | 3 |
| InternalMelisma | d3 exit window | mode 1 | 74 | 106 | 8.7 | 4 | 0.0695 | 0.1562 | no | 0.22 | 0.036 | 5 |
| InternalMelisma | d3 exit window | mode 2 | 28 | 152 | 7.7 | 3 | 0.0521 | 0.1562 | no | 0.21 | 0.060 | 4 |
| InternalMelisma | d3 exit window | mode 8 | 36 | 144 | 4.0 | 3 | 0.2611 | 0.2611 | no | 0.15 | 0.027 | 4 |
| InternalMelisma | d4 contour | mode 1 | 74 | 106 | 1.0 | 3 | 0.8081 | 0.8081 | no | 0.07 | 0.004 | 4 |
| InternalMelisma | d4 contour | mode 2 | 28 | 152 | 3.1 | 1 | 0.0788 | 0.2364 | no | 0.13 | 0.024 | 2 |
| InternalMelisma | d4 contour | mode 8 | 36 | 144 | 1.5 | 1 | 0.218 | 0.4361 | no | 0.09 | 0.009 | 2 |
| InternalMelisma | d4 apex position | mode 1 | 74 | 106 | 2.6 | 2 | 0.2705 | 0.541 | no | 0.12 | 0.011 | 3 |
| InternalMelisma | d4 apex position | mode 2 | 28 | 152 | 0.1 | 1 | 0.7547 | 0.7547 | no | 0.02 | 0.001 | 2 |
| InternalMelisma | d4 apex position | mode 8 | 36 | 144 | 1.8 | 1 | 0.1787 | 0.5362 | no | 0.10 | 0.011 | 2 |
| InternalMelisma | d5 ambitus | mode 1 | 74 | 106 | 10.8 | 4 | 0.0288 | 0.072 | no | 0.25 | 0.045 | 5 |
| InternalMelisma | d5 ambitus | mode 2 | 28 | 152 | 7.5 | 2 | 0.024 | 0.072 | no | 0.20 | 0.057 | 3 |
| InternalMelisma | d5 ambitus | mode 8 | 36 | 144 | 0.7 | 3 | 0.8813 | 0.8813 | no | 0.06 | 0.004 | 4 |
| InternalMelisma | d5 register band | mode 1 | 74 | 106 | 7.4 | 2 | 0.0247 | 0.0741 | no | 0.20 | 0.030 | 3 |
| InternalMelisma | d5 register band | mode 2 | 28 | 152 | 1.1 | 2 | 0.5667 | 0.5667 | no | 0.08 | 0.009 | 3 |
| InternalMelisma | d5 register band | mode 8 | 36 | 144 | 5.2 | 2 | 0.0733 | 0.1466 | no | 0.17 | 0.035 | 3 |
| InternalMelisma | d6/d7 interval classes | mode 1 | 642 | 1095 | 4.0 | 4 | 0.4104 | 1 | no | 0.05 | 0.002 | 5 |
| InternalMelisma | d6/d7 interval classes | mode 2 | 367 | 1370 | 13.9 | 3 | 0.0031 | 0.0245 | YES | 0.09 | 0.009 | 4 |
| InternalMelisma | d6/d7 interval classes | mode 3 | 74 | 1663 | 1.0 | 2 | 0.6174 | 1 | no | 0.02 | 0.002 | 3 |
| InternalMelisma | d6/d7 interval classes | mode 4 | 52 | 1685 | 3.8 | 2 | 0.1528 | 0.9167 | no | 0.05 | 0.014 | 3 |
| InternalMelisma | d6/d7 interval classes | mode 5 | 130 | 1607 | 1.3 | 3 | 0.724 | 1 | no | 0.03 | 0.002 | 4 |
| InternalMelisma | d6/d7 interval classes | mode 6 | 74 | 1663 | 0.1 | 2 | 0.9717 | 1 | no | 0.01 | 0.000 | 3 |
| InternalMelisma | d6/d7 interval classes | mode 7 | 61 | 1676 | 9.0 | 2 | 0.011 | 0.077 | no | 0.07 | 0.030 | 3 |
| InternalMelisma | d6/d7 interval classes | mode 8 | 337 | 1400 | 2.2 | 3 | 0.5338 | 1 | no | 0.04 | 0.001 | 4 |
| InternalMelisma | d9 seam | mode 1 | 74 | 106 | 9.1 | 4 | 0.0588 | 0.1204 | no | 0.22 | 0.038 | 5 |
| InternalMelisma | d9 seam | mode 2 | 28 | 152 | 6.4 | 2 | 0.0401 | 0.1204 | no | 0.19 | 0.049 | 3 |
| InternalMelisma | d9 seam | mode 8 | 36 | 144 | 0.8 | 2 | 0.6784 | 0.6784 | no | 0.07 | 0.005 | 3 |
| ChainedMelisma | d6/d7 interval classes | mode 1 | 246 | 408 | 3.4 | 3 | 0.3346 | 1 | no | 0.07 | 0.004 | 4 |
| ChainedMelisma | d6/d7 interval classes | mode 2 | 96 | 558 | 0.9 | 2 | 0.6435 | 1 | no | 0.04 | 0.002 | 3 |
| ChainedMelisma | d6/d7 interval classes | mode 3 | 39 | 615 | 0.1 | 1 | 0.739 | 1 | no | 0.01 | 0.001 | 2 |
| ChainedMelisma | d6/d7 interval classes | mode 4 | 43 | 611 | 0.6 | 1 | 0.4234 | 1 | no | 0.03 | 0.003 | 2 |
| ChainedMelisma | d6/d7 interval classes | mode 8 | 187 | 467 | 1.7 | 3 | 0.6281 | 1 | no | 0.05 | 0.002 | 4 |
| Termination | d1 note count | mode 1 | 190 | 362 | 9.9 | 6 | 0.1271 | 0.5085 | no | 0.13 | 0.015 | 7 |
| Termination | d1 note count | mode 2 | 47 | 505 | 1.0 | 4 | 0.9042 | 0.9042 | no | 0.04 | 0.004 | 5 |
| Termination | d1 note count | mode 3 | 69 | 483 | 10.4 | 4 | 0.0348 | 0.2439 | no | 0.14 | 0.032 | 5 |
| Termination | d1 note count | mode 4 | 48 | 504 | 6.0 | 4 | 0.199 | 0.5969 | no | 0.10 | 0.025 | 5 |
| Termination | d1 note count | mode 5 | 22 | 530 | 2.8 | 2 | 0.2419 | 0.5969 | no | 0.07 | 0.026 | 3 |
| Termination | d1 note count | mode 7 | 75 | 477 | 8.2 | 4 | 0.0835 | 0.4175 | no | 0.12 | 0.022 | 5 |
| Termination | d1 note count | mode 8 | 91 | 461 | 10.2 | 5 | 0.069 | 0.414 | no | 0.14 | 0.025 | 6 |
| Termination | d2 entry window | mode 1 | 190 | 362 | 34.3 | 5 | <.0001 | <.0001 | YES | 0.25 | 0.051 | 6 |
| Termination | d2 entry window | mode 2 | 47 | 505 | 6.4 | 3 | 0.0945 | 0.2835 | no | 0.11 | 0.026 | 4 |
| Termination | d2 entry window | mode 3 | 69 | 483 | 18.9 | 4 | 0.0008 | 0.004 | YES | 0.19 | 0.054 | 5 |
| Termination | d2 entry window | mode 4 | 48 | 504 | 3.9 | 3 | 0.2697 | 0.4176 | no | 0.08 | 0.016 | 4 |
| Termination | d2 entry window | mode 5 | 22 | 530 | 3.1 | 2 | 0.2088 | 0.4176 | no | 0.08 | 0.027 | 3 |
| Termination | d2 entry window | mode 7 | 75 | 477 | 18.2 | 4 | 0.0011 | 0.0044 | YES | 0.18 | 0.049 | 5 |
| Termination | d2 entry window | mode 8 | 91 | 461 | 34.7 | 4 | <.0001 | <.0001 | YES | 0.25 | 0.091 | 5 |
| Termination | d4 contour | mode 1 | 190 | 362 | 34.2 | 3 | <.0001 | <.0001 | YES | 0.25 | 0.054 | 4 |
| Termination | d4 contour | mode 2 | 47 | 505 | 5.3 | 2 | 0.0712 | 0.2846 | no | 0.10 | 0.022 | 3 |
| Termination | d4 contour | mode 3 | 69 | 483 | 12.6 | 2 | 0.0018 | 0.009 | YES | 0.15 | 0.039 | 3 |
| Termination | d4 contour | mode 4 | 48 | 504 | 2.0 | 2 | 0.3616 | 0.6814 | no | 0.06 | 0.008 | 3 |
| Termination | d4 contour | mode 5 | 22 | 530 | 1.5 | 1 | 0.2271 | 0.6814 | no | 0.05 | 0.013 | 2 |
| Termination | d4 contour | mode 7 | 75 | 477 | 2.9 | 2 | 0.2381 | 0.6814 | no | 0.07 | 0.008 | 3 |
| Termination | d4 contour | mode 8 | 91 | 461 | 16.4 | 2 | 0.0003 | 0.0016 | YES | 0.17 | 0.039 | 3 |
| Termination | d4 apex position | mode 1 | 128 | 205 | 4.1 | 1 | 0.0429 | 0.2144 | no | 0.11 | 0.009 | 2 |
| Termination | d4 apex position | mode 2 | 27 | 306 | 0.5 | 1 | 0.4583 | 1 | no | 0.04 | 0.004 | 2 |
| Termination | d4 apex position | mode 3 | 54 | 279 | 0.0 | 1 | 0.8613 | 1 | no | 0.01 | 0.000 | 2 |
| Termination | d4 apex position | mode 4 | 24 | 309 | 0.4 | 1 | 0.5272 | 1 | no | 0.03 | 0.003 | 2 |
| Termination | d4 apex position | mode 7 | 42 | 291 | 0.1 | 1 | 0.7555 | 1 | no | 0.02 | 0.000 | 2 |
| Termination | d4 apex position | mode 8 | 38 | 295 | 5.3 | 1 | 0.0213 | 0.1277 | no | 0.13 | 0.028 | 2 |
| Termination | d5 ambitus | mode 1 | 190 | 362 | 7.4 | 3 | 0.0597 | 0.179 | no | 0.12 | 0.011 | 4 |
| Termination | d5 ambitus | mode 2 | 47 | 505 | 1.4 | 2 | 0.4851 | 0.4851 | no | 0.05 | 0.006 | 3 |
| Termination | d5 ambitus | mode 3 | 69 | 483 | 12.9 | 3 | 0.0049 | 0.0292 | YES | 0.15 | 0.039 | 4 |
| Termination | d5 ambitus | mode 4 | 48 | 504 | 5.0 | 2 | 0.0808 | 0.179 | no | 0.10 | 0.022 | 3 |
| Termination | d5 ambitus | mode 5 | 22 | 530 | 7.6 | 2 | 0.0229 | 0.1146 | no | 0.12 | 0.062 | 3 |
| Termination | d5 ambitus | mode 7 | 75 | 477 | 8.1 | 3 | 0.0445 | 0.1778 | no | 0.12 | 0.024 | 4 |
| Termination | d5 ambitus | mode 8 | 91 | 461 | 18.4 | 3 | 0.0004 | 0.0025 | YES | 0.18 | 0.044 | 4 |
| Termination | d5 register band | mode 1 | 190 | 362 | 12.5 | 1 | 0.0004 | 0.0024 | YES | 0.15 | 0.018 | 2 |
| Termination | d5 register band | mode 2 | 47 | 505 | 3.6 | 1 | 0.0562 | 0.1685 | no | 0.08 | 0.017 | 2 |
| Termination | d5 register band | mode 3 | 69 | 483 | 2.5 | 1 | 0.1112 | 0.2224 | no | 0.07 | 0.007 | 2 |
| Termination | d5 register band | mode 4 | 48 | 504 | 10.0 | 1 | 0.0016 | 0.0079 | YES | 0.13 | 0.049 | 2 |
| Termination | d5 register band | mode 7 | 75 | 477 | 1.4 | 1 | 0.2366 | 0.2366 | no | 0.05 | 0.004 | 2 |
| Termination | d5 register band | mode 8 | 91 | 461 | 9.5 | 1 | 0.0021 | 0.0083 | YES | 0.13 | 0.025 | 2 |
| Termination | d6/d7 interval classes | mode 1 | 692 | 1436 | 3.0 | 3 | 0.3958 | 1 | no | 0.04 | 0.001 | 4 |
| Termination | d6/d7 interval classes | mode 2 | 248 | 1880 | 16.5 | 2 | 0.0003 | 0.0018 | YES | 0.09 | 0.013 | 3 |
| Termination | d6/d7 interval classes | mode 3 | 288 | 1840 | 3.3 | 2 | 0.1892 | 0.9596 | no | 0.04 | 0.002 | 3 |
| Termination | d6/d7 interval classes | mode 4 | 168 | 1960 | 0.6 | 2 | 0.7262 | 1 | no | 0.02 | 0.001 | 3 |
| Termination | d6/d7 interval classes | mode 5 | 100 | 2028 | 2.4 | 2 | 0.3046 | 1 | no | 0.03 | 0.005 | 3 |
| Termination | d6/d7 interval classes | mode 6 | 43 | 2085 | 1.3 | 1 | 0.2619 | 1 | no | 0.02 | 0.005 | 2 |
| Termination | d6/d7 interval classes | mode 7 | 268 | 1860 | 3.7 | 2 | 0.1599 | 0.9596 | no | 0.04 | 0.003 | 3 |
| Termination | d6/d7 interval classes | mode 8 | 321 | 1807 | 22.3 | 2 | <.0001 | 0.0001 | YES | 0.10 | 0.014 | 3 |

### Maneria tests

| kind | dimension | group | n | rest n | G | dof | p | Holm p | sig | V | JSD | bins |
|---|---|---|---:|---:|---:|---:|---:|---:|---|---:|---:|---:|
| Initium | d1 note count | modes 1+2 (protus) | 237 | 315 | 6.3 | 7 | 0.5034 | 1 | no | 0.11 | 0.008 | 8 |
| Initium | d1 note count | modes 3+4 (deuterus) | 117 | 435 | 12.3 | 6 | 0.0562 | 0.225 | no | 0.15 | 0.024 | 7 |
| Initium | d1 note count | modes 5+6 (tritus) | 32 | 520 | 1.4 | 2 | 0.5024 | 1 | no | 0.05 | 0.008 | 3 |
| Initium | d1 note count | modes 7+8 (tetrardus) | 166 | 386 | 10.1 | 6 | 0.1218 | 0.3653 | no | 0.14 | 0.016 | 7 |
| Initium | d2 entry window | modes 1+2 (protus) | 237 | 315 | 49.0 | 6 | <.0001 | <.0001 | YES | 0.30 | 0.066 | 7 |
| Initium | d2 entry window | modes 3+4 (deuterus) | 117 | 435 | 33.1 | 5 | <.0001 | <.0001 | YES | 0.25 | 0.061 | 6 |
| Initium | d2 entry window | modes 5+6 (tritus) | 32 | 520 | 6.5 | 2 | 0.0386 | 0.0386 | YES | 0.11 | 0.041 | 3 |
| Initium | d2 entry window | modes 7+8 (tetrardus) | 166 | 386 | 53.5 | 5 | <.0001 | <.0001 | YES | 0.31 | 0.091 | 6 |
| Initium | d3 exit window | modes 1+2 (protus) | 237 | 315 | 11.7 | 5 | 0.0394 | 0.0927 | no | 0.15 | 0.016 | 6 |
| Initium | d3 exit window | modes 3+4 (deuterus) | 117 | 435 | 10.6 | 4 | 0.0309 | 0.0927 | no | 0.14 | 0.021 | 5 |
| Initium | d3 exit window | modes 5+6 (tritus) | 32 | 520 | 6.6 | 2 | 0.0376 | 0.0927 | no | 0.11 | 0.038 | 3 |
| Initium | d3 exit window | modes 7+8 (tetrardus) | 166 | 386 | 18.0 | 4 | 0.0013 | 0.005 | YES | 0.18 | 0.028 | 5 |
| Initium | d4 contour | modes 1+2 (protus) | 237 | 315 | 22.6 | 4 | 0.0002 | 0.0006 | YES | 0.20 | 0.030 | 5 |
| Initium | d4 contour | modes 3+4 (deuterus) | 117 | 435 | 3.5 | 4 | 0.4819 | 0.7074 | no | 0.08 | 0.007 | 5 |
| Initium | d4 contour | modes 5+6 (tritus) | 32 | 520 | 0.9 | 1 | 0.3537 | 0.7074 | no | 0.04 | 0.005 | 2 |
| Initium | d4 contour | modes 7+8 (tetrardus) | 166 | 386 | 13.7 | 4 | 0.0082 | 0.0247 | YES | 0.16 | 0.021 | 5 |
| Initium | d4 apex position | modes 1+2 (protus) | 190 | 284 | 1.1 | 2 | 0.5649 | 0.5977 | no | 0.05 | 0.002 | 3 |
| Initium | d4 apex position | modes 3+4 (deuterus) | 106 | 368 | 3.7 | 2 | 0.1603 | 0.5756 | no | 0.09 | 0.008 | 3 |
| Initium | d4 apex position | modes 5+6 (tritus) | 27 | 447 | 1.1 | 1 | 0.2988 | 0.5977 | no | 0.05 | 0.008 | 2 |
| Initium | d4 apex position | modes 7+8 (tetrardus) | 151 | 323 | 3.9 | 2 | 0.1439 | 0.5756 | no | 0.09 | 0.007 | 3 |
| Initium | d5 ambitus | modes 1+2 (protus) | 237 | 315 | 32.1 | 5 | <.0001 | <.0001 | YES | 0.24 | 0.043 | 6 |
| Initium | d5 ambitus | modes 3+4 (deuterus) | 117 | 435 | 28.4 | 5 | <.0001 | <.0001 | YES | 0.23 | 0.053 | 6 |
| Initium | d5 ambitus | modes 5+6 (tritus) | 32 | 520 | 1.9 | 4 | 0.7514 | 0.7514 | no | 0.06 | 0.012 | 5 |
| Initium | d5 ambitus | modes 7+8 (tetrardus) | 166 | 386 | 15.4 | 5 | 0.0089 | 0.0179 | YES | 0.17 | 0.024 | 6 |
| Initium | d5 register band | modes 1+2 (protus) | 237 | 315 | 20.3 | 2 | <.0001 | 0.0001 | YES | 0.19 | 0.027 | 3 |
| Initium | d5 register band | modes 3+4 (deuterus) | 117 | 435 | 5.0 | 2 | 0.083 | 0.1659 | no | 0.09 | 0.010 | 3 |
| Initium | d5 register band | modes 5+6 (tritus) | 32 | 520 | 0.4 | 1 | 0.5466 | 0.5466 | no | 0.03 | 0.002 | 2 |
| Initium | d5 register band | modes 7+8 (tetrardus) | 166 | 386 | 31.4 | 2 | <.0001 | <.0001 | YES | 0.24 | 0.050 | 3 |
| Initium | d6/d7 interval classes | modes 1+2 (protus) | 1824 | 2970 | 14.0 | 4 | 0.0071 | 0.0214 | YES | 0.05 | 0.002 | 5 |
| Initium | d6/d7 interval classes | modes 3+4 (deuterus) | 1209 | 3585 | 16.5 | 4 | 0.0024 | 0.0095 | YES | 0.06 | 0.003 | 5 |
| Initium | d6/d7 interval classes | modes 5+6 (tritus) | 248 | 4546 | 2.5 | 3 | 0.4817 | 0.4817 | no | 0.02 | 0.002 | 4 |
| Initium | d6/d7 interval classes | modes 7+8 (tetrardus) | 1513 | 3281 | 9.0 | 4 | 0.0621 | 0.1241 | no | 0.04 | 0.002 | 5 |
| Initium | d9 seam | modes 1+2 (protus) | 237 | 315 | 4.0 | 4 | 0.401 | 1 | no | 0.09 | 0.005 | 5 |
| Initium | d9 seam | modes 3+4 (deuterus) | 117 | 435 | 3.3 | 4 | 0.5101 | 1 | no | 0.08 | 0.006 | 5 |
| Initium | d9 seam | modes 5+6 (tritus) | 32 | 520 | 1.0 | 3 | 0.8066 | 1 | no | 0.04 | 0.006 | 4 |
| Initium | d9 seam | modes 7+8 (tetrardus) | 166 | 386 | 2.7 | 4 | 0.6147 | 1 | no | 0.07 | 0.004 | 5 |
| Tenor | d1 note count | modes 1+2 (protus) | 45 | 53 | 8.1 | 3 | 0.0434 | 0.0869 | no | 0.29 | 0.060 | 4 |
| Tenor | d1 note count | modes 7+8 (tetrardus) | 31 | 67 | 2.1 | 2 | 0.3433 | 0.3433 | no | 0.15 | 0.018 | 3 |
| Tenor | d2 entry window | modes 1+2 (protus) | 45 | 53 | 13.6 | 2 | 0.0011 | 0.0022 | YES | 0.37 | 0.103 | 3 |
| Tenor | d2 entry window | modes 7+8 (tetrardus) | 31 | 67 | 0.0 | 1 | 0.9742 | 0.9742 | no | 0.00 | 0.000 | 2 |
| Tenor | d3 exit window | modes 1+2 (protus) | 45 | 53 | 4.6 | 1 | 0.0314 | 0.0628 | no | 0.22 | 0.035 | 2 |
| Tenor | d3 exit window | modes 7+8 (tetrardus) | 31 | 67 | 0.8 | 1 | 0.3741 | 0.3741 | no | 0.09 | 0.007 | 2 |
| Tenor | d4 contour | modes 1+2 (protus) | 45 | 53 | 6.1 | 3 | 0.1064 | 0.1413 | no | 0.25 | 0.045 | 4 |
| Tenor | d4 contour | modes 7+8 (tetrardus) | 31 | 67 | 5.3 | 2 | 0.0707 | 0.1413 | no | 0.23 | 0.046 | 3 |
| Tenor | d4 apex position | modes 1+2 (protus) | 26 | 27 | 0.5 | 2 | 0.7596 | 0.7596 | no | 0.10 | 0.007 | 3 |
| Tenor | d5 ambitus | modes 1+2 (protus) | 45 | 53 | 0.5 | 2 | 0.7854 | 0.7854 | no | 0.07 | 0.004 | 3 |
| Tenor | d5 ambitus | modes 7+8 (tetrardus) | 31 | 67 | 5.7 | 2 | 0.0571 | 0.1141 | no | 0.24 | 0.050 | 3 |
| Tenor | d5 register band | modes 1+2 (protus) | 45 | 53 | 6.2 | 1 | 0.0126 | 0.0252 | YES | 0.25 | 0.046 | 2 |
| Tenor | d5 register band | modes 7+8 (tetrardus) | 31 | 67 | 2.7 | 1 | 0.0979 | 0.0979 | no | 0.17 | 0.023 | 2 |
| Tenor | d6/d7 interval classes | modes 1+2 (protus) | 222 | 236 | 3.6 | 2 | 0.1632 | 0.3264 | no | 0.09 | 0.006 | 3 |
| Tenor | d6/d7 interval classes | modes 3+4 (deuterus) | 78 | 380 | 3.4 | 2 | 0.1865 | 0.3264 | no | 0.09 | 0.009 | 3 |
| Tenor | d6/d7 interval classes | modes 7+8 (tetrardus) | 148 | 310 | 11.7 | 2 | 0.0028 | 0.0085 | YES | 0.16 | 0.022 | 3 |
| Tenor | d9 seam | modes 1+2 (protus) | 45 | 53 | 5.5 | 3 | 0.1404 | 0.2808 | no | 0.24 | 0.040 | 4 |
| Tenor | d9 seam | modes 7+8 (tetrardus) | 31 | 67 | 1.8 | 2 | 0.4012 | 0.4012 | no | 0.14 | 0.016 | 3 |
| Body | d1 note count | modes 1+2 (protus) | 2524 | 3022 | 5.7 | 7 | 0.5785 | 0.6671 | no | 0.03 | 0.001 | 8 |
| Body | d1 note count | modes 3+4 (deuterus) | 1235 | 4311 | 17.5 | 6 | 0.0075 | 0.0301 | YES | 0.06 | 0.003 | 7 |
| Body | d1 note count | modes 5+6 (tritus) | 237 | 5309 | 5.7 | 5 | 0.3336 | 0.6671 | no | 0.03 | 0.005 | 6 |
| Body | d1 note count | modes 7+8 (tetrardus) | 1550 | 3996 | 9.9 | 6 | 0.1295 | 0.3885 | no | 0.04 | 0.002 | 7 |
| Body | d2 entry window | modes 1+2 (protus) | 2524 | 3022 | 260.1 | 6 | <.0001 | <.0001 | YES | 0.22 | 0.035 | 7 |
| Body | d2 entry window | modes 3+4 (deuterus) | 1235 | 4311 | 118.0 | 6 | <.0001 | <.0001 | YES | 0.15 | 0.023 | 7 |
| Body | d2 entry window | modes 5+6 (tritus) | 237 | 5309 | 23.7 | 5 | 0.0002 | 0.0002 | YES | 0.07 | 0.021 | 6 |
| Body | d2 entry window | modes 7+8 (tetrardus) | 1550 | 3996 | 499.5 | 6 | <.0001 | <.0001 | YES | 0.30 | 0.080 | 7 |
| Body | d3 exit window | modes 1+2 (protus) | 2524 | 3022 | 154.0 | 6 | <.0001 | <.0001 | YES | 0.17 | 0.021 | 7 |
| Body | d3 exit window | modes 3+4 (deuterus) | 1235 | 4311 | 136.1 | 6 | <.0001 | <.0001 | YES | 0.16 | 0.026 | 7 |
| Body | d3 exit window | modes 5+6 (tritus) | 237 | 5309 | 23.2 | 5 | 0.0003 | 0.0003 | YES | 0.06 | 0.019 | 6 |
| Body | d3 exit window | modes 7+8 (tetrardus) | 1550 | 3996 | 224.7 | 6 | <.0001 | <.0001 | YES | 0.20 | 0.034 | 7 |
| Body | d4 contour | modes 1+2 (protus) | 2524 | 3022 | 6.8 | 5 | 0.2341 | 0.7023 | no | 0.04 | 0.001 | 6 |
| Body | d4 contour | modes 3+4 (deuterus) | 1235 | 4311 | 9.0 | 5 | 0.1109 | 0.4434 | no | 0.04 | 0.002 | 6 |
| Body | d4 contour | modes 5+6 (tritus) | 237 | 5309 | 2.6 | 4 | 0.6307 | 1 | no | 0.02 | 0.002 | 5 |
| Body | d4 contour | modes 7+8 (tetrardus) | 1550 | 3996 | 3.9 | 5 | 0.5696 | 1 | no | 0.03 | 0.001 | 6 |
| Body | d4 apex position | modes 1+2 (protus) | 1270 | 1489 | 2.4 | 2 | 0.3081 | 1 | no | 0.03 | 0.001 | 3 |
| Body | d4 apex position | modes 3+4 (deuterus) | 634 | 2125 | 1.0 | 2 | 0.612 | 1 | no | 0.02 | 0.000 | 3 |
| Body | d4 apex position | modes 5+6 (tritus) | 117 | 2642 | 2.6 | 2 | 0.2759 | 1 | no | 0.03 | 0.004 | 3 |
| Body | d4 apex position | modes 7+8 (tetrardus) | 738 | 2021 | 1.9 | 2 | 0.3841 | 1 | no | 0.03 | 0.001 | 3 |
| Body | d5 ambitus | modes 1+2 (protus) | 2524 | 3022 | 6.0 | 5 | 0.3067 | 0.9202 | no | 0.03 | 0.001 | 6 |
| Body | d5 ambitus | modes 3+4 (deuterus) | 1235 | 4311 | 1.8 | 5 | 0.8713 | 1 | no | 0.02 | 0.000 | 6 |
| Body | d5 ambitus | modes 5+6 (tritus) | 237 | 5309 | 1.5 | 3 | 0.6716 | 1 | no | 0.02 | 0.001 | 4 |
| Body | d5 ambitus | modes 7+8 (tetrardus) | 1550 | 3996 | 7.0 | 5 | 0.2219 | 0.8874 | no | 0.04 | 0.001 | 6 |
| Body | d5 register band | modes 1+2 (protus) | 2524 | 3022 | 53.3 | 2 | <.0001 | <.0001 | YES | 0.10 | 0.007 | 3 |
| Body | d5 register band | modes 3+4 (deuterus) | 1235 | 4311 | 23.5 | 2 | <.0001 | <.0001 | YES | 0.07 | 0.004 | 3 |
| Body | d5 register band | modes 5+6 (tritus) | 237 | 5309 | 0.4 | 2 | 0.8051 | 0.8051 | no | 0.01 | 0.000 | 3 |
| Body | d5 register band | modes 7+8 (tetrardus) | 1550 | 3996 | 143.3 | 2 | <.0001 | <.0001 | YES | 0.16 | 0.023 | 3 |
| Body | d6/d7 interval classes | modes 1+2 (protus) | 6014 | 7081 | 1.8 | 4 | 0.7766 | 0.7766 | no | 0.01 | 0.000 | 5 |
| Body | d6/d7 interval classes | modes 3+4 (deuterus) | 2988 | 10107 | 13.8 | 4 | 0.008 | 0.0319 | YES | 0.03 | 0.001 | 5 |
| Body | d6/d7 interval classes | modes 5+6 (tritus) | 538 | 12557 | 5.8 | 3 | 0.1204 | 0.2408 | no | 0.02 | 0.002 | 4 |
| Body | d6/d7 interval classes | modes 7+8 (tetrardus) | 3555 | 9540 | 9.7 | 4 | 0.0458 | 0.1374 | no | 0.03 | 0.001 | 5 |
| Body | d9 seam | modes 1+2 (protus) | 2524 | 3022 | 5.4 | 4 | 0.2506 | 0.2506 | no | 0.03 | 0.001 | 5 |
| Body | d9 seam | modes 3+4 (deuterus) | 1235 | 4311 | 8.5 | 4 | 0.0755 | 0.151 | no | 0.04 | 0.002 | 5 |
| Body | d9 seam | modes 5+6 (tritus) | 237 | 5309 | 12.0 | 4 | 0.0173 | 0.0519 | no | 0.05 | 0.009 | 5 |
| Body | d9 seam | modes 7+8 (tetrardus) | 1550 | 3996 | 19.4 | 4 | 0.0006 | 0.0026 | YES | 0.06 | 0.003 | 5 |
| Mediatio | d1 note count | modes 1+2 (protus) | 167 | 165 | 11.5 | 5 | 0.0424 | 0.1273 | no | 0.19 | 0.025 | 6 |
| Mediatio | d1 note count | modes 3+4 (deuterus) | 46 | 286 | 16.3 | 4 | 0.0027 | 0.0108 | YES | 0.22 | 0.072 | 5 |
| Mediatio | d1 note count | modes 5+6 (tritus) | 24 | 308 | 4.2 | 3 | 0.2406 | 0.4812 | no | 0.11 | 0.036 | 4 |
| Mediatio | d1 note count | modes 7+8 (tetrardus) | 95 | 237 | 4.5 | 5 | 0.4782 | 0.4812 | no | 0.12 | 0.012 | 6 |
| Mediatio | d2 entry window | modes 1+2 (protus) | 167 | 165 | 10.4 | 5 | 0.0644 | 0.1288 | no | 0.18 | 0.023 | 6 |
| Mediatio | d2 entry window | modes 3+4 (deuterus) | 46 | 286 | 13.2 | 3 | 0.0042 | 0.0169 | YES | 0.20 | 0.060 | 4 |
| Mediatio | d2 entry window | modes 5+6 (tritus) | 24 | 308 | 0.2 | 2 | 0.9197 | 0.9197 | no | 0.02 | 0.001 | 3 |
| Mediatio | d2 entry window | modes 7+8 (tetrardus) | 95 | 237 | 13.6 | 5 | 0.0182 | 0.0547 | no | 0.20 | 0.036 | 6 |
| Mediatio | d3 exit window | modes 1+2 (protus) | 167 | 165 | 23.1 | 1 | <.0001 | <.0001 | YES | 0.26 | 0.050 | 2 |
| Mediatio | d3 exit window | modes 7+8 (tetrardus) | 95 | 237 | 23.7 | 1 | <.0001 | <.0001 | YES | 0.27 | 0.073 | 2 |
| Mediatio | d4 contour | modes 1+2 (protus) | 167 | 165 | 14.9 | 5 | 0.011 | 0.044 | YES | 0.21 | 0.032 | 6 |
| Mediatio | d4 contour | modes 3+4 (deuterus) | 46 | 286 | 9.9 | 3 | 0.019 | 0.057 | no | 0.17 | 0.048 | 4 |
| Mediatio | d4 contour | modes 5+6 (tritus) | 24 | 308 | 0.5 | 2 | 0.7832 | 0.8588 | no | 0.04 | 0.004 | 3 |
| Mediatio | d4 contour | modes 7+8 (tetrardus) | 95 | 237 | 2.8 | 3 | 0.4294 | 0.8588 | no | 0.09 | 0.007 | 4 |
| Mediatio | d4 apex position | modes 1+2 (protus) | 114 | 96 | 1.1 | 2 | 0.5691 | 1 | no | 0.07 | 0.004 | 3 |
| Mediatio | d4 apex position | modes 3+4 (deuterus) | 22 | 188 | 4.5 | 1 | 0.0336 | 0.1007 | no | 0.15 | 0.044 | 2 |
| Mediatio | d4 apex position | modes 7+8 (tetrardus) | 58 | 152 | 0.1 | 2 | 0.9333 | 1 | no | 0.03 | 0.001 | 3 |
| Mediatio | d5 ambitus | modes 1+2 (protus) | 167 | 165 | 5.4 | 4 | 0.2483 | 0.7448 | no | 0.13 | 0.012 | 5 |
| Mediatio | d5 ambitus | modes 3+4 (deuterus) | 46 | 286 | 6.3 | 2 | 0.0432 | 0.1727 | no | 0.14 | 0.029 | 3 |
| Mediatio | d5 ambitus | modes 5+6 (tritus) | 24 | 308 | 0.5 | 2 | 0.7821 | 0.9012 | no | 0.04 | 0.004 | 3 |
| Mediatio | d5 ambitus | modes 7+8 (tetrardus) | 95 | 237 | 2.6 | 3 | 0.4506 | 0.9012 | no | 0.09 | 0.007 | 4 |
| Mediatio | d5 register band | modes 1+2 (protus) | 167 | 165 | 0.6 | 1 | 0.446 | 1 | no | 0.04 | 0.001 | 2 |
| Mediatio | d5 register band | modes 3+4 (deuterus) | 46 | 286 | 0.8 | 1 | 0.3817 | 1 | no | 0.05 | 0.003 | 2 |
| Mediatio | d5 register band | modes 5+6 (tritus) | 24 | 308 | 0.5 | 1 | 0.5 | 1 | no | 0.04 | 0.004 | 2 |
| Mediatio | d5 register band | modes 7+8 (tetrardus) | 95 | 237 | 0.3 | 1 | 0.5809 | 1 | no | 0.03 | 0.001 | 2 |
| Mediatio | d6/d7 interval classes | modes 1+2 (protus) | 494 | 468 | 3.1 | 3 | 0.3806 | 0.9814 | no | 0.06 | 0.002 | 4 |
| Mediatio | d6/d7 interval classes | modes 3+4 (deuterus) | 108 | 854 | 2.7 | 2 | 0.2641 | 0.9814 | no | 0.05 | 0.005 | 3 |
| Mediatio | d6/d7 interval classes | modes 5+6 (tritus) | 79 | 883 | 2.8 | 2 | 0.2453 | 0.9814 | no | 0.05 | 0.008 | 3 |
| Mediatio | d6/d7 interval classes | modes 7+8 (tetrardus) | 281 | 681 | 2.5 | 3 | 0.4735 | 0.9814 | no | 0.05 | 0.002 | 4 |
| Mediatio | d9 seam | modes 1+2 (protus) | 167 | 165 | 16.6 | 4 | 0.0024 | 0.0094 | YES | 0.22 | 0.036 | 5 |
| Mediatio | d9 seam | modes 3+4 (deuterus) | 46 | 286 | 1.9 | 3 | 0.6011 | 0.6011 | no | 0.07 | 0.009 | 4 |
| Mediatio | d9 seam | modes 5+6 (tritus) | 24 | 308 | 3.9 | 3 | 0.2763 | 0.5526 | no | 0.11 | 0.032 | 4 |
| Mediatio | d9 seam | modes 7+8 (tetrardus) | 95 | 237 | 7.6 | 4 | 0.1063 | 0.3189 | no | 0.15 | 0.021 | 5 |
| InternalTermination | d1 note count | modes 1+2 (protus) | 222 | 319 | 12.7 | 6 | 0.0484 | 0.1936 | no | 0.15 | 0.017 | 7 |
| InternalTermination | d1 note count | modes 3+4 (deuterus) | 84 | 457 | 1.1 | 5 | 0.954 | 0.954 | no | 0.05 | 0.003 | 6 |
| InternalTermination | d1 note count | modes 5+6 (tritus) | 26 | 515 | 3.8 | 3 | 0.2844 | 0.5688 | no | 0.08 | 0.029 | 4 |
| InternalTermination | d1 note count | modes 7+8 (tetrardus) | 209 | 332 | 12.1 | 6 | 0.0609 | 0.1936 | no | 0.15 | 0.017 | 7 |
| InternalTermination | d2 entry window | modes 1+2 (protus) | 222 | 319 | 42.8 | 5 | <.0001 | <.0001 | YES | 0.28 | 0.059 | 6 |
| InternalTermination | d2 entry window | modes 3+4 (deuterus) | 84 | 457 | 6.0 | 4 | 0.2017 | 0.4034 | no | 0.11 | 0.015 | 5 |
| InternalTermination | d2 entry window | modes 5+6 (tritus) | 26 | 515 | 1.1 | 3 | 0.7695 | 0.7695 | no | 0.05 | 0.008 | 4 |
| InternalTermination | d2 entry window | modes 7+8 (tetrardus) | 209 | 332 | 40.6 | 5 | <.0001 | <.0001 | YES | 0.27 | 0.058 | 6 |
| InternalTermination | d4 contour | modes 1+2 (protus) | 222 | 319 | 22.5 | 4 | 0.0002 | 0.0006 | YES | 0.20 | 0.032 | 5 |
| InternalTermination | d4 contour | modes 3+4 (deuterus) | 84 | 457 | 3.8 | 3 | 0.2798 | 0.5596 | no | 0.08 | 0.009 | 4 |
| InternalTermination | d4 contour | modes 5+6 (tritus) | 26 | 515 | 1.0 | 1 | 0.3296 | 0.5596 | no | 0.04 | 0.007 | 2 |
| InternalTermination | d4 contour | modes 7+8 (tetrardus) | 209 | 332 | 11.1 | 4 | 0.0257 | 0.0771 | no | 0.14 | 0.015 | 5 |
| InternalTermination | d4 apex position | modes 1+2 (protus) | 136 | 212 | 7.5 | 2 | 0.0232 | 0.0697 | no | 0.15 | 0.017 | 3 |
| InternalTermination | d4 apex position | modes 3+4 (deuterus) | 58 | 290 | 0.0 | 1 | 0.9565 | 0.9565 | no | 0.00 | 0.000 | 2 |
| InternalTermination | d4 apex position | modes 7+8 (tetrardus) | 135 | 213 | 4.4 | 2 | 0.1132 | 0.2263 | no | 0.11 | 0.009 | 3 |
| InternalTermination | d5 ambitus | modes 1+2 (protus) | 222 | 319 | 9.8 | 4 | 0.0434 | 0.1735 | no | 0.13 | 0.014 | 5 |
| InternalTermination | d5 ambitus | modes 3+4 (deuterus) | 84 | 457 | 2.8 | 3 | 0.4248 | 0.8496 | no | 0.07 | 0.007 | 4 |
| InternalTermination | d5 ambitus | modes 5+6 (tritus) | 26 | 515 | 1.0 | 2 | 0.6186 | 0.8496 | no | 0.04 | 0.007 | 3 |
| InternalTermination | d5 ambitus | modes 7+8 (tetrardus) | 209 | 332 | 8.5 | 4 | 0.0737 | 0.2211 | no | 0.13 | 0.012 | 5 |
| InternalTermination | d5 register band | modes 1+2 (protus) | 222 | 319 | 7.6 | 1 | 0.0058 | 0.0233 | YES | 0.12 | 0.011 | 2 |
| InternalTermination | d5 register band | modes 3+4 (deuterus) | 84 | 457 | 0.0 | 1 | 0.8575 | 0.8575 | no | 0.01 | 0.000 | 2 |
| InternalTermination | d5 register band | modes 5+6 (tritus) | 26 | 515 | 2.1 | 1 | 0.1513 | 0.3025 | no | 0.06 | 0.015 | 2 |
| InternalTermination | d5 register band | modes 7+8 (tetrardus) | 209 | 332 | 5.0 | 1 | 0.0256 | 0.0769 | no | 0.10 | 0.007 | 2 |
| InternalTermination | d6/d7 interval classes | modes 1+2 (protus) | 672 | 1051 | 2.3 | 3 | 0.5071 | 1 | no | 0.04 | 0.001 | 4 |
| InternalTermination | d6/d7 interval classes | modes 3+4 (deuterus) | 259 | 1464 | 4.6 | 2 | 0.0986 | 0.3946 | no | 0.05 | 0.004 | 3 |
| InternalTermination | d6/d7 interval classes | modes 5+6 (tritus) | 89 | 1634 | 0.1 | 2 | 0.9443 | 1 | no | 0.01 | 0.000 | 3 |
| InternalTermination | d6/d7 interval classes | modes 7+8 (tetrardus) | 703 | 1020 | 5.4 | 3 | 0.1423 | 0.427 | no | 0.06 | 0.002 | 4 |
| InternalTermination | d9 seam | modes 1+2 (protus) | 222 | 319 | 90.2 | 4 | <.0001 | <.0001 | YES | 0.41 | 0.125 | 5 |
| InternalTermination | d9 seam | modes 3+4 (deuterus) | 84 | 457 | 16.3 | 3 | 0.001 | 0.002 | YES | 0.17 | 0.040 | 4 |
| InternalTermination | d9 seam | modes 5+6 (tritus) | 26 | 515 | 2.0 | 3 | 0.5661 | 0.5661 | no | 0.06 | 0.015 | 4 |
| InternalTermination | d9 seam | modes 7+8 (tetrardus) | 209 | 332 | 72.3 | 4 | <.0001 | <.0001 | YES | 0.37 | 0.102 | 5 |
| InternalMelisma | d1 note count | modes 1+2 (protus) | 102 | 78 | 0.2 | 2 | 0.8953 | 0.8953 | no | 0.04 | 0.001 | 3 |
| InternalMelisma | d1 note count | modes 7+8 (tetrardus) | 46 | 134 | 2.8 | 2 | 0.2459 | 0.4917 | no | 0.12 | 0.015 | 3 |
| InternalMelisma | d2 entry window | modes 1+2 (protus) | 102 | 78 | 16.4 | 4 | 0.0025 | 0.005 | YES | 0.30 | 0.066 | 5 |
| InternalMelisma | d2 entry window | modes 7+8 (tetrardus) | 46 | 134 | 12.5 | 3 | 0.0059 | 0.0059 | YES | 0.26 | 0.060 | 4 |
| InternalMelisma | d3 exit window | modes 1+2 (protus) | 102 | 78 | 8.6 | 4 | 0.0726 | 0.0726 | no | 0.22 | 0.035 | 5 |
| InternalMelisma | d3 exit window | modes 7+8 (tetrardus) | 46 | 134 | 11.4 | 4 | 0.0224 | 0.0447 | YES | 0.25 | 0.061 | 5 |
| InternalMelisma | d4 contour | modes 1+2 (protus) | 102 | 78 | 4.2 | 3 | 0.2455 | 0.2613 | no | 0.15 | 0.017 | 4 |
| InternalMelisma | d4 contour | modes 7+8 (tetrardus) | 46 | 134 | 4.1 | 2 | 0.1306 | 0.2613 | no | 0.15 | 0.021 | 3 |
| InternalMelisma | d4 apex position | modes 1+2 (protus) | 102 | 78 | 3.0 | 2 | 0.2213 | 0.2213 | no | 0.13 | 0.012 | 3 |
| InternalMelisma | d4 apex position | modes 7+8 (tetrardus) | 46 | 134 | 3.0 | 1 | 0.0838 | 0.1677 | no | 0.13 | 0.016 | 2 |
| InternalMelisma | d5 ambitus | modes 1+2 (protus) | 102 | 78 | 2.6 | 4 | 0.6305 | 1 | no | 0.12 | 0.010 | 5 |
| InternalMelisma | d5 ambitus | modes 7+8 (tetrardus) | 46 | 134 | 2.3 | 4 | 0.6801 | 1 | no | 0.11 | 0.012 | 5 |
| InternalMelisma | d5 register band | modes 1+2 (protus) | 102 | 78 | 4.2 | 2 | 0.12 | 0.12 | no | 0.15 | 0.017 | 3 |
| InternalMelisma | d5 register band | modes 7+8 (tetrardus) | 46 | 134 | 7.1 | 2 | 0.0294 | 0.0588 | no | 0.20 | 0.039 | 3 |
| InternalMelisma | d6/d7 interval classes | modes 1+2 (protus) | 1009 | 728 | 3.6 | 4 | 0.4663 | 1 | no | 0.05 | 0.002 | 5 |
| InternalMelisma | d6/d7 interval classes | modes 3+4 (deuterus) | 126 | 1611 | 1.1 | 2 | 0.5655 | 1 | no | 0.03 | 0.002 | 3 |
| InternalMelisma | d6/d7 interval classes | modes 5+6 (tritus) | 204 | 1533 | 0.1 | 3 | 0.9935 | 1 | no | 0.01 | 0.000 | 4 |
| InternalMelisma | d6/d7 interval classes | modes 7+8 (tetrardus) | 398 | 1339 | 2.6 | 3 | 0.4601 | 1 | no | 0.04 | 0.002 | 4 |
| InternalMelisma | d9 seam | modes 1+2 (protus) | 102 | 78 | 16.2 | 4 | 0.0027 | 0.0055 | YES | 0.30 | 0.066 | 5 |
| InternalMelisma | d9 seam | modes 7+8 (tetrardus) | 46 | 134 | 2.6 | 3 | 0.4518 | 0.4518 | no | 0.12 | 0.014 | 4 |
| ChainedMelisma | d1 note count | modes 1+2 (protus) | 22 | 21 | 0.0 | 1 | 0.897 | 0.897 | no | 0.02 | 0.000 | 2 |
| ChainedMelisma | d2 entry window | modes 1+2 (protus) | 22 | 21 | 3.7 | 2 | 0.1559 | 0.1559 | no | 0.29 | 0.062 | 3 |
| ChainedMelisma | d3 exit window | modes 1+2 (protus) | 22 | 21 | 0.6 | 1 | 0.4313 | 0.4313 | no | 0.12 | 0.010 | 2 |
| ChainedMelisma | d4 contour | modes 1+2 (protus) | 22 | 21 | 0.0 | 1 | 0.8349 | 0.8349 | no | 0.03 | 0.001 | 2 |
| ChainedMelisma | d4 apex position | modes 1+2 (protus) | 22 | 21 | 0.7 | 1 | 0.3949 | 0.3949 | no | 0.13 | 0.012 | 2 |
| ChainedMelisma | d5 ambitus | modes 1+2 (protus) | 22 | 21 | 0.6 | 2 | 0.7397 | 0.7397 | no | 0.12 | 0.010 | 3 |
| ChainedMelisma | d5 register band | modes 1+2 (protus) | 22 | 21 | 5.7 | 1 | 0.017 | 0.017 | YES | 0.36 | 0.095 | 2 |
| ChainedMelisma | d6/d7 interval classes | modes 1+2 (protus) | 342 | 312 | 0.8 | 3 | 0.846 | 1 | no | 0.04 | 0.001 | 4 |
| ChainedMelisma | d6/d7 interval classes | modes 3+4 (deuterus) | 82 | 572 | 2.0 | 2 | 0.3711 | 1 | no | 0.06 | 0.005 | 3 |
| ChainedMelisma | d6/d7 interval classes | modes 5+6 (tritus) | 34 | 620 | 0.0 | 1 | 0.9577 | 1 | no | 0.00 | 0.000 | 2 |
| ChainedMelisma | d6/d7 interval classes | modes 7+8 (tetrardus) | 196 | 458 | 1.4 | 3 | 0.7132 | 1 | no | 0.05 | 0.002 | 4 |
| ChainedMelisma | d9 seam | modes 1+2 (protus) | 21 | 21 | 0.0 | 1 | 1 | 1 | no | 0.00 | 0.000 | 2 |
| Termination | d1 note count | modes 1+2 (protus) | 237 | 315 | 8.8 | 6 | 0.1851 | 0.7402 | no | 0.13 | 0.012 | 7 |
| Termination | d1 note count | modes 3+4 (deuterus) | 117 | 435 | 4.1 | 5 | 0.5345 | 1 | no | 0.09 | 0.008 | 6 |
| Termination | d1 note count | modes 5+6 (tritus) | 32 | 520 | 1.2 | 3 | 0.7593 | 1 | no | 0.05 | 0.007 | 4 |
| Termination | d1 note count | modes 7+8 (tetrardus) | 166 | 386 | 3.4 | 6 | 0.7586 | 1 | no | 0.08 | 0.005 | 7 |
| Termination | d2 entry window | modes 1+2 (protus) | 237 | 315 | 24.3 | 5 | 0.0002 | 0.0006 | YES | 0.21 | 0.033 | 6 |
| Termination | d2 entry window | modes 3+4 (deuterus) | 117 | 435 | 15.7 | 4 | 0.0035 | 0.0069 | YES | 0.17 | 0.030 | 5 |
| Termination | d2 entry window | modes 5+6 (tritus) | 32 | 520 | 1.7 | 2 | 0.4194 | 0.4194 | no | 0.06 | 0.010 | 3 |
| Termination | d2 entry window | modes 7+8 (tetrardus) | 166 | 386 | 31.0 | 4 | <.0001 | <.0001 | YES | 0.24 | 0.050 | 5 |
| Termination | d4 contour | modes 1+2 (protus) | 237 | 315 | 29.0 | 3 | <.0001 | <.0001 | YES | 0.23 | 0.039 | 4 |
| Termination | d4 contour | modes 3+4 (deuterus) | 117 | 435 | 6.1 | 3 | 0.1052 | 0.2105 | no | 0.11 | 0.012 | 4 |
| Termination | d4 contour | modes 5+6 (tritus) | 32 | 520 | 0.0 | 1 | 0.8284 | 0.8284 | no | 0.01 | 0.000 | 2 |
| Termination | d4 contour | modes 7+8 (tetrardus) | 166 | 386 | 44.6 | 3 | <.0001 | <.0001 | YES | 0.28 | 0.067 | 4 |
| Termination | d4 apex position | modes 1+2 (protus) | 155 | 178 | 2.4 | 1 | 0.1216 | 0.4865 | no | 0.08 | 0.005 | 2 |
| Termination | d4 apex position | modes 3+4 (deuterus) | 78 | 255 | 0.3 | 1 | 0.5934 | 0.5934 | no | 0.03 | 0.001 | 2 |
| Termination | d4 apex position | modes 5+6 (tritus) | 20 | 313 | 1.9 | 1 | 0.1634 | 0.4865 | no | 0.08 | 0.018 | 2 |
| Termination | d4 apex position | modes 7+8 (tetrardus) | 80 | 253 | 2.3 | 1 | 0.1309 | 0.4865 | no | 0.08 | 0.007 | 2 |
| Termination | d5 ambitus | modes 1+2 (protus) | 237 | 315 | 8.0 | 4 | 0.0899 | 0.2113 | no | 0.12 | 0.011 | 5 |
| Termination | d5 ambitus | modes 3+4 (deuterus) | 117 | 435 | 3.0 | 3 | 0.3885 | 0.3885 | no | 0.07 | 0.006 | 4 |
| Termination | d5 ambitus | modes 5+6 (tritus) | 32 | 520 | 5.3 | 2 | 0.0704 | 0.2113 | no | 0.10 | 0.032 | 3 |
| Termination | d5 ambitus | modes 7+8 (tetrardus) | 166 | 386 | 24.3 | 3 | <.0001 | <.0001 | YES | 0.21 | 0.039 | 4 |
| Termination | d5 register band | modes 1+2 (protus) | 237 | 315 | 6.2 | 1 | 0.0131 | 0.0263 | YES | 0.11 | 0.008 | 2 |
| Termination | d5 register band | modes 3+4 (deuterus) | 117 | 435 | 0.2 | 1 | 0.6395 | 0.6395 | no | 0.02 | 0.000 | 2 |
| Termination | d5 register band | modes 7+8 (tetrardus) | 166 | 386 | 10.7 | 1 | 0.0011 | 0.0032 | YES | 0.14 | 0.017 | 2 |
| Termination | d6/d7 interval classes | modes 1+2 (protus) | 940 | 1188 | 16.6 | 3 | 0.0009 | 0.0035 | YES | 0.09 | 0.006 | 4 |
| Termination | d6/d7 interval classes | modes 3+4 (deuterus) | 456 | 1672 | 2.7 | 2 | 0.2651 | 0.5302 | no | 0.04 | 0.001 | 3 |
| Termination | d6/d7 interval classes | modes 5+6 (tritus) | 143 | 1985 | 0.4 | 2 | 0.8204 | 0.8204 | no | 0.01 | 0.001 | 3 |
| Termination | d6/d7 interval classes | modes 7+8 (tetrardus) | 589 | 1539 | 15.7 | 3 | 0.0013 | 0.0039 | YES | 0.09 | 0.007 | 4 |

## Stated limits

1. The kind classification is INFERRED (limitation 7c): position, cadence
   cuts, axis share, and melisma thresholds — every rule a knob above. Rows
   carry that noise; no row is a ground truth about a kind, only about its
   classification rule.
2. The corpus population is office-shaped: no mass propers, no tracts, no
   text, no verse marks, no differentiae. Ten kinds are unmeasured for that
   reason (their table above); C2/C3 comparisons read office initia beside
   Proper-derived tables.
3. Interior cadence landings via the segmentation are the cadence table's own
   targets (final or tenor), so the Mediatio exit column is the tenor by
   construction and the InternalTermination row's is the final by definition
   (C6, closed by ruling); the interior-mark sample is small (known-mode BD
   only) and reads STATEMENT closes.
4. Mode cells are uneven; rows under 30 units and test cells under
   20 observations land nothing of their own. Mode-0 melodies (the
   Alleluias among them) ride the final-equals-last-note assumption and stay
   out of every test.
5. Pitch only — Volpiano carries no rhythm (plan limitation 4c).
6. d8's formula concentration is a proxy (shape frequency), not a formula
   identification; d7's mode test rides the Unison bin of d6.
7. Tenor units and the Initium unit MERGE consecutive morphemes, so their
   note counts describe recitation stretches and whole opening spans; every
   other kind's counts describe single morphemes (or one syllable, for the
   melisma units).
8. Nothing here changed a default; his review of this report is the gate
   (Phase 2 builds only on ruled rows).
