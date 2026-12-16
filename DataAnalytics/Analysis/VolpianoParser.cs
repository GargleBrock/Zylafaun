using System.Collections.Immutable;
using Zylafaun.DataAnalytics.Generated.Cantus;

namespace Zylafaun.DataAnalytics.Analysis;

/// <summary>
/// Per-pitch character span into a raw Volpiano string. <see cref="CharStart"/>
/// is positioned at the start of the leading dash run for that pitch (the clef's
/// dashes belong to no pitch), and <see cref="CharEnd"/> is one past the pitch
/// glyph itself (trailing dashes are excluded — they belong to the next pitch's
/// leading run). <see cref="LeadingDashes"/> is the dash run the melody parser's
/// walk counted before the pitch: an interior division mark counts three, ".."
/// one, and a flat sign between the run and its note does not break the run — so
/// it is NOT always <c>CharEnd − CharStart − 1</c>. Built by
/// <c>CantusMelodyParser.PitchCharSpans</c> (D465 third amendment, ISS-253 Step 3).
/// </summary>
public readonly record struct VolpianoPitchCharSpan(int CharStart, int CharEnd, int LeadingDashes = 0);

/// <summary>
/// Parses Volpiano-encoded melody strings and extracts structural data.
/// Handles both full Volpiano entries (dash-delimited phrases/words/syllables)
/// and ductus entries ("1-x-x-x" single-pitch-per-position format — historically
/// referred to as "schematics" in the source corpus, renamed here so the term
/// "schematic" can be reserved for ChantSchematic, the word→surface interface).
/// </summary>
public static class VolpianoParser
{
    /// <summary>
    /// Analyze a single corpus entry, producing a complete <see cref="VolpianoAnalysis"/>.
    /// </summary>
    public static VolpianoAnalysis Analyze(CantusMelodyEntryDto entry)
    {
        var raw = entry.Raw;
        bool isDuctus = IsDuctus(raw);

        if (isDuctus)
            return AnalyzeDuctus(entry);

        return AnalyzeFullVolpiano(entry);
    }

    /// <summary>
    /// Determines whether a raw string is a ductus entry (starts with "1-" and uses
    /// single-dash-separated individual pitches) rather than full Volpiano notation.
    /// </summary>
    public static bool IsDuctus(string raw)
    {
        // Ductus entries start with "1-" and never contain "--" (double dashes).
        return raw.StartsWith("1-", StringComparison.Ordinal) && !raw.Contains("--");
    }

    /// <summary>
    /// Map a Volpiano character to a diatonic pitch index using the skip-i convention.
    /// Returns null for non-pitch characters (dashes, periods, digits other than 8/9, etc.).
    /// </summary>
    public static int? MapPitch(char ch)
    {
        // Special low pitches
        if (ch == '8') return -2; // Gamma ut
        if (ch == '9') return -1; // low A

        char c = char.ToLowerInvariant(ch);
        if (c >= 'a' && c <= 'h')
            return c - 'a';        // a=0 .. h=7
        if (c >= 'j' && c <= 's')
            return c - 'a' - 1;    // j=8 .. s=17 (skip 'i')

        return null;
    }

    /// <summary>
    /// Returns the absolute diatonic pitch index of the modal final for a given church mode.
    /// Uses the standard medieval modal finals: D (modes 1–2), E (modes 3–4), F (modes 5–6), G (modes 7–8).
    /// Mode 0 (unknown/unassigned) defaults to D.
    /// </summary>
    public static int GetModalFinalPitch(int mode) => mode switch
    {
        1 or 2 => 3,   // D
        3 or 4 => 4,   // E
        5 or 6 => 5,   // F
        7 or 8 => 6,   // G
        _ => 3          // Default to D for mode 0 or unrecognized
    };

    /// <summary>
    /// Returns the absolute diatonic pitch index of the modal Tenor (Dominant) around which
    /// recitations revolve. Used for identifying imperfect (confinal) cadences.
    /// Mapping:
    ///   Mode 1 (D) -> A (7)
    ///   Mode 2 (D) -> F (5)
    ///   Mode 3 (E) -> C (9) (Standard late medieval; early B=8 is ignored)
    ///   Mode 4 (E) -> A (7)
    ///   Mode 5 (F) -> C (9)
    ///   Mode 6 (F) -> A (7)
    ///   Mode 7 (G) -> D (10)
    ///   Mode 8 (G) -> C (9)
    /// </summary>
    public static int GetModalTenorPitch(int mode) => mode switch
    {
        1 => 7,  // A
        2 => 5,  // F
        3 => 9,  // C (high)
        4 => 7,  // A
        5 => 9,  // C (high)
        6 => 7,  // A
        7 => 10, // D (high)
        8 => 9,  // C (high)
        _ => 7   // Default to A (Mode 1)
    };

    /// <summary>
    /// Returns absolute diatonic pitch indices of common interior cadence targets
    /// for a given church mode, ordered by structural significance (most common first).
    /// These are pitches — other than the Tenor — where interior phrase endings
    /// frequently land in the Gregorian repertoire. The hierarchy reflects:
    /// <list type="bullet">
    ///   <item>Authentic modes (1, 3, 5, 7): mediant (third above finalis) is primary.</item>
    ///   <item>Plagal modes (2, 4, 6, 8): finalis is primary.</item>
    /// </list>
    /// The Tenor pitch is NOT included — it is handled separately via
    /// <see cref="GetModalTenorPitch"/>.
    /// </summary>
    public static ReadOnlySpan<int> GetModalInteriorCadencePitches(int mode) => mode switch
    {
        // Mode 1 (Dorian): F=5 (mediant), D=3 (finalis)
        1 => [5, 3],
        // Mode 2 (Hypodorian): D=3 (finalis), C=2
        2 => [3, 2],
        // Mode 3 (Phrygian): A=7, G=6, E=4 (finalis)
        3 => [7, 6, 4],
        // Mode 4 (Hypophrygian): G=6 (mediant), E=4 (finalis)
        4 => [6, 4],
        // Mode 5 (Lydian): A=7 (mediant), F=5 (finalis)
        5 => [7, 5],
        // Mode 6 (Hypolydian): F=5 (finalis)
        6 => [5],
        // Mode 7 (Mixolydian): C=9, B=8, G=6 (finalis)
        7 => [9, 8, 6],
        // Mode 8 (Hypomixolydian): G=6 (finalis), F=5
        8 => [6, 5],
        _ => [5, 3] // Default to Mode 1
    };

    /// <summary>
    /// Returns true if the character is a pitch letter (a-h, j-s, upper or lower) or '8'/'9'.
    /// </summary>
    private static bool IsPitchChar(char ch)
    {
        if (ch == '8' || ch == '9') return true;
        char c = char.ToLowerInvariant(ch);
        return (c >= 'a' && c <= 'h') || (c >= 'j' && c <= 's');
    }

    // ──────────────────────────────────────────────────────────────────────
    //  Pitch-index ↔ Volpiano-char-index mapping: RETIRED 2026-11-08 (D465
    //  third amendment, ISS-253 Step 3). BuildPitchToCharSpanMap was a second
    //  walk of the string that drifted from the melody parser's (it mapped no
    //  note after a "1.." clef, stopped at the first interior barline, and lost
    //  a dash run before a flat sign). The map is now built by the app's
    //  CantusMelodyParser.PitchCharSpans, from the walk that emits the notes.
    //  GetContentStart stays for the Tools/VolpianoCharFrequency census.
    // ──────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns the character index in <paramref name="raw"/> immediately after the
    /// Volpiano clef marker (<c>"1--"</c> or <c>"1-"</c>), or 0 if no clef is present.
    /// Leading whitespace is treated as part of the prefix and skipped.
    /// </summary>
    public static int GetContentStart(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return 0;

        int i = 0;
        while (i < raw.Length && char.IsWhiteSpace(raw[i])) i++;

        if (i + 3 <= raw.Length && raw[i] == '1' && raw[i + 1] == '-' && raw[i + 2] == '-')
            return i + 3;
        if (i + 2 <= raw.Length && raw[i] == '1' && raw[i + 1] == '-')
            return i + 2;

        return i;
    }


    // ──────────────────────────────────────────────────────────────────────
    //  Full Volpiano analysis
    // ──────────────────────────────────────────────────────────────────────

    private static VolpianoAnalysis AnalyzeFullVolpiano(CantusMelodyEntryDto entry)
    {
        string s = PreprocessVolpiano(entry.Raw);
        var tokens = Tokenize(s);
        var parsed = ParseDashHierarchy(tokens);

        var abs = parsed.Pitches;
        int? modalFinal = abs.Length > 0 ? abs[^1] : null;
        int totalSyllables = parsed.SyllableNoteCounts.Length;
        int melismaticSyllables = parsed.SyllableNoteCounts.Count(c => c > 1);
        int maxMelisma = parsed.SyllableNoteCounts.Length > 0 ? parsed.SyllableNoteCounts.Max() : 0;

        return new VolpianoAnalysis(
            entry.MelodyId,
            entry.Genre,
            entry.Mode,
            IsDuctus: false,
            abs,
            parsed.Phrases,
            MeanSyllabicWeight: totalSyllables > 0 ? (double)abs.Length / totalSyllables : 0.0,
            totalSyllables,
            melismaticSyllables,
            maxMelisma,
            totalSyllables > 0 ? (double)melismaticSyllables / totalSyllables : 0.0,
            modalFinal,
            parsed.PhraseFinalPitches);
    }

    // ──────────────────────────────────────────────────────────────────────
    //  Ductus analysis ("1-x-x-x" format)
    // ──────────────────────────────────────────────────────────────────────

    private static VolpianoAnalysis AnalyzeDuctus(CantusMelodyEntryDto entry)
    {
        string s = entry.Raw;

        // Strip leading "1-"
        if (s.StartsWith("1-", StringComparison.Ordinal))
            s = s[2..];

        // Strip trailing dash if present
        s = s.TrimEnd('-');

        var pitches = new List<int>();
        foreach (string segment in s.Split('-', StringSplitOptions.RemoveEmptyEntries))
        {
            // Each segment should be 1–2 pitch characters (e.g. "k" or "ij").
            foreach (char ch in segment)
            {
                int? p = MapPitch(ch);
                if (p.HasValue)
                    pitches.Add(p.Value);
            }
        }

        var absolutePitches = pitches.ToImmutableArray();
        int? modalFinal = absolutePitches.Length > 0 ? absolutePitches[^1] : null;

        // Ductus entries have one pitch per syllable — purely syllabic by definition.
        int totalSyllables = absolutePitches.Length;

        return new VolpianoAnalysis(
            entry.MelodyId,
            entry.Genre,
            entry.Mode,
            IsDuctus: true,
            absolutePitches,
            Phrases: ImmutableArray<VolpianoPhraseData>.Empty,
            MeanSyllabicWeight: 1.0,
            totalSyllables,
            MelismaticSyllableCount: 0,
            MaxMelismaLength: totalSyllables > 0 ? 1 : 0,
            MelismaRatio: 0.0,
            modalFinal,
            PhraseFinalPitches: modalFinal.HasValue
                ? ImmutableArray.Create(modalFinal.Value)
                : ImmutableArray<int>.Empty);
    }

    // ──────────────────────────────────────────────────────────────────────
    //  Per-pitch scale degree extraction (full Volpiano only)
    // ──────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Extract a per-pitch scale degree sequence from a full Volpiano corpus entry.
    /// Each pitch becomes a <see cref="ChantScaleDegreeNode"/> carrying its diatonic
    /// offset from the modal final.
    /// Returns null for ductus entries.
    /// </summary>
    public static ChantExtract? ExtractChant(CantusMelodyEntryDto entry)
    {
        if (IsDuctus(entry.Raw))
            return null;

        string s = PreprocessVolpiano(entry.Raw);
        var tokens = Tokenize(s);

        int modalFinalPitch = GetModalFinalPitch(entry.Mode);
        int modalTenorPitch = GetModalTenorPitch(entry.Mode);
        var nodes = ImmutableArray.CreateBuilder<ChantScaleDegreeNode>();
        var pendingAccent = ChantAccent.Phrase;
        int? previousPitchIndex = null;

        foreach (var token in tokens)
        {
            if (token.Kind == TokenKind.Pitch)
            {
                int? pitch = MapPitch(token.Character);
                if (!pitch.HasValue) continue;

                nodes.Add(new ChantScaleDegreeNode(
                    ScaleDegree: pitch.Value - modalFinalPitch,
                    Accent: pendingAccent,
                    NeumeType: NeumeType.Punctum,
                    IsNeumeStart: pendingAccent != ChantAccent.Smooth,
                    IsMelodicPeak: false,
                    Cadence: CadenceType.None));
                previousPitchIndex = nodes.Count - 1;
                pendingAccent = ChantAccent.Smooth;
                continue;
            }

            if (previousPitchIndex.HasValue)
                ApplyCadence(nodes, previousPitchIndex.Value, token.Kind, modalFinalPitch, modalTenorPitch);

            pendingAccent = AccentForBoundary(token.Kind);
        }

        return new ChantExtract(
            entry.MelodyId,
            entry.Genre,
            entry.Mode,
            modalFinalPitch,
            nodes.ToImmutable());
    }

    private sealed record ParsedDashHierarchy(
        ImmutableArray<int> Pitches,
        ImmutableArray<VolpianoPhraseData> Phrases,
        ImmutableArray<int> SyllableNoteCounts,
        ImmutableArray<int> PhraseFinalPitches);

    private static ParsedDashHierarchy ParseDashHierarchy(List<Token> tokens)
    {
        var pitches = ImmutableArray.CreateBuilder<int>();
        var phrases = ImmutableArray.CreateBuilder<VolpianoPhraseData>();
        var phraseWords = ImmutableArray.CreateBuilder<VolpianoWordData>();
        var wordSyllables = ImmutableArray.CreateBuilder<VolpianoSyllableData>();
        var syllableCounts = ImmutableArray.CreateBuilder<int>();
        var phraseFinalPitches = ImmutableArray.CreateBuilder<int>();

        int phraseStart = 0;
        int wordStart = 0;
        int syllableStart = 0;
        int syllableCount = 0;
        bool syllableHasLiquescent = false;

        foreach (var token in tokens)
        {
            if (token.Kind == TokenKind.Pitch)
            {
                int? pitch = MapPitch(token.Character);
                if (!pitch.HasValue) continue;

                pitches.Add(pitch.Value);
                syllableCount++;
                if (char.IsUpper(token.Character))
                    syllableHasLiquescent = true;
                continue;
            }

            if (token.Kind is TokenKind.IntraNeumeBoundary or TokenKind.SyllableBoundary or TokenKind.WordBoundary or TokenKind.PhraseBoundary)
                CloseSyllable();

            if (token.Kind is TokenKind.SyllableBoundary or TokenKind.WordBoundary or TokenKind.PhraseBoundary)
                CloseWord();

            if (token.Kind is TokenKind.WordBoundary or TokenKind.PhraseBoundary)
                ClosePhrase();
        }

        CloseSyllable();
        CloseWord();
        ClosePhrase();

        return new ParsedDashHierarchy(
            pitches.ToImmutable(),
            phrases.ToImmutable(),
            syllableCounts.ToImmutable(),
            phraseFinalPitches.ToImmutable());

        void CloseSyllable()
        {
            if (syllableCount <= 0) return;

            wordSyllables.Add(new VolpianoSyllableData(syllableStart, syllableCount, syllableHasLiquescent));
            syllableCounts.Add(syllableCount);
            syllableStart = pitches.Count;
            syllableCount = 0;
            syllableHasLiquescent = false;
        }

        void CloseWord()
        {
            if (wordSyllables.Count == 0) return;

            phraseWords.Add(new VolpianoWordData(
                wordStart,
                pitches.Count - wordStart,
                wordSyllables.ToImmutable()));
            wordSyllables.Clear();
            wordStart = pitches.Count;
        }

        void ClosePhrase()
        {
            if (phraseWords.Count == 0) return;

            phrases.Add(new VolpianoPhraseData(
                phraseStart,
                pitches.Count - phraseStart,
                phraseWords.ToImmutable()));
            if (pitches.Count > phraseStart)
                phraseFinalPitches.Add(pitches[^1]);
            phraseWords.Clear();
            phraseStart = pitches.Count;
            wordStart = pitches.Count;
            syllableStart = pitches.Count;
        }
    }

    private static ChantAccent AccentForBoundary(TokenKind kind) => kind switch
    {
        TokenKind.SyllableBoundary => ChantAccent.Syllabic,
        TokenKind.WordBoundary => ChantAccent.Word,
        TokenKind.PhraseBoundary => ChantAccent.Phrase,
        _ => ChantAccent.Smooth
    };

    private static void ApplyCadence(
        ImmutableArray<ChantScaleDegreeNode>.Builder nodes,
        int index,
        TokenKind boundaryKind,
        int modalFinalPitch,
        int modalTenorPitch)
    {
        var node = nodes[index];
        CadenceType cadence = CadenceType.None;
        int absolutePitch = node.ScaleDegree + modalFinalPitch;

        if (boundaryKind is TokenKind.WordBoundary or TokenKind.PhraseBoundary)
        {
            cadence = absolutePitch == modalFinalPitch
                ? CadenceType.Final
                : absolutePitch == modalTenorPitch
                    ? CadenceType.Confinal
                    : CadenceType.Other;
        }
        else if (boundaryKind == TokenKind.SyllableBoundary
            && index >= 4
            && node.ScaleDegree == 0
            && nodes[index - 1].ScaleDegree == -1)
        {
            cadence = CadenceType.Final;
        }

        if (cadence == CadenceType.None) return;

        nodes[index] = node with { Cadence = cadence };
    }



    // ──────────────────────────────────────────────────────────────────────
    //  Preprocessing
    // ──────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Clean up a raw Volpiano string before tokenization:
    /// remove end-of-piece barlines, normalize lacuna markers, strip non-pitch/non-dash noise.
    /// </summary>
    private static string PreprocessVolpiano(string raw)
    {
        string s = raw.Trim();

        // Remove leading Volpiano clef marker "1--" if present.
        if (s.StartsWith("1--", StringComparison.Ordinal))
            s = s[3..];

        // Remove end-of-piece barline marker digits without erasing meaningful
        // terminal dash boundaries when no barline digit is present.
        int end = s.Length;
        while (end > 0 && s[end - 1] is '5' or '6' or '7' or '3' or '4')
            end--;
        if (end < s.Length)
        {
            while (end > 0 && s[end - 1] == '-')
                end--;
            s = s[..end];
        }

        // Replace lacuna markers ".." with a syllable separator.
        s = s.Replace("..", "-");

        // Remove remaining isolated periods.
        s = s.Replace(".", "");

        return s;
    }

    // ──────────────────────────────────────────────────────────────────────
    //  Tokenizer
    // ──────────────────────────────────────────────────────────────────────

    private enum TokenKind
    {
        Pitch,
        // Canonical hierarchy used by the current corpus/rhythm pipeline:
        //   1 dash   = intra-neume spacing
        //   2 dashes = inter-syllabic boundary
        //   3 dashes = inter-word boundary
        //   4+ dashes = inter-phrase/chant-section boundary
        IntraNeumeBoundary, // single dash
        SyllableBoundary,   // double dash
        WordBoundary,       // triple dash
        PhraseBoundary      // quadruple dash or more
    }

    private readonly record struct Token(TokenKind Kind, char Character);

    /// <summary>
    /// Walk through the preprocessed Volpiano string character-by-character,
    /// emitting structural tokens. Consecutive dashes are counted and mapped
    /// to the appropriate boundary level.
    /// </summary>
    private static List<Token> Tokenize(string s)
    {
        var tokens = new List<Token>(s.Length);
        int i = 0;

        while (i < s.Length)
        {
            char ch = s[i];

            if (ch == '-')
            {
                // Count consecutive dashes.
                int dashStart = i;
                while (i < s.Length && s[i] == '-')
                    i++;
                int dashCount = i - dashStart;

                if (dashCount >= 4)
                    tokens.Add(new Token(TokenKind.PhraseBoundary, '-'));
                else if (dashCount == 3)
                    tokens.Add(new Token(TokenKind.WordBoundary, '-'));
                else if (dashCount == 2)
                    tokens.Add(new Token(TokenKind.SyllableBoundary, '-'));
                else
                    tokens.Add(new Token(TokenKind.IntraNeumeBoundary, '-'));
            }
            else if (IsPitchChar(ch))
            {
                tokens.Add(new Token(TokenKind.Pitch, ch));
                i++;
            }
            else
            {
                // Skip non-pitch, non-dash characters (spaces, digits 0-7 used as barlines, etc.)
                i++;
            }
        }

        return tokens;
    }


}
