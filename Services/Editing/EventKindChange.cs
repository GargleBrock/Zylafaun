using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>The three kinds an event of the roll can be changed among (D452).</summary>
    public enum EventKind { Note, Rest, Artifact }

    /// <summary>
    /// What <see cref="EventKindChange.Change"/> did: the events replaced, old to new, and
    /// how many members of the group were left as they were and why.
    /// </summary>
    public sealed class EventKindChangeResult
    {
        /// <summary>Each event replaced, with the event that took its place.</summary>
        public List<(ChannelEvent Old, ChannelEvent New)> Changed { get; } = new();

        /// <summary>
        /// Members that were already of the kind asked for. A chord counts as notes: it is
        /// left as it is when notes are asked for.
        /// </summary>
        public int AlreadyOfKind { get; set; }

        /// <summary>
        /// Rests and artifacts made notes at the pitch of the first note AFTER them on their
        /// channel, there being none before them (D452 fourth amendment).
        /// </summary>
        public int FromNoteAfter { get; set; }

        /// <summary>
        /// Rests and artifacts made notes at middle C, there being no note on their channel
        /// before or after them (D452 fourth amendment).
        /// </summary>
        public int AtMiddleC { get; set; }

        /// <summary>Members the change does not reach: the events of an a-metric channel.</summary>
        public int NotChangeable { get; set; }

        /// <summary>The channels on which an event was replaced.</summary>
        public HashSet<int> Channels { get; } = new();

        /// <summary>
        /// One line saying what happened, for the status line and the Inspector:
        /// "3 rests changed to notes. 1 took the pitch of the note after it: no note before
        /// it on its channel."
        /// </summary>
        public string Describe(EventKind target)
        {
            string to = EventKindChange.Plural(target);
            var parts = new List<string>();
            int notes = Changed.Count(c => c.Old is ZyNote);
            int chords = Changed.Count(c => c.Old is ZyChord);
            int rests = Changed.Count(c => c.Old is ZyRest);
            int artifacts = Changed.Count(c => c.Old is ZyArtifact);
            if (notes > 0) parts.Add(EventKindChange.Count(notes, EventKind.Note));
            if (chords > 0) parts.Add(chords == 1 ? "1 chord" : $"{chords} chords");
            if (rests > 0) parts.Add(EventKindChange.Count(rests, EventKind.Rest));
            if (artifacts > 0) parts.Add(EventKindChange.Count(artifacts, EventKind.Artifact));

            string text = Changed.Count == 0
                ? $"Nothing changed to {to}."
                : $"{Join(parts)} changed to {to}.";
            if (FromNoteAfter > 0)
                text += FromNoteAfter == 1
                    ? " 1 took the pitch of the note after it: no note before it on its channel."
                    : $" {FromNoteAfter} took the pitch of the note after them: no note before them on their channel.";
            if (AtMiddleC > 0)
                text += AtMiddleC == 1
                    ? " 1 took middle C: no note on its channel."
                    : $" {AtMiddleC} took middle C: no note on their channel.";
            if (AlreadyOfKind > 0)
                text += $" {AlreadyOfKind} already {(AlreadyOfKind == 1 && target != EventKind.Note ? EventKindChange.Singular(target) : to)}.";
            if (NotChangeable > 0)
                text += $" {NotChangeable} on an a-metric channel, not changed.";
            return text;
        }

        private static string Join(List<string> parts) => parts.Count switch
        {
            0 => "",
            1 => parts[0],
            2 => $"{parts[0]} and {parts[1]}",
            _ => string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1]
        };
    }

    /// <summary>
    /// D452 (his order 2026-11-06): with several events selected, the Event Data window's
    /// Type list changes every one of them. Notes become rests or artifacts of the same span,
    /// in place; a rest or an artifact becomes a note at the pitch of the note before it on
    /// its channel (his words: "the rests or artifacts are transformed to notes with the
    /// pitches of their previous note"). His first rule left one with no note before it as it
    /// was; the fourth amendment replaced that: "If there's no note prior to the rest being
    /// converted and there is one after the conversion attempt, it should take the value of
    /// the one after. If there is neither, it should take the value of middle C." The same
    /// rule serves the window opened on one event. Lives here, not in the window, so a caller
    /// with no window can do it (D78).
    /// </summary>
    public static class EventKindChange
    {
        /// <summary>Middle C, the pitch a rest takes on a channel with no note (D452 fourth amendment).</summary>
        public const int MiddleC = 60;

        /// <summary>The velocity of that note: what a note drawn by hand or made by the keypad gets.</summary>
        public const int MiddleCVelocity = 80;

        /// <summary>The kind of an event the change reaches; null for anything else (an a-metric event, a marker).</summary>
        public static EventKind? KindOf(ChannelEvent evt) => evt switch
        {
            ZyNote or ZyChord => EventKind.Note,
            ZyRest => EventKind.Rest,
            ZyArtifact => EventKind.Artifact,
            _ => null
        };

        public static string Singular(EventKind kind) => kind switch
        {
            EventKind.Note => "note",
            EventKind.Rest => "rest",
            _ => "artifact"
        };

        public static string Plural(EventKind kind) => Singular(kind) + "s";

        /// <summary>"1 note", "3 rests".</summary>
        public static string Count(int n, EventKind kind) => $"{n} {(n == 1 ? Singular(kind) : Plural(kind))}";

        /// <summary>
        /// Changes every event of <paramref name="events"/> that can be changed to
        /// <paramref name="target"/>, in the bars of <paramref name="measures"/>. Each
        /// replacement keeps the old event's start, length, channel and bar; it keeps the
        /// old event's creation kind and carries the altered-by-user mark (D141).
        /// <list type="bullet">
        /// <item>To a REST or an ARTIFACT: a note tied over bar lines goes whole, every part
        /// of its tied chain, whether or not every part was selected — the held note is one
        /// event (D362 first amendment), as Delete and the keypad keys treat it. A chord
        /// becomes one rest or artifact of its span. Ties from what vanishes to notes that
        /// stay (a chord tone included, D445 first amendment) are taken off those notes.</item>
        /// <item>To a NOTE: the pitch and velocity of the last note starting before the
        /// event on its channel, read from the channel as it stood before this change (a
        /// chord does not count). With none before it, those of the first note starting after
        /// it (<see cref="EventKindChangeResult.FromNoteAfter"/>); with no note on the channel
        /// at all, middle C at velocity 80 (<see cref="EventKindChangeResult.AtMiddleC"/>).
        /// The new note is struck, not tied to its neighbours. A chord is left as it is.</item>
        /// <item>An event of an a-metric channel is left as it is and
        /// counted in <see cref="EventKindChangeResult.NotChangeable"/>.</item>
        /// </list>
        /// Nothing here records an undo step: the caller opens one scope over
        /// <see cref="ChannelsOf"/> the group first.
        /// </summary>
        public static EventKindChangeResult Change(IReadOnlyList<Measure> measures, IEnumerable<ChannelEvent> events, EventKind target)
        {
            var result = new EventKindChangeResult();
            var picked = events.Where(e => e != null).Distinct().ToList();
            if (picked.Count == 0) return result;

            // The channels' notes and chords as they stand before anything is replaced: the
            // pitch a rest takes, the tied chains, and the neighbours whose ties come off.
            var notesBefore = new Dictionary<int, List<ZyNote>>();
            var chordsBefore = new Dictionary<int, List<ZyChord>>();
            foreach (int ch in picked.Select(e => e.Channel).Distinct())
            {
                notesBefore[ch] = NoteTies.OrderedNotesOnChannel(measures, ch);
                chordsBefore[ch] = NoteTies.OrderedChordsOnChannel(measures, ch);
            }

            // A held note goes whole (D362 first amendment).
            var group = new List<ChannelEvent>();
            var seen = new HashSet<ChannelEvent>(ReferenceEqualityComparer.Instance);
            foreach (var evt in picked)
            {
                IEnumerable<ChannelEvent> members = target != EventKind.Note && evt is ZyNote note
                    ? NoteTies.Chain(note, notesBefore[evt.Channel])
                    : new[] { evt };
                foreach (var m in members)
                    if (seen.Add(m)) group.Add(m);
            }
            group = group.OrderBy(e => e.Channel).ThenBy(e => e.AbsoluteStartTime).ToList();
            var touchedBars = new HashSet<ChannelBar>(ReferenceEqualityComparer.Instance);

            foreach (var old in group)
            {
                var kind = KindOf(old);
                var bar = FindBar(measures, old);
                if (bar == null) continue;   // no longer in the piece: nothing to change
                if (kind == null || bar is ChannelBar_AMetricVoice)
                {
                    result.NotChangeable++;
                    continue;
                }
                if (kind == target)
                {
                    result.AlreadyOfKind++;
                    continue;
                }

                ChannelEvent made;
                if (target == EventKind.Note)
                {
                    var channelNotes = notesBefore[old.Channel];
                    var source = channelNotes.LastOrDefault(n => n.AbsoluteStartTime < old.AbsoluteStartTime);
                    if (source == null)
                    {
                        source = channelNotes.FirstOrDefault(n => n.AbsoluteStartTime > old.AbsoluteStartTime);
                        if (source != null) result.FromNoteAfter++;
                        else result.AtMiddleC++;
                    }
                    made = new ZyNote(old.AbsoluteStartTime, old.MetricChronons ?? 1UL,
                        pitch: source?.MidiNoteNum ?? MiddleC, velocity: source?.Velocity ?? MiddleCVelocity,
                        channel: old.Channel)
                    {
                        MeasureNumber = old.MeasureNumber,
                        Composition = old.Composition
                    };
                }
                else
                {
                    if (old is ZyNote vanishing)
                        BreakTies(vanishing, notesBefore[old.Channel], chordsBefore[old.Channel]);
                    else if (old is ZyChord chord)
                        foreach (var tone in chord.Notes)
                            BreakChordToneTies(chord, tone, notesBefore[old.Channel], chordsBefore[old.Channel]);
                    made = target == EventKind.Rest
                        ? new ZyRest
                        {
                            AbsoluteStartTime = old.AbsoluteStartTime,
                            MetricChronons = old.MetricChronons ?? 1UL,
                            Channel = old.Channel,
                            MeasureNumber = old.MeasureNumber,
                            Composition = old.Composition
                        }
                        : new ZyArtifact(old.AbsoluteStartTime, old.MetricChronons ?? 1UL, old.Channel)
                        {
                            MeasureNumber = old.MeasureNumber,
                            Composition = old.Composition
                        };
                }

                // The constructors take the start as the time WITHIN the bar; the absolute
                // start handed to them is right only in a bar starting at 0. The replacement
                // goes into the old event's bar, so it takes the old event's time in it.
                made.StartTime = old.StartTime;

                // D141: the change is the user's alteration; the replacement keeps the
                // original's creation kind and carries the altered mark.
                made.SourceKind = old.SourceKind;
                made.AlteredByUser = true;

                bar.RemoveEvent(old);
                bar.AddEventDirect(made);
                result.Changed.Add((old, made));
                result.Channels.Add(old.Channel);
                touchedBars.Add(bar);
            }

            // D542: a replacement standing in a tuplet is written as its plain value with its
            // group's number, as every member is (D454 second amendment); it was left with no
            // written value, so the Notation could not read it as a member.
            foreach (var bar in touchedBars)
                TupletGroups.NotateMembers(bar);
            return result;
        }

        /// <summary>The channels the events of <paramref name="events"/> lie on, each once.</summary>
        public static List<int> ChannelsOf(IEnumerable<ChannelEvent> events)
            => events.Select(e => e.Channel).Distinct().OrderBy(c => c).ToList();

        /// <summary>The bar of <paramref name="measures"/> holding <paramref name="evt"/>, or null.</summary>
        private static ChannelBar? FindBar(IReadOnlyList<Measure> measures, ChannelEvent evt)
        {
            foreach (var measure in measures)
            {
                var bar = measure.GetChannelBar(evt.Channel);
                if (bar != null && bar.Events.Contains(evt)) return bar;
            }
            return null;
        }

        /// <summary>
        /// Takes the tie off each note (or chord tone, D445 first amendment) tied to
        /// <paramref name="vanishing"/>, before it is replaced by a rest or an artifact.
        /// A partner that is itself replaced loses the flag too, which does no harm.
        /// </summary>
        private static void BreakTies(ZyNote vanishing, IReadOnlyList<ZyNote> ordered, IReadOnlyList<ZyChord> chords)
        {
            if (vanishing.TiedRight)
            {
                var right = NoteTies.Neighbor(vanishing, ordered, TieFlags.Right)
                    ?? NoteTies.ChordNeighbor(vanishing, chords, TieFlags.Right)?.Tone;
                if (right != null) right.TiedLeft = false;
            }
            if (vanishing.TiedLeft)
            {
                var left = NoteTies.Neighbor(vanishing, ordered, TieFlags.Left)
                    ?? NoteTies.ChordNeighbor(vanishing, chords, TieFlags.Left)?.Tone;
                if (left != null) left.TiedRight = false;
            }
        }

        /// <summary>
        /// The same for one note of a vanishing chord, found by the CHORD's timing — a
        /// chord's notes carry pitch and velocity, their own timing fields are not kept
        /// (ZyChord), so reading them, as <see cref="BreakTies"/> does for a note, found no
        /// partner (found 2026-11-08 with D445 second amendment). Only a note tied on its own
        /// is untied: where the whole chord is tied on that side (a held chord, D386) the
        /// chord's tie is the lane's business.
        /// </summary>
        private static void BreakChordToneTies(ZyChord chord, ZyNote tone, IReadOnlyList<ZyNote> ordered, IReadOnlyList<ZyChord> chords)
        {
            if (tone.TiedRight && (chord.Tie & TieFlags.Right) == 0
                && NoteTies.ChordToneNeighbor(chord, tone, ordered, chords, TieFlags.Right) is { } right)
                right.Partner.TiedLeft = false;
            if (tone.TiedLeft && (chord.Tie & TieFlags.Left) == 0
                && NoteTies.ChordToneNeighbor(chord, tone, ordered, chords, TieFlags.Left) is { } left)
                left.Partner.TiedRight = false;
        }
    }
}
