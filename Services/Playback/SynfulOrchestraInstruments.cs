using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// One instrument of SynfulOrchestra: its name, and the program and bank SynfulOrchestra
    /// knows it by. The bank names the way of playing (bowed, plucked) or a section.
    /// </summary>
    public readonly record struct SynfulInstrument(string Name, int Program, int Bank = 0);

    /// <summary>
    /// Which of SynfulOrchestra's instruments plays a staff, and how SynfulOrchestra is told
    /// (rulings D610 and D612).
    ///
    /// <para>SynfulOrchestra takes no program changes from a plug-in host. Its instruments, and
    /// its look ahead ("delay for expression"), stand in the state it saves: readable text
    /// holding one record for each of its 16 MIDI channels,
    /// <c>-1300 3 program bank lookAhead a b c level mode d</c>. The records are written over
    /// at the length they had, so that the lengths the state holds of itself stay true, and the
    /// state is given back. The layout is Synful's own and written down nowhere; it was found
    /// in version 2.7.1 (ISS-279). A state that does not have it is left alone.</para>
    /// </summary>
    public static class SynfulOrchestraInstruments
    {
        /// <summary>The MIDI channels SynfulOrchestra has.</summary>
        public const int ChannelCount = 16;

        /// <summary>How far ahead SynfulOrchestra must know its notes: with the look ahead on,
        /// a note sounds this long after it is sent.</summary>
        public const int LookAheadMs = 1000;

        // The banks of its strings.
        private const int Section = 128, Plucked = 256, Tremolo = 640;

        // Its instruments by General MIDI program, counted from 0. For the French horn it has a
        // newer recording under a number of its own, 62.
        private static readonly Dictionary<int, SynfulInstrument> ByGeneralMidi = new()
        {
            [40] = new("Violin", 40), [41] = new("Viola", 41), [42] = new("Cello", 42), [43] = new("Double bass", 43),
            [56] = new("Trumpet", 56), [57] = new("Trombone", 57), [60] = new("French horn", 62),
            [68] = new("Oboe", 68), [69] = new("English horn", 69), [70] = new("Bassoon", 70),
            [71] = new("Clarinet", 71), [73] = new("Flute", 73),
        };

        // The strings from the highest: the lowest note each has, and its section's number.
        private static readonly (int LowestNote, SynfulInstrument Solo, SynfulInstrument Section)[] Strings =
        {
            (55, new("Violin", 40), new("Violins", 0, Section)),
            (48, new("Viola", 41), new("Violas", 2, Section)),
            (36, new("Cello", 42), new("Cellos", 3, Section)),
            (0, new("Double bass", 43), new("Double basses", 4, Section)),
        };

        /// <summary>
        /// The instrument for a staff. The staff's own where SynfulOrchestra has it. General
        /// MIDI's string ensembles, tremolo strings and pizzicato strings are the strings that
        /// have the staff's lowest note, played so. For any other instrument, which
        /// SynfulOrchestra does not have, it is the solo string that has the lowest note.
        /// </summary>
        /// <param name="generalMidiProgram">The staff's instrument, counted from 0; null for none.</param>
        /// <param name="lowestNote">The lowest note on the staff.</param>
        /// <param name="isItsOwn">False when SynfulOrchestra does not have the staff's instrument.</param>
        public static SynfulInstrument For(int? generalMidiProgram, int lowestNote, out bool isItsOwn)
        {
            isItsOwn = true;
            if (generalMidiProgram is { } program && ByGeneralMidi.TryGetValue(program, out var own)) return own;

            var strings = Strings.First(s => lowestNote >= s.LowestNote);
            switch (generalMidiProgram)
            {
                case 44: return strings.Solo with { Name = strings.Solo.Name + ", tremolo", Bank = Tremolo };
                case 45: return strings.Solo with { Name = strings.Solo.Name + ", pizzicato", Bank = Plucked };
                case 48 or 49 or 50 or 51: return strings.Section;
            }
            isItsOwn = false;
            return strings.Solo;
        }

        private static readonly Regex ChannelRecord = new(
            @"-1300 3 (-?\d+) (-?\d+) (\d) (\S+) (\S+) (\S+) (\S+) (-?\d+) (\S+)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>
        /// The state <paramref name="asItStarted"/> with an instrument on each channel of
        /// <paramref name="byChannel"/> (0 to 15) and the look ahead on or off. Null when the
        /// state does not have the layout this knows.
        /// </summary>
        /// <param name="asItStarted">The state SynfulOrchestra had when it was loaded.</param>
        public static byte[]? State(byte[] asItStarted, IReadOnlyDictionary<int, SynfulInstrument> byChannel, bool lookAhead)
        {
            // Latin-1 turns every byte into one character and back, the binary parts too.
            string text = Encoding.Latin1.GetString(asItStarted);
            var records = ChannelRecord.Matches(text);
            if (records.Count != ChannelCount) return null;

            var written = new StringBuilder(text);
            for (int channel = 0; channel < ChannelCount; channel++)
            {
                var record = records[channel];
                if (!byChannel.TryGetValue(channel, out var instrument)) continue;
                if (Rewritten(record, instrument, lookAhead) is not { } now) return null;
                written.Remove(record.Index, record.Length).Insert(record.Index, now);
            }
            return Encoding.Latin1.GetBytes(written.ToString());
        }

        /// <summary>One channel's record, as long as it was; null when it cannot be.</summary>
        private static string? Rewritten(Match record, SynfulInstrument instrument, bool lookAhead)
        {
            string Field(int number) => record.Groups[number].Value;
            string head = string.Create(CultureInfo.InvariantCulture,
                $"-1300 3 {instrument.Program} {instrument.Bank} {(lookAhead ? 1 : 0)} {Field(4)} {Field(5)} {Field(6)} ");
            string tail = $" 0 {Field(9)}";
            // The one decimal number takes up the difference: "0.75" may be written ".75" or "0.7500".
            string level = Field(7);
            if (!level.StartsWith("0.", StringComparison.Ordinal)) return null;
            foreach (string form in new[] { level, level[1..] })
            {
                int room = record.Length - head.Length - form.Length - tail.Length;
                if (room >= 0) return head + form + new string('0', room) + tail;
            }
            return null;
        }
    }
}
