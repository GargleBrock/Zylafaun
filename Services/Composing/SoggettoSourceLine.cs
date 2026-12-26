using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Form;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// D508 eleventh amendment (2026-12-25, his "Yes, and it should display the phrase in notation
    /// on the surface of the node when it is brought forward"): the Cantus as the plan read it,
    /// before the plan's own line took its place, kept so that each section of the plan can record
    /// which phrase of the Cantus its soggetto was taken from.
    /// <para>The phrases are the Cantus's own, ended by a rest of a crotchet or longer. They are
    /// not the stretches the composer cuts the Cantus into, which only a rest of a minim ends:
    /// in a chant that rest stands between whole units (measured 2026-12-25 on 12 pieces: 33 to
    /// 63 notes from one minim rest to the next, against 4 to 39 from rest to rest).</para>
    /// </summary>
    /// <param name="Notes">The Cantus's notes in time order.</param>
    /// <param name="RestThatEndsAPhrase">The shortest rest that ends a phrase, in the time the
    /// notes are in.</param>
    /// <param name="GoesOnAgainFrom">Ruling C194: the moment from which the line is no longer the
    /// Cantus but the same notes over again, to fill the measures after it; null where the line is
    /// the Cantus alone.</param>
    public sealed record SoggettoSourceLine(
        IReadOnlyList<VoiceEvent> Notes, long RestThatEndsAPhrase, long? GoesOnAgainFrom = null)
    {
        /// <summary>The plan the sections were cut by, each soggetto naming the note of the Cantus
        /// it begins with; null where the piece follows the Cantus's own phrases, and the soggetto
        /// of each is its own first notes.</summary>
        public FormPlan? Plan { get; init; }

        /// <summary>
        /// The phrase the soggetto of section <paramref name="section"/> (from 0) was taken from.
        /// </summary>
        /// <param name="firstGivenIndex">The soggetto's first note where there is no plan.</param>
        /// <param name="tonesStated">How many tones the first statement of the soggetto has; 0
        /// where that is not known.</param>
        internal SoggettoPhraseRecord? PhraseOfTheSoggetto(int section, int firstGivenIndex, int tonesStated)
        {
            int first = firstGivenIndex, count = tonesStated;
            if (Plan is not null)
            {
                // A section past the plan's last is the closing passage sung again: it has no
                // soggetto of its own.
                var pointOf = FormPlanScaffoldEmitter.PointOfPhrase(Plan);
                if (section >= pointOf.Length) return null;
                var soggetto = Plan.Points[pointOf[section]].Soggetto;
                first = soggetto.FirstGivenIndex;
                count = tonesStated > 0 ? Math.Min(tonesStated, soggetto.ToneCount) : soggetto.ToneCount;
            }

            int own = GoesOnAgainFrom is long from ? Notes.Count(n => n.StartChronons < from) : Notes.Count;
            if (own == 0 || first < 0 || first >= Notes.Count) return null;
            // Where the line is the Cantus over again, the note is the one it repeats (all but the
            // line's last, a close on the final that may be no note of the Cantus).
            int inTheCantus = first % own;
            count = Math.Clamp(count, 1, Math.Min(Notes.Count - first, own - inTheCantus));
            while (count > 0 && Notes[first + count - 1].Pitch != Notes[inTheCantus + count - 1].Pitch) count--;
            if (count == 0) return null;
            first = inTheCantus;

            // Each note's phrase, from 1.
            var phraseOf = new int[own];
            for (int i = 0, phrase = 1; i < own; i++)
            {
                if (i > 0 && Notes[i].StartChronons - (Notes[i - 1].StartChronons + Notes[i - 1].LengthChronons) >= RestThatEndsAPhrase)
                    phrase++;
                phraseOf[i] = phrase;
            }

            var record = new SoggettoPhraseRecord
            {
                Phrase = phraseOf[first], LastPhrase = phraseOf[first + count - 1], SoggettoNoteCount = count,
            };
            for (int i = 0; i < own; i++)
            {
                if (phraseOf[i] < record.Phrase || phraseOf[i] > record.LastPhrase) continue;
                if (i == first) record.SoggettoFirstNote = record.Notes.Count + 1;
                record.Notes.Add(new CantusNoteRecord
                {
                    Start = (ulong)Math.Max(0L, Notes[i].StartChronons),
                    Length = (ulong)Math.Max(0L, Notes[i].LengthChronons),
                    Pitch = Notes[i].Pitch,
                });
            }
            return record;
        }
    }
}
