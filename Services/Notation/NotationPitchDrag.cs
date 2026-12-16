using System;
using Zylafaun.Models;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// The arithmetic of a pitch drag on the engraving (ruling D397): the pointer's distance
    /// from where it pressed, counted in staff positions. A staff position is half a staff
    /// space; the count is the nearest whole number, so the note steps once the pointer has
    /// gone more than half a position and steps back the same way, with no dead band of its
    /// own. Holds the note's pitch and spelling as the gesture found them: every step is
    /// counted from there, not from the last step, so a drag up and back lands exactly where
    /// it began.
    /// </summary>
    public sealed class NotationPitchDrag
    {
        public NotationPitchDrag(ZyNote note, double pressY, double stepPixels)
        {
            Note = note;
            OriginalMidi = note.MidiNoteNum;
            OriginalSpelling = note.Accidental;
            PressY = pressY;
            StepPixels = stepPixels > 0 ? stepPixels : 1.0;
        }

        public ZyNote Note { get; }

        public int OriginalMidi { get; }

        public Accidental OriginalSpelling { get; }

        public double PressY { get; }

        /// <summary>Pixels per staff position (half a staff space).</summary>
        public double StepPixels { get; }

        /// <summary>Staff positions the pointer now stands from the press, up positive.</summary>
        public int Steps { get; private set; }

        /// <summary>True once the pointer has stood a whole position from the press at any time — a click never did.</summary>
        public bool Moved { get; private set; }

        /// <summary>Takes the pointer's Y in the engraving's coordinates; true when the step count changed.</summary>
        public bool Update(double y)
        {
            int steps = (int)Math.Round((PressY - y) / StepPixels, MidpointRounding.AwayFromZero);
            if (steps != 0) Moved = true;
            if (steps == Steps) return false;
            Steps = steps;
            return true;
        }

        /// <summary>
        /// D562: the pointer has left the note's staff for another — the note goes back to its
        /// pitch (no steps) and the next <see cref="Update"/> on its own staff counts afresh.
        /// True when the count changed.
        /// </summary>
        public bool ResetSteps()
        {
            if (Steps == 0) return false;
            Steps = 0;
            return true;
        }

        /// <summary>
        /// Pixels per staff position from the engraved staff's height — five lines span four
        /// spaces, eight positions — or from the notehead's height (one space) when the staff's
        /// height is not known.
        /// </summary>
        public static double StepPixelsFrom(double staffHeight, double headHeight)
            => staffHeight > 0 ? staffHeight / 8.0 : Math.Max(1.0, headHeight / 2.0);
    }
}
