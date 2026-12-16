using System;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Settings;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// Ruling C147 (2026-11-20, the Harmonic Flow thread), his order: "put a switch in
    /// settings so that the user can select whether or not they want to be notified as to
    /// whether they want to accept [the lapse] when unavoidable or reject the seed that led
    /// there."
    ///
    /// The style's rules for the piece's last chord (C143: the final, its fifth and its
    /// major third only; C147: the major third only in the voice the cadence plan gave it)
    /// are lifted, one after the other, only where the search cannot finish the last
    /// phrase under them, so that no seed is lost to them. A piece written so carries what
    /// its last chord holds (<see cref="MultiVoicePiece.LastChordLapse"/>), and the
    /// deployment asks here whether the user keeps it.
    ///
    /// The mechanism is the notification guard's (D141): one Inspector line ALWAYS; with
    /// the Settings switch on (the default) and a window to ask through
    /// (<see cref="Asker"/>, assigned once by the main window at startup), the user
    /// chooses; with the switch off, or no window (tests, the bench, the probes), the piece
    /// is kept, as before the ruling.
    /// </summary>
    public static class LastChordNegotiation
    {
        /// <summary>Asks the user; true = keep the piece, false = reject the seed. Assigned
        /// once by the view layer at startup; null = no dialog, and the piece is kept.</summary>
        public static Func<string, bool>? Asker { get; set; }

        /// <summary>Test seam for the Settings switch. Null — the normal state — reads the
        /// shared settings store.</summary>
        internal static Func<bool>? AskSettingOverride { get; set; }

        // One question at a time: the seed trial's workers may reach the question
        // together.
        private static readonly object Gate = new();

        /// <summary>Whether the piece written from <paramref name="seed"/>, whose last
        /// chord holds <paramref name="lapse"/>, is kept. Called after the piece is
        /// written and before anything of it is placed.</summary>
        public static bool Keeps(long seed, string lapse)
        {
            bool ask = AskSettingOverride?.Invoke()
                ?? new SharedSettingsStore().Load().AskWhenLastChordBreaksStyleRule;
            string what = $"Seed {seed}: {lapse}.";
            var asker = Asker;
            if (!ask || asker is null)
            {
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"{what} Kept without asking ({(ask ? "no window to ask through" : "the Settings switch is off")}).");
                return true;
            }
            bool keep;
            lock (Gate)
            {
                keep = asker(
                    $"{what}\n\nKeep this piece as written, or reject the seed? "
                    + "Rejected, nothing is written from this seed.\n\n"
                    + "(Settings ▸ Other, under Notifications, turns this question off.)");
            }
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"{what} You chose {(keep ? "to keep the piece" : "to reject the seed; nothing is written from it")}.");
            return keep;
        }
    }
}
