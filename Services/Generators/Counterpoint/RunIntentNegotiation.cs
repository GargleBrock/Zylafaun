using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // Ruling D285 (2026-09-05), first instance (the C89 run intents): a failed
    // attempt is NEGOTIATED with the user before it is abandoned — the system
    // brings the failure and its full context before the user and offers the
    // compromises, and the user chooses, including choosing to abandon.
    //
    // The mechanism is the D141 Confirmer pattern: a handler delegate a window
    // installs; a caller with no window (D78) gets the DEFAULT — accept the
    // piece as composed — with the full context written to the Inspector log,
    // so the failure is never silently absorbed even headless.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>One planned run-chain segment the solved piece did not
    /// realize: the chain it belongs to, where it was planned, whose voice it
    /// was, and what the search composed there instead.</summary>
    public sealed record UnrealizedRunIntent(
        int ChainId, int ChainLength, int Ordinal,
        int PointIndex, string VoiceName, long StartChronons,
        string ComposedInstead);

    /// <summary>The full context of a run-intent failure (D285): every
    /// unrealized segment, beside the plan's totals so the user sees the
    /// proportion, and whether the strengthened retry is still available
    /// (each re-solve is offered once per composition).</summary>
    public sealed record RunIntentFailureContext(
        IReadOnlyList<UnrealizedRunIntent> Unrealized,
        int PlannedSegments, int RealizedSegments,
        bool RetryAvailable);

    /// <summary>The user's word on the failure.</summary>
    public enum RunIntentResolution
    {
        /// <summary>Keep the piece as composed; the unrealized intents stand
        /// recorded in the Inspector log.</summary>
        AcceptAsComposed = 0,
        /// <summary>Re-solve once with the intent bias strengthened
        /// (the intents' Scale doubled).</summary>
        RetryStronger = 1,
        /// <summary>Re-solve once with the planned chains withdrawn — the
        /// piece composes under the background ladder alone.</summary>
        WithdrawPlannedChains = 2,
    }

    /// <summary>The D285 negotiation seam for C89 run intents.</summary>
    public static class RunIntentNegotiation
    {
        /// <summary>The window's handler; called on the composing thread with
        /// the full failure context, returns the user's choice. Null — the
        /// headless default — accepts as composed after the context is
        /// logged. A window marshals to its dispatcher itself (the C43
        /// governor's threading pattern).</summary>
        public static Func<RunIntentFailureContext, RunIntentResolution>? Handler;
    }
}
