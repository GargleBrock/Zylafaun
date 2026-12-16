using Zylafaun.Models.Theory;

namespace Zylafaun.Models
{
    // Concrete point-marker kinds. Grouped here (rather than one file each) because they are small;
    // split to per-file if matching the ZyNote/ZyRest convention is preferred. Each declares its
    // classification as DataTags in its constructor (role + score-visibility, shared singletons);
    // parameterised constructors chain to `: this()` so the tags are set exactly once per kind.

    /// <summary>
    /// Time-signature point marker. Reuses the existing <see cref="TimeSignature"/> value type (ZyMeter.cs).
    /// Notation role: governs how time is counted from its position forward. In v1 it is placed only on the
    /// master (Foundation) channel; per-voice placement (polymeter) is a later, graceful extension.
    /// </summary>
    public sealed class ZyTimeSignature : PointMarker
    {
        public TimeSignature Signature { get; set; } = new TimeSignature(4, 4);

        public override ChannelEventMidi EventType => ChannelEventMidi.TimeSignature;

        public ZyTimeSignature()
        {
            Level = ChronLevel.Measure;
            Tags.Set(DataTagKeys.Role, ReadingRole.Notation);
            Tags.Set(DataTagKeys.ScoreVisibility, ScoreVisibility.ScoreVisible);
        }

        public ZyTimeSignature(TimeSignature signature, ulong startTime = 0, int channel = 0) : this()
        {
            Signature = signature;
            StartTime = startTime;
            Channel = channel;
        }

        public override string ToString() => $"TimeSig {Signature} @ {StartTime} (Ch: {Channel})";
    }

    /// <summary>
    /// Key/mode of a passage: the tonic's NOTE NAME — a letter and its alteration — and a
    /// mode name (D404, his choice 1b, 2026-10-25: "Our key markers clearly must store the
    /// note name"). The tonic pitch class (0..11) is computed from the name, so F♯ major
    /// and G♭ major are two different keys with the same pitch class.
    /// </summary>
    public readonly record struct KeySignature
    {
        // The pitch class of each letter, 0 = C … 6 = B (the staff letters' order).
        private static readonly int[] LetterPitchClass = { 0, 2, 4, 5, 7, 9, 11 };

        // The fifths of each letter read as a major tonic: C 0, D 2, E 4, F −1, G 1, A 3, B 5.
        private static readonly int[] LetterFifths = { 0, 2, 4, -1, 1, 3, 5 };

        // The letters in the order of fifths, F first: F C G D A E B.
        private static readonly int[] LettersByFifths = { 3, 0, 4, 1, 5, 2, 6 };

        private static readonly string[] LetterNames = { "C", "D", "E", "F", "G", "A", "B" };

        /// <summary>
        /// A key named by its tonic pitch class alone: a white key as its letter, a black key
        /// as the flat of the letter above (D♭ E♭ G♭ A♭ B♭) — the spelling every key had
        /// before D404, and the one a pitch class with no name is still given.
        /// </summary>
        public KeySignature(int tonicPitchClass, string mode)
        {
            int pc = ((tonicPitchClass % 12) + 12) % 12;
            int letter = Array.IndexOf(LetterPitchClass, pc);
            int alteration = 0;
            if (letter < 0)
            {
                letter = Array.IndexOf(LetterPitchClass, (pc + 1) % 12);
                alteration = -1;
            }
            TonicLetter = letter;
            TonicAlteration = alteration;
            Mode = mode;
        }

        /// <summary>
        /// A key named by its tonic's letter (0 = C … 6 = B) and alteration (−2 double flat …
        /// +2 double sharp).
        /// </summary>
        public KeySignature(int tonicLetter, int tonicAlteration, string mode)
        {
            TonicLetter = Math.Clamp(tonicLetter, 0, 6);
            TonicAlteration = Math.Clamp(tonicAlteration, -2, 2);
            Mode = mode;
        }

        /// <summary>The tonic's letter, 0 = C … 6 = B.</summary>
        public int TonicLetter { get; init; }

        /// <summary>The tonic's alteration: −1 flat, +1 sharp, 0 natural (±2 double).</summary>
        public int TonicAlteration { get; init; }

        /// <summary>The mode name, as the analyzer's mode symbols spell it ("Major", "Minor", "Dorian" …).
        /// A chant mode's authentic or plagal form is not part of the key: it belongs to the
        /// chant idiom's signature (<see cref="ChantModeSignature"/>, D414 first amendment).</summary>
        public string Mode { get; init; }

        /// <summary>The tonic's pitch class, 0 = C … 11 = B, computed from its name.</summary>
        public int TonicPitchClass => ((LetterPitchClass[Math.Clamp(TonicLetter, 0, 6)] + TonicAlteration) % 12 + 12) % 12;

        /// <summary>
        /// The tonic's name read as a MAJOR tonic, as a count along the circle of fifths:
        /// C 0, G 1, F −1, F♯ 6, G♭ −6, C♯ 7, C♭ −7.
        /// </summary>
        public int TonicFifths => LetterFifths[Math.Clamp(TonicLetter, 0, 6)] + 7 * TonicAlteration;

        /// <summary>The tonic's name as text: "C", "F♯", "B♭", "C𝄪", "E𝄫".</summary>
        public string TonicName => LetterNames[Math.Clamp(TonicLetter, 0, 6)] + TonicAlteration switch
        {
            -2 => "𝄫",
            -1 => "♭",
            1 => "♯",
            2 => "𝄪",
            _ => string.Empty
        };

        /// <summary>
        /// The note on the line of fifths <paramref name="fifths"/> steps from C (F♯ = 6,
        /// G♭ = −6, A = 3) as the tonic of a key in <paramref name="mode"/>.
        /// </summary>
        public static KeySignature OnLineOfFifths(int fifths, string mode)
        {
            int fromF = fifths + 1;
            int letter = LettersByFifths[((fromF % 7) + 7) % 7];
            int alteration = fromF >= 0 ? fromF / 7 : -((6 - fromF) / 7);   // whole-number floor division
            return new KeySignature(letter, alteration, mode);
        }

        /// <summary>
        /// The key a signature of <paramref name="sharpsOrFlats"/> (flats negative) names:
        /// its major key, or its relative minor three fifths further on (one flat: F major,
        /// D minor; six sharps: F♯ major, D♯ minor).
        /// </summary>
        public static KeySignature FromSignature(int sharpsOrFlats, bool isMinor)
            => isMinor ? OnLineOfFifths(sharpsOrFlats + 3, "Minor") : OnLineOfFifths(sharpsOrFlats, "Major");

        public override string ToString() => $"{TonicPitchClass}:{Mode}";
    }

    /// <summary>
    /// Key-signature point marker. Notation role. May live on the master channel (global key) or a voice
    /// channel (per-voice / polytonal key) — same class, scope decided by which channel holds it.
    /// Since D414 it holds an <see cref="IdiomSignature"/>: a tonal key, a chant mode, the atonal
    /// marker, or a mode not yet assigned to an idiom.
    /// </summary>
    public sealed class ZyKeySignature : PointMarker
    {
        private IdiomSignature _signature = new TonalKeySignature(new KeySignature(0, "Major"));

        /// <summary>The idiom signature the marker places. A change in place is announced as a
        /// note's is (2026-12-13): no bar announces it, and the Notation kept the old key until
        /// something else changed.</summary>
        public IdiomSignature Signature
        {
            get => _signature;
            set { if (SetProperty(ref _signature, value)) OnPropertyChanged(nameof(Key)); }
        }

        /// <summary>The key the signature implies for the notes that follow; null under the atonal marker.</summary>
        public KeySignature? Key => Signature.ImpliedKey;

        /// <summary>
        /// How a pitch outside this signature is written when the note names no spelling of its
        /// own — flats (the default) or sharps (D475 second amendment). The staff letters read it
        /// (<c>StaffLetterMap.ForMarker</c>).
        /// </summary>
        public ChromaticSpelling ChromaticSpelling { get; set; } = ChromaticSpelling.Flats;

        public override ChannelEventMidi EventType => ChannelEventMidi.KeySignature;

        public ZyKeySignature()
        {
            Tags.Set(DataTagKeys.Role, ReadingRole.Notation);
            Tags.Set(DataTagKeys.ScoreVisibility, ScoreVisibility.ScoreVisible);
        }

        /// <summary>A marker for a key, placed as the signature that key names (<see cref="IdiomSignature.FromKey"/>).</summary>
        public ZyKeySignature(KeySignature key, ulong startTime = 0, int channel = 0)
            : this(IdiomSignature.FromKey(key), startTime, channel)
        {
        }

        public ZyKeySignature(IdiomSignature signature, ulong startTime = 0, int channel = 0) : this()
        {
            Signature = signature;
            StartTime = startTime;
            Channel = channel;
        }

        public override string ToString() => $"Key {Signature.LaneName} @ {StartTime} (Ch: {Channel})";
    }

    /// <summary>
    /// Tempo-change point marker (beats per minute). Structurally-expressive role: changes the played tempo
    /// (global pacing), not any notated duration. A discrete change here seeds/anchors the continuous tempo
    /// curve on the Foundation channel (tempo stays a curve; this is its discrete seed).
    /// </summary>
    public sealed class ZyTempoChange : PointMarker
    {
        public double Bpm { get; set; } = 120.0;

        public override ChannelEventMidi EventType => ChannelEventMidi.Tempo;

        public ZyTempoChange()
        {
            Tags.Set(DataTagKeys.Role, ReadingRole.StructurallyExpressive);
            Tags.Set(DataTagKeys.ScoreVisibility, ScoreVisibility.ScoreVisible);
        }

        public ZyTempoChange(double bpm, ulong startTime = 0, int channel = 0) : this()
        {
            Bpm = bpm;
            StartTime = startTime;
            Channel = channel;
        }

        public override string ToString() => $"Tempo {Bpm:0.##} bpm @ {StartTime} (Ch: {Channel})";
    }

    /// <summary>
    /// Clef point marker. Per-voice (per-staff). Notation role — reuses the existing <see cref="ClefType"/>
    /// (Models/Theory). Sounding pitch is unchanged; clef affects display mapping.
    /// </summary>
    public sealed class ZyClef : PointMarker
    {
        public ClefType Clef { get; set; } = ClefType.TrebleG;

        public override ChannelEventMidi EventType => ChannelEventMidi.Clef;

        public ZyClef()
        {
            Tags.Set(DataTagKeys.Role, ReadingRole.Notation);
            Tags.Set(DataTagKeys.ScoreVisibility, ScoreVisibility.ScoreVisible);
        }

        public ZyClef(ClefType clef, ulong startTime = 0, int channel = 0) : this()
        {
            Clef = clef;
            StartTime = startTime;
            Channel = channel;
        }

        public override string ToString() => $"Clef {Clef} @ {StartTime} (Ch: {Channel})";
    }
}
