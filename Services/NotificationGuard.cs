using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Settings;

namespace Zylafaun.Services
{
    /// <summary>
    /// The notification guard (ruling D141, second through fifth amendments):
    /// the system checks FIRST and confirms — never after the fact — before it
    /// replaces or alters the USER'S events. The user's events are those whose
    /// basic provenance says so: created by the user
    /// (<see cref="ChannelEvent.SourceKind"/> is User) or altered by the user
    /// since creation (<see cref="ChannelEvent.AlteredByUser"/>).
    ///
    /// A system path that intends to modify or remove existing events calls
    /// <see cref="ConfirmSystemChange"/> with what it is ABOUT to touch, and
    /// proceeds only on true. When none of the events is the user's, the
    /// answer is true silently. When some are, one Inspector line is written
    /// ALWAYS, and then: with the Settings ▸ Other switch ON (the default),
    /// the user is asked through <see cref="Confirmer"/> and the answer is
    /// the user's; with the switch OFF (his third amendment puts it there),
    /// the change proceeds without asking — the Inspector line remains the
    /// record.
    ///
    /// The dialog itself is the view layer's: <see cref="Confirmer"/> is
    /// assigned once at application startup and shows the house confirmation
    /// (MessageBoxLite, Proceed / Cancel). A caller with no window (tests, a
    /// headless run) leaves it null: the change proceeds, Inspector line
    /// written — the operation lives whole in this service (the D78
    /// placement rule).
    /// </summary>
    public static class NotificationGuard
    {
        /// <summary>Asks the user to confirm; true = proceed. Assigned once by
        /// the view layer at startup; null = no dialog (headless, tests) and
        /// the change proceeds.</summary>
        public static Func<string, bool>? Confirmer { get; set; }

        /// <summary>Test seam for the Settings ▸ Other switch. Null — the
        /// normal state — reads the shared settings store.</summary>
        internal static Func<bool>? ConfirmSettingOverride { get; set; }

        /// <summary>The user's events among <paramref name="events"/>: those
        /// the user created, plus those the user has altered.</summary>
        public static int CountUserEvents(IEnumerable<ChannelEvent> events)
            => events.Count(e => e.SourceKind == EventSourceKind.User || e.AlteredByUser);

        /// <summary>
        /// Asks whether a system process may modify or remove the given
        /// events — called BEFORE the change, and the caller proceeds only on
        /// true. <paramref name="processName"/> names the process as the user
        /// knows it ("Dynamics apply"); <paramref name="action"/> says what it
        /// intends, plainly ("rewrite note velocities from the suite
        /// dynamics"). No user events among them: true, silently.
        /// </summary>
        public static bool ConfirmSystemChange(
            string processName, string action, IEnumerable<ChannelEvent> affected)
        {
            int count = CountUserEvents(affected);
            if (count == 0) return true;

            bool ask = ConfirmSettingOverride?.Invoke()
                ?? new SharedSettingsStore().Load().ConfirmBeforeSystemModifiesUserEvents;
            string message =
                $"{processName} intends to {action} — {count} event(s) you created or altered are affected.";

            if (!ask || Confirmer is null)
            {
                TraceLogger.LogInspectorEvent("NotificationGuard",
                    $"{message} Proceeded without asking ({(ask ? "no dialog available" : "the Settings ▸ Other switch is off")}).");
                return true;
            }

            bool proceed = Confirmer($"{message}\n\nProceed?");
            TraceLogger.LogInspectorEvent("NotificationGuard",
                $"{message} You chose {(proceed ? "Proceed" : "Cancel")}.");
            return proceed;
        }
    }
}
