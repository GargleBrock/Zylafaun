#nullable disable

namespace Zylafaun.Services.Analysis.Harmony
{
    /// <summary>
    /// Zylafaun-facing entry point to the ported harmonic/dissonance analyzer.
    ///
    /// Usage:
    ///   var key = HarmonicAnalysisService.CreateKey(ToneName.A, Accidental.None, Symbol.Minor);
    ///   var a1  = HarmonicAnalysisService.Analyze("c e g", key);          // note names
    ///   var a2  = HarmonicAnalysisService.Analyze(new[]{60,64,67}, key);  // MIDI values
    ///   a1.ChordName            // "Major Triad"
    ///   a1.Turbulence           // total dissonance of the note set (Turbulence model)
    ///   a1.NotesTurbulenceShare // each note's contribution
    ///   a1.RootText / a1.ChordRootPositionString() / a1.Tritones ...
    ///
    /// The Turbulence tables are configured by the active <see cref="DissonanceProfile"/>
    /// (see <see cref="DissonanceProfileManager"/>); the saved-asset calls below
    /// (TotalTension / ChordRoot / TotalAnalysis, ruling D25) instead configure the
    /// engine from a given asset for the duration of one call.
    /// Requires a diatonic key (the analyzer's contract) and at least two different
    /// pitches — an interval or an octave qualifies (ruling D24); a unison or single
    /// note throws <see cref="HarmonicAnalysisException"/>.
    /// </summary>
    public static class HarmonicAnalysisService
    {
        private static bool _initialized;
        private static readonly object _initLock = new();
        // Set once the setup has COMPLETED, read before the lock (2026-11-04):
        // every analysis calls EnsureInitialized, and the lock was being taken
        // on every call for the life of the process. A thread arriving during
        // the setup still waits on the lock, as before.
        private static volatile bool _ready;

        /// <summary>
        /// One-time engine setup (interval rankings, accidental tables, active dissonance
        /// profile). Called automatically by CreateKey/Analyze; safe to call repeatedly.
        /// </summary>
        public static void EnsureInitialized()
        {
            if (_ready) return;
            lock (_initLock)
            {
                if (_initialized) return;
                _initialized = true;

                MuUtils.Initialize();
                Intervals.SetIntervalRankings(IntervalRankingSystems.Hindemith);
                Intervals.InitializeMidiFrequencyTable();
                DissonanceProfileManager.Instance.ApplyActiveProfile(); // loads + applies stored tables
                _ready = true;
            }
        }

        /// <summary>
        /// Builds a diatonic key. Mode is a mode Symbol (Symbol.Major, Symbol.Minor,
        /// Symbol.Dorian, ... Symbol.PhrygianDominant).
        /// </summary>
        public static KeyDiatonic CreateKey(ToneName tonic, Accidental accidental, Symbol mode)
        {
            EnsureInitialized();
            if (mode < Symbol.Major || mode > Symbol.PhrygianDominant)
            {
                throw new HarmonicAnalysisException(
                    "CreateKey requires a 7-tone diatonic mode symbol (Symbol.Major .. Symbol.PhrygianDominant).");
            }
            var pitch = new Pitch(tonic, accidental, 4); // octave value is arbitrary for key building
            var key = new KeyDiatonic(mode, pitch);
            Mode.BuildKeyDiatonic(key, mode, pitch);
            return key;
        }

        /// <summary>
        /// Builds a diatonic key from a key-signature marker's raw values: a tonic pitch
        /// class (0..11) and a mode name matching a <see cref="Symbol"/> name ("Major",
        /// "Dorian", ...). A black-key tonic is spelled as a flat — modal practice, the
        /// same convention as SonorityTensionOracle.KeyForMode. Returns null when the
        /// mode name is not a seven-tone diatonic mode symbol.
        /// </summary>
        public static KeyDiatonic CreateKeyFromPitchClass(int tonicPitchClass, string modeName)
        {
            if (!Enum.TryParse(modeName, ignoreCase: true, out Symbol mode)
                || mode < Symbol.Major || mode > Symbol.PhrygianDominant)
            {
                return null;
            }

            int pc = ((tonicPitchClass % 12) + 12) % 12;
            bool black = pc is 1 or 3 or 6 or 8 or 10;
            ToneName tonic = black
                ? Pitch.MidiPCSToNameInChromaticFlatsTable[pc]
                : Pitch.MidiPCSToNameInChromaticSharpsTable[pc];
            Accidental accidental = black
                ? Pitch.MidiPCSToFlatsKeyAccidentalsTable[pc]
                : Pitch.MidiPCSToSharpKeyAccidentalsTable[pc];
            return CreateKey(tonic, accidental, mode);
        }

        /// <summary>
        /// Builds a diatonic key from a key-signature marker's stored NOTE NAME (D404: the
        /// tonic's letter and its alteration), so F♯ major is built as F♯ major — six sharps,
        /// its notes spelled sharp — and G♭ major as G♭ major. A key saved before D404 names
        /// its black-key tonic as a flat, as <see cref="CreateKeyFromPitchClass"/> does.
        /// Returns null when the mode name is not a seven-tone diatonic mode symbol.
        /// </summary>
        public static KeyDiatonic CreateKeyFromSignature(Zylafaun.Models.KeySignature signature)
        {
            if (!Enum.TryParse(signature.Mode, ignoreCase: true, out Symbol mode)
                || mode < Symbol.Major || mode > Symbol.PhrygianDominant)
            {
                return null;
            }

            var tonic = (ToneName)Math.Clamp(signature.TonicLetter, 0, 6);   // both run C = 0 … B = 6
            Accidental accidental = signature.TonicAlteration switch
            {
                <= -2 => Accidental.DoubleFlat,
                -1 => Accidental.Flat,
                1 => Accidental.Sharp,
                >= 2 => Accidental.DoubleSharp,
                _ => Accidental.None
            };
            return CreateKey(tonic, accidental, mode);
        }

        /// <summary>
        /// Analyzes a chord entered as note names or MIDI numbers (the old test app's input
        /// convention — see ChordNoteListParser). forceEnharmonicThirds: null (default) =
        /// use the active dissonance profile's setting.
        /// </summary>
        public static HarmonicAnalyzer Analyze(string noteList, KeyDiatonic key, bool? forceEnharmonicThirds = null)
        {
            EnsureInitialized();
            Note[] notes = ChordNoteListParser.Parse(noteList, key);
            var analyzer = new HarmonicAnalyzer(notes, key);
            analyzer.ForceEnharmonicThirds = forceEnharmonicThirds
                ?? DissonanceProfileManager.Instance.ActiveForceEnharmonicThirds;
            return analyzer;
        }

        /// <summary>
        /// Analyzes an arbitrary combination of MIDI note values (Zylafaun's native pitch
        /// representation). Values are sorted ascending and spelled from the key.
        /// forceEnharmonicThirds: null (default) = use the active dissonance profile's setting.
        /// </summary>
        public static HarmonicAnalyzer Analyze(int[] midiValues, KeyDiatonic key, bool? forceEnharmonicThirds = null)
        {
            EnsureInitialized();
            Note[] notes = ChordNoteListParser.NotesFromMidi(midiValues, key);
            var analyzer = new HarmonicAnalyzer(notes, key);
            analyzer.ForceEnharmonicThirds = forceEnharmonicThirds
                ?? DissonanceProfileManager.Instance.ActiveForceEnharmonicThirds;
            return analyzer;
        }

        /// <summary>
        /// Analyzes MIDI values under a spelling context (ruling D26) and returns the
        /// LIVE analyzer — for callers that need the full analysis surface (the
        /// root-position stack, the rectified chords), which the D25 one-shot calls do
        /// not expose. The chromatic case analyzes over the C-major reference substrate
        /// with enharmonic thirds forced, so the name and root follow the interval
        /// content rather than any key — the key-free best guess. Uses the ambient
        /// active dissonance profile (no per-call asset swap).
        /// </summary>
        public static HarmonicAnalyzer Analyze(int[] midiValues, SpellingContext spelling)
        {
            EnsureInitialized();
            Note[] notes = spelling.BuildNotes(midiValues);
            var analyzer = new HarmonicAnalyzer(notes, spelling.AnalyzerKey)
            {
                ForceEnharmonicThirds = spelling.ForcesEnharmonicThirds
                    || DissonanceProfileManager.Instance.ActiveForceEnharmonicThirds
            };
            analyzer.AnalyzeChord(notes); // the ctor analyzed with the field default; re-run with it in effect
            return analyzer;
        }

        // ------------------------------------------------------------------ saved-asset calls
        //
        // Ruling D25: a harmonic analyzer parameterized and saved as an asset (a
        // DissonanceProfile) is employed by other methods and classes three ways —
        // TotalTension, ChordRoot, TotalAnalysis. Each call configures the engine from
        // the given asset for the duration of the call and then restores the stored
        // active profile, so no caller leaves the engine reconfigured.

        /// <summary>
        /// Employs a saved analyzer asset for just the Total Tension of a note set:
        /// Turbulence + Resonance (ruling D24), the studio's bold total row.
        /// </summary>
        public static double TotalTension(DissonanceProfile analyzer, int[] midiValues, KeyDiatonic key)
            => TotalTension(analyzer, midiValues, SpellingContext.FromKey(key));

        /// <summary>D26 form: the same call under any of the three spelling-context cases.
        /// idiomContext (rulings D50.3/D50.4): what the idiom/style tells this analysis,
        /// supplied by the caller; null = the default classification.</summary>
        public static double TotalTension(DissonanceProfile analyzer, int[] midiValues, SpellingContext spelling,
            HarmonicIdiomContext idiomContext = null)
        {
            try { return AnalyzeWithAsset(analyzer, midiValues, spelling, idiomContext).TotalTension; }
            finally { RestoreActiveProfile(); }
        }

        /// <summary>
        /// Employs a saved analyzer asset for just the Chord Root: the sounding note the
        /// analysis selected as root (for an octave, the lower tone — ruling D24), as its
        /// spelled pitch (letter, accidental, MIDI). Null when no root was selected.
        /// </summary>
        public static Pitch ChordRoot(DissonanceProfile analyzer, int[] midiValues, KeyDiatonic key)
            => ChordRoot(analyzer, midiValues, SpellingContext.FromKey(key));

        /// <summary>D26 form: the same call under any of the three spelling-context cases.
        /// idiomContext (rulings D50.3/D50.4): caller-supplied; null = the default.</summary>
        public static Pitch ChordRoot(DissonanceProfile analyzer, int[] midiValues, SpellingContext spelling,
            HarmonicIdiomContext idiomContext = null)
        {
            try
            {
                HarmonicAnalyzer an = AnalyzeWithAsset(analyzer, midiValues, spelling, idiomContext);
                return an.ChordRootIdx >= 0 ? an.Notes[an.ChordRootIdx].m_pitch : null;
            }
            finally { RestoreActiveProfile(); }
        }

        /// <summary>
        /// Employs a saved analyzer asset for the Total Analysis record — everything the
        /// Harmonic Analyzer Studio displays for the note set, as one value object.
        /// </summary>
        public static TotalAnalysisRecord TotalAnalysis(DissonanceProfile analyzer, int[] midiValues, KeyDiatonic key)
            => TotalAnalysis(analyzer, midiValues, SpellingContext.FromKey(key));

        /// <summary>D26 form: the same call under any of the three spelling-context cases.
        /// idiomContext (rulings D50.3/D50.4): caller-supplied; null = the default.</summary>
        public static TotalAnalysisRecord TotalAnalysis(DissonanceProfile analyzer, int[] midiValues, SpellingContext spelling,
            HarmonicIdiomContext idiomContext = null)
        {
            try { return TotalAnalysisRecord.From(AnalyzeWithAsset(analyzer, midiValues, spelling, idiomContext)); }
            finally { RestoreActiveProfile(); }
        }

        /// <summary>
        /// Ruling D205: employs a saved analyzer asset for just the SPELLING its
        /// identification implies -- pitch class to letter and accidental, one entry
        /// per distinct sounding pitch class. The counterpart of
        /// <see cref="TotalTension"/> for callers that need the notes NAMED the way
        /// the sonority is heard (a major triad on E spells G#, never Ab). Same asset
        /// discipline as the other D25 calls: the engine is configured for the call and
        /// the stored active profile restored afterwards.
        /// </summary>
        public static System.Collections.Generic.IReadOnlyDictionary<int, (ToneName Letter, Accidental Accidental)>
            SpelledPitchClasses(DissonanceProfile analyzer, int[] midiValues, SpellingContext spelling,
                HarmonicIdiomContext idiomContext = null)
        {
            try { return AnalyzeWithAsset(analyzer, midiValues, spelling, idiomContext).SpelledPitchClasses(); }
            finally { RestoreActiveProfile(); }
        }

        private static HarmonicAnalyzer AnalyzeWithAsset(DissonanceProfile analyzer, int[] midiValues, SpellingContext spelling,
            HarmonicIdiomContext idiomContext = null)
        {
            ArgumentNullException.ThrowIfNull(analyzer);
            ArgumentNullException.ThrowIfNull(spelling);
            EnsureInitialized();
            Intervals.ApplyProfile(analyzer); // tables + analytic bias, all read from the asset
            Note[] notes = spelling.BuildNotes(midiValues);
            // D26: the chromatic case forces enharmonic-thirds respelling on — caller
            // spellings carry no scale, so the thirds stack must be free to respell.
            bool forceEnharmonicThirds = spelling.ForcesEnharmonicThirds || analyzer.ForceEnharmonicThirds;
            var an = new HarmonicAnalyzer(notes, spelling.AnalyzerKey)
            {
                ForceEnharmonicThirds = forceEnharmonicThirds,
                // D50.4: the idiom context comes from the caller; absent = the default.
                IdiomContext = idiomContext ?? HarmonicIdiomContext.Default,
            };
            an.AnalyzeChord(notes); // the constructor analyzed with the field defaults; re-run with them in effect
            return an;
        }

        private static void RestoreActiveProfile()
        {
            try { DissonanceProfileManager.Instance.ApplyActiveProfile(); }
            catch { /* the engine keeps the asset's tables until the next successful apply */ }
        }

        /// <summary>
        /// Dissonance-only fast path: total Turbulence of an arbitrary MIDI note set under
        /// the active dissonance profile. No key needed, works for any number of notes
        /// (pairs are summed; octave duplicates count at their sounding register).
        /// </summary>
        public static double Turbulence(params int[] midiValues)
        {
            EnsureInitialized();
            double total = 0;
            for (int i = 0; i < midiValues.Length - 1; i++)
            {
                for (int k = i + 1; k < midiValues.Length; k++)
                {
                    total += Intervals.IntervalTurbulence(midiValues[i], midiValues[k]);
                }
            }
            return total;
        }
    }
}
