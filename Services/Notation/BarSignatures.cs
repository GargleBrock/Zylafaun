using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Theory;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// One channel's row in the bar-signatures window: what governs that channel over one
    /// measure. <see cref="Key"/> is the key-signature marker in force at the measure's
    /// end (the channel's own, else the master channel's), null when none governs it;
    /// <see cref="KeyFifths"/> its spelling as sharps (positive) or flats (negative);
    /// <see cref="KeyIsNew"/> true when that marker stands at the measure's start or
    /// inside it. <see cref="Time"/> is the measure's own meter; <see cref="TimeIsNew"/>
    /// true when it differs from the measure before, on the first measure, or when a
    /// time-signature marker stands inside the measure.
    /// </summary>
    public sealed record BarSignatureLane(
        int ChannelIndex,
        string ChannelName,
        bool IsPitched,
        ClefType Clef,
        KeySignature? Key,
        int KeyFifths,
        bool KeyIsNew,
        TimeSignature Time,
        bool TimeIsNew,
        // Authentic or plagal where the key in force is a mode drawn as a letter; else null
        // (D399 fourth amendment: the editor's Mode list opens on the mode's own form).
        ModeAmbitus? KeyAmbitus = null);

    /// <summary>
    /// Reads, for one measure, the key and time signature in effect on each channel —
    /// the data behind the piano roll's bar-signatures window (D398, 2026-10-24). The
    /// composition keeps ONE meter per measure, shared by every channel, so every lane
    /// reports the same time signature until per-channel meters exist (each lane asks
    /// <see cref="MeterLookup.Time"/> for its own channel, D549); key signatures
    /// are per channel already (D142), the master channel's standing in for a channel
    /// without one of its own.
    /// </summary>
    public static class BarSignatures
    {
        /// <summary>
        /// The lanes for <paramref name="measure"/>. <paramref name="channelIndices"/>
        /// gives the channels and their order (the roll's own list); null lists every
        /// surface channel in index order. A channel the composition does not know is
        /// skipped.
        /// </summary>
        public static IReadOnlyList<BarSignatureLane> Build(
            Composition composition, Measure measure, IEnumerable<int>? channelIndices = null)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));
            if (measure == null) throw new ArgumentNullException(nameof(measure));

            var measures = composition.Measures;
            int index = IndexOf(measures, measure);
            bool markerInside = HasTimeSignatureMarkerInside(composition, measure);

            var channels = (channelIndices ?? DefaultChannels(composition))
                .Select(composition.GetChannelMetadata)
                .Where(m => m != null)
                .Cast<ChannelMetadata>()
                .ToList();

            ulong lastInstant = measure.EndTime > measure.StartTime ? measure.EndTime - 1 : measure.StartTime;
            var lanes = new List<BarSignatureLane>(channels.Count);
            foreach (var channel in channels)
            {
                bool pitched = IsPitchedKind(channel.ChannelKind);
                ZyKeySignature? key = pitched
                    ? composition.ChannelKeySignatureAt(channel.ChannelIndex, lastInstant)
                        ?? composition.RootKeySignatureAt(lastInstant)
                    : null;
                bool keyIsNew = key != null
                    && key.AbsoluteStartTime >= measure.StartTime
                    && key.AbsoluteStartTime < measure.EndTime;
                var clef = pitched ? ResolveClef(composition, channel, measure) : ClefType.Percussion;

                // D549: each row asks for its own channel's time signature (today every
                // channel has the bar's one meter, D400).
                var time = MeterLookup.Time(measure, channel.ChannelIndex);
                bool timeIsNew = index <= 0
                    || !MeterLookup.Time(measures[index - 1], channel.ChannelIndex).Equals(time)
                    || markerInside;

                lanes.Add(new BarSignatureLane(
                    channel.ChannelIndex,
                    channel.Name ?? string.Empty,
                    pitched,
                    clef,
                    key?.Key,
                    key?.Key is KeySignature implied ? KeySignatureSpelling.Fifths(implied) : 0,
                    keyIsNew,
                    time,
                    timeIsNew,
                    (key?.Signature as LetteredModeSignature)?.Ambitus));
            }
            return lanes;
        }

        /// <summary>The time signature all channels share in the measure, 4/4 when it has
        /// none (<see cref="MeterLookup.SharedTime"/>, D549).</summary>
        public static TimeSignature TimeOf(Measure measure)
            => MeterLookup.SharedTime(measure);

        /// <summary>
        /// The clef that governs <paramref name="channel"/> at <paramref name="measure"/>:
        /// its latest clef marker at or before the measure's end; else the clef the program
        /// chooses for the measure by common practice, the clef named in its metadata being
        /// the part's own (D552 and its first amendment, <see cref="StaffClefs"/>), as the
        /// Notation draws it; else the named clef.
        /// </summary>
        public static ClefType ResolveClef(Composition composition, ChannelMetadata channel, Measure measure)
        {
            ZyClef? latest = null;
            foreach (var m in composition.Measures)
            {
                if (m.StartTime >= measure.EndTime && !ReferenceEquals(m, measure)) break;
                var bar = m.GetChannelBar(channel.ChannelIndex);
                if (bar == null) continue;
                foreach (var ev in bar.Events)
                {
                    if (ev is not ZyClef clef) continue;
                    if (clef.AbsoluteStartTime >= measure.EndTime) continue;
                    if (latest == null || clef.AbsoluteStartTime >= latest.AbsoluteStartTime) latest = clef;
                }
            }
            if (latest != null) return latest.Clef;

            // D552 and its first amendment: the clef the program chooses for that bar from the
            // instrument's common practice, with the metadata's clef as the part's own, the
            // one the Notation draws there; else the metadata's clef for the whole piece
            // (before, the metadata's clef always, else the average of the channel's notes
            // chose treble or bass for the whole piece).
            return new StaffClefs(composition.Measures, channel.ChannelIndex, channel).Chosen(measure.StartTime)
                ?? MetadataClefOf(channel)
                ?? ClefType.TrebleG;
        }

        /// <summary>The clef a channel's metadata names, if any (the Notation tab reads it too).</summary>
        public static ClefType? MetadataClefOf(ChannelMetadata channel)
        {
            var parameters = channel.Parameters;
            if (parameters == null) return null;
            if (parameters.TryGetValue("ClefType", out var v) && v is ClefType ct) return ct;
            if (parameters.TryGetValue("Clef", out var s) && s is string name)
            {
                return name switch
                {
                    "Treble" => ClefType.TrebleG,
                    "Bass" => ClefType.BassF,
                    "Alto" => ClefType.AltoC,
                    "Tenor" => ClefType.TenorC,
                    _ => null
                };
            }
            return null;
        }

        private static IEnumerable<int> DefaultChannels(Composition composition)
            => composition.ChannelMetadata.Values
                .Where(m => IsSurfaceKind(m.ChannelKind))
                .OrderBy(m => m.ChannelIndex)
                .Select(m => m.ChannelIndex);

        private static bool IsSurfaceKind(ChannelKind kind) => kind is ChannelKind.MetricPitchSurface
            or ChannelKind.AmetricPitchSurface
            or ChannelKind.MetricIndefPitchSurface
            or ChannelKind.AmetricIndefPitchSurface;

        private static bool IsPitchedKind(ChannelKind kind) => kind is ChannelKind.MetricPitchSurface
            or ChannelKind.AmetricPitchSurface;

        private static int IndexOf(IReadOnlyList<Measure> measures, Measure measure)
        {
            for (int i = 0; i < measures.Count; i++)
                if (ReferenceEquals(measures[i], measure)) return i;
            for (int i = 0; i < measures.Count; i++)
                if (measures[i].MeasureNumber == measure.MeasureNumber) return i;
            return -1;
        }

        private static bool HasTimeSignatureMarkerInside(Composition composition, Measure measure)
        {
            var root = composition.GetFoundationChannel();
            if (root == null) return false;
            var bar = measure.GetChannelBar(root.ChannelIndex);
            if (bar == null) return false;
            foreach (var ev in bar.Events)
            {
                if (ev is ZyTimeSignature ts
                    && ts.AbsoluteStartTime >= measure.StartTime
                    && ts.AbsoluteStartTime < measure.EndTime)
                    return true;
            }
            return false;
        }
    }
}
