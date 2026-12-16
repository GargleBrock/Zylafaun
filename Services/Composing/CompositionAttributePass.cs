using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Attributes;
using Zylafaun.Models.Symbols;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// The attribute stage of a realization pass: publishes the composition's
    /// global attributes into a fresh <see cref="SharedAttributeStore"/> before the
    /// pass runs, and judges/reports the store after it — the dialog → store wire
    /// of the ratified model (rulings A20/A21).
    ///
    /// Every published attribute carries <see cref="SymbolSource.User"/>: the
    /// composition's attribute index holds what the user authored in the
    /// Composition Initialization dialog. Recognition is each process's own
    /// business; until recognizing processes exist, every attribute reports as an
    /// orphan — that is the truthful state, shown in the Inspector.
    /// </summary>
    public static class CompositionAttributePass
    {
        /// <summary>
        /// Publish every attribute of <paramref name="composition"/> into a new
        /// store. Returns null — and logs nothing — when there is no composition
        /// or it has no attributes, so a composition without attributes costs no
        /// Inspector noise.
        /// </summary>
        public static SharedAttributeStore? PublishFrom(Composition? composition)
        {
            if (composition is null || composition.Attributes.Count == 0) return null;

            var store = new SharedAttributeStore();
            var published = composition.Attributes
                .Count(attribute => store.Publish(attribute, SymbolSource.User));

            TraceLogger.LogInspectorEvent("Attributes",
                $"{published} attribute(s) published to the Shared Attribute Store: "
                + string.Join(", ", store.All.Select(e => e.Attribute.Name)) + ".");
            return store;
        }

        /// <summary>
        /// Judge the pass and log the outcome: one line naming the orphans
        /// (recognized by no process), one naming attributes recognized but
        /// rejected by every recognizer, or one line saying all were acted on.
        /// Returns the report for callers that want the data.
        /// </summary>
        public static StorePassReport? Report(SharedAttributeStore? store)
        {
            if (store is null) return null;

            var report = store.EndOfPassReport();
            if (report.OrphanNames.Count > 0)
            {
                TraceLogger.LogInspectorEvent("Attributes",
                    $"Pass complete — {report.OrphanNames.Count} orphan(s), recognized by no process: "
                    + string.Join(", ", report.OrphanNames) + ".");
            }
            if (report.RejectedByAllNames.Count > 0)
            {
                TraceLogger.LogInspectorEvent("Attributes",
                    $"Pass complete — {report.RejectedByAllNames.Count} recognized but rejected by every recognizer: "
                    + string.Join(", ", report.RejectedByAllNames) + ".");
            }
            if (report.OrphanNames.Count == 0 && report.RejectedByAllNames.Count == 0)
            {
                TraceLogger.LogInspectorEvent("Attributes",
                    "Pass complete — every remaining attribute was recognized and accepted.");
            }
            return report;
        }
    }
}
