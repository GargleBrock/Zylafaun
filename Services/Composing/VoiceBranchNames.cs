using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// D581 (2026-12-15, his words: "name the branches as the staves but they should carry the
    /// structural information, such as free voice, cantus voice; or fixed voice, when the agent
    /// is applied and has to work around existing material, as will be the usual case").
    /// Each voice's branch of a generated piece's tree takes the NAME of the staff the voice
    /// stands on (Soprano, Alto, Tenor, Bass, or the staff's own name in his score), and its
    /// ROLE says what the voice is in the structure: the composer's name for a composed voice
    /// ("Free voice 1 (above)", "Drone"), which the tree builder sets and which never changes,
    /// so the branch is found again by it however often it is named; the Cantus where it
    /// sounds; "Fixed voice" for a voice that stood in the score and that the agent wrote
    /// around.
    /// <para>D597 (2026-12-20): the Cantus itself is the tree's trunk
    /// (<see cref="CantusTrunk"/>) and keeps its own name; only the voices are named here. A
    /// voice composed in the Cantus's place is a free voice like the others. Its first
    /// amendment (2026-12-23): the name and the role of a voice made from the Cantus stand in
    /// the voice's record on the Cantus, and its phrases carry the name.</para>
    /// </summary>
    public static class VoiceBranchNames
    {
        /// <summary>The composer's name for the voice that fills the Cantus's place in the
        /// texture: the Cantus itself where it sounds (C159), else a voice composed there.</summary>
        public const string CantusVoice = "Cantus voice";

        /// <summary>The role of a voice composed in the Cantus's place (D597): the voice the
        /// others are counted from, above and below.</summary>
        public const string FreeVoiceInTheCantusPlace = "Free voice (in the Cantus's place)";

        /// <summary>A voice that stood in the score and that the agent wrote around.</summary>
        public const string FixedVoice = "Fixed voice";

        /// <summary>The given melody, sounding as the piece's cantus (the Studio's piece).</summary>
        public const string GivenMelodyAsCantus = "Cantus voice, the given melody";

        /// <summary>The given melody, standing in the score as it was (the agent applied over a span).</summary>
        public const string GivenMelodyStanding = "Fixed voice, the given melody";

        private static bool IsGivenMelody(string? role)
            => role is CantusVoice or GivenMelodyAsCantus or GivenMelodyStanding;

        /// <summary>The staff's name, or null where the channel has none.</summary>
        public static string? StaffName(Composition score, int channel)
            => score.GetChannelMetadata(channel)?.Name is { Length: > 0 } name ? name : null;

        /// <summary>The branch of a composed voice, found by the composer's name for it (its
        /// role). "Cantus voice" finds the voice in the Cantus's place, whichever it is.</summary>
        public static TreeVoice? BranchOfVoice(DeepStructureNode? root, string voiceName)
            => CantusTrunk.VoicesOf(root).FirstOrDefault(b => b.BranchIndex >= TwoSidedTreeBranches.ComposedSide
                && (string.Equals(b.Role, voiceName, StringComparison.Ordinal)
                    || (voiceName == CantusVoice && (IsGivenMelody(b.Role) || b.Role == FreeVoiceInTheCantusPlace))));

        /// <summary>The branch of the given melody, where it sounds; null where it does not.</summary>
        public static TreeVoice? BranchOfTheGivenMelody(DeepStructureNode? root)
            => CantusTrunk.VoicesOf(root).FirstOrDefault(b => IsGivenMelody(b.Role));

        /// <summary>Each composed voice's branch takes the name of the staff the voice was written on.</summary>
        public static void NameComposedVoices(
            DeepStructureNode? root, Composition score, IEnumerable<(string Voice, int Channel)> written)
        {
            if (root is null) return;
            foreach (var (voice, channel) in written)
                if (BranchOfVoice(root, voice) is { } branch && StaffName(score, channel) is { } staff)
                    branch.Name = staff;
        }

        /// <summary>The given melody's branch takes the name of the staff it sounds on, and
        /// <paramref name="role"/> says how it stands there.</summary>
        public static void NameGivenMelody(DeepStructureNode? root, Composition score, int channel, string role)
        {
            if (BranchOfTheGivenMelody(root) is not { } branch || StaffName(score, channel) is not { } staff) return;
            branch.Name = staff;
            branch.Role = role;
        }

        /// <summary>
        /// The melody standing in the span the agent was applied over, as the Cantus: its
        /// branch takes its staff's name and the role "Fixed voice, the given melody". Where
        /// the piece's voices were generated from it with another voice in its place, the
        /// melody has no branch yet and gets one, from <paramref name="events"/> (its notes,
        /// counted from the span's start). Its phrases stand on the sections of the Cantus,
        /// which it is (D597 first amendment).
        /// </summary>
        public static void NameStandingMelody(
            DeepStructureNode? root, Composition score, int channel, IReadOnlyList<VoiceEvent> events)
        {
            if (root is null || StaffName(score, channel) is not { } staff) return;
            if (BranchOfTheGivenMelody(root) is null && events.Count > 0)
                TwoSidedTreeBuilder.AddTheSoundingCantus(root, staff, GivenMelodyStanding, events);
            else
                NameGivenMelody(root, score, channel, GivenMelodyStanding);
        }

        /// <summary>
        /// A voice that stood in the score over the span and that the agent wrote around gets a
        /// branch of its own, named after its staff, the role "Fixed voice", its phrases told by
        /// its rests as a melody read from the score is. Its times are counted from the span's
        /// start, as the tree's are. A staff that already has such a branch is left as it is.
        /// It grows from the root: it was not generated from the Cantus (D597).
        /// </summary>
        public static void AddFixedVoice(
            DeepStructureNode? root, string staff, IReadOnlyList<VoiceEvent> events, ulong extent)
        {
            if (root is null || events.Count == 0) return;
            if (CantusTrunk.VoicesOf(root).Any(b => string.Equals(b.Role, FixedVoice, StringComparison.Ordinal)
                                                    && string.Equals(b.Name, staff, StringComparison.Ordinal)))
                return;
            TwoSidedTreeBuilder.AddFixedVoice(root, staff, FixedVoice, PhrasesOf(events, extent));
        }

        /// <summary>The notes of a voice read from the score, in phrases told by its rests.</summary>
        private static IReadOnlyList<IReadOnlyList<VoiceEvent>> PhrasesOf(IReadOnlyList<VoiceEvent> events, ulong extent)
        {
            var ordered = events.OrderBy(e => e.StartChronons).ToList();
            var starts = CounterpointAgentApplication.PhrasesByRests(ordered, extent)
                .Select(s => s.Start).OrderBy(s => s).ToList();
            var phrases = Enumerable.Range(0, Math.Max(1, starts.Count)).Select(_ => new List<VoiceEvent>()).ToList();
            foreach (var e in ordered)
            {
                ulong at = (ulong)Math.Max(0L, e.StartChronons);
                int index = 0;
                for (int i = 0; i < starts.Count; i++)
                    if (starts[i] <= at) index = i;
                phrases[index].Add(e);
            }
            return phrases.Where(p => p.Count > 0).Select(p => (IReadOnlyList<VoiceEvent>)p).ToList();
        }
    }
}
