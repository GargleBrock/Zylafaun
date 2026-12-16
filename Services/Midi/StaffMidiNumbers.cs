using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Theory;

namespace Zylafaun.Services.Midi
{
    /// <summary>
    /// The MIDI number of each staff (ruling D281, fourth to seventh amendments):
    /// one number, 1 to 48, in one sequence across three output ports, the port
    /// following from the number (<see cref="MidiChannelRouting"/>). A staff's
    /// number is kept on its channel resource (<see cref="ChannelResource.MidiChannel"/>,
    /// sixth amendment), which is where the Sketch's channel entry shows and
    /// changes it.
    ///
    /// <para>A VOICE here is his definition (D281 sixth amendment): a channel
    /// whose events hold notes meant to sound — the four pitch-surface kinds.
    /// The Foundation (tempo) channel, the annotation channel and the lyrics and
    /// text channels are channels and not voices, and take no number.</para>
    ///
    /// <para>General MIDI plays channel 10 of a port as percussion, so the
    /// numbers 10, 26 and 42 are passed over for a pitched staff and given to
    /// percussion staves (the Sketch thread's D484 sixteenth amendment, widened
    /// from 16 numbers to 48).</para>
    /// </summary>
    public static class StaffMidiNumbers
    {
        /// <summary>The lowest MIDI number.</summary>
        public const int Lowest = 1;

        /// <summary>The highest MIDI number: 48, three ports of 16.</summary>
        public const int Highest = MidiChannelRouting.SoundingChannelCount;

        /// <summary>True for 10, 26 and 42: channel 10 of each port, which General MIDI plays as percussion.</summary>
        public static bool IsPercussionNumber(int number)
            => number is >= Lowest and <= Highest
               && (number - 1) % MidiChannelRouting.ChannelsPerPort == 9;

        /// <summary>True for a clef that makes a percussion staff.</summary>
        public static bool IsPercussionClef(ClefType clef)
            => clef is ClefType.Percussion or ClefType.PercussionWithDrumMap;

        /// <summary>
        /// The number a NEW staff takes: the lowest number no staff in
        /// <paramref name="inUse"/> holds. A pitched staff passes over 10, 26 and
        /// 42; a percussion staff takes the lowest of those three that is free.
        /// When nothing of its kind is free a percussion staff takes 10 and a
        /// pitched staff takes 1 — a number another staff already holds, so the two
        /// sound on that one channel (<see cref="SoundingChannels"/>).
        /// </summary>
        public static int NextFor(IEnumerable<int> inUse, bool percussion)
        {
            var used = new HashSet<int>(inUse ?? Enumerable.Empty<int>());
            int free = LowestFree(used, percussion);
            if (free != 0) return free;
            return percussion ? 10 : Lowest;
        }

        /// <summary>
        /// The sounding channel (MIDI number less one, 0 to 47) of every voice of
        /// <paramref name="composition"/>, by channel index. A voice missing from
        /// the result has no number — every number of its kind is taken — and does
        /// not sound.
        ///
        /// <para>How each voice comes by its number, in score order:</para>
        /// <para>1. A voice made from a channel resource has the number stored
        /// there. Where two or more staves hold the same number, they all sound
        /// on that one channel (D281 ninth amendment, his ruling: "both should
        /// sound on the one channel"). So the staves of a piece saved before
        /// 2026-11-30, which all hold 1, sound together on channel 1 until their
        /// numbers are set in the Sketch.</para>
        /// <para>2. A voice with no channel resource (a voice of an opened MIDI
        /// file, a voice made before the Sketch made resources) takes the lowest
        /// number no staff holds and no such voice before it has taken, by the
        /// rule of <see cref="NextFor"/>. That number is worked out here each time
        /// and is written nowhere.</para>
        /// </summary>
        public static IReadOnlyDictionary<int, int> SoundingChannels(Composition composition)
        {
            var result = new Dictionary<int, int>();
            if (composition is null) return result;

            var voices = composition.GetSurfaceChannelsByScoreOrder()
                .Where(IsVoice)
                .OrderBy(md => md.ScoreOrder ?? int.MaxValue)
                .ThenBy(md => md.ChannelIndex)
                .ToList();

            var taken = new HashSet<int>();
            var unplaced = new List<ChannelMetadata>();

            foreach (var voice in voices)
            {
                int stored = StoredNumber(composition, voice);
                if (stored is >= Lowest and <= Highest)
                {
                    taken.Add(stored);
                    result[voice.ChannelIndex] = stored - 1;
                }
                else
                {
                    unplaced.Add(voice);
                }
            }

            foreach (var voice in unplaced)
            {
                int number = LowestFree(taken, IsPercussion(composition, voice));
                if (number == 0) continue;
                taken.Add(number);
                result[voice.ChannelIndex] = number - 1;
            }

            return result;
        }

        /// <summary>
        /// The sounding channel one note of <paramref name="channelIndex"/> is sent
        /// on, for the single-note paths (a dragged note, a note sounded under the
        /// cursor). With a composition: its voice's sounding channel, or -1 when the
        /// voice has no number (the caller then sounds nothing). With no composition
        /// — an asset in the piano roll, whose workspace holds channels 0 to 15 — the
        /// channel index itself, held within 0 to 15, as before D281's fourth amendment.
        /// </summary>
        public static int SoundingChannelOf(Composition? composition, int channelIndex)
        {
            if (composition is null)
                return Math.Clamp(channelIndex, 0, MidiChannelRouting.ChannelsPerPort - 1);
            return SoundingChannels(composition).TryGetValue(channelIndex, out int sounding) ? sounding : -1;
        }

        /// <summary>
        /// The voices of <paramref name="composition"/> that have no number, in
        /// score order — for the one line the Inspector log carries when a piece
        /// holds more voices without a channel resource than there are numbers
        /// left. A staff with a stored number always has one.
        /// </summary>
        public static IReadOnlyList<ChannelMetadata> VoicesWithoutANumber(Composition composition)
        {
            if (composition is null) return Array.Empty<ChannelMetadata>();
            var sounding = SoundingChannels(composition);
            return composition.GetSurfaceChannelsByScoreOrder()
                .Where(IsVoice)
                .Where(md => !sounding.ContainsKey(md.ChannelIndex))
                .ToList();
        }

        /// <summary>True for a channel whose events hold notes meant to sound.</summary>
        public static bool IsVoice(ChannelMetadata metadata)
            => metadata is not null && metadata.ChannelKind is
                ChannelKind.MetricPitchSurface or ChannelKind.AmetricPitchSurface or
                ChannelKind.MetricIndefPitchSurface or ChannelKind.AmetricIndefPitchSurface;

        private static ChannelResource? ResourceOf(Composition composition, ChannelMetadata voice)
            => voice.Parameters.TryGetValue("ChannelResourceId", out var v) && v is int id
                ? composition.ChannelResources.Find(id)
                : null;

        private static int StoredNumber(Composition composition, ChannelMetadata voice)
            => ResourceOf(composition, voice)?.MidiChannel ?? 0;

        private static bool IsPercussion(Composition composition, ChannelMetadata voice)
        {
            if (voice.ChannelKind is ChannelKind.MetricIndefPitchSurface or ChannelKind.AmetricIndefPitchSurface)
                return true;
            return ResourceOf(composition, voice) is { } resource && IsPercussionClef(resource.ClefType);
        }

        // The lowest number of the wanted kind that is not in `used`; 0 when there is none.
        private static int LowestFree(HashSet<int> used, bool percussion)
        {
            for (int number = Lowest; number <= Highest; number++)
            {
                if (IsPercussionNumber(number) != percussion) continue;
                if (!used.Contains(number)) return number;
            }
            return 0;
        }
    }
}
