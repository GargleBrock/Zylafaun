using System;

namespace Zylafaun.Services.Generators.Counterpoint.Cadences
{
    // ─────────────────────────────────────────────────────────────────────────
    // The procedure that writes the piece's last close, named by the style's
    // data, mode by mode (ruling C150, 2026-11-21).
    //
    // His words: "our data now includes the mode, so the data could control a
    // switch that changed the processing path when Phrygian mode was being used.
    // I think we will encounter many such special cases in more modern
    // treatments of counterpoint."
    //
    // So the engine holds PROCEDURES, each with a name, and a style's data holds
    // a TABLE whose lines say which procedure a mode takes
    // (CadenceProfile.LastCloseProcedureFor). The planner, the search and the
    // composer are handed the procedure and read it; none of them reads the
    // mode's name to decide what to do. A later special case is one more line in
    // a style's table, and a new procedure only where none of these serves.
    //
    // One name everywhere (D536): the name here is the name a screen or a saved
    // file would hold (LastCloseProcedureNames.IdOf gives the same words in lower
    // case with hyphens, by rule, with no table between the two). Neither a
    // screen nor a saved file holds one yet.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>A procedure for writing the piece's last close (ruling C150).</summary>
    public enum LastCloseProcedure
    {
        /// <summary>The procedure of rulings C143 and C146, the only one before
        /// C150. The lowest voice's way into the last sonority is drawn first, at
        /// Palestrina's rates for the mode; whether the sonority holds a major third
        /// is drawn at his share for that way; the voice taking the third is fitted
        /// afterwards, and where it cannot be fitted the third is given up, after the
        /// fallbacks of C146's first amendment.</summary>
        LowestVoiceFirst = 0,

        /// <summary>The last sonority always holds the major third. The voice that
        /// takes it is drawn at Palestrina's shares for the mode (the top voice, the
        /// second from the top, or the voice just above the lowest); its two tones,
        /// the approach and the third, are binding: the search does not give them up
        /// at the count of refusals at which it gives up any other planned tone. The
        /// lowest voice's way is drawn at his rates as before and is the part that
        /// yields: its planned approach is given up at the usual count, and where none
        /// of his ways fits its approach is left to the search, never brought from the
        /// fifth. A voice rising onto the final comes by the tone that agrees with the
        /// third's planned approach. Where the search cannot finish the piece with the
        /// close so planned, the piece is written again with the older close (the
        /// lowest voice from the fifth), the major third still binding in the voice
        /// drawn. A close written without the third is written again with his next
        /// way of the lowest voice, and a piece that still lacks it is reported for
        /// the last-chord question of ruling C147, never kept silently.</summary>
        MajorThirdFirst = 1,
    }

    /// <summary>One line of a style's table of last-close procedures: in this mode
    /// (named as the corpus names it: "Dorian", "Phrygian", "Lydian", "Mixolydian",
    /// "Aeolian", "Ionian"), this procedure. <paramref name="ThirdVoice"/> is his
    /// figure for which voice holds the last sonority's major third in that mode;
    /// <see cref="LastCloseProcedure.MajorThirdFirst"/> draws the voice from it, and
    /// <see cref="LastCloseProcedure.LowestVoiceFirst"/> does not read it (the third
    /// goes to the first voice from the top whose range holds it, as before).</summary>
    public sealed record LastCloseProcedureLine(
        string Mode, LastCloseProcedure Procedure, ThirdVoiceShares? ThirdVoice = null);

    /// <summary>Ruling C150: which voice above the lowest holds the major third of
    /// the piece's last sonority, as counts of Palestrina's four-voice movements of
    /// one mode whose last sonority holds one, the voices counted from the top by
    /// their closing pitch: the top voice, the second from the top, the third from
    /// the top (in four voices, the voice just above the lowest). Measured with
    /// <c>HarmonicFlowComparisonProbe.DumpFinalCloseVoices</c>, the table "Which
    /// voice holds the last sonority's major third".</summary>
    public sealed record ThirdVoiceShares(double Top, double SecondFromTop, double ThirdFromTop)
    {
        /// <summary>The share for the voice at <paramref name="place"/> counted from
        /// the top (0 = the top voice); every place from the third down takes the
        /// third's share.</summary>
        public double At(int place) => place switch
        {
            0 => Top,
            1 => SecondFromTop,
            _ => ThirdFromTop,
        };
    }

    /// <summary>The names of the procedures as a screen or a saved file would
    /// hold them (D536).</summary>
    public static class LastCloseProcedureNames
    {
        /// <summary>The procedure's name in lower case with hyphens between its
        /// words: "lowest-voice-first", "major-third-first".</summary>
        public static string IdOf(LastCloseProcedure procedure)
        {
            string name = procedure.ToString();
            var id = new System.Text.StringBuilder(name.Length + 4);
            for (int i = 0; i < name.Length; i++)
            {
                if (i > 0 && char.IsUpper(name[i])) id.Append('-');
                id.Append(char.ToLowerInvariant(name[i]));
            }
            return id.ToString();
        }

        /// <summary>The procedure a name stands for, or null where no procedure
        /// has that name.</summary>
        public static LastCloseProcedure? Named(string? id)
        {
            foreach (var procedure in Enum.GetValues<LastCloseProcedure>())
                if (string.Equals(IdOf(procedure), id, StringComparison.Ordinal)) return procedure;
            return null;
        }
    }
}
