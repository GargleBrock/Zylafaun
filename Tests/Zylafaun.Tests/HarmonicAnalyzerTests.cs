using System.Collections.Immutable;
using Xunit;
using Zylafaun.Services.Analysis.Harmony;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Tests for the harmonic/dissonance analyzer ported from the LLM_Music_Tests project.
    /// Chord-name expectations are seeded from that project's TextFile1.txt reference table
    /// and its TestChords manual harness (analyzed, as there, in A minor). Turbulence
    /// expectations are hand-computed from the default profile tables:
    ///   turbulence(pair) = table[interval%12] * octaveSpread[interval/12] * registerFactor
    /// with slope 1.0 giving registerFactor == 1.0 everywhere.
    /// All tests live in one class so xUnit runs them sequentially — the engine's tunable
    /// tables are static (original design) and some tests swap profiles.
    /// </summary>
    public class HarmonicAnalyzerTests
    {
        private static KeyDiatonic AMinor()
        {
            // The old test app's default key: A minor.
            return HarmonicAnalysisService.CreateKey(ToneName.A, Accidental.None, Symbol.Minor);
        }

        private static void UseDefaultProfile()
        {
            Intervals.ApplyProfile(DissonanceProfile.CreateDefault());
        }

        // ------------------------------------------------------------------ chord naming

        [Theory]
        [InlineData("c e g",   "+3.5",   "Major Triad")]
        [InlineData("a c e",   "-3.5",   "Minor Triad")]
        [InlineData("c e g b", "+3.5+7", "Major Seventh")]
        [InlineData("g b d f", "+3.5-7", "Dominant Seventh")]
        // A-C-E-G is the classic Am7 / C6 ambiguity. The original 2023 engine (and the
        // port, as pinned at ISS-090) resolved it under the Triadic bias as C major with
        // an added sixth (+3.5+6, root C), which the name dictionary does not hold ("?").
        // Ruling D201 (2026-08-19) un-pins it: a sixth over the root is never a stack
        // member, and when two roots both accommodate every tone the more compact stack
        // wins — so the set is the seventh chord on A, as his rule states.
        [InlineData("a c e g", "-3.5-7", "Minor Seventh")]
        // D201's worked examples, his own: the measure-7 report's set (G–Bb–D–F is the
        // minor seventh on G, not a Bb added-sixth); a ninth chord needs no sounding
        // seventh; an eleventh chord needs neither seventh nor ninth, and roots on G,
        // whose triad SOUNDS — not on C, whose third would be synthetic. The gap
        // degrees are INTERPOLATED (the stack machinery's synthetic completion tones,
        // left out of displays per D91), so the ninth chord carries a synthetic seventh
        // in its code and the eleventh a synthetic seventh and ninth.
        [InlineData("g bb d f", "-3.5-7", "Minor Seventh")]
        [InlineData("g bb d a", "-3.5-7+9", "Minor Ninth")]
        [InlineData("g b d c",  "+3.5-7+9.11", "Major Eleventh")]
        // His report 2026-10-14: a tritone in the fifth slot coded ".T", which no
        // dictionary entry holds, so every diminished triad read "Minor Fifth" and the
        // half-diminished seventh fell to a degree name. Beethoven 4/i bar 7 beat 4
        // (E Bb Db) is the case he found; spelled E, it seats on Bb.
        [InlineData("b d f",   "-3-5",   "Diminished Triad")]
        [InlineData("g# b d",  "-3-5",   "Diminished Triad")]
        [InlineData("e bb db", "-3-5",   "Diminished Triad")]
        [InlineData("b d f a", "-3-5-7", "Half Diminished Seventh")]
        [InlineData("c e g#",  "+3-6",   "Augmented Triad")]
        // ISS-238 completed: over a minor third and diminished fifth the major sixth is the
        // diminished seventh and seats as the seventh (the one exception to D201).
        [InlineData("b d f ab",   "-3-5+6",   "Diminished Seventh")]
        [InlineData("g# b d f",   "-3-5+6",   "Diminished Seventh")]
        [InlineData("g# b d f a", "-3-5+6-9", "Diminished Ninth")]
        public void NamesDiatonicChords(string noteList, string expectedCode, string expectedName)
        {
            UseDefaultProfile();
            var analyzer = HarmonicAnalysisService.Analyze(noteList, AMinor());

            Assert.Equal(expectedCode, analyzer.ChordCode);
            Assert.Equal(expectedName, analyzer.ChordName);
        }

        [Theory]
        [InlineData("c e g", 0)]   // C
        [InlineData("a c e", 9)]   // A
        [InlineData("g b d f", 7)] // G
        public void FindsChordRoot(string noteList, int expectedRootPitchClass)
        {
            UseDefaultProfile();
            var analyzer = HarmonicAnalysisService.Analyze(noteList, AMinor());

            Assert.True(analyzer.RootMidiIdx >= 0, "analysis failed to select a root");
            Assert.Equal(expectedRootPitchClass, analyzer.RootMidiValue % 12);
        }

        [Fact]
        public void MidiInputMatchesNoteNameInput()
        {
            UseDefaultProfile();
            var key = AMinor();
            var byName = HarmonicAnalysisService.Analyze("c e g", key);
            var byMidi = HarmonicAnalysisService.Analyze(new[] { 48, 52, 55 }, key);

            Assert.Equal(byName.ChordName, byMidi.ChordName);
            Assert.Equal(byName.ChordCode, byMidi.ChordCode);
            Assert.Equal(byName.RootMidiValue, byMidi.RootMidiValue);
            Assert.Equal(byName.Turbulence, byMidi.Turbulence, 10);
        }

        // ISS-122 regression (user-reported 2026-07-25): G3 B3 D4 A4 Bb4 holds both B and
        // Bb, so on several candidate roots two source notes compete for one chord-degree
        // slot and the rectifier drops one — that row's third-stack is SHORTER than the
        // pitch-class count. CalculateRectifiedChordIntervals used to write garbage
        // intervals into the never-filled slots above the row's top, and LogNonChordTones
        // read them: IndexOutOfRangeException. The chord has no dictionary name ("?");
        // the analysis just must complete.
        [Fact]
        public void CollisionShortenedStackAnalyzesWithoutThrowing()
        {
            UseDefaultProfile();
            var analyzer = HarmonicAnalysisService.Analyze(new[] { 55, 59, 62, 69, 70 }, AMinor());

            Assert.True(analyzer.Turbulence > 0, "expected a positive turbulence");
            Assert.True(analyzer.RootMidiIdx >= 0, "analysis failed to select a root");
        }

        // ---------------------------------------------------- old manual-harness inputs

        // The 12 chords from the old app's TestChords cycle. They were exercised
        // interactively; here we assert the analyzer completes without throwing.
        [Theory]
        [InlineData("b d f ab")]
        [InlineData("c eb gb bb d")]
        [InlineData("c eb gb a db")]
        [InlineData("c e g bb db")]
        [InlineData("C-E-G-Bb-D")]
        [InlineData("b e f c")]
        [InlineData("b f# a")]
        [InlineData("c g# d")]
        [InlineData("f b d# g# b")]
        [InlineData("c g# b")]
        [InlineData("c e g# d#")]
        public void TestChordsFromOldHarnessComplete(string noteList)
        {
            UseDefaultProfile();
            var analyzer = HarmonicAnalysisService.Analyze(noteList, AMinor());
            Assert.NotNull(analyzer.ChordName);
            Assert.True(analyzer.Turbulence >= 0);
        }

        // ------------------------------------------------------------------- turbulence

        [Fact]
        public void IntervalTurbulence_MatchesDefaultTable()
        {
            UseDefaultProfile();
            Assert.Equal(1.0,  Intervals.IntervalTurbulence(60, 67), 10); // perfect fifth
            Assert.Equal(11.0, Intervals.IntervalTurbulence(60, 61), 10); // minor second
            Assert.Equal(6.0,  Intervals.IntervalTurbulence(60, 66), 10); // tritone
            Assert.Equal(3.4,  Intervals.IntervalTurbulence(60, 64), 10); // major third
            Assert.Equal(0.0,  Intervals.IntervalTurbulence(60, 72), 10); // octave
        }

        [Fact]
        public void IntervalTurbulence_NoteOrderIsIrrelevant()
        {
            UseDefaultProfile();
            Assert.Equal(
                Intervals.IntervalTurbulence(60, 67),
                Intervals.IntervalTurbulence(67, 60), 10);
        }

        [Fact]
        public void IntervalTurbulence_DampensWithOctaveSpread()
        {
            UseDefaultProfile();
            // Fifth: 1.0; compound fifth (12th, spread 1 octave): 1.0 * 0.9.
            Assert.Equal(0.9, Intervals.IntervalTurbulence(60, 79), 10);
            // Two octaves of spread: 1.0 * 0.8.
            Assert.Equal(0.8, Intervals.IntervalTurbulence(60, 91), 10);
        }

        [Fact]
        public void ChordTurbulence_IsSumOfPairs()
        {
            UseDefaultProfile();
            // C major triad close position: M3 (3.4) + P5 (1.0) + m3 (3.8) = 8.2
            var analyzer = HarmonicAnalysisService.Analyze("c e g", AMinor());
            Assert.Equal(8.2, analyzer.Turbulence, 10);

            Assert.Equal(8.2, HarmonicAnalysisService.Turbulence(60, 64, 67), 10);
        }

        [Fact]
        public void ChordTurbulence_RanksDissonanceSensibly()
        {
            UseDefaultProfile();
            double majorTriad = HarmonicAnalysisService.Turbulence(60, 64, 67);
            double diminished = HarmonicAnalysisService.Turbulence(60, 63, 66);
            double cluster = HarmonicAnalysisService.Turbulence(60, 61, 62);

            Assert.True(majorTriad < diminished, "major triad should be less turbulent than a diminished triad");
            Assert.True(diminished < cluster, "diminished triad should be less turbulent than a chromatic cluster");
        }

        // ------------------------------------------------------------ profile (resource)

        [Fact]
        public void ApplyProfile_ChangesTurbulence_AndDefaultRestoresIt()
        {
            UseDefaultProfile();
            Assert.Equal(6.0, Intervals.IntervalTurbulence(60, 66), 10);

            var custom = DissonanceProfile.CreateDefault();
            custom.Name = "TritoneIsConsonant";
            custom.IntervalTurbulence[6] = 0.0;
            Intervals.ApplyProfile(custom);

            Assert.Equal(0.0, Intervals.IntervalTurbulence(60, 66), 10);

            UseDefaultProfile();
            Assert.Equal(6.0, Intervals.IntervalTurbulence(60, 66), 10);
        }

        [Fact]
        public void Profile_Validation_RejectsBadShapes()
        {
            var p = DissonanceProfile.CreateDefault();
            p.IntervalTurbulence = new double[5];
            Assert.Throws<HarmonicAnalysisException>(() => p.Validate());

            var p2 = DissonanceProfile.CreateDefault();
            p2.OctaveSpreadScalingFactors = null;
            Assert.Throws<HarmonicAnalysisException>(() => p2.Validate());

            var p3 = DissonanceProfile.CreateDefault();
            p3.Name = " ";
            Assert.Throws<HarmonicAnalysisException>(() => p3.Validate());
        }

        [Fact]
        public void Profile_CloneIsIndependent()
        {
            var a = DissonanceProfile.CreateDefault();
            var b = a.Clone();
            b.IntervalTurbulence[6] = 99;
            Assert.Equal(6.0, a.IntervalTurbulence[6]);
        }

        // -------------------------------------------------- intervals + resonance (D24)

        // Two different pitches are a valid interval (ruling D24) and are named as one.
        [Theory]
        [InlineData(new[] { 60, 64 }, "Major Third", 60, 3.4)]
        [InlineData(new[] { 60, 63 }, "Minor Third", 60, 3.8)]
        [InlineData(new[] { 60, 67 }, "Perfect Fifth", 60, 1.0)]
        [InlineData(new[] { 60, 61 }, "Minor Second", 61, 19.6)] // m2's root = the UPPER tone;
        // turbulence = the D50.2 dyad floor 8.6 + 1.0 × 11.0 (a dissonant dyad is lifted)
        public void IntervalInputIsAnalyzedAndNamed(int[] midi, string name, int rootMidi, double turbulence)
        {
            UseDefaultProfile();
            var an = HarmonicAnalysisService.Analyze(midi, AMinor());
            Assert.Equal(name, an.ChordName);
            Assert.Equal(rootMidi, an.RootMidiValue);
            Assert.Equal(turbulence, an.Turbulence, 10);
        }

        // The octave is a valid interval (the first overtone), rooted on its lower tone,
        // with exactly zero turbulence and zero resonance. A unison (or a single note)
        // is NOT an interval and is refused (ruling D24).
        [Theory]
        [InlineData(new[] { 60, 72 })]
        [InlineData(new[] { 48, 72 })]
        [InlineData(new[] { 48, 60, 72 })]
        public void OctaveInputIsAccepted(int[] midi)
        {
            UseDefaultProfile();
            var an = HarmonicAnalysisService.Analyze(midi, AMinor());
            Assert.Equal("Octave", an.ChordName);
            Assert.Equal(midi[0], an.RootMidiValue);
            Assert.Equal(0.0, an.Turbulence, 10);
            Assert.Equal(0.0, an.Resonance, 10);
        }

        [Theory]
        [InlineData(new[] { 60, 60 })]
        [InlineData(new[] { 60 })]
        public void UnisonAndSingleNoteAreRejected(int[] midi)
        {
            UseDefaultProfile();
            Assert.Throws<HarmonicAnalysisException>(
                () => HarmonicAnalysisService.Analyze(midi, AMinor()));
        }

        // Resonance (ruling D24): departure from the root's overtone series. The major
        // triad's tones all lie in the root's low partials (0); the minor triad's third
        // is series-foreign (0.4 in the drafted default table) — the edge that separates
        // minor quality from major, which pairwise turbulence cannot see (both sum 8.2).
        [Fact]
        public void ResonanceSeparatesMinorQualityFromMajor()
        {
            UseDefaultProfile();
            var major = HarmonicAnalysisService.Analyze(new[] { 60, 64, 67 }, AMinor());
            var minor = HarmonicAnalysisService.Analyze(new[] { 60, 63, 67 }, AMinor());

            Assert.Equal(major.Turbulence, minor.Turbulence, 10); // pairwise sums tie
            Assert.Equal(0.0, major.Resonance, 10);
            Assert.Equal(0.4, minor.Resonance, 10);
            Assert.True(major.Turbulence + major.Resonance < minor.Turbulence + minor.Resonance,
                "the major triad's total tension should sit below the minor triad's");
        }

        // Zeroing the resonance table restores the pure pairwise model exactly.
        [Fact]
        public void ZeroedResonanceTableRestoresPureModel()
        {
            var zeroed = DissonanceProfile.CreateDefault();
            zeroed.Name = "NoResonance";
            for (int i = 0; i < 12; i++) zeroed.RootResonance[i] = 0.0;
            Intervals.ApplyProfile(zeroed);

            var minor = HarmonicAnalysisService.Analyze(new[] { 60, 63, 67 }, AMinor());
            Assert.Equal(0.0, minor.Resonance, 10);
            Assert.Equal(8.2, minor.Turbulence, 10);

            UseDefaultProfile();
        }

        [Fact]
        public void Profile_Validation_RejectsBadResonanceTable()
        {
            var p = DissonanceProfile.CreateDefault();
            p.RootResonance = new double[5];
            Assert.Throws<HarmonicAnalysisException>(() => p.Validate());
        }

        // ---------------------------------------------------- slot contentions (D23)

        // D23 (ruling 2026-07-26): a tone the winning stack cannot seat is an ADDED
        // tone — kept in the root-position arrangement and the name, spelled by the key.
        // C4 E4 G4 Ab4 A4: Ab and G contend for the seventh above root A; G carries the
        // slot's proper letter, Ab is added.
        [Fact]
        public void CollisionChord_NamesAndShowsAddedTone()
        {
            UseDefaultProfile();
            // D101 second amendment (2026-12-22): the stack on A is read where the notes sound in
            // its order, A lowest (A3 C4 E4 G4, with the Ab4 the stack cannot seat left out of
            // the comparison).
            var an = HarmonicAnalysisService.Analyze(new[] { 57, 60, 64, 67, 68 }, AMinor());
            Assert.Equal("Minor Seventh + Ab", an.ChordName);
            Assert.EndsWith("Ab", an.ChordRootPositionString());

            // The same note names with C lowest (C4 E4 G4 Ab4 A4, this test's chord until the
            // amendment) are not in the stack's order: root and name are read on the Hindemith
            // root C, and the added tone is still named.
            var onC = HarmonicAnalysisService.Analyze(new[] { 60, 64, 67, 68, 69 }, AMinor());
            Assert.Equal(0, onC.RootMidiValue % 12);
            Assert.Equal("Major Thirteenth + Ab", onC.ChordName);
            Assert.EndsWith("Ab", onC.ChordRootPositionString());
        }

        // D23 tie-break: two SAME-letter tones contending for one slot seat the one
        // whose complete arrangement is less turbulent — F-A-C + Ab above (24.42) beats
        // F-Ab-C + A above (25.46): "FAC wins" (his ruling).
        [Fact]
        public void SameLetterContention_SeatsCalmerArrangement()
        {
            UseDefaultProfile();
            var an = HarmonicAnalysisService.Analyze(new[] { 56, 57, 60, 65, 69 }, AMinor());
            Assert.Equal("Major Triad + Ab", an.ChordName);
        }

        // ------------------------------------------------------------------- validation

        [Fact]
        public void RejectsMissingKey()
        {
            UseDefaultProfile();
            var key = AMinor();
            var notes = ChordNoteListParser.Parse("c e g", key);
            Assert.Throws<HarmonicAnalysisException>(() => new HarmonicAnalyzer(notes, null));
        }

        [Fact]
        public void RejectsEmptyInput()
        {
            Assert.Throws<HarmonicAnalysisException>(
                () => HarmonicAnalysisService.Analyze("   ", AMinor()));
        }

        // ------------------------------------------------------------------ note parsing

        [Fact]
        public void ParsesAscendingConvention()
        {
            // "a c e" in A minor: a4=57, then c and e are placed above the previous note.
            var notes = ChordNoteListParser.Parse("a c e", AMinor());
            Assert.Equal(3, notes.Length);
            Assert.Equal(57, notes[0].m_pitch.Midi);
            Assert.Equal(60, notes[1].m_pitch.Midi);
            Assert.Equal(64, notes[2].m_pitch.Midi);
        }

        [Fact]
        public void ParsesAccidentals()
        {
            var notes = ChordNoteListParser.Parse("c eb g", AMinor());
            Assert.Equal(48, notes[0].m_pitch.Midi);
            Assert.Equal(51, notes[1].m_pitch.Midi); // E flat
            Assert.Equal(55, notes[2].m_pitch.Midi);
        }

        [Fact]
        public void ParsesMidiNumberList()
        {
            var notes = ChordNoteListParser.Parse("60, 64, 67", AMinor());
            Assert.Equal(new[] { 60, 64, 67 }, new[] { notes[0].m_pitch.Midi, notes[1].m_pitch.Midi, notes[2].m_pitch.Midi });
        }

        // ------------------------------------------------- saved-asset calls (D25)

        // D25 (ruling 2026-07-26): a saved analyzer asset is employed three ways —
        // TotalTension, ChordRoot, TotalAnalysis. Each call configures the engine
        // from the asset and restores the stored active profile afterward.

        [Fact]
        public void AssetCall_TotalTension_IsTurbulencePlusResonance()
        {
            var asset = DissonanceProfile.CreateDefault();
            double total = HarmonicAnalysisService.TotalTension(asset, new[] { 60, 64, 67 }, AMinor());
            var record = HarmonicAnalysisService.TotalAnalysis(asset, new[] { 60, 64, 67 }, AMinor());

            Assert.Equal(record.Turbulence + record.Resonance, record.TotalTension, 10);
            Assert.Equal(record.TotalTension, total, 10);
            // The D24 pin: a default-profile major triad totals 8.20 (turbulence 8.2,
            // resonance 0 — major third and fifth sit in the root's overtone series).
            Assert.Equal(8.2, total, 10);
        }

        [Fact]
        public void AssetCall_ChordRoot_ReturnsTheSelectedRoot()
        {
            var asset = DissonanceProfile.CreateDefault();
            Pitch root = HarmonicAnalysisService.ChordRoot(asset, new[] { 60, 64, 67 }, AMinor());

            Assert.NotNull(root);
            Assert.Equal(60, root.Midi);
            Assert.Equal(ToneName.C, root.ToneName);
        }

        [Fact]
        public void AssetCall_TotalAnalysis_MirrorsTheStudioReadouts()
        {
            var asset = DissonanceProfile.CreateDefault();
            var r = HarmonicAnalysisService.TotalAnalysis(asset, new[] { 60, 64, 67 }, AMinor());

            Assert.Equal("Major Triad", r.ChordName);
            Assert.Equal("+3.5", r.ChordCode);
            Assert.Equal("C4", r.ChordRootName);
            Assert.Equal("C4", r.HindemithRootName);
            Assert.Equal("C4", r.ThirdsRootName);
            Assert.NotEqual(RootMethodUsed.Neither, r.RootMethod);
            Assert.Equal("none", r.Tritones);
            Assert.Equal(0, r.TritoneTotalCount);
            Assert.StartsWith("C", r.NotesInRootPosition);
            Assert.False(string.IsNullOrEmpty(r.Rankings));
            Assert.False(string.IsNullOrEmpty(r.StackedThirds));
        }

        // D24: an octave is a valid interval — root = the lower tone, tension 0, no
        // root contest, chord-only rows blank.
        [Fact]
        public void AssetCall_Octave_RootIsTheLowerTone_ChordRowsBlank()
        {
            var asset = DissonanceProfile.CreateDefault();
            var r = HarmonicAnalysisService.TotalAnalysis(asset, new[] { 60, 72 }, AMinor());

            Assert.Equal("Octave", r.ChordName);
            Assert.Equal(60, r.ChordRoot.Midi);
            Assert.Equal(0.0, r.TotalTension, 10);
            Assert.Equal(RootMethodUsed.Neither, r.RootMethod);
            Assert.Equal(string.Empty, r.NotesInRootPosition);
            Assert.Equal(string.Empty, r.ChordCode);
            Assert.Equal(string.Empty, r.StackedThirds);
            Assert.Equal(string.Empty, r.Rankings);
        }

        // An asset call must not leave the engine reconfigured: after employing an
        // all-zero asset, the engine computes with the stored active profile again.
        [Fact]
        public void AssetCall_RestoresTheActiveProfileAfterward()
        {
            DissonanceProfileManager.Instance.ApplyActiveProfile();
            double reference = HarmonicAnalysisService.Turbulence(60, 63, 67);

            var zeroed = DissonanceProfile.CreateDefault();
            zeroed.Name = "AllZero (test)";
            System.Array.Clear(zeroed.IntervalTurbulence, 0, zeroed.IntervalTurbulence.Length);
            System.Array.Clear(zeroed.RootResonance, 0, zeroed.RootResonance.Length);
            double zeroTension = HarmonicAnalysisService.TotalTension(zeroed, new[] { 60, 63, 67 }, AMinor());

            double after = HarmonicAnalysisService.Turbulence(60, 63, 67);

            Assert.Equal(0.0, zeroTension, 10);
            Assert.Equal(reference, after, 10);

            UseDefaultProfile();
        }

        // Octave-doubling regression (found 2026-07-27 by the counterpoint
        // engine's whole-sonority calls): with a pitch class doubled in another
        // octave, the note count exceeds the pitch-class count, and the
        // Hindemith root pass indexed the sans-octave map with a full-note
        // index — IndexOutOfRangeException. Doubled chords must analyze.
        [Theory]
        [InlineData(new[] { 50, 62, 65, 69 })]  // D minor, root doubled at the octave
        [InlineData(new[] { 62, 65, 69, 74 })]  // doubling above
        [InlineData(new[] { 50, 57, 62, 65, 69 })] // five sounding, two doublings of D/A
        public void OctaveDoubledChords_AnalyzeWithoutThrowing(int[] midi)
        {
            UseDefaultProfile();
            var analyzer = HarmonicAnalysisService.Analyze(midi, AMinor());
            Assert.True(analyzer.RootMidiIdx >= 0, "analysis failed to select a root");
            Assert.True(analyzer.TotalTension >= 0);
        }

        // ------------------------------------- the sonority oracle (rulings C9-15/20/25)
        // The counterpoint engine's whole-sonority arbiter: tension via the
        // Default analyzer asset, mode context mapped to the analyzer's key.

        private static ModeContext DDorian() => new(
            Finalis: 62,
            PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11),
            AllowFicta: true);

        [Fact]
        public void Oracle_MapsDDorian_ToTheDorianKeyOnD()
        {
            var key = SonorityTensionOracle.KeyForMode(DDorian());
            Assert.Equal(ToneName.D, key.m_rootToneName);
            Assert.Equal(Accidental.None, key.m_rootAccidental);
            Assert.Equal(Symbol.Dorian, key.KeyMode);
        }

        // ISS-126 interim ceiling (2026-07-29, [DESIGNER] pending the user's C9-25
        // amendment): under the D48/D49 stacked pair reading every consonant-triad
        // inversion reads its close-position value (root 8.2/8.6, inversions up to
        // 11.5), so the stable ceiling sits at 11.5 — the most tense close-position
        // consonant triad, inclusive — and all triad inversions are stable.
        [Fact]
        public void Oracle_AllConsonantTriadInversions_SitWithinTheStableLimit()
        {
            var oracle = new SonorityTensionOracle(DDorian(), DissonanceProfile.CreateDefault());
            Assert.Equal(8.2, oracle.Tension(new[] { 60, 64, 67 }), 10);  // major, root position
            Assert.Equal(11.5, oracle.Tension(new[] { 67, 72, 75 }), 10); // minor, second inversion
            Assert.Equal(SonorityTensionOracle.StableLimit,
                oracle.Tension(new[] { 67, 72, 75 }), 10);                // the ceiling = that triad, inclusive
            foreach (int[] triad in new[]
            {
                new[] { 60, 64, 67 }, new[] { 64, 67, 72 }, new[] { 67, 72, 76 },
                new[] { 60, 63, 67 }, new[] { 63, 67, 72 }, new[] { 67, 72, 75 },
            })
                Assert.True(oracle.Tension(triad) <= SonorityTensionOracle.StableLimit);
        }

        [Fact]
        public void Oracle_OverLimitSonority_LeaveOneOutNamesTheClashingTone()
        {
            var oracle = new SonorityTensionOracle(DDorian(), DissonanceProfile.CreateDefault());
            int[] chord = { 60, 61, 67 }; // C, D-flat, G — the semitone clash rides a fifth

            double total = oracle.Tension(chord);
            Assert.True(total > SonorityTensionOracle.StableLimit,
                $"the clash sonority should exceed the stable limit (got {total})");

            // The D-flat's removal drops the most tension, and what remains
            // (the bare fifth) is back inside the limit.
            double dropC = total - oracle.TensionWithout(chord, 0);
            double dropDb = total - oracle.TensionWithout(chord, 1);
            double dropG = total - oracle.TensionWithout(chord, 2);
            Assert.True(dropDb > dropC && dropDb > dropG,
                $"D-flat should carry the excess (drops C {dropC:F2} / Db {dropDb:F2} / G {dropG:F2})");
            Assert.True(oracle.TensionWithout(chord, 1) <= SonorityTensionOracle.StableLimit);
        }

        [Fact]
        public void Oracle_FewerThanTwoDistinctPitches_MeasureZero()
        {
            var oracle = new SonorityTensionOracle(DDorian(), DissonanceProfile.CreateDefault());
            Assert.Equal(0.0, oracle.Tension(new int[0]), 10);
            Assert.Equal(0.0, oracle.Tension(new[] { 62 }), 10);
            Assert.Equal(0.0, oracle.Tension(new[] { 62, 62 }), 10); // exact unison collapses
        }

        // ------------------------------------------------ spelling contexts (D26)

        // D26 (ruling 2026-07-26): the asset calls' key argument generalizes to a
        // three-case spelling context — diatonic key / mode + final / chromatic with
        // caller-supplied spellings (which forces enharmonic-thirds respelling on).

        [Fact]
        public void SpellingContext_ModeAndFinal_MatchesTheEquivalentKey()
        {
            var asset = DissonanceProfile.CreateDefault();
            var byKey = HarmonicAnalysisService.TotalAnalysis(asset, new[] { 62, 65, 69 },
                HarmonicAnalysisService.CreateKey(ToneName.D, Accidental.None, Symbol.Dorian));
            var byMode = HarmonicAnalysisService.TotalAnalysis(asset, new[] { 62, 65, 69 },
                SpellingContext.FromMode(Symbol.Dorian, ToneName.D));

            Assert.Equal(byKey.ChordName, byMode.ChordName);
            Assert.Equal(byKey.ChordRootName, byMode.ChordRootName);
            Assert.Equal(byKey.NotesInRootPosition, byMode.NotesInRootPosition);
            Assert.Equal(byKey.TotalTension, byMode.TotalTension, 10);
        }

        // The caller spells 63 as D# (a chromatic idiom's sharp convention). The forced
        // enharmonic-thirds respelling must still find the minor triad on C, while the
        // readouts keep the caller's letters for the sounding notes.
        [Fact]
        public void SpellingContext_Chromatic_AnalyzesCallerSpelledNotes()
        {
            var asset = DissonanceProfile.CreateDefault();
            var spelling = new System.Collections.Generic.Dictionary<int, SpellingContext.NoteSpelling>
            {
                [60] = new(ToneName.C, Accidental.None),
                [63] = new(ToneName.D, Accidental.Sharp),
                [67] = new(ToneName.G, Accidental.None),
            };
            var r = HarmonicAnalysisService.TotalAnalysis(asset, new[] { 60, 63, 67 },
                SpellingContext.Chromatic(spelling));

            Assert.Equal("Minor Triad", r.ChordName);
            Assert.Equal(60, r.ChordRoot.Midi);
            // The minor triad's D24 pin: turbulence 8.2 + minor-third resonance 0.4.
            Assert.Equal(8.6, r.TotalTension, 10);
            // D205 (2026-08-20): the identification governs the spelling, so the minor
            // triad on C spells its third as an E-letter, Eb4, not D#4. The chromatic
            // context has always DOCUMENTED that enharmonic-thirds respelling is forced
            // on for exactly this case (SpellingContext case 3); until D205 the function
            // that performs it was never called from anywhere, and this line pinned that.
            Assert.Contains("Eb4", r.Rankings);
        }

        [Fact]
        public void SpellingContext_Chromatic_RefusesAMissingOrWrongSpelling()
        {
            var asset = DissonanceProfile.CreateDefault();
            var missing = new System.Collections.Generic.Dictionary<int, SpellingContext.NoteSpelling>
            {
                [60] = new(ToneName.C, Accidental.None),
                [67] = new(ToneName.G, Accidental.None),
            };
            Assert.Throws<HarmonicAnalysisException>(() => HarmonicAnalysisService.TotalAnalysis(
                asset, new[] { 60, 63, 67 }, SpellingContext.Chromatic(missing)));

            var wrong = new System.Collections.Generic.Dictionary<int, SpellingContext.NoteSpelling>
            {
                [60] = new(ToneName.C, Accidental.None),
                [63] = new(ToneName.D, Accidental.None), // D natural sounds at 62, not 63
                [67] = new(ToneName.G, Accidental.None),
            };
            Assert.Throws<HarmonicAnalysisException>(() => HarmonicAnalysisService.TotalAnalysis(
                asset, new[] { 60, 63, 67 }, SpellingContext.Chromatic(wrong)));
        }

        // --------------------------- the stacked pair reading (rulings D48/D49, ISS-126)

        // D48.3: spacing must not move a root-position triad. Close, open, and wide
        // voicings of the same root-position chord read one number.
        [Theory]
        [InlineData(new[] { 60, 63, 67 }, 8.6)]  // C minor, close
        [InlineData(new[] { 48, 55, 63 }, 8.6)]  // C minor, open (was 9.62 sounding-registers)
        [InlineData(new[] { 48, 63, 79 }, 8.6)]  // C minor, wide (was 7.68 sounding-registers)
        [InlineData(new[] { 60, 64, 67 }, 8.2)]  // C major, close
        [InlineData(new[] { 48, 55, 64 }, 8.2)]  // C major, open
        [InlineData(new[] { 48, 64, 79 }, 8.2)]  // C major, wide
        public void StackedReading_SpacingCannotMoveARootPositionTriad(int[] midi, double expected)
        {
            var asset = DissonanceProfile.CreateDefault();
            Assert.Equal(expected, HarmonicAnalysisService.TotalTension(asset, midi, AMinor()), 10);
        }

        // D48.2: inversion (which pitch class sounds lowest) legitimately changes tension.
        [Fact]
        public void StackedReading_InversionsKeepTheirDistinctValues()
        {
            var asset = DissonanceProfile.CreateDefault();
            Assert.Equal(8.6,  HarmonicAnalysisService.TotalTension(asset, new[] { 60, 63, 67 }, AMinor()), 10);
            Assert.Equal(10.6, HarmonicAnalysisService.TotalTension(asset, new[] { 63, 67, 72 }, AMinor()), 10);
            Assert.Equal(11.5, HarmonicAnalysisService.TotalTension(asset, new[] { 67, 72, 75 }, AMinor()), 10);
        }

        // D47.3: an octave doubling that does not change the lowest pitch class or
        // narrow a dissonant clash is inert — above or below.
        [Theory]
        [InlineData(new[] { 64, 72 },         new[] { 64, 72, 84 })]     // m6 dyad + C doubled above
        [InlineData(new[] { 64, 72 },         new[] { 52, 64, 72 })]     // m6 dyad + E doubled below
        [InlineData(new[] { 60, 64, 67 },     new[] { 60, 64, 67, 72 })] // C major + C above
        [InlineData(new[] { 60, 64, 67 },     new[] { 48, 60, 64, 67 })] // C major + C below
        [InlineData(new[] { 59, 60 },         new[] { 59, 60, 72 })]     // m2 + C above
        [InlineData(new[] { 59, 60 },         new[] { 47, 59, 60 })]     // m2 + B below (closest clash still B3-C4)
        public void StackedReading_OctaveDoublingsAreInert(int[] bare, int[] doubled)
        {
            var asset = DissonanceProfile.CreateDefault();
            Assert.Equal(
                HarmonicAnalysisService.TotalTension(asset, bare, AMinor()),
                HarmonicAnalysisService.TotalTension(asset, doubled, AMinor()), 10);
        }

        // D49.2: the closest sounding clash counts. B3+C5 is a damped minor ninth;
        // adding C4 puts a true semitone against the B, and the total rises. Values
        // include the D50.2 dyad floor (8.6 + 1.0 × pair value on a dissonant dyad).
        [Fact]
        public void StackedReading_ADoublingThatNarrowsTheClashRaisesTheTotal()
        {
            var asset = DissonanceProfile.CreateDefault();
            double ninth = HarmonicAnalysisService.TotalTension(asset, new[] { 59, 72 }, AMinor());
            double withSemitone = HarmonicAnalysisService.TotalTension(asset, new[] { 59, 60, 72 }, AMinor());

            Assert.Equal(19.3, ninth, 10);        // 8.6 + (11.0 * 0.9 spread) + 0.8 resonance
            Assert.Equal(20.4, withSemitone, 10); // 8.6 + 11.0 undamped + 0.8 resonance
            Assert.True(withSemitone > ninth);
        }

        // ------------------------------ the dissonant-dyad floor (ruling D50.2, affine)

        // His rule: no dissonant dyad rates below a minor triad; D48.1 puts the minor
        // triad's least tension (root position) at 8.6. The affine form lifts every
        // dissonant dyad above the whole close-position triad family (top 11.5).
        [Theory]
        [InlineData(new[] { 59, 60 })] // m2
        [InlineData(new[] { 60, 62 })] // M2
        [InlineData(new[] { 60, 66 })] // tritone
        [InlineData(new[] { 50, 60 })] // m7
        [InlineData(new[] { 60, 71 })] // M7
        [InlineData(new[] { 59, 72 })] // m2 spread an octave
        [InlineData(new[] { 50, 72 })] // m7 spread an octave
        public void DyadFloor_NoDissonantDyad_RatesBelowTheTriadFamily(int[] dyad)
        {
            var asset = DissonanceProfile.CreateDefault();
            Assert.True(HarmonicAnalysisService.TotalTension(asset, dyad, AMinor()) > 11.5);
        }

        [Fact]
        public void DyadFloor_ExactValues_AndConsonantDyadsUntouched()
        {
            var asset = DissonanceProfile.CreateDefault();
            // m7 dyad: 8.6 + 7.0 + minor-seventh resonance 0.3.
            Assert.Equal(15.9, HarmonicAnalysisService.TotalTension(asset, new[] { 50, 60 }, AMinor()), 10);
            // Consonant dyads keep their raw values — the floor names DISSONANT dyads only.
            Assert.Equal(1.0, HarmonicAnalysisService.TotalTension(asset, new[] { 60, 67 }, AMinor()), 10);
        }

        // Ordering preserved above the floor: a lifted semitone dyad still sits far
        // below a three-note semitone cluster.
        [Fact]
        public void DyadFloor_KeepsTheClusterOrdering()
        {
            var asset = DissonanceProfile.CreateDefault();
            double m2Dyad = HarmonicAnalysisService.TotalTension(asset, new[] { 59, 60 }, AMinor());
            double cluster = HarmonicAnalysisService.TotalTension(asset, new[] { 50, 51, 52 }, AMinor());
            Assert.True(m2Dyad < cluster, $"m2 dyad {m2Dyad:F2} should stay below the cluster {cluster:F2}");
        }

        // ------------------- the caller-supplied idiom context (rulings D50.3/D50.4)

        // Default context: the fourth is consonant, so a bare fourth is not floored.
        // A caller whose idiom counts the fourth dissonant against the lowest voice
        // supplies it marked so, and the floor then lifts the dyad by exactly
        // floor + slope×value − value = 8.6 (slope 1.0) — resonance cancels out.
        [Fact]
        public void IdiomContext_CallerMarkedFourth_LiftsTheBareFourth()
        {
            var asset = DissonanceProfile.CreateDefault();
            var fourthDissonant = new HarmonicIdiomContext(new[] { 1, 2, 5, 6, 10, 11 });

            double byDefault = HarmonicAnalysisService.TotalTension(
                asset, new[] { 60, 65 }, SpellingContext.FromKey(AMinor()));
            double byIdiom = HarmonicAnalysisService.TotalTension(
                asset, new[] { 60, 65 }, SpellingContext.FromKey(AMinor()), fourthDissonant);

            Assert.Equal(8.6, byIdiom - byDefault, 10);
        }

        // An absent context is the default classification — the two calls agree.
        [Fact]
        public void IdiomContext_AbsentEqualsDefault()
        {
            var asset = DissonanceProfile.CreateDefault();
            double absent = HarmonicAnalysisService.TotalTension(
                asset, new[] { 60, 63, 67 }, SpellingContext.FromKey(AMinor()));
            double explicitDefault = HarmonicAnalysisService.TotalTension(
                asset, new[] { 60, 63, 67 }, SpellingContext.FromKey(AMinor()), HarmonicIdiomContext.Default);
            Assert.Equal(absent, explicitDefault, 10);
        }

        // Requirement 1 (ISS-126): spreading a dissonant interval still softens it.
        [Fact]
        public void StackedReading_SpreadStillSoftensADissonance()
        {
            var asset = DissonanceProfile.CreateDefault();
            double close = HarmonicAnalysisService.TotalTension(asset, new[] { 60, 71 }, AMinor());
            double spread = HarmonicAnalysisService.TotalTension(asset, new[] { 60, 83 }, AMinor());
            Assert.True(spread < close);
        }

        // The pre-D48 reading remains selectable per asset (D49.1's parameterization):
        // the open C minor voicing reproduces its sounding-registers value.
        [Fact]
        public void SoundingRegistersReading_RemainsSelectableAndReproducesOldValues()
        {
            var legacy = DissonanceProfile.CreateDefault();
            legacy.Name = "SoundingRegisters (test)";
            legacy.PairReading = TurbulencePairReading.SoundingRegisters;

            double openMinor = HarmonicAnalysisService.TotalTension(legacy, new[] { 48, 55, 63 }, AMinor());
            Assert.Equal(9.62, openMinor, 10); // P5 1.0 + m3-at-octave 3.42 + m6 4.8 + resonance 0.4

            UseDefaultProfile();
        }

        // ISS-126: a span beyond the damping table's six octaves must not throw; it
        // keeps the six-octave factor.
        [Fact]
        public void SpansBeyondSixOctaves_UseTheLastDampingFactor()
        {
            UseDefaultProfile();
            double sixOctaves = Intervals.IntervalTurbulence(20, 20 + 6 + 72);   // tritone + 6 octaves
            double sevenOctaves = Intervals.IntervalTurbulence(20, 20 + 6 + 84); // tritone + 7 octaves
            Assert.Equal(6.0 * 0.5, sixOctaves, 10);
            Assert.Equal(sixOctaves, sevenOctaves, 10);
        }

        // ------------------------------------------------------------------ Hindemith root

        // ISS-239 (his order 2026-10-14): the root by Hindemith's own rule — the best
        // interval as voiced, its root the lower tone of a fifth/third/seventh and the
        // upper tone of a fourth/sixth/second, the lowest occurrence deciding a tie.
        [Theory]
        [InlineData(new[] { 60, 62 }, 62)]              // C4 D4: a second roots on its upper tone
        [InlineData(new[] { 62, 72 }, 62)]              // D4 C5: a seventh roots on its lower tone
        [InlineData(new[] { 59, 60 }, 60)]              // B3 C4
        [InlineData(new[] { 60, 71 }, 60)]              // C4 B4
        [InlineData(new[] { 60, 65, 69, 76 }, 69)]      // C4 F4 A4 E5: the fifth A-E beats the fourth C-F
        [InlineData(new[] { 55, 60, 64 }, 60)]          // G3 C4 E4: the fourth G-C roots on C
        [InlineData(new[] { 64, 64, 70, 73 }, 70)]      // Beethoven 4/i bar 7: minor third Bb-Db
        [InlineData(new[] { 60, 67, 74 }, 60)]          // C4 G4 D5: two fifths, the lowest decides
        public void HindemithRootFollowsTheBestIntervalAsVoiced(int[] midi, int expectedRootMidi)
        {
            UseDefaultProfile();
            var analyzer = HarmonicAnalysisService.Analyze(midi, HarmonicAnalysisService.CreateKeyFromPitchClass(0, "Major"));

            Assert.Equal(expectedRootMidi, analyzer.Notes[analyzer.ChordRootSans8veIdxHindemith].m_pitch.Midi);
        }

        // ------------------------------------------------------------------ tonal mode

        // ISS-240 (his rulings 2026-10-14): in tonal mode a resolved diminished chord roots
        // on its leading tone; the dominant seventh keeps its Hindemith root; non-tonal
        // mode reads each sonority alone.
        private static HarmonicAnalyzer Bar7()
            => HarmonicAnalysisService.Analyze(new[] { 64, 64, 70, 73 },
                HarmonicAnalysisService.CreateKeyFromPitchClass(10, "Major"));

        [Fact]
        public void TonalModeRootsBar7OnItsLeadingToneWhenTheTritoneResolves()
        {
            UseDefaultProfile();
            var an = Bar7();
            Assert.Equal(70, an.RootMidiValue);    // read alone: Bb, Hindemith's minor third

            Assert.True(an.ApplyTonalResolution(new TritoneResolutionResult(TritoneResolutionKind.Full, 4)));
            Assert.Equal(4, an.RootMidiValue % 12);
            Assert.Equal("Diminished Seventh", an.ChordName);
            Assert.Equal(HarmonicAnalyzer.FullResolutionRootStrength,
                an.RectifiedChordMetaData[an.SelectedRootRowIdx].rootStrength, 10);
        }

        [Fact]
        public void APartialResolutionRootsOnTheLeadingToneAtReducedStrength()
        {
            UseDefaultProfile();
            var an = Bar7();
            Assert.True(an.ApplyTonalResolution(new TritoneResolutionResult(TritoneResolutionKind.PartialTransferred, 4)));
            Assert.Equal(4, an.RootMidiValue % 12);
            Assert.Equal(HarmonicAnalyzer.PartialResolutionRootStrength,
                an.RectifiedChordMetaData[an.SelectedRootRowIdx].rootStrength, 10);
        }

        [Fact]
        public void TheDominantSeventhKeepsItsHindemithRootThoughItsTritoneResolves()
        {
            UseDefaultProfile();
            var an = HarmonicAnalysisService.Analyze(new[] { 55, 59, 62, 65 },
                HarmonicAnalysisService.CreateKeyFromPitchClass(0, "Major"));
            Assert.False(an.ApplyTonalResolution(new TritoneResolutionResult(TritoneResolutionKind.Full, 11)));
            Assert.Equal(55, an.RootMidiValue);
        }

        [Fact]
        public void NonTonalModeIgnoresTheResolution()
        {
            var profile = DissonanceProfile.CreateDefault();
            profile.HindemithContext = HindemithContext.NonTonal;
            Intervals.ApplyProfile(profile);
            try
            {
                var an = Bar7();
                Assert.False(an.ApplyTonalResolution(new TritoneResolutionResult(TritoneResolutionKind.Full, 4)));
                Assert.Equal(70, an.RootMidiValue);
            }
            finally
            {
                UseDefaultProfile();
            }
        }

        // D370 (2026-10-17): the Resonance follows the resolved root. First amendment
        // (2026-10-18): modal music reads non-tonal whatever the analyzer's setting — the
        // look-ahead is for music in a key, and only the Chord at Cursor window reads one.

        [Fact]
        public void TheResolvedRootReReadsTheResonance()
        {
            UseDefaultProfile();
            var an = Bar7();
            Assert.True(an.ApplyTonalResolution(new TritoneResolutionResult(TritoneResolutionKind.Full, 4)));
            double expected = 0;
            foreach (int m in an.MidiNotesSans8ves)
            {
                int reduced = ((m - 64) % 12 + 12) % 12;
                if (reduced != 0) expected += Intervals.GetRootResonance(reduced);
            }
            Assert.Equal(expected, an.Resonance, 10);
        }

        [Theory]
        [InlineData("Major", true)]
        [InlineData("Minor", true)]
        [InlineData("HarmonicMinor", true)]
        [InlineData(null, true)]            // no key marker: the analyzer's own setting
        [InlineData("Dorian", false)]
        [InlineData("Ionian", false)]
        [InlineData("Aeolian", false)]
        [InlineData("Mixolydian", false)]
        [InlineData("PhrygianDominant", false)]
        public void ModalMusicReadsNonTonalWhateverTheSetting(string? mode, bool tonal)
        {
            UseDefaultProfile();   // Tonal by default
            Assert.Equal(tonal, HarmonicAnalyzer.ReadsTonally(mode));
        }

        [Fact]
        public void TheNonTonalSettingHoldsInAKeyToo()
        {
            var profile = DissonanceProfile.CreateDefault();
            profile.HindemithContext = HindemithContext.NonTonal;
            Intervals.ApplyProfile(profile);
            try { Assert.False(HarmonicAnalyzer.ReadsTonally("Major")); }
            finally { UseDefaultProfile(); }
        }

        // ------------------------------------------------------------------ root strength

        // ISS-227, his ruling 2026-10-14 (option 2): a dyad is scaled against the bare
        // fifth (raw 10), a chord against the major triad (raw 25). His report was a fifth
        // reading 0.07; the fifth must top every interval.
        [Theory]
        [InlineData("c g",   1.0)]
        [InlineData("c e",   0.6)]
        [InlineData("c eb",  0.5)]
        [InlineData("c e g", 1.0)]
        [InlineData("a c e", 0.88)]
        // His ruling 2026-10-14: Hindemith's indeterminate chords (the octave split into
        // equal steps) read near, but not at, zero — the stack's score × 0.2.
        [InlineData("c e g#",   0.048)]
        [InlineData("b d f ab", 0.0288)]
        [InlineData("b d f",    0.16)]
        public void RootStrengthScalesDyadsAgainstTheFifthAndChordsAgainstTheMajorTriad(
            string noteList, double expected)
        {
            UseDefaultProfile();
            var analyzer = HarmonicAnalysisService.Analyze(noteList, AMinor());

            Assert.True(analyzer.SelectedRootRowIdx >= 0);
            Assert.Equal(expected,
                analyzer.RectifiedChordMetaData[analyzer.SelectedRootRowIdx].rootStrength, 10);
        }
    }
}
