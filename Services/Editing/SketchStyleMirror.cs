using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// The Sketch's styles and the score's are one truth, as its keys, time signatures and tempos are
    /// (<see cref="SketchKeyMirror"/>, <see cref="SketchTimeTempoMirror"/>; D599 first amendment). The
    /// score's style changes are that truth; a level's styles in the Sketch are a view of what its
    /// voices stand in at its first bar, and an editor of them.
    /// <para>
    /// <see cref="ToScore"/>: Sketch to score, for the sections whose style an edit of the Sketch
    /// changed: from the section's first bar to the change of style inside it, or to its end. A change
    /// inside a section is never taken out by the Sketch.
    /// <see cref="FromScore"/>: score to Sketch. Only the sections the score puts in another style
    /// than the Sketch says are changed, so a style set in the score over the first section stays that
    /// section's; where every section inside a level then stands in one style, the level itself takes
    /// it. A style begun inside a section stays in the score alone.
    /// </para>
    /// Runs with no window (D78).
    /// </summary>
    public static class SketchStyleMirror
    {
        /// <summary>What the Sketch said of every section's staves, to be compared with after an edit.</summary>
        public sealed class SketchStylesStood
        {
            /// <summary>By the section's id (empty for the undivided composition): each staff's style ID.</summary>
            internal Dictionary<string, Dictionary<int, int>> Leaves { get; } = new(StringComparer.Ordinal);
        }

        /// <summary>What the Sketch now says of every section's staves; null while the composition has fewer
        /// than two styles.</summary>
        public static SketchStylesStood? Take(Composition composition)
        {
            if (composition.SketchForm is not { } form || composition.Idioms.AssignedCount < 2) return null;
            var stood = new SketchStylesStood();
            var channels = ScoreStyles.VoiceChannels(composition);
            foreach (var leaf in SketchLeaves.Of(form))
                stood.Leaves[leaf?.Id ?? ""] = channels.ToDictionary(c => c,
                    c => SketchStyles.Of(form, leaf, ScoreStyles.VoiceOf(composition, c), composition.Idioms)!.Id);
            return stood;
        }

        /// <summary>
        /// Writes into the score what an edit of the Sketch changed since <paramref name="stood"/> was
        /// taken: a staff whose style in a section is another now, or that is new, stands in it from the
        /// section's first bar. In a section new to the Sketch the staves no voice of the Sketch made
        /// keep the style they stand in. Returns the number of stretches written.
        /// </summary>
        public static int ToScore(Composition composition, SketchStylesStood? stood)
        {
            if (stood is null || composition.SketchForm is not { } form || composition.Idioms.AssignedCount < 2) return 0;
            int written = 0;
            foreach (var (leaf, first, last) in SketchLeafBars.Spans(composition, form))
            {
                bool held = stood.Leaves.TryGetValue(leaf?.Id ?? "", out var before);
                ulong from = composition.Measures[first - 1].StartTime, end = composition.Measures[last - 1].EndTime;
                foreach (int channel in ScoreStyles.VoiceChannels(composition))
                {
                    int? voice = ScoreStyles.VoiceOf(composition, channel);
                    if (!held && voice is null) continue;
                    int now = SketchStyles.Of(form, leaf, voice, composition.Idioms)!.Id;
                    if (held && before!.TryGetValue(channel, out int was) && was == now) continue;
                    ulong? inside = StyleChanges.NextOwn(composition, channel, from) is ulong next && next < end ? next : null;
                    if (StyleChanges.Write(composition, channel, now, from, inside ?? end, keepChangeAtEnd: inside.HasValue)) written++;
                }
            }
            if (written > 0) composition.NoteMarkersChanged();
            return written;
        }

        /// <summary>
        /// Reads the levels' styles from the score and returns the levels whose own changed. With
        /// <paramref name="apply"/> false nothing is changed, and the list says what would be.
        /// </summary>
        public static IReadOnlyList<SketchSettingRead> FromScore(Composition composition, bool apply = true)
        {
            var read = new List<SketchSettingRead>();
            var styles = composition.Idioms;
            if (composition.SketchForm is not { } form || styles.AssignedCount < 2 || composition.Measures.Count == 0) return read;

            // What the score says of each section, and which sections the Sketch says otherwise of.
            var firstBars = SketchLeafBars.Spans(composition, form).ToDictionary(s => s.Leaf?.Id ?? "", s => s.First, StringComparer.Ordinal);
            var wanted = new Dictionary<string, SketchStyleSetting>(StringComparer.Ordinal);
            var differing = new HashSet<string>(StringComparer.Ordinal);
            foreach (var leaf in SketchLeaves.Of(form))
            {
                string id = leaf?.Id ?? "";
                var now = SketchStyles.At(form, leaf, styles)!.Value.Value;
                wanted[id] = firstBars.TryGetValue(id, out int first) ? InTheScore(composition, form, leaf, now, first) : now;
                if (!SketchStyleSetting.Same(wanted[id], now)) differing.Add(id);
            }
            if (differing.Count == 0) return read;
            Read(null, SketchStyles.Inherited(form, null, styles)!.Value.Value);
            return read;

            void Read(FormTimelineMember? level, SketchStyleSetting followed)
            {
                var leaves = LeavesOf(level).ToList();
                if (!leaves.Any(differing.Contains)) return;
                var set = level is null ? form.Style : level.Style;
                var own = set != null && SketchStyles.IsDefined(set.Style, styles) ? set : null;
                var one = wanted[leaves[0]];
                if (!leaves.All(l => SketchStyleSetting.Same(wanted[l], one)))
                {
                    foreach (var inside in ChildrenOf(level))
                        Read(inside, own ?? followed);
                    return;
                }
                // One style over the whole level: the level's own, unless it follows it already.
                if (!SketchStyleSetting.Same(own, one))
                    Set(level, SketchStyleSetting.Same(one, followed) ? null : one.Copy());
                foreach (var inside in MembersInside(level))
                    if (inside.Style != null && !SketchStyleSetting.Same(inside.Style, one)) Set(inside, null);
            }

            void Set(FormTimelineMember? level, SketchStyleSetting? setting)
            {
                if (SketchStyleSetting.Same(level is null ? form.Style : level.Style, setting)) return;
                read.Add(new SketchSettingRead(level, Time: false, Tempo: false, Style: true));
                if (!apply) return;
                if (level is null) form.Style = setting;
                else level.Style = setting;
            }

            IEnumerable<FormTimelineMember> ChildrenOf(FormTimelineMember? level)
            {
                if (level is null) return form.Members;
                if (SketchFormOperations.ChildrenOf(level) is { } children) return children;
                return [];
            }

            IEnumerable<string> LeavesOf(FormTimelineMember? level) =>
                level is null ? SketchLeaves.Of(form).Select(l => l?.Id ?? "")
                : SketchLeaves.IsLeaf(level) ? [level.Id]
                : MembersInside(level).Where(SketchLeaves.IsLeaf).Select(m => m.Id);

            IEnumerable<FormTimelineMember> MembersInside(FormTimelineMember? level)
            {
                foreach (var inside in ChildrenOf(level))
                {
                    yield return inside;
                    foreach (var deeper in MembersInside(inside)) yield return deeper;
                }
            }
        }

        /// <summary>
        /// A section's styles as its voices stand in the score at its first bar: <paramref name="now"/>
        /// itself while it says the same of each. The level's style is the one they all stand in; else
        /// the one it has, while one of them stands in it; else the one most stand in; the other voices
        /// are named with theirs. The staves no voice of the Sketch made are asked only where the
        /// section has no other.
        /// </summary>
        private static SketchStyleSetting InTheScore(Composition composition, FormDefinition form, FormTimelineMember? leaf,
            SketchStyleSetting now, int firstBar)
        {
            var styles = composition.Idioms;
            ulong at = composition.Measures[firstBar - 1].StartTime;
            var ids = SketchStaves.At(form, leaf).Ids.ToHashSet();
            var all = ScoreStyles.VoiceChannels(composition).Select(c => (Channel: c, Voice: ScoreStyles.VoiceOf(composition, c))).ToList();
            var asked = all.Where(c => c.Voice is int v && ids.Contains(v)).ToList();
            if (asked.Count == 0) asked = all.Where(c => c.Voice is null).ToList();
            var stand = asked.Select(c => (c.Voice, Style: ScoreStyles.InForce(composition, c.Channel, at)!.Id)).ToList();
            if (stand.All(s => s.Style == SketchStyles.Of(now, s.Voice, styles))) return now;

            var each = stand.GroupBy(s => s.Style).OrderByDescending(g => g.Count()).Select(g => g.Key).ToList();
            var setting = new SketchStyleSetting { Style = each.Count > 1 && each.Contains(now.Style) ? now.Style : each[0] };
            var named = stand.Where(s => s.Voice.HasValue).ToDictionary(s => s.Voice!.Value, s => s.Style);
            foreach (var (voice, style) in named.Concat(now.Voices.Where(v => !named.ContainsKey(v.Key))))
                if (style != setting.Style) setting.Voices[voice] = style;
            return setting;
        }
    }
}
