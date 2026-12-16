using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Tuning
{
    /// <summary>
    /// What every one of the 128 MIDI keys is to sound, expressed the way FluidSynth's
    /// MIDI Tuning Standard interface wants it: one absolute pitch per key, in cents
    /// measured up from MIDI key 0.
    ///
    /// <para><b>Why cents from key 0 and not Hz.</b> FluidSynth's key-tuning call takes
    /// an array of 128 doubles, each the pitch of that key in cents above key 0, where
    /// key 0 is <see cref="MidiKey0Hz"/>. Standard equal temperament is therefore the
    /// array 0, 100, 200, … 12700. Holding the table in exactly that unit means the
    /// value handed to the synth is the value stored here, with no conversion step
    /// that could be got wrong in one direction only. <see cref="FrequencyHz"/>
    /// converts on demand for display and for tests.</para>
    ///
    /// <para><b>Unmapped keys.</b> A Scala keyboard mapping may mark a key <c>x</c>,
    /// meaning that key is to sound nothing at all. FluidSynth's tuning array has no
    /// way to say "silent" — every one of the 128 slots must hold a pitch — so an
    /// unmapped key carries its standard equal-tempered pitch in
    /// <see cref="CentsFromMidiKey0"/> and is recorded as false in
    /// <see cref="IsKeyMapped"/>. Silencing it is the player's job: it declines to
    /// start a note on a key this table reports unmapped. Keeping the equal-tempered
    /// value in the slot means that if some path ever does sound such a key, it sounds
    /// at an ordinary pitch rather than at whatever happened to be in memory.</para>
    /// </summary>
    public sealed class TuningTable
    {
        /// <summary>The number of MIDI keys, and so the length of the tuning array.</summary>
        public const int KeyCount = 128;

        /// <summary>
        /// The frequency of MIDI key 0 under standard tuning — 440 Hz divided down 69
        /// equal-tempered semitones. This is the zero point of the cents scale that
        /// FluidSynth's key-tuning array uses.
        /// </summary>
        public const double MidiKey0Hz = 8.1757989156437073;

        private readonly double[] _cents;
        private readonly bool[] _mapped;

        public TuningTable(string name, IReadOnlyList<double> centsFromMidiKey0, IReadOnlyList<bool>? isKeyMapped = null)
        {
            ArgumentNullException.ThrowIfNull(centsFromMidiKey0);
            if (centsFromMidiKey0.Count != KeyCount)
                throw new ArgumentException($"A tuning table needs exactly {KeyCount} pitches, one per MIDI key; got {centsFromMidiKey0.Count}.", nameof(centsFromMidiKey0));
            if (isKeyMapped is not null && isKeyMapped.Count != KeyCount)
                throw new ArgumentException($"The mapped-key flags need exactly {KeyCount} entries; got {isKeyMapped.Count}.", nameof(isKeyMapped));

            Name = string.IsNullOrWhiteSpace(name) ? "Untitled tuning" : name;
            _cents = new double[KeyCount];
            _mapped = new bool[KeyCount];

            for (int key = 0; key < KeyCount; key++)
            {
                var cents = centsFromMidiKey0[key];
                if (double.IsNaN(cents) || double.IsInfinity(cents))
                    throw new ArgumentException($"Key {key} has no finite pitch.", nameof(centsFromMidiKey0));
                _cents[key] = cents;
                _mapped[key] = isKeyMapped?[key] ?? true;
                if (!_mapped[key])
                    HasUnmappedKeys = true;
            }
        }

        /// <summary>A readable name for the tuning, used in log lines and in the synth's tuning slot.</summary>
        public string Name { get; }

        /// <summary>The 128 pitches, in cents above <see cref="MidiKey0Hz"/>.</summary>
        public IReadOnlyList<double> CentsFromMidiKey0 => _cents;

        /// <summary>False for a key the Scala mapping leaves silent.</summary>
        public IReadOnlyList<bool> IsKeyMapped => _mapped;

        /// <summary>True when at least one key is to sound nothing.</summary>
        public bool HasUnmappedKeys { get; }

        public double CentsFor(int key)
        {
            if (key < 0 || key >= KeyCount)
                throw new ArgumentOutOfRangeException(nameof(key), key, $"MIDI keys run 0 to {KeyCount - 1}.");
            return _cents[key];
        }

        public bool IsMapped(int key) => key >= 0 && key < KeyCount && _mapped[key];

        /// <summary>The frequency this table gives a key, in Hz.</summary>
        public double FrequencyHz(int key) => CentsToFrequencyHz(CentsFor(key));

        /// <summary>
        /// A fresh copy of the 128 pitches for handing to FluidSynth. A copy, not the
        /// backing array, so the table stays immutable no matter what the caller does
        /// with it.
        /// </summary>
        public double[] ToPitchArray() => (double[])_cents.Clone();

        public static double CentsToFrequencyHz(double centsFromMidiKey0) =>
            MidiKey0Hz * Math.Pow(2.0, centsFromMidiKey0 / 1200.0);

        public static double FrequencyHzToCents(double hz)
        {
            if (hz <= 0 || double.IsNaN(hz) || double.IsInfinity(hz))
                throw new ArgumentOutOfRangeException(nameof(hz), hz, "A frequency must be a positive number of Hz.");
            return 1200.0 * Math.Log2(hz / MidiKey0Hz);
        }

        /// <summary>
        /// Standard equal temperament: key n at exactly n × 100 cents, every key
        /// sounding. This is what the synth does with no tuning applied, so it is both
        /// the value a cleared tuning returns to and the reference a test compares a
        /// 12-tone equal-division scale file against.
        /// </summary>
        public static TuningTable EqualTemperament(string name = "12-tone equal temperament")
        {
            var cents = new double[KeyCount];
            for (int key = 0; key < KeyCount; key++)
                cents[key] = key * 100.0;
            return new TuningTable(name, cents);
        }

        /// <summary>
        /// True when every key of both tables agrees within <paramref name="toleranceCents"/>
        /// and both silence the same keys.
        /// </summary>
        public bool MatchesWithin(TuningTable other, double toleranceCents)
        {
            ArgumentNullException.ThrowIfNull(other);
            for (int key = 0; key < KeyCount; key++)
            {
                if (_mapped[key] != other._mapped[key])
                    return false;
                if (Math.Abs(_cents[key] - other._cents[key]) > toleranceCents)
                    return false;
            }
            return true;
        }

        public override string ToString()
        {
            var silent = 0;
            foreach (var m in _mapped)
                if (!m) silent++;
            return silent == 0
                ? $"{Name} — 128 keys"
                : $"{Name} — 128 keys, {silent} silent";
        }
    }
}
