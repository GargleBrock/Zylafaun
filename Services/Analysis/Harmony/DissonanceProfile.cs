using System.Text.Json.Serialization;
using Zylafaun.Models.Resources;

namespace Zylafaun.Services.Analysis.Harmony
{
    /// <summary>
    /// How a pitch-class pair is read when the Turbulence sum is formed (rulings D48/D49,
    /// 2026-07-29). A parameter of the analyzer asset — ruling D49.1 requires the choice
    /// to be user-adjustable ("judged by my nervous system on hearing it … parameterized
    /// for other users").
    /// </summary>
    public enum TurbulencePairReading
    {
        /// <summary>
        /// The original reading: each pair's value comes from the actual interval between
        /// the two pitch classes' lowest sounding instances, damped by its octave spread.
        /// Spacing and octave doublings below can therefore move the total.
        /// </summary>
        SoundingRegisters,

        /// <summary>
        /// The D48/D49 trial reading: every pair's interval class is taken from the
        /// sonority normalized to close position over the sounding lowest pitch class, so
        /// spacing and octave doublings cannot move a consonant relation (inversion — which
        /// pitch class sounds lowest — still can, D48.2). A DISSONANT pair instead reads
        /// its value from the CLOSEST sounding instances of the two classes (D49.2: the
        /// closest clash counts — a doubling that narrows the clash raises the total).
        /// </summary>
        StackedOverLowest,
    }

    /// <summary>
    /// Which of the analyzer's two root finders answers for the selected root (ruling
    /// D101, 2026-08-04 — his words: "That's the one I want us to be using by default.
    /// We can switch, but by default it should be the Hindemith."). A parameter of the
    /// analyzer asset, so the choice travels with the profile and is user-switchable.
    /// </summary>
    public enum RootMethodPreference
    {
        /// <summary>The harmonic (Hindemith) root finder: the root of the sonority's
        /// strongest interval by the ranking table. THE DEFAULT (D101).</summary>
        Hindemith,

        /// <summary>The stacked-thirds machinery: the root of the best rectified
        /// stack of thirds.</summary>
        StackedThirds,

        /// <summary>The pre-D101 arbitration: whichever method's reading carries
        /// fewer tones foreign to its stack wins; ties go to the stacked thirds.</summary>
        FewestForeignTones,
    }

    /// <summary>ISS-240 (his order 2026-10-14): Hindemith applied to tonality or to
    /// non-tonal systems. Tonal reads a tritone's resolution into the next sonority —
    /// a resolved diminished chord roots on its leading tone. Non-tonal reads each
    /// sonority alone by Hindemith's interval rule.</summary>
    public enum HindemithContext
    {
        Tonal,
        NonTonal,
    }

    /// <summary>
    /// The configurable resource behind the Turbulence (dissonance) model: every tunable
    /// table/knob of <see cref="Intervals"/> captured as a named, persistable profile.
    /// The Default profile carries the values the original analyzer was tested with.
    /// Apply a profile with <see cref="Intervals.ApplyProfile"/> (normally via
    /// <see cref="DissonanceProfileManager"/>).
    /// <para>This parameter set IS the "Harmonic Analyzer" asset (ruling D21): a configured
    /// harmonic evaluator the user builds in the analyzer studio and can apply to a
    /// composition. It surfaces in the Assets panel under the "Harmonic Analyzers"
    /// category; <see cref="DissonanceProfileManager"/> is its single store (the stores are
    /// merged, not duplicated).</para>
    /// </summary>
    public sealed class DissonanceProfile : IEditableAsset
    {
        public const string DefaultName = "Default";

        public string Name { get; set; } = DefaultName;

        /// <summary>
        /// Dissonance weight per interval class (index 0 = unison … 11 = major seventh).
        /// The core tuning table.
        /// </summary>
        public double[] IntervalTurbulence { get; set; } = DefaultIntervalTurbulence();

        /// <summary>
        /// Damping factor per octave of spread between the two notes (index 0 = within one
        /// octave … 6 = six octaves apart).
        /// </summary>
        public double[] OctaveSpreadScalingFactors { get; set; } = DefaultOctaveSpreadScalingFactors();

        /// <summary>
        /// Register tilt. 1.0 is register-neutral (the tested default); values above 1
        /// reduce turbulence in higher registers.
        /// </summary>
        public double TurbulenceScalingSlope { get; set; } = 1.0;

        /// <summary>
        /// How a pitch-class pair is read when the Turbulence sum is formed (rulings
        /// D48/D49). Default = the StackedOverLowest trial reading; SoundingRegisters is
        /// the pre-D48 behavior, kept selectable for comparison by ear. Profiles saved
        /// before this field existed load with the default.
        /// </summary>
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public TurbulencePairReading PairReading { get; set; } = TurbulencePairReading.StackedOverLowest;

        /// <summary>
        /// Ruling D50.2 — the dissonant-dyad floor's base value: a two-pitch-class
        /// sonority whose interval class is dissonant measures
        /// floor + slope × (its pair value), so no dissonant dyad rates below the floor
        /// (his rule: never below a minor triad; D48.1 puts the minor triad's least
        /// tension, root position, at 8.6 on the default tables). Acts only under the
        /// StackedOverLowest pair reading. Default = the session's draft, open to tuning.
        /// </summary>
        public double DissonantDyadFloor { get; set; } = 8.6;

        /// <summary>
        /// Ruling D50.2 — the dissonant-dyad floor's slope: the factor on the dyad's
        /// pair value (closest-clash interval, spread damping included) added above the
        /// floor, so spreading still softens a dissonant dyad inside its lifted range.
        /// </summary>
        public double DissonantDyadSlope { get; set; } = 1.0;

        /// <summary>
        /// Interval-class index regarded as the most dissonant interval still counted
        /// consonant (default 9 = major sixth).
        /// </summary>
        public int MaxConsonantIntervalIndex { get; set; } = 9;

        // ------------------------------------------------------------ root-finder parameters

        /// <summary>
        /// Root-assertion strength per interval class for the harmonic (Hindemith-style)
        /// root finder — LOWER is stronger (fifth = 1 asserts a root most strongly).
        /// Defaults to the original Hindemith table.
        /// </summary>
        public double[] RootIntervalRanking { get; set; } = DefaultRootIntervalRanking();

        /// <summary>
        /// Analytic bias steering ambiguous-tritone placement and root resolution.
        /// Only Triadic is fully implemented (the original's Tonal path is a stub).
        /// </summary>
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public HarmonicAnalyzer.PreferedAnalysis AnalyticBias { get; set; }
            = HarmonicAnalyzer.PreferedAnalysis.Triadic;

        /// <summary>
        /// Ruling D101 (2026-08-04): which root finder answers for the selected root.
        /// Default = the Hindemith (harmonic) finder; the stacked-thirds machinery and
        /// the old fewest-foreign-tones arbitration stay selectable. Profiles saved
        /// before this field existed load with the Hindemith default.
        /// </summary>
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public RootMethodPreference PreferredRootMethod { get; set; }
            = RootMethodPreference.Hindemith;

        /// <summary>ISS-240: Hindemith applied to tonality (the default) or to non-tonal
        /// systems. Profiles saved before this field existed load as Tonal.</summary>
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public HindemithContext HindemithContext { get; set; } = HindemithContext.Tonal;

        /// <summary>
        /// Respell stacked thirds enharmonically (the old window's "x" checkbox; it forced
        /// this on before every analysis, so true is the tested default).
        /// </summary>
        public bool ForceEnharmonicThirds { get; set; } = true;

        // ------------------------------------------------------------ resonance (ruling D24)

        /// <summary>
        /// Resonance table (ruling D24, 2026-07-26): the departure of each interval class
        /// from the root's overtone series, indexed by the REDUCED interval a chord tone
        /// forms above the selected root (0 = unison/octave … 11 = major seventh).
        /// 0 means the tone lies among the root's low partials (perfect resonance);
        /// larger values mark tones foreign to the root's series — this is what lets a
        /// minor third above the root cost more than a major third, separating minor
        /// quality from major, which the pairwise Turbulence sum cannot do. The values
        /// are summed over the chord's non-root pitch classes to give the Resonance
        /// readout; Total tension = Turbulence + Resonance. A profile saved before this
        /// field existed loads with the drafted defaults.
        /// </summary>
        public double[] RootResonance { get; set; } = DefaultRootResonance();

        [JsonIgnore]
        public bool IsDefault => Name == DefaultName;

        /// <summary>
        /// Editor token for the Views-layer AssetEditorRegistry (ruling D21): a Harmonic
        /// Analyzer asset is edited in the harmonic analyzer studio. Computed constant —
        /// not persisted.
        /// </summary>
        [JsonIgnore]
        public string EditorKey => "HarmonicAnalyzer";

        public static double[] DefaultIntervalTurbulence() => new double[]
        {
            0.0,          //  0      unison
           11.0,          //  1      minor 2nd
            9.5,          //  2      major 2nd
            3.8,          //  3      minor 3rd
            3.4,          //  4      major 3rd
            2.5,          //  5      perfect 4th
            6.0,          //  6      tritone
            1.0,          //  7      perfect 5th
            4.8,          //  8      minor 6th
            4.3,          //  9      major 6th
            7.0,          // 10      minor 7th
            8.0,          // 11      major 7th
        };

        /// <summary>
        /// The drafted overtone-based resonance values (session draft 2026-07-26, awaiting
        /// the user's tuning): intervals present in the root's low partial structure sit at
        /// 0 (octave = partials 1/2/4/8, fifth = 3, major third = 5); partials 7 and 9 give
        /// the minor seventh and major second small values; series-foreign intervals cost
        /// more, the minor second most. The perfect fourth carries a value because the root
        /// is an overtone of the FOURTH's upper tone, not the reverse.
        /// </summary>
        public static double[] DefaultRootResonance() => new double[]
        {
            0.0,          //  0      unison / octave — partials 1, 2, 4, 8
            1.2,          //  1      minor 2nd       — foreign to the low series
            0.5,          //  2      major 2nd       — partial 9
            0.4,          //  3      minor 3rd       — foreign (the clouding of the major third)
            0.0,          //  4      major 3rd       — partial 5
            0.6,          //  5      perfect 4th     — the root is ITS overtone, not the reverse
            1.0,          //  6      tritone         — partial 11, badly mistuned
            0.0,          //  7      perfect 5th     — partial 3
            0.5,          //  8      minor 6th       — foreign
            0.3,          //  9      major 6th       — partial 13, mistuned
            0.3,          // 10      minor 7th       — partial 7, flat but present
            0.8,          // 11      major 7th       — partial 15, remote
        };

        public static double[] DefaultOctaveSpreadScalingFactors() => new double[]
        {
            1.0,          // 0 octaves of spread
            0.9,          // 1
            0.8,          // 2
            0.77,         // 3
            0.65,         // 4
            0.60,         // 5
            0.50,         // 6
        };

        /// <summary>The original Hindemith interval-ranking values (root finder).</summary>
        public static double[] DefaultRootIntervalRanking() => new double[]
        {
            0.0,   // 0   unison
            9.0,   // 1   minor 2nd
            7.0,   // 2   major 2nd
            4.0,   // 3   minor 3rd
            3.0,   // 4   major 3rd
            2.0,   // 5   perfect 4th
            11.0,  // 6   tritone
            1.0,   // 7   perfect 5th
            3.3,   // 8   minor 6th
            4.3,   // 9   major 6th
            8.0,   // 10  minor 7th
            10.0,  // 11  major 7th
        };

        public static DissonanceProfile CreateDefault() => new DissonanceProfile();

        public DissonanceProfile Clone()
        {
            return new DissonanceProfile
            {
                Name = Name,
                IntervalTurbulence = (double[])IntervalTurbulence.Clone(),
                OctaveSpreadScalingFactors = (double[])OctaveSpreadScalingFactors.Clone(),
                TurbulenceScalingSlope = TurbulenceScalingSlope,
                PairReading = PairReading,
                DissonantDyadFloor = DissonantDyadFloor,
                DissonantDyadSlope = DissonantDyadSlope,
                MaxConsonantIntervalIndex = MaxConsonantIntervalIndex,
                RootIntervalRanking = (double[])RootIntervalRanking.Clone(),
                AnalyticBias = AnalyticBias,
                PreferredRootMethod = PreferredRootMethod,
                HindemithContext = HindemithContext,
                ForceEnharmonicThirds = ForceEnharmonicThirds,
                RootResonance = (double[])RootResonance.Clone(),
            };
        }

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(Name))
                throw new HarmonicAnalysisException("Dissonance profile must have a name.");
            if (IntervalTurbulence == null || IntervalTurbulence.Length != 12)
                throw new HarmonicAnalysisException("IntervalTurbulence must have exactly 12 entries (one per interval class).");
            if (OctaveSpreadScalingFactors == null || OctaveSpreadScalingFactors.Length != 7)
                throw new HarmonicAnalysisException("OctaveSpreadScalingFactors must have exactly 7 entries (0-6 octaves of spread).");
            if (MaxConsonantIntervalIndex < 0 || MaxConsonantIntervalIndex > 11)
                throw new HarmonicAnalysisException("MaxConsonantIntervalIndex must be an interval class 0-11.");
            if (DissonantDyadFloor < 0)
                throw new HarmonicAnalysisException("DissonantDyadFloor must not be negative.");
            if (DissonantDyadSlope < 0)
                throw new HarmonicAnalysisException("DissonantDyadSlope must not be negative.");
            if (RootIntervalRanking == null || RootIntervalRanking.Length != 12)
                throw new HarmonicAnalysisException("RootIntervalRanking must have exactly 12 entries (one per interval class).");
            if (RootResonance == null || RootResonance.Length != 12)
                throw new HarmonicAnalysisException("RootResonance must have exactly 12 entries (one per interval class).");
        }
    }
}
