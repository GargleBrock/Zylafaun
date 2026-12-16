using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.Counterpoint.Suspensions;

namespace Zylafaun.Services.Generators.Counterpoint.Texture
{
    // ─────────────────────────────────────────────────────────────────────────
    // Ruling C156 fourth amendment (2026-11-25, his "this is a playground.
    // Implement experimentally where we have to. put it on a switch. So build the
    // blocks, and we'll work with them"): CHORDAL BLOCKS, AN EXPERIMENT ON A
    // SWITCH. A chordal block is a stretch of at least a breve in which every
    // voice sings the same rhythm and every sonority is a complete triad. In
    // Palestrina's music the blocks are text declamation; the program has no
    // text, so this planner places them by the room the other plans leave: inside
    // a phrase, clear of every given note another plan prescribes, pins or rests
    // a voice at, never on a phrase's first or last given note.
    //
    // The planner decides WHERE (the given notes of each block and the rhythm all
    // the voices sing there); the search decides HOW, note by note, under the
    // block's price on a tone that keeps the sonority from being a complete triad
    // (ChordalBlockSonority below; plan §6 of
    // `Design, etc\TEXTURE_PLANNER_AND_TRIAD_LAYER_PLAN.md`).
    //
    // OFF unless the style's Texture profile says "Chordal blocks planned": with
    // the switch off no block is drawn and every piece composes as before.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>One planned chordal block: over the given notes from
    /// <paramref name="FirstGivenIndex"/> on, one for each entry of
    /// <paramref name="Shapes"/>, every voice sings that rhythm figure.</summary>
    public sealed record ChordalBlockPlan(int Phrase, int FirstGivenIndex, IReadOnlyList<GivenNoteRhythm> Shapes)
    {
        /// <summary>The first given note after the block.</summary>
        public int EndGivenIndex => FirstGivenIndex + Shapes.Count;
    }

    /// <summary>The block planner's values, the style's (TextureProfile):
    /// <paramref name="TimeShare"/> the share of the piece's length to lie in
    /// blocks (Palestrina's strict blocks), <paramref name="MedianCrotchets"/> the
    /// median length of a block, <paramref name="TwoMinimShare"/> the share of a
    /// block's given notes sung as two minims (the others as one note).</summary>
    /// <remarks>Ruling C169 (2026-12-04, an experiment on its own switch):
    /// <paramref name="BySoundingMelody"/> = where given notes SOUND with the piece (a
    /// melody standing in a span of a score), a block is opened only where every one of
    /// their notes struck inside it is struck on the block's own attacks, and the block
    /// takes that rhythm. False = the sounding melody is not read, as before.</remarks>
    public sealed record ChordalBlockPlannerOptions(
        bool PlanBlocks = false,
        double TimeShare = 0.255,
        double MedianCrotchets = 11,
        double TwoMinimShare = 0.4,
        bool BySoundingMelody = false)
    {
        public static ChordalBlockPlannerOptions PracticeDefault { get; } = new();

        /// <summary>The options a style's texture profile states; no profile =
        /// no blocks.</summary>
        public static ChordalBlockPlannerOptions Of(TextureProfile? profile) => profile is null
            ? PracticeDefault
            : new(profile.ChordalBlocksPlanned, profile.StrictBlockTimeShare, profile.BlockMedianQuarters, profile.BlockTwoMinimShare,
                profile.ChordalBlocksPlacedByTheSoundingMelody);
    }

    /// <summary>Ruling C169: the room for chordal blocks where they are placed by the sounding
    /// melody. Of <paramref name="GivenNotes"/> given notes of the plan (measures),
    /// <paramref name="ClosedByTheMelody"/> hold a sounding given note struck off a block's
    /// attacks; of the rest, <paramref name="HeldOtherwise"/> are held by another plan or
    /// are a phrase's first or last given note; <paramref name="Open"/> are open to a
    /// block (a block still needs at least a breve of them in a row).</summary>
    public sealed record ChordalBlockRoom(int GivenNotes, int ClosedByTheMelody, int HeldOtherwise, int Open);

    /// <summary>Ruling C169 first amendment (2026-12-05): a chordal block the user chose at a
    /// phrase's opening, in the place of the point of imitation: over the given notes from
    /// <paramref name="FirstGivenIndex"/> (the phrase's first), at most
    /// <paramref name="GivenNotes"/> of them (those the melody's long even notes fill).</summary>
    public sealed record ChordalBlockAtOpening(int Phrase, int FirstGivenIndex, int GivenNotes);

    /// <summary>What became of a <see cref="ChordalBlockAtOpening"/>: placed over
    /// <paramref name="Placed"/> given notes, or not placed (<paramref name="Placed"/> 0) for
    /// the reason <paramref name="NotPlaced"/>; where fewer were placed than asked,
    /// <paramref name="NotPlaced"/> says what ended it.</summary>
    public sealed record ChordalBlockOpeningOutcome(int Phrase, int FirstGivenIndex, int Placed, string? NotPlaced);

    /// <summary>Draws the piece's chordal blocks (deterministic: a pure function
    /// of its arguments).</summary>
    public static class ChordalBlockPlanner
    {
        private const long Crotchet = (long)(Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);

        /// <summary>A block is at least a breve long (the corpus's own bound).</summary>
        public const long MinimumChronons = 8 * Crotchet;

        [ThreadStatic] private static ChordalBlockRoom? _lastRoom;

        /// <summary>Ruling C169: where the last plan drawn on this thread was placed by the
        /// sounding melody, the room it found; null where it was not.</summary>
        public static ChordalBlockRoom? LastRoom => _lastRoom;

        [ThreadStatic] private static IReadOnlyList<ChordalBlockOpeningOutcome>? _lastOpenings;

        /// <summary>C169 first amendment: what became of each block the user chose at a phrase's
        /// opening in the last plan drawn on this thread; null where none was chosen.</summary>
        public static IReadOnlyList<ChordalBlockOpeningOutcome>? LastOpenings => _lastOpenings;

        public static IReadOnlyList<ChordalBlockPlan> Plan(
            IReadOnlyList<VoiceEvent> given,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            IReadOnlyList<FreeVoiceSlotSpec> freeSlots,
            IReadOnlyList<CadencePlanEntry>? cadencePlans,
            IReadOnlyList<ImitationPlanEntry>? imitationPlans,
            IReadOnlyList<SeamPlanEntry>? seamPlans,
            IReadOnlyList<SuspensionFigurePlan>? suspensionFigures,
            ChordalBlockPlannerOptions options,
            long seed,
            // Ruling C169: the moments at which the given notes that SOUND with the piece
            // are struck (the melody standing in a span, the notes on the span's other
            // staves), in the same time as <paramref name="given"/>. Read only where the
            // options say the blocks are placed by the sounding melody; null or empty =
            // nothing sounds, and the blocks are placed as before.
            IReadOnlyList<long>? soundingAttacks = null,
            // Ruling C169 first amendment (2026-12-05): the blocks the user chose at a phrase's
            // opening, in the place of the point of imitation (the caller has taken that point
            // out). Placed first, whatever the options say, each in the sounding melody's
            // rhythm; with the sounding melody counted, two generated voices are enough.
            IReadOnlyList<ChordalBlockAtOpening>? openings = null)
        {
            if (given is null) throw new ArgumentNullException(nameof(given));
            if (phrases is null) throw new ArgumentNullException(nameof(phrases));
            if (freeSlots is null) throw new ArgumentNullException(nameof(freeSlots));
            _lastRoom = null;
            _lastOpenings = null;
            bool regular = options.PlanBlocks && options.TimeShare > 0 && freeSlots.Count >= 3;
            bool atOpenings = openings is { Count: > 0 };
            if (atOpenings && (given.Count < 2 || freeSlots.Count < 2 || freeSlots.Any(s => s.Species != SpeciesLevel.Florid)))
            {
                _lastOpenings = openings!.Select(o => new ChordalBlockOpeningOutcome(o.Phrase, o.FirstGivenIndex, 0,
                    freeSlots.Count < 2 ? "fewer than two generated voices" : "a generated voice is not florid")).ToList();
                atOpenings = false;
            }
            if (!regular && !atOpenings || given.Count < (atOpenings ? 2 : 4)
                || freeSlots.Any(s => s.Species != SpeciesLevel.Florid))
                return Array.Empty<ChordalBlockPlan>();

            // Phrase membership, by the same start arithmetic the engine uses.
            var phraseOf = new int[given.Count];
            for (int g = 0; g < given.Count; g++)
            {
                int p = 0;
                for (int i = 0; i < phrases.Count; i++)
                    if (phrases[i].Start <= (ulong)given[g].StartChronons) p = i; else break;
                phraseOf[g] = p;
            }

            // A given note is open to a block where NO voice has a rhythm
            // prescribed, a pitch pinned, a rest planned or a suspension figure.
            var taken = new bool[given.Count];
            var tiesOver = new bool[given.Count];   // some voice is prescribed a figure tied over into the next given note
            void Take(int g) { if (g >= 0 && g < given.Count) taken[g] = true; }
            void Shape(int g, GivenNoteRhythm shape)
            {
                Take(g);
                if (g >= 0 && g < given.Count && VoiceRhythmGrid.ShapeTiesOver(shape)) tiesOver[g] = true;
            }
            if (cadencePlans is not null)
                foreach (var entry in cadencePlans)
                    foreach (var vp in entry.Voices)
                    {
                        foreach (var s in vp.Shapes) Shape(s.GivenIndex, s.Shape);
                        foreach (var pin in vp.Pins) Take(pin.GivenIndex);
                    }
            if (imitationPlans is not null)
                foreach (var point in imitationPlans)
                    foreach (var entry in point.Entries)
                    {
                        foreach (var s in entry.Shapes) Shape(s.GivenIndex, s.Shape);
                        foreach (var pin in entry.Pins) Take(pin.GivenIndex);
                        for (int g = entry.RestFromGivenIndex(point.FirstGivenIndex); g < entry.EntryGivenIndex; g++) Take(g);
                        if (entry.HalfRestGivenIndex(point.FirstGivenIndex) is int half and >= 0) Take(half);
                    }
            if (seamPlans is not null)
                foreach (var seam in seamPlans)
                    if (seam.RestingSlots.Count > 0)
                        for (int g = Math.Max(0, seam.RestFromGivenIndex); g < seam.RestEntryGivenIndex; g++) Take(g);
            if (suspensionFigures is not null)
                foreach (var figure in suspensionFigures)
                {
                    Take(figure.GivenIndex - 1);   // the preparation, tied over
                    Take(figure.GivenIndex);       // the strike and the resolution
                    if (figure.GivenIndex >= 1) tiesOver[figure.GivenIndex - 1] = true;
                }

            // Ruling C169 (an experiment on its own switch): where given notes sound with
            // the piece, a given note of the plan is open to a block only where every one
            // of them struck inside it is struck at its start or at its middle, the two
            // moments a block's voices strike at. The block's rhythm there is the sounding
            // melody's: two halves where it strikes at the middle, one note where it
            // strikes at the start alone; where it strikes nothing inside (a held note, a
            // rest) the rhythm is drawn as before.
            // C169 first amendment: the same reading gives a block the user chose at a phrase's
            // opening its rhythm, whatever the switch says; there a given note struck off the
            // block's attacks ends the block (closedByMelody).
            GivenNoteRhythm?[]? rhythmOfTheSoundingMelody = null;
            GivenNoteRhythm?[]? melodyRhythm = null;
            bool[]? closedByMelody = null;
            int closedByTheMelody = 0;
            if ((options.BySoundingMelody || atOpenings) && soundingAttacks is { Count: > 0 })
            {
                melodyRhythm = new GivenNoteRhythm?[given.Count];
                closedByMelody = new bool[given.Count];
                var struck = soundingAttacks.Distinct().OrderBy(t => t).ToList();
                int at = 0;
                for (int g = 0; g < given.Count; g++)
                {
                    long start = given[g].StartChronons, length = given[g].LengthChronons;
                    long middle = length % 2 == 0 ? start + length / 2 : long.MinValue;
                    bool atStart = false, atMiddle = false, elsewhere = false;
                    while (at < struck.Count && struck[at] < start) at++;
                    for (int k = at; k < struck.Count && struck[k] < start + length; k++)
                    {
                        if (struck[k] == start) atStart = true;
                        else if (struck[k] == middle) atMiddle = true;
                        else elsewhere = true;
                    }
                    if (elsewhere) closedByMelody[g] = true;
                    else if (atMiddle) melodyRhythm[g] = GivenNoteRhythm.TwoNotes;
                    else if (atStart) melodyRhythm[g] = GivenNoteRhythm.SingleNote;
                }
                // C169: under its switch the reading places every block.
                if (options.BySoundingMelody)
                {
                    rhythmOfTheSoundingMelody = melodyRhythm;
                    for (int g = 0; g < given.Count; g++)
                        if (closedByMelody[g]) { Take(g); closedByTheMelody++; }
                }
            }

            bool Abuts(int g) => g >= 1 && given[g - 1].StartChronons + given[g - 1].LengthChronons == given[g].StartChronons;
            bool FirstOfPhrase(int g) => g == 0 || phraseOf[g - 1] != phraseOf[g];
            bool LastOfPhrase(int g) => g + 1 >= given.Count || phraseOf[g + 1] != phraseOf[g];
            // Open to a block: nothing planned there, inside its phrase (neither its
            // opening given note nor its closing one), and joined to the note before.
            bool Open(int g) => !taken[g] && !FirstOfPhrase(g) && !LastOfPhrase(g) && Abuts(g);

            // C169: what room the sounding melody and the other plans leave, for the Inspector.
            if (rhythmOfTheSoundingMelody is not null)
            {
                int open = Enumerable.Range(0, given.Count).Count(Open);
                _lastRoom = new ChordalBlockRoom(given.Count, closedByTheMelody, given.Count - closedByTheMelody - open, open);
            }
            else _lastRoom = null;

            long total = given.Sum(e => e.LengthChronons);
            long wanted = (long)Math.Round(options.TimeShare * total);
            var blocks = new List<ChordalBlockPlan>();
            var inBlock = new bool[given.Count];
            long placed = 0;

            // C169 first amendment: the blocks the user chose at a phrase's opening, first. Each
            // runs from the phrase's first given note over the given notes the melody's long
            // even notes fill, in the melody's rhythm, and stops at the first given note that
            // another plan holds, that the sounding notes strike off the block's attacks, or that
            // is the phrase's last; under a breve it is not placed.
            if (atOpenings)
            {
                var outcomes = new List<ChordalBlockOpeningOutcome>();
                foreach (var o in openings!.OrderBy(o => o.FirstGivenIndex))
                {
                    int first = o.FirstGivenIndex;
                    string? Stop(int g)
                    {
                        if (g >= given.Count) return "the plan ends";
                        if (g > first && (phraseOf[g] != phraseOf[first] || !Abuts(g))) return "the phrase ends";
                        if (LastOfPhrase(g)) return "the phrase's last measure (its close) follows";
                        if (taken[g]) return "another plan holds a voice there";
                        if (inBlock[g]) return "another block stands there";
                        if (closedByMelody?[g] == true) return "a sounding note is struck off the block's attacks there";
                        return null;
                    }
                    string? why = first < 0 || first >= given.Count ? "the phrase is outside the plan"
                        : first >= 1 && tiesOver[first - 1] ? "a voice is tied over into the phrase's first measure"
                        : null;
                    int n = 0;
                    long length = 0;
                    string? ended = null;
                    if (why is null)
                    {
                        while (n < o.GivenNotes && (ended = Stop(first + n)) is null)
                        {
                            length += given[first + n].LengthChronons;
                            n++;
                        }
                        if (n == o.GivenNotes) ended = null;
                        if (length < MinimumChronons) why = $"under a breve is free ({ended})";
                    }
                    if (why is not null)
                    {
                        outcomes.Add(new ChordalBlockOpeningOutcome(o.Phrase, first, 0, why));
                        continue;
                    }
                    var shapes = new GivenNoteRhythm[n];
                    for (int i = 0; i < n; i++)
                    {
                        shapes[i] = melodyRhythm?[first + i]
                            ?? (Draw(seed, first + i, 7) < options.TwoMinimShare ? GivenNoteRhythm.TwoNotes : GivenNoteRhythm.SingleNote);
                        inBlock[first + i] = true;
                        placed += given[first + i].LengthChronons;
                    }
                    blocks.Add(new ChordalBlockPlan(phraseOf[first], first, shapes));
                    outcomes.Add(new ChordalBlockOpeningOutcome(o.Phrase, first, n, ended));
                }
                _lastOpenings = outcomes;
            }

            // Two passes over the phrases in a drawn order: one block a phrase,
            // then a second where the share is not reached yet. A block keeps at
            // least two given notes clear of another (his blocks stand between
            // passages of flowing counterpoint).
            var order = Enumerable.Range(0, phrases.Count).OrderBy(p => Draw(seed, p, 0)).ToList();
            for (int pass = 0; regular && pass < 2 && placed < wanted; pass++)
                foreach (int p in order)
                {
                    if (placed >= wanted) break;
                    // The block's length: the style's median, drawn between
                    // eight elevenths and sixteen elevenths of it (8 to 16
                    // crotchets at Palestrina's 11), never under a breve.
                    double factor = (8.0 + 8.0 * Draw(seed, p, 1 + 3 * pass)) / 11.0;
                    long target = Math.Max(MinimumChronons, (long)Math.Round(options.MedianCrotchets * factor * Crotchet));

                    var starts = new List<(int First, int Count)>();
                    for (int g = 0; g < given.Count; g++)
                    {
                        if (phraseOf[g] != p || !Open(g) || tiesOver[g - 1]) continue;
                        if (Near(inBlock, g - 2, g - 1)) continue;
                        long length = 0;
                        int n = 0;
                        while (g + n < given.Count && phraseOf[g + n] == p && Open(g + n) && !inBlock[g + n]
                               && length + given[g + n].LengthChronons / 2 <= target)
                        {
                            length += given[g + n].LengthChronons;
                            n++;
                        }
                        if (n == 0 || length < MinimumChronons) continue;
                        if (Near(inBlock, g + n, g + n + 1)) continue;
                        starts.Add((g, n));
                    }
                    if (starts.Count == 0) continue;
                    var (first, count) = starts[(int)(Draw(seed, p, 2 + 3 * pass) * starts.Count) % starts.Count];
                    var shapes = new GivenNoteRhythm[count];
                    for (int i = 0; i < count; i++)
                    {
                        shapes[i] = rhythmOfTheSoundingMelody?[first + i]
                            ?? (Draw(seed, first + i, 7) < options.TwoMinimShare ? GivenNoteRhythm.TwoNotes : GivenNoteRhythm.SingleNote);
                        inBlock[first + i] = true;
                        placed += given[first + i].LengthChronons;
                    }
                    blocks.Add(new ChordalBlockPlan(p, first, shapes));
                }
            return blocks.OrderBy(b => b.FirstGivenIndex).ToList();
        }

        private static bool Near(bool[] inBlock, int from, int to)
        {
            for (int g = Math.Max(0, from); g <= to && g < inBlock.Length; g++)
                if (inBlock[g]) return true;
            return false;
        }

        /// <summary>SplitMix64, as the seam planner draws: the value cannot drift
        /// between runtimes.</summary>
        private static double Draw(long seed, int index, int salt)
        {
            ulong z = (ulong)seed + 0xB10C5EEDC0FFEE11UL + 0x9E3779B97F4A7C15UL * (ulong)(index * 16 + salt + 1);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return (z >> 11) * (1.0 / (1UL << 53));
        }
    }

    /// <summary>
    /// What a tone does to a block's sonority (C156 fourth amendment). A complete
    /// triad here is a MAJOR or MINOR triad in any position; the diminished triad
    /// is left out until its own design is made (D108.3).
    /// </summary>
    public static class ChordalBlockSonority
    {
        /// <summary>
        /// The share of the block's price a candidate tone pays, given the tones
        /// already standing with it and the number of voices the texture holds:
        /// 1 where the tones cannot all belong to one major or minor triad, or
        /// where the voices still to take their tones are fewer than the tones the
        /// triad still lacks (so that it can no longer be completed: with every
        /// voice placed, a sonority of fewer than three pitch classes); one half
        /// where three or more voices have their tones, the triad still lacks a
        /// tone, and the candidate adds none; 0 otherwise.
        /// </summary>
        public static double PriceShare(IEnumerable<int> standingPitches, int pitch, int voicesInTexture)
        {
            int standing = 0, voices = 1;
            foreach (int other in standingPitches)
            {
                standing |= 1 << (((other % 12) + 12) % 12);
                voices++;
            }
            int own = 1 << (((pitch % 12) + 12) % 12);
            int all = standing | own;
            if (!FitsOneTriad(all)) return 1.0;
            int lacking = 3 - System.Numerics.BitOperations.PopCount((uint)all);
            if (lacking <= 0) return 0.0;
            if (lacking > voicesInTexture - voices) return 1.0;
            return voices >= 3 && (standing & own) != 0 ? 0.5 : 0.0;
        }

        /// <summary>Whether the pitch classes of the mask all belong to one major
        /// or one minor triad.</summary>
        public static bool FitsOneTriad(int pitchClassMask)
        {
            for (int root = 0; root < 12; root++)
            {
                int fifth = 1 << ((root + 7) % 12);
                int major = (1 << root) | (1 << ((root + 4) % 12)) | fifth;
                int minor = (1 << root) | (1 << ((root + 3) % 12)) | fifth;
                if ((pitchClassMask & ~major) == 0 || (pitchClassMask & ~minor) == 0) return true;
            }
            return false;
        }
    }
}
