using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Zylafaun.DataAnalytics.Analysis;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Services.Generators.GregorianChant.Dynamics;

/// <summary>
/// Identifies a contiguous slice of <see cref="UnitAccentData.Flat"/>
/// belonging to a single <see cref="ChantSchematic"/>. The wiring step that
/// applies velocities to surface events uses these spans to split a unit-wide
/// velocity array back into per-schematic chunks, keyed by
/// <see cref="ChantSchematic.SchematicId"/> (which matches
/// <see cref="ProgenitorLink.SchematicId"/>).
/// </summary>
public readonly record struct SchematicSpan(
    Guid SchematicId,
    int StartIndex,
    int Length);

/// <summary>
/// Output bundle produced by <see cref="ChantNoteAccentDataBuilder"/> — a flat,
/// unit-wide accent-data array plus per-schematic spans that let downstream
/// consumers recover word/schematic boundaries after the interpreter has
/// produced its flat velocity output.
/// </summary>
public sealed record UnitAccentData(
    ImmutableArray<ChantNoteAccentData> Flat,
    ImmutableArray<SchematicSpan> Spans);

/// <summary>
/// Translates a <see cref="Services.Generators.GregorianChant.ChantMelodyGenerator.ChantUnitResult"/>
/// into a flat per-note <see cref="ChantNoteAccentData"/> array suitable for
/// <see cref="IDynamicInterpreter"/> consumption. Stays in diatonic-degree
/// space — pitches are absolute letter-name indices matching
/// <see cref="VolpianoParser"/> conventions, never MIDI semitones.
///
/// <para><b>Fallback behavior:</b> the current
/// <see cref="ChantWordProjectionEngine"/> does not populate per-syllable flags
/// (<see cref="ChantNoteFlags.StartOfSyllable"/> /
/// <see cref="ChantNoteFlags.StartOfPhrase"/>). When those flags are absent
/// for the entire unit, the builder falls back to: syllable boundaries =
/// word boundaries; phrase boundaries derived from
/// <see cref="ChantMelodyGenerator.ChantUnitResult.PhraseStartIndices"/> (or
/// "the whole unit = one phrase" when phrase indices are also unset).
/// Once the projector emits per-syllable flags, the builder will honour them
/// without further changes.</para>
/// </summary>
public static class ChantNoteAccentDataBuilder
{
    /// <summary>
    /// Build accent data for one chant unit.
    /// </summary>
    public static UnitAccentData BuildForUnit(ChantMelodyGenerator.ChantUnitResult unit)
    {
        ArgumentNullException.ThrowIfNull(unit);

        int mode = unit.Mode;
        int modalFinal = VolpianoParser.GetModalFinalPitch(mode);
        int modalTenor = VolpianoParser.GetModalTenorPitch(mode);

        // ── Decide phrase windows over the word list ─────────────────────
        var phraseWordRanges = ComputePhraseWordRanges(unit);

        // ── Decide whether per-syllable / per-phrase flags are honoured ──
        bool anySyllableFlags = false;
        bool anyPhraseFlags = false;
        foreach (var word in unit.Words)
        {
            if (word.Schematic.NoteFlags.IsDefaultOrEmpty) continue;
            foreach (var f in word.Schematic.NoteFlags)
            {
                if ((f & ChantNoteFlags.StartOfSyllable) != 0) anySyllableFlags = true;
                if ((f & ChantNoteFlags.StartOfPhrase) != 0)   anyPhraseFlags = true;
            }
        }

        // ── Walk words, accumulate per-note records and per-word spans ───
        var flat = ImmutableArray.CreateBuilder<ChantNoteAccentData>();
        var spans = ImmutableArray.CreateBuilder<SchematicSpan>(unit.Words.Count);

        // First pass: determine global syllable boundaries.
        // syllableStartGlobal[k] = global note index where the k-th syllable starts.
        // For the fallback path, syllable = word; one syllable per word's note count.
        var syllableStartGlobal = new List<int>();

        // Per-word EXPANDED flags (strophic tails carry StartOfNeume only), so every sweep
        // reads by the emitted-sounding index. Equals the schematic's own flags when no
        // repercussion count exceeds 1 — the accent data then has one record per emitted
        // note and the per-SchematicId velocity spans line up with the surface.
        var wordExpandedFlags = new List<ImmutableArray<ChantNoteFlags>>(unit.Words.Count);

        // Walk to fill flat (without syllable position fields yet); then patch in a second sweep.
        int globalIdx = 0;
        for (int w = 0; w < unit.Words.Count; w++)
        {
            var schematic = unit.Words[w].Schematic;
            int wordStart = globalIdx;

            // Repercussion mirror: expand this word's degrees/flags exactly as
            // SchematicProcessor does, so there is one accent record per emitted sounding.
            var wordDegrees = schematic.Degrees;
            var wordFlags = schematic.NoteFlags;
            if (RepercussionExpansion.HasExpansion(schematic.RepercussionCounts))
            {
                var (sIdx, subIdx) = RepercussionExpansion.BuildIndexMaps(
                    schematic.RepercussionCounts, schematic.Degrees.Length);
                wordDegrees = [.. RepercussionExpansion.ExpandValues(schematic.Degrees, sIdx)];
                if (!schematic.NoteFlags.IsDefaultOrEmpty)
                    wordFlags = [.. RepercussionExpansion.ExpandFlags(schematic.NoteFlags, sIdx, subIdx)];
            }
            wordExpandedFlags.Add(wordFlags);
            int wordLen = wordDegrees.Length;

            // Determine phrase membership for this word.
            (int phraseFirstWord, int phraseLastWord) = PhraseBoundsOf(phraseWordRanges, w);
            bool isFirstWordOfPhrase = w == phraseFirstWord;
            bool isLastWordOfPhrase = w == phraseLastWord;

            // Within-word syllable boundary determination.
            // honoured: use StartOfSyllable flag.
            // fallback: treat word as a single syllable.
            for (int i = 0; i < wordLen; i++)
            {
                var flags = wordFlags.IsDefaultOrEmpty
                    ? ChantNoteFlags.None
                    : wordFlags[i];

                bool isFirstOfSyllable;
                if (anySyllableFlags)
                    isFirstOfSyllable = (flags & ChantNoteFlags.StartOfSyllable) != 0;
                else
                    isFirstOfSyllable = i == 0;       // syllable = word

                if (isFirstOfSyllable)
                    syllableStartGlobal.Add(globalIdx + i);

                bool isFirstOfWord = (flags & ChantNoteFlags.StartOfWord) != 0 || i == 0;

                bool isFirstOfPhrase;
                if (anyPhraseFlags)
                    isFirstOfPhrase = (flags & ChantNoteFlags.StartOfPhrase) != 0;
                else
                    isFirstOfPhrase = isFirstWordOfPhrase && i == 0;

                bool isLiquescent = (flags & ChantNoteFlags.Liquescent) != 0;
                bool isMajorDivisio = (flags & ChantNoteFlags.CadenceFinal) != 0;

                int absoluteDegree = modalFinal + wordDegrees[i];

                flat.Add(new ChantNoteAccentData
                {
                    NoteIndex = globalIdx + i,
                    Pitch = absoluteDegree,
                    IsFirstNoteOfSyllable = isFirstOfSyllable,
                    IsFirstNoteOfWord = isFirstOfWord,
                    IsFirstNoteOfPhrase = isFirstOfPhrase,
                    IsLiquescent = isLiquescent,
                    IsAtMajorDivisio = isMajorDivisio,
                    ModalFinalPitch = modalFinal,
                    ModalTenorPitch = modalTenor,
                    // The remaining fields are filled in the second sweep:
                    NeumePositionIndex = 0,
                    NeumeGroupSize = 0,
                    IsLastNoteOfSyllable = false,
                    IsAtSyllableBoundary = false,
                    IsAtWordBoundary = false,
                    IsAtPhraseBoundary = false,
                    IsTonicAccentSyllable = false,
                    PhraseNoteIndex = 0,
                    PhraseTotalNotes = 0,
                });
            }

            spans.Add(new SchematicSpan(schematic.SchematicId, wordStart, wordLen));
            globalIdx += wordLen;
        }

        int total = flat.Count;

        // ── Second sweep: syllable position + size + last-of-syllable ────
        for (int s = 0; s < syllableStartGlobal.Count; s++)
        {
            int sStart = syllableStartGlobal[s];
            int sEnd = (s + 1 < syllableStartGlobal.Count)
                ? syllableStartGlobal[s + 1] - 1
                : total - 1;
            int sSize = sEnd - sStart + 1;

            for (int j = sStart; j <= sEnd; j++)
            {
                flat[j] = flat[j] with
                {
                    NeumePositionIndex = j - sStart,
                    NeumeGroupSize = sSize,
                    IsLastNoteOfSyllable = j == sEnd,
                    IsAtSyllableBoundary = j == sEnd,
                };
            }
        }

        // ── Third sweep: word boundary + tonic propagation ───────────────
        // IsTonicAccentSyllable: the AccentWord flag is set on a syllable's
        // first note; mark every note in that syllable as tonic.
        int spanCursor = 0;
        foreach (var span in spans)
        {
            int wStart = span.StartIndex;
            int wEnd = span.StartIndex + span.Length - 1;

            // IsAtWordBoundary on the last note of each word.
            flat[wEnd] = flat[wEnd] with { IsAtWordBoundary = true };

            // Read AccentWord flags off this word's EXPANDED flags (strophic tails carry
            // StartOfNeume only, so a tail never opens a syllable — the tonic RANGE below
            // still sweeps over it, keeping a strophicus on an accented syllable tonic).
            var wordFlags = wordExpandedFlags[spanCursor];
            spanCursor++;

            if (wordFlags.IsDefaultOrEmpty) continue;

            // Walk syllables inside this word; for each one whose first note
            // has AccentWord, mark every note in that syllable as tonic.
            for (int i = 0; i < span.Length; i++)
            {
                bool isFirstOfSyllable = anySyllableFlags
                    ? i == 0 || (wordFlags[i] & ChantNoteFlags.StartOfSyllable) != 0
                    : i == 0;

                if (!isFirstOfSyllable) continue;

                // Find this syllable's last note within the word.
                int sLocalEnd = span.Length - 1;
                if (anySyllableFlags)
                {
                    for (int k = i + 1; k < span.Length; k++)
                    {
                        if ((wordFlags[k] & ChantNoteFlags.StartOfSyllable) != 0)
                        {
                            sLocalEnd = k - 1;
                            break;
                        }
                    }
                }

                bool tonic = (wordFlags[i] & ChantNoteFlags.AccentWord) != 0;
                if (tonic)
                {
                    for (int k = i; k <= sLocalEnd; k++)
                    {
                        int gIdx = wStart + k;
                        flat[gIdx] = flat[gIdx] with { IsTonicAccentSyllable = true };
                    }
                }
            }
        }

        // ── Fourth sweep: phrase boundary + per-phrase index/total ───────
        // Walk phrase ranges (in word indices) and mark the global note span.
        foreach (var (pFirstWord, pLastWord) in phraseWordRanges)
        {
            int pStartGlobal = spans[pFirstWord].StartIndex;
            int pEndGlobal = spans[pLastWord].StartIndex + spans[pLastWord].Length - 1;
            int pTotal = pEndGlobal - pStartGlobal + 1;

            // Last note of phrase carries IsAtPhraseBoundary.
            flat[pEndGlobal] = flat[pEndGlobal] with { IsAtPhraseBoundary = true };

            for (int j = pStartGlobal; j <= pEndGlobal; j++)
            {
                flat[j] = flat[j] with
                {
                    PhraseNoteIndex = j - pStartGlobal,
                    PhraseTotalNotes = pTotal,
                };
            }
        }

        return new UnitAccentData(flat.ToImmutable(), spans.ToImmutable());
    }

    /// <summary>
    /// Returns the (firstWord, lastWord) range that contains <paramref name="wordIndex"/>.
    /// </summary>
    private static (int first, int last) PhraseBoundsOf(
        IReadOnlyList<(int first, int last)> ranges, int wordIndex)
    {
        foreach (var r in ranges)
            if (wordIndex >= r.first && wordIndex <= r.last) return r;
        return (0, 0);
    }

    /// <summary>
    /// Derives phrase word-ranges from <see cref="ChantMelodyGenerator.ChantUnitResult.PhraseStartIndices"/>.
    /// When null, the whole unit is treated as a single phrase.
    /// </summary>
    private static List<(int first, int last)> ComputePhraseWordRanges(
        ChantMelodyGenerator.ChantUnitResult unit)
    {
        var ranges = new List<(int first, int last)>();
        int totalWords = unit.Words.Count;
        if (totalWords == 0) return ranges;

        if (unit.PhraseStartIndices is null || unit.PhraseStartIndices.Count == 0)
        {
            ranges.Add((0, totalWords - 1));
            return ranges;
        }

        var starts = unit.PhraseStartIndices;
        for (int p = 0; p < starts.Count; p++)
        {
            int first = starts[p];
            int last = (p + 1 < starts.Count) ? starts[p + 1] - 1 : totalWords - 1;
            if (last < first) continue;
            ranges.Add((first, last));
        }
        return ranges;
    }
}
