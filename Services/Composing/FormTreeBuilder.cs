using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Composing
{
    // ─────────────────────────────────────────────────────────────────────────
    // Step 3 of the first two-voice cantus-firmus piece (FIRST_COMPOSITION_PLAN.md):
    // seat the CF's phrase runs (from PhraseSpanExtractor) into a real sheaf form-tree
    // — the FIRST actual exercise of Sheaf.Express() anywhere in the codebase.
    //
    // This is where the form (the CF's phrase structure) becomes the composition's
    // formal skeleton: a root sheaf spanning [0, TotalChronons) segmented into one
    // contiguous child sheaf per phrase run. The caller (step 5) later fills each
    // leaf; it never sees the whole piece, only a leaf's span.
    //
    // THE REST-GAP RECONCILIATION (§4 known risk, decided against real numbers):
    // the raw phrase runs are NOT contiguous — there is an inter-phrase rest (a
    // breath, ~a quarter-note, larger at group boundaries) between each run. Fed raw
    // to Express(validateContiguity: true) they FAIL ValidateChildren (gaps).
    //
    // We resolve it by OPTION (a): absorb each gap into the LEADING edge of the leaf
    // it announces. Leaf i spans [end of leaf i-1, end of leaf i's last note); the
    // first leaf starts at 0. Chosen over (b) explicit rest-leaves and (c) relaxing
    // contiguity because:
    //   • It keeps leaves 1:1 with phrase runs — exactly what the caller fills. Rest
    //     leaves (b) would be leaves the caller has no phrase arc for; relaxing (c)
    //     would abandon the model's contiguity invariant on its very first real use.
    //   • Musically honest for a cantus firmus: the inter-phrase rest is the breath
    //     BEFORE a phrase, so folding it into that phrase's leading edge just starts
    //     the accompanying arc at the breath.
    // The runs already reach TotalChronons exactly (proven), so gap-absorbed leaves
    // abut and sum to the root length — ValidateChildren accepts them.
    //
    // Pure: builds Models.Sheaf nodes only; no UI, no blackboard, no playback. Chronons.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Builds a sheaf form-tree from ordered phrase-run leaves via the first real
    /// <see cref="Sheaf.Express(System.Collections.Generic.IEnumerable{Sheaf}, bool)"/>
    /// call. Each leaf becomes one contiguous child sheaf; inter-phrase rest gaps are
    /// absorbed into the leading edge of the following leaf so the children tile the
    /// root exactly.
    /// </summary>
    public static class FormTreeBuilder
    {
        /// <summary>
        /// One built leaf sheaf, paired with the phrase run it came from, so a caller
        /// can partition CF events into the same leaf (step 4) without re-deriving the
        /// mapping. <see cref="Leaf"/> is the source run (its raw <c>Span</c> holds the
        /// NOTE span); <see cref="Sheaf"/>'s <c>Offset</c>/<c>Length</c> hold the
        /// GAP-ABSORBED span (leading breath folded in).
        /// </summary>
        public readonly record struct FormLeaf(PhraseLeaf Leaf, Sheaf Sheaf);

        /// <summary>The result of a form-tree build: the root and its leaf sheaves in order.</summary>
        public readonly record struct FormTree(Sheaf Root, IReadOnlyList<FormLeaf> Leaves);

        /// <summary>
        /// Build the form-tree. <paramref name="leaves"/> must be the ordered phrase
        /// runs from <see cref="PhraseSpanExtractor.Extract"/> (contiguous within a run,
        /// gapped between runs), and <paramref name="totalLength"/> the CF's
        /// <see cref="Models.Resources.Melodies.MelodyAsset.TotalChronons"/>. Throws if
        /// the leaves cannot tile <paramref name="totalLength"/> (e.g. the last note
        /// ends past it, or a run starts before the previous run's notes end).
        /// </summary>
        public static FormTree Build(IReadOnlyList<PhraseLeaf> leaves, ulong totalLength)
        {
            if (leaves is null) throw new ArgumentNullException(nameof(leaves));
            if (leaves.Count == 0)
                throw new InvalidOperationException("Cannot build a form-tree from zero phrase runs.");
            if (leaves[^1].Span.End != totalLength)
                throw new InvalidOperationException(
                    $"Phrase runs do not reach TotalChronons: last run ends at {leaves[^1].Span.End}, " +
                    $"expected {totalLength}. The CF partition is not exact.");

            var root = new Sheaf
            {
                Name = "CF form root",
                Offset = 0,
                Length = totalLength,
                Role = "Foundation",
            };

            var childSheaves = new List<Sheaf>(leaves.Count);
            var formLeaves = new List<FormLeaf>(leaves.Count);
            ulong cursor = 0; // end of the previous leaf; the next leaf absorbs the gap up to here

            for (int i = 0; i < leaves.Count; i++)
            {
                var run = leaves[i];
                ulong start = cursor;                 // gap-absorbed: begins where the previous leaf ended
                ulong end = run.Span.End;             // ends at this run's last note

                if (end <= start)
                    throw new InvalidOperationException(
                        $"Phrase run {i} (phrase {run.PhraseNodeId}) ends at {end} but the previous leaf " +
                        $"already reached {start}; runs overlap or are out of order.");

                var child = new Sheaf
                {
                    Name = $"Phrase run {i} ({run.PhraseNodeId:N})",
                    Offset = start,
                    Length = end - start,
                    Role = "Phrase",
                    IsSurface = false,
                };

                childSheaves.Add(child);
                formLeaves.Add(new FormLeaf(run, child));
                cursor = end;
            }

            // The first real Sheaf.Express() run. validateContiguity: true asserts the
            // gap-absorbed children are contiguous and sum to the root length.
            root.Express(childSheaves, validateContiguity: true);

            return new FormTree(root, formLeaves);
        }
    }
}
