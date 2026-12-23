using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Services.Editing
{
    /// <summary>What <see cref="SketchLeafBars.Plan"/> found: what keeping the bars in step with the sketch would do.</summary>
    public sealed class SketchLeafBarsPlan
    {
        internal SketchLeafBarsPlan(
            List<Measure> gone, List<string> goneLeafIds, List<int> goneWithNotes,
            List<FormTimelineMember?> leavesWithoutBars,
            List<(FormTimelineMember? Leaf, List<Measure> Bars)> groups,
            bool changes,
            List<(string From, string To)>? passedDown = null)
        {
            Gone = gone;
            GoneLeafIds = goneLeafIds;
            GoneBarNumbersWithNotes = goneWithNotes;
            LeavesWithoutBars = leavesWithoutBars;
            Groups = groups;
            ChangesAnything = changes;
            PassedDown = passedDown ?? new List<(string From, string To)>();
        }

        /// <summary>
        /// The bars passed down by this change: from a leaf given its first members (by its id) to
        /// its first new leaf; from the undivided composition (an empty id) to the first leaf.
        /// </summary>
        internal IReadOnlyList<(string From, string To)> PassedDown { get; }

        /// <summary>The bars whose leaf has left the sketch, in score order: they go with it.</summary>
        public IReadOnlyList<Measure> Gone { get; }

        /// <summary>The ids of the leaves those bars belonged to, each once, in score order.</summary>
        public IReadOnlyList<string> GoneLeafIds { get; }

        /// <summary>The numbers of the bars going that hold a note or a chord: these are asked about first.</summary>
        public IReadOnlyList<int> GoneBarNumbersWithNotes { get; }

        /// <summary>True when a bar that would go holds a note or a chord.</summary>
        public bool GoneHoldNotes => GoneBarNumbersWithNotes.Count > 0;

        /// <summary>The leaves holding no bar yet, in the sketch's order: each gets one new empty bar.</summary>
        public IReadOnlyList<FormTimelineMember?> LeavesWithoutBars { get; }

        /// <summary>Every leaf in the sketch's order with the bars it will hold (empty for a leaf given a new one).</summary>
        internal IReadOnlyList<(FormTimelineMember? Leaf, List<Measure> Bars)> Groups { get; }

        /// <summary>False when the bars already stand as the sketch says.</summary>
        public bool ChangesAnything { get; }
    }

    /// <summary>
    /// What <see cref="SketchLeafBars.Apply"/> did. <see cref="Restored"/> counts the bars a deleted
    /// leaf took away and got back when it came back (D544 first amendment), with the leaves
    /// that came back; <see cref="TiesLostInto"/> and <see cref="TiesLostOutOf"/> are the numbers,
    /// as the bars now stand, of the first and last bars brought back that had a tie over their
    /// outer bar line, undone when the leaf was deleted and not brought back.
    /// <see cref="NewLeaves"/> are the leaves given a new empty bar.
    /// </summary>
    public sealed record SketchLeafBarsResult(int Removed, int Added, int Reassigned, bool Reordered,
        int Restored = 0,
        IReadOnlyList<FormTimelineMember>? RestoredLeaves = null,
        IReadOnlyList<int>? TiesLostInto = null,
        IReadOnlyList<int>? TiesLostOutOf = null,
        IReadOnlyList<FormTimelineMember?>? NewLeaves = null)
    {
        public bool Changed => Removed > 0 || Added > 0 || Reassigned > 0 || Reordered || Restored > 0;

        /// <summary>True when a bar brought back had a tie over its outer bar line that is not brought back.</summary>
        public bool LostTies => (TiesLostInto?.Count ?? 0) + (TiesLostOutOf?.Count ?? 0) > 0;

        /// <summary>What was done, in words, for the trace log.</summary>
        public string Summary
        {
            get
            {
                if (!Changed) return "The bars already stand as the sketch says.";
                var said = new List<string>();
                if (Restored > 0) said.Add(Restored == 1 ? "1 bar of a returning leaf brought back" : $"{Restored} bars of returning leaves brought back");
                if (Added > 0) said.Add(Added == 1 ? "1 new bar for a new leaf" : $"{Added} new bars for new leaves");
                if (Removed > 0) said.Add(Removed == 1 ? "1 bar of a deleted leaf taken away" : $"{Removed} bars of deleted leaves taken away");
                if (Reassigned > 0) said.Add(Reassigned == 1 ? "1 bar given to another leaf" : $"{Reassigned} bars given to other leaves");
                if (Reordered) said.Add("bars moved to follow their leaves");
                return string.Join("; ", said) + ".";
            }
        }
    }

    /// <summary>
    /// D544 (his words 2026-11-22/23: "The sections that are the leaves of our sketch tree must all
    /// and each contain a minimum of one measure"; "one bar across all channels"): keeps the
    /// score's bars in step with the sketch's leaves. Every leaf holds at least one bar of all
    /// channels; a leaf's bars stand together; the leaves' bars stand in the sketch's order. A bar
    /// names its leaf by <see cref="Measure.SketchLeafId"/>; an undivided composition's bars name
    /// none.
    /// <list type="bullet">
    /// <item>A new leaf gets one new empty bar at its place, in the time signature of the bar
    /// before it (of the bar after it when it is the first).</item>
    /// <item>A leaf given its first members passes its bars, with their music, to its first new
    /// leaf; an undivided composition divided for the first time passes all its bars to the
    /// first leaf.</item>
    /// <item>A moved leaf's bars move with it, music and all; a note tied over a bar line that
    /// no longer joins the same two bars is untied there.</item>
    /// <item>A deleted leaf's bars are taken away. Asking first when any holds a note is the
    /// caller's (<see cref="SketchLeafBarsPlan.GoneHoldNotes"/>). Given a store to keep them in,
    /// they are kept, and a leaf of that id coming back (the Sketch's Ctrl+Z) gets them back,
    /// everything in them, in place of a new empty bar (D544 first amendment); a tie over their
    /// outer bar lines, undone at the deletion, is not brought back, and the result says so.</item>
    /// <item>The tempo line follows its bars (D487 fifth amendment, <see cref="TempoLine.Follow"/>):
    /// a moved leaf's tempos move with it; a new bar holds the tempo before it.</item>
    /// <item>So do the styles (D599 first amendment, <see cref="StyleChanges.Follow"/>): a bar keeps
    /// the style each staff had in it; a new leaf's bar takes the style the sketch gives the leaf.</item>
    /// <item>A bar naming no leaf in a divided composition — made by a push, a re-bar, a paste
    /// past the end — belongs to the leaf of the bar before it.</item>
    /// <item>Going back (the Sketch's Ctrl+Z, its Cancel): a leaf whose members are taken away
    /// gets back the bars it passed to its first leaf, everything in them, in place of a new
    /// empty bar; the undivided composition gets back the bars it passed to its first leaf
    /// (found 2026-12-18, D592 first amendment: Ctrl+Z of a division took the section's music
    /// away and left it one empty bar).</item>
    /// </list>
    /// Runs with no window (D78).
    /// </summary>
    public static class SketchLeafBars
    {
        // ------------------------------------------------------------ the plan

        /// <summary>
        /// What keeping <paramref name="composition"/>'s bars in step with <paramref name="form"/>
        /// would do. <paramref name="kept"/> is the store of bars deleted leaves took away (by leaf
        /// id): a leaf of the sketch with bars kept there is a change to make, its bars to give back.
        /// <paramref name="giveBackPassedBars"/>, given only when the sketch goes back (the Sketch's
        /// Ctrl+Z, its Cancel), is the record <see cref="Apply"/> keeps of the leaf each leaf's bars
        /// were passed from (an empty id: the undivided composition): a bar whose leaf has left the
        /// sketch goes back to the leaf it was passed from when that leaf stands in the sketch
        /// again as a leaf, or to the composition when it stands undivided again.
        /// </summary>
        public static SketchLeafBarsPlan Plan(Composition composition, FormDefinition form,
            IReadOnlyDictionary<string, List<Measure>>? kept = null,
            IReadOnlyDictionary<string, string>? giveBackPassedBars = null)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));
            if (form == null) throw new ArgumentNullException(nameof(form));

            var leaves = SketchLeaves.Of(form);
            var bars = composition.Measures.ToList();
            bool undivided = leaves.Count == 1 && leaves[0] == null;

            // Each bar's leaf (null = the composition), and whether it has been found yet.
            var target = new FormTimelineMember?[bars.Count];
            var settled = new bool[bars.Count];
            var gone = new List<Measure>();
            var passedDown = new List<(string From, string To)>();

            var byId = new Dictionary<string, FormTimelineMember>();
            foreach (var m in SketchLeaves.AllMembers(form)) byId.TryAdd(m.Id ?? "", m);
            FormTimelineMember? Find(string? id) => id != null && byId.TryGetValue(id, out var m) ? m : null;

            // Going back: the id the bars of a leaf no longer in the sketch were passed from,
            // followed through leaves also gone, to one standing in the sketch (or to the
            // composition, an empty id); null when there is none to give them back to.
            string? PassedFrom(string id)
            {
                if (giveBackPassedBars == null) return null;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                string at = id;
                while (seen.Add(at) && giveBackPassedBars.TryGetValue(at, out var earlier))
                {
                    if (earlier.Length == 0 || Find(earlier) != null) return earlier;
                    at = earlier;
                }
                return null;
            }

            if (undivided)
            {
                for (int i = 0; i < bars.Count; i++)
                {
                    var id = bars[i].SketchLeafId;
                    if (id == null) { settled[i] = true; continue; }
                    // The first division taken back: the bars come back to the composition.
                    if (PassedFrom(id) == "") { settled[i] = true; continue; }
                    gone.Add(bars[i]);   // its leaf has left the sketch
                }
            }
            else
            {
                // The composition divided for the first time: no bar names a leaf yet, and
                // every bar goes to the first leaf.
                bool firstDivision = bars.All(b => b.SketchLeafId == null);
                if (firstDivision && bars.Count > 0 && leaves[0] is { } firstLeaf)
                    passedDown.Add(("", firstLeaf.Id));
                for (int i = 0; i < bars.Count; i++)
                {
                    var id = bars[i].SketchLeafId;
                    if (firstDivision)
                    {
                        target[i] = leaves[0];
                        settled[i] = true;
                        continue;
                    }
                    if (id == null) continue;   // a bar made in the score: joins the bar before it
                    var member = Find(id);
                    if (member == null)
                    {
                        // Going back over a division: the bars return to the leaf they came from.
                        if (PassedFrom(id) is { Length: > 0 } from && Find(from) is { } earlierLeaf
                            && SketchLeaves.IsLeaf(earlierLeaf))
                        {
                            target[i] = earlierLeaf;
                            settled[i] = true;
                            continue;
                        }
                        gone.Add(bars[i]);
                        continue;
                    }
                    if (SketchLeaves.IsLeaf(member))
                        target[i] = member;
                    else
                    {
                        // A leaf given its first members: its bars go to its first new leaf.
                        var first = SketchLeaves.FirstLeafOf(member);
                        target[i] = first;
                        if (!passedDown.Contains((id, first.Id))) passedDown.Add((id, first.Id));
                    }
                    settled[i] = true;
                }

                // Bars naming no leaf join the bar before them (the bar after, at the start).
                var goneSet = new HashSet<Measure>(gone, ReferenceEqualityComparer.Instance);
                for (int i = 0; i < bars.Count; i++)
                {
                    if (settled[i] || goneSet.Contains(bars[i])) continue;
                    int from = -1;
                    for (int k = i - 1; k >= 0; k--) if (settled[k]) { from = k; break; }
                    if (from < 0) for (int k = i + 1; k < bars.Count; k++) if (settled[k]) { from = k; break; }
                    target[i] = from >= 0 ? target[from] : leaves[0];
                    settled[i] = true;
                }
            }

            var goneIds = new HashSet<Measure>(gone, ReferenceEqualityComparer.Instance);
            var groups = new List<(FormTimelineMember? Leaf, List<Measure> Bars)>();
            var withoutBars = new List<FormTimelineMember?>();
            foreach (var leaf in leaves)
            {
                var held = new List<Measure>();
                for (int i = 0; i < bars.Count; i++)
                    if (settled[i] && !goneIds.Contains(bars[i]) && ReferenceEquals(target[i], leaf)) held.Add(bars[i]);
                if (held.Count == 0) withoutBars.Add(leaf);
                groups.Add((leaf, held));
            }

            var goneLeafIds = gone.Select(b => b.SketchLeafId!).Distinct().ToList();
            var goneWithNotes = gone.Where(HoldsNotes).Select(b => b.MeasureNumber).ToList();

            bool reassigns = false;
            foreach (var (leaf, held) in groups)
                foreach (var bar in held)
                    if (bar.SketchLeafId != leaf?.Id) { reassigns = true; break; }
            var staying = bars.Where(b => !goneIds.Contains(b)).ToList();
            bool reorders = !staying.SequenceEqual(groups.SelectMany(g => g.Bars));
            bool returning = kept != null && leaves.Any(l => l != null && kept.ContainsKey(l.Id));
            bool changes = gone.Count > 0 || withoutBars.Count > 0 || reassigns || reorders || returning;

            return new SketchLeafBarsPlan(gone, goneLeafIds, goneWithNotes, withoutBars, groups, changes, passedDown);
        }

        // ------------------------------------------------------------ the change

        /// <summary>
        /// Puts the bars in step with the sketch as <paramref name="plan"/> (made now when null)
        /// says: takes away the bars of deleted leaves with whatever they hold, gives every bar
        /// its leaf, gives every leaf without a bar one new empty bar, and stands the bars in
        /// the sketch's order. No undo step of its own.
        /// <para>
        /// With <paramref name="kept"/> given (D544 first amendment), the bars taken away are kept
        /// there under their leaf's id, and a leaf of the sketch with bars kept there gets them
        /// back, everything in them, in place of a new empty bar; any bar it holds meanwhile with
        /// no note in it (a bar the program made while it was missing) is taken away, and one
        /// holding notes stays, after them. A bar given back gets a bar for any voice added since.
        /// </para>
        /// <para>
        /// With <paramref name="passedFrom"/> given, each passing of bars from a leaf given its
        /// first members to its first new leaf is recorded there (the new leaf's id to the id it
        /// came from; an empty id for the undivided composition), for <see cref="Plan"/> to give
        /// them back when the sketch goes back.
        /// </para>
        /// </summary>
        public static SketchLeafBarsResult Apply(Composition composition, FormDefinition form, SketchLeafBarsPlan? plan = null,
            Dictionary<string, List<Measure>>? kept = null,
            Dictionary<string, string>? passedFrom = null)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));
            if (form == null) throw new ArgumentNullException(nameof(form));
            plan ??= Plan(composition, form, kept);
            if (!plan.ChangesAnything) return new SketchLeafBarsResult(0, 0, 0, false);

            if (passedFrom != null)
                foreach (var (from, to) in plan.PassedDown) passedFrom[to] = from;

            var before = composition.Measures.ToList();
            var tempoLine = TempoLine.Take(composition);
            var stylesStood = StyleChanges.Take(composition);
            var inScore = new HashSet<Measure>(before, ReferenceEqualityComparer.Instance);

            // The bars of deleted leaves, kept for the leaves' return.
            if (kept != null)
                foreach (var group in plan.Gone.Where(b => b.SketchLeafId != null).GroupBy(b => b.SketchLeafId!))
                    kept[group.Key] = group.ToList();

            // The order wanted, a new bar's place held by null.
            var order = new List<(Measure? Bar, FormTimelineMember? Leaf)>();
            int restored = 0, dropped = 0;
            var restoredLeaves = new List<FormTimelineMember>();
            var lostInto = new List<Measure>();
            var lostOutOf = new List<Measure>();
            foreach (var (leaf, held) in plan.Groups)
            {
                if (leaf != null && kept != null && kept.Remove(leaf.Id, out var own))
                {
                    var back = own.Where(m => !inScore.Contains(m)).ToList();
                    if (back.Count > 0)
                    {
                        foreach (var m in back)
                        {
                            FitToVoices(composition, m);
                            m.SketchLeafId = leaf.Id;
                            order.Add((m, leaf));
                        }
                        restored += back.Count;
                        restoredLeaves.Add(leaf);
                        // Ties over the outer bar lines were undone at the deletion on the
                        // neighbours' side; the side these bars kept says one was there.
                        if (HasTie(back[0], atStart: true)) lostInto.Add(back[0]);
                        if (HasTie(back[^1], atStart: false)) lostOutOf.Add(back[^1]);
                        foreach (var bar in held)
                        {
                            if (HoldsNotes(bar)) order.Add((bar, leaf));
                            else dropped++;
                        }
                        continue;
                    }
                }
                if (held.Count == 0) order.Add((null, leaf));
                else foreach (var bar in held) order.Add((bar, leaf));
            }

            int reassigned = 0;
            foreach (var (bar, leaf) in order)
            {
                if (bar == null || bar.SketchLeafId == leaf?.Id) continue;
                bar.SketchLeafId = leaf?.Id;
                reassigned++;
            }

            // New bars: made at the end in the time signature of the bar before their place,
            // then stood where they belong with the rest.
            var final = new List<Measure>(order.Count);
            int added = 0;
            var newLeaves = new List<FormTimelineMember?>();
            for (int i = 0; i < order.Count; i++)
            {
                var (bar, leaf) = order[i];
                if (bar != null) { final.Add(bar); continue; }
                Measure? meterOf = final.Count > 0 ? final[^1] : order.Skip(i + 1).Select(o => o.Bar).FirstOrDefault(b => b != null);
                meterOf ??= composition.Measures.Count > 0 ? composition.Measures[^1] : null;
                var made = meterOf != null
                    ? composition.InsertMeasureLike(composition.Measures.Count, meterOf)
                    : composition.AddMeasure();
                made.SketchLeafId = leaf?.Id;
                final.Add(made);
                newLeaves.Add(leaf);
                added++;
            }

            // Ties over a bar line that no longer joins the same two bars come undone.
            var joined = new HashSet<(Measure, Measure)>();
            for (int i = 0; i + 1 < before.Count; i++) joined.Add((before[i], before[i + 1]));
            for (int i = 0; i + 1 < final.Count; i++)
                if (!joined.Contains((final[i], final[i + 1]))) BarInsertion.UntieAcross(final[i], final[i + 1]);
            if (final.Count > 0 && before.Count > 0)
            {
                if (!ReferenceEquals(final[0], before[0])) BarInsertion.UntieStart(final[0]);
                if (!ReferenceEquals(final[^1], before[^1])) BarInsertion.UntieEnd(final[^1]);
            }

            var inFinal = new HashSet<Measure>(final, ReferenceEqualityComparer.Instance);
            var inBefore = new HashSet<Measure>(before, ReferenceEqualityComparer.Instance);
            bool reordered = !before.Where(inFinal.Contains).SequenceEqual(final.Where(inBefore.Contains));

            composition.RestoreMeasureList(final);
            TempoLine.Follow(composition, tempoLine);
            StyleChanges.Follow(composition, stylesStood, form);
            return new SketchLeafBarsResult(plan.Gone.Count + dropped, added, reassigned, reordered,
                restored, restoredLeaves,
                lostInto.Select(m => m.MeasureNumber).ToList(),
                lostOutOf.Select(m => m.MeasureNumber).ToList(),
                newLeaves);
        }

        /// <summary>A bar given back gets a channel bar for every voice the composition has gained since it went.</summary>
        private static void FitToVoices(Composition composition, Measure bar)
        {
            if (bar.ChannelCount < composition.ChannelCount) bar.ResizeChannels(composition.ChannelCount);
            foreach (var voice in composition.ChannelMetadata.Values)
                if (voice.IsSurface && voice.ChannelIndex < bar.ChannelCount && bar.GetChannelBar(voice.ChannelIndex) == null)
                    bar.InitializeChannelBar(voice.ChannelIndex, voice);
        }

        /// <summary>True when a note or a chord is tied over the bar line at the start (or the end) of <paramref name="bar"/>.</summary>
        private static bool HasTie(Measure bar, bool atStart)
        {
            var side = atStart ? TieFlags.Left : TieFlags.Right;
            foreach (var channelBar in bar.ChannelBars)
            {
                if (channelBar == null) continue;
                foreach (var e in channelBar.Events)
                {
                    bool atEdge = atStart ? e.StartTime == 0 : e.StartTime + (e.MetricChronons ?? 0UL) == bar.Duration;
                    if (!atEdge) continue;
                    if (e is ZyNote n && n.Tie.HasFlag(side)) return true;
                    if (e is ZyChord c && (c.Tie.HasFlag(side) || c.Notes.Any(t => t.Tie.HasFlag(side)))) return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------ reading

        /// <summary>
        /// The leaf <paramref name="bar"/> belongs to: a member of the composition's sketch, or
        /// null for the undivided composition (and for a bar naming no member).
        /// </summary>
        public static FormTimelineMember? LeafOf(Composition composition, Measure bar) =>
            composition?.SketchForm == null || bar == null ? null : SketchLeaves.FindById(composition.SketchForm, bar.SketchLeafId);

        /// <summary>
        /// The first and last bar numbers (1-based) of each leaf, in the sketch's order, read from
        /// the bars as they stand; a leaf holding no bar is left out. The bars of a leaf are
        /// expected to stand together (<see cref="Apply"/> sees to it); a leaf's span runs from
        /// its first bar to its last.
        /// </summary>
        public static IReadOnlyList<(FormTimelineMember? Leaf, int First, int Last)> Spans(Composition composition, FormDefinition form)
        {
            var spans = new List<(FormTimelineMember? Leaf, int First, int Last)>();
            if (composition == null || form == null) return spans;
            var bars = composition.Measures;
            foreach (var leaf in SketchLeaves.Of(form))
            {
                int first = -1, last = -1;
                for (int i = 0; i < bars.Count; i++)
                {
                    if (bars[i].SketchLeafId != leaf?.Id) continue;
                    if (first < 0) first = i + 1;
                    last = i + 1;
                }
                if (first > 0) spans.Add((leaf, first, last));
            }
            return spans;
        }

        /// <summary>True when the bar holds a note or a chord on any channel (rests and the grey placeholders are not notes).</summary>
        public static bool HoldsNotes(Measure bar) =>
            bar.ChannelBars.Any(b => b != null && b.Events.Any(e => e is ZyNote or ZyChord));

        /// <summary>"bar 4", "bars 4 and 6", "bars 4, 6 and 9", "bars 4 to 7" for a run.</summary>
        public static string BarWords(IReadOnlyList<int> numbers)
        {
            if (numbers.Count == 0) return "no bar";
            if (numbers.Count == 1) return $"bar {numbers[0]}";
            bool run = numbers.Zip(numbers.Skip(1), (a, b) => b == a + 1).All(x => x);
            if (run) return $"bars {numbers[0]} to {numbers[^1]}";
            return "bars " + string.Join(", ", numbers.Take(numbers.Count - 1)) + " and " + numbers[^1];
        }
    }
}
