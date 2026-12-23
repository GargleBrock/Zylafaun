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
    // The counterpoint tree (Design, etc/TWO_SIDED_COUNTERPOINT_TREE.md; reshaped by
    // D597, 2026-12-20, on his word that the Cantus's influence is "from the root up", and
    // by its first amendment, 2026-12-23, on his word that a link from a section to the
    // phrases made from it "means the hierarchy is violated").
    //
    //     the phrase each voice made     a voice that stood in the score and
    //     from the section               was not generated (AddFixedVoice):
    //     (BranchIndex +1, +2, …),       a lateral branch of the ROOT
    //     with its note leaves                    |
    //           \   |   /                         |
    //        a section of the Cantus              |
    //               |                             |
    //            the Cantus  (the TRUNK, BranchIndex 0: the source
    //               |         the voices were generated from; it holds a record
    //               |         of each voice: name, role, range, place)
    //               +-----------------------------+
    //               |
    //              root
    //
    // The Cantus stands on the trunk whether or not it sounds. Where it sounds, its staff
    // has a voice's phrases among the others as well, which the caller hands in with them.
    // The trunk's own line holds the sections the piece was cut into, or, where the piece
    // was not cut, the Cantus's own generator hierarchy (Unit → Phrase → Word) in EMISSION
    // ORDER (a reprise is a repeated subtree at its real time). CantusTrunk reads the shape.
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
    /// The branch numbers of a counterpoint tree, which the Navigator's depth formula
    /// (<c>z = -BranchIndex * spacing</c>) places front to back: the root and the Cantus on
    /// the root's plane (0), each voice behind it (+1, +2, …, further behind).
    /// </summary>
    public static class TwoSidedTreeBranches
    {
        /// <summary>The Cantus, the source the voices were generated from: the root's own plane.</summary>
        public const int Trunk = 0;

        /// <summary>The first voice's number; the others follow behind it.</summary>
        public const int ComposedSide = 1;
    }

    /// <summary>
    /// Builds the counterpoint tree: the root, the Cantus standing on it as the trunk, its
    /// sections on it, and on each section the phrase every voice made from it.
    /// </summary>
    public static class TwoSidedTreeBuilder
    {
        /// <summary>
        /// Build the tree. <paramref name="cfAsset"/> is the Cantus; it must carry a recipe
        /// (its generator hierarchy) and metric notes with word provenance, unless
        /// <paramref name="cfPhrases"/> or <paramref name="cantusSections"/> is given.
        /// <paramref name="voices"/> are the voices that sound, already realized, as
        /// absolute-chronon events, one group per phrase (generation provenance, not analysis
        /// of the surface), taking the branch numbers +1, +2, … in the given order.
        /// <paramref name="totalLength"/> is the whole piece's span.
        /// </summary>
        /// <param name="cfPhrases">C126 step 3 (2026-11-09): a melody read from the score
        /// carries no recipe; its phrases (by its rests) come with it and make its own line:
        /// one unit, one node per phrase, no word level.</param>
        /// <param name="cantusSections">D597: the sections the piece was cut into, where the
        /// plan cut the Cantus; they stand on the Cantus in place of its own phrases.</param>
        public static DeepStructureNode Build(
            MelodyAsset cfAsset,
            IReadOnlyList<(string Name, IReadOnlyList<IReadOnlyList<VoiceEvent>> Phrases)> voices,
            ulong totalLength,
            IReadOnlyList<ChrononSpan>? cfPhrases = null,
            IReadOnlyList<(ulong Start, ulong End)>? cantusSections = null)
        {
            if (cfAsset is null) throw new ArgumentNullException(nameof(cfAsset));
            if (voices is null) throw new ArgumentNullException(nameof(voices));
            bool cut = cantusSections is { Count: > 0 };
            if (cfAsset.Recipe is null && cfPhrases is null && !cut)
                throw new InvalidOperationException(
                    "Cannot build the Cantus's line: the cantus-firmus asset carries no recipe " +
                    "(its generator hierarchy). A given melody must bring its own tree.");

            string title = string.IsNullOrWhiteSpace(cfAsset.ResourceNameId)
                ? "Cantus" : $"Cantus: {cfAsset.ResourceNameId}";

            var root = new DeepStructureNode
            {
                Name = "Counterpoint root",
                Offset = 0,
                Length = totalLength,
                Role = "Foundation",
                BranchIndex = 0,
            };

            var cantus = cut ? BuildCutCantus(cantusSections!, totalLength, title)
                : cfAsset.Recipe is not null ? BuildCantusFirmusSide(cfAsset, totalLength, title)
                : BuildGivenMelodySide(cfPhrases!, totalLength, title);
            root.AddChild(cantus);

            // The builders above set ABSOLUTE chronon spans (needed for emission-order
            // grouping and contiguity). DeepStructureNode.Offset is contracted to be
            // PARENT-RELATIVE (its start within its parent), which is what the Navigator's
            // layout math expects (absoluteStartFromRoot = parentAbs + node.Offset). Convert
            // the whole tree in one pass; without this, every level re-adds the absolute
            // offset and nodes drift progressively right (the last word ends up far off).
            RebaseToParentRelative(root, parentAbsolute: 0);

            cantus.Voices = new List<VoiceRecord>();
            for (int v = 0; v < voices.Count; v++)
                StandOnTheSections(root, cantus, voices[v].Name, voices[v].Name,
                    TwoSidedTreeBranches.ComposedSide + v, voices[v].Phrases);
            Finish(root);
            return root;
        }

        /// <summary>
        /// D597 first amendment (2026-12-23): puts one voice's phrases on the sections of the
        /// Cantus they were made from, each on the section its first note starts in, and the
        /// voice's record on the Cantus. The phrases come from the composer (generation
        /// provenance; the model forbids inferring structure from the realized surface).
        /// <para>The voice's phrases meet end to end (D571): a phrase begins where its section
        /// does and ends where its section does, the rests within it taken in. Where its last
        /// note is held past the section, the phrase ends with that note, and the voice's next
        /// phrase begins there.</para>
        /// </summary>
        private static void StandOnTheSections(
            DeepStructureNode root, DeepStructureNode cantus, string name, string role, int branch,
            IReadOnlyList<IReadOnlyList<VoiceEvent>> phrases)
        {
            (cantus.Voices ??= new List<VoiceRecord>()).Add(new VoiceRecord { BranchIndex = branch, Name = name, Role = role });
            ulong pieceStart = root.Offset, pieceEnd = root.Offset + root.Length;
            var sections = CantusTrunk.SectionsOf(root);
            if (sections.Count == 0) sections = new[] { (cantus, pieceStart + cantus.Offset) };

            var groups = phrases.Where(p => p.Count > 0)
                .Select(p => p.OrderBy(e => e.StartChronons).ToList())
                .Select(notes => (Notes: notes, Start: (ulong)Math.Max(0L, notes[0].StartChronons)))
                .OrderBy(p => p.Start)
                .Select(p => (p.Notes, p.Start, Section: SectionHolding(p.Start)))
                .ToList();
            int SectionHolding(ulong at)
            {
                int found = 0;
                for (int s = 1; s < sections.Count; s++)
                    if (sections[s].Start <= at) found = s;
                return found;
            }

            ulong reached = pieceStart;
            for (int i = 0; i < groups.Count; i++)
            {
                var (notes, firstNote, s) = groups[i];
                var (section, sectionStart) = sections[s];
                ulong notesEnd = notes.Max(e => (ulong)Math.Max(0L, e.StartChronons) + (ulong)Math.Max(1L, e.LengthChronons));
                bool lastInItsSection = i == groups.Count - 1 || groups[i + 1].Section != s;
                ulong start = Math.Min(Math.Max(reached, sectionStart), Math.Max(firstNote, sectionStart));
                ulong end = lastInItsSection ? Math.Max(notesEnd, sectionStart + section.Length) : notesEnd;
                end = Math.Max(Math.Min(end, pieceEnd), start + 1);

                var phrase = NewNode("Phrase", CantusTrunk.PhraseRole, start, end, branch);
                foreach (var ev in notes) phrase.AddChild(NoteLeaf(ev, branch));
                MakeContiguous(phrase, start, end);
                RebaseToParentRelative(phrase, parentAbsolute: sectionStart);
                section.AddChild(phrase);
                reached = end;
            }
            var voice = CantusTrunk.VoicesOf(root).First(v => v.IsMadeFromTheCantus && v.BranchIndex == branch);
            voice.Name = name;   // names the phrases with it
        }

        /// <summary>The links, levels and distances of the whole tree. The levels are counted
        /// again from the root: a branch is built before it is hung on its parent, so its own
        /// nodes' levels were counted from the branch.</summary>
        private static void Finish(DeepStructureNode root)
        {
            void SetLevels(DeepStructureNode node, int level)
            {
                node.DepthFromRoot = level;
                foreach (var child in node.Children) SetLevels(child, level + 1);
            }
            SetLevels(root, 0);
            root.BuildNavigationLinks();
            root.CalculateDistanceToSurface();
        }

        /// <summary>The number of the next voice put on a built tree: behind all the others.</summary>
        private static int NextBranch(DeepStructureNode root) => Math.Max(TwoSidedTreeBranches.ComposedSide,
            CantusTrunk.VoicesOf(root).Select(c => c.BranchIndex).DefaultIfEmpty(0).Max() + 1);

        /// <summary>
        /// D581 (2026-12-15): a voice that stands in the score and was not generated gets its
        /// own branch on a built tree, as every sounding voice is in it: the next branch number
        /// behind the others, the phrases given, each holding its notes. Times are the tree's
        /// own, counted from its root's start. D597: it grows from the ROOT, since it was not
        /// generated from the Cantus.
        /// </summary>
        internal static DeepStructureNode AddFixedVoice(
            DeepStructureNode root, string name, string role, IReadOnlyList<IReadOnlyList<VoiceEvent>> phrases)
        {
            if (root is null) throw new ArgumentNullException(nameof(root));
            var side = BuildVoiceWithItsOwnNode(phrases, root.Length, name, NextBranch(root));
            side.Role = role;
            RebaseToParentRelative(side, parentAbsolute: 0);
            root.AddChild(side);
            Finish(root);
            return side;
        }

        /// <summary>
        /// The Cantus where it stands in the score, sounding, and has no phrases in a built tree
        /// yet: a voice behind the others, its notes on the sections they were cut into (D597
        /// first amendment). In a tree without a Cantus it stands on the root.
        /// </summary>
        internal static void AddTheSoundingCantus(
            DeepStructureNode root, string name, string role, IReadOnlyList<VoiceEvent> events)
        {
            if (root is null) throw new ArgumentNullException(nameof(root));
            if (CantusTrunk.Of(root) is not { Voices: not null } cantus)
            {
                AddFixedVoice(root, name, role, new[] { events });
                return;
            }
            var sections = CantusTrunk.SectionsOf(root);
            var phrases = events.OrderBy(e => e.StartChronons)
                .GroupBy(e => sections.Count(s => s.Start <= (ulong)Math.Max(0L, e.StartChronons)))
                .Select(g => (IReadOnlyList<VoiceEvent>)g.ToList()).ToList();
            StandOnTheSections(root, cantus, name, role, NextBranch(root), phrases);
            Finish(root);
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

        // ── The Cantus's own line ────────────────────────────────────────────────

        private static DeepStructureNode NewCantus(ulong totalLength, string title) => new()
        {
            Name = title,
            Offset = 0,
            Length = totalLength,
            Role = CantusTrunk.Role,
            BranchIndex = TwoSidedTreeBranches.Trunk,
        };

        /// <summary>
        /// D597: the Cantus of a piece whose plan cut it: one node per section, in the plan's
        /// order, so that the n-th node is the plan's section n, which the phrase records of
        /// the voices name (<see cref="VoicePhraseRecord.Section"/>).
        /// </summary>
        private static DeepStructureNode BuildCutCantus(
            IReadOnlyList<(ulong Start, ulong End)> sections, ulong totalLength, string title)
        {
            var cantus = NewCantus(totalLength, title);
            foreach (var (start, end) in sections)
                cantus.AddChild(NewNode("Section", CantusTrunk.SectionRole, start, end, TwoSidedTreeBranches.Trunk));
            MakeContiguous(cantus, 0, totalLength);
            NumberByLevel(cantus);
            return cantus;
        }

        /// <summary>
        /// C126 step 3: the given melody's line when it has no recipe (a melody read from a
        /// span of the score) — the whole melody one unit, each phrase one node at its real
        /// span; the user's melody has no word level to show.
        /// </summary>
        private static DeepStructureNode BuildGivenMelodySide(
            IReadOnlyList<ChrononSpan> phrases, ulong totalLength, string title)
        {
            var cfSide = NewCantus(totalLength, title);
            if (phrases.Count == 0) return cfSide;
            ulong unitStart = phrases.Min(p => p.Start);
            ulong unitEnd = phrases.Max(p => p.Start + p.Duration);
            var unit = NewNode("Unit", "ChantUnit", unitStart, unitEnd, TwoSidedTreeBranches.Trunk);
            cfSide.AddChild(unit);
            foreach (var p in phrases.OrderBy(p => p.Start))
                unit.AddChild(NewNode("Phrase", "Phrase", p.Start, p.Start + p.Duration,
                    TwoSidedTreeBranches.Trunk));
            // D571: every sheaf covers its whole span. The phrases are seated on their notes,
            // so the rests between them, and the stretch before the first, were left bare;
            // they go to the leading edge of the phrase that follows, as on the other sides.
            MakeContiguous(cfSide, 0, totalLength);
            NumberByLevel(cfSide);
            return cfSide;
        }

        /// <summary>
        /// Build the Cantus's own line from the asset's recipe hierarchy, seated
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

            var cfSide = NewCantus(totalLength, title);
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
                                   TwoSidedTreeBranches.Trunk);
                    cfSide.AddChild(unit);
                    unitId = chain.UnitId;
                    phrase = null; word = null;
                }
                else Extend(unit, end);

                if (phrase is null || chain.PhraseId != phraseId)
                {
                    phrase = NewNode("Phrase", "Phrase", start, end,
                                     TwoSidedTreeBranches.Trunk);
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
                                   TwoSidedTreeBranches.Trunk);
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

        // ── A voice's notes and phrases ──────────────────────────────────────────

        /// <summary>One note of a voice, a leaf of the tree at its ABSOLUTE time.</summary>
        private static DeepStructureNode NoteLeaf(VoiceEvent ev, int branchIndex)
        {
            ulong start = (ulong)Math.Max(0L, ev.StartChronons);
            var note = NewNode($"{PitchName(ev.Pitch)}", "Component", start,
                start + (ulong)Math.Max(1L, ev.LengthChronons), branchIndex);
            note.IsSurface = true;
            // D493: the leaf keeps the note it was made from, so the Navigator
            // draws it as a sphere and a click on it finds the note in the score
            // (ComposedNoteLookup.NoteOf). A runtime link, never saved.
            note.SourceNode = ev;
            return note;
        }

        /// <summary>
        /// A voice that was not made from the Cantus, on a node of its own that lasts the whole
        /// piece: one Phrase node per group in <paramref name="phrases"/>, each carrying its
        /// note leaves.
        /// </summary>
        private static DeepStructureNode BuildVoiceWithItsOwnNode(
            IReadOnlyList<IReadOnlyList<VoiceEvent>> phrases, ulong totalLength,
            string voiceName, int branchIndex)
        {
            var composedSide = new DeepStructureNode
            {
                Name = voiceName,
                Offset = 0,
                Length = totalLength,
                Role = voiceName,
                BranchIndex = branchIndex,
            };

            foreach (var phraseEvents in phrases)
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

                    phrase.AddChild(NoteLeaf(ev, branchIndex));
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
