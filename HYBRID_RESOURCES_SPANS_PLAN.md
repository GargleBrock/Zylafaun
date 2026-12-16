# Hybrid Resources + Surface Spans Plan

Overview
- Hybrid architecture: authoritative resources (motifs, progressions, cadences, roles, tempo abstractions) + lightweight surface spans referencing those resources.
- Bidirectional mappings: resource → affected spans/channels; span → resource references.
- Late binding to authoritative models by default, with optional per-span version pinning.

Authoritative Resources
- Types: Motif, Progression, Cadence, Role, Tempo Abstraction.
- Each resource: ID, optional Version, metadata (author, timestamp), semantic tags.
- Versioning policy: follow-latest by default; allow pinning for reproducibility.
- Updates propagate via invalidation events to dependent caches.

Surface Span Descriptors
- Identity: SpanId, ChannelIndex, Start/End (StartPositionEx, MeasureSpanEx).
- References: one or more ResourceRef (ID + Version or FollowLatest).
- Local params: small modifiers (transpose interval, rhythmic dilation, role priority, density).
- Precedence: explicit priority index and blending policy.
- Storage/query: per-channel interval trees or segment maps for fast range/overlap queries.

Bidirectional Mappings
- Resource → Spans/Channels: registry of spans referencing a resource, grouped by channel.
- Span → Resources: spans hold references (IDs), not payloads.
- Collections: immutable/versioned sets to avoid drift.

Conflict Resolution & Precedence
- Overlap order: Foundation > Structural (progression/cadence/roles) > Local roles/motifs > ad hoc hints.
- Specificity: narrower spans override broader spans; explicit priority index as tie-breaker.
- Blending:
  - Compose compatible params (transpose + augment) when safe.
  - Select dominant policy when conflicts arise.
- Cadence vs. progression: cadence refines progression locally; progression remains base grammar.

Initialization & Defaults
- Composition creation requires measures + meter; create empty measures immediately at the surface.
- Tempo: if unspecified, set default BPM and instantiate a constant tempo function at that value (foundation).
- Channels: if none provided, root creates minimal surface channels to enable editing; initialize metadata (kind, level, relationships).

UI & Visualization
- Surface (NoteChannelLane): render events; overlay indicators/badges for active spans (roles/motifs) via descriptors.
- Deep (FunctionChannelLane, DeepStructure views): show curves when applicable and browse authoritative models (motifs, progressions, cadences). Do not assume curves only.
- Host (ChannelSetHost): group surface channels into note lane; resolve deep content via authoritative resolvers.

Realization Pipeline & Generators
- Resolution order: Foundation (tempo/key/mode) → progression/cadence intent → role application → motif transformations → surface event generation.
- Generators: read spans + resources; avoid copying resource payloads into spans.
- Performance: cache resolved references per span + version; invalidate on resource updates.

Persistence & Audit
- Serialize spans as descriptors (IDs + params); serialize resources separately.
- Include version/pinning semantics; maintain provenance (creator, revision, timestamps).

Testing Strategy
- Unit tests: span overlap resolution, precedence, blending, late binding vs. pinned versions, generator correctness.
- Integration tests: initialization defaults (measures, tempo), UI overlays for spans, resource update propagation.

Rollout Phases
- Phase 1: Authoritative stores, span schema, bidirectional mappings, initialization defaults.
- Phase 2: Generators + conflict resolution, UI overlays, deep model browsing.
- Phase 3: Serialization, versioning policies, analytics/audits, cache/query optimizations.