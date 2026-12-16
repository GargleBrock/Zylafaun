# Cadential-figure placement in the Cantus corpus

Measured 2026-09-04 (his 3a order on the seed-666 audit: "Do a probe to see
what the corpus does"), over the 658 mode-known chants (full-volpiano corpus,
2,132 entries). This report feeds two open designs: the ornament DURATION
treatment (why elaboration-inserted tones do or do not need quick values) and
2b(ii), the corpus-shaped insertion-site distribution for the cell elaborator.

## Definitions ([DESIGNER] choices, matching the D280 probes)

- **word** — notes between Word/Phrase accent marks; **cadential** = the
  phrase-final or chant-final word (mid-phrase cadences are not marked in
  volpiano; phrase-final words are the honest proxy).
- **collapsed stream** — adjacent equal degrees merged to one sounding.
- **figure** — a maximal two-pitch alternation segment on the collapsed word
  stream, X-Y-X or deeper (the returning-neighbor shape the cell elaborator
  inserts).
- **within one syllable** — every raw note of the figure's span after its
  first opens with a Smooth (intra-syllable) accent: the whole figure is one
  syllable's melisma.

## The numbers (664 cadential words; 606 figures)

| measure | value |
|---|---|
| words carrying a figure | 54.8% (the D280 target share, re-confirmed) |
| figure size | depth 3: 89.4% · depth 4: 9.4% · depth 5+: 1.2% |
| direction | lower-neighbor 56.4% · upper 43.6% (the D280 knob's 0.56) |
| figure END distance to the word final | 0 (ends ON the final): 35.3% · 1: 15.2% · 2: 9.7% · 3: 7.3% · 4+: 32.5% |
| figure starts on the word's FIRST sounding | 29.9% |
| anchored pitch X | the mode final 39.3% · the tenor 7.8% · other degrees 53.0% |
| wholly within ONE syllable | 39.4% (spanning syllables: 60.6%) |

## What the numbers say, plainly

1. **A figure touching the cadential landing is normal corpus practice** —
   35.3% of figures end on the word's final sounding, the single largest
   position class. The seed-666 elaborations that close E-D-E-D are therefore
   positionally corpus-plausible; position is not what made them read as
   non-ornaments.
2. **The corpus's cadential figures are mostly NOT one-syllable melismas.**
   Only 39.4% sit inside a single syllable; 60.6% span syllable boundaries,
   which in chant delivery means syllable-paced (full-length) tones. The
   pitch-only corpus therefore does NOT establish that cadential figures are
   sung quick: on the closest available proxy, the majority are not. If the
   inserted ornaments are to take shorter values than the tones around them,
   that is a design choice of HIS, not a corpus fact — the corpus supports at
   most a MINORITY-share quick delivery (about four figures in ten).
3. **The simple X-Y-X dominates** (89.4%); deeper cycling is rare and capped
   at what D280/D279-2nd already enforce.
4. **The anchored pitch is the mode final in 39.3% of figures** and some
   other degree in 53.0%; the tenor anchors only 7.8% of cadential-word
   figures (tenor figures live in recitation words, measured separately by
   the D279 probes).

## LIMITATIONS

- Volpiano is pitch-only: no durations exist to measure — syllable membership
  is a delivery proxy, not a measured pace (the D278 limitation again).
- The cadential proxy is phrase-final words; mid-phrase Mediatio cadences are
  invisible to it.
- Word segmentation and the figure definition are [DESIGNER] choices carried
  over from the D280 probes so the numbers stay comparable.

Regenerate: `dotnet run` on the FigurePlacementProbe scratchpad project (the
source is reproduced from this report's definitions in a few dozen lines; the
probe reads `Zylafaun.DataAnalytics.Analysis.CorpusAnalyzer.ExtractAllChants()`).
