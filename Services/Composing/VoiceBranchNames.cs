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
    /// ("Free voice 1 (above)", "Cantus voice", "Drone"), which the tree builder sets and which
    /// never changes, so the branch is found again by it however often it is named; the given
    /// melody's place where it sounds; "Fixed voice" for a voice that stood in the score and
    /// that the agent wrote around.
    /// </summary>
    public static class VoiceBranchNames
    {
        /// <summary>The given melody's side as built: the melody the piece was planned from.</summary>
        public const string GivenMelody = "Given melody";

        /// <summary>The voice composed in the cantus's place, or the chant sounding there (C159).</summary>
        public const string CantusVoice = "Cantus voice";

        /// <summary>A voice that stood in the score and that the agent wrote around.</summary>
        public const string FixedVoice = "Fixed voice";

        /// <summary>The given melody, sounding as the piece's cantus (the Studio's piece).</summary>
        public const string GivenMelodyAsCantus = "Cantus voice, the given melody";

        /// <summary>The given melody, standing in the score as it was (the agent applied over a span).</summary>
        public const string GivenMelodyStanding = "Fixed voice, the given melody";

        /// <summary>The staff's name, or null where the channel has none.</summary>
        public static string? StaffName(Composition score, int channel)
            => score.GetChannelMetadata(channel)?.Name is { Length: > 0 } name ? name : null;

        /// <summary>The branch of a composed voice, found by the composer's name for it (its role).</summary>
        public static DeepStructureNode? BranchOfVoice(DeepStructureNode? root, string voiceName)
            => root?.Children.FirstOrDefault(b => b.BranchIndex >= TwoSidedTreeBranches.ComposedSide
                                                  && string.Equals(b.Role, voiceName, StringComparison.Ordinal));

        /// <summary>Each composed voice's branch takes the name of the staff the voice was written on.</summary>
        public static void NameComposedVoices(
            DeepStructureNode? root, Composition score, IEnumerable<(string Voice, int Channel)> written)
        {
            if (root is null) return;
            foreach (var (voice, channel) in written)
                if (BranchOfVoice(root, voice) is { } branch && StaffName(score, channel) is { } staff)
                    branch.Name = staff;
        }

        /// <summary>The given melody's side takes the name of the staff it sounds on, and
        /// <paramref name="role"/> says how it stands there.</summary>
        public static void NameGivenMelody(DeepStructureNode? root, Composition score, int channel, string role)
        {
            var side = root?.Children.FirstOrDefault(b => b.BranchIndex == TwoSidedTreeBranches.CantusFirmusSide);
            if (side is null || StaffName(score, channel) is not { } staff) return;
            side.Name = staff;
            side.Role = role;
        }

        /// <summary>
        /// The melody standing in the span the agent was applied over, as the cantus. Where it
        /// sounds as the piece's cantus voice (By length pitch together, C159 and C168), the
        /// branch holding its notes is that voice's: it takes the staff's name and the role
        /// "Fixed voice, the given melody", and the given melody's side, the plan's source,
        /// is named "Given melody" so that no two branches carry one staff's name. Otherwise
        /// the given melody's side itself takes the staff's name and that role.
        /// </summary>
        public static void NameStandingMelody(DeepStructureNode? root, Composition score, int channel, bool soundsAsCantusVoice)
        {
            if (root is null || StaffName(score, channel) is not { } staff) return;
            var side = root.Children.FirstOrDefault(b => b.BranchIndex == TwoSidedTreeBranches.CantusFirmusSide);
            if (soundsAsCantusVoice && BranchOfVoice(root, CantusVoice) is { } sounding)
            {
                sounding.Name = staff;
                sounding.Role = GivenMelodyStanding;
                if (side is not null) side.Name = GivenMelody;
                return;
            }
            NameGivenMelody(root, score, channel, GivenMelodyStanding);
        }

        /// <summary>
        /// A voice that stood in the score over the span and that the agent wrote around gets a
        /// branch of its own, named after its staff, the role "Fixed voice", its phrases told by
        /// its rests as a melody read from the score is. Its times are counted from the span's
        /// start, as the tree's are. A staff that already has such a branch is left as it is.
        /// </summary>
        public static void AddFixedVoice(
            DeepStructureNode? root, string staff, IReadOnlyList<VoiceEvent> events, ulong extent)
        {
            if (root is null || events.Count == 0) return;
            if (root.Children.Any(b => string.Equals(b.Role, FixedVoice, StringComparison.Ordinal)
                                       && string.Equals(b.Name, staff, StringComparison.Ordinal)))
                return;
            var ordered = events.OrderBy(e => e.StartChronons).ToList();
            var spans = CounterpointAgentApplication.PhrasesByRests(ordered, extent);
            var phrases = new List<List<VoiceEvent>>();
            foreach (var span in spans.OrderBy(s => s.Start))
                phrases.Add(new List<VoiceEvent>());
            if (phrases.Count == 0) phrases.Add(new List<VoiceEvent>());
            var starts = spans.OrderBy(s => s.Start).Select(s => s.Start).ToList();
            foreach (var e in ordered)
            {
                ulong at = (ulong)Math.Max(0L, e.StartChronons);
                int index = 0;
                for (int i = 0; i < starts.Count; i++)
                    if (starts[i] <= at) index = i;
                phrases[index].Add(e);
            }
            TwoSidedTreeBuilder.AddVoiceBranch(root, staff, FixedVoice,
                phrases.Where(p => p.Count > 0).Select(p => (IReadOnlyList<VoiceEvent>)p).ToList());
        }
    }
}
