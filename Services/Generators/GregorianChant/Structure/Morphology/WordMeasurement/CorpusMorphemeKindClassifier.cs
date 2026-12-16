using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

/// <summary>
/// One classified corpus unit — the corpus's evidence for one studio WORD: a
/// single morpheme (or the merged Initium unit, a merged recitation run of
/// morphemes, or a terminal-melisma syllable) carrying the
/// <see cref="MelodicSegmentKind"/> the classification rules assign it.
/// Indices point into the melody's <c>RelativeSteps</c> (re-based for mode 0).
/// <para><c>Interior</c> is true for a Termination unit INTERIOR to its melody:
/// an interior cadence-matched morpheme that lands on the final — the close of
/// a verse, stanza or Benedicamus statement, not a Mediatio (D294 eleventh
/// amendment, 2026-10-18). The report renders those as the InternalTermination
/// row; the studio kind stays <see cref="MelodicSegmentKind.Termination"/>.</para>
/// <para>The melisma kinds are OVERLAYS on the word units, not words (D294
/// twentieth to twenty-second amendments, 2026-10-19): an InternalMelisma unit
/// is one syllable's notes, a ChainedMelisma unit is a run of melismatic
/// syllables (<c>ChainPosition</c> set; the report renders it as the
/// ChainedMelisma row), and the words carrying them keep their own kinds.</para>
/// </summary>
public sealed record ClassifiedWordUnit(
    MelodicSegmentKind Kind,
    ImmutableArray<int> NoteIndices,
    int SyllableCount,
    int MaxSyllableMelisma,
    int? NextNoteIndex,
    bool Interior = false,
    MelismaChainPosition? ChainPosition = null);

/// <summary>
/// Where a ChainedMelisma stands in its melody (D294 sixteenth amendment): a
/// chain is measured in every position and tagged, so the Cauda and Alleluia
/// dockets can decide how a terminal chain relates to their kinds.
/// </summary>
public enum MelismaChainPosition
{
    /// <summary>Wholly before the melody's last word.</summary>
    Interior,
    /// <summary>Reaches into the melody's last word but not its last syllable.</summary>
    InLastWord,
    /// <summary>Its last syllable is the melody's last syllable.</summary>
    EndsMelody
}

/// <summary>
/// One below-axis dip inside a Tenor unit — the C5 flexa observable.
/// Depth is in diatonic degrees below the recitation axis; semitone depth is
/// carried for known modes only (per <see cref="ModalContract.DegreeToSemitone"/>,
/// so B is natural where the contract says so — the B♭ caveat is stated in the
/// report).
/// </summary>
public sealed record FlexaFigure(
    int DepthDegrees,
    int? DepthSemitones,
    int LengthNotes,
    bool Returns,
    bool FlexaEligible);

/// <summary>One melody's classification result.</summary>
public sealed record ClassifiedMelody(
    CantusChantRecord Melody,
    int Axis,
    ImmutableArray<ClassifiedWordUnit> Units,
    ImmutableArray<FlexaFigure> FlexaFigures,
    int MorphemeCount,
    bool PositionallyClassified);

/// <summary>
/// The [DESIGNER] classification of corpus morphemes into the studio's
/// word-kind vocabulary — the inferred mapping ISS-226 limitation 7c names.
/// Every rule is a knob on <see cref="WordMorphologyMeasurementOptions"/> and
/// is restated in the rendered report so the classification noise is
/// inspectable.
///
/// <para>The rules, in priority order (position and cadence outrank texture):
/// the melody's leading morphemes up to the first tenor contact merge into
/// ONE Initium unit (InitiumUnitExtendsToTenorContact; when off, the first
/// morpheme alone); its last morpheme is Termination; an interior
/// morpheme ending a cadence-matched interior phrase (the D232 segmenter) is
/// Mediatio when it lands OFF the final and an interior Termination
/// (<c>Interior = true</c>, the InternalTermination row) when it lands ON the
/// final (D294 eleventh amendment); maximal runs of consecutive recitational interior morphemes
/// merge into Tenor units; every other interior morpheme is Body. The melisma
/// kinds are overlays measured on top of those words (InternalMelisma per
/// syllable, ChainedMelisma per run of syllables). The final morpheme's last syllable, when melismatic, is
/// additionally a terminal-melisma unit — TerminalMelismaAppendage for the
/// Alleluia genre, Cauda elsewhere — overlapping the Termination morpheme, as
/// the report states.</para>
/// </summary>
public static class CorpusMorphemeKindClassifier
{
    public static ClassifiedMelody Classify(
        CantusChantRecord melody,
        WordMorphologyMeasurementOptions options,
        CorpusMeasurementOptions segmentationOptions,
        CadenceDetectionTable cadenceTable)
    {
        if (melody is null) throw new ArgumentNullException(nameof(melody));
        if (options is null) throw new ArgumentNullException(nameof(options));

        var degrees = melody.DegreesFromFinal;
        int axis = MeasurementReferenceDegrees.RecitationAxisOf(melody);
        var morphemes = CorpusMorphemeTokenizer.MorphemesOf(melody);
        var units = ImmutableArray.CreateBuilder<ClassifiedWordUnit>();
        var flexae = ImmutableArray.CreateBuilder<FlexaFigure>();

        bool positional = morphemes.Count >= options.MinMorphemesForPositionalRoles;

        if (positional)
        {
            // Interior cadence ends from the D232 phrase segmentation: the
            // last note index of every non-final span cut by a cadence match.
            var interiorCadenceEnds = new HashSet<int>();
            var spans = MorphologyCorpusPhraseSegmenter.Segment(melody, segmentationOptions, cadenceTable);
            for (int s = 0; s < spans.Count - 1; s++)
            {
                if (spans[s].CutKind == CorpusPhraseCutKind.CadenceMatch && spans[s].NoteIndices.Length > 0)
                    interiorCadenceEnds.Add(spans[s].NoteIndices[^1]);
            }

            // Provisional per-morpheme roles.
            var roles = new MelodicSegmentKind?[morphemes.Count];
            roles[0] = MelodicSegmentKind.Initium;
            roles[^1] = MelodicSegmentKind.Termination;

            // D294 eleventh amendment (2026-10-18): an interior cadence-matched
            // morpheme landing ON THE FINAL is an interior Termination — the
            // close of a verse, stanza or statement — not a Mediatio. A
            // Mediatio never lands on the final.
            var interiorTermination = new bool[morphemes.Count];
            for (int w = 1; w < morphemes.Count - 1; w++)
            {
                if (!interiorCadenceEnds.Contains(morphemes[w].LastNoteIndex)) continue;
                if (degrees[morphemes[w].LastNoteIndex] == 0)
                {
                    roles[w] = MelodicSegmentKind.Termination;
                    interiorTermination[w] = true;
                }
                else
                {
                    roles[w] = MelodicSegmentKind.Mediatio;
                }
            }

            // Recitational interior morphemes, merged into Tenor units.
            bool[] recitational = new bool[morphemes.Count];
            for (int w = 1; w < morphemes.Count - 1; w++)
            {
                if (roles[w] is not null) continue;
                int onAxis = morphemes[w].NoteIndices.Count(i => degrees[i] == axis);
                recitational[w] = morphemes[w].NoteCount > 0
                    && (double)onAxis / morphemes[w].NoteCount >= options.TenorMorphemeAxisShare;
            }

            int run = 1;
            while (run < morphemes.Count - 1)
            {
                if (!recitational[run] || roles[run] is not null) { run++; continue; }
                int end = run;
                while (end + 1 < morphemes.Count - 1 && recitational[end + 1] && roles[end + 1] is null) end++;
                int totalNotes = 0;
                for (int w = run; w <= end; w++) totalNotes += morphemes[w].NoteCount;
                if (totalNotes >= options.TenorUnitMinNotes)
                {
                    for (int w = run; w <= end; w++) roles[w] = MelodicSegmentKind.Tenor;
                    EmitMergedUnit(units, morphemes, run, end, MelodicSegmentKind.Tenor, degrees, options);
                    EmitFlexaFigures(flexae, morphemes, run, end, degrees, axis, melody.Mode, options);
                }
                run = end + 1;
            }

            // The Initium unit's extension (D294 second amendment, his 2b):
            // the studio's initium is the whole opening span, not the first
            // text word, so the Initium unit extends over the leading
            // morphemes up to the first tenor contact. initiumEnd is the
            // smallest of: the morpheme holding the melody's first note on
            // the recitation axis (0 when the axis is never touched); one
            // before the first interior morpheme already carrying a role
            // (Tenor, Mediatio or an interior Termination); one before the
            // Termination morpheme.
            int initiumEnd = 0;
            if (options.InitiumUnitExtendsToTenorContact)
            {
                int contactMorpheme = -1;
                for (int m = 0; m < morphemes.Count && contactMorpheme < 0; m++)
                {
                    foreach (int i in morphemes[m].NoteIndices)
                    {
                        if (degrees[i] == axis) { contactMorpheme = m; break; }
                    }
                }
                initiumEnd = Math.Max(0, contactMorpheme);
                for (int w = 1; w < morphemes.Count - 1; w++)
                {
                    if (roles[w] is not null)
                    {
                        initiumEnd = Math.Min(initiumEnd, w - 1);
                        break;
                    }
                }
                initiumEnd = Math.Max(0, Math.Min(initiumEnd, morphemes.Count - 2));
                for (int w = 1; w <= initiumEnd; w++) roles[w] = MelodicSegmentKind.Initium;
            }
            EmitMergedUnit(units, morphemes, 0, initiumEnd, MelodicSegmentKind.Initium, degrees, options);

            // Remaining interior morphemes are Body. A melisma does not change
            // a word's kind: it is measured as an overlay below (D294
            // twenty-second amendment).
            for (int w = initiumEnd + 1; w < morphemes.Count - 1; w++)
            {
                if (roles[w] is not null) continue;
                roles[w] = MelodicSegmentKind.Body;
            }

            // Emit the single-morpheme units in order (Tenor units and the
            // Initium unit were emitted merged above).
            for (int w = initiumEnd + 1; w < morphemes.Count; w++)
            {
                if (roles[w] == MelodicSegmentKind.Tenor) continue;
                EmitMergedUnit(units, morphemes, w, w, roles[w]!.Value, degrees, options,
                    interior: interiorTermination[w]);
            }
        }

        // The terminal-melisma observable stands whether or not positions are
        // readable: the final morpheme's final syllable.
        if (morphemes.Count > 0)
        {
            var lastMorpheme = morphemes[^1];
            var lastSyllable = lastMorpheme.Syllables[^1];
            if (lastSyllable.Length >= options.TerminalMelismaMinSyllableNotes)
            {
                var kind = CantusGenreLookup.Parse(melody.Genre) == CantusGenre.Alleluia
                    ? MelodicSegmentKind.TerminalMelismaAppendage
                    : MelodicSegmentKind.Cauda;
                units.Add(new ClassifiedWordUnit(
                    kind,
                    lastSyllable,
                    SyllableCount: 1,
                    MaxSyllableMelisma: lastSyllable.Length,
                    NextNoteIndex: null));
            }
        }

        EmitMelismaOverlays(units, morphemes, options);

        return new ClassifiedMelody(
            melody, axis, units.ToImmutable(), flexae.ToImmutable(),
            morphemes.Count, positional);
    }

    private static void EmitMergedUnit(
        ImmutableArray<ClassifiedWordUnit>.Builder units,
        IReadOnlyList<CorpusMorphemeSpan> morphemes,
        int firstMorpheme,
        int lastMorpheme,
        MelodicSegmentKind kind,
        ImmutableArray<int> degrees,
        WordMorphologyMeasurementOptions options,
        bool interior = false)
    {
        var notes = ImmutableArray.CreateBuilder<int>();
        int syllables = 0, maxMelisma = 0;
        for (int w = firstMorpheme; w <= lastMorpheme; w++)
        {
            notes.AddRange(morphemes[w].NoteIndices);
            syllables += morphemes[w].Syllables.Length;
            maxMelisma = Math.Max(maxMelisma, MaxSyllableMelismaOf(morphemes[w]));
        }
        int? next = lastMorpheme + 1 < morphemes.Count ? morphemes[lastMorpheme + 1].FirstNoteIndex : null;
        units.Add(new ClassifiedWordUnit(kind, notes.ToImmutable(), syllables, maxMelisma, next, interior));
    }

    /// <summary>
    /// The melisma overlays (D294 fifteenth to twenty-second amendments,
    /// 2026-10-19), emitted for every melody whatever its positional reading,
    /// as the terminal-melisma observable is. InternalMelisma: each syllable of
    /// at least InternalMelismaMinSyllableNotes notes except the melody's last
    /// syllable (the terminal-melisma kinds' own). ChainedMelisma: each maximal
    /// run of at least ChainedMelismaMinSyllables consecutive syllables of at
    /// least ChainedMelismaMinSyllableNotes notes, word boundaries ignored,
    /// tagged with its position.
    /// </summary>
    private static void EmitMelismaOverlays(
        ImmutableArray<ClassifiedWordUnit>.Builder units,
        IReadOnlyList<CorpusMorphemeSpan> morphemes,
        WordMorphologyMeasurementOptions options)
    {
        var syllables = new List<(ImmutableArray<int> Notes, int Morpheme)>();
        for (int w = 0; w < morphemes.Count; w++)
            foreach (var s in morphemes[w].Syllables)
                if (s.Length > 0) syllables.Add((s, w));
        if (syllables.Count == 0) return;

        int lastMorpheme = morphemes.Count - 1;
        int? NextNoteAfter(int syllable)
            => syllable + 1 < syllables.Count ? syllables[syllable + 1].Notes[0] : null;

        for (int s = 0; s < syllables.Count - 1; s++)
        {
            var notes = syllables[s].Notes;
            if (notes.Length < options.InternalMelismaMinSyllableNotes) continue;
            units.Add(new ClassifiedWordUnit(
                MelodicSegmentKind.InternalMelisma, notes,
                SyllableCount: 1, MaxSyllableMelisma: notes.Length,
                NextNoteIndex: NextNoteAfter(s)));
        }

        int i = 0;
        while (i < syllables.Count)
        {
            if (syllables[i].Notes.Length < options.ChainedMelismaMinSyllableNotes) { i++; continue; }
            int j = i;
            while (j + 1 < syllables.Count
                && syllables[j + 1].Notes.Length >= options.ChainedMelismaMinSyllableNotes) j++;
            int count = j - i + 1;
            if (count >= options.ChainedMelismaMinSyllables)
            {
                var notes = ImmutableArray.CreateBuilder<int>();
                int longest = 0;
                for (int k = i; k <= j; k++)
                {
                    notes.AddRange(syllables[k].Notes);
                    longest = Math.Max(longest, syllables[k].Notes.Length);
                }
                var position = j == syllables.Count - 1 ? MelismaChainPosition.EndsMelody
                    : syllables[j].Morpheme == lastMorpheme ? MelismaChainPosition.InLastWord
                    : MelismaChainPosition.Interior;
                units.Add(new ClassifiedWordUnit(
                    MelodicSegmentKind.InternalMelisma, notes.ToImmutable(),
                    SyllableCount: count, MaxSyllableMelisma: longest,
                    NextNoteIndex: NextNoteAfter(j), ChainPosition: position));
            }
            i = j + 1;
        }
    }

    private static int MaxSyllableMelismaOf(CorpusMorphemeSpan morpheme)
        => morpheme.Syllables.Max(s => s.Length);

    /// <summary>
    /// Below-axis dips inside one Tenor unit. A dip is a maximal contiguous
    /// run of notes strictly below the axis that DEPARTS from the axis (an
    /// axis note precedes it inside the unit); it RETURNS when an axis note
    /// follows it inside the unit.
    /// </summary>
    private static void EmitFlexaFigures(
        ImmutableArray<FlexaFigure>.Builder flexae,
        IReadOnlyList<CorpusMorphemeSpan> morphemes,
        int firstMorpheme,
        int lastMorpheme,
        ImmutableArray<int> degrees,
        int axis,
        int mode,
        WordMorphologyMeasurementOptions options)
    {
        var unitNotes = new List<int>();
        for (int w = firstMorpheme; w <= lastMorpheme; w++) unitNotes.AddRange(morphemes[w].NoteIndices);

        bool axisSeen = false;
        int i = 0;
        while (i < unitNotes.Count)
        {
            int d = degrees[unitNotes[i]];
            if (d == axis) { axisSeen = true; i++; continue; }
            if (d > axis || !axisSeen) { i++; continue; }

            int start = i;
            int min = d;
            while (i < unitNotes.Count && degrees[unitNotes[i]] < axis)
            {
                min = Math.Min(min, degrees[unitNotes[i]]);
                i++;
            }
            bool returns = false;
            for (int j = i; j < unitNotes.Count; j++)
            {
                if (degrees[unitNotes[j]] == axis) { returns = true; break; }
            }

            int depth = axis - min;
            int? depthSemitones = null;
            if (mode is >= 1 and <= 8)
            {
                var contract = ModalContract.Get(mode);
                depthSemitones = contract.DegreeToSemitone(axis) - contract.DegreeToSemitone(axis - depth);
            }
            flexae.Add(new FlexaFigure(
                depth, depthSemitones, i - start, returns,
                FlexaEligible: depth <= options.FlexaMaxDipDegrees));
        }
    }
}
