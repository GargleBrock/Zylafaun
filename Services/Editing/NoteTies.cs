using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// Tying a note to the note of the same pitch that touches it (D431 second amendment,
    /// his order 2026-11-03): "If there is a note of the same pitch immediately to the left
    /// of a selected note, the TieLeft button should become enabled. When clicked, it should
    /// tie the selected note to that note that was immediately before it", and the same to
    /// the right with TieRight — and untying it again with the same key ("let's have the
    /// keys untie when they're applied to an already tied note").
    ///
    /// A tie is the representation the program already uses for a note carried over a bar
    /// line: two notes on one channel at one pitch, the first ending where the second
    /// begins, the first carrying <see cref="TieFlags.Right"/> and the second
    /// <see cref="TieFlags.Left"/>. Playback sounds such a chain as one note and the piano
    /// roll draws it as one. Nothing new is stored.
    ///
    /// Taking its arguments explicitly, it runs with no window (D78); the piano-roll lane
    /// wraps it in an undo step, and the keypad asks it whether a tie key can act.
    /// </summary>
    public static class NoteTies
    {
        /// <summary>
        /// The notes of <paramref name="channel"/> in <paramref name="measures"/>, in start
        /// order — the list the other methods here read. Notes with no metric length (the
        /// a-metric ones) are left out: they take no ties.
        /// </summary>
        public static List<ZyNote> OrderedNotesOnChannel(IEnumerable<Measure> measures, int channel)
        {
            var notes = new List<ZyNote>();
            foreach (var measure in measures)
            {
                var bar = measure.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var e in bar.Events)
                    if (e is ZyNote n && n.MetricChronons is > 0) notes.Add(n);
            }
            return notes
                .OrderBy(n => n.AbsoluteStartTime)
                .ThenBy(n => n.EventId)
                .ToList();
        }

        /// <summary>
        /// Every note of the tied chain <paramref name="note"/> belongs to, in order: walks
        /// left to the chain's first note through reciprocal Right/Left ties at one pitch
        /// with no gap, then right to its last. Just <paramref name="note"/> when it is not
        /// tied, or not in <paramref name="ordered"/>.
        /// </summary>
        public static List<ZyNote> Chain(ZyNote note, IReadOnlyList<ZyNote> ordered)
        {
            int idx = -1;
            for (int i = 0; i < ordered.Count; i++)
                if (ReferenceEquals(ordered[i], note)) { idx = i; break; }
            if (idx < 0) return new List<ZyNote> { note };

            int head = idx;
            while (head > 0 && LinksForward(ordered[head - 1], ordered[head]))
                head--;

            var chain = new List<ZyNote> { ordered[head] };
            int t = head;
            while (t + 1 < ordered.Count && LinksForward(ordered[t], ordered[t + 1]))
            {
                chain.Add(ordered[t + 1]);
                t++;
            }
            return chain;
        }

        /// <summary>What a tie key did.</summary>
        public enum TieChange { None, Tied, Untied }

        /// <summary>
        /// The note touching <paramref name="note"/> on <paramref name="side"/> at the same
        /// pitch, or null when there is none. <paramref name="side"/> is
        /// <see cref="TieFlags.Left"/> for the note just BEFORE (TieLeft) and
        /// <see cref="TieFlags.Right"/> for the note just AFTER (TieRight). "Just before" is
        /// a note of the same pitch ending exactly where this one begins; "just after", one
        /// beginning exactly where it ends — with no gap, so a rest between them, however
        /// short, means there is none. Whether the two are already tied is not asked.
        /// </summary>
        public static ZyNote? Neighbor(ZyNote note, IReadOnlyList<ZyNote> ordered, TieFlags side)
        {
            if (note == null || note.MetricChronons is not > 0) return null;

            if (side == TieFlags.Left)
                return ordered.FirstOrDefault(n =>
                    !ReferenceEquals(n, note)
                    && n.MidiNoteNum == note.MidiNoteNum
                    && n.AbsoluteStartTime + (n.MetricChronons ?? 0) == note.AbsoluteStartTime);
            if (side == TieFlags.Right)
            {
                ulong end = note.AbsoluteStartTime + (note.MetricChronons ?? 0);
                return ordered.FirstOrDefault(n =>
                    !ReferenceEquals(n, note)
                    && n.MidiNoteNum == note.MidiNoteNum
                    && n.AbsoluteStartTime == end);
            }
            return null;
        }

        /// <summary>
        /// The chords of <paramref name="channel"/> in <paramref name="measures"/>, in start
        /// order, for <see cref="ChordNeighbor"/>.
        /// </summary>
        public static List<ZyChord> OrderedChordsOnChannel(IEnumerable<Measure> measures, int channel)
        {
            var chords = new List<ZyChord>();
            foreach (var measure in measures)
            {
                var bar = measure.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var e in bar.Events)
                    if (e is ZyChord c && c.MetricChronons is > 0) chords.Add(c);
            }
            return chords.OrderBy(c => c.AbsoluteStartTime).ToList();
        }

        /// <summary>
        /// The note of a CHORD touching <paramref name="note"/> on <paramref name="side"/> at
        /// the same pitch: a chord ending exactly where the note begins (Left) or beginning
        /// exactly where it ends (Right) that holds the note's pitch — with the chord, whose
        /// timing is its notes' (D445 first amendment, his words 2026-11-05: "the chord may
        /// end while one of its notes continues by way of a tie"). Null when there is none.
        /// </summary>
        public static (ZyNote Tone, ZyChord Chord)? ChordNeighbor(ZyNote note, IReadOnlyList<ZyChord>? chords, TieFlags side)
        {
            if (chords == null || note == null || note.MetricChronons is not > 0) return null;
            ulong start = note.AbsoluteStartTime;
            ulong end = start + note.MetricChronons.Value;
            foreach (var chord in chords)
            {
                if (chord.MetricChronons is not ulong length || length == 0) continue;
                bool touches = side == TieFlags.Left
                    ? chord.AbsoluteStartTime + length == start
                    : side == TieFlags.Right && chord.AbsoluteStartTime == end;
                if (!touches) continue;
                var tone = chord.Notes.FirstOrDefault(t => t.MidiNoteNum == note.MidiNoteNum);
                if (tone != null) return (tone, chord);
            }
            return null;
        }

        /// <summary>
        /// Whether a tie key can act on <paramref name="note"/>: it is tied on that side
        /// (the key unties it), or a note of the same pitch touches it there — a note, or
        /// one note of a chord in <paramref name="chords"/> (the key ties them).
        /// </summary>
        public static bool CanToggle(ZyNote note, IReadOnlyList<ZyNote> ordered, TieFlags side,
            IReadOnlyList<ZyChord>? chords = null)
            => note != null && (HasTie(note, side) || Neighbor(note, ordered, side) != null
                                || ChordNeighbor(note, chords, side) != null);

        /// <summary>
        /// A tie key pressed on <paramref name="note"/> (D431 second amendment and its
        /// UNTIE, his word 2026-11-03: "let's have the keys untie when they're applied to an
        /// already tied note"). The key acts on the note's own edge on
        /// <paramref name="side"/>: tied there, the tie is taken off both notes; not tied
        /// and a same-pitch note touching there, the two are tied — the earlier takes a
        /// Right tie, the later a Left tie. <see cref="TieChange.None"/>, nothing changed,
        /// when neither applies. With <paramref name="chords"/> given, the touching note may
        /// be one note of a chord (D445 first amendment): that note alone takes the tie, so
        /// the chord ends while its note carries on, or a note carries on into one note of a
        /// chord; the chord's own marks are not changed.
        /// </summary>
        public static TieChange Toggle(ZyNote note, IReadOnlyList<ZyNote> ordered, TieFlags side,
            IReadOnlyList<ZyChord>? chords = null)
        {
            if (note == null || (side != TieFlags.Left && side != TieFlags.Right)) return TieChange.None;
            var neighbor = Neighbor(note, ordered, side);
            ChannelBar? neighborBar = neighbor?.OwningBar;
            if (neighbor == null && ChordNeighbor(note, chords, side) is { } inChord)
            {
                neighbor = inChord.Tone;
                neighborBar = inChord.Chord.OwningBar;
            }
            TieFlags facing = side == TieFlags.Left ? TieFlags.Right : TieFlags.Left;

            if (HasTie(note, side))
            {
                RemoveTie(note, side);
                if (neighbor != null) RemoveTie(neighbor, facing);
                Announce(note, neighborBar);
                return TieChange.Untied;
            }

            if (neighbor == null) return TieChange.None;
            AddTie(note, side);
            AddTie(neighbor, facing);
            Announce(note, neighborBar);
            return TieChange.Tied;
        }

        /// <summary>
        /// The same-pitch note touching ONE NOTE OF A CHORD on <paramref name="side"/> (D445
        /// second amendment, his "chord note tying", 2026-11-08): the plain note ending
        /// exactly where the chord begins (Left) or beginning exactly where it ends (Right),
        /// else the note of that pitch in another chord touching it there. The chord's own
        /// timing is the tone's. Whether the two are tied already is not asked. Null when
        /// there is none.
        /// </summary>
        public static (ZyNote Partner, ChannelBar? Bar)? ChordToneNeighbor(ZyChord chord, ZyNote tone,
            IReadOnlyList<ZyNote> ordered, IReadOnlyList<ZyChord>? chords, TieFlags side)
        {
            if (chord == null || tone == null || chord.MetricChronons is not ulong length || length == 0) return null;
            if (side != TieFlags.Left && side != TieFlags.Right) return null;
            ulong start = chord.AbsoluteStartTime;
            ulong end = start + length;
            int pitch = tone.MidiNoteNum;

            var plain = side == TieFlags.Left
                ? ordered.FirstOrDefault(n => n.MidiNoteNum == pitch
                                              && n.AbsoluteStartTime + (n.MetricChronons ?? 0) == start)
                : ordered.FirstOrDefault(n => n.MidiNoteNum == pitch && n.AbsoluteStartTime == end);
            if (plain != null) return (plain, plain.OwningBar);

            if (chords == null) return null;
            foreach (var other in chords)
            {
                if (ReferenceEquals(other, chord) || other.MetricChronons is not ulong otherLength || otherLength == 0) continue;
                bool touches = side == TieFlags.Left
                    ? other.AbsoluteStartTime + otherLength == start
                    : other.AbsoluteStartTime == end;
                if (!touches) continue;
                var partner = other.Notes.FirstOrDefault(t => t.MidiNoteNum == pitch);
                if (partner != null) return (partner, other.OwningBar);
            }
            return null;
        }

        /// <summary>
        /// Whether a tie key can act on <paramref name="tone"/>, one note of
        /// <paramref name="chord"/> selected by itself (D445 second amendment): the tone is
        /// tied on that side on its own (the key unties it), or a same-pitch note — plain, or
        /// in a chord — touches the chord there (the key ties them). Never where the WHOLE
        /// chord is tied on that side (a chord held over a bar line, D386): there the tone
        /// is part of one held chord and goes with it.
        /// </summary>
        public static bool CanToggleChordTone(ZyChord chord, ZyNote tone, IReadOnlyList<ZyNote> ordered,
            TieFlags side, IReadOnlyList<ZyChord>? chords)
        {
            if (chord == null || tone == null || (side != TieFlags.Left && side != TieFlags.Right)) return false;
            if (!chord.Notes.Any(t => ReferenceEquals(t, tone))) return false;
            if ((chord.Tie & side) != 0) return false;
            return HasTie(tone, side) || ChordToneNeighbor(chord, tone, ordered, chords, side) != null;
        }

        /// <summary>
        /// A tie key pressed with one note of a chord selected (D445 second amendment, his
        /// "chord note tying", 2026-11-08; the first amendment's choice (a) — the keys acting
        /// from a plain note's side only — ended). As <see cref="Toggle"/> for a note: tied
        /// on that side, the tie comes off the tone and its partner; otherwise the tone and
        /// the same-pitch note touching the chord there are tied, the earlier taking Right,
        /// the later Left. The partner may be a plain note or one note of the next or
        /// previous chord, so one voice of a chord carries on into the next chord while the
        /// others are struck again. Neither chord's own marks change.
        /// </summary>
        public static TieChange ToggleChordTone(ZyChord chord, ZyNote tone, IReadOnlyList<ZyNote> ordered,
            TieFlags side, IReadOnlyList<ZyChord>? chords)
        {
            if (!CanToggleChordTone(chord, tone, ordered, side, chords)) return TieChange.None;
            var neighbor = ChordToneNeighbor(chord, tone, ordered, chords, side);
            TieFlags facing = side == TieFlags.Left ? TieFlags.Right : TieFlags.Left;

            if (HasTie(tone, side))
            {
                RemoveTie(tone, side);
                if (neighbor is { } was) RemoveTie(was.Partner, facing);
                AnnounceBars(chord.OwningBar, neighbor?.Bar);
                return TieChange.Untied;
            }

            if (neighbor is not { } next) return TieChange.None;
            AddTie(tone, side);
            AddTie(next.Partner, facing);
            AnnounceBars(chord.OwningBar, next.Bar);
            return TieChange.Tied;
        }

        private static void AnnounceBars(ChannelBar? first, ChannelBar? second)
        {
            first?.AnnounceEventChangedInPlace();
            if (second != null && !ReferenceEquals(second, first)) second.AnnounceEventChangedInPlace();
        }

        /// <summary>
        /// A tie is a change in place, which a bar does not announce by itself: the bars of
        /// both notes are told, so the notation tab redraws (his report 2026-11-03: the tie
        /// changes "do not appear in the notation window. Or at least they certainly don't
        /// appear reliably"). A chord's note is in no bar itself; its chord's bar is told.
        /// </summary>
        private static void Announce(ZyNote note, ChannelBar? neighborBar)
        {
            var bar = note.OwningBar;
            bar?.AnnounceEventChangedInPlace();
            if (neighborBar != null && !ReferenceEquals(neighborBar, bar)) neighborBar.AnnounceEventChangedInPlace();
        }

        private static bool LinksForward(ZyNote a, ZyNote b) =>
            HasTie(a, TieFlags.Right) && HasTie(b, TieFlags.Left)
            && a.MidiNoteNum == b.MidiNoteNum
            && a.AbsoluteStartTime + (a.MetricChronons ?? 0) == b.AbsoluteStartTime;

        private static bool HasTie(ZyNote note, TieFlags tie)
            => (note.Tie & tie) == tie;

        private static void AddTie(ZyNote note, TieFlags tie) => note.Tie |= tie;

        private static void RemoveTie(ZyNote note, TieFlags tie) => note.Tie &= ~tie;
    }
}
