using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // The MUSICAL NATURE of each texture, engine-side (2026-07-08, after the
    // user's report that C.F.-with-drone realized as first-species counterpoint:
    // "the texture produced must match the texture given").
    //
    // Until now the texture key reached realization only as free-voice COUNTS —
    // and even those fell back to the generic (1 above, 0 below) unless the
    // texture's detail dialog had been opened. This table is the engine-side
    // truth the realization reads: the voice counts a texture naturally implies,
    // and whether one of its voices is a DRONE (a pedal, placed modally, never
    // composed — the pedal exemption, ISS-103).
    //
    // The Views-side OrganumTextureCatalog keeps the SVG frames and display
    // names; a test pins the two tables to each other so they cannot drift.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>One texture's engine-side nature: the free-voice counts it
    /// naturally implies (the drone counts as its below voice) and its drone
    /// character.</summary>
    public sealed record TextureNature(
        string Key,
        int NaturalAbove,
        int NaturalBelow,
        bool HasDrone = false,
        bool IntermittentDrone = false,
        bool VariableVoices = false);

    /// <summary>How a drone voice is to be realized: continuous or intermittent,
    /// how far a continuous one runs (the texture unit's extent parameters;
    /// null extent = the whole span), how many octaves below the modal final's
    /// register it sounds (null = the default one octave; 0 = at the final),
    /// and whether the continuous drone rests during the C.F.'s LONGEST
    /// structural rests (a kind of continuous drone — user, 2026-07-08; not an
    /// intermittency).
    ///
    /// <para>The intermittent drone's own timing (user spec, 2026-07-10) is the
    /// Segment*/Solo*/Reintro* group: it alternates SEGMENTS (drone sounding,
    /// released at a structural break of the segment level, reached by count or
    /// by nearest-to-a-percent) and SOLOS (drone silent, bounded the same way),
    /// and may lead each re-entry with an inserted RE-INTRO (fixed length or a
    /// floating-point percent of the seam's own rest) that lengthens the piece.
    /// The extent parameters are not consulted for an intermittent drone.</para></summary>
    public sealed record DronePlan(
        bool Intermittent,
        string? Extent,
        int? Percent,
        int? Octave = null,
        bool StructuralRests = false,
        ulong HeadStartChronons = 0,
        ulong? InternalRestChronons = null,
        string? SegmentBreakLevel = null,
        int? SegmentBreakCount = null,
        int? SegmentBreakPercent = null,
        string? SoloBreakLevel = null,
        int? SoloBreakCount = null,
        int? SoloBreakPercent = null,
        ulong? ReintroChronons = null,
        double? ReintroPercent = null,
        bool EndWithDrone = false);

    /// <summary>The engine-side texture-nature table, keyed by the stable
    /// catalog keys the agent definitions store.</summary>
    public static class TextureNatures
    {
        private static readonly Dictionary<string, TextureNature> ByKey =
            new(StringComparer.Ordinal)
            {
                ["cf-drone"] = new("cf-drone", 0, 1, HasDrone: true),
                ["cf-intermittent-drone"] = new("cf-intermittent-drone", 0, 1, HasDrone: true, IntermittentDrone: true),
                ["organum-a"] = new("organum-a", 1, 0),
                ["organum-a-drone"] = new("organum-a-drone", 1, 1, HasDrone: true),
                ["organum-b"] = new("organum-b", 1, 0),
                ["organum-b-drone"] = new("organum-b-drone", 1, 1, HasDrone: true),
                ["cf-upper-free"] = new("cf-upper-free", 2, 0, VariableVoices: true),
                ["cf-lower-free"] = new("cf-lower-free", 0, 2, VariableVoices: true),
                ["cf-free-above-below"] = new("cf-free-above-below", 2, 2, VariableVoices: true),
                ["free-voices"] = new("free-voices", 2, 0, VariableVoices: true),
            };

        /// <summary>The nature for a texture key; null when unknown (a library
        /// written by a newer build stays loadable — callers fall back to the
        /// generic defaults).</summary>
        public static TextureNature? ByTextureKey(string? key) =>
            key is not null && ByKey.TryGetValue(key, out var nature) ? nature : null;

        /// <summary>The drone realization plan for a texture unit: null when the
        /// texture has no drone; otherwise the drone's character plus the unit's
        /// user-set extent parameters.</summary>
        public static DronePlan? DronePlanFor(TextureUnitEntry unit)
        {
            var nature = ByTextureKey(unit?.TextureKey);
            if (nature is null || !nature.HasDrone) return null;
            return new DronePlan(
                nature.IntermittentDrone, unit!.DroneExtent, unit.DronePercent, unit.DroneOctave,
                unit.DroneRestsAtStructuralBreaks ?? false,
                unit.DroneHeadStartChronons ?? 0,
                unit.DroneInternalRestChronons,
                unit.DroneSegmentBreakLevel, unit.DroneSegmentBreakCount, unit.DroneSegmentBreakPercent,
                unit.DroneSoloBreakLevel, unit.DroneSoloBreakCount, unit.DroneSoloBreakPercent,
                unit.DroneReintroChronons, unit.DroneReintroPercent,
                unit.DroneEndWithDrone ?? false);
        }
    }
}
