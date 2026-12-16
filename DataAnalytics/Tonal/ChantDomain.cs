using System.Collections.Immutable;

namespace Zylafaun.DataAnalytics.Tonal;

/// <summary>
/// The specific shape of a neume based on its pitch contour.
/// </summary>
public enum ChantNeumeType
{
    // 1-note
    Punctum,
    Virga, // (If context suggests, usually just Punctum here)
    
    // 2-note
    Podatus,    // Low-High
    Clivis,     // High-Low
    Distropha,  // Same-Same
    
    // 3-note
    Torculus,   // Low-High-Low
    Porrectus,  // High-Low-High
    Scandicus,  // Low-Mid-High
    Climacus,   // High-Mid-Low
    Tristropha, // Same-Same-Same
    Pressus,    // High-High-Low (repeated first two)
    Salicus,    // Low-Low-High (repeated first two, ascend) 
    
    // 4+ note
    Compound    // Generic complex neume
}

/// <summary>
/// The overall melodic direction of a word's pitch contour.
/// Classified from the sequence of note pitches within the word.
/// </summary>
public enum MelodicContour
{
    /// <summary>All notes at the same pitch (recitational/monotone).</summary>
    Static,
    /// <summary>Net upward motion from first to last pitch.</summary>
    Ascending,
    /// <summary>Net downward motion from first to last pitch.</summary>
    Descending,
    /// <summary>Rises then falls — peak in interior (word-level Torculus shape).</summary>
    Arch,
    /// <summary>Falls then rises — trough in interior (word-level Porrectus shape).</summary>
    Valley,
    /// <summary>Multiple direction changes with no dominant shape.</summary>
    Undulating
}

/// <summary>
/// Computed analytical profile of a <see cref="ChantWord"/>.
/// All fields are derivable from the note data during hydration.
/// Designed for tooltip display and corpus-level statistical queries.
/// </summary>
public sealed record ChantWordProfile(
    MelodicContour Contour,
    int NoteCount,
    int NeumeCount,
    sbyte LowestPitch,
    sbyte HighestPitch,
    bool HasAccent,
    bool HasCadence
)
{
    /// <summary>Diatonic pitch range spanned by this word.</summary>
    public int Ambitus => HighestPitch - LowestPitch;

    /// <summary>True when all notes sit on the same pitch (monotone recitation).</summary>
    public bool IsRecitational => Contour == MelodicContour.Static;

    /// <summary>True when the average notes-per-neume exceeds 2.</summary>
    public bool IsMelismatic => NeumeCount > 0 && (double)NoteCount / NeumeCount > 2.0;

    /// <summary>Singleton for the degenerate case of an empty word.</summary>
    public static ChantWordProfile Empty { get; } = new(
        MelodicContour.Static, 0, 0, 0, 0, false, false);
}

/// <summary>
/// Corpus-wide aggregate for a unique word text.
/// Every property is derived from observed occurrences — no value is assumed
/// or imported from external musicological theory.
/// </summary>
public sealed record ChantWordAggregate(
    /// <summary>The word text this aggregate describes.</summary>
    string Text,
    /// <summary>Number of occurrences across all hydrated melodies.</summary>
    int OccurrenceCount,
    /// <summary>The contour observed most frequently for this word.</summary>
    MelodicContour PredominantContour,
    /// <summary>Median note count across all occurrences.</summary>
    int MedianNoteCount,
    /// <summary>Minimum note count observed.</summary>
    int MinNoteCount,
    /// <summary>Maximum note count observed.</summary>
    int MaxNoteCount,
    /// <summary>Median diatonic pitch range across all occurrences.</summary>
    int MedianAmbitus,
    /// <summary>Fraction of occurrences carrying an accent flag (0.0–1.0).</summary>
    double AccentRate,
    /// <summary>Fraction of occurrences at a cadence point (0.0–1.0).</summary>
    double CadenceRate,
    /// <summary>Fraction of occurrences classified as melismatic (0.0–1.0).</summary>
    double MelismaticRate
);

/// <summary>
/// A candidate result from a corpus word query.
/// Pairs the extracted semitone-degree sequence (ready for <c>ChantSchematic.Degrees</c>)
/// with the source word's analytical profile.
/// </summary>
public readonly record struct CorpusWordQueryCandidate(
    /// <summary>Pitch degrees as semitones above the modal finalis.</summary>
    ImmutableArray<int> Degrees,
    /// <summary>Per-note structural flags from the source corpus word.</summary>
    ImmutableArray<ChantNoteFlags> NoteFlags,
    /// <summary>The analytical profile of the source corpus word.</summary>
    ChantWordProfile Profile
);

/// <summary>
/// A candidate result from a whole-melody corpus query (γ corpus fitting pathway).
/// Contains the pre-extracted degree sequences grouped by phrase, ready for
/// direct injection into the tree at the chant-unit level.
/// </summary>
/// <param name="MelodyId">The Cantus corpus melody identifier.</param>
/// <param name="Genre">The Cantus genre code (e.g., "a" for antiphon).</param>
/// <param name="PhraseDegrees">
/// Degree sequences per phrase, each array containing scale-degree positions
/// relative to the modal finalis (finalis = 0, ascending step = +1).
/// </param>
/// <param name="TotalNoteCount">Total notes across all phrases.</param>
public readonly record struct CorpusMelodyCandidate(
    string MelodyId,
    string Genre,
    List<ImmutableArray<int>> PhraseDegrees,
    List<ImmutableArray<ChantNoteFlags>> PhraseFlags,
    int TotalNoteCount
);

// --- Domain Hierarchy ---

public sealed class ChantSuite
{
    public string Name { get; }
    public ImmutableList<ChantMelody> Melodies { get; }

    public ChantSuite(string name, IEnumerable<ChantMelody> melodies)
    {
        Name = name;
        Melodies = melodies.ToImmutableList();
    }
}

public sealed class ChantMelody
{
    public string Id { get; }
    public int Mode { get; }
    public ImmutableList<ChantPhrase> Phrases { get; }

    public ChantMelody(string id, int mode, IEnumerable<ChantPhrase> phrases)
    {
        Id = id;
        Mode = mode;
        Phrases = phrases.ToImmutableList();
    }
}

public sealed class ChantPhrase
{
    public ImmutableList<ChantWord> Words { get; }
    // Could hold Phrase-level analysis (CADENCE type, e.g., Final/Confinal)

    public ChantPhrase(IEnumerable<ChantWord> words)
    {
        Words = words.ToImmutableList();
    }
}

public sealed class ChantWord
{
    public ImmutableList<ChantNeume> Neumes { get; }
    public string Text { get; }
    public ChantWordProfile Profile { get; }
    public bool IsSyllabic => Neumes.All(n => n.Notes.Count == 1);

    public ChantWord(IEnumerable<ChantNeume> neumes, string text = "", ChantWordProfile? profile = null)
    {
        Neumes = neumes.ToImmutableList();
        Text = text;
        Profile = profile ?? ChantWordProfile.Empty;
    }
}

public sealed class ChantNeume
{
    public ChantNeumeType Type { get; }
    public ImmutableList<ChantNoteView> Notes { get; }
    
    public bool IsLiquescent => Notes.Any(n => n.IsLiquescent);
    
    public ChantNeume(ChantNeumeType type, IEnumerable<ChantNoteView> notes)
    {
        Type = type;
        Notes = notes.ToImmutableList();
    }

    public override string ToString() => $"{Type} ({Notes.Count} notes)";
}

/// <summary>
/// A rich view of a single note for UI/Analysis.
/// </summary>
public sealed record ChantNoteView(
    sbyte Pitch,
    sbyte Degree,
    ChantNoteFlags Flags,
    ChantNeumeType NeumeContext // The neume this note belongs to (for context in flattened views)
)
{
    public bool IsLiquescent => (Flags & ChantNoteFlags.Liquescent) != 0;
    
    // Friendly string for "Accent" column
    public string AccentType
    {
        get
        {
            if ((Flags & ChantNoteFlags.AccentPhrase) != 0) return "Phrase";
            if ((Flags & ChantNoteFlags.AccentWord) != 0) return "Word";
            // Syllabic/Neume starts are structural, not necessarily "Accents" in the stress sense, 
            // but often align.
            return ""; 
        }
    }

    public string CadenceType
    {
        get
        {
            if ((Flags & ChantNoteFlags.CadenceFinal) != 0) return "Final";
            if ((Flags & ChantNoteFlags.CadenceConfinal) != 0) return "Confinal";
            if ((Flags & ChantNoteFlags.CadenceInternal) != 0) return "Internal";
            return "None";
        }
    }
}
