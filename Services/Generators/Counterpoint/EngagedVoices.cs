using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint
{
    /// <summary>
    /// Ruling C224 stage 2 (2027-01-01, his words: "an agent may be applied over a long span. That
    /// span might include areas where different numbers of voices are engaged at different times
    /// within the span, so it must be able to adapt on the fly"): which free voices are ENGAGED at
    /// each given note of the piece being composed on this thread. A voice is engaged where it is
    /// to be written, and silent where the user set rests in its staff.
    /// <para>The composer sets <see cref="SilentGivens"/> for the piece it composes and the
    /// planners read it: a section's entries go to its engaged voices, its cadence is made by
    /// them, and a number of voices counted there is the number engaged. Null in every piece in
    /// which no voice is held silent, and then every planner works as it did before.</para>
    /// </summary>
    internal static class EngagedVoices
    {
        /// <summary>For each free voice (by its slot), the given notes at which it is silent; null
        /// for a voice that is engaged throughout, and null as a whole where no voice is held
        /// silent. Per thread: a piece is planned on the thread that composes it.</summary>
        [ThreadStatic] internal static IReadOnlyList<IReadOnlySet<int>?>? SilentGivens;

        /// <summary>How many voices the piece has where all are engaged: the voices it composes and
        /// the melody (as <c>CounterpointStyleAgentDefinition.NumberOfVoices</c>). 0 where the
        /// composing code has not said. Per thread.</summary>
        [ThreadStatic] internal static int VoicesOfThePiece;

        /// <summary>How many voices are engaged at that given note: the piece's, less those held silent there.</summary>
        internal static int CountAt(int given)
        {
            if (SilentGivens is not { } all) return VoicesOfThePiece;
            int silent = 0;
            foreach (var at in all)
                if (at is not null && at.Contains(given)) silent++;
            return VoicesOfThePiece - silent;
        }

        /// <summary>The style's cadence values as a passage of that many voices reads them
        /// (ruling C224: a value's figure for a number of voices); null where the composing code
        /// has handed none in, and then every cadence reads the piece's. Per thread.</summary>
        [ThreadStatic] internal static Func<int, CadenceProfile?>? CadenceProfileFor;

        /// <summary>Hands the search the writing technique's values as a passage of that many
        /// voices reads them; called by the search when it comes to a given note at which another
        /// number of voices is engaged than where it was. Null where the piece's values are the
        /// same for every number of voices engaged in it. Per thread.</summary>
        [ThreadStatic] internal static Action<int>? ValuesForVoices;

        /// <summary>For the tests and the measuring probes: told what the planners and the search
        /// do with the engaged voices (a section's order of entries, the values handed over for a
        /// number of voices). One for the whole program, not per thread: a piece is composed on
        /// another thread than the test's. Null outside a test.</summary>
        internal static Action<string>? ProbeTrace;

        /// <summary>True where that voice is silent at that given note.</summary>
        internal static bool IsSilent(int slot, int given) =>
            SilentGivens is { } all && slot >= 0 && slot < all.Count && all[slot] is { } at && at.Contains(given);

        /// <summary>True where that voice is silent at one or more of the given notes from
        /// <paramref name="first"/> to <paramref name="last"/>.</summary>
        internal static bool IsSilentIn(int slot, int first, int last)
        {
            if (SilentGivens is not { } all || slot < 0 || slot >= all.Count || all[slot] is not { } at) return false;
            for (int g = first; g <= last; g++)
                if (at.Contains(g)) return true;
            return false;
        }

        /// <summary>How many of <paramref name="slots"/> free voices are engaged through the given
        /// notes from <paramref name="first"/> to <paramref name="last"/>.</summary>
        internal static int CountIn(int slots, int first, int last) =>
            SilentGivens is null ? slots : Enumerable.Range(0, slots).Count(s => !IsSilentIn(s, first, last));
    }
}
