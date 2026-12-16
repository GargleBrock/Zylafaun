using System;
using System.Globalization;

namespace Zylafaun.Services.Generators.Counterpoint.Textures
{
    // ─────────────────────────────────────────────────────────────────────────
    // The contrapuntal TEXTURE strip — selection semantics (ISS-088 program).
    //
    // The texture selector is a single continuous axis over an ordered list of
    // discrete texture anchors (the film-strip frames). Its position is a real
    // value in [1, anchorCount]. Two readings, settled with the user 2026-07-02:
    //
    //   • EXACT integer  → a PURE anchor texture. (Landing here later opens an
    //     idiom-appropriate parameter dialog to shape that texture's character.)
    //   • BETWEEN integers → a temporal INTERLEAVE of the two CONTIGUOUS anchors:
    //     the passage alternates between them in time, and the fractional part is
    //     the share given to the UPPER (higher-numbered) neighbour. This is Byrd's
    //     "textural alternation" at the local, adjacent scale — NOT a fused hybrid
    //     voice (interleaving sequences textures, it never averages them).
    //
    // Only CONTIGUOUS anchors interleave here. Alternating arbitrary/distant
    // textures is a SECTIONAL act and belongs to the region layer (the blackboard
    // deploying the agent over spans), not to this strip — see the design notes.
    //
    // TEXTURE ⊥ IDIOM: an anchor is a voice configuration (how many parts, where
    // the cantus firmus sits, how independent the accompaniment is). It says
    // nothing about the pitch language; the idiom (modal / tonal / serial) is a
    // precondition chosen before the selector opens. This type carries no idiom.
    //
    // Pure: no UI, no engine, no chronons. Just the axis→selection reading, so the
    // window, the region layer, and tests all resolve a position identically.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// What a position on the texture strip resolves to: either a single pure
    /// anchor texture, or a temporal interleave of two contiguous anchors.
    /// Anchor indices are 1-based to match the strip's frame numbering.
    /// </summary>
    public abstract record TextureSelection
    {
        private TextureSelection() { }

        /// <summary>A single anchor texture, selected exactly (an integer position).</summary>
        public sealed record Pure(int AnchorIndex) : TextureSelection
        {
            public override string ToString() =>
                $"Texture {AnchorIndex}";
        }

        /// <summary>
        /// A temporal interleave of two CONTIGUOUS anchors. <paramref name="UpperShare"/>
        /// is the fraction of the passage given to <paramref name="UpperIndex"/> (the
        /// higher-numbered neighbour), in (0, 1); the remainder goes to
        /// <paramref name="LowerIndex"/>. Near the lower anchor UpperShare → 0; near the
        /// upper anchor UpperShare → 1.
        /// </summary>
        public sealed record Interleave(int LowerIndex, int UpperIndex, double UpperShare) : TextureSelection
        {
            public override string ToString() =>
                $"Texture {LowerIndex} ⇄ {UpperIndex} · {UpperShare * 100.0:0}% upper";
        }
    }

    /// <summary>
    /// Reads a continuous strip position into a <see cref="TextureSelection"/>. The
    /// single source of truth for the axis semantics so the UI and the region layer
    /// never drift apart on what a position means.
    /// </summary>
    public static class TextureStrip
    {
        /// <summary>How close to an integer counts as an EXACT (pure) selection.</summary>
        public const double DefaultSnapEpsilon = 0.005;

        /// <summary>
        /// Resolve <paramref name="position"/> (1-based, clamped to
        /// [1, <paramref name="anchorCount"/>]) against a strip of
        /// <paramref name="anchorCount"/> anchors. Within
        /// <paramref name="snapEpsilon"/> of an integer yields
        /// <see cref="TextureSelection.Pure"/>; otherwise
        /// <see cref="TextureSelection.Interleave"/> of the two straddled anchors,
        /// with the upper anchor's share taken from the fractional part.
        /// </summary>
        public static TextureSelection Resolve(
            double position, int anchorCount, double snapEpsilon = DefaultSnapEpsilon)
        {
            if (anchorCount < 1)
                throw new ArgumentOutOfRangeException(
                    nameof(anchorCount), anchorCount, "A strip needs at least one anchor.");
            if (double.IsNaN(position))
                throw new ArgumentException("Position must be a real number.", nameof(position));

            double clamped = Math.Clamp(position, 1.0, anchorCount);

            double nearest = Math.Round(clamped);
            if (Math.Abs(clamped - nearest) < snapEpsilon)
                return new TextureSelection.Pure((int)nearest);

            int lower = (int)Math.Floor(clamped);
            int upper = lower + 1;
            // Guard the top edge: floor of a just-under-max value still leaves a valid
            // upper neighbour, but clamp defensively so upper never exceeds anchorCount.
            if (upper > anchorCount)
                return new TextureSelection.Pure(anchorCount);

            double upperShare = clamped - lower; // (0, 1) here — the integer case returned above
            return new TextureSelection.Interleave(lower, upper, upperShare);
        }
    }
}
