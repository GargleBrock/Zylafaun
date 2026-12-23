using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// One stretch of the score a style stands over (D599). <see cref="Span"/> null = the whole
    /// piece; <see cref="Channels"/> null = every voice, else the channel indexes standing in it. A
    /// style changed inside a measure leaves that measure in both stretches.
    /// </summary>
    public sealed record StyleStretch(IdiomIdRecord Style, ChrononSpan? Span, int FirstMeasure, int LastMeasure,
        IReadOnlyList<int>? Channels);

    /// <summary>One of the composition's styles as a drop list offers it.</summary>
    public sealed record StyleChoice(int Id, string Name)
    {
        public override string ToString() => Name;
    }

    /// <summary>What every block of a sketch shows for its style, <see cref="ScoreStyles.Shown"/>;
    /// null and empty while the composition has fewer than two styles.</summary>
    public sealed record SketchStylesShown(SketchSettingShown? Composition,
        IReadOnlyDictionary<FormTimelineMember, SketchSettingShown> Members)
    {
        /// <summary>True when every block would be drawn with the same style in the same color.</summary>
        public bool SameAs(SketchStylesShown? other) =>
            other != null && Equals(Composition, other.Composition) && Members.Count == other.Members.Count
            && Members.All(m => other.Members.TryGetValue(m.Key, out var shown) && shown == m.Value);
    }

    /// <summary>
    /// The styles standing in the score (D599 first amendment, his words 2026-12-23: "Styles can be
    /// changed at any point in the score, just as time signatures and key signatures can"). A staff
    /// stands in the composition's starting style (<see cref="SketchStyles.Starting"/>) until its
    /// first style change (<see cref="ZyStyleChange"/>), and in each change's style until the next.
    /// A style is one of those defined in Composition Initialization, named by its ID; a change
    /// naming an ID that holds none is passed over.
    /// </summary>
    public static class ScoreStyles
    {
        /// <summary>The channels whose events are notes, in the score's order.</summary>
        public static IReadOnlyList<int> VoiceChannels(Composition composition) =>
            composition.GetSurfaceChannelsByScoreOrder().Where(Midi.StaffMidiNumbers.IsVoice)
                .Select(c => c.ChannelIndex).ToList();

        // ------------------------------------------------------------------ one staff

        /// <summary>The style a staff stands in at a time; null when the composition has none.</summary>
        public static IdiomIdRecord? InForce(Composition? composition, int channel, ulong at)
        {
            if (composition is null) return null;
            var styles = composition.Idioms;
            // With one style there is nothing to look up: it stands everywhere.
            if (styles.AssignedCount < 2) return SketchStyles.Starting(styles);
            for (int i = BarIndexAt(composition.Measures, at); i >= 0; i--)
            {
                if (composition.Measures[i].GetChannelBar(channel) is not { } bar) continue;
                ZyStyleChange? latest = null;
                foreach (var evt in bar.Events)
                    if (evt is ZyStyleChange change && Counts(change, styles) && change.AbsoluteStartTime <= at
                        && (latest is null || change.AbsoluteStartTime >= latest.AbsoluteStartTime))
                        latest = change;
                if (latest != null) return styles[latest.StyleId];
            }
            return SketchStyles.Starting(styles);
        }

        /// <summary>
        /// The styles a staff stands in, one after the other, each with the time it begins; the first
        /// begins at the start of the piece. A change naming the style already standing is none.
        /// </summary>
        public static IReadOnlyList<(ulong At, IdiomIdRecord Style)> Of(Composition composition, int channel)
        {
            var styles = composition.Idioms;
            var stand = new List<(ulong At, IdiomIdRecord Style)>();
            if (SketchStyles.Starting(styles) is not { } starting) return stand;
            stand.Add((0UL, starting));
            if (styles.AssignedCount < 2) return stand;
            foreach (var change in ChangesOn(composition, channel).Where(c => Counts(c, styles)))
            {
                var style = styles[change.StyleId];
                if (stand[^1].At == change.AbsoluteStartTime) stand.RemoveAt(stand.Count - 1);
                if (stand.Count == 0 || !ReferenceEquals(stand[^1].Style, style)) stand.Add((change.AbsoluteStartTime, style));
            }
            return stand;
        }

        /// <summary>The staff's own style changes in the order of time.</summary>
        internal static IEnumerable<ZyStyleChange> ChangesOn(Composition composition, int channel) =>
            composition.Measures.Select(m => m.GetChannelBar(channel)).OfType<ChannelBar>()
                .SelectMany(bar => bar.Events.OfType<ZyStyleChange>())
                .Where(c => c.Origin == ChronOrigin.Authored)
                .OrderBy(c => c.AbsoluteStartTime);

        private static bool Counts(ZyStyleChange change, CompositionIdiomSet styles) =>
            change.Origin == ChronOrigin.Authored && SketchStyles.IsDefined(change.StyleId, styles);

        /// <summary>The first time after <paramref name="at"/> at which the staff stands in another
        /// style; null when the one there stands to the end of the piece.</summary>
        public static ulong? NextChange(Composition composition, int channel, ulong at) =>
            Of(composition, channel).Where(s => s.At > at).Select(s => (ulong?)s.At).FirstOrDefault();

        /// <summary>
        /// The first and the last measure the style standing at the time stands in. A change inside a
        /// measure leaves that measure in both styles: it is the last of the one and the first of the other.
        /// </summary>
        public static (int First, int Last) RunAround(Composition composition, int channel, ulong at)
        {
            ulong from = Of(composition, channel).Where(s => s.At <= at).Select(s => s.At).DefaultIfEmpty(0UL).Last();
            int last = NextChange(composition, channel, at) is ulong next
                ? BarIndexAt(composition.Measures, next - 1) + 1
                : Math.Max(1, composition.Measures.Count);
            return (BarIndexAt(composition.Measures, from) + 1, last);
        }

        /// <summary>
        /// When the style a staff stands in at a time began to stand there; null when it stands
        /// over the whole piece, or when the composition has none.
        /// </summary>
        public static ulong? BeganAt(Composition composition, int channel, ulong at)
        {
            var stand = Of(composition, channel);
            return stand.Count < 2 ? null : stand.Last(s => s.At <= at).At;
        }

        // ------------------------------------------------------------------ the whole score

        /// <summary>
        /// The staves standing, at a time, in the style a voice added there would stand in: its
        /// level's in the Sketch. Null (every staff) while the composition has fewer than two styles.
        /// </summary>
        public static IReadOnlyList<int>? ChannelsInTheLevelsStyle(Composition composition, ulong at)
        {
            if (composition.Idioms.AssignedCount < 2) return null;
            var form = composition.SketchForm;
            var member = form.Members.Count == 0 || composition.Measures.Count == 0 ? null
                : SketchLeaves.FindById(form, composition.Measures[BarIndexAt(composition.Measures, at)].SketchLeafId);
            var level = SketchStyles.Of(form, member, null, composition.Idioms);
            return VoiceChannels(composition).Where(c => ReferenceEquals(InForce(composition, c, at), level)).ToList();
        }

        /// <summary>
        /// Where every style stands over the score, in one line of text: two equal lines mean that
        /// no note's style differs. Empty while there are fewer than two styles.
        /// </summary>
        public static string Standing(Composition? composition) =>
            composition is null || composition.Idioms.AssignedCount < 2 ? string.Empty
            : string.Join("; ", Stretches(composition).Select(s => $"{s.Style.IdLetter} {s.FirstMeasure}-{s.LastMeasure}"
                + (s.Span is { } span ? $" ({span.Start}+{span.Duration})" : "")
                + (s.Channels is null ? "" : " in " + string.Join(",", s.Channels))));

        /// <summary>
        /// Where each style stands, in the score's order; a style that stands nowhere is absent. One
        /// entry with no span and no channels when one style stands over everything. A score with no
        /// staff yet is read from the Sketch's levels.
        /// </summary>
        public static IReadOnlyList<StyleStretch> Stretches(Composition composition)
        {
            var stretches = new List<StyleStretch>();
            if (SketchStyles.Starting(composition.Idioms) is not { } starting) return stretches;
            int bars = composition.Measures.Count;
            var channels = VoiceChannels(composition);
            var here = composition.Idioms.AssignedCount < 2 || bars == 0 ? [(0UL, [(starting, null)])]
                : channels.Count > 0 ? OverTheStaves(composition, channels)
                : OverTheSketch(composition);

            if (here.SelectMany(h => h.Groups).Select(g => g.Style).Distinct().Count() == 1)
            {
                stretches.Add(new StyleStretch(here[0].Groups[0].Style, null, 1, bars, null));
                return stretches;
            }

            ulong end = composition.Measures[^1].EndTime;
            for (int i = 0; i < here.Count; i++)
            {
                ulong until = i + 1 < here.Count ? here[i + 1].At : end;
                foreach (var (style, on) in here[i].Groups)
                {
                    // Joined with the stretch before it when nothing changes for its voices.
                    int before = stretches.FindIndex(s => ReferenceEquals(s.Style, style)
                        && s.Span!.Value.Start + s.Span.Value.Duration == here[i].At && Same(s.Channels, on));
                    ulong from = before >= 0 ? stretches[before].Span!.Value.Start : here[i].At;
                    var joined = new StyleStretch(style, new ChrononSpan(from, until - from),
                        BarIndexAt(composition.Measures, from) + 1, BarIndexAt(composition.Measures, until - 1) + 1, on);
                    if (before >= 0) stretches[before] = joined;
                    else stretches.Add(joined);
                }
            }
            return stretches;
        }

        /// <summary>Every time a staff changes style, with the styles from there on, each with its
        /// staves; null staves where all stand in one.</summary>
        private static List<(ulong At, List<(IdiomIdRecord Style, IReadOnlyList<int>? Channels)> Groups)> OverTheStaves(
            Composition composition, IReadOnlyList<int> channels)
        {
            var stand = channels.Select(c => (Channel: c, Styles: Of(composition, c))).ToList();
            return stand.SelectMany(s => s.Styles.Select(x => x.At)).Distinct().OrderBy(t => t)
                .Select(at =>
                {
                    var groups = stand.GroupBy(s => s.Styles.Last(x => x.At <= at).Style, s => s.Channel)
                        .Select(g => (g.Key, (IReadOnlyList<int>?)g.ToList())).ToList();
                    return (at, groups.Count > 1 ? groups : [(groups[0].Key, null)]);
                }).ToList();
        }

        /// <summary>The same for a score with no staff: each leaf of the Sketch in its level's style.</summary>
        private static List<(ulong At, List<(IdiomIdRecord Style, IReadOnlyList<int>? Channels)> Groups)> OverTheSketch(Composition composition) =>
            SketchLeafBars.Spans(composition, composition.SketchForm)
                .Select(s => (composition.Measures[s.First - 1].StartTime,
                    new List<(IdiomIdRecord Style, IReadOnlyList<int>? Channels)>
                    {
                        (SketchStyles.Of(composition.SketchForm, s.Leaf, null, composition.Idioms)!, null)
                    })).ToList();

        private static bool Same(IReadOnlyList<int>? a, IReadOnlyList<int>? b) =>
            a is null || b is null ? a is null && b is null : a.SequenceEqual(b);

        // ------------------------------------------------------------------ what the Sketch's blocks show

        /// <summary>
        /// The style every block shows, by its name, several joined by " + " where the voices stand in
        /// different ones, and whether it begins there: gold where it does, white where it carries
        /// over from the bar before, as the keys do (D487 fourth amendment). Read from the score at
        /// the block's first bar; a level whose voices have no staff, or that holds no bar yet, shows
        /// what it is set to in the Sketch. Nothing while the composition has fewer than two styles.
        /// </summary>
        public static SketchStylesShown Shown(Composition? composition, FormDefinition form)
        {
            var shown = new Dictionary<FormTimelineMember, SketchSettingShown>(ReferenceEqualityComparer.Instance);
            if (composition is null || composition.Idioms.AssignedCount < 2) return new SketchStylesShown(null, shown);

            var styles = composition.Idioms;
            var firstBars = composition.Measures.Count == 0 ? new Dictionary<FormTimelineMember, int>()
                : SketchKeyMirror.FirstBars(composition, form);
            var channelOf = VoiceChannels(composition).Select(c => (Channel: c, Voice: VoiceOf(composition, c)))
                .Where(c => c.Voice.HasValue).GroupBy(c => c.Voice!.Value).ToDictionary(g => g.Key, g => g.First().Channel);

            FormTimelineMember? leafBefore = null;
            foreach (var member in form.Members) Show(member);
            var whole = Here(SketchLeaves.Of(form)[0], composition.Measures.Count > 0 ? 1 : null);
            return new SketchStylesShown(new SketchSettingShown(Name(whole), Begins: true), shown);

            void Show(FormTimelineMember member)
            {
                int? first = firstBars.TryGetValue(member, out int bar) ? bar : null;
                var here = Here(SketchLeaves.FirstLeafOf(member), first);
                bool begins = first == 1 || leafBefore is null || here.Any(h => !ReferenceEquals(h.Style,
                    h.Channel is int channel
                        ? InForce(composition, channel, composition.Measures[first!.Value - 1].StartTime - 1)
                        : SketchStyles.Of(form, leafBefore, h.Voice, styles)));
                shown[member] = new SketchSettingShown(Name(here), begins);
                if (SketchFormOperations.ChildrenOf(member) is { Count: > 0 } inside)
                    foreach (var child in inside) Show(child);
                else
                    leafBefore = member;
            }

            // Each voice of the level with its style at the bar: from its staff, or where it has
            // none (Channel null) from the Sketch. The staves of an imported piece, which no voice of
            // the Sketch made, speak where the level has no voice.
            List<(int? Channel, int? Voice, IdiomIdRecord Style)> Here(FormTimelineMember? leaf, int? first)
            {
                var voices = SketchStaves.At(form, leaf).Ids
                    .Select(v => (Channel: first.HasValue && channelOf.TryGetValue(v, out int c) ? c : (int?)null, Voice: (int?)v)).ToList();
                if (voices.Count == 0 && first.HasValue)
                    voices.AddRange(VoiceChannels(composition).Select(c => ((int?)c, (int?)null)));
                if (voices.Count == 0) voices.Add((null, null));
                return voices.Select(v => (v.Channel, v.Voice, v.Channel is int channel
                    ? InForce(composition, channel, composition.Measures[first!.Value - 1].StartTime)!
                    : SketchStyles.Of(form, leaf, v.Voice, styles)!)).ToList();
            }

            string Name(IEnumerable<(int? Channel, int? Voice, IdiomIdRecord Style)> here) =>
                string.Join(" + ", here.Select(h => h.Style).Distinct().Select(s => NameOf(s, styles)));
        }

        // ------------------------------------------------------------------ names

        /// <summary>
        /// The name a style is shown by: its own, "Palestrina". Two of the composition's IDs may hold
        /// one style with different attributes (his ruling 2026-08-12); each is then told from the
        /// other by the name typed for it, "Palestrina (Strict)".
        /// </summary>
        public static string NameOf(IdiomIdRecord style, CompositionIdiomSet styles)
        {
            string name = Own(style);
            return styles.Assigned.Any(s => !ReferenceEquals(s, style) && Own(s) == name) && !string.IsNullOrWhiteSpace(style.Name)
                    && style.Name.Trim() != name
                ? $"{name} ({style.Name.Trim()})"
                : name;

            static string Own(IdiomIdRecord s) =>
                Views.Controls.IdiomSpecControl.StyleOf(s) is { } own ? own
                : !string.IsNullOrWhiteSpace(s.StyleName) && !Views.Controls.IdiomSpecControl.IsStyleCategory(s.StyleName.Trim()) ? s.StyleName.Trim()
                : !string.IsNullOrWhiteSpace(s.Name) ? s.Name.Trim()
                : s.IdLetter;
        }

        /// <summary>The name of a style of <paramref name="composition"/>, <see cref="NameOf(IdiomIdRecord, CompositionIdiomSet)"/>;
        /// the ID's letter when it holds none.</summary>
        public static string NameOf(int styleId, Composition? composition) =>
            composition is not null && SketchStyles.IsDefined(styleId, composition.Idioms)
                ? NameOf(composition.Idioms[styleId], composition.Idioms)
                : CompositionIdiomSet.IdLetterFor(styleId);

        /// <summary>The composition's styles with their names, in the order of their IDs.</summary>
        public static List<StyleChoice> Choices(CompositionIdiomSet styles) =>
            styles.Assigned.Select(s => new StyleChoice(s.Id, NameOf(s, styles))).ToList();

        /// <summary>The Id, in the pool, of the voice a channel was made from; null for a channel made elsewhere.</summary>
        public static int? VoiceOf(Composition composition, int channel) =>
            composition.ChannelMetadata.TryGetValue(channel, out var staff)
            && staff.Parameters.TryGetValue("ChannelResourceId", out var v) && v is int id ? id : null;

        /// <summary>The index of the bar a time stands in; past the last bar, the last; -1 with no bars.</summary>
        internal static int BarIndexAt(IReadOnlyList<Measure> measures, ulong at)
        {
            int low = 0, high = measures.Count - 1;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (measures[middle].StartTime <= at) low = middle; else high = middle - 1;
            }
            return measures.Count == 0 ? -1 : low;
        }
    }
}
