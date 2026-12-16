using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Services.Composing
{
    // ─────────────────────────────────────────────────────────────────────────
    // Step 2 of the first two-voice cantus-firmus piece (FIRST_COMPOSITION_PLAN.md):
    // read the CF's phrase form-spans from a generator-backed MelodyAsset.
    //
    // This is GENERATOR PROVENANCE, not surface inference: the CF is supplied WITH
    // its recipe (MelodyAsset.Recipe != null), so its structure travels with it.
    // We read that structure — we do not guess it from the notes (idiom→form→surface
    // is forward-only; see IDIOM_FORM_SURFACE_MODEL.md §0).
    //
    // Why not read the recipe node durations directly? Because they are a LAYOUT
    // SKETCH, not a partition of the realized surface: the three totals (suite / Σ
    // units / Σ phrases) disagree, a whole unit can have zero phrase children, and
    // no single factor maps Duration→chronons (ISS-083 tracks reconciling that).
    // What IS exact is note-level provenance: each surface ZyNote carries a
    // ProgenitorLink.SourceWordId, and each recipe Word snapshot carries a NodeId.
    // Joining them and sweeping notes in absolute-time order yields contiguous
    // phrase runs that tile the CF to TotalChronons exactly.
    //
    // The surface REUSES phrase nodes (reprise): a run sequence like
    // (0 1 2)(3 4 5)(3 4 5)(0 1 2) means the same phrase recurs — richer than a
    // flat phrase list, and the accompanying voice inherits that AABA-ish shape.
    //
    // Pure read: no UI, no blackboard, no mutation of the asset. Chronons only.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// One phrase-run leaf of the CF: the span of one contiguous run of notes that
    /// all belong to the same recipe phrase node. Because the surface reuses phrase
    /// nodes, the same <see cref="PhraseNodeId"/> can appear on more than one leaf
    /// (reprise); <see cref="RunIndex"/> is the leaf's position in emission order.
    /// </summary>
    /// <param name="PhraseNodeId">The recipe phrase (or bare word) node this run came from.</param>
    /// <param name="Span">Half-open absolute chronon span <c>[Start, Start+Duration)</c> of the run's notes.</param>
    /// <param name="RunIndex">Zero-based position of this leaf in absolute-time order.</param>
    /// <param name="NoteCount">How many surface notes fell in this run.</param>
    public readonly record struct PhraseLeaf(
        Guid PhraseNodeId,
        ChrononSpan Span,
        int RunIndex,
        int NoteCount);

    /// <summary>
    /// Reads the ordered phrase-run leaves from a generator-backed cantus-firmus
    /// <see cref="MelodyAsset"/> via note-level provenance. The result is the raw
    /// note-derived partition: leaves are contiguous WITHIN a run but there are
    /// rest gaps BETWEEN runs (the inter-phrase breaths). Reconciling those gaps
    /// into a contiguous form-tree is step 3's job, not this extractor's — here we
    /// report exactly what the notes say.
    /// </summary>
    public static class PhraseSpanExtractor
    {
        /// <summary>
        /// Extract the ordered phrase-run leaves from <paramref name="asset"/>.
        /// Requires a metric asset that carries a recipe. Throws if either is missing.
        /// </summary>
        public static IReadOnlyList<PhraseLeaf> Extract(MelodyAsset asset)
        {
            if (asset is null) throw new ArgumentNullException(nameof(asset));
            if (asset.BarKind == SurfaceBarKind.Ametric)
                throw new NotSupportedException(
                    "PhraseSpanExtractor reads metric cantus-firmus assets only; a-metric assets are handled later.");
            if (asset.Recipe is null)
                throw new InvalidOperationException(
                    "Cannot read phrase form-spans: the CF asset carries no recipe (bare voice channel). " +
                    "Per the provenance rule, a CF without a generator must have its form supplied by the user, " +
                    "not inferred by the machine.");

            var wordToPhrase = BuildWordToPhraseMap(asset.Recipe.Suite);

            // Sweep every surface note in absolute-time order; start a new run each
            // time the note's owning phrase changes. Order by absolute start so bars
            // in any order still produce a single monotonic pass.
            var notes = asset.Bars
                .OfType<ChannelBar_Voice>()
                .SelectMany(b => b.Notes)
                .OrderBy(n => n.AbsoluteStartTime)
                .ToList();

            var leaves = new List<PhraseLeaf>();
            Guid? runPhrase = null;
            ulong runStart = 0;
            ulong runEnd = 0;
            int runCount = 0;

            void FlushRun()
            {
                if (runPhrase is Guid p && runCount > 0)
                {
                    leaves.Add(new PhraseLeaf(
                        PhraseNodeId: p,
                        Span: new ChrononSpan(runStart, runEnd - runStart),
                        RunIndex: leaves.Count,
                        NoteCount: runCount));
                }
            }

            foreach (var note in notes)
            {
                if (!TryResolvePhrase(note, wordToPhrase, out var phrase))
                    throw new InvalidOperationException(
                        $"Surface note at chronon {note.AbsoluteStartTime} has no resolvable phrase provenance " +
                        $"(SourceWordId='{note.ProgenitorLink?.SourceWordId}'). The join between surface word-ids " +
                        "and recipe phrase nodes is incomplete; the CF cannot be partitioned.");

                ulong start = note.AbsoluteStartTime;
                ulong end = start + (note.MetricChronons ?? 0UL);

                if (runPhrase is null || phrase != runPhrase.Value)
                {
                    FlushRun();
                    runPhrase = phrase;
                    runStart = start;
                    runEnd = end;
                    runCount = 1;
                }
                else
                {
                    if (end > runEnd) runEnd = end;
                    runCount++;
                }
            }

            FlushRun();
            return leaves;
        }

        /// <summary>
        /// Map every recipe Word node's id to the id of the phrase that contains it.
        /// A Word directly under a non-phrase ancestor (a "bare" word with no phrase
        /// parent) maps to itself, so it forms its own single-word leaf. Walks the
        /// snapshot tree depth-first; the enclosing phrase is the nearest Phrase
        /// ancestor. Internal since 2026-08-03 (ruling C15): the semibreve
        /// normalizer classifies breath gaps as word-level or phrase-level with
        /// the same join.
        /// </summary>
        internal static Dictionary<Guid, Guid> BuildWordToPhraseMap(ChantTimelineNodeSnapshot root)
        {
            var map = new Dictionary<Guid, Guid>();
            Walk(root, enclosingPhrase: null);
            return map;

            void Walk(ChantTimelineNodeSnapshot node, Guid? enclosingPhrase)
            {
                Guid? phraseForChildren = enclosingPhrase;

                if (string.Equals(node.Kind, "Phrase", StringComparison.OrdinalIgnoreCase))
                {
                    if (node.NodeId is Guid pid) phraseForChildren = pid;
                }
                else if (string.Equals(node.Kind, "Word", StringComparison.OrdinalIgnoreCase))
                {
                    if (node.NodeId is Guid wid)
                        map[wid] = enclosingPhrase ?? wid; // bare word owns itself
                }

                foreach (var child in node.Children)
                    Walk(child, phraseForChildren);
            }
        }

        /// <summary>
        /// Resolve a surface note to its owning phrase via the word→phrase map. The
        /// provenance SourceWordId is a stringified Guid (format may differ from the
        /// snapshot NodeId's default format — one is "N", the other "D"), so both are
        /// parsed to <see cref="Guid"/> before comparing, which normalizes braces,
        /// dashes and case in one step.
        /// </summary>
        internal static bool TryResolvePhrase(
            ZyNote note, IReadOnlyDictionary<Guid, Guid> wordToPhrase, out Guid phrase)
        {
            phrase = Guid.Empty;
            var wordId = note.ProgenitorLink?.SourceWordId;
            if (string.IsNullOrWhiteSpace(wordId)) return false;
            if (!Guid.TryParse(wordId, out var wid)) return false;
            return wordToPhrase.TryGetValue(wid, out phrase);
        }
    }
}
