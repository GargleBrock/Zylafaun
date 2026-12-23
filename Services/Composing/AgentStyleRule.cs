using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Styles;
using Zylafaun.Views.Controls;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// An agent writes only where the music stands in the agent's own style (his rule 2026-12-23,
    /// "An agent cannot be applied to passages that don't match its style"; D599 first amendment).
    /// Judged on the staves the agent is given to write on, over the whole span; a staff it only
    /// hears, the given melody's among them, may stand in another style.
    /// <para>
    /// Two names are one style when both read the same settings in the style library: Palestrina and
    /// the Roman school. Late Renaissance polyphony is a collection of styles, not a style (his words
    /// 2026-12-23): Palestrina and Lassus in it are two, and an agent of the one is refused where the
    /// other stands. Every agent saved under the collection's name was made as Palestrina's, whose
    /// settings it reads, Lassus's being saved under his own (C155 ninth and tenth amendments), so its
    /// style is Palestrina. A modal idiom given no style, or the collection's name, in a piece begun
    /// before a style was asked for, names nothing to compare: there the agent is not refused.
    /// </para>
    /// </summary>
    public static class AgentStyleRule
    {
        /// <summary>The style an agent writes in, never a collection's name; null when it was saved with none.</summary>
        public static string? StyleOf(CounterpointStyleAgentDefinition agent) =>
            string.IsNullOrWhiteSpace(agent.StyleLabel) ? null : SettingsRead(agent.StyleLabel, agent.StyleYear);

        /// <summary>True when the agent may write where that style stands.</summary>
        public static bool Matches(CounterpointStyleAgentDefinition agent, IdiomIdRecord style)
        {
            if (!IdiomSpecControl.IsFullySpecified(style)) return true;
            string? name = IdiomSpecControl.StyleOf(style);
            return name is null || (StyleOf(agent) is { } own
                && (agent.StyleLabel!.Trim() == name || own == SettingsRead(name, null)));
        }

        /// <summary>The style whose settings the name reads in the style library, and the generation the
        /// Franco-Flemish name stands for in its year; the name itself where the library holds no settings.</summary>
        private static string SettingsRead(string label, int? year)
        {
            string name = StyleSettingsPresets.ShippedFor(label, year)?.StyleLabel ?? label.Trim();
            return StyleLibrary.Current.SettingsOwnerOf(name) ?? name;
        }

        /// <summary>
        /// Why the agent cannot be applied over the span on those staves, in plain words; null when it
        /// can. With no staves named (each voice then gets a new staff) the composition's starting style is judged.
        /// </summary>
        public static string? Refusal(Composition score, ChrononSpan span, CounterpointStyleAgentDefinition agent, IReadOnlyList<int>? staves)
        {
            if (SketchStyles.Starting(score.Idioms) is not { } starting) return null;
            ulong end = span.Start + span.Duration;
            var other = new List<(IdiomIdRecord Style, int First, int Last, int? Staff)>();
            if (staves is null)
            {
                if (!Matches(agent, starting)) other.Add((starting, 0, 0, null));
            }
            else
                foreach (int staff in staves)
                {
                    var stand = ScoreStyles.Of(score, staff);
                    for (int i = 0; i < stand.Count; i++)
                    {
                        ulong from = Math.Max(stand[i].At, span.Start);
                        ulong until = Math.Min(i + 1 < stand.Count ? stand[i + 1].At : end, end);
                        if (from < until && !Matches(agent, stand[i].Style))
                            other.Add((stand[i].Style, KeyChangePoints.MeasureNumberAt(score, from),
                                KeyChangePoints.MeasureNumberAt(score, until - 1), staff));
                    }
                }
            if (other.Count == 0) return null;

            string agents = StyleOf(agent) is { } own ? $"This agent's style is {own}." : "This agent was saved without a style.";
            // One style in the whole piece, or the same one over the span on every staff: said once.
            int first = KeyChangePoints.MeasureNumberAt(score, span.Start), last = KeyChangePoints.MeasureNumberAt(score, end - 1);
            bool everywhere = staves is null || (other.Count == staves.Count && other.All(o => ReferenceEquals(o.Style, other[0].Style)
                && o.First == first && o.Last == last));
            var where = everywhere
                ? [$"The span's style is {Name(other[0].Style)}."]
                : other.Take(3).Select(o => $"The staff '{StaffName(score, o.Staff!.Value)}' is in the style {Name(o.Style)} "
                    + (o.First == o.Last ? $"in measure {o.First}." : $"in measures {o.First} to {o.Last}."))
                    .Concat(other.Count > 3 ? [$"There are {other.Count - 3} more such places."] : []).ToList();
            return $"An agent can be applied only to a passage in its own style. {agents} {string.Join(" ", where)}";

            string Name(IdiomIdRecord style) => ScoreStyles.NameOf(style, score.Idioms);
        }

        private static string StaffName(Composition score, int staff) =>
            score.GetChannelMetadata(staff)?.Name is { Length: > 0 } name ? name : $"Channel {staff}";
    }
}
