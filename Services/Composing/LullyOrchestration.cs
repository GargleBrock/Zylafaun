using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Lully;

namespace Zylafaun.Services.Composing
{
    /// <summary>The instruments a piece in Lully's style is set for.</summary>
    public enum LullyInstruments { StringsAndWoodwinds, StringsAlone }

    /// <summary>One staff of the score: its name, its instrument, and what it plays in one strain.</summary>
    internal sealed record LullyStaff(string Name, string Instrument, IReadOnlyList<LullyNote> Notes);

    /// <summary>
    /// Ruling D608 sixth amendment (2026-12-30, "Lully needs to assign reasonable orchestrations to our voices now",
    /// "go ahead and do the doublings here"): gives the composed parts to instruments. The five parts are strings;
    /// oboes double the dessus and bassoons the basse, and nothing doubles the three between. In the couplets of a
    /// chaconne that are for three parts the woodwinds have the two upper ones, the violins are silent, and the three
    /// viola staves play the bass together. After Eppelsheim, Das Orchester in den Werken Jean-Baptiste Lullys (1961),
    /// pages 151, 185 and 197 to 204, who read it from the orchestra's own part books.
    /// </summary>
    internal static class LullyOrchestration
    {
        private static readonly (string Name, string Instrument)[] Strings =
        {
            ("Violins", "Violin"), ("Violas 1", "Viola"), ("Violas 2", "Viola"), ("Violas 3", "Viola"), ("Cellos", "Cello"),
        };

        /// <summary>The staves of one strain, from the top of the score to the bottom, woodwinds over strings.</summary>
        /// <param name="parts">The strain's parts as they are played: all five, or the dessus and the basse.</param>
        public static IReadOnlyList<LullyStaff> StavesOf(string kind, LullyMeter meter, IReadOnlyList<IReadOnlyList<LullyNote>> parts, LullyInstruments instruments)
        {
            var strings = parts.Select((notes, p) =>
            {
                var (name, instrument) = Strings[p == parts.Count - 1 ? Strings.Length - 1 : p];
                return new LullyStaff(name, instrument, notes);
            }).ToList();
            if (instruments == LullyInstruments.StringsAlone) return strings;

            // The passacailles of Armide and of Acis et Galatée have flutes. Where flutes play they take the oboes' place, and no bassoon plays.
            bool flutes = kind == LullyChaconneWriter.Passacaille;
            var (names, one) = flutes ? ("Flutes", "Flute") : ("Oboes", "Oboe");
            var trios = LullyChaconneWriter.Writes(kind) && parts.Count == Strings.Length ? Trios(parts, meter) : new List<LullyTrio>();
            var staves = new List<LullyStaff>();
            if (trios.Count == 0) staves.Add(new LullyStaff(names, one, parts[0]));
            else
            {
                staves.Add(new LullyStaff(names + " 1", one, parts[0]));
                // The second upper part begins with the note it has when the others fall silent, which may have been struck before.
                var second = trios.Select(t => t with { From = parts[1].FirstOrDefault(n => Sounds(n) && n.On < t.From && n.Off > t.From)?.On ?? t.From }).ToList();
                staves.Add(new LullyStaff(names + " 2", one, Joined(Outside(parts[0], second), Within(parts[1], second))));
                strings[0] = strings[0] with { Notes = Outside(parts[0], trios) };
                foreach (int p in new[] { 1, 3 }) strings[p] = strings[p] with { Notes = Joined(Outside(parts[p], trios), Within(parts[2], trios)) };
            }
            if (!flutes) staves.Add(new LullyStaff("Bassoons", "Bassoon", parts[^1]));
            return staves.Concat(strings).ToList();
        }

        /// <summary>The times, two measures or longer, in which quinte and basse are both silent.</summary>
        internal static List<LullyTrio> Trios(IReadOnlyList<IReadOnlyList<LullyNote>> parts, LullyMeter meter)
            => (from quinte in Silences(parts[3])
                from basse in Silences(parts[4])
                let both = new LullyTrio(Math.Max(quinte.From, basse.From), Math.Min(quinte.To, basse.To))
                where both.To - both.From >= 2 * meter.Measure
                orderby both.From
                select both).ToList();

        private static IEnumerable<LullyTrio> Silences(IReadOnlyList<LullyNote> notes)
        {
            var sounding = notes.Where(Sounds).ToList();
            return sounding.Zip(sounding.Skip(1), (a, b) => new LullyTrio(a.Off, b.On)).Where(s => s.To > s.From);
        }

        private static bool Sounds(LullyNote note) => note.Pitch is not null;

        /// <summary>The notes that begin outside the times, none sounding into one.</summary>
        private static List<LullyNote> Outside(IEnumerable<LullyNote> notes, IReadOnlyList<LullyTrio> times)
            => notes.Where(n => Sounds(n) && !times.Any(t => n.On >= t.From && n.On < t.To))
                .Select(n => Until(n, times.Where(t => t.From > n.On).Select(t => t.From).DefaultIfEmpty(long.MaxValue).Min())).ToList();

        /// <summary>The notes that begin inside the times, none sounding past the end of its own.</summary>
        private static List<LullyNote> Within(IEnumerable<LullyNote> notes, IReadOnlyList<LullyTrio> times)
            => (from note in notes
                where Sounds(note)
                from time in times
                where note.On >= time.From && note.On < time.To
                select Until(note, time.To)).ToList();

        private static LullyNote Until(LullyNote note, long end)
            => note.Off <= end ? note : new LullyNote { On = note.On, Length = end - note.On, Pitch = note.Pitch };

        private static List<LullyNote> Joined(IEnumerable<LullyNote> some, IEnumerable<LullyNote> others) => some.Concat(others).OrderBy(n => n.On).ToList();
    }
}
