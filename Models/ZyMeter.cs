namespace Zylafaun.Models
{
    /// <summary>
    /// Simple time signature value object (numerator/denominator).
    /// </summary>
    public readonly record struct TimeSignature(int Numerator, int Denominator)
    {
        public int BeatsPerMeasure => Math.Max(1, Numerator);
        public int BeatUnit => Math.Max(1, Denominator);
        public override string ToString() => $"{BeatsPerMeasure}/{BeatUnit}";
    }

    /// <summary>
    /// Beat map describes accent weights over a measure for various per-beat subdivision levels.
    /// For a given subdivision s (counts per beat), the accent array length is Numerator * s.
    /// </summary>
    public sealed class BeatMap
    {
        private readonly Dictionary<int, double[]> _accentsBySubdivision = new();
        public TimeSignature Signature { get; }

        public BeatMap(TimeSignature signature)
        {
            Signature = signature;
        }

        public IReadOnlyDictionary<int, double[]> AccentsBySubdivision => _accentsBySubdivision;

        public void SetAccents(int countsPerBeat, double[] accents)
        {
            if (countsPerBeat <= 0) throw new ArgumentOutOfRangeException(nameof(countsPerBeat));
            int expected = Signature.BeatsPerMeasure * countsPerBeat;
            if (accents == null || accents.Length != expected)
                throw new ArgumentException($"Accent array length must be {expected} for subdivision {countsPerBeat}");
            _accentsBySubdivision[countsPerBeat] = accents;
        }

        public double[] GetAccents(int countsPerBeat)
        {
            if (countsPerBeat <= 0) throw new ArgumentOutOfRangeException(nameof(countsPerBeat));
            if (_accentsBySubdivision.TryGetValue(countsPerBeat, out var arr)) return arr;
            // Fallback: generate a neutral map with primary/secondary beat accents
            var gen = GenerateDefault(Signature, countsPerBeat);
            _accentsBySubdivision[countsPerBeat] = gen;
            return gen;
        }

        public static BeatMap CreateDefault(TimeSignature signature)
        {
            var bm = new BeatMap(signature);
            // Pre-populate common subdivisions1,2,3,4
            bm.SetAccents(1, GenerateDefault(signature, 1));
            bm.SetAccents(2, GenerateDefault(signature, 2));
            bm.SetAccents(3, GenerateDefault(signature, 3));
            bm.SetAccents(4, GenerateDefault(signature, 4));
            return bm;
        }

        /// <summary>
        /// The default accent weights for one measure at the given subdivision, taken from
        /// <see cref="MetricAccentMap"/> — the program's one generator of metric accent
        /// patterns (ruling D217). It computes the pattern from the signature rather than
        /// looking it up, so simple, compound and irregular meters each come out as their
        /// own kind and no two places in the program can disagree about a meter's accents.
        /// <para>Rewritten 2026-08-22. This method previously gave 1.0 to beat 1 and 0.6 to
        /// every other beat with no simple/compound distinction, so 4/4's beat 3 weighed the
        /// same as beats 2 and 4 and 6/8 came out as six equal beats. Its first correction
        /// the same day read the hand-written arrays in <c>MeterTemplateLibrary</c>; D217
        /// then deleted those arrays, because they contradicted the computed map the user
        /// actually sees in the Rhythm Studio's Accent Bars strip.</para>
        /// </summary>
        private static double[] GenerateDefault(TimeSignature sig, int countsPerBeat)
        {
            int beats = Math.Max(1, sig.BeatsPerMeasure);
            int slots = beats * Math.Max(1, countsPerBeat);
            return MetricAccentMap.Weights(sig.Numerator, sig.BeatUnit, slots);
        }
        /// <summary>
        /// Creates a deep copy of this BeatMap with all accent data.
        /// </summary>
        public BeatMap DeepCopy()
        {
            var copy = new BeatMap(Signature);
            foreach (var kvp in _accentsBySubdivision)
            {
                // Clone the accent array
                var accentsCopy = new double[kvp.Value.Length];
                Array.Copy(kvp.Value, accentsCopy, kvp.Value.Length);
                copy._accentsBySubdivision[kvp.Key] = accentsCopy;
            }
            return copy;
        }
    }

    /// <summary>
    /// Meter bundles a time signature with a beat map. Treat as immutable definition once registered in a composition.
    /// </summary>
    public sealed class ZyMeter : Resources.IEditableAsset
    {
        public string Id { get; }
        public string? Label { get; }
        public TimeSignature Signature { get; }
        public BeatMap BeatMap { get; }

        /// <inheritdoc />
        public string EditorKey => "Meter";

        public ZyMeter(TimeSignature signature, BeatMap? beatMap = null, string? id = null, string? label = null)
        {
            Id = string.IsNullOrWhiteSpace(id) ? Guid.NewGuid().ToString("n") : id;
            Label = label;
            Signature = signature;
            BeatMap = beatMap ?? BeatMap.CreateDefault(signature);
        }

        /// <summary>
        /// Creates a deep copy of the given meter with a new independent BeatMap.
        /// The Id and Label are preserved to maintain meter identity.
        /// </summary>
        private ZyMeter(ZyMeter source)
        {
            Id = source.Id;
            Label = source.Label;
            Signature = source.Signature;
            BeatMap = source.BeatMap.DeepCopy();
        }

        /// <summary>
        /// Creates a deep copy of this meter with independent accent data.
        /// </summary>
        public ZyMeter DeepCopy() => new ZyMeter(this);

        public override string ToString() => $"Meter {Signature}{(string.IsNullOrWhiteSpace(Label) ? string.Empty : $" ({Label})")}";
    }
}
