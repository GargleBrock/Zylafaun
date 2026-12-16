using System;
using AtClef = AlphaTab.Model.Clef;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// The arithmetic that turns a point on an alphaTab-engraved staff into the pitch
    /// written there, from the staff's line-aligned bounds (alphaTab's
    /// <c>MasterBarBounds.LineAlignedBounds</c>: top line to bottom line) and its clef.
    /// Pure functions over render-space numbers, so the mapping is testable without a
    /// window; the engraved staff control supplies the bounds and clef.
    ///
    /// <para>Pitches are MIDI numbers (C4 = 60). Diatonic steps count one per letter from
    /// C0 = 0, so C4 = 28, E4 = 30. Half-space positions count from the bottom line
    /// upward: 0 = bottom line, 1 = first space, 8 = top line.</para>
    /// </summary>
    public static class StaffPitchGeometry
    {
        private static readonly int[] StepSemitones = { 0, 2, 4, 5, 7, 9, 11 };
        private static readonly string[] StepNames = { "C", "D", "E", "F", "G", "A", "B" };
        private static readonly string[] SharpNames = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

        /// <summary>Diatonic step of a letter in an octave (step 0 = C … 6 = B).</summary>
        public static int Diatonic(int octave, int step) => octave * 7 + step;

        /// <summary>
        /// Diatonic step of the staff's BOTTOM line under the clef: treble E4, bass G2,
        /// alto F3, tenor D3. The neutral clef is read as treble.
        /// </summary>
        public static int BottomLineDiatonic(AtClef clef) => clef switch
        {
            AtClef.F4 => Diatonic(2, 4),
            AtClef.C3 => Diatonic(3, 3),
            AtClef.C4 => Diatonic(3, 1),
            _ => Diatonic(4, 2)
        };

        /// <summary>The natural (white-key) MIDI pitch of a diatonic step.</summary>
        public static int DiatonicToMidi(int diatonic)
        {
            int octave = Math.DivRem(diatonic, 7, out int step);
            if (step < 0) { step += 7; octave--; }
            return (octave + 1) * 12 + StepSemitones[step];
        }

        /// <summary>Letter and octave of a diatonic step, e.g. "E4".</summary>
        public static string DiatonicName(int diatonic)
        {
            int octave = Math.DivRem(diatonic, 7, out int step);
            if (step < 0) { step += 7; octave--; }
            return StepNames[step] + octave;
        }

        /// <summary>Name of a MIDI pitch spelled with sharps, e.g. "C#4".</summary>
        public static string MidiName(int midi) => SharpNames[((midi % 12) + 12) % 12] + (midi / 12 - 1);

        /// <summary>
        /// The diatonic step a MIDI pitch is written on when its black keys are spelled with
        /// sharps (the inverse of <see cref="DiatonicToMidi"/> for white keys).
        /// </summary>
        public static int MidiToDiatonicSharps(int midi)
        {
            int octave = midi / 12 - 1;
            int pc = ((midi % 12) + 12) % 12;
            int step = pc switch
            {
                0 or 1 => 0,
                2 or 3 => 1,
                4 => 2,
                5 or 6 => 3,
                7 or 8 => 4,
                9 or 10 => 5,
                _ => 6
            };
            return octave * 7 + step;
        }

        /// <summary>
        /// Half-space position of a y, rounded to the nearest line or space. <paramref name="topLineY"/>
        /// and <paramref name="staffHeight"/> are the line-aligned bounds (four spaces high).
        /// </summary>
        public static int HalfSpaceAt(double y, double topLineY, double staffHeight)
        {
            double halfSpace = staffHeight / 8.0;
            double bottomY = topLineY + staffHeight;
            return (int)Math.Round((bottomY - y) / halfSpace, MidpointRounding.AwayFromZero);
        }

        /// <summary>The natural MIDI pitch written at a y on a staff with the given clef.</summary>
        public static int MidiAt(double y, double topLineY, double staffHeight, AtClef clef)
            => DiatonicToMidi(BottomLineDiatonic(clef) + HalfSpaceAt(y, topLineY, staffHeight));

        /// <summary>Inverse of <see cref="MidiAt"/> for a diatonic step: the y of its notehead center.</summary>
        public static double YOfDiatonic(int diatonic, double topLineY, double staffHeight, AtClef clef)
        {
            double halfSpace = staffHeight / 8.0;
            int hs = diatonic - BottomLineDiatonic(clef);
            return topLineY + staffHeight - hs * halfSpace;
        }
    }
}
