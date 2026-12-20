using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Services.Composing
{
    // ─────────────────────────────────────────────────────────────────────────
    // Steps 4 & 5 of the first two-voice cantus-firmus piece (FIRST_COMPOSITION_PLAN.md):
    // partition the CF into the form-tree leaves, and let the tasteless caller fill
    // each leaf independently. This is the idiom→form→surface pipeline made real for
    // one concrete piece: idiom (modal) declared, form (the CF's phrase tree) built
    // by FormTreeBuilder, surface (the free voice) realized leaf by leaf.
    //
    // The caller (IdiotCaller over CounterpointTechnician) never sees the whole
    // piece — it is handed ONE leaf's cantus-firmus arc at a time and builds the
    // accompanying arc for exactly that span. This is the model's cheap 1:1 case
    // (consistent co-division): the two voices share the CF's division, so there is
    // no cross-tree Push/Defer/Fail — the caller just fills leaves.
    //
    // DETERMINISM: each leaf gets its OWN seed = baseSeed unchecked-combined with the
    // leaf index, so the piece is reproducible from (asset, baseSeed) and a leaf's
    // realization does not depend on how many leaves preceded it.
    //
    // Pure: no UI, no blackboard, no playback. Reads a MelodyAsset (adapter territory)
    // and produces VoiceEvents + a sheaf form-tree. Chronons only.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// The realized first piece: the given cantus-firmus voice, the caller's free
    /// voice (both as absolute-chronon <see cref="VoiceEvent"/> lists), the sheaf
    /// form-tree the free voice was seated in, and the per-leaf technique strains.
    /// </summary>
    public sealed record CantusFirmusPiece(
        IReadOnlyList<VoiceEvent> CantusFirmus,
        IReadOnlyList<VoiceEvent> FreeVoice,
        FormTreeBuilder.FormTree Form,
        ModeContext Mode,
        IReadOnlyList<RuleViolation> Violations,
        DeepStructureNode StructureTree);

    /// <summary>
    /// Assembles the two-voice cantus-firmus piece from a generator-backed CF asset:
    /// reads its phrase form, seats it in a sheaf tree, and fills each leaf with the
    /// taste-less caller. The output is pure voice data + form; placing it onto a
    /// playable composition is step 6's job (a separate concern).
    /// </summary>
    public static class CantusFirmusPieceComposer
    {
        /// <summary>
        /// Compose the free voice against <paramref name="cfAsset"/>. The asset must be
        /// metric and carry a recipe (its phrase structure is generator provenance).
        /// <paramref name="baseSeed"/> plus the leaf index seeds each leaf's caller.
        /// The free voice sits ABOVE the CF by default (a simple, safe placement for
        /// piece #1); its ambitus is the idiom's default for a free upper voice.
        /// </summary>
        public static CantusFirmusPiece Compose(
            MelodyAsset cfAsset,
            long baseSeed,
            IIdiomRuleset? idiom = null,
            RuleWeights? weights = null)
        {
            if (cfAsset is null) throw new ArgumentNullException(nameof(cfAsset));

            // Ruling C12: an imported modal chant CF is normalized to semibreves.
            cfAsset = CantusFirmusSemibreveNormalizer.Normalize(cfAsset);

            idiom ??= new ModalRuleset();
            weights ??= RuleWeights.AllMax();
            var technician = new CounterpointTechnician(idiom);
            var caller = new IdiotCaller(technician);

            // Steps 2 & 3: read the phrase form and seat it in a sheaf tree.
            var leaves = PhraseSpanExtractor.Extract(cfAsset);
            var form = FormTreeBuilder.Build(leaves, cfAsset.TotalChronons);

            // The mode the caller judges against — the CF's own self-description.
            var fallbackMode = new ModeContext(
                Finalis: cfAsset.FinalisMidi ?? 0,
                PitchClasses: System.Collections.Immutable.ImmutableArray<int>.Empty,
                AllowFicta: true);
            var mode = CounterpointAssetAdapter.ReadModeContext(cfAsset, fallbackMode);

            // The CF as absolute-chronon events, aligned to the SAME positions the
            // form-tree was built from (note AbsoluteStartTime), so the per-leaf
            // partition is exact by construction. Tied chains merge into single
            // events via the shared adapter merge (ISS-105: a tie means no re-attack
            // — analytically one event; PieceAssembler re-derives the notation-legal
            // tied pair on the way back out).
            var cfEvents = CounterpointAssetAdapter.MergeTiedChains(
                cfAsset.Bars
                    .OfType<ChannelBar_Voice>()
                    .SelectMany(b => b.Notes)
                    .Where(n => (n.MetricChronons ?? 0UL) > 0UL)
                    .Select(n => (
                        Start: checked((long)n.AbsoluteStartTime),
                        Length: checked((long)(n.MetricChronons ?? 0UL)),
                        Pitch: n.MidiNoteNum,
                        Tie: n.Tie & TieFlags.Both,
                        // D124 Stage C: the chain head's role/provenance ride
                        // the merged event (the shared adapter contract).
                        Role: n.Role,
                        Provenance: n.Provenance))
                    .ToList());

            var freeVoice = new List<VoiceEvent>(cfEvents.Count);
            var violations = new List<RuleViolation>();

            // Step 4 & 5: fill each leaf with its own CF slice and its own seed. The loop
            // only GENERATES the free voice here; deciding the free voice's phrase
            // partition is a separate step below (FreeVoicePhrasePlanner) so the phrase
            // boundaries are owned by the composed side, not welded to this CF grid.
            for (int i = 0; i < form.Leaves.Count; i++)
            {
                var formLeaf = form.Leaves[i];
                var sheaf = formLeaf.Sheaf;
                ulong leafStart = sheaf.Offset;
                ulong leafEnd = sheaf.Offset + sheaf.Length;

                // CF notes whose onset falls inside this (gap-absorbed) leaf span.
                var slice = cfEvents
                    .Where(ev => (ulong)ev.StartChronons >= leafStart && (ulong)ev.StartChronons < leafEnd)
                    .ToList();
                if (slice.Count == 0)
                    continue; // a leaf with no CF onset (should not happen for a phrase run) — nothing to set

                var topology = FreeAboveTopology(idiom, mode, slice);

                long leafSeed = unchecked(baseSeed * 31 + i);
                var outcome = caller.Generate(
                    new GivenVoice(slice), topology, weights, mode, leafSeed);

                // The caller returns free events at the CF slice's absolute positions
                // (it copies each CF onset's Start/Length), so no rebasing is needed —
                // they already line up with the CF in absolute chronons.
                freeVoice.AddRange(outcome.FreeVoice);
                foreach (var v in outcome.Violations)
                    violations.Add(v);
            }

            // The free voice's OWN phrase division (generation provenance, NOT surface
            // analysis — IDIOM_FORM_SURFACE_MODEL §0). Authority for the phrase boundaries
            // now lives on the composed side: the planner decides them forward and assigns
            // the realized notes by onset. Today it MIRRORS the CF's phrase spans, so the
            // partition still coincides with the given side's — but this is the seam where
            // the free voice's spans will later diverge (the Palestrina seamless join).
            var cfPhraseSpans = form.Leaves
                .Select(l => new FreeVoicePhrasePlanner.PhraseBoundary(
                    l.Sheaf.Offset, l.Sheaf.Offset + l.Sheaf.Length))
                .ToList();
            var freeVoicePhrases = FreeVoicePhrasePlanner.Plan(
                freeVoice, FreeVoicePhrasePlanner.MirrorBoundaries(cfPhraseSpans));

            // The composition's STRUCTURAL tree (Design, etc/TWO_SIDED_COUNTERPOINT_TREE.md;
            // D597): the Cantus with its OWN generator hierarchy is the trunk, and the voices
            // grow from it: the free voice, carrying its own Phrase level (one node per
            // commissioned span) with its notes above it, and the Cantus where it sounds,
            // below the free voice. `form` above remains only the internal phrase partition
            // used to fill leaves.
            var structureTree = TwoSidedTreeBuilder.Build(cfAsset,
                new[]
                {
                    ("Free voice", freeVoicePhrases),
                    (VoiceBranchNames.CantusVoice, FreeVoicePhrasePlanner.Plan(
                        cfEvents, FreeVoicePhrasePlanner.MirrorBoundaries(cfPhraseSpans))),
                },
                cfAsset.TotalChronons);

            return new CantusFirmusPiece(cfEvents, freeVoice, form, mode, violations, structureTree);
        }

        /// <summary>
        /// A Case-1 topology with the CF pinned below and a single free voice above,
        /// its ambitus taken from the idiom's default for a free voice in this mode.
        /// </summary>
        private static TextureTopology FreeAboveTopology(
            IIdiomRuleset idiom, ModeContext mode, IReadOnlyList<VoiceEvent> cfSlice)
        {
            var cfAmbitus = new Ambitus(
                Lowest: cfSlice.Min(e => e.Pitch),
                Highest: cfSlice.Max(e => e.Pitch));
            var freeAmbitus = idiom.AmbitusFor(VoiceKind.Free, mode);

            var voices = new List<LateralTreeNode>
            {
                new(ChannelIndex: 0, Kind: VoiceKind.Given, MelodicSalience: 1.0,
                    Range: cfAmbitus, Species: SpeciesLevel.OneToOne),
                new(ChannelIndex: 1, Kind: VoiceKind.Free, MelodicSalience: 1.0,
                    Range: freeAmbitus, Species: SpeciesLevel.OneToOne),
            };
            var edges = new List<InterTreeObligation> { new(FromVoice: 1, ToVoice: 0, Directional: true) };
            return new TextureTopology(voices, edges);
        }
    }
}
