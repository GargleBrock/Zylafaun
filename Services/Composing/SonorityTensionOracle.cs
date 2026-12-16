using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Analysis.Harmony;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Composing
{
    // ─────────────────────────────────────────────────────────────────────────
    // The whole-sonority arbiter's measuring instrument (rulings C9-15/25):
    // total tension of an instantaneous note aggregation, measured by a saved
    // harmonic-analyzer asset through the D25 call paths. The system's DEFAULT
    // analyzer is used unless a specific one is passed in.
    //
    // The counterpoint engine works in a ModeContext; the analyzer analyzes
    // against a diatonic key. KeyForMode maps one to the other — an interim
    // approximation by ISS-123's ruling (key-free analysis for modes and
    // chromatic music is the queued extension; until then "we'll just use the
    // default and not worry about the problems inherent in that").
    //
    // Single-threaded only: the analyzer engine's tunable tables are static.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Measures whole-sonority tension for one mode context with one analyzer
    /// asset. Build one per engine run; <see cref="CreatePolicy"/> hands the
    /// engine its delegates.
    /// </summary>
    public sealed class SonorityTensionOracle
    {
        /// <summary>Ruling C9-25's stable-sonority ceiling, restated in the D48/D49
        /// stacked-pair-reading units (ISS-126, 2026-07-29). C9-25 set 8.2 — exactly a
        /// root-position major triad — when spread voicings measured damped; under the
        /// stacked reading every consonant-triad inversion reads its close-position
        /// value (root 8.2/8.6, inversions up to 11.5), so 8.2 would refuse every
        /// inversion and 9 of the 20 stored audits dead-ended. RATIFIED 2026-07-29
        /// (D50.1, amending C9-25): the ceiling is the most tense close-position
        /// consonant triad (minor, second inversion), inclusive — "one consonant
        /// triad, any inversion." The VALUE moves if the analyzer's tables are
        /// retuned, since the ruling states a definition; style-supplied later.</summary>
        public const double StableLimit = 11.5;

        // The span-level tension budget (C9-16's second tier, ISS-124's 450→665
        // constant) was REMOVED at the user's order 2026-08-02: "It doesn't make
        // any musical sense." The C9-16 amendment in RULINGS.md records it. The
        // per-sonority StableLimit above is untouched — it is the note-level tier.

        private readonly DissonanceProfile _analyzer;
        private readonly KeyDiatonic _key;
        private readonly HarmonicIdiomContext? _idiomContext;
        private bool _failureLogged;

        // ── The multiset tension cache (2026-08-27) ─────────────────────
        // Tension depends on nothing but the distinct sorted pitch set —
        // not the column, the voices, or the spelling key (verified over
        // 403 real corpus aggregations, PALESTRINA_TENSION_HEURISTICS §1.3)
        // — so one answer per set is valid for the oracle's whole lifetime
        // (one engine run). The key packs up to eight distinct MIDI pitches
        // one byte each; a rarer wider aggregate just computes uncached. A
        // hit returns the identical stored double, so no composed output
        // can change — only the analyzer work behind it.
        private readonly Dictionary<ulong, double> _tensionCache = new();

        /// <summary>How many aggregations the analyzer actually computed.</summary>
        public long AnalyzerComputations { get; private set; }

        /// <summary>How many aggregations were answered from the cache.</summary>
        public long CacheHits { get; private set; }

        /// <summary>
        /// Ruling C9-15: the passed analyzer wins; otherwise the system's
        /// Default analyzer asset from the store; a pristine in-memory default
        /// only if the store cannot supply one. idiomContext (rulings
        /// D50.3/D50.4): what the idiom/style tells the analysis, supplied by
        /// the caller; null = the default classification.
        /// </summary>
        public SonorityTensionOracle(ModeContext mode, DissonanceProfile? analyzer = null,
            HarmonicIdiomContext? idiomContext = null)
        {
            _analyzer = analyzer
                ?? DissonanceProfileManager.Instance.GetProfile(DissonanceProfile.DefaultName)
                ?? DissonanceProfile.CreateDefault();
            _key = KeyForMode(mode);
            _idiomContext = idiomContext;
        }

        /// <summary>The analyzer asset in use (for the Inspector line).</summary>
        public string AnalyzerName => _analyzer.Name;

        /// <summary>
        /// Maps the engine's mode context to the analyzer's diatonic key: the
        /// finalis pitch class names the tonic (flat spelling on black keys —
        /// modal practice), and the mode symbol comes from matching the pitch-
        /// class set's step pattern from the finalis against the analyzer's
        /// seven-tone mode rows. An empty or non-seven-tone set falls back to
        /// Minor on the finalis (ISS-123 interim).
        /// </summary>
        public static KeyDiatonic KeyForMode(ModeContext mode)
        {
            HarmonicAnalysisService.EnsureInitialized();

            int finalisPc = ((mode.Finalis % 12) + 12) % 12;
            bool black = finalisPc is 1 or 3 or 6 or 8 or 10;
            ToneName tonic = black
                ? Pitch.MidiPCSToNameInChromaticFlatsTable[finalisPc]
                : Pitch.MidiPCSToNameInChromaticSharpsTable[finalisPc];
            Accidental accidental = black
                ? Pitch.MidiPCSToFlatsKeyAccidentalsTable[finalisPc]
                : Pitch.MidiPCSToSharpKeyAccidentalsTable[finalisPc];

            return HarmonicAnalysisService.CreateKey(tonic, accidental, ModeSymbolFor(mode, finalisPc));
        }

        private static Symbol ModeSymbolFor(ModeContext mode, int finalisPc)
        {
            const Symbol fallback = Symbol.Minor;
            if (mode.PitchClasses.IsDefaultOrEmpty) return fallback;

            var pcs = mode.PitchClasses.Select(pc => ((pc % 12) + 12) % 12)
                .Distinct().OrderBy(pc => pc).ToArray();
            if (pcs.Length != 7 || !pcs.Contains(finalisPc)) return fallback;

            // The scale ascending from the finalis, as seven step sizes.
            int start = Array.IndexOf(pcs, finalisPc);
            Span<int> steps = stackalloc int[7];
            for (int k = 0; k < 7; k++)
            {
                int from = pcs[(start + k) % 7];
                int to = pcs[(start + k + 1) % 7];
                steps[k] = ((to - from) + 12) % 12;
            }

            // Match against the seven-tone mode rows (index-locked to Symbol,
            // Major..PhrygianDominant). First match wins.
            for (int row = 0; row <= (int)Symbol.PhrygianDominant - (int)Symbol.Major; row++)
            {
                if (Mode.m_modeArray[row, Mode.MODEARRAY_CARDINALITY_OFFSET] != 7) continue;
                bool match = true;
                for (int k = 0; k < 7 && match; k++)
                    match = Mode.m_modeArray[row, Mode.MODEARRAY_META_DATA_OFFSET + k] == steps[k];
                if (match) return Symbol.Major + row;
            }
            return fallback;
        }

        /// <summary>
        /// Total tension of one aggregation (ruling C9-23: the complete set of
        /// sounding pitches at one onset). Exact duplicates collapse; fewer
        /// than two distinct pitches measure 0 (below the analyzer's contract).
        /// </summary>
        public double Tension(int[] soundingPitches) => Tension(soundingPitches.AsSpan());

        /// <summary>The same over a span (2026-11-04): the sorted distinct set is
        /// built on the stack, and the array the analyzer needs is made only on a
        /// cache miss. The search asks this at every candidate it tests and the
        /// cache answers nearly all of them; the sort-and-copy that stood here ran
        /// on every call.</summary>
        public double Tension(ReadOnlySpan<int> soundingPitches)
        {
            // Insertion into a sorted, duplicate-free buffer: the same set
            // Distinct().OrderBy() produced, for the handful of tones a
            // vertical holds.
            Span<int> buf = soundingPitches.Length <= 16 ? stackalloc int[16] : new int[soundingPitches.Length];
            int n = 0;
            foreach (int p in soundingPitches)
            {
                int i = 0;
                while (i < n && buf[i] < p) i++;
                if (i < n && buf[i] == p) continue;
                for (int j = n; j > i; j--) buf[j] = buf[j - 1];
                buf[i] = p;
                n++;
            }
            if (n < 2) return 0.0;

            ulong key = 0;
            bool cacheable = n <= 8;
            if (cacheable)
            {
                for (int i = 0; i < n; i++)
                    key = (key << 8) | (uint)((buf[i] & 0x7F) + 1);
                if (_tensionCache.TryGetValue(key, out double cached))
                {
                    CacheHits++;
                    return cached;
                }
            }

            int[] canonical = buf.Slice(0, n).ToArray();
            AnalyzerComputations++;
            double t;
            try
            {
                t = HarmonicAnalysisService.TotalTension(_analyzer, canonical,
                    SpellingContext.FromKey(_key), _idiomContext);
            }
            catch (HarmonicAnalysisException ex)
            {
                if (!_failureLogged)
                {
                    _failureLogged = true;
                    TraceLogger.LogInspectorEvent("CounterpointAgents",
                        $"Sonority oracle: analysis failed ({ex.Message}) — such aggregations measure 0.");
                }
                t = 0.0;
            }
            if (cacheable) _tensionCache[key] = t;
            return t;
        }

        /// <summary>Ruling D205: the FUNCTIONAL SPELLING of one aggregation -- pitch
        /// class to the accidental the sonority's own identification implies, in the
        /// model's <see cref="Models.Accidental"/> terms. A major triad on E yields G#
        /// for pitch class 8, never Ab, because the analyzer names the third by its
        /// chord degree and equal temperament supplies the accidental under that letter.
        /// Fewer than two distinct pitches, or an analysis failure, yields an empty map
        /// -- the caller then leaves the notes' spelling untouched.</summary>
        public IReadOnlyDictionary<int, Models.Accidental> SpelledAccidentals(int[] soundingPitches)
        {
            var empty = new Dictionary<int, Models.Accidental>();
            if (soundingPitches is null) return empty;
            int[] canonical = soundingPitches.Distinct().OrderBy(p => p).ToArray();
            if (canonical.Length < 2) return empty;
            try
            {
                var spelled = HarmonicAnalysisService.SpelledPitchClasses(
                    _analyzer, canonical, SpellingContext.FromKey(_key), _idiomContext);
                var map = new Dictionary<int, Models.Accidental>(spelled.Count);
                foreach (var kv in spelled)
                {
                    map[kv.Key] = kv.Value.Accidental switch
                    {
                        Accidental.DoubleFlat => Models.Accidental.DoubleFlat,
                        Accidental.Flat => Models.Accidental.Flat,
                        Accidental.Sharp => Models.Accidental.Sharp,
                        Accidental.DoubleSharp => Models.Accidental.DoubleSharp,
                        _ => Models.Accidental.Natural,
                    };
                }
                return map;
            }
            catch (HarmonicAnalysisException ex)
            {
                if (!_failureLogged)
                {
                    _failureLogged = true;
                    TraceLogger.LogInspectorEvent("CounterpointAgents",
                        $"Sonority oracle: spelling failed ({ex.Message}) -- those notes keep their default spelling.");
                }
                return empty;
            }
        }

        /// <summary>Tension of the aggregation with the element at
        /// <paramref name="dropIndex"/> removed — the leave-one-out probe that
        /// attributes an over-limit excess to one tone (ruling C9-20).</summary>
        public double TensionWithout(int[] soundingPitches, int dropIndex)
            => TensionWithout(soundingPitches.AsSpan(), dropIndex);

        /// <summary>The same over a span (2026-11-06): the engine's pitch set
        /// lives on the stack.</summary>
        public double TensionWithout(ReadOnlySpan<int> soundingPitches, int dropIndex)
        {
            // On the stack (2026-11-04): the search's attribution asks this once
            // per tone of every vertical over the ceiling.
            int m = soundingPitches.Length - 1;
            Span<int> remaining = m <= 16 ? stackalloc int[16] : new int[m];
            for (int i = 0, w = 0; i < soundingPitches.Length; i++)
                if (i != dropIndex) remaining[w++] = soundingPitches[i];
            return Tension(remaining.Slice(0, m));
        }

        // ── The cardinality-aware stable ceiling: REMOVED 2026-08-06 ──
        // A `LimitFor(distinctToneCount)` was added 2026-08-04 on the premise
        // that four sounding tones voicing a consonant triad carry an octave
        // doubling measuring above the three-tone value, so a flat 11.5 would
        // refuse every four-voice consonant close. The premise is false under
        // the D49 stacked-over-lowest reading, and it was MEASURED false
        // (ISS-134, now in ISSUES_RESOLVED.md): every set of 3, 4, 5 or 6
        // distinct pitches within MIDI 48–84 whose pitch-class set is a
        // complete major or minor triad (and every one of the corpus's 150,330
        // major- and minor-triad slices, re-checked 2026-10-24 by the ISS-166 audit)
        // measures exactly one of six values, major 8.20/10.20/11.10 and minor
        // 8.60/10.60/11.50, by INVERSION alone. None exceeds 11.5 at any tone
        // count, in any spacing, with any doubling, because an octave doubling
        // never creates a closer instance pair than the voicing already holds.
        // That is ruling D48 working as ruled. So LimitFor could never differ
        // from StableLimit, and removing it changes no composed output. His
        // ruling 2026-08-06 (RULINGS.md): remove it, keep the flat ceiling; if
        // the pair reading ever returns to SoundingRegisters, re-measure
        // rather than resurrect this construction.

        /// <summary>The engine-facing policy over this oracle.</summary>
        public SonorityPolicy CreatePolicy()
            => new(Tension, TensionWithout, StableLimit);
    }
}
