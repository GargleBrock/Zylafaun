using System;
using Zylafaun.Models;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // Ruling C195 first amendment (2026-12-21), his choice between two openings before a given
    // melody that differ in the seed alone: the one whose accompanying voices move (252) over the
    // one where three notes two measures long stand in measures 2 to 6 (251). "yes, no note longer
    // than a whole note". In the measures before the given melody's first note (an opening, ruling
    // C195: three whole measures at the least) a note whose length the search draws is a whole note
    // at the longest. A note a plan prescribes (a statement of the soggetto) or the user wrote keeps
    // its length.
    public sealed partial class JointVoiceSearchEngine
    {
        /// <summary>For comparison only: true = the notes of the opening take any length the
        /// table offers, as before the amendment.</summary>
        [ThreadStatic] internal static bool ProbeOpeningNotesOfAnyLength;

        // Where the opening ends, in chronons from the piece's start; 0 = the piece has none.
        private long _openingEnd;

        private void ReadOpeningNoteLengths()
        {
            int bars = Imitation.ImitationPlanner.BarsBeforeTheGivenMelody;
            _openingEnd = ProbeOpeningNotesOfAnyLength || bars < Imitation.ImitationPlanner.LeastBarsOfAnOpening
                ? 0 : bars * (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        }

        /// <summary>Whether a note struck at the column, its length drawn by the search, may be
        /// no longer than a whole note: the column lies in the opening before the given melody.</summary>
        private bool WholeNoteAtTheLongest(int col) => _columns[col].Start < _openingEnd;
    }
}
