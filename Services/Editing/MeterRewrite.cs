using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Editing
{
    /// <summary>The four things a time-signature change over bars holding music may be (D494, D596).</summary>
    public enum MeterRewriteMode
    {
        /// <summary>The bars to the next change, or to the last bar, are emptied and take the new time signature.</summary>
        Erase,

        /// <summary>X new bars in the new time signature go in at the change; the music there moves X bars later, keeping its own.</summary>
        Push,

        /// <summary>The music stays where it is in time and is regrouped into bars of the new time signature.</summary>
        Rebar,

        /// <summary>As <see cref="Rebar"/>, and each note's loudness is set to the strength of the beat it now stands on (D596).</summary>
        RebarAndFollowAccents,
    }

    /// <summary>What a push does with music it carries past the composition's last bar (D494's second window).</summary>
    public enum PushOverflow
    {
        /// <summary>The composition keeps its number of bars; what runs past the end is cut off there.</summary>
        CutAtEnd,

        /// <summary>Bars are added to the end of every staff, so nothing is lost.</summary>
        AddBars,
    }

    /// <summary>
    /// One time-signature change over bars holding music (D494). <see cref="FirstMeasureNumber"/>
    /// to <see cref="LastMeasureNumber"/> (both included) are the bars the change covers — to the
    /// next change or the last bar. <see cref="Channels"/> are the channels it acts on (null =
    /// every channel; a list, never "all" by assumption, so a per-staff meter can stand behind it
    /// later — ISS-257). For a push, <see cref="PushBars"/> new bars go in, on the acted-on channels
    /// alone or, with <see cref="PushAllChannels"/>, on every channel.
    /// </summary>
    public sealed record MeterRewriteRequest(
        int FirstMeasureNumber,
        int LastMeasureNumber,
        ZyMeter Meter,
        MeterRewriteMode Mode,
        IReadOnlyCollection<int>? Channels = null,
        int PushBars = 1,
        bool PushAllChannels = true,
        PushOverflow Overflow = PushOverflow.CutAtEnd);

    /// <summary>What <see cref="MeterRewrite.Apply"/> did, in words for the status line.</summary>
    public sealed record MeterRewriteResult(bool Changed, string Summary);

    /// <summary>
    /// D494 (his words 2026-11-11): a time signature changed over bars that hold music no longer
    /// cuts or removes notes on its own; it is one of four, chosen by him —
    /// <list type="bullet">
    /// <item>ERASE: the covered bars take the new time signature and their music on the
    /// acted-on channels is erased; key, clef and tempo markers stay in their bars.</item>
    /// <item>PUSH: X bars of the new time signature go in at the change; the music from there on
    /// moves X bars later with its own time signature, on every channel or on the acted-on ones
    /// alone; past the last bar it is cut at the end or bars are added (his choice).</item>
    /// <item>RE-BAR: the music stays where it is in time and is regrouped into bars of the new
    /// time signature; the last regrouped bar is completed with unwritten time, so what follows
    /// starts on a bar line. Every velocity stays as it was.</item>
    /// <item>RE-BAR AND FOLLOW THE NEW ACCENTS (D596): the same, and on the acted-on channels each
    /// note struck in the regrouped bars is set to the strength of its new beat
    /// (<see cref="MetricAccentLoudness"/>), at full as loud as the loudest note its channel
    /// struck in the bar it stood in before: louder and softer bars stay so, what was louder or
    /// softer inside a bar is replaced. Only loudness changes; no pitch and no time does.</item>
    /// </list>
    /// A channel the change does not act on keeps its music where it is in time, re-barred (his
    /// "yes" to that reading, until polymetric composition is worked out, ISS-257). Notes and
    /// chords crossing a new bar line are split there and tied; rests are split; other events
    /// (markers) move whole. Unwritten time (artifacts) is not carried: every gap is filled with
    /// artifacts again afterwards, so no channel is left with an undefined region (D363).
    /// Each bar's sketch section and the tempo line go with the music (D589 third amendment): the
    /// bars a section is re-barred into are its own, and the bars a push puts in belong to the
    /// section of the bar they stand before and hold its tempo.
    /// One undo step takes the whole change back.
    /// </summary>
    public static class MeterRewrite
    {
        /// <summary>
        /// True when the bars hold music — a note, a chord or a rest someone wrote — on any of
        /// <paramref name="channels"/> (null = every channel). Unwritten time does not count:
        /// bars holding only that change meter as they always have.
        /// </summary>
        public static bool HoldsMusic(Composition composition, int firstMeasureNumber, int lastMeasureNumber,
            IEnumerable<int>? channels = null)
        {
            var wanted = channels?.ToHashSet();
            foreach (var m in composition.Measures)
            {
                if (m.MeasureNumber < firstMeasureNumber || m.MeasureNumber > lastMeasureNumber) continue;
                foreach (var bar in m.ChannelBars)
                {
                    if (bar == null || (wanted != null && !wanted.Contains(bar.ChannelIndex))) continue;
                    if (bar.Events.Any(IsMusic)) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// The channels holding music — notes, chords, written rests — anywhere between two absolute
        /// times (an edit span), ascending: the voices D494's span window starts with ticked.
        /// </summary>
        public static List<int> ChannelsWithMusicBetween(Composition composition, ulong from, ulong to)
        {
            var found = new SortedSet<int>();
            foreach (var m in composition.Measures)
            {
                if (m.EndTime <= from || m.StartTime >= to) continue;
                foreach (var bar in m.ChannelBars)
                {
                    if (bar == null) continue;
                    foreach (var e in bar.Events)
                    {
                        if (!IsMusic(e)) continue;
                        ulong s = e.AbsoluteStartTime, end = s + (e.MetricChronons ?? 0UL);
                        if (end > from && s < to) { found.Add(bar.ChannelIndex); break; }
                    }
                }
            }
            return found.ToList();
        }

        /// <summary>
        /// True when a push of <see cref="MeterRewriteRequest.PushBars"/> bars would carry music past
        /// the composition's last bar: some pushed channel holds music in the last that-many bars.
        /// Only then is he asked whether to cut at the end or add bars.
        /// </summary>
        public static bool PushRunsPastEnd(Composition composition, MeterRewriteRequest request)
        {
            int n = composition.Measures.Count;
            int x = Math.Max(1, request.PushBars);
            int firstMoved = Math.Max(request.FirstMeasureNumber, n - x + 1);
            var pushed = request.PushAllChannels ? null : request.Channels;
            return HoldsMusic(composition, firstMoved, n, pushed);
        }

        /// <summary>
        /// Makes the change, as one undo step. <paramref name="afterUndoRedo"/> runs after an
        /// undo or a redo (the caller's redraw).
        /// </summary>
        public static MeterRewriteResult Apply(Composition composition, MeterRewriteRequest request, Action? afterUndoRedo = null)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));
            if (request == null) throw new ArgumentNullException(nameof(request));

            var channelsBefore = AllChannels(composition);
            var bars = composition.CaptureBarListState();
            var events = ChannelEditSnapshot.Capture(composition.Measures.ToList(), channelsBefore);
            var tempoLine = TempoLine.Of(composition);

            var result = Run(composition, request);
            if (!result.Changed) return result;
            var barsAfter = composition.CaptureBarListState();

            try { EditHistory.EnterDocument(composition); } catch { }
            UndoRedoManager.Instance.Push(result.Summary,
                undo: () =>
                {
                    try { if (!EditHistory.IsCurrentDocument(composition)) return; } catch { }
                    composition.RestoreBarListState(bars, leftAs: barsAfter);
                    events.RestoreInto(composition.Measures.ToList());
                    if (tempoLine != null && TempoLine.Channel(composition) is int tempoChannel)
                        composition.SetFunctionCurve(tempoChannel, Composition.TempoCurveName, tempoLine);
                    afterUndoRedo?.Invoke();
                },
                redo: () =>
                {
                    try { if (!EditHistory.IsCurrentDocument(composition)) return; } catch { }
                    Run(composition, request);
                    afterUndoRedo?.Invoke();
                });
            return result;
        }

        /// <summary>
        /// Makes the change and records no undo step: for a caller that takes the score back
        /// itself, as one step over several changes (the Sketch's Write to the Score, D494 step 3).
        /// </summary>
        public static MeterRewriteResult Make(Composition composition, MeterRewriteRequest request)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));
            if (request == null) throw new ArgumentNullException(nameof(request));
            return Run(composition, request);
        }

        // ------------------------------------------------------------ the change itself

        private static MeterRewriteResult Run(Composition composition, MeterRewriteRequest r)
        {
            var measures = composition.Measures;
            int n = measures.Count;
            int f = r.FirstMeasureNumber - 1;
            int l = Math.Min(r.LastMeasureNumber, n) - 1;
            if (f < 0 || f >= n || l < f || r.Meter == null)
                return new MeterRewriteResult(false, "Nothing changed: the bars are not in the piece.");

            string meterId = composition.RegisterMeter(r.Meter);
            composition.TryGetMeter(meterId, out var registered);
            var sig = (registered ?? r.Meter).Signature;
            ulong barLength = ChrononTime.CHRONONS_PER_WHOLE_NOTE * (ulong)sig.BeatsPerMeasure / (ulong)Math.Max(1, sig.BeatUnit);
            if (barLength == 0) return new MeterRewriteResult(false, "Nothing changed: the time signature has no length.");

            ulong s = measures[f].StartTime;
            ulong e = measures[l].EndTime;
            ulong regionLength = e - s;
            int count = l - f + 1;
            var oldMeters = measures.Select(m => m.MeterId ?? meterId).ToList();
            var all = AllChannels(composition);
            var acted = (r.Channels ?? all).ToHashSet();
            bool everyChannel = all.All(acted.Contains);

            // The new bar list from f on (each bar's meter and sketch leaf), and where each lifted item goes.
            var newMeters = new List<string>();
            var oldLeaves = measures.Select(m => m.SketchLeafId).ToList();
            var newLeaves = new List<string?>();
            // The leaf of the bar that stands at a time of the bars being changed; past them, of the last.
            string? LeafAt(ulong time) => oldLeaves[Math.Clamp(measures.ToList().FindLastIndex(m => m.StartTime <= time), f, l)];
            var tempoBefore = TempoLine.Take(composition);
            Action tempoFollows;
            Func<int, Item, Placement> place;
            string summary;
            string sigText = $"{sig.BeatsPerMeasure}/{sig.BeatUnit}";

            switch (r.Mode)
            {
                case MeterRewriteMode.Rebar:
                case MeterRewriteMode.RebarAndFollowAccents:
                {
                    int bars = (int)Math.Max(1UL, (regionLength + barLength - 1) / barLength);
                    long delta = (long)((ulong)bars * barLength) - (long)regionLength;
                    newMeters.AddRange(Enumerable.Repeat(meterId, bars));
                    newMeters.AddRange(oldMeters.Skip(l + 1).Select(id => id!));
                    newLeaves.AddRange(Enumerable.Range(0, bars).Select(i => LeafAt(s + (ulong)i * barLength)));
                    newLeaves.AddRange(oldLeaves.Skip(l + 1));
                    tempoFollows = () => TempoLine.FollowRebar(composition, tempoBefore, f + 1, l + 1, bars);
                    place = (_, it) => it.Start >= e ? Placement.At(Shift(it.Start, delta), it.Length) : Placement.At(it.Start, it.Length);
                    summary = $"Bars {f + 1} to {l + 1} re-barred in {sigText}: now {bars} bar{(bars == 1 ? "" : "s")}, the music where it stood in time"
                        + (r.Mode == MeterRewriteMode.Rebar ? "."
                            : $", its loudness set to the new accents{(everyChannel ? "" : $" on {ChannelWords(acted)}")}.");
                    break;
                }
                case MeterRewriteMode.Erase:
                {
                    int bars = everyChannel ? count : (int)Math.Max((ulong)count, (regionLength + barLength - 1) / barLength);
                    long delta = (long)((ulong)bars * barLength) - (long)regionLength;
                    newMeters.AddRange(Enumerable.Repeat(meterId, bars));
                    newMeters.AddRange(oldMeters.Skip(l + 1).Select(id => id!));
                    newLeaves.AddRange(everyChannel ? oldLeaves.Skip(f).Take(count)
                        : Enumerable.Range(0, bars).Select(i => LeafAt(s + (ulong)i * barLength)));
                    newLeaves.AddRange(oldLeaves.Skip(l + 1));
                    // Erased on every channel, the bars keep their numbers, and the tempo line with them.
                    tempoFollows = () => { if (!everyChannel) TempoLine.FollowRebar(composition, tempoBefore, f + 1, l + 1, bars); };
                    var oldStarts = measures.Select(m => m.StartTime).ToList();
                    place = (ch, it) =>
                    {
                        if (it.Start >= e) return Placement.At(Shift(it.Start, delta), it.Length);
                        if (!acted.Contains(ch)) return Placement.At(it.Start, it.Length);
                        if (it.Start < s) return Placement.At(it.Start, Math.Min(it.Length, s - it.Start));   // held into the bars: cut at their start
                        if (it.Length > 0) return Placement.Dropped;                                          // the music erased
                        // A marker keeps its bar and its place in it, within the new bar's length.
                        int barIndex = oldStarts.FindLastIndex(t => t <= it.Start) - f;
                        ulong offset = it.Start - oldStarts[f + barIndex];
                        return Placement.At(s + (ulong)barIndex * barLength + Math.Min(offset, barLength - 1), 0);
                    };
                    summary = $"Bars {f + 1} to {l + 1} erased and set in {sigText}" + (everyChannel ? "." : $" on {ChannelWords(acted)}; the other channels' music kept where it stood in time.");
                    break;
                }
                default: // Push
                {
                    int x = Math.Max(1, r.PushBars);
                    ulong delta = (ulong)x * barLength;
                    newMeters.AddRange(Enumerable.Repeat(meterId, x));
                    newMeters.AddRange(oldMeters.Skip(f).Select(id => id!));
                    bool cut = r.Overflow == PushOverflow.CutAtEnd;
                    if (cut)
                    {
                        int keep = n - f;
                        if (newMeters.Count > keep) newMeters.RemoveRange(keep, newMeters.Count - keep);
                    }
                    newLeaves.AddRange(Enumerable.Repeat(oldLeaves[f], x));
                    newLeaves.AddRange(oldLeaves.Skip(f));
                    tempoFollows = () => TempoLine.FollowPush(composition, tempoBefore, f + 1, x);
                    var pushed = r.PushAllChannels ? all.ToHashSet() : acted;
                    place = (ch, it) =>
                    {
                        if (!pushed.Contains(ch) || it.Start + it.Length <= s) return Placement.At(it.Start, it.Length);
                        if (it.Start >= s) return Placement.At(it.Start + delta, it.Length);
                        // Sounding across the change: untied there, struck again after the new bars (D471's rule).
                        return Placement.Split(it.Start, s - it.Start, s + delta, it.Start + it.Length - s);
                    };
                    summary = $"{x} bar{(x == 1 ? "" : "s")} of {sigText} put in at bar {f + 1}; the music from there on moved {x} bar{(x == 1 ? "" : "s")} later"
                        + (r.PushAllChannels || everyChannel ? "" : $" on {ChannelWords(acted)}, the other channels' music kept where it stood in time")
                        + (cut ? ", the piece kept to its length." : ", bars added at the end.");
                    break;
                }
            }

            var fullAt = r.Mode == MeterRewriteMode.RebarAndFollowAccents
                ? LoudestStruck(measures, acted.Where(all.Contains), s, e) : null;
            Relay(composition, all, s, () =>
            {
                composition.RebuildBarsFrom(f, newMeters);
                for (int i = 0; i < newMeters.Count; i++) composition.Measures[f + i].SketchLeafId = newLeaves[i];
                tempoFollows();
            }, place);
            if (fullAt != null) FollowAccents(composition.Measures, fullAt);
            return new MeterRewriteResult(true, summary);
        }

        // ------------------------------------------------------------ the new accents (D596)

        /// <summary>
        /// Every note and chord struck on the channels from <paramref name="from"/> up to
        /// <paramref name="to"/>, by channel and time, with the loudest velocity its channel
        /// struck in the bar it stands in. One held into the bars from before is not struck there.
        /// </summary>
        private static Dictionary<(int Channel, ulong Start), int> LoudestStruck(IReadOnlyList<Measure> measures,
            IEnumerable<int> channels, ulong from, ulong to)
        {
            var found = new Dictionary<(int, ulong), int>();
            foreach (int ch in channels)
                foreach (var bar in Collect(measures, ch)
                    .Where(it => it.Head is ZyNote or ZyChord && it.Start >= from && it.Start < to)
                    .GroupBy(it => MeasureAt(measures, it.Start)))
                {
                    int loudest = bar.Max(it => MetricAccentLoudness.LoudestOf(it.Head));
                    foreach (var it in bar) found[(ch, it.Start)] = loudest;
                }
            return found;
        }

        /// <summary>Sets each of those notes and chords, with every tied piece of it, to the strength of its beat now.</summary>
        private static void FollowAccents(IReadOnlyList<Measure> measures, Dictionary<(int Channel, ulong Start), int> fullAt)
        {
            foreach (int ch in fullAt.Keys.Select(k => k.Channel).Distinct().ToList())
                foreach (var it in Collect(measures, ch))
                {
                    if (it.Head is not (ZyNote or ZyChord) || !fullAt.TryGetValue((ch, it.Start), out int full) || full <= 0) continue;
                    int velocity = MetricAccentLoudness.Softened(full, MetricAccentLoudness.StepsBelowStrongest(it.Head));
                    foreach (var piece in it.Segments) MetricAccentLoudness.Set(piece, velocity);
                }
        }

        private static ulong Shift(ulong t, long delta) => delta >= 0 ? t + (ulong)delta : t - Math.Min(t, (ulong)(-delta));

        private static string ChannelWords(IEnumerable<int> channels)
        {
            var list = channels.OrderBy(c => c).ToList();
            return list.Count == 1 ? $"channel {list[0]}" : $"channels {string.Join(", ", list)}";
        }

        private static List<int> AllChannels(Composition composition)
        {
            var set = new SortedSet<int>();
            foreach (var m in composition.Measures)
                foreach (var bar in m.ChannelBars)
                    if (bar != null) set.Add(bar.ChannelIndex);
            return set.ToList();
        }

        /// <summary>Music: a note, a chord, or a rest someone wrote — not unwritten time, not a marker.</summary>
        private static bool IsMusic(ChannelEvent e) => e switch
        {
            ZyNote or ZyChord => true,
            ZyRest rest => rest.SourceKind != EventSourceKind.Artifact,
            _ => false,
        };

        private static bool IsUnwritten(ChannelEvent e) => e is ZyArtifact || (e is ZyRest r && r.SourceKind == EventSourceKind.Artifact);

        // ------------------------------------------------------------ lifting and writing back

        private sealed class Item
        {
            public Item(ChannelEvent head, ulong start, ulong length) { Head = head; Start = start; Length = length; Segments.Add(head); }
            public ChannelEvent Head { get; }
            public List<ChannelEvent> Segments { get; } = new();
            public ulong Start { get; }
            public ulong Length { get; set; }
        }

        private readonly record struct Placement(bool Keep, ulong Start, ulong Length, ulong? TailStart, ulong TailLength)
        {
            public static Placement At(ulong start, ulong length) => new(true, start, length, null, 0);
            public static Placement Split(ulong start, ulong length, ulong tailStart, ulong tailLength) => new(true, start, length, tailStart, tailLength);
            public static readonly Placement Dropped = new(false, 0, 0, null, 0);
        }

        /// <summary>
        /// Lifts every item that reaches <paramref name="from"/> or later off every channel, lets
        /// <paramref name="restructure"/> change the bars, and writes each item back where
        /// <paramref name="place"/> says — notes and chords split at the new bar lines and tied,
        /// rests split, markers whole — then fills every gap with unwritten time.
        /// </summary>
        private static void Relay(Composition composition, IReadOnlyList<int> channels, ulong from,
            Action restructure, Func<int, Item, Placement> place)
        {
            var lifted = new List<(int Channel, Item Item)>();
            foreach (int ch in channels)
            {
                foreach (var it in Collect(composition.Measures, ch))
                {
                    bool reaches = it.Length == 0 ? it.Start >= from : it.Start + it.Length > from;
                    if (!reaches) continue;
                    foreach (var seg in it.Segments) seg.OwningBar?.RemoveEvent(seg);
                    if (!IsUnwritten(it.Head)) lifted.Add((ch, it));
                }
            }

            restructure();

            var measures = composition.Measures;
            ulong end = measures.Count == 0 ? 0 : measures[^1].EndTime;
            foreach (var (ch, it) in lifted)
            {
                var p = place(ch, it);
                if (!p.Keep) continue;
                Write(measures, ch, it.Head, p.Start, p.Length, end, fresh: false);
                if (p.TailStart is ulong tail && p.TailLength > 0)
                    Write(measures, ch, CopyOf(it.Head), tail, p.TailLength, end, fresh: true);
            }

            FillGaps(composition, from);
        }

        // A channel's events as items in time order: a note or chord with every segment of its
        // tied chain, anything else alone. Spans are read before anything moves.
        private static List<Item> Collect(IReadOnlyList<Measure> measures, int channel)
        {
            var events = new List<(ChannelEvent Evt, ulong Abs)>();
            foreach (var m in measures)
                if (m.GetChannelBar(channel) is { } bar)
                    foreach (var evt in bar.Events) events.Add((evt, evt.AbsoluteStartTime));
            events = events.OrderBy(x => x.Abs).ToList();

            var items = new List<Item>();
            var consumed = new HashSet<ChannelEvent>();
            for (int i = 0; i < events.Count; i++)
            {
                var (evt, abs) = events[i];
                if (consumed.Contains(evt)) continue;
                var item = new Item(evt, abs, evt.MetricChronons ?? 0UL);
                var cur = evt;
                ulong curEnd = abs + (evt.MetricChronons ?? 0UL);
                while (TieOf(cur).HasFlag(TieFlags.Right))
                {
                    ChannelEvent? next = null;
                    for (int j = i + 1; j < events.Count; j++)
                    {
                        if (events[j].Abs > curEnd) break;
                        if (events[j].Abs < curEnd) continue;
                        var cand = events[j].Evt;
                        if (!consumed.Contains(cand) && TieOf(cand).HasFlag(TieFlags.Left) && SamePitches(cur, cand)) { next = cand; break; }
                    }
                    if (next == null) break;
                    consumed.Add(next);
                    item.Segments.Add(next);
                    ulong len = next.MetricChronons ?? 0UL;
                    item.Length += len;
                    curEnd += len;
                    cur = next;
                }
                items.Add(item);
            }
            return items;
        }

        private static TieFlags TieOf(ChannelEvent e) => e switch
        {
            ZyNote n => n.Tie,
            ZyChord c => c.Tie,
            _ => TieFlags.None,
        };

        private static bool SamePitches(ChannelEvent a, ChannelEvent b) => (a, b) switch
        {
            (ZyNote x, ZyNote y) => x.MidiNoteNum == y.MidiNoteNum,
            (ZyChord x, ZyChord y) => x.Notes.Select(n => n.MidiNoteNum).OrderBy(p => p).SequenceEqual(y.Notes.Select(n => n.MidiNoteNum).OrderBy(p => p)),
            _ => false,
        };

        // Writes one item at an absolute time: notes and chords as tied pieces at the bar lines
        // (the head keeps its identity), rests as pieces, anything else whole. Nothing is written
        // at or after the last bar's end.
        private static void Write(IReadOnlyList<Measure> measures, int channel, ChannelEvent head, ulong start, ulong length, ulong end, bool fresh)
        {
            if (start >= end && !(length == 0 && start == end)) return;
            if (length > 0 && start + length > end) length = end - start;

            if (head is ZyNote or ZyChord or ZyRest && length > 0)
            {
                var pieces = new List<(ulong Start, ulong Length)>();
                ulong pos = start, remaining = length;
                while (remaining > 0)
                {
                    var m = MeasureAt(measures, pos);
                    if (m == null) break;
                    ulong slice = Math.Min(remaining, m.EndTime - pos);
                    pieces.Add((pos, slice));
                    pos += slice;
                    remaining -= slice;
                }
                for (int i = 0; i < pieces.Count; i++)
                {
                    var seg = i == 0 ? head : CopyOf(head);
                    seg.MetricChronons = pieces[i].Length;
                    seg.MetricLength = Duration.WrittenValueFor(pieces[i].Length);
                    if (head is not ZyRest)
                    {
                        var tie = pieces.Count == 1 ? TieFlags.None
                            : i == 0 ? TieFlags.Right
                            : i == pieces.Count - 1 ? TieFlags.Left
                            : TieFlags.Both;
                        SetTie(seg, tie);
                    }
                    Place(measures, channel, seg, pieces[i].Start);
                }
                return;
            }

            var at = MeasureAt(measures, Math.Min(start, end == 0 ? 0 : end - 1));
            if (at == null) return;
            Place(measures, channel, head, Math.Min(start, at.EndTime - 1));
        }

        private static void SetTie(ChannelEvent e, TieFlags tie)
        {
            switch (e)
            {
                case ZyNote n: n.Tie = tie; break;
                case ZyChord c: c.Tie = tie; break;
            }
        }

        // A fresh copy of an event for a further piece: a note keeps pitch, voice and marks; a chord
        // its notes; a rest its kind; anything else is cloned when it can be.
        private static ChannelEvent CopyOf(ChannelEvent head)
        {
            switch (head)
            {
                case ZyNote note:
                    return new ZyNote(0UL, Math.Max(1UL, note.MetricChronons ?? 1UL), note.MidiNoteNum, note.Velocity, note.Channel, note.SourceKind)
                    {
                        Accidental = note.Accidental,
                        IsSpellingManual = note.IsSpellingManual,
                        AlteredByUser = note.AlteredByUser,
                        Role = note.Role,
                        Provenance = note.Provenance,
                        Annotation = note.Annotation,
                        ProgenitorLink = note.ProgenitorLink,
                        OffVelocity = note.OffVelocity,
                        IsMuted = note.IsMuted,
                    };
                case ZyChord chord:
                    return (ZyChord)chord.Clone();
                case ZyRest rest:
                    return new ZyRest(0UL, Math.Max(1UL, rest.MetricChronons ?? 1UL), rest.Channel, rest.SourceKind) { IsMuted = rest.IsMuted };
                case ICloneable cloneable when cloneable.Clone() is ChannelEvent copy:
                    return copy;
                default:
                    return head;
            }
        }

        private static void Place(IReadOnlyList<Measure> measures, int channel, ChannelEvent evt, ulong abs)
        {
            var m = MeasureAt(measures, abs);
            if (m == null) return;
            if (channel >= m.ChannelCount) m.ResizeChannels(channel + 1);
            var bar = m.GetChannelBar(channel);
            if (bar == null)
            {
                bar = new ChannelBar_Voice(channel, m.MeasureNumber);
                m.SetChannelBar(channel, bar);
            }
            evt.StartTime = abs - m.StartTime;
            evt.MeasureNumber = m.MeasureNumber;
            bar.AddEventDirect(evt);
        }

        private static Measure? MeasureAt(IReadOnlyList<Measure> measures, ulong abs)
        {
            int lo = 0, hi = measures.Count - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                var m = measures[mid];
                if (abs < m.StartTime) hi = mid - 1;
                else if (abs >= m.EndTime) lo = mid + 1;
                else return m;
            }
            return null;
        }

        // Every voice bar from the bar holding `from` on: the time no note, chord or rest covers
        // is written as unwritten time (D363: a channel has no undefined region).
        private static void FillGaps(Composition composition, ulong from)
        {
            foreach (var m in composition.Measures)
            {
                if (m.EndTime <= from || m.Duration == 0) continue;
                foreach (var bar in m.ChannelBars.ToList())
                {
                    if (bar is not ChannelBar_Voice voice) continue;
                    var covered = voice.Events
                        .Where(ev => (ev.MetricChronons ?? 0UL) > 0 && !IsUnwritten(ev))
                        .Select(ev => (Start: ev.StartTime, End: ev.StartTime + ev.MetricChronons!.Value))
                        .OrderBy(x => x.Start)
                        .ToList();
                    foreach (var old in voice.Events.Where(IsUnwritten).ToList()) voice.RemoveEvent(old);
                    ulong pos = 0;
                    foreach (var (start, stop) in covered)
                    {
                        if (start > pos) AddArtifact(composition, m, voice, pos, start - pos);
                        if (stop > pos) pos = stop;
                    }
                    if (pos < m.Duration) AddArtifact(composition, m, voice, pos, m.Duration - pos);
                }
            }
        }

        private static void AddArtifact(Composition composition, Measure m, ChannelBar_Voice bar, ulong offset, ulong length)
        {
            var artifact = new ZyArtifact(offset, length, bar.ChannelIndex)
            {
                MeasureNumber = m.MeasureNumber,
                Composition = composition,
            };
            bar.AddEventDirect(artifact);
        }
    }
}
