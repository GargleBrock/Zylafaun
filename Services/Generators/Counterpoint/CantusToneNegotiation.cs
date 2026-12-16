using System;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ───────────────────────────────────────────────────
    // The hot-spot advisor, stage S1 (2026-11-06, HOT_SPOT_ADVISOR_PLAN.md;
    // RULINGS C118 when built). His ruling: "Modifying the Cantus Firmus or any
    // user given line, should be handled that way" — as a SUGGESTION put to the
    // user, never an act. The C23 dead-end tone modification (one chant tone at
    // the stuck onset moved to the nearest workable scale tone, the piece
    // re-solved) had acted on its own at the end of the relief ladder and told
    // only the Inspector log; it now asks.
    //
    // The mechanism is the D285 seam's: a handler delegate the window installs,
    // called on the composing thread; the window marshals to its dispatcher
    // itself. The headless default is the OPPOSITE of D285's: with no window to
    // ask, the given line is left as it is (declined), and the suggestion is
    // written to the Inspector log.
    // ───────────────────────────────────────────────────

    /// <summary>One suggested change to a note of the given line at a dead end:
    /// the note (1-based among the given line's notes), its pitch and the
    /// suggested one, where it stands, the voice the search could not write
    /// there, and the hot-spot account when the search recorded one.</summary>
    public sealed record CantusToneSuggestion(
        int NoteNumber, int FromPitch, int ToPitch, long StartChronons,
        string StuckVoiceName, string? HotSpotAccount);

    /// <summary>The seam through which a suggested change to the given line is
    /// put to the user.</summary>
    public static class CantusToneNegotiation
    {
        /// <summary>The window's handler: true = the user accepts the change and
        /// the piece is re-solved with it; false = the line stays as it is and
        /// the dead end stands. Null — no window — declines.</summary>
        public static Func<CantusToneSuggestion, bool>? Handler;
    }
}
