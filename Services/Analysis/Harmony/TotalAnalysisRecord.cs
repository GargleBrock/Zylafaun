#nullable disable

namespace Zylafaun.Services.Analysis.Harmony
{
    /// <summary>
    /// Which root-finding method produced the root the analysis used — the same fact
    /// the studio shows as the highlight color on the root readout rows. Both when the
    /// two methods agree; Neither when there was no contest (an octave).
    /// </summary>
    public enum RootMethodUsed
    {
        Neither,
        Hindemith,
        StackedThirds,
        Both,
    }

    /// <summary>
    /// The Total Analysis record (ruling D25): everything the Harmonic Analyzer Studio
    /// displays for one analyzed note set, as one value object. The numbers are typed;
    /// the composite rows (rankings, tritones, stacked thirds, root position) are the
    /// exact display strings, built by <see cref="HarmonicAnalysisReadouts"/>. Rows the
    /// studio leaves blank below the chord/interval gates (D24) are empty here too.
    /// Obtained from <see cref="HarmonicAnalysisService.TotalAnalysis"/>.
    /// </summary>
    public sealed class TotalAnalysisRecord
    {
        public string ChordName { get; init; } = "";

        /// <summary>The Hindemith (interval-ranking) root, spelled with octave; "" when none.</summary>
        public string HindemithRootName { get; init; } = "";

        /// <summary>The stacked-thirds root, spelled with octave; "" for an octave input.</summary>
        public string ThirdsRootName { get; init; } = "";

        /// <summary>Which method's candidate the analysis selected (the studio's highlight).</summary>
        public RootMethodUsed RootMethod { get; init; }

        /// <summary>The selected root — the sounding note the analysis chose; null when none.</summary>
        public Pitch ChordRoot { get; init; }

        /// <summary>The selected root, spelled with octave; "" when none.</summary>
        public string ChordRootName { get; init; } = "";

        /// <summary>The Hindemith root's pitch class (0–11), read from the interval-ranking
        /// method's own winner regardless of which method the selected root followed; -1 when
        /// the method produced none.</summary>
        public int HindemithRootPc { get; init; } = -1;

        /// <summary>The interval-series rank of the best interval in the set — the interval the
        /// Hindemith root was read from. Lower = a stronger interval = a more firmly felt root
        /// (the fifth outranks the fourth, the fourth the thirds, and so on down the series).
        /// -1 when no ranking ran (an octave, a single tone).</summary>
        public double HindemithRootRank { get; init; } = -1;

        /// <summary>The analyzer's numeric root strength of the selected root's rectified row —
        /// the same number the cursor-chord window prints as "Root strength". -1 when no
        /// rectified rows exist (the octave).</summary>
        public double RootStrength { get; init; } = -1;

        public double Turbulence { get; init; }
        public double Resonance { get; init; }

        /// <summary>Turbulence + Resonance (ruling D24) — the studio's bold total row.</summary>
        public double TotalTension { get; init; }

        /// <summary>The root-position arrangement, D23 added tones included; "" for non-chords.</summary>
        public string NotesInRootPosition { get; init; } = "";

        public string ChordCode { get; init; } = "";
        public string Rankings { get; init; } = "";
        public string Tritones { get; init; } = "";
        public int TritoneUniqueCount { get; init; }
        public int TritoneSimpleCount { get; init; }
        public int TritoneTotalCount { get; init; }
        public string StackedThirds { get; init; } = "";

        /// <summary>
        /// Which root-finding method the SELECTED ROOT came from. Since ruling D101
        /// (2026-08-04) the selected root can follow the profile's root-method
        /// preference while the naming row keeps the old arbitration, so the answer is
        /// derived by comparing the selected root's PITCH CLASS to each method's own
        /// root — not by comparing rows.
        /// </summary>
        public static RootMethodUsed RootMethodOf(HarmonicAnalyzer an)
        {
            if (an.ChordRootIdx < 0 || an.Notes == null
                || an.ChordRootIdx >= an.Notes.Length) return RootMethodUsed.Neither;
            // The octave never ran the root machinery (root = the lower tone
            // by rule; no rectified rows) — no contest, neither highlights.
            if (an.RectifiedChords == null) return RootMethodUsed.Neither;
            int rootPc = ((an.Notes[an.ChordRootIdx].m_pitch.Midi % 12) + 12) % 12;
            bool hindemith = an.ChordRootSans8veIdxHindemith >= 0
                && an.ChordRootSans8veIdxHindemith < an.Notes.Length
                && ((an.Notes[an.ChordRootSans8veIdxHindemith].m_pitch.Midi % 12) + 12) % 12 == rootPc;
            bool thirds = an.RectifiedChords != null && an.RectifiedChordIdx_Stckd3rds >= 0
                && ((an.RectifiedChords[an.RectifiedChordIdx_Stckd3rds, 0].Midi % 12) + 12) % 12 == rootPc;
            if (hindemith && thirds) return RootMethodUsed.Both;
            if (hindemith) return RootMethodUsed.Hindemith;
            if (thirds) return RootMethodUsed.StackedThirds;
            return RootMethodUsed.Neither;
        }

        /// <summary>
        /// Builds the record from a completed analysis, applying the same display gates
        /// the studio applies (D24): chord-only rows empty below 3 pitch classes,
        /// interval rows empty for an octave.
        /// </summary>
        public static TotalAnalysisRecord From(HarmonicAnalyzer an)
        {
            bool isChord = an.PCSCardinality >= 3;
            bool hasIntervalContent = an.PCSCardinality >= 2;
            Pitch root = an.ChordRootIdx >= 0 ? an.Notes[an.ChordRootIdx].m_pitch : null;

            string rootPosition;
            try { rootPosition = isChord ? (an.ChordRootPositionString() ?? "") : ""; }
            catch { rootPosition = ""; }

            int hRootPc = an.ChordRootSans8veIdxHindemith >= 0 && an.Notes != null
                && an.ChordRootSans8veIdxHindemith < an.Notes.Length
                ? ((an.Notes[an.ChordRootSans8veIdxHindemith].m_pitch.Midi % 12) + 12) % 12 : -1;
            double rootStrength = an.SelectedRootRowIdx >= 0 && an.RectifiedChordMetaData != null
                && an.SelectedRootRowIdx < an.RectifiedChordMetaData.Length
                ? an.RectifiedChordMetaData[an.SelectedRootRowIdx].rootStrength : -1;

            return new TotalAnalysisRecord
            {
                HindemithRootPc = hRootPc,
                HindemithRootRank = an.ChordRootRankHindemith,
                RootStrength = rootStrength,
                ChordName = an.ChordName ?? "",
                HindemithRootName = HarmonicAnalysisReadouts.HindemithRootName(an),
                ThirdsRootName = hasIntervalContent ? HarmonicAnalysisReadouts.ThirdsRootName(an) : "",
                RootMethod = RootMethodOf(an),
                ChordRoot = root,
                ChordRootName = HarmonicAnalysisReadouts.SpelledNoteName(root),
                Turbulence = an.Turbulence,
                Resonance = an.Resonance,
                TotalTension = an.TotalTension,
                NotesInRootPosition = rootPosition,
                ChordCode = isChord ? (an.ChordCode ?? "") : "",
                Rankings = hasIntervalContent ? HarmonicAnalysisReadouts.Rankings(an) : "",
                Tritones = hasIntervalContent ? HarmonicAnalysisReadouts.Tritones(an) : "none",
                TritoneUniqueCount = an.TritoneUniqueCount,
                TritoneSimpleCount = an.TritoneSimpleCount,
                TritoneTotalCount = an.TritoneTotalCount,
                StackedThirds = isChord ? HarmonicAnalysisReadouts.StackedThirds(an) : "",
            };
        }
    }
}
