using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // ─────────────────────────────────────────────────────────────────────────
    // The Fux fifth-species shape chooser (RULING C10-11, his order: "That's
    // what I want, but make sure it's explicit").
    //
    // EXPLICIT means what it says here. Every rule is a NAMED entry in the table
    // below with its own doctrine text; each one EXCLUDES shapes at a given
    // note; the seed picks only among the shapes the rules leave standing.
    // Nothing is decided by a hidden weight, and Describe() reports, given note
    // by given note, which rule excluded what — so the Inspector line and the
    // help page can both say exactly why a note carries the value it carries.
    //
    // This is the PEDAGOGICAL chooser: the fifth species as Gradus ad Parnassum
    // teaches it. It is deliberately NOT the style chooser
    // (StyleFloridShapeChooser), which weights the shapes per style; ruling
    // C10-11 keeps the two apart because they produce different music and the
    // pedagogical option exists because that is how the style was taught.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>One named Fux rule and what it excluded, for the Inspector.</summary>
    public sealed record FloridRuleApplication(
        int GivenIndex, string RuleName, IReadOnlyList<GivenNoteRhythm> Excluded);

    public sealed class FuxFloridShapeChooser : IFloridShapeChooser
    {
        /// <summary>How many given notes in a row may take the fastest value.
        /// [DESIGNER] — Fux tells the student to use the fastest value sparingly
        /// but names no count; this number is a draft for the user's tuning, not
        /// doctrine.</summary>
        public const int MaxConsecutiveFastest = 2;

        /// <summary>The shapes the fifth species draws on, in the order the seed
        /// sees them (fixed, so the choice is reproducible).</summary>
        private static readonly GivenNoteRhythm[] Palette =
        {
            GivenNoteRhythm.SingleNote,
            GivenNoteRhythm.TwoNotes,
            GivenNoteRhythm.FourNotes,
            GivenNoteRhythm.SuspensionAttack,
        };

        /// <summary>One rule: its name, its doctrine, and the shapes it forbids
        /// at a given note. A rule that forbids everything is ignored rather
        /// than allowed to empty the palette — a chooser that returns nothing
        /// has no way to write the piece.</summary>
        private sealed record Rule(
            string Name,
            string Doctrine,
            Func<Context, IEnumerable<GivenNoteRhythm>> Forbids);

        private readonly record struct Context(
            int GivenIndex, int GivenCount, bool IsPhraseLast, bool IsPhrasePenultimate,
            IReadOnlyList<GivenNoteRhythm> Previous);

        private static readonly Rule[] Rules =
        {
            new("opening-not-fastest",
                "The first given note of the piece is not written in the fastest value: "
                + "the line establishes itself before it moves quickly.",
                c => c.GivenIndex == 0
                    ? new[] { GivenNoteRhythm.FourNotes, GivenNoteRhythm.SuspensionAttack }
                    : Array.Empty<GivenNoteRhythm>()),

            new("opening-no-tie",
                "The first given note cannot carry a tie: there is nothing before it to tie from.",
                c => c.GivenIndex == 0
                    ? new[] { GivenNoteRhythm.SuspensionAttack }
                    : Array.Empty<GivenNoteRhythm>()),

            new("final-single-note",
                "The last given note of a phrase is one note: the cadence arrives and stops.",
                c => c.IsPhraseLast
                    ? new[] { GivenNoteRhythm.TwoNotes, GivenNoteRhythm.FourNotes,
                              GivenNoteRhythm.SuspensionAttack }
                    : Array.Empty<GivenNoteRhythm>()),

            new("cadence-suspension",
                "The given note before a phrase's last carries the tie, so the cadence is "
                + "approached by a suspension resolving onto the final — the characteristic "
                + "device of the fifth species.",
                c => c.IsPhrasePenultimate
                    ? new[] { GivenNoteRhythm.SingleNote, GivenNoteRhythm.TwoNotes,
                              GivenNoteRhythm.FourNotes }
                    : Array.Empty<GivenNoteRhythm>()),

            new("no-two-single-notes",
                "Two given notes in a row are not both written as one note: the fifth species "
                + "keeps moving, and a pair of undivided notes is first species, not fifth.",
                c => c.Previous.Count > 0 && c.Previous[^1] == GivenNoteRhythm.SingleNote
                    ? new[] { GivenNoteRhythm.SingleNote }
                    : Array.Empty<GivenNoteRhythm>()),

            new("fastest-value-sparingly",
                "The fastest value is used sparingly: it does not run over more than "
                + $"{MaxConsecutiveFastest} given notes in a row. [DESIGNER] the count is a draft.",
                c => c.Previous.Count >= MaxConsecutiveFastest
                     && c.Previous.Skip(c.Previous.Count - MaxConsecutiveFastest)
                          .All(s => s == GivenNoteRhythm.FourNotes)
                    ? new[] { GivenNoteRhythm.FourNotes }
                    : Array.Empty<GivenNoteRhythm>()),

            new("tie-must-resolve-onward",
                "A tie is not written where nothing follows it to resolve onto.",
                c => c.GivenIndex >= c.GivenCount - 1
                    ? new[] { GivenNoteRhythm.SuspensionAttack }
                    : Array.Empty<GivenNoteRhythm>()),
        };

        /// <summary>Every rule's name and doctrine, for the help page.</summary>
        public static IReadOnlyList<(string Name, string Doctrine)> RuleBook =>
            Rules.Select(r => (r.Name, r.Doctrine)).ToList();

        private readonly List<FloridRuleApplication> _applications = new();

        /// <summary>What each rule excluded, given note by given note, in the
        /// order it happened — the Inspector's raw material.</summary>
        public IReadOnlyList<FloridRuleApplication> Applications => _applications;

        // C54 note: the Fux pedagogical chooser deliberately IGNORES the slot
        // length — the treatise's rules are positional, and the ruling names
        // the style chooser as the mapping's home. The parameter exists only
        // to satisfy the shared interface. The same holds for the C85 run
        // parameters (lengths, phrase position, handoff gap) and the C89 run
        // intent: the treatise has no run statistics and no plan, so they
        // are accepted and unread.
        public GivenNoteRhythm Choose(
            int givenIndex, int givenCount, bool isPhraseLast, bool isPhrasePenultimate,
            IReadOnlyList<GivenNoteRhythm> previous, long seed,
            long? givenLengthChronons = null,
            IReadOnlyList<long?>? previousLengthChronons = null,
            double? phrasePosition = null,
            int? handoffGapSlots = null,
            double? runIntentScale = null)
        {
            var allowed = Survivors(
                givenIndex, givenCount, isPhraseLast, isPhrasePenultimate, previous,
                record: true);

            // The seed picks among what the rules left standing — the ONLY place
            // chance enters, and it never overrides a rule.
            return allowed[(int)(Pick(seed, givenIndex) % (ulong)allowed.Count)];
        }

        /// <summary>Ruling C27 Phase 2a: the rules become the FILTER on the
        /// engine's figure candidates; the survivors carry equal weight, so
        /// the engine's draw among them matches the seed pick above. Rule
        /// applications are NOT recorded here — the search re-asks this at
        /// every backtracking re-arrival, and the Inspector's record is the
        /// deciding form's.</summary>
        public IReadOnlyList<(GivenNoteRhythm Shape, int Weight)> WeightedShapes(
            int givenIndex, int givenCount, bool isPhraseLast, bool isPhrasePenultimate,
            IReadOnlyList<GivenNoteRhythm> previous,
            long? givenLengthChronons = null,
            IReadOnlyList<long?>? previousLengthChronons = null,
            double? phrasePosition = null,
            int? handoffGapSlots = null,
            double? runIntentScale = null)
            => Survivors(givenIndex, givenCount, isPhraseLast, isPhrasePenultimate, previous,
                    record: false)
                .Select(s => (s, 1)).ToList();

        private List<GivenNoteRhythm> Survivors(
            int givenIndex, int givenCount, bool isPhraseLast, bool isPhrasePenultimate,
            IReadOnlyList<GivenNoteRhythm> previous, bool record)
        {
            var context = new Context(givenIndex, givenCount, isPhraseLast, isPhrasePenultimate, previous);
            var allowed = new List<GivenNoteRhythm>(Palette);

            foreach (var rule in Rules)
            {
                var forbidden = rule.Forbids(context).ToList();
                if (forbidden.Count == 0) continue;

                var survivors = allowed.Where(s => !forbidden.Contains(s)).ToList();
                // A rule that would empty the palette is recorded and skipped:
                // the rules are a filter, never a way to leave the voice unable
                // to write. This can only happen where two rules disagree, and
                // saying so is better than silently preferring one.
                if (survivors.Count == 0)
                {
                    if (record)
                        _applications.Add(new FloridRuleApplication(
                            givenIndex, rule.Name + " (skipped: would leave nothing)", forbidden));
                    continue;
                }

                var actuallyExcluded = allowed.Where(s => forbidden.Contains(s)).ToList();
                if (record && actuallyExcluded.Count > 0)
                    _applications.Add(new FloridRuleApplication(givenIndex, rule.Name, actuallyExcluded));
                allowed = survivors;
            }
            return allowed;
        }

        /// <summary>SplitMix64 over (seed, given note) — the same pure form the
        /// engine's jitter uses, so the grid stays a function of the seed.</summary>
        private static ulong Pick(long seed, int givenIndex)
        {
            unchecked
            {
                ulong z = (ulong)seed
                    + 0x9E3779B97F4A7C15UL * (ulong)(givenIndex + 1)
                    + 0xD1B54A32D192ED03UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
    }
}
