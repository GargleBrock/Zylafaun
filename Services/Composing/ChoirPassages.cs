using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// Which notes of a chant the added voices of early organum, or the drone, are heard with
    /// (rulings C216 and C218). The phrases and the verses are read from the chant's own recipe: its
    /// notes alone do not tell them, since in Pseudo-metric a rest as long as the one between two
    /// phrases also stands inside a phrase.
    /// </summary>
    public static class ChoirPassages
    {
        /// <summary>The chant divided between the two choirs.</summary>
        /// <param name="Notes">For each note of <see cref="MultiVoiceComposer.ReadCfEvents"/>, in the order
        /// of time, whether the added voices sing with it. Null = with all of them.</param>
        /// <param name="Where">The same in words, for the piece's report; empty for the whole chant.</param>
        /// <param name="Refusal">Why this chant cannot be divided so; null where it can.</param>
        public sealed record Division(IReadOnlyList<bool>? Notes, string Where, string? Refusal = null);

        /// <summary>Divides a chant.</summary>
        /// <param name="chant">The chant, with its recipe where it has one.</param>
        /// <param name="alternation">How.</param>
        /// <param name="phrases">The phrases of a melody without a recipe, where the caller knows them;
        /// null = they are told by its rests.</param>
        public static Division Of(MelodyAsset chant, ChoirAlternation alternation, IReadOnlyList<ChrononSpan>? phrases = null)
        {
            if (chant is null) throw new ArgumentNullException(nameof(chant));
            if (alternation == ChoirAlternation.Throughout) return new Division(null, string.Empty);
            var notes = MultiVoiceComposer.ReadCfEvents(chant).OrderBy(n => n.StartChronons).ToList();
            if (notes.Count == 0) return new Division(null, string.Empty);
            if (alternation == ChoirAlternation.VersesOnly)
                return SungBySoloists(chant, notes) is not { } soloists
                    ? new Division(null, string.Empty, $"The melody '{chant.ResourceNameId}' does not say which of its parts are verses.")
                    : InVerses(notes, soloists) is { } verses
                        ? new Division(verses, "in the soloists' verses")
                        : new Division(null, string.Empty, $"The melody '{chant.ResourceNameId}' has no verse between two parts for the choir.");
            return EveryOther(PhraseOfEach(chant, notes, phrases)) is { } others
                ? new Division(others, "in every other phrase")
                : new Division(null, string.Empty, $"The melody '{chant.ResourceNameId}' has fewer than three phrases, too few to alternate.");
        }

        /// <summary>
        /// The verses, as the Alleluia Justus ut palma of Ad organum faciendum (about 1100) has organum. A
        /// verse that opens or closes the piece gives up its first or last part to the chant alone.
        /// Null where nothing is left.
        /// </summary>
        /// <param name="chant">The whole chant, in the order of time.</param>
        /// <param name="soloists">For each of its notes, whether the soloists sing it.</param>
        public static IReadOnlyList<bool>? InVerses(IReadOnlyList<VoiceEvent> chant, IReadOnlyList<bool> soloists)
        {
            if (chant is null) throw new ArgumentNullException(nameof(chant));
            if (soloists is null) throw new ArgumentNullException(nameof(soloists));
            var sung = soloists.ToArray();
            var parts = EarlyOrganumWriter.Parts(chant);
            if (sung[0]) Array.Clear(sung, 0, parts[0].Count);
            if (sung[^1]) Array.Clear(sung, sung.Length - parts[^1].Count, parts[^1].Count);
            return sung.Contains(true) ? sung : null;
        }

        /// <summary>
        /// Every other phrase, the first and the last always the chant alone; where their number is even
        /// the two before the last are both sung with the added voices. Null for fewer than three.
        /// </summary>
        /// <param name="phraseOfEach">For each note of the chant, the number of its phrase, from 0.</param>
        public static IReadOnlyList<bool>? EveryOther(IReadOnlyList<int> phraseOfEach)
        {
            if (phraseOfEach is null) throw new ArgumentNullException(nameof(phraseOfEach));
            int last = phraseOfEach.Count == 0 ? 0 : phraseOfEach[^1];
            return last < 2 ? null
                : phraseOfEach.Select(p => p > 0 && p < last && (p % 2 == 1 || p == last - 1)).ToList();
        }

        private static IReadOnlyList<int> PhraseOfEach(
            MelodyAsset chant, IReadOnlyList<VoiceEvent> notes, IReadOnlyList<ChrononSpan>? phrases)
        {
            var spans = chant.Recipe is not null && chant.BarKind != SurfaceBarKind.Ametric
                ? PhraseSpanExtractor.Extract(chant).Select(leaf => leaf.Span).ToList()
                : phrases ?? CounterpointAgentApplication.PhrasesByRests(notes,
                    Math.Max(chant.TotalChronons, (ulong)notes.Max(n => n.StartChronons + n.LengthChronons)));
            return notes.Select(n => Math.Max(0, spans.Count(s => s.Start <= (ulong)n.StartChronons) - 1)).ToList();
        }

        /// <summary>
        /// For each note, whether the soloists sing it, as organum about 1100 divides a chant (ruling
        /// C216): the units that <see cref="ResponsorialSectionDerivation.SideOf"/> gives to the solo choir,
        /// the verses, but for the last word of each, which the choir sings. Null where the chant has no
        /// recipe, where it does not hold both groups, or where a note cannot be traced to its word.
        /// </summary>
        private static IReadOnlyList<bool>? SungBySoloists(MelodyAsset chant, IReadOnlyList<VoiceEvent> notes)
        {
            if (chant.Recipe?.Suite is not { } suite) return null;

            var soloists = new Dictionary<Guid, bool>();
            var groups = new HashSet<PerformingGroup>();
            Walk(suite);
            if (!groups.Contains(PerformingGroup.Choir) || !groups.Contains(PerformingGroup.SoloistChoir)) return null;

            var words = chant.Bars.OfType<ChannelBar_Voice>().SelectMany(b => b.Notes)
                .GroupBy(n => (long)n.AbsoluteStartTime)
                .ToDictionary(g => g.Key, g => g.First().ProgenitorLink?.SourceWordId);
            var sung = new List<bool>();
            foreach (var note in notes)
            {
                if (!words.TryGetValue(note.StartChronons, out var id) || !Guid.TryParse(id, out var word)
                    || !soloists.TryGetValue(word, out bool alone))
                    return null;
                sung.Add(alone);
            }
            return sung;

            void Walk(ChantTimelineNodeSnapshot node)
            {
                if (!Is(node, "Unit"))
                {
                    foreach (var child in node.Children) Walk(child);
                    return;
                }
                var side = node.PerformingGroupOverride
                    ?? (node.ChantLevelKind is { } kind ? ResponsorialSectionDerivation.SideOf(kind) : null);
                if (side is { } group) groups.Add(group);
                var ids = WordsOf(node).ToList();
                for (int i = 0; i < ids.Count; i++)
                    soloists[ids[i]] = side == PerformingGroup.SoloistChoir && i < ids.Count - 1;
            }
        }

        private static IEnumerable<Guid> WordsOf(ChantTimelineNodeSnapshot node) =>
            Is(node, "Word") && node.NodeId is Guid id
                ? new[] { id }
                : node.Children.SelectMany(WordsOf);

        private static bool Is(ChantTimelineNodeSnapshot node, string kind) =>
            string.Equals(node.Kind, kind, StringComparison.OrdinalIgnoreCase);
    }
}