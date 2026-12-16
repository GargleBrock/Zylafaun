using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Ruling D386 with its first amendment (2026-10-20): a chord is tied exactly as a
    /// note is. A chord crossing a bar line is stored as one segment per bar, each
    /// segment holding the same pitches, joined by its <see cref="ZyChord.Tie"/> flags,
    /// and is played once, moved, stretched and deleted as one. The helpers here are the
    /// chord's counterparts of the note's tied-chain helpers in the lane.
    /// </summary>
    public partial class NoteChannelLane
    {
        /// <summary>A chord collapsed for a drag, waiting to be split at bar lines again.</summary>
        private ZyChord? _pendingChordResplit;

        private IEnumerable<ZyChord> ChordsOnChannel(int channel)
        {
            var measures = GetMeasuresList();
            if (measures == null) yield break;
            foreach (var m in measures)
            {
                var bar = m.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var e in bar.Events)
                    if (e is ZyChord c && c.MetricChronons is > 0) yield return c;
            }
        }

        private static bool ChordTied(ZyChord chord, TieFlags flag) => (chord.Tie & flag) != 0;

        /// <summary>
        /// Sets the one chord tone selected by itself (D178) and tells the ViewModel, whose
        /// tie keys read it (D445 second amendment). Cleared, the ViewModel's is cleared only
        /// when it is this lane's tone, so another lane's selection is not lost.
        /// </summary>
        private void SetSelectedChordTone((ZyChord Chord, ZyNote Tone)? value)
        {
            var prior = _selectedChordTone;
            _selectedChordTone = value;
            var vm = GetPianoRollViewModel();
            if (vm == null) return;
            if (value != null)
                vm.SelectedChordTone = value;
            else if (prior is { } mine && vm.SelectedChordTone is { } shown && ReferenceEquals(shown.Tone, mine.Tone))
                vm.SelectedChordTone = null;
        }

        /// <summary>
        /// A tie key pressed with ONE NOTE OF A CHORD selected (D445 second amendment, his
        /// "chord note tying", 2026-11-08): the tone is tied to, or untied from, the
        /// same-pitch note touching the chord on that side — a plain note, or one note of
        /// the chord before or after — by <see cref="Zylafaun.Services.Editing.NoteTies.ToggleChordTone"/>.
        /// One undo step; the tone stays selected. False from every lane but the one
        /// holding the chord.
        /// </summary>
        public bool TryTieChordTone(ZyChord chord, ZyNote tone, TieFlags side)
        {
            if (chord == null || tone == null) return false;
            if (ChannelIndices == null || !ChannelIndices.Contains(chord.Channel)) return false;
            var chords = ChordsOnChannel(chord.Channel).OrderBy(c => c.AbsoluteStartTime).ToList();
            if (!chords.Any(c => ReferenceEquals(c, chord))) return false;

            var ordered = OrderedNotesOnChannel(chord.Channel);
            if (!Zylafaun.Services.Editing.NoteTies.CanToggleChordTone(chord, tone, ordered, side, chords)) return true;

            _activeEdit = BeginEdit("Tie notes", chord.Channel);
            var change = Zylafaun.Services.Editing.NoteTies.ToggleChordTone(chord, tone, ordered, side, chords);
            RenderContent();

            Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                "PianoRoll",
                $"Tie from keypad: chord note {tone.GetNoteName()} ch{chord.Channel} " +
                $"{(change == Zylafaun.Services.Editing.NoteTies.TieChange.Untied ? "untied from" : "tied to")} " +
                $"the note {(side == TieFlags.Left ? "before" : "after")} it.");

            CommitActiveEdit();
            return true;
        }

        /// <summary>
        /// D445 first amendment (his words 2026-11-05: "the chord may end while one of its
        /// notes continues by way of a tie"): the one note of a chord tied ON ITS OWN to a
        /// plain note at <paramref name="pos"/> — for <paramref name="toneSide"/> Left, a
        /// chord BEGINNING there whose note carries Left while the chord does not; for Right,
        /// a chord ENDING there whose note carries Right while the chord does not. A note
        /// carrying the chord's own mark is tied to the next or previous chord, not to a
        /// plain note. <paramref name="midi"/> narrows it to one pitch when it is known.
        /// </summary>
        private ZyNote? ChordToneTiedAlone(int channel, ulong pos, TieFlags toneSide, int? midi = null)
        {
            foreach (var chord in ChordsOnChannel(channel))
            {
                ulong start = chord.AbsoluteStartTime;
                ulong end = start + (chord.MetricChronons ?? 0UL);
                if ((toneSide == TieFlags.Left ? start : end) != pos || ChordTied(chord, toneSide)) continue;
                var tone = chord.Notes.FirstOrDefault(t => (t.Tie & toneSide) != 0
                                                           && (midi == null || t.MidiNoteNum == midi));
                if (tone != null) return tone;
            }
            return null;
        }

        /// <summary>
        /// Before a chord segment is removed, moved or re-pitched, its notes tied on their
        /// own to plain notes (D445 first amendment) are untied from them, both sides, so
        /// neither keeps a tie pointing at nothing. <paramref name="sides"/> limits it to
        /// one side.
        /// </summary>
        private void SeverChordToneTiesToNotes(ZyChord chord, TieFlags sides = TieFlags.Both, ZyNote? onlyTone = null)
        {
            ulong start = chord.AbsoluteStartTime;
            ulong end = start + (chord.MetricChronons ?? 0UL);
            List<ZyNote>? plain = null;
            List<ZyChord>? others = null;
            foreach (var tone in chord.Notes)
            {
                if (onlyTone != null && !ReferenceEquals(tone, onlyTone)) continue;
                if ((sides & TieFlags.Right) != 0 && tone.TiedRight && !ChordTied(chord, TieFlags.Right))
                {
                    plain ??= EnumerateChannelNotes(chord.Channel).ToList();
                    foreach (var n in plain.Where(n => n.TiedLeft && n.MidiNoteNum == tone.MidiNoteNum
                                                       && n.AbsoluteStartTime == end))
                        n.TiedLeft = false;
                    // D445 second amendment: or one note of the chord after it.
                    others ??= ChordsOnChannel(chord.Channel).ToList();
                    foreach (var next in others.Where(c => !ReferenceEquals(c, chord) && c.AbsoluteStartTime == end
                                                           && !ChordTied(c, TieFlags.Left)))
                        foreach (var t in next.Notes.Where(t => t.TiedLeft && t.MidiNoteNum == tone.MidiNoteNum))
                            t.TiedLeft = false;
                    tone.TiedRight = false;
                }
                if ((sides & TieFlags.Left) != 0 && tone.TiedLeft && !ChordTied(chord, TieFlags.Left))
                {
                    plain ??= EnumerateChannelNotes(chord.Channel).ToList();
                    foreach (var n in plain.Where(n => n.TiedRight && n.MidiNoteNum == tone.MidiNoteNum
                                                       && n.AbsoluteStartTime + (n.MetricChronons ?? 0UL) == start))
                        n.TiedRight = false;
                    // D445 second amendment: or one note of the chord before it.
                    others ??= ChordsOnChannel(chord.Channel).ToList();
                    foreach (var prev in others.Where(c => !ReferenceEquals(c, chord)
                                                           && c.AbsoluteStartTime + (c.MetricChronons ?? 0UL) == start
                                                           && !ChordTied(c, TieFlags.Right)))
                        foreach (var t in prev.Notes.Where(t => t.TiedRight && t.MidiNoteNum == tone.MidiNoteNum))
                            t.TiedRight = false;
                    tone.TiedLeft = false;
                }
            }
        }

        /// <summary>
        /// Every segment of the tied chord <paramref name="any"/> belongs to, first to
        /// last. The chain is found by the tie flags and by contiguity, never by pitch, so
        /// it is still found while one segment's pitches are being changed.
        /// </summary>
        internal List<ZyChord> CollectTiedChordChain(ZyChord any)
        {
            var chain = new List<ZyChord> { any };
            if (any.Tie == TieFlags.None) return chain;

            var onChannel = ChordsOnChannel(any.Channel).ToList();

            var cur = any;
            for (int guard = 0; guard < 4096 && ChordTied(cur, TieFlags.Left); guard++)
            {
                ulong start = cur.AbsoluteStartTime;
                var prev = onChannel.FirstOrDefault(c => !ReferenceEquals(c, cur)
                    && ChordTied(c, TieFlags.Right)
                    && c.AbsoluteStartTime + (c.MetricChronons ?? 0UL) == start);
                if (prev == null || chain.Contains(prev)) break;
                chain.Insert(0, prev);
                cur = prev;
            }

            cur = any;
            for (int guard = 0; guard < 4096 && ChordTied(cur, TieFlags.Right); guard++)
            {
                ulong end = cur.AbsoluteStartTime + (cur.MetricChronons ?? 0UL);
                var next = onChannel.FirstOrDefault(c => !ReferenceEquals(c, cur)
                    && ChordTied(c, TieFlags.Left)
                    && c.AbsoluteStartTime == end);
                if (next == null || chain.Contains(next)) break;
                chain.Add(next);
                cur = next;
            }
            return chain;
        }

        /// <summary>
        /// Before a chord segment is removed on its own, its neighbours stop pointing at
        /// it: the segment before loses its Right flag, the one after its Left flag.
        /// </summary>
        private void SeverChordTies(ZyChord chord)
        {
            SeverChordToneTiesToNotes(chord);   // D445 first amendment
            if (chord.Tie == TieFlags.None) return;
            ulong start = chord.AbsoluteStartTime;
            ulong end = start + (chord.MetricChronons ?? 0UL);
            foreach (var c in ChordsOnChannel(chord.Channel).ToList())
            {
                if (ReferenceEquals(c, chord)) continue;
                if (ChordTied(chord, TieFlags.Left) && ChordTied(c, TieFlags.Right)
                    && c.AbsoluteStartTime + (c.MetricChronons ?? 0UL) == start)
                    c.Tie &= ~TieFlags.Right;
                if (ChordTied(chord, TieFlags.Right) && ChordTied(c, TieFlags.Left)
                    && c.AbsoluteStartTime == end)
                    c.Tie &= ~TieFlags.Left;
            }
            chord.Tie = TieFlags.None;
        }

        /// <summary>
        /// Cuts one side of a chord's tie: <paramref name="side"/> Right unties it from
        /// the chord after it, Left from the chord before it; the neighbour is untied too.
        /// </summary>
        private void SeverChordTiesOnSide(ZyChord chord, TieFlags side)
        {
            SeverChordToneTiesToNotes(chord, side);   // D445 first amendment
            if ((chord.Tie & side) == 0) return;
            ulong start = chord.AbsoluteStartTime;
            ulong end = start + (chord.MetricChronons ?? 0UL);
            foreach (var c in ChordsOnChannel(chord.Channel).ToList())
            {
                if (ReferenceEquals(c, chord)) continue;
                if (side == TieFlags.Right && ChordTied(c, TieFlags.Left) && c.AbsoluteStartTime == end)
                    c.Tie &= ~TieFlags.Left;
                if (side == TieFlags.Left && ChordTied(c, TieFlags.Right)
                    && c.AbsoluteStartTime + (c.MetricChronons ?? 0UL) == start)
                    c.Tie &= ~TieFlags.Right;
            }
            chord.Tie &= ~side;
        }

        /// <summary>The whole sounding length of a tied chord's chain.</summary>
        private static ulong ChainLength(IEnumerable<ZyChord> chain)
            => chain.Aggregate(0UL, (sum, c) => sum + (c.MetricChronons ?? 0UL));

        /// <summary>
        /// Collapses a tied chord onto its first segment, which takes the whole length;
        /// the other segments are removed. The caller MUST cut the result at bar lines
        /// again (<see cref="SplitChordAtBarLines"/>), a collapsed chain being the
        /// over-long metric event D143 disallows.
        /// </summary>
        private ZyChord CollapseTiedChordChain(ZyChord any)
        {
            var chain = CollectTiedChordChain(any);
            // D445 first amendment: every caller moves, stretches or retypes the chord, so
            // a note of it tied on its own to a plain note before or after is untied first.
            SeverChordToneTiesToNotes(chain[0], TieFlags.Left);
            SeverChordToneTiesToNotes(chain[^1], TieFlags.Right);
            if (chain.Count <= 1) return any;
            var head = chain[0];
            ulong total = ChainLength(chain);
            bool wasSelected = chain.Any(c => _selectedEvents.Contains(c));
            foreach (var seg in chain.Skip(1))
            {
                _selectedEvents.Remove(seg);
                FindChannelBarForEvent(seg)?.RemoveEvent(seg);
            }
            head.Tie &= ~TieFlags.Right;
            head.MetricChronons = total;
            foreach (var tone in head.Notes) tone.MetricChronons = total;
            if (wasSelected) _selectedEvents.Add(head);
            return head;
        }

        /// <summary>
        /// Cuts a chord at every bar line it crosses into tied segments (a-metric bars
        /// exempt, D112). A selected chord leaves every segment selected.
        /// </summary>
        private void SplitChordAtBarLines(ZyChord chord)
        {
            bool selected = _selectedEvents.Contains(chord);
            CutAtBarLines(chord);
            if (!selected) return;
            foreach (var seg in CollectTiedChordChain(chord)) _selectedEvents.Add(seg);
        }

        // ── Stretching a chord by its edges (his order 2026-10-20) ────────────────
        //
        // A chord is stretched exactly as a note is (D106 and its amendments): the
        // right end of the logical chord, or its start, grabbed in the same edge zones,
        // with the same snap line, the same keypad-lane rule for what a growth does to
        // its neighbours (Overwrite / Push / Push All, D269; Shift gives the other for
        // one drag), and the same floor at the bar line the grabbed segment meets. A
        // chord is drawn as one rectangle per tone; all of them follow the drag.

        private ZyChord? _resizeChord;
        private readonly List<(System.Windows.Shapes.Rectangle Rect, double Left, double Width)> _resizeChordSiblings = new();

        private static bool CanChordStretchFromRight(ZyChord chord)
            => chord.MetricChronons is > 0 && (chord.Tie & TieFlags.Right) == 0;

        private static bool CanChordStretchFromLeft(ZyChord chord)
            => chord.MetricChronons is > 0 && (chord.Tie & TieFlags.Left) == 0;

        private static double ChordStretchZonePx(System.Windows.Shapes.Rectangle rect, ZyChord chord)
        {
            double share = CanChordStretchFromRight(chord) && CanChordStretchFromLeft(chord) ? 3.0 : 2.0;
            return Math.Min(StretchEdgeZonePx, rect.Width / share);
        }

        private static bool IsInChordRightEdgeZone(System.Windows.Shapes.Rectangle rect, ZyChord chord, System.Windows.Input.MouseEventArgs e)
            => rect.Width > 0 && e.GetPosition(rect).X >= rect.Width - ChordStretchZonePx(rect, chord);

        private static bool IsInChordLeftEdgeZone(System.Windows.Shapes.Rectangle rect, ZyChord chord, System.Windows.Input.MouseEventArgs e)
            => rect.Width > 0 && e.GetPosition(rect).X <= ChordStretchZonePx(rect, chord);

        /// <summary>The start of the logical chord's first segment and the end of its last.</summary>
        private (ulong HeadStartAbs, ulong ChainEndAbs) ChordChainBounds(ZyChord chord)
        {
            var chain = CollectTiedChordChain(chord);
            var tail = chain[^1];
            return (chain[0].AbsoluteStartTime, tail.AbsoluteStartTime + (tail.MetricChronons ?? 0UL));
        }

        /// <summary>
        /// The hover over a chord's notehead: the resize cursor and the snap line at a
        /// grabbable end, the move cursor elsewhere. Returns true when it handled it.
        /// </summary>
        private bool ShowChordStretchHover(System.Windows.Shapes.Rectangle rect, ZyChord chord, System.Windows.Input.MouseEventArgs e)
        {
            bool overRight = CanChordStretchFromRight(chord) && IsInChordRightEdgeZone(rect, chord, e);
            bool overLeft = !overRight && CanChordStretchFromLeft(chord) && IsInChordLeftEdgeZone(rect, chord, e);
            rect.Cursor = overRight || overLeft ? System.Windows.Input.Cursors.SizeWE : System.Windows.Input.Cursors.SizeAll;
            _stretchSnapLineHover = overRight || overLeft;
            if (!_stretchSnapLineHover) return false;
            var (headStart, chainEnd) = ChordChainBounds(chord);
            if (overRight)
                ShowStretchSnapLineForEnd(chord.AbsoluteStartTime, headStart, rect.Width);
            else
                ShowStretchSnapLineForStart(chord.AbsoluteStartTime + (chord.MetricChronons ?? 0UL), chainEnd, RectLeftPx(rect));
            return true;
        }

        /// <summary>A press in a chord's edge zone starts a stretch. Returns true when it did.</summary>
        private bool TryBeginChordStretch(System.Windows.Shapes.Rectangle rect, ZyChord chord, System.Windows.Input.MouseEventArgs e)
        {
            bool fromRight = CanChordStretchFromRight(chord) && IsInChordRightEdgeZone(rect, chord, e);
            bool fromLeft = !fromRight && CanChordStretchFromLeft(chord) && IsInChordLeftEdgeZone(rect, chord, e);
            if (!fromRight && !fromLeft) return false;

            _pendingResize = true;
            _isResizing = false;
            _resizeRect = rect;
            _resizeNote = null;
            _resizeChord = chord;
            _resizeFromLeft = fromLeft;
            _resizeStart = System.Windows.Input.Mouse.GetPosition(NoteCanvas);
            _resizeOrigLeftPx = RectLeftPx(rect);
            _resizeOrigWidthPx = rect.Width;
            _resizeOrigStroke = rect.Stroke;
            _resizeOrigStrokeThickness = rect.StrokeThickness;
            _resizeSegmentStartAbs = chord.AbsoluteStartTime;
            _resizeSegmentEndAbs = chord.AbsoluteStartTime + (chord.MetricChronons ?? 0UL);
            (_resizeHeadStartAbs, _resizeChainEndAbs) = ChordChainBounds(chord);
            bool tiedOnward = fromLeft ? (chord.Tie & TieFlags.Right) != 0 : (chord.Tie & TieFlags.Left) != 0;
            _resizeMinWidthPx = tiedOnward ? 0.0 : MinStretchChronons * GetPixelsPerChronon();

            _resizeChordSiblings.Clear();
            foreach (var child in NotesCanvas.Children)
            {
                if (child is not System.Windows.Shapes.Rectangle r || ReferenceEquals(r, rect) || !ReferenceEquals(r.Tag, chord)) continue;
                _resizeChordSiblings.Add((r, RectLeftPx(r), r.Width));
            }

            _activeEdit = BeginStreamEdit("Change chord length", chord.Channel);
            try { rect.CaptureMouse(); } catch { }
            rect.Cursor = System.Windows.Input.Cursors.SizeWE;
            Focus();
            return true;
        }

        /// <summary>Every notehead of the stretched chord follows the grabbed one.</summary>
        private void MirrorChordStretchSiblings()
        {
            if (_resizeChord == null || _resizeRect == null) return;
            double left = RectLeftPx(_resizeRect);
            foreach (var (r, _, _) in _resizeChordSiblings)
            {
                System.Windows.Controls.Canvas.SetLeft(r, left);
                r.Width = _resizeRect.Width;
            }
        }

        /// <summary>
        /// The release of a chord stretch. Pressed and never moved: an ordinary click
        /// selecting the chord. Otherwise the whole logical chord takes the new end (or
        /// start), what it grows over is written over or pushed by the keypad lane's
        /// mode, a span it gives up goes to artifacts (D107), and it is cut and tied
        /// again at the bar lines it crosses (D386).
        /// </summary>
        private void CommitChordStretch(System.Windows.Shapes.Rectangle rect, ZyChord chord, bool wasStretching, bool fromLeft)
        {
            _resizeChordSiblings.Clear();
            if (!wasStretching)
            {
                AbandonActiveEdit();
                rect.Stroke = _resizeOrigStroke;
                rect.StrokeThickness = _resizeOrigStrokeThickness;
                SelectEvent(rect, chord, additive: System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift), skipPreview: true);
                return;
            }

            double px = GetPixelsPerChronon();
            if (px <= 0) { AbandonActiveEdit(); RenderContent(); return; }
            var vm = GetPianoRollViewModel();

            var mode = CurrentLengthenMode();
            if (System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift))
                mode = mode == Services.Settings.LengthenMode.Overwrite
                    ? Services.Settings.LengthenMode.Push
                    : Services.Settings.LengthenMode.Overwrite;

            var chain = CollectTiedChordChain(chord);
            ulong headStart = chain[0].AbsoluteStartTime;
            var tail = chain[^1];
            ulong chainEnd = tail.AbsoluteStartTime + (tail.MetricChronons ?? 0UL);
            ulong oldTotal = chainEnd - headStart;
            int channel = chord.Channel;
            string what;

            if (!fromLeft)
            {
                ulong desiredEnd = StretchedEndChronon(chord.AbsoluteStartTime, headStart, rect.Width, px, vm);
                ulong newTotal = desiredEnd - headStart;
                if (newTotal == oldTotal) { AbandonActiveEdit(); RenderContent(); return; }

                var head = CollapseTiedChordChain(chord);
                EnsureMaterialLength(headStart + newTotal);
                var measures = GetMeasuresList()!;
                if (newTotal > oldTotal)
                {
                    ulong delta = newTotal - oldTotal;
                    switch (mode)
                    {
                        case Services.Settings.LengthenMode.Push:
                            PushChannelEventsLater(channel, chainEnd, delta, measures);
                            break;
                        case Services.Settings.LengthenMode.PushAll:
                            foreach (int ch in GetCloseGapScopeChannels(new[] { channel }))
                                PushChannelEventsLater(ch, chainEnd, delta, measures);
                            break;
                    }
                    // Overwrite clears the span the chord grows into; a push leaves an
                    // artifact where each moved event stood, emptied here as well (see
                    // MakeRoomForLengthenedNote).
                    ClearChannelSpan(channel, chainEnd, chainEnd + delta);
                }
                head.MetricChronons = newTotal;
                foreach (var tone in head.Notes) tone.MetricChronons = newTotal;
                head.AlteredByUser = true;
                ulong newEnd = headStart + newTotal;
                // D440: a shortened chord's time goes to what follows it.
                if (newEnd < chainEnd) FillShortenedGap(channel, newEnd, chainEnd, gapAfterNote: true);
                FillGapsInSpan(channel, headStart, Math.Max(chainEnd, NextEventStartAtOrAfter(channel, newEnd) ?? newEnd));
                SplitChordAtBarLines(head);
                what = $"{DescribeLength(oldTotal)} → {DescribeLength(newTotal)}";
            }
            else
            {
                ulong segmentEnd = chord.AbsoluteStartTime + (chord.MetricChronons ?? 0UL);
                ulong newStart = StretchedStartChronon(segmentEnd, chainEnd, RectLeftPx(rect), px, vm);
                if (newStart == headStart) { AbandonActiveEdit(); RenderContent(); return; }

                var head = CollapseTiedChordChain(chord);
                if (newStart < headStart)
                {
                    ulong growth = headStart - newStart;
                    if (mode == Services.Settings.LengthenMode.Overwrite)
                        ClearChannelSpan(channel, newStart, headStart);
                    else
                    {
                        ulong pushed = PushEventsEarlier(channel, headStart, growth,
                            allChannels: mode == Services.Settings.LengthenMode.PushAll);
                        newStart = headStart - pushed;
                    }
                }
                ulong newTotal = chainEnd - newStart;
                head.MetricChronons = newTotal;
                foreach (var tone in head.Notes) tone.MetricChronons = newTotal;
                head.AlteredByUser = true;
                if (newStart != headStart)
                    RelocateEventToChronon(head, newStart, backfillOrigin: false);
                // D440: a start moved later gives its time to what came before the chord.
                if (newStart > headStart) FillShortenedGap(channel, headStart, newStart, gapAfterNote: false);
                FillGapsInSpan(channel, Math.Min(headStart, newStart), chainEnd);
                SplitChordAtBarLines(head);
                what = $"{DescribeLength(oldTotal)} → {DescribeLength(newTotal)}, from its start";
            }

            RenderContent();
            Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("PianoRoll",
                $"Chord stretched: ch{channel}, {chord.Notes.Count} notes, {what} ({mode}).");
            CommitActiveEdit();
        }

        /// <summary>
        /// After one segment of a tied chord has had its pitches, velocities or readings
        /// changed, every other segment takes the same, so the chain stays one chord.
        /// </summary>
        internal void PropagateChordToTiedSegments(ZyChord source)
        {
            if (source.Tie == TieFlags.None) return;
            foreach (var seg in CollectTiedChordChain(source))
            {
                if (ReferenceEquals(seg, source)) continue;
                // D445 first amendment: a note of this segment tied on its own keeps its
                // marks when the segment takes the source's notes again; a new pitch takes
                // the segment's own pair.
                var ownMarks = seg.Notes.GroupBy(t => t.MidiNoteNum).ToDictionary(g => g.Key, g => g.First().Tie);
                seg.ClearNotes();
                foreach (var tone in source.Notes)
                {
                    if (tone.Clone() is not ZyNote copy) continue;
                    copy.MetricChronons = seg.MetricChronons;
                    seg.AddNote(copy);
                    if (ownMarks.TryGetValue(copy.MidiNoteNum, out var marks)) copy.Tie = marks;
                }
                seg.RootMidiNoteNum = source.RootMidiNoteNum;
                seg.Inversion = source.Inversion;
                seg.RootStrength = source.RootStrength;
                seg.HarmonicTension = source.HarmonicTension;
            }
        }
    }
}
