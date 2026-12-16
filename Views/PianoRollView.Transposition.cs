using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.ViewModels;
using Zylafaun.Views.Controls;

namespace Zylafaun.Views
{
    /// <summary>
    /// D577 (his order 2026-12-12): the strip of numbers over the keyboard and the Degrees /
    /// Semitones toggle over it. Dragging the strip transposes the selected notes, or every note
    /// when none is selected, by the number under the reticle. The arithmetic is
    /// <see cref="AdjustableTransposition"/>'s; here are the drag, the one undo step each drag
    /// makes, and the number shown.
    ///
    /// <para>THE NUMBER is counted from where the notes stood when it was 0. It stays after the
    /// drag, so that the same notes can be dragged on, or back to 0 and their own pitches. It
    /// goes back to 0, the notes staying where they are, when it no longer speaks of those
    /// notes: another selection, another piece, the toggle, an undo, or any other change made to
    /// the music.</para>
    /// </summary>
    public partial class PianoRollView
    {
        private TranspositionUnit _transpositionUnit = TranspositionUnit.ScaleDegrees;
        private AdjustableTransposition? _transposition;
        private UndoableEdit? _transpositionEdit;
        private readonly List<ChannelBar> _transpositionWatchedBars = new();
        private bool _announcingTransposition;
        private bool _transposesWithoutScale;   // degrees were asked for where no scale is declared

        private void WireTransposition(PianoRollViewModel vm)
        {
            TransposeStrip.DragStarting += (_, _) => BeginTransposing();
            TransposeStrip.ValueDragged += (_, _) => TransposeTo(TransposeStrip.Value);
            TransposeStrip.DragFinished += (_, _) => FinishTransposing();
            vm.PropertyChanged += Transposition_ViewModelPropertyChanged;
        }

        private void Transposition_ViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case nameof(PianoRollViewModel.SelectedEvents):
                case nameof(PianoRollViewModel.SelectedChordTone):
                    if (_transposition != null && !_transposition.WasBegunOn(SelectedForTransposing()))
                        ForgetTransposition();
                    break;
                case nameof(PianoRollViewModel.Composition):
                case nameof(PianoRollViewModel.IsAssetMode):
                case nameof(PianoRollViewModel.AssetWorkspace):
                    ForgetTransposition();
                    break;
            }
        }

        private List<ChannelEvent> SelectedForTransposing()
            => NoteLanes().SelectMany(l => l.SelectedForTransposing).ToList();

        // The music shown: an asset's workspace in asset mode, else the composition.
        private List<Measure>? MeasuresToTranspose() => PitchFocusSource switch
        {
            InputWorkspace workspace => workspace.Measures.ToList(),
            Composition composition => composition.Measures.ToList(),
            _ => null,
        };

        private void BeginTransposing()
        {
            _transpositionEdit = null;
            var selected = SelectedForTransposing();
            if (_transposition == null || !_transposition.WasBegunOn(selected))
            {
                ForgetTransposition();
                var measures = MeasuresToTranspose();
                if (measures != null)
                    _transposition = AdjustableTransposition.Begin(measures, selected, _transpositionUnit,
                        PlaceReader(measures), TakesChannel);
                if (_transposition == null)
                {
                    TransposeStrip.SetLimits(0, 0);
                    if (VM != null) VM.StatusText = "There are no notes to transpose.";
                    return;
                }
                _transposesWithoutScale = _transposition.Unit != _transpositionUnit;
                if (_transposesWithoutScale)
                {
                    // D384 sixth amendment's rule: with no scale declared there are no degrees
                    // to count. The toggle says what the notes really move by.
                    ShowTranspositionUnit(_transposition.Unit);
                    if (VM != null) VM.StatusText = "No key or mode is declared here, so the notes move by semitones.";
                }
                WatchBars(measures!);
            }
            TransposeStrip.SetLimits(_transposition.Minimum, _transposition.Maximum);
        }

        private Func<int, ulong, TranspositionPlace> PlaceReader(IReadOnlyList<Measure> measures)
        {
            if (PitchFocusSource is Composition composition)
                return (channel, at) => AdjustableTransposition.PlaceIn(composition, channel, at);
            var asset = PitchContextResolver.ResolveForAsset(VM?.SourceAssetTemplate, out _)
                        ?? PitchContextResolver.NeutralChromatic();
            return (channel, at) => AdjustableTransposition.PlaceInAsset(measures, asset, channel, at);
        }

        // A channel of indefinite pitch (percussion) has no pitches to transpose.
        private bool TakesChannel(int channel)
            => PitchFocusSource is not Composition composition
               || composition.GetChannelMetadata(channel)?.ChannelKind
                   is not (ChannelKind.MetricIndefPitchSurface or ChannelKind.AmetricIndefPitchSurface);

        private void TransposeTo(int value)
        {
            if (_transposition == null || PitchFocusSource is not { } document) return;
            // One undo step for the whole drag, recorded from before its first change.
            _transpositionEdit ??= UndoableEdit.Begin(
                _transposition.WasBegunOn(null) ? "Transpose all notes" : "Transpose the selected notes",
                document, MeasuresToTranspose(), _transposition.Channels,
                () => { foreach (var lane in NoteLanes().ToList()) lane.ShowRestoredNotes(); });
            if (!_transposition.SetValue(value)) return;
            foreach (var lane in NoteLanes().ToList()) lane.ShowTransposedNotes(finished: false);
        }

        private void FinishTransposing()
        {
            var edit = _transpositionEdit;
            _transpositionEdit = null;
            if (_transposition == null)
            {
                edit?.Commit();   // the music changed under the drag: what was moved is still one undo step
                ForgetTransposition();
                return;
            }
            if (edit == null) return;   // pressed and let go: nothing moved

            _announcingTransposition = true;
            try { _transposition.AnnounceChange(); }
            finally { _announcingTransposition = false; }
            edit.Commit();
            (PitchFocusSource as Composition)?.NoteValueChangedInPlace();

            foreach (var lane in NoteLanes().ToList()) lane.ShowTransposedNotes(finished: true);
            // Notes moved off the rows Pitch focus shows: the rows are measured again.
            if (_pitchFocusActive && TryGetNotePitchRange(out int lowest, out int highest)
                && (lowest < _pitchFocusMin || highest > _pitchFocusMax))
                ApplyPitchFocus();

            string said = DescribeTransposition(_transposition)
                + (_transposesWithoutScale ? " No key or mode is declared here, so they move by semitones." : "");
            if (VM != null) VM.StatusText = said;
            TraceLogger.LogInspectorEvent("PianoRoll", said);
        }

        private static string DescribeTransposition(AdjustableTransposition transposition)
        {
            bool all = transposition.WasBegunOn(null);
            string notes = all ? "All notes" : transposition.NoteCount == 1 ? "The selected note" : $"{transposition.NoteCount} selected notes";
            if (transposition.Value == 0) return $"{notes} back at the starting pitch{(transposition.NoteCount == 1 ? "" : "es")}.";
            int steps = Math.Abs(transposition.Value);
            string unit = transposition.Unit == TranspositionUnit.ScaleDegrees ? "scale degree" : "semitone";
            return $"{notes} transposed {(transposition.Value > 0 ? "up" : "down")} {steps} {unit}{(steps == 1 ? "" : "s")} in all.";
        }

        /// <summary>The number goes back to 0 and the next drag starts from where the notes are now.</summary>
        private void ForgetTransposition()
        {
            foreach (var bar in _transpositionWatchedBars) bar.EventsChanged -= Transposition_BarChanged;
            _transpositionWatchedBars.Clear();
            _transposition = null;
            TransposeStrip.SetLimits(-127, 127);
            TransposeStrip.Show(0);
        }

        // Every bar, not only those with notes: a note written into an empty bar, or a key
        // signature, changes what the number speaks of.
        private void WatchBars(IEnumerable<Measure> measures)
        {
            foreach (var measure in measures)
                foreach (var bar in measure.ChannelBars)
                {
                    if (bar == null) continue;
                    bar.EventsChanged += Transposition_BarChanged;
                    _transpositionWatchedBars.Add(bar);
                }
        }

        private void Transposition_BarChanged(object? sender, EventArgs e)
        {
            if (!_announcingTransposition) ForgetTransposition();
        }

        private void TransposeUnitButton_Click(object sender, RoutedEventArgs e)
        {
            ShowTranspositionUnit(_transpositionUnit == TranspositionUnit.ScaleDegrees
                ? TranspositionUnit.Semitones
                : TranspositionUnit.ScaleDegrees);
            ForgetTransposition();
        }

        private void ShowTranspositionUnit(TranspositionUnit unit)
        {
            _transpositionUnit = unit;
            bool degrees = unit == TranspositionUnit.ScaleDegrees;
            TransposeUnitButton.Content = degrees ? "Degrees" : "Semitones";
            SplitBorderToggle.SetState(TransposeUnitButton,
                degrees ? SplitBorderToggleState.Initial : SplitBorderToggleState.Alternate);
        }
    }
}
