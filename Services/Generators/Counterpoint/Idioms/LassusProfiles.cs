using System;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // Lassus's style values (ruling C155 tenth amendment, 2026-12-22).
    //
    // ONE value here is fitted to Lassus, provisionally: the price of the third in
    // the lowest voice (Sonority). Every other is a COPY of Palestrina's. The
    // copies are objects of their own, and the tables that Palestrina's cadence
    // profile leaves unstated are written out, so that a value measured on Lassus
    // can replace its copy here and Palestrina's stands untouched.
    // His other two tables stand beside Palestrina's: the writing technique's
    // (ByLengthPitchTogetherWritingSettings.LassusByMode, where most of the values
    // fitted to Lassus are, in FittedToLassus; and its bar rhythms) and the florid
    // weights (StyleFloridShapeChooser.ByStyle).
    //
    // To state a measured value: Palestrina's record "with { Name = value }", with
    // the figure and its source in a comment, as in StyleProfiles.cs.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>The profile blocks of the style Lassus: copies of Palestrina's, with the
    /// values fitted to Lassus so far.</summary>
    public static class LassusProfiles
    {
        public static MelodicProfile Melodic { get; } = PalestrinaCorpusProfiles.Melodic with { };
        public static RhythmProfile Rhythm { get; } = PalestrinaCorpusProfiles.Rhythm with { };
        public static CadenceProfile Cadence { get; } = PalestrinaCorpusProfiles.Cadence with
        {
            LastBassWaysDorian = PalestrinaLastBassWays.Dorian with { },
            LastBassWaysPhrygian = PalestrinaLastBassWays.Phrygian with { },
            LastBassWaysLydian = PalestrinaLastBassWays.Lydian with { },
            LastBassWaysMixolydian = PalestrinaLastBassWays.Mixolydian with { },
            LastBassWaysAeolian = PalestrinaLastBassWays.Aeolian with { },
            LastBassWaysIonian = PalestrinaLastBassWays.Ionian with { },
            LastCloseProcedures = PalestrinaLastCloseProcedures.ByMode.Select(line => line with { }).ToArray(),
        };
        public static SonorityProfile Sonority { get; } = PalestrinaCorpusProfiles.Sonority with
        {
            // PROVISIONAL (C155 tenth amendment, first amendment, 2026-12-22).
            // Lassus puts the root in the lowest voice more often than Palestrina: 91% of
            // the time of his complete triads (his six Masses 81 to 95), against 76. The
            // program's pieces with Palestrina's 100: 57.7; with 1500 and the values of
            // FittedToLassus: 74.1. Lassus's range is not reached; 2500 brought it no
            // further. By the first technique (ByRhythmFigureFirst) 70.7 → 75.5, and as
            // many pieces were finished.
            ThirdInLowestVoicePrice = 1500,
        };
        public static TextureProfile Texture { get; } = PalestrinaCorpusProfiles.Texture with { };
        public static ImitationProfile Imitation { get; } = PalestrinaCorpusProfiles.Imitation with
        {
            EntryLagWeights = PalestrinaCorpusProfiles.Imitation.EntryLagWeights?.ToArray(),
        };
        public static RunProfile Run { get; } = PalestrinaCorpusProfiles.Run with { };
    }

    /// <summary>
    /// Tells a test which of Palestrina's own values the composing code has read
    /// (C155 tenth amendment). A piece in another style that states every value must
    /// read none; the test LassusStyleTests fails, naming the value, when one is read.
    /// In the app nothing listens and nothing is changed by it.
    /// </summary>
    internal static class PalestrinaValueReads
    {
        /// <summary>Called with the name of each of Palestrina's values as it is read;
        /// null, and so silent, outside a test.</summary>
        internal static Action<string>? Probe;

        internal static void Note(string name) => Probe?.Invoke(name);

        internal static T Of<T>(T value, string name)
        {
            Probe?.Invoke(name);
            return value;
        }
    }
}
