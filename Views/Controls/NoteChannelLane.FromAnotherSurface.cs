using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Zylafaun.Models;
using Zylafaun.Services.Editing;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// D562 (his order 2026-12-01, the Notation's missing manipulations he picked: "1b, 2b, 5b,
    /// 6b, … 8b, … 10, 12b, 13b"): the roll's own operations, reached from the Notation. Each
    /// runs the code the roll's own gesture runs — the same menu, the same delete, the same
    /// transfer, the same note placement — so the two windows cannot come to differ. The
    /// Notation reaches them through <see cref="PianoRollView"/>.
    /// </summary>
    public partial class NoteChannelLane
    {
        /// <summary>True while one tone of a chord is selected (a double-click on it, D460).</summary>
        internal bool HasSelectedChordTone => _selectedChordTone != null;

        /// <summary>The Delete key's menu (D259) over <paramref name="targets"/>; the menu, to watch it close.</summary>
        internal ContextMenu? PromptDeleteFromAnotherSurface(List<ChannelEvent> targets)
            => PromptDeleteWithFill(targets, breakTiesFirst: false,
                targets.Count > 1 ? $"Delete {targets.Count} events" : "Delete event");

        /// <summary>The Delete key with one chord tone selected (D178): that tone goes.</summary>
        internal bool DeleteSelectedChordToneFromAnotherSurface()
        {
            if (_selectedChordTone is not { } tone) return false;
            ExitChordEdit();
            DeleteChordTone(tone.Chord, tone.Tone);
            return true;
        }

        /// <summary>
        /// The right-click menu the roll shows for <paramref name="evt"/>, opened at the pointer
        /// over <paramref name="target"/>. For a chord, <paramref name="pressedPitch"/> names the
        /// notehead right-clicked, the tone Edit Chord and Delete Tone act on.
        /// </summary>
        internal void ShowEventMenuFromAnotherSurface(UIElement target, ChannelEvent evt, int? pressedPitch)
        {
            switch (evt)
            {
                case ZyChord chord:
                    ShowChordContextMenu(target, chord,
                        pressedPitch is int pitch ? ChordToneAtPitch(chord, pitch) : null, null);
                    break;
                case ZyNote note:
                    ShowNoteContextMenu(target, note);
                    break;
                default:
                    ShowNonNoteContextMenu(target, evt, fromTheNotation: true);
                    break;
            }
        }

        /// <summary>
        /// Carries <paramref name="events"/> onto other channels by the roll's transfer (D219):
        /// at the same time and pitch, each source channel onto the channel
        /// <paramref name="mapping"/> names; what stood on a destination under them is written
        /// over, and every span left empty takes artifacts (D107). A copy leaves the events where
        /// they stood. D569: <paramref name="deltaChronons"/> moves them in time as well (the
        /// Notation's Copy and Move place the selection where a click names). One undo step.
        /// False when nothing was written.
        /// </summary>
        internal bool TransferFromAnotherSurface(List<ChannelEvent> events, ChannelTransfer.Mapping mapping, bool copy,
            long deltaChronons = 0)
        {
            if (events.Count == 0) return false;
            int pitch = events.OfType<ZyNote>().FirstOrDefault()?.MidiNoteNum ?? 0;
            _dragIsCopy = copy;
            _dragEvent = events[0];
            _dragInitialPitch = pitch;
            bool written;
            try
            {
                written = CommitChannelTransfer(mapping.Destinations, deltaChronons, pitch, out _, events, mapping);
                if (!_editAwaitingMenu) CommitActiveEdit();
            }
            finally
            {
                _dragEvent = null;
                _dragIsCopy = false;
            }
            ClearSelection();
            RenderContent();
            return written;
        }

        /// <summary>
        /// D569 (his order 2026-12-05, the box selection's menu, Transform ▸ Retrograde): the
        /// events turned round in time as one passage. The passage runs from the earliest event's
        /// start to the latest one's end, across every voice of the selection; each event (a tied
        /// note or chord as one whole) keeps its voice, pitch and length and goes to the place its
        /// mirror image stands in the passage — its new start is the passage's end less as much as
        /// its own end lay after the passage's start — so the voices keep their alignment,
        /// mirrored. The move is the roll's own transfer, step by step: each event is taken out of
        /// its bar, what stands where it lands on its voice is written over, a note or chord that
        /// now crosses a bar line is cut there and tied, and every stretch left empty takes
        /// artifacts (D107). One undo step. Refused, with nothing changed, when fewer than two
        /// events have a length, or when one is a member of a tuplet (the tuplet's marks would not
        /// follow). Returns the events as placed, else null with <paramref name="refusal"/> saying why.
        /// </summary>
        internal List<ChannelEvent>? RetrogradeFromAnotherSurface(List<ChannelEvent> events, out string? refusal)
        {
            refusal = null;
            var items = CollectTransferItems(events).Where(i => i.TotalLength > 0).ToList();
            if (items.Count < 2)
            {
                refusal = "Retrograde needs at least two notes or rests selected.";
                return null;
            }
            if (items.Any(i => i.Head.Notated.Tuplet != 0 || i.Head.Notated.InnerTuplet != 0))
            {
                refusal = "Retrograde does not turn tuplets round yet: the selection holds a tuplet's note. Nothing changed.";
                return null;
            }

            ulong passageStart = items.Min(i => i.OriginalStart);
            ulong passageEnd = items.Max(i => i.OriginalEnd);
            var channels = new HashSet<int>(items.Select(i => i.SourceChannel));
            _activeEdit = BeginEdit(items.Count == 1 ? "Retrograde" : $"Retrograde {items.Count} events", channels);
            _editAwaitingMenu = false;

            var spansToReconcile = new List<(int channel, ulong start, ulong end)>();
            var placements = new List<(ChannelEvent Evt, int Channel, ulong Start)>();
            foreach (var item in items)
            {
                ulong newStart = passageStart + (passageEnd - item.OriginalEnd);
                placements.Add((TakeItemOutOfSourceChannel(item, spansToReconcile), item.SourceChannel, newStart));
            }

            // Whatever unselected stands where an event lands on its voice is written over first.
            foreach (var (evt, channel, start) in placements)
            {
                ulong len = evt.MetricChronons ?? 0UL;
                if (len == 0) continue;
                ClearChannelSpan(channel, start, start + len);
                spansToReconcile.Add((channel, start, start + len));
            }

            var placed = new List<ChannelEvent>();
            foreach (var (evt, channel, start) in placements)
            {
                evt.Channel = channel;
                evt.AlteredByUser = true;   // D141: the user's hand put it here
                if (!PlaceEventAtChronon(evt, start)) continue;
                placed.Add(evt);
                if (evt is ZyNote note) { try { SplitNoteAtBarLinesIfMetric(note); } catch { } }
                else if (evt is ZyChord chord) { try { SplitChordAtBarLines(chord); } catch { } }   // D386
            }
            foreach (var (channel, start, end) in spansToReconcile)
                FillGapsInSpan(channel, start, end);

            CommitActiveEdit();
            Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("PianoRoll",
                $"Retrograde: {placed.Count} of {items.Count} event(s) on channel(s) {string.Join(",", channels.OrderBy(c => c))} " +
                $"turned round between {passageStart} and {passageEnd}.");
            ClearSelection();
            RenderContent();
            return placed;
        }

        /// <summary>
        /// D562 first amendment (7b): one tone of a chord selected by itself, as the roll's
        /// double-click on its notehead selects it (D460 first amendment); the chord's other
        /// tones stay as they are.
        /// </summary>
        internal void SelectChordToneFromAnotherSurface(ZyChord chord, ZyNote tone)
        {
            SelectChordTone(null, chord, tone);
            RenderContent();
        }

        /// <summary>
        /// D562 first amendment (7b): what the roll does after its own drag of a chord tone has
        /// changed the tone's pitch, the pitch already set by the caller — a tie of the tone on
        /// its own to a plain note is taken off (D445 first amendment; the partner is found at
        /// the tone's <paramref name="originalMidi"/>), the chord's tied segments take the new
        /// pitch (D386), the lane is drawn again, and a chord in Edit Chord mode is followed (D381).
        /// </summary>
        internal void FinishChordToneMoveFromAnotherSurface(ZyChord chord, ZyNote tone, int originalMidi)
        {
            int now = tone.MidiNoteNum;
            tone.MidiNoteNum = originalMidi;
            SeverChordToneTiesToNotes(chord, TieFlags.Both, tone);
            tone.MidiNoteNum = now;
            PropagateChordToTiedSegments(chord);
            RenderContent();
            if (ReferenceEquals(_editChord, chord)) ChordInEditChanged(chord);
        }

        /// <summary>
        /// A note at <paramref name="chronon"/> on <paramref name="channel"/>, as the roll's
        /// Ctrl+click writes it (the keypad's armed length). Null when nothing was written.
        /// </summary>
        internal ZyNote? CreateNoteFromAnotherSurface(int channel, ulong chronon, int midi)
        {
            var vm = GetPianoRollViewModel();
            if (vm == null) return null;
            IReadOnlyList<Measure>? measures = null;
            int channelCount = 16;
            if (vm.IsAssetMode && vm.AssetWorkspace != null)
            {
                measures = vm.AssetWorkspace.Measures;
                channelCount = vm.AssetWorkspace.ChannelCount;
            }
            else if (vm.IsInputMode && vm.InputWorkspace != null)
            {
                measures = vm.InputWorkspace.Measures;
                channelCount = vm.InputWorkspace.ChannelCount;
            }
            else if (Composition != null)
            {
                measures = Composition.Measures;
                channelCount = Composition.ChannelCount;
            }
            return measures == null ? null : CreateNoteAt(measures, channelCount, chronon, midi, channel, vm);
        }
    }
}
