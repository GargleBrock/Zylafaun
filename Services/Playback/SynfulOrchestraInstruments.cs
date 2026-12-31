using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Zylafaun.Services.Notation;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// One instrument of SynfulOrchestra: its name, and the program and bank SynfulOrchestra
    /// knows it by. The bank names the way of playing (bowed, plucked) or a section.
    /// </summary>
    public readonly record struct SynfulInstrument(string Name, int Program, int Bank = 0);

    /// <summary>
    /// What a score's staves say together of what each is (<see cref="SynfulOrchestraInstruments.Score"/>):
    /// whether it is for an orchestra, and which string a staff called "Basso" is, null for a singer.
    /// </summary>
    public readonly record struct SynfulScore(bool IsOrchestra, string? Basso);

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

        /// <summary>
        /// The instrument a staff's names name (D612 second amendment): first the staff's own name,
        /// which can be changed on the screen, then that of the instrument it is written for
        /// (D412). The names are read as they are for
        /// clefs (<see cref="ClefPractice"/>), in English, Italian, German and French. A string in
        /// the plural ("Violins", "Violini", "Bratschen") is the section, one in the singular the
        /// solo string; "Strings" is the section that has the staff's lowest note. A piccolo is
        /// played by the flute, a contrabassoon by the bassoon, a bass clarinet by the clarinet.
        /// Null when neither name names an instrument SynfulOrchestra has.
        /// </summary>
        /// <param name="lowestNote">The lowest note on the staff.</param>
        /// <param name="score">What the other staves say.</param>
        public static SynfulInstrument? Named(string? staffName, string? instrumentName, int lowestNote, SynfulScore score = default)
        {
            string[] names = { ClefPractice.Fold(staffName ?? ""), ClefPractice.Fold(instrumentName ?? "") };
            foreach (string name in names)
            {
                string? family = ClefPractice.Recognise(name)?.Family;
                // The "Basso" of a madrigal is a voice; below violins it is the lowest string.
                if (family == "Double bass" && BassPart.IsMatch(name))
                {
                    if (score.Basso is not { } lowest) continue;
                    family = lowest;
                }
                if (family != null && Winds.TryGetValue(family, out int program)) return ByGeneralMidi[program];

                bool anyString = family is null && StringsTogether.IsMatch(name);
                int at = anyString ? Array.FindIndex(Strings, s => lowestNote >= s.LowestNote)
                    : Array.FindIndex(Strings, s => s.Solo.Name == family);
                if (at < 0) continue;
                var (_, solo, section) = Strings[at];
                if (name.Contains("pizz", StringComparison.Ordinal)) return solo with { Name = solo.Name + ", pizzicato", Bank = Plucked };
                if (name.Contains("tremol", StringComparison.Ordinal)) return solo with { Name = solo.Name + ", tremolo", Bank = Tremolo };
                // "Violin" on a staff called "Violins" is the section too.
                if (!anyString && (names.Any(n => OnePlayer.IsMatch(n)) || !(score.IsOrchestra || names.Any(n => Sections[at].IsMatch(n) || SectionWord.IsMatch(n))))) return solo;
                return at == 0 && names.Any(n => Second.IsMatch(n)) ? new("Second violins", 1, Section) : section;
            }
            return null;
        }

        /// <summary>
        /// The instrument for a piece without vibrato (D612 third amendment). The mod wheel at 0 takes the vibrato from
        /// every instrument measured but the section of first violins, which keeps more than half its movement of pitch
        /// (31 cents with, 18 without); the second violins' section keeps a seventh (23 and 3), so it plays for them.
        /// </summary>
        public static SynfulInstrument WithoutVibrato(SynfulInstrument instrument)
            => instrument is { Program: 0, Bank: Section } ? instrument with { Program = 1 } : instrument;

        /// <summary>
        /// What the names of all the staves say together. Where four staves or more are winds, two
        /// of them the same instrument, or where there are two violins, viola, cello and double
        /// bass, the piece is for an orchestra, and its "Violino I" is a section. Below strings, and with no singers, "Basso" is the double bass, or the cello
        /// where no other staff is.
        /// </summary>
        public static SynfulScore Score(IReadOnlyCollection<(string? Staff, string? Instrument)> names)
        {
            var families = names.Select(n => ClefPractice.Recognise(ClefPractice.Fold(n.Staff ?? "")) ?? ClefPractice.Recognise(ClefPractice.Fold(n.Instrument ?? "")))
                .Select(entry => entry?.Family ?? "").ToList();
            var winds = families.Where(Winds.ContainsKey).ToList();
            bool strings = families.Any(f => f is "Violin" or "Viola") && !families.Any(f => f.EndsWith(" voice", StringComparison.Ordinal));
            bool stringOrchestra = families.Count(f => f == "Violin") > 1 && new[] { "Viola", "Cello", "Double bass" }.All(families.Contains);
            return new(stringOrchestra || (winds.Count >= 4 && winds.Distinct().Count() < winds.Count),
                !strings ? null : families.Contains("Cello") ? "Double bass" : "Cello");
        }

        /// <summary>True when a staff is named for kettledrums, drums or cymbals, which SynfulOrchestra does not have.</summary>
        public static bool IsPercussion(string? staffName, string? instrumentName)
            => new[] { staffName, instrumentName }.Select(n => ClefPractice.Fold(n ?? ""))
                .Any(n => ClefPractice.Recognise(n)?.Family == "Timpani" || Percussion.IsMatch(n));

        /// <summary>
        /// The channel of SynfulOrchestra, of its fifteen for these instruments, that plays each
        /// staff. A staff has the channel of its own MIDI number while all of them are among the
        /// first sixteen. In a larger score every instrument has a channel, the staves with the
        /// most notes have one each as long as there are any, and the others play on the channel
        /// of a staff with the same instrument. Staves whose own instrument it is come before
        /// those it only stands in for, singers for example. A staff missing from the answer is
        /// silent: more than fifteen instruments.
        /// </summary>
        /// <param name="staves">Each staff's sounding channel, its instrument, whether that is its own, and how many notes it has.</param>
        public static IReadOnlyDictionary<int, int> Channels(IReadOnlyCollection<(int Staff, SynfulInstrument Plays, bool IsItsOwn, int Notes)> staves)
        {
            if (staves.All(s => s.Staff < ChannelCount)) return staves.ToDictionary(s => s.Staff, s => s.Staff);

            var free = new SortedSet<int>(Enumerable.Range(0, ChannelCount).Where(c => c != PercussionChannel));
            var busiestFirst = staves.OrderByDescending(s => s.IsItsOwn).ThenByDescending(s => s.Notes).ThenBy(s => s.Staff).ToList();
            var ofEachInstrument = busiestFirst.DistinctBy(s => s.Plays).ToList();
            var haveTheirOwn = ofEachInstrument.Concat(busiestFirst.Except(ofEachInstrument)).Take(free.Count).ToList();
            var result = new Dictionary<int, int>();
            foreach (var staff in haveTheirOwn.OrderBy(s => free.Contains(s.Staff) ? 0 : 1).ThenBy(s => s.Staff))
            {
                int channel = free.Contains(staff.Staff) ? staff.Staff : free.Min;
                result[staff.Staff] = channel;
                free.Remove(channel);
            }
            foreach (var staff in busiestFirst.Except(haveTheirOwn))
                foreach (var sharing in haveTheirOwn.Where(s => s.Plays == staff.Plays).TakeLast(1))
                    result[staff.Staff] = result[sharing.Staff];
            return result;
        }

        /// <summary>The MIDI channel of percussion, which SynfulOrchestra has no instruments for.</summary>
        public const int PercussionChannel = 9;

        // Its winds, by the families the names are read as.
        private static readonly Dictionary<string, int> Winds = new()
        {
            ["Flute"] = 73, ["Oboe"] = 68, ["English horn"] = 69, ["Clarinet"] = 71, ["Bassoon"] = 70, ["Horn"] = 60,
            ["Trumpet"] = 56, ["Trombone"] = 57, ["Alto trombone"] = 57, ["Bass trombone"] = 57,
            ["Piccolo"] = 73, ["Contrabassoon"] = 70, ["Bass clarinet"] = 71, ["Basset horn"] = 71,
        };

        private static readonly Regex
            BassPart = NameReader(@"\bbasso\b"),
            StringsTogether = NameReader(@"\bstrings?\b|synthstrings|\barchi\b|\bstreicher\b|\bcordes\b"),
            SectionWord = NameReader(@"\b(section|ensemble|tutti)\b"),
            OnePlayer = NameReader(@"\bsol[oi]\b"),
            Percussion = NameReader(@"percuss|\bdrum|tambur|\btamb|cinelli|piatti|cymbal|\bbecken|triang|grancassa|gran cassa|schlagzeug|schlagwerk|batterie|bateria"),
            Second = NameReader(@"\b(2|ii|2nd|2nds|second|seconds|secondo|secondi|zweite|2e)\b");

        // The sections' names, in the order of Strings.
        private static readonly Regex[] Sections =
        {
            NameReader(@"violins|violini|violinen|violons|geigen|\bvlns\b"), NameReader(@"\bviolas\b|\bviole\b|\bbratschen\b|\bvlas\b"),
            NameReader(@"cellos|celli\b|violoncelles"), NameReader(@"basses\b|bassi\b|kontrabasse"),
        };

        private static Regex NameReader(string pattern) => new(pattern, RegexOptions.Compiled | RegexOptions.CultureInvariant);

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
