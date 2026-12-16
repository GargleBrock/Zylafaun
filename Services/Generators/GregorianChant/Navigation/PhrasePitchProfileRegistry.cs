using System.Collections.Frozen;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Navigation;

/// <summary>
/// Registry of pitch profiles for phrase types across all chant genres.
/// Provides entry/exit pitch constraints for computational modeling.
/// </summary>
/// <remarks>
/// Entry and exit constraints are expressed as modal scale degrees relative to the finalis
/// (0 = finalis, positive = above, negative = below). Semitones are not used at this layer.
/// Internal behavior describes the melodic motion pattern within the phrase.
/// 
/// Based on functional analysis of the Gregorian chant repertoire:
/// - Initial phrases establish modal environment
/// - Medial phrases provide melodic development
/// - Terminal phrases provide modal closure
/// - Connective phrases bridge between sections
/// </remarks>
public static class PhrasePitchProfileRegistry
{
    private static readonly FrozenDictionary<(ChantLevelKind, PhraseComponentKind), PhrasePitchProfile> _profiles;

    static PhrasePitchProfileRegistry()
    {
        var profiles = new Dictionary<(ChantLevelKind, PhraseComponentKind), PhrasePitchProfile>();

        // ═══════════════════════════════════════════════════════════════════════════════
        // ANTIPHON PROFILES
        // Short, self-contained chant, often framing psalm verses
        // ═══════════════════════════════════════════════════════════════════════════════
        RegisterAntiphonProfiles(profiles);

        // ═══════════════════════════════════════════════════════════════════════════════
        // HYMN PROFILES
        // Strophic, metrical - melody governed by poetic structure
        // ═══════════════════════════════════════════════════════════════════════════════
        RegisterHymnProfiles(profiles);

        // ═══════════════════════════════════════════════════════════════════════════════
        // RESPONSORY PROFILES
        // Most complex genre - centonization with formulaic motifs
        // ═══════════════════════════════════════════════════════════════════════════════
        RegisterResponsoryProfiles(profiles);

        // ═══════════════════════════════════════════════════════════════════════════════
        // ALLELUIA PROFILES
        // High melismatic content with structural symmetry (ABA)
        // ═══════════════════════════════════════════════════════════════════════════════
        RegisterAlleluiaProfiles(profiles);

        // ═══════════════════════════════════════════════════════════════════════════════
        // INTROIT PROFILES
        // Processional with psalm verse structure
        // ═══════════════════════════════════════════════════════════════════════════════
        RegisterIntroitProfiles(profiles);

        // ═══════════════════════════════════════════════════════════════════════════════
        // GRADUAL PROFILES
        // Most virtuosic - wide range, complex centonization
        // ═══════════════════════════════════════════════════════════════════════════════
        RegisterGradualProfiles(profiles);

        // ═══════════════════════════════════════════════════════════════════════════════
        // TRACT PROFILES
        // Long, formulaic, penitential (primarily Modes 2 and 8)
        // ═══════════════════════════════════════════════════════════════════════════════
        RegisterTractProfiles(profiles);

        // ═══════════════════════════════════════════════════════════════════════════════
        // OFFERTORY PROFILES
        // Elaborate with extension passages
        // ═══════════════════════════════════════════════════════════════════════════════
        RegisterOffertoryProfiles(profiles);

        // ═══════════════════════════════════════════════════════════════════════════════
        // SEQUENCE PROFILES
        // Syllabic, paired strophes (AA BB CC... structure)
        // ═══════════════════════════════════════════════════════════════════════════════
        RegisterSequenceProfiles(profiles);

        // ═══════════════════════════════════════════════════════════════════════════════
        // BENEDICAMUS DOMINO PROFILES
        // Short formulaic dismissal
        // ═══════════════════════════════════════════════════════════════════════════════
        RegisterBenedicamusProfiles(profiles);

        _profiles = profiles.ToFrozenDictionary();
    }

    /// <summary>
    /// Gets the pitch profile for a phrase type in a specific genre.
    /// Returns default profile if no genre-specific profile exists.
    /// </summary>
    public static PhrasePitchProfile GetProfile(ChantLevelKind genre, PhraseComponentKind phraseType)
    {
        if (_profiles.TryGetValue((genre, phraseType), out var profile))
            return profile;

        // Fall back to Antiphon profile as base case
        if (genre != ChantLevelKind.Antiphon &&
            _profiles.TryGetValue((ChantLevelKind.Antiphon, phraseType), out profile))
            return profile;

        return PhrasePitchProfile.Default;
    }

    /// <summary>
    /// Gets the entry pitch constraint for a phrase type in context.
    /// </summary>
    public static PitchConstraint GetEntryConstraint(ChantLevelKind genre, PhraseComponentKind phraseType)
        => GetProfile(genre, phraseType).EntryConstraint;

    /// <summary>
    /// Gets the exit pitch constraint for a phrase type in context.
    /// </summary>
    public static PitchConstraint GetExitConstraint(ChantLevelKind genre, PhraseComponentKind phraseType)
        => GetProfile(genre, phraseType).ExitConstraint;

    /// <summary>
    /// Gets the internal behavior for a phrase type in context.
    /// </summary>
    public static PhraseBehavior GetBehavior(ChantLevelKind genre, PhraseComponentKind phraseType)
        => GetProfile(genre, phraseType).Behavior;

    /// <summary>
    /// Returns true if the exit of phraseA can connect to the entry of phraseB.
    /// Uses pitch constraint overlap to determine connectivity.
    /// </summary>
    public static bool CanConnect(
        ChantLevelKind genre,
        PhraseComponentKind phraseA,
        PhraseComponentKind phraseB)
    {
        var exitA = GetExitConstraint(genre, phraseA);
        var entryB = GetEntryConstraint(genre, phraseB);

        // Check if constraint ranges overlap
        return exitA.MaxPitch >= entryB.MinPitch && entryB.MaxPitch >= exitA.MinPitch;
    }

    /// <summary>
    /// Computes a connectivity score between two phrases (0.0 to 1.0).
    /// Higher score indicates better melodic continuity.
    /// </summary>
    public static double ConnectivityScore(
        ChantLevelKind genre,
        PhraseComponentKind phraseA,
        PhraseComponentKind phraseB)
    {
        var exitA = GetExitConstraint(genre, phraseA);
        var entryB = GetEntryConstraint(genre, phraseB);

        // Calculate overlap ratio
        var overlapMin = Math.Max(exitA.MinPitch, entryB.MinPitch);
        var overlapMax = Math.Min(exitA.MaxPitch, entryB.MaxPitch);

        if (overlapMax < overlapMin)
        {
            // No overlap - score based on degree distance
            var gap = overlapMin - overlapMax;
            return Math.Exp(-gap / 2.0); // Decay with 2-degree sigma (≈ a third)
        }

        // Overlap exists - score based on overlap ratio
        var overlapSize = overlapMax - overlapMin + 1;
        var totalRange = Math.Max(exitA.MaxPitch - exitA.MinPitch + 1, entryB.MaxPitch - entryB.MinPitch + 1);
        return Math.Min(1.0, overlapSize / (double)totalRange);
    }

    // ═══════════════════════════════════════════════════════════════════════════════
    // GENRE-SPECIFIC PROFILE REGISTRATION
    // ═══════════════════════════════════════════════════════════════════════════════

    private static void RegisterAntiphonProfiles(Dictionary<(ChantLevelKind, PhraseComponentKind), PhrasePitchProfile> profiles)
    {
        var genre = ChantLevelKind.Antiphon;

        // Initial Phrases (Protasis)
        profiles[(genre, PhraseComponentKind.Intonation)] = new(
            PitchConstraint.SubFinalis,
            PhraseBehavior.Ascent,
            PitchConstraint.Tenor,
            "Moves from finalis/lower neighbor up to tenor. Defines the mode's scale.");

        profiles[(genre, PhraseComponentKind.DirectRecitation)] = new(
            PitchConstraint.Tenor,
            PhraseBehavior.Recitation,
            PitchConstraint.Tenor,
            "Starts directly on tenor. For longer texts where melodic energy reserved for later.");

        profiles[(genre, PhraseComponentKind.Exclamatory)] = new(
            PitchConstraint.UpperAmbitus,
            PhraseBehavior.Descent,
            PitchConstraint.Tenor,
            "Begins at top of ambitus, descends toward tenor. Rare, for emphasis.");

        // Medial Phrases (Mediatio)
        profiles[(genre, PhraseComponentKind.StableRecitation)] = new(
            PitchConstraint.Tenor,
            PhraseBehavior.Recitation,
            PitchConstraint.NonFinalis,
            "Maintains tenor with minor fluctuations. Processes bulk text.");

        profiles[(genre, PhraseComponentKind.Progressive)] = new(
            PitchConstraint.Tenor,
            PhraseBehavior.Progressive,
            PitchConstraint.Confinalis,
            "Moves melodic focus from tenor to confinalis or related mode's dominant.");

        profiles[(genre, PhraseComponentKind.Elaborative)] = new(
            PitchConstraint.Tenor,
            PhraseBehavior.Melismatic,
            PitchConstraint.NonFinalis,
            "Higher note concentration per syllable. Usually phrase 3 of 4.");

        // NOTE: Entry and exit constraints are intentionally identical here.
        // PhrasePitchProfile takes (EntryConstraint, Behavior, ExitConstraint, Description),
        // and a Parenthetical phrase is "restricted range" by definition: it must both
        // enter AND exit within confinalis..tenor (degrees 2..4). Same window on both
        // sides is the point — not a copy-paste slip. If you ever widen one of these,
        // widen both, or reclassify the phrase.
        profiles[(genre, PhraseComponentKind.Parenthetical)] = new(
            new PitchConstraint(2, 4), // entry: confinalis..tenor (see NOTE above re: symmetric window).
            PhraseBehavior.Formulaic,
            new PitchConstraint(2, 4), // exit: confinalis..tenor (same window — restricted range).
            "Short formulaic insertions (e.g., 'dicit Dominus'). Restricted range.");

        // Terminal Phrases (Apodosis)
        profiles[(genre, PhraseComponentKind.Cadential)] = new(
            PitchConstraint.ModalAmbitus,
            PhraseBehavior.Cadential,
            PitchConstraint.Finalis,
            "Standard conclusion. Descends or moves stepwise to modal finalis.");

        profiles[(genre, PhraseComponentKind.Transitional)] = new(
            PitchConstraint.ModalAmbitus,
            PhraseBehavior.Progressive,
            // Wide exit (finalis..tenor, degrees 0..4) is intentional: this phrase is a connector
            // that hands off into the differentia of a psalm tone, which can begin on any
            // structural degree from finalis up to tenor. Not a structural cadence — see
            // PhraseBehavior.Progressive vs Cadential in BoundaryConstraint.cs.
            new PitchConstraint(0, 4),
            "Shaped to lead into Psalm Tone ending. Exit governed by connection.");

        profiles[(genre, PhraseComponentKind.MelismaticSummary)] = new(
            PitchConstraint.Finalis,
            PhraseBehavior.Melismatic,
            PitchConstraint.Finalis,
            "Ornate terminal summarizing the melodic content of preceding phrases.");

        // Connective Phrases
        profiles[(genre, PhraseComponentKind.Bridge)] = new(
            PitchConstraint.ModalAmbitus,
            PhraseBehavior.Formulaic,
            PitchConstraint.Tenor,
            "Short transitional unit. Resets pitch for subsequent phrase.");

        profiles[(genre, PhraseComponentKind.Iterative)] = new(
            PitchConstraint.ModalAmbitus,
            PhraseBehavior.Iterative,
            PitchConstraint.ModalAmbitus,
            "Repeats melodic contour of preceding phrase. Creates strophic effect.");

        // Special Terminal
        profiles[(genre, PhraseComponentKind.Cauda)] = new(
            PitchConstraint.Tenor,
            PhraseBehavior.Melismatic,
            PitchConstraint.Finalis,
            "Special terminal marker. Always last, only one per antiphon.");
    }

    private static void RegisterHymnProfiles(Dictionary<(ChantLevelKind, PhraseComponentKind), PhrasePitchProfile> profiles)
    {
        var genre = ChantLevelKind.Hymn;

        // Hymns are metrical and strophic - melody governed by poetic meter
        profiles[(genre, PhraseComponentKind.Intonation)] = new(
            PitchConstraint.SubFinalis, // Metric Head (A)
            PhraseBehavior.Metric,
            PitchConstraint.Tenor,
            "Metric Head: Establishes rhythm and rhyme scheme.");

        profiles[(genre, PhraseComponentKind.Progressive)] = new(
            PitchConstraint.Tenor, // Ascending Mediatio (B)
            PhraseBehavior.Ascent,
            PitchConstraint.UpperAmbitus,
            "Ascending Mediatio: Moves to higher portion of ambitus for contrast.");

        profiles[(genre, PhraseComponentKind.StableRecitation)] = new(
            PitchConstraint.UpperAmbitus, // Receding Mediatio (C)
            PhraseBehavior.Descent,
            PitchConstraint.Tenor,
            "Receding Mediatio: Begins melodic descent or stays on plateau pitch.");

        profiles[(genre, PhraseComponentKind.Cadential)] = new(
            PitchConstraint.Tenor, // Strophic Termination (D)
            PhraseBehavior.Cadential,
            PitchConstraint.Finalis,
            "Strophic Termination: Resolves to finalis. Loops back to Metric Head.");

        // Iterative used for stanza repetition
        profiles[(genre, PhraseComponentKind.Iterative)] = new(
            PitchConstraint.Finalis,
            PhraseBehavior.Iterative,
            PitchConstraint.Finalis,
            "Stanza repeat: Same melody with new text.");

        // Special doxology phrase
        profiles[(genre, PhraseComponentKind.MelismaticSummary)] = new(
            PitchConstraint.Finalis,
            PhraseBehavior.Formulaic,
            PitchConstraint.Finalis,
            "Doxology Phrase: Final 'Amen', often simplified.");
    }

    private static void RegisterResponsoryProfiles(Dictionary<(ChantLevelKind, PhraseComponentKind), PhrasePitchProfile> profiles)
    {
        var genre = ChantLevelKind.Responsory;

        // Great Responsory - most complex, uses centonization
        profiles[(genre, PhraseComponentKind.Intonation)] = new(
            PitchConstraint.SubFinalis, // Respond Intonation
            PhraseBehavior.Melismatic,
            PitchConstraint.Tenor,
            "Respond Intonation: Melismatic opening by cantor to set the mode.");

        profiles[(genre, PhraseComponentKind.StableRecitation)] = new(
            PitchConstraint.Tenor, // Formulaic Mediatio
            PhraseBehavior.Formulaic,
            PitchConstraint.Confinalis,
            "Formulaic Mediatio: Built from stock melodic formula common to mode.");

        profiles[(genre, PhraseComponentKind.DirectRecitation)] = new(
            PitchConstraint.Tenor, // Verse Recitation (Psalmodic)
            PhraseBehavior.Recitation,
            PitchConstraint.Tenor,
            "Verse Recitation: Simplified psalmodic tone, distinct from Respond.");

        profiles[(genre, PhraseComponentKind.Bridge)] = new(
            PitchConstraint.Tenor, // Partial Reprise (Repetendum)
            PhraseBehavior.Progressive,
            PitchConstraint.ModalAmbitus,
            "Partial Reprise: Bridges Verse end back to middle/end of Respond.");

        profiles[(genre, PhraseComponentKind.Elaborative)] = new(
            PitchConstraint.ModalAmbitus,
            PhraseBehavior.Melismatic,
            PitchConstraint.NonFinalis,
            "Extended melismatic passage for emphasis.");

        profiles[(genre, PhraseComponentKind.Cadential)] = new(
            PitchConstraint.Tenor,
            PhraseBehavior.Cadential,
            PitchConstraint.Finalis,
            "Standard terminal cadence.");

        // Terminal Jubilus - concluding melisma
        profiles[(genre, PhraseComponentKind.Cauda)] = new(
            PitchConstraint.ModalAmbitus, // Terminal Jubilus
            PhraseBehavior.Melismatic,
            PitchConstraint.Finalis,
            "Terminal Jubilus: Long melisma on final syllable, signals choral end.");
    }

    private static void RegisterAlleluiaProfiles(Dictionary<(ChantLevelKind, PhraseComponentKind), PhrasePitchProfile> profiles)
    {
        var genre = ChantLevelKind.Alleluia;

        // Alleluia - high melismatic content, structural symmetry
        profiles[(genre, PhraseComponentKind.Intonation)] = new(
            PitchConstraint.Finalis, // Alleluia Head
            PhraseBehavior.Ascent,
            PitchConstraint.Tenor,
            "Alleluia Head: Concise initial phrase establishing modal theme.");

        profiles[(genre, PhraseComponentKind.Elaborative)] = new(
            PitchConstraint.Tenor, // Jubilus
            PhraseBehavior.Melismatic,
            PitchConstraint.ModalAmbitus,
            "Jubilus: Long wordless melisma on final 'a'. Pure music state.");

        profiles[(genre, PhraseComponentKind.Exclamatory)] = new(
            PitchConstraint.UpperAmbitus, // Verse Initium
            PhraseBehavior.Descent,
            PitchConstraint.Tenor,
            "Verse Initium: High melodic leap or unique motive to start verse.");

        profiles[(genre, PhraseComponentKind.Progressive)] = new(
            PitchConstraint.Tenor, // Verse Mediatio
            PhraseBehavior.Progressive,
            PitchConstraint.UpperAmbitus,
            "Verse Mediatio: Develops material, often reaches melodic acme.");

        // Sequential Verse Termination mirrors Jubilus
        profiles[(genre, PhraseComponentKind.Cadential)] = new(
            PitchConstraint.UpperAmbitus,
            PhraseBehavior.Melismatic,
            PitchConstraint.Finalis,
            "Sequential Termination: Mirrors Jubilus melody for structural rounding.");

        profiles[(genre, PhraseComponentKind.MelismaticSummary)] = new(
            PitchConstraint.Tenor,
            PhraseBehavior.Melismatic,
            PitchConstraint.Finalis,
            "Melismatic summary terminal with jubilus.");

        profiles[(genre, PhraseComponentKind.Cauda)] = new(
            PitchConstraint.Tenor,
            PhraseBehavior.Melismatic,
            PitchConstraint.Finalis,
            "Extended jubilus melisma at conclusion.");
    }

    private static void RegisterIntroitProfiles(Dictionary<(ChantLevelKind, PhraseComponentKind), PhrasePitchProfile> profiles)
    {
        var genre = ChantLevelKind.Introit;

        // Introit - processional with Antiphon-Psalm structure
        profiles[(genre, PhraseComponentKind.Intonation)] = new(
            PitchConstraint.SubFinalis, // Processional Intonation
            PhraseBehavior.Ascent,
            PitchConstraint.Tenor,
            "Processional Intonation: More neumatic (2-4 notes/syllable) than Office Antiphon.");

        profiles[(genre, PhraseComponentKind.StableRecitation)] = new(
            PitchConstraint.Tenor, // Ornamented Mediatio
            PhraseBehavior.Recitation,
            PitchConstraint.NonFinalis,
            "Ornamented Mediatio: Decorates reciting tone with neighbors.");

        profiles[(genre, PhraseComponentKind.DirectRecitation)] = new(
            PitchConstraint.Tenor, // Psalm Verse Tone
            PhraseBehavior.Formulaic,
            PitchConstraint.Tenor,
            "Psalm Verse Tone: Formulaic initium, tenor, terminatio.");

        profiles[(genre, PhraseComponentKind.Progressive)] = new(
            PitchConstraint.Tenor,
            PhraseBehavior.Progressive,
            PitchConstraint.Confinalis,
            "Melodic progression between phrases.");

        profiles[(genre, PhraseComponentKind.Transitional)] = new(
            PitchConstraint.Tenor, // Doxology Phrase
            PhraseBehavior.Formulaic,
            PitchConstraint.Finalis,
            "Doxology Phrase: Formulaic Gloria Patri specific to Introit mode.");

        profiles[(genre, PhraseComponentKind.Cadential)] = new(
            PitchConstraint.ModalAmbitus,
            PhraseBehavior.Cadential,
            PitchConstraint.Finalis,
            "Standard cadential phrase.");
    }

    private static void RegisterGradualProfiles(Dictionary<(ChantLevelKind, PhraseComponentKind), PhrasePitchProfile> profiles)
    {
        var genre = ChantLevelKind.Gradual;

        // Gradual - most virtuosic, wide range, complex centonization
        profiles[(genre, PhraseComponentKind.Intonation)] = new(
            // Entry: sub-finalis..confinalis (degrees -1..2). The Gradual is the most virtuosic
            // chant in the Mass; its corpus intonation traditionally starts LOW — often below the
            // finalis — to leave headroom for the long, wide-ranging ascent that follows.
            // Treat this as a deliberate "low launch pad", not a loose default.
            new PitchConstraint(-1, 2),
            PhraseBehavior.Ascent,
            PitchConstraint.Tenor,
            "Corpus Intonation: Often low in range to allow for later ascent.");

        profiles[(genre, PhraseComponentKind.StableRecitation)] = new(
            PitchConstraint.Tenor,
            PhraseBehavior.Recitation,
            PitchConstraint.NonFinalis,
            "Recitation on tenor with fluctuation.");

        profiles[(genre, PhraseComponentKind.Cadential)] = new(
            PitchConstraint.ModalAmbitus, // Standardized Cadence (Clause)
            PhraseBehavior.Formulaic,
            PitchConstraint.Finalis,
            "Standardized Clause: Formulaic terminal, shared across mode.");

        profiles[(genre, PhraseComponentKind.Exclamatory)] = new(
            PitchConstraint.UpperAmbitus, // Verse Climax (Acme)
            PhraseBehavior.Virtuosic,
            PitchConstraint.UpperAmbitus,
            "Verse Climax: Highest pitches of the entire mode's repertoire.");

        profiles[(genre, PhraseComponentKind.Elaborative)] = new(
            PitchConstraint.ModalAmbitus, // Melismatic Bridge
            PhraseBehavior.Melismatic,
            PitchConstraint.ModalAmbitus,
            "Melismatic Bridge: Transitions between tonal centers.");

        profiles[(genre, PhraseComponentKind.Progressive)] = new(
            PitchConstraint.Tenor,
            PhraseBehavior.Progressive,
            PitchConstraint.UpperAmbitus,
            "Progressive phrase building toward climax.");

        profiles[(genre, PhraseComponentKind.Cauda)] = new(
            PitchConstraint.UpperAmbitus,
            PhraseBehavior.Melismatic,
            PitchConstraint.Finalis,
            "Extended terminal melisma.");
    }

    private static void RegisterTractProfiles(Dictionary<(ChantLevelKind, PhraseComponentKind), PhrasePitchProfile> profiles)
    {
        var genre = ChantLevelKind.Tract;

        // Tract - long, formulaic, penitential (Modes 2 and 8 primarily)
        profiles[(genre, PhraseComponentKind.Intonation)] = new(
            PitchConstraint.Finalis, // Formulaic Initium
            PhraseBehavior.Formulaic,
            PitchConstraint.Tenor,
            "Formulaic Initium: Recurring opening phrase for nearly every verse.");

        profiles[(genre, PhraseComponentKind.StableRecitation)] = new(
            PitchConstraint.Tenor, // Recitation Plate
            PhraseBehavior.Recitation,
            PitchConstraint.Tenor,
            "Recitation Plate: Single pitch for several words before melodic turn.");

        profiles[(genre, PhraseComponentKind.Progressive)] = new(
            PitchConstraint.Tenor, // Intermediate Cadence
            PhraseBehavior.HalfCadence,
            PitchConstraint.Confinalis,
            "Intermediate Cadence: Ends on 4th or 5th degree, open feel.");

        profiles[(genre, PhraseComponentKind.Cadential)] = new(
            PitchConstraint.ModalAmbitus,
            PhraseBehavior.Cadential,
            PitchConstraint.Finalis,
            "Standard terminal cadence.");

        profiles[(genre, PhraseComponentKind.Cauda)] = new(
            PitchConstraint.Tenor, // Final Melisma
            PhraseBehavior.Melismatic,
            PitchConstraint.Finalis,
            "Final Melisma (Cauda): Exceptionally long on last syllable of final verse.");

        // Iterative for verse repetition
        profiles[(genre, PhraseComponentKind.Iterative)] = new(
            PitchConstraint.Finalis,
            PhraseBehavior.Formulaic,
            PitchConstraint.Finalis,
            "Verse repetition with formulaic structure.");
    }

    private static void RegisterOffertoryProfiles(Dictionary<(ChantLevelKind, PhraseComponentKind), PhrasePitchProfile> profiles)
    {
        var genre = ChantLevelKind.Offertory;

        // Offertory - elaborate, historically with verses
        profiles[(genre, PhraseComponentKind.Intonation)] = new(
            PitchConstraint.SubFinalis, // Neumatic Opening
            PhraseBehavior.Ascent,
            PitchConstraint.Tenor,
            "Neumatic Opening: More rhythmically varied than Introit.");

        profiles[(genre, PhraseComponentKind.Elaborative)] = new(
            PitchConstraint.Tenor, // Interior Extension
            PhraseBehavior.Iterative,
            PitchConstraint.NonFinalis,
            "Interior Extension: Repeats/varies previous idea, extends duration.");

        profiles[(genre, PhraseComponentKind.Progressive)] = new(
            PitchConstraint.Tenor,
            PhraseBehavior.Progressive,
            PitchConstraint.UpperAmbitus,
            "Progressive development toward climax.");

        profiles[(genre, PhraseComponentKind.StableRecitation)] = new(
            PitchConstraint.Tenor,
            PhraseBehavior.Recitation,
            PitchConstraint.NonFinalis,
            "Sustained recitation.");

        profiles[(genre, PhraseComponentKind.Cadential)] = new(
            PitchConstraint.ModalAmbitus, // Terminal Cadence
            PhraseBehavior.Cadential,
            PitchConstraint.Finalis,
            "Terminal Cadence: Heavy, grounded feel resolving to finalis.");

        profiles[(genre, PhraseComponentKind.Cauda)] = new(
            PitchConstraint.Tenor,
            PhraseBehavior.Melismatic,
            PitchConstraint.Finalis,
            "Terminal melisma.");
    }

    private static void RegisterSequenceProfiles(Dictionary<(ChantLevelKind, PhraseComponentKind), PhrasePitchProfile> profiles)
    {
        var genre = ChantLevelKind.Sequence;

        // Sequence - syllabic, paired strophes (AA BB CC...)
        profiles[(genre, PhraseComponentKind.Intonation)] = new(
            PitchConstraint.Finalis, // Initial unpaired phrase possible
            PhraseBehavior.Metric,
            PitchConstraint.Tenor,
            "Opening phrase, possibly unpaired.");

        profiles[(genre, PhraseComponentKind.Iterative)] = new(
            PitchConstraint.ModalAmbitus, // Sequential Pair (Strophe)
            PhraseBehavior.Iterative,
            PitchConstraint.ModalAmbitus,
            "Sequential Pair: Two phrases with identical melody, different text.");

        profiles[(genre, PhraseComponentKind.Progressive)] = new(
            PitchConstraint.Tenor, // Transitional Couplet
            PhraseBehavior.Ascent,
            PitchConstraint.UpperAmbitus,
            "Transitional Couplet: Shifts range upward to new modal level.");

        profiles[(genre, PhraseComponentKind.StableRecitation)] = new(
            PitchConstraint.Tenor,
            PhraseBehavior.Metric,
            PitchConstraint.NonFinalis,
            "Sustained strophe pairs.");

        profiles[(genre, PhraseComponentKind.Cadential)] = new(
            PitchConstraint.Tenor, // Final Unpaired Phrase
            PhraseBehavior.Cadential,
            PitchConstraint.Finalis,
            "Final Unpaired Phrase: Concluding single phrase (often 'Amen').");

        profiles[(genre, PhraseComponentKind.MelismaticSummary)] = new(
            PitchConstraint.Finalis,
            PhraseBehavior.Formulaic,
            PitchConstraint.Finalis,
            "Amen appendix.");
    }

    private static void RegisterBenedicamusProfiles(Dictionary<(ChantLevelKind, PhraseComponentKind), PhrasePitchProfile> profiles)
    {
        var genre = ChantLevelKind.BenedicamusDomino;

        // Benedicamus Domino - short, formulaic dismissal
        profiles[(genre, PhraseComponentKind.Intonation)] = new(
            PitchConstraint.SubFinalis, // Solemn Initium
            PhraseBehavior.Ascent,
            PitchConstraint.Tenor,
            "Solemn Initium: More elaborate than simple psalm tone.");

        profiles[(genre, PhraseComponentKind.StableRecitation)] = new(
            PitchConstraint.Tenor, // Canticle Mediatio
            PhraseBehavior.Recitation,
            PitchConstraint.Tenor,
            "Canticle Mediatio: More ornamented middle cadence.");

        // Flex Phrase: same restricted-range contract as the antiphon Parenthetical — entry and
        // exit are intentionally the same window (confinalis..tenor, degrees 2..4). The flex is a
        // brief inflection inserted only when the text is exceptionally long; it sits on the upper
        // plateau of the mode and must not dip to finalis or rise above tenor on either side.
        // If you ever widen one bound, widen both, or reclassify the phrase.
        profiles[(genre, PhraseComponentKind.Parenthetical)] = new(
            new PitchConstraint(2, 4), // entry: confinalis..tenor.
            PhraseBehavior.Formulaic,
            new PitchConstraint(2, 4), // exit: confinalis..tenor (same window — restricted range).
            "Flex Phrase: Minor inflection for exceptionally long text.");

        profiles[(genre, PhraseComponentKind.Cadential)] = new(
            PitchConstraint.Tenor, // Solemn Termination
            PhraseBehavior.Cadential,
            PitchConstraint.Finalis,
            "Solemn Termination: Leads back to finalis, adapted to mode.");
    }
}
