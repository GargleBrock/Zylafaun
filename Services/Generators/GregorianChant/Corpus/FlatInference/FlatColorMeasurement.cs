using System;
using System.Linq;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference;

/// <summary>
/// The shared modal-color count for one corpus melody (ISS-190/191): B notes at
/// any octave, the transcriber-marked flats among them, and — among the UNMARKED
/// B's only — those the D233-consumable inference class (Strong) flags. Taken on
/// a FRESH parse of the raw string at the stored mode, so pitch identity is
/// exact regardless of any degree re-basing a caller carries. An undecided B is
/// NOT B♮.
/// </summary>
public static class FlatColorMeasurement
{
    public static (int BNotes, int MarkedFlats, int InferredFlats) Measure(
        CantusMelodyEntry melody, FlatInferenceOptions? options = null)
    {
        if (melody is null) throw new ArgumentNullException(nameof(melody));
        if (string.IsNullOrWhiteSpace(melody.Raw)) return (0, 0, 0);

        var reference = CantusMelodyParser.Parse(
            melody.MelodyId, melody.Mode, melody.Raw, melody.Genre);
        var marked = CantusMelodyParser.FlattedNoteIndices(melody.Raw).ToHashSet();

        int inferred = 0, bNotes = 0;
        foreach (var b in FlatInferenceEngine.Infer(reference, options))
        {
            bNotes++;
            if (!marked.Contains(b.NoteIndex) && b.Class.CountsAsInferredFlat())
                inferred++;
        }
        return (bNotes, marked.Count, inferred);
    }

    /// <summary>
    /// D235(1): the per-note stored color for one corpus melody — the array a
    /// corpus carrier slices from when its material is copied into generation.
    /// One <see cref="StoredFlatClass"/> per note of the FRESH parse of
    /// <c>Raw</c>, index-aligned with the parse's note order: MarkedFlat where
    /// the transcriber wrote the flat (to its staff line's end, D575), InferredFlat where the
    /// D233-consumable class (Strong) reaches an unmarked B, Undecided for any
    /// other B, None for every non-B note. Callers slicing against a stored
    /// degree array MUST verify the lengths agree first (the four recovered
    /// punctuated-clef entries hold empty stored snapshots against a non-empty
    /// fresh parse until the corpus is regenerated) and carry no color on a
    /// mismatch — absent evidence, never misaligned evidence.
    /// </summary>
    public static System.Collections.Immutable.ImmutableArray<StoredFlatClass> ClassesOf(
        CantusMelodyEntry melody, FlatInferenceOptions? options = null)
    {
        if (melody is null) throw new ArgumentNullException(nameof(melody));
        if (string.IsNullOrWhiteSpace(melody.Raw))
            return System.Collections.Immutable.ImmutableArray<StoredFlatClass>.Empty;

        var reference = CantusMelodyParser.Parse(
            melody.MelodyId, melody.Mode, melody.Raw, melody.Genre);
        if (reference.RelativeSteps.IsDefaultOrEmpty)
            return System.Collections.Immutable.ImmutableArray<StoredFlatClass>.Empty;

        var classes = new StoredFlatClass[reference.RelativeSteps.Length];
        foreach (int idx in CantusMelodyParser.FlattedNoteIndices(melody.Raw))
            if (idx >= 0 && idx < classes.Length)
                classes[idx] = StoredFlatClass.MarkedFlat;

        foreach (var b in FlatInferenceEngine.Infer(reference, options))
        {
            if (classes[b.NoteIndex] == StoredFlatClass.MarkedFlat) continue;
            classes[b.NoteIndex] = b.Class.CountsAsInferredFlat()
                ? StoredFlatClass.InferredFlat
                : StoredFlatClass.Undecided;
        }
        return System.Collections.Immutable.ImmutableArray.Create(classes);
    }
}
