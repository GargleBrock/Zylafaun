using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Composing
{
    // ─────────────────────────────────────────────────────────────────────────
    // The Two-Sided Counterpoint Tree (Design, etc/TWO_SIDED_COUNTERPOINT_TREE.md).
    //
    // Replaces FormTreeBuilder's flat single-spine shape (root → phrase leaves, free
    // voice collapsed in). Builds the shape locked in discussion 2026-07-01:
    //
    //              CF SIDE                COMPOSED SIDE
    //       given-melody lateral      composed-voice lateral
    //       tree (BranchIndex −1)     tree (BranchIndex +1)
    //       = the chant's OWN         = the free voice fitted to the
    //         generator hierarchy       given side, its OWN branch and
    //         (Unit → Phrase → Word)    its OWN division: Phrase runs
    //         in EMISSION ORDER         (the spans the caller was
    //         (reprise = repeated        commissioned over) carrying
    //          subtree at real time)     the note leaves
    //                        \          /
    //                         \        /
    //                         root  (junction only — no phrase content)
    //
    // ORIENTATION (corrected 2026-07-02): the tree stands like a plant — the ROOT is at
    // the BOTTOM (most abstract) and the LEAVES/surface are at the TOP (most concrete);
    // derivation grows UPWARD toward concreteness. "Above" a node = closer to the
    // surface; "below" = closer to the root. The diagram is drawn accordingly.
    //
    // WHY EMISSION-ORDER-FROM-PROVENANCE (not recipe durations): the recipe snapshot
    // durations are a LAYOUT SKETCH — they do not tile the realized surface (ISS-083).
    // What IS exact is note provenance: each surface note carries a
    // ProgenitorLink.SourceWordId, each recipe Word snapshot carries a NodeId. So the
    // hierarchy/identity comes from the snapshot, but every node's chronon span comes
    // from the NOTES underneath it — the CF side therefore tiles TotalChronons exactly.
    // The surface reuses phrase/unit nodes (reprise); walking notes in absolute order
    // makes a reused phrase appear as a repeated subtree AT ITS REAL TIME, faithful to
    // what actually sounds.
    //
    // Pure: builds Models.DeepStructureNode nodes only; no UI, no blackboard, no
    // playback. Chronons throughout.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Branch-index convention for the two sides of the root junction, expressed so the
    /// Navigator's Z formula (<c>z = -BranchIndex * spacing</c>) places them front vs. back
    /// in the face-on view. +Z is toward the user, so the DOMINANT/given tree must land at
    /// +Z (front) and the composed voices at −Z (behind):
    ///   • dominant side BranchIndex = −1  → z = +spacing  (front, toward user)
    ///   • composed side BranchIndex = +1  → z = −spacing  (behind)
    /// The root is 0 (the center plane). This generalizes: extra composed voices take +2,
    /// +3… (further behind); a future idiom needing multiple given strata would take −2,
    /// −3… (further front). See TWO_SIDED_COUNTERPOINT_TREE.md.
    /// </summary>
    public static class TwoSidedTreeBranches
    {
        /// <summary>The given/dominant melody (cantus firmus) — the FRONT side (+Z, toward the user).</summary>
        public const int CantusFirmusSide = -1;

        /// <summary>The composed voice(s) fitted to the given melody — the BACK side (−Z, behind).</summary>
        public const int ComposedSide = 1;
    }

    /// <summary>
    /// Builds the two-sided counterpoint tree: a root junction with the given melody's
    /// own generator hierarchy on one side and the composed voice(s) on the other.
    /// </summary>
    public static class TwoSidedTreeBuilder
    {
        /// <summary>
        /// Build the tree. <paramref name="cfAsset"/> must carry a recipe (its generator
        /// hierarchy) and metric notes with word provenance. <paramref name="freeVoicePhrases"/>
        /// is the already-realized composed voice as absolute-chronon events, one group per
        /// span the caller was commissioned over — the free voice's own phrase division
        /// (generation provenance, not analysis of the surface).
        /// <paramref name="totalLength"/> is the CF's TotalChronons (the whole piece span).
        /// </summary>
        public static DeepStructureNode Build(
            MelodyAsset cfAsset,
            IReadOnlyList<IReadOnlyList<VoiceEvent>> freeVoicePhrases,
            ulong totalLength)
            => Build(cfAsset,
                     new[] { ("Free voice", freeVoicePhrases) },
                     totalLength);

        /// <summary>
        /// The N-voice form (Phase 4): each composed voice is its OWN lateral tree
        /// behind the root, taking BranchIndex +1, +2, … in the given order (further
        /// behind per the locked convention). The CF side is unchanged.
        /// </summary>
        public static DeepStructureNode Build(
            MelodyAsset cfAsset,
            IReadOnlyList<(string Name, IReadOnlyList<IReadOnlyList<VoiceEvent>> Phrases)> composedVoices,
            ulong totalLength,
            // C126 step 3 (2026-11-09): a melody read from the score carries no recipe; its
            // phrases (by its rests) come with it and make its side of the tree — one unit,
            // one node per phrase, no word level.
            IReadOnlyList<ChrononSpan>? cfPhrases = null)
        {
            if (cfAsset is null) throw new ArgumentNullException(nameof(cfAsset));
            if (composedVoices is null) throw new ArgumentNullException(nameof(composedVoices));
            if (cfAsset.Recipe is null && cfPhrases is null)
                throw new InvalidOperationException(
                    "Cannot build the CF side: the cantus-firmus asset carries no recipe " +
                    "(its generator hierarchy). A given melody must bring its own tree.");

            string title = string.IsNullOrWhiteSpace(cfAsset.ResourceNameId)
                ? "Cantus firmus" : cfAsset.ResourceNameId;

            var root = new DeepStructureNode
            {
                Name = "Counterpoint root",
                Offset = 0,
                Length = totalLength,
                Role = "Foundation",
                BranchIndex = 0,
            };

            var cfSide = cfAsset.Recipe is not null
                ? BuildCantusFirmusSide(cfAsset, totalLength, title)
                : BuildGivenMelodySide(cfPhrases!, totalLength, title);
            root.AddChild(cfSide);

            for (int v = 0; v < composedVoices.Count; v++)
            {
                int branch = TwoSidedTreeBranches.ComposedSide + v; // +1, +2, …
                root.AddChild(BuildComposedSide(
                    composedVoices[v].Phrases, totalLength, composedVoices[v].Name, branch));
            }

            // The builders above set ABSOLUTE chronon spans (needed for emission-order
            // grouping and contiguity). DeepStructureNode.Offset is contracted to be
            // PARENT-RELATIVE (its start within its parent), which is what the Navigator's
            // layout math expects (absoluteStartFromRoot = parentAbs + node.Offset). Convert
            // the whole tree in one pass; without this, every level re-adds the absolute
            // offset and nodes drift progressively right (the last word ends up far off).
            RebaseToParentRelative(root, parentAbsolute: 0);

            root.BuildNavigationLinks();
            root.CalculateDistanceToSurface();
            return root;
        }

        /// <summary>
        /// D581 (2026-12-15): a voice that stands in the score and was not generated (a fixed
        /// voice the agent wrote around) gets its own branch on a built tree, as every
        /// sounding voice has one: the next branch number behind the others, the phrases
        /// given, each holding its notes, exactly as a composed voice's branch is made.
        /// Times are the tree's own, counted from its root's start.
        /// </summary>
        internal static DeepStructureNode AddVoiceBranch(
            DeepStructureNode root, string name, string role,
            IReadOnlyList<IReadOnlyList<VoiceEvent>> phrases)
        {
            if (root is null) throw new ArgumentNullException(nameof(root));
            int branch = Math.Max(TwoSidedTreeBranches.ComposedSide,
                root.Children.Select(c => c.BranchIndex).DefaultIfEmpty(0).Max() + 1);
            var side = BuildComposedSide(phrases, root.Length, name, branch);
            side.Role = role;
            RebaseToParentRelative(side, parentAbsolute: 0);
            root.AddChild(side);
            root.BuildNavigationLinks();
            root.CalculateDistanceToSurface();
            return side;
        }

        /// <summary>
        /// Convert a subtree from ABSOLUTE offsets to PARENT-RELATIVE offsets in place.
        /// Each node's absolute start equals <paramref name="parentAbsolute"/> + its current
        /// (still-absolute) offset; we subtract the parent's absolute start so the stored
        /// offset becomes relative, then recurse with this node's absolute start.
        /// </summary>
        private static void RebaseToParentRelative(DeepStructureNode node, ulong parentAbsolute)
        {
            ulong myAbsolute = node.Offset;                 // still absolute at this point
            node.Offset = myAbsolute - parentAbsolute;      // now relative to parent
            foreach (var child in node.Children)
                RebaseToParentRelative(child, myAbsolute);
        }

        // ── CF side: the chant's own generator hierarchy, in emission order ──────

        /// <summary>
        /// C126 step 3: the given melody's side when it has no recipe (a melody read from a
        /// span of the score) — the whole melody one unit, each phrase one node at its real
        /// span; the user's melody has no word level to show.
        /// </summary>
        private static DeepStructureNode BuildGivenMelodySide(
            IReadOnlyList<ChrononSpan> phrases, ulong totalLength, string title)
        {
            var cfSide = new DeepStructureNode
            {
                Name = title,
                Offset = 0,
                Length = totalLength,
                Role = VoiceBranchNames.GivenMelody,
                BranchIndex = TwoSidedTreeBranches.CantusFirmusSide,
            };
            if (phrases.Count == 0) return cfSide;
            ulong unitStart = phrases.Min(p => p.Start);
            ulong unitEnd = phrases.Max(p => p.Start + p.Duration);
            var unit = NewNode("Unit", "ChantUnit", unitStart, unitEnd, TwoSidedTreeBranches.CantusFirmusSide);
            cfSide.AddChild(unit);
            foreach (var p in phrases.OrderBy(p => p.Start))
                unit.AddChild(NewNode("Phrase", "Phrase", p.Start, p.Start + p.Duration,
                    TwoSidedTreeBranches.CantusFirmusSide));
            // D571: every sheaf covers its whole span. The phrases are seated on their notes,
            // so the rests between them, and the stretch before the first, were left bare;
            // they go to the leading edge of the phrase that follows, as on the other sides.
            MakeContiguous(cfSide, 0, totalLength);
            return cfSide;
        }

        /// <summary>
        /// Build the given-melody lateral tree from the asset's recipe hierarchy, seated
        /// on real chronon spans read from the notes' word provenance. Walks the surface
        /// notes in absolute time and groups them by their owning (Unit, Phrase, Word);
        /// a new run starts whenever the resolved identity at that level changes, so a
        /// reprised phrase becomes a repeated subtree at its real time.
        /// </summary>
        private static DeepStructureNode BuildCantusFirmusSide(
            MelodyAsset cfAsset, ulong totalLength, string title)
        {
            var wordToChain = BuildWordToChainMap(cfAsset.Recipe!.Suite);

            var notes = cfAsset.Bars
                .OfType<ChannelBar_Voice>()
                .SelectMany(b => b.Notes)
                .Where(n => (n.MetricChronons ?? 0UL) > 0UL)
                .OrderBy(n => n.AbsoluteStartTime)
                .ToList();

            var cfSide = new DeepStructureNode
            {
                Name = title,
                Offset = 0,
                Length = totalLength,
                Role = VoiceBranchNames.GivenMelody,
                BranchIndex = TwoSidedTreeBranches.CantusFirmusSide,
            };
            if (notes.Count == 0) return cfSide;

            // Emission-order grouping: Unit runs contain Phrase runs contain Word runs.
            // A run at any level closes when that level's resolved node id changes.
            DeepStructureNode? unit = null, phrase = null, word = null;
            Guid unitId = Guid.Empty, phraseId = Guid.Empty, wordId = Guid.Empty;

            foreach (var note in notes)
            {
                var chain = ResolveChain(note, wordToChain);
                ulong start = note.AbsoluteStartTime;
                ulong end = start + (note.MetricChronons ?? 0UL);

                if (unit is null || chain.UnitId != unitId)
                {
                    unit = NewNode("Unit", "ChantUnit", start, end,
                                   TwoSidedTreeBranches.CantusFirmusSide);
                    cfSide.AddChild(unit);
                    unitId = chain.UnitId;
                    phrase = null; word = null;
                }
                else Extend(unit, end);

                if (phrase is null || chain.PhraseId != phraseId)
                {
                    phrase = NewNode("Phrase", "Phrase", start, end,
                                     TwoSidedTreeBranches.CantusFirmusSide);
                    unit.AddChild(phrase);
                    phraseId = chain.PhraseId;
                    word = null;
                }
                else Extend(phrase, end);

                if (word is null || chain.WordId != wordId)
                {
                    // The word's label IS its function name from the recipe (Opening, Tenor,
                    // Body, Mediatio, Termination, …) — never an ordinal. NumberByLevel skips
                    // surface nodes, so this name survives.
                    string wordName = chain.WordSegment?.GetDisplayName() ?? "Word";
                    word = NewNode(wordName, "Component", start, end,
                                   TwoSidedTreeBranches.CantusFirmusSide);
                    word.IsSurface = true;
                    phrase.AddChild(word);
                    wordId = chain.WordId;
                }
                else Extend(word, end);
            }

            MakeContiguous(cfSide, 0, totalLength);
            NumberByLevel(cfSide);
            return cfSide;
        }

        /// <summary>
        /// Give each child a readable ordinal name within its parent: "Unit 1", "Phrase 2",
        /// "Word 3", … Names are per-parent so they read like the chant's own numbering.
        /// A reprised unit/phrase simply gets the next ordinal at its emission position
        /// (its recurrence is visible as a repeated subtree, not encoded in the number).
        /// </summary>
        private static void NumberByLevel(DeepStructureNode node)
        {
            var byKind = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var child in node.Children)
            {
                // Surface nodes (words, free-voice notes) already carry their own real name
                // (function name / pitch name) — never overwrite it with an ordinal.
                if (!child.IsSurface)
                {
                    string kind = child.Name; // bare kind at creation ("Unit"/"Phrase")
                    int n = byKind.TryGetValue(kind, out var c) ? c + 1 : 1;
                    byKind[kind] = n;
                    child.Name = $"{kind} {n}";
                }
                NumberByLevel(child);
            }
        }

        // ── Composed side: the free voice as its OWN lateral tree ────────────────

        /// <summary>
        /// Build the composed voice's lateral tree with its OWN division: one Phrase node
        /// per group in <paramref name="freeVoicePhrases"/> — the free voice's own phrase
        /// partition as decided by <see cref="FreeVoicePhrasePlanner"/> (generation
        /// provenance; the model forbids inferring structure from the realized surface),
        /// each phrase carrying its note leaves. The composed side is NOT collapsed back
        /// into the CF's division: today the phrase spans coincide with the CF's because the
        /// planner's only policy is MIRROR, but the boundaries are OWNED here and free to
        /// diverge later (e.g. dovetailed joins that cross the CF's cadence). Generalizes
        /// later to N voices, each its own lateral tree.
        /// </summary>
        private static DeepStructureNode BuildComposedSide(
            IReadOnlyList<IReadOnlyList<VoiceEvent>> freeVoicePhrases, ulong totalLength,
            string voiceName, int branchIndex)
        {
            var composedSide = new DeepStructureNode
            {
                Name = voiceName,
                Offset = 0,
                Length = totalLength,
                // D581 (2026-12-15): the branch keeps what it is in the structure as its role
                // ("Free voice 1 (above)", "Cantus voice"); its name becomes its staff's name
                // once the voice is written onto a staff (VoiceBranchNames).
                Role = voiceName,
                BranchIndex = branchIndex,
            };

            foreach (var phraseEvents in freeVoicePhrases)
            {
                DeepStructureNode? phrase = null;
                foreach (var ev in phraseEvents.OrderBy(e => e.StartChronons))
                {
                    ulong start = (ulong)Math.Max(0L, ev.StartChronons);
                    ulong end = start + (ulong)Math.Max(1L, ev.LengthChronons);

                    if (phrase is null)
                    {
                        // Seated on its NOTES' span, like the CF side's runs; widened to
                        // tile by MakeContiguous below.
                        phrase = NewNode("Phrase", "Phrase", start, end, branchIndex);
                        composedSide.AddChild(phrase);
                    }
                    else Extend(phrase, end);

                    var note = NewNode($"{PitchName(ev.Pitch)}", "Component", start, end,
                                       branchIndex);
                    note.IsSurface = true;
                    // D493: the leaf keeps the note it was made from, so the Navigator
                    // draws it as a sphere and a click on it finds the note in the score
                    // (ComposedNoteLookup.NoteOf). A runtime link, never saved.
                    note.SourceNode = ev;
                    phrase.AddChild(note);
                }
            }

            // Same contiguity treatment as the CF side: absorb the inter-note and
            // inter-phrase breaths into leading edges so the composed side tiles its own
            // span (still ABSOLUTE here; rebased to parent-relative with the whole tree
            // in Build). Then give the phrases their per-parent ordinals ("Phrase 1",
            // "Phrase 2", …) — note leaves are surface nodes and keep their pitch names.
            MakeContiguous(composedSide, 0, totalLength);
            NumberByLevel(composedSide);
            return composedSide;
        }

        // ── Snapshot hierarchy resolution ────────────────────────────────────────

        /// <summary>
        /// The Unit/Phrase/Word identity a note resolves to. Unit/Phrase names are ordinal
        /// (assigned after build); the WORD carries its function name from the recipe
        /// (<see cref="Views.Controls.StructuralTimeline.MelodicSegmentKind"/> — Opening,
        /// Tenor, Body, Mediatio, Termination, …), which is what the tree must display.
        /// </summary>
        private readonly record struct NodeChain(
            Guid UnitId, Guid PhraseId, Guid WordId,
            Views.Controls.StructuralTimeline.MelodicSegmentKind? WordSegment);

        /// <summary>
        /// Map every recipe Word node id to its enclosing (Unit, Phrase) chain, walking
        /// the snapshot tree. A Word with no Phrase/Unit ancestor stands in for itself at
        /// that level so it still forms a well-defined run.
        /// </summary>
        private static Dictionary<Guid, NodeChain> BuildWordToChainMap(ChantTimelineNodeSnapshot root)
        {
            var map = new Dictionary<Guid, NodeChain>();
            Walk(root, unit: null, phrase: null);
            return map;

            void Walk(ChantTimelineNodeSnapshot node,
                      ChantTimelineNodeSnapshot? unit, ChantTimelineNodeSnapshot? phrase)
            {
                var nextUnit = unit;
                var nextPhrase = phrase;

                if (string.Equals(node.Kind, "Unit", StringComparison.OrdinalIgnoreCase))
                    nextUnit = node;
                else if (string.Equals(node.Kind, "Phrase", StringComparison.OrdinalIgnoreCase))
                    nextPhrase = node;
                else if (string.Equals(node.Kind, "Word", StringComparison.OrdinalIgnoreCase)
                         && node.NodeId is Guid wid)
                {
                    var u = nextUnit; var p = nextPhrase;
                    // Unit/Phrase names are ordinal (NumberByLevel); the word carries its
                    // function name from the recipe snapshot's MelodicSegment.
                    map[wid] = new NodeChain(
                        UnitId: u?.NodeId ?? wid,
                        PhraseId: p?.NodeId ?? wid,
                        WordId: wid,
                        WordSegment: node.MelodicSegment);
                }

                foreach (var child in node.Children)
                    Walk(child, nextUnit, nextPhrase);
            }
        }

        private static readonly string[] PitchClasses =
            { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

        /// <summary>Human note name for a MIDI pitch, e.g. 62 → "D4".</summary>
        /// <summary>A note leaf's name: pitch class with sharps, then octave, middle C = C4.
        /// Internal so a leaf read back from a file can be matched to its note (D515 first
        /// amendment, <see cref="ComposedNoteLookup.NoteOfTreeLeaf"/>).</summary>
        internal static string PitchName(int midi)
        {
            if (midi < 0) return "?";
            int octave = midi / 12 - 1;
            return $"{PitchClasses[midi % 12]}{octave}";
        }

        /// <summary>
        /// Resolve a surface note to its (Unit, Phrase, Word) chain via word provenance.
        /// Throws when a note has no resolvable word — the CF cannot be partitioned
        /// (same contract as PhraseSpanExtractor: provenance must be complete).
        /// </summary>
        private static NodeChain ResolveChain(ZyNote note, IReadOnlyDictionary<Guid, NodeChain> wordToChain)
        {
            var wordId = note.ProgenitorLink?.SourceWordId;
            if (!string.IsNullOrWhiteSpace(wordId)
                && Guid.TryParse(wordId, out var wid)
                && wordToChain.TryGetValue(wid, out var chain))
                return chain;

            throw new InvalidOperationException(
                $"Surface note at chronon {note.AbsoluteStartTime} has no resolvable word " +
                $"provenance (SourceWordId='{note.ProgenitorLink?.SourceWordId}'). The CF's " +
                "generator hierarchy cannot be seated on the notes.");
        }

        // ── Node helpers ─────────────────────────────────────────────────────────

        private static DeepStructureNode NewNode(
            string name, string role, ulong start, ulong end, int branch)
            => new()
            {
                Name = name,
                Offset = start,
                Length = end > start ? end - start : 1UL,
                Role = role,
                BranchIndex = branch,
            };

        /// <summary>Grow a run node so it reaches <paramref name="end"/>.</summary>
        private static void Extend(DeepStructureNode node, ulong end)
        {
            if (end > node.Offset + node.Length)
                node.Length = end - node.Offset;
        }

        /// <summary>
        /// Make a subtree tile its parent span exactly. Emission-order runs are seated on
        /// NOTE spans, so between two sibling runs sits an inter-phrase rest gap (a breath),
        /// and the first run may not start at the parent's offset. We resolve this the same
        /// way FormTreeBuilder did: absorb each gap into the LEADING edge of the run that
        /// follows it — every child starts where the previous child ended (the first child
        /// at the parent's offset), and the last child stretches to the parent's end. Then
        /// recurse so each level tiles its own span. The result satisfies
        /// <see cref="DeepStructureNode.ValidateChildren"/> at every node without moving any
        /// note: only the structural spans are widened to cover the breaths.
        /// </summary>
        private static void MakeContiguous(DeepStructureNode node, ulong parentOffset, ulong parentEnd)
        {
            node.Offset = parentOffset;
            node.Length = parentEnd > parentOffset ? parentEnd - parentOffset : 1UL;

            var kids = node.Children;
            if (kids.Count == 0) return;

            ulong cursor = parentOffset;
            for (int i = 0; i < kids.Count; i++)
            {
                bool isLast = i == kids.Count - 1;
                // Each child ends where its own content reached; the last absorbs the tail.
                ulong childContentEnd = kids[i].Offset + kids[i].Length;
                ulong childEnd = isLast ? parentEnd : Math.Max(childContentEnd, cursor + 1);
                if (childEnd > parentEnd) childEnd = parentEnd;
                MakeContiguous(kids[i], cursor, childEnd);
                cursor = childEnd;
            }
        }
    }
}
