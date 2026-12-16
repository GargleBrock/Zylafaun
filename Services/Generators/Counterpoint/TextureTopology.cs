using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // Axis 2 — Texture topology: the dependency graph between voices.
    //
    // Nodes are voices, edges are constraints. One object, two configs:
    //   Case 1 (asymmetric): ≥1 Given (pinned) node + directional edges.
    //   Case 2 (symmetric):  all Free nodes + undirected edges.
    //
    // Stage 0 declares the SHELLS ONLY (plain records + enums). No solving, no
    // graph validation — that arrives with the engine in Stage 1+.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Whether a voice is pinned/read-only (the given line) or solved for.</summary>
    public enum VoiceKind
    {
        /// <summary>Pinned, read-only — the cantus firmus / given voice.</summary>
        Given,

        /// <summary>Solved against the given (and possibly other) voices.</summary>
        Free
    }

    /// <summary>
    /// Axis 3 — elaboration / species (rhythmic density against the reference).
    /// Note-against-note → florid. Stage 0 declares the ladder; only
    /// <see cref="OneToOne"/> is exercised by the first real case (Stage 1).
    /// </summary>
    public enum SpeciesLevel
    {
        OneToOne,        // 1:1 note-against-note (first cut)
        TwoToOne,        // 2:1
        ThreeToOne,      // 3:1
        FourToOne,       // 4:1
        Syncopated,      // suspensions
        Florid           // mixed
    }

    /// <summary>
    /// One voice-tree in the texture graph — the config record for a single
    /// lateral tree (IDIOM_FORM_SURFACE_MODEL §3.5.1). Carries its role, melodic
    /// salience (subordinate ↔ co-equal), register, and species level. The role
    /// layer (given|free + salience) is a per-voice weight, not a separate axis.
    /// (This is the node describing a voice; the evolving strand itself is the
    /// lateral tree — the name keeps "node" so it does not over-claim to be the
    /// whole tree.)
    /// </summary>
    public record LateralTreeNode(
        int ChannelIndex,
        VoiceKind Kind,
        double MelodicSalience,   // subordinate ↔ co-equal
        Ambitus Range,
        SpeciesLevel Species);

    /// <summary>
    /// An inter-tree obligation between two voice-trees: the static, idiom-level
    /// rule of how one voice constrains another (IDIOM_FORM_SURFACE_MODEL §3.5.2
    /// layer 1 — §1.2 inter-slot obligations promoted to inter-tree). Directional
    /// obligations express Case-1 asymmetry (free solved against given); undirected
    /// ones express Case-2 symmetry (mutual constraint).
    /// </summary>
    public record InterTreeObligation(int FromVoice, int ToVoice, bool Directional);

    /// <summary>
    /// The voice-constraint graph: the set of lateral trees plus the inter-tree
    /// obligations between them. Case 1 = ≥1 Given node + directional obligations;
    /// Case 2 = all Free + symmetric obligations. Same object, different config.
    /// </summary>
    public record TextureTopology(
        IReadOnlyList<LateralTreeNode> Voices,
        IReadOnlyList<InterTreeObligation> Edges);
}
