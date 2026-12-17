using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Chords;
using Zylafaun.ViewModels;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D178 second amendment (his order 2026-12-17: "It should indicate the chord state, but, for
    /// example, allow me to click the minus button to change it to a minor chord or change the
    /// inversion"): a chord placed in the roll lights its triad's quality key and its position
    /// key on the Chords palette; another quality key makes its triad of that quality, another
    /// position key puts it in that position, and its own quality key adds a doubling.
    /// </summary>
    public class PlacedChordKeysTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static (List<int>, List<Accidental>) Tones(params (int Pitch, Accidental Spelling)[] tones)
            => (tones.Select(t => t.Pitch).ToList(), tones.Select(t => t.Spelling).ToList());

        private const Accidental N = Accidental.Natural, Fl = Accidental.Flat, Sh = Accidental.Sharp;

        // ── The changes themselves, with no window ──

        [Fact]
        public void Minus_makes_a_major_triad_minor_where_it_stands()
        {
            var (p, s) = Tones((60, N), (64, N), (67, N));
            var change = ChordQualityAndPosition.WithQuality(p, s, TriadQuality.Minor, out _);
            Assert.NotNull(change);
            Assert.Equal(new[] { 60, 63, 67 }, change!.Pitches);
            Assert.Equal(new[] { N, Fl, N }, change.Spellings);   // E flat, not D sharp
            Assert.Equal("minor triad", change.Reading.QualityName);
            Assert.Equal(0, change.Reading.Inversion);
        }

        [Fact]
        public void A_quality_change_keeps_the_position_and_the_doublings()
        {
            // C major, first inversion, the root doubled: E4 G4 C5 C6.
            var (p, s) = Tones((64, N), (67, N), (72, N), (84, N));
            var change = ChordQualityAndPosition.WithQuality(p, s, TriadQuality.Minor, out _);
            Assert.Equal(new[] { 63, 67, 72, 84 }, change!.Pitches);
            Assert.Equal(1, change.Reading.Inversion);
        }

        [Fact]
        public void A_seventh_chord_keeps_its_seventh_so_a_dominant_seventh_made_minor_is_a_minor_seventh()
        {
            var (p, s) = Tones((60, N), (64, N), (67, N), (70, Fl));
            var change = ChordQualityAndPosition.WithQuality(p, s, TriadQuality.Minor, out _);
            Assert.Equal(new[] { 60, 63, 67, 70 }, change!.Pitches);
            Assert.Equal("minor seventh", change.Reading.QualityName);
        }

        [Fact]
        public void A_change_that_makes_no_standard_seventh_chord_is_refused()
        {
            var (p, s) = Tones((60, N), (64, N), (67, N), (70, Fl));
            Assert.Null(ChordQualityAndPosition.WithQuality(p, s, TriadQuality.Augmented, out string reason));
            Assert.Contains("nothing changed", reason);
        }

        [Fact]
        public void The_chords_own_quality_changes_nothing()
        {
            var (p, s) = Tones((60, N), (64, N), (67, N));
            Assert.Null(ChordQualityAndPosition.WithQuality(p, s, TriadQuality.Major, out _));
        }

        [Fact]
        public void A_sharp_root_spells_its_new_third_from_its_own_letter()
        {
            // C sharp major (C♯ E♯ G♯) made minor: C♯ E G♯, the E natural.
            var (p, s) = Tones((61, Sh), (65, Sh), (68, Sh));
            var change = ChordQualityAndPosition.WithQuality(p, s, TriadQuality.Minor, out _);
            Assert.Equal(new[] { 61, 64, 68 }, change!.Pitches);
            Assert.Equal(new[] { Sh, N, Sh }, change.Spellings);
        }

        [Fact]
        public void The_position_keys_turn_a_triad_and_stay_in_its_register()
        {
            var (p, s) = Tones((60, N), (64, N), (67, N));

            var first = ChordQualityAndPosition.InPosition(p, s, 2, out _);   // 6
            Assert.Equal(new[] { 72, 64, 67 }, first!.Pitches);              // E4 G4 C5
            Assert.Equal(1, first.Reading.Inversion);

            var second = ChordQualityAndPosition.InPosition(p, s, 3, out _);  // 6/4
            Assert.Equal(new[] { 60, 64, 55 }, second!.Pitches);             // G3 C4 E4: the bass nearer C4
            Assert.Equal(2, second.Reading.Inversion);

            var back = ChordQualityAndPosition.InPosition(second.Pitches, s, 1, out _);   // 5/3
            Assert.Equal(new[] { 60, 64, 67 }, back!.Pitches.OrderBy(x => x));
            Assert.Equal(0, back.Reading.Inversion);
        }

        [Fact]
        public void A_doubled_tone_never_lands_on_a_pitch_the_chord_holds()
        {
            var (p, s) = Tones((60, N), (64, N), (67, N), (72, N));
            var change = ChordQualityAndPosition.InPosition(p, s, 2, out _);
            Assert.Equal(4, change!.Pitches.Distinct().Count());
            Assert.Equal(64, change.Pitches.Min());
            Assert.Equal(1, change.Reading.Inversion);
        }

        [Fact]
        public void Position_keys_refuse_the_wrong_size_the_same_position_and_an_augmented_triad()
        {
            var (p, s) = Tones((60, N), (64, N), (67, N));
            Assert.Null(ChordQualityAndPosition.InPosition(p, s, 5, out _));   // a seventh chord's key
            Assert.Null(ChordQualityAndPosition.InPosition(p, s, 1, out _));   // root position already
            var (a, sa) = Tones((60, N), (64, N), (68, Sh));
            Assert.Null(ChordQualityAndPosition.InPosition(a, sa, 2, out _));
        }

        // ── The keypad ──

        private static ZyChord CMajor()
        {
            var chord = ChordSuperposition.Build(60, new[] { TriadQuality.Major }, velocity: 90, channel: 1)!;
            chord.StartTime = 0;
            chord.AbsoluteStartTime = 0;
            chord.MetricChronons = Q;
            chord.MetricLength = new MetricLength(4);
            return chord;
        }

        [Fact]
        public void A_selected_chord_lights_its_quality_and_position_and_its_other_keys_change_it()
        {
            RunOnSta(() =>
            {
                var vm = new PianoRollViewModel();
                vm.KeypadMode!.KeyDefinitions[KeypadKey.FuncH].Command.Execute(null);   // the Chords palette
                Assert.Equal("CHORDS", vm.KeypadMode.Name);
                var chord = CMajor();
                vm.SelectedChord = chord;

                Assert.Equal(new[] { KeypadKey.Add, KeypadKey.Num1 }.OrderBy(k => k), vm.ChordKeypadLitKeys.OrderBy(k => k));

                var changes = new List<PianoRollViewModel.ChordChangeRequest>();
                var doublings = new List<ZyChord>();
                vm.ChordChangeRequested += (_, r) => changes.Add(r);
                vm.ChordDoublingRequested += (_, c) => doublings.Add(c);
                var keys = vm.KeypadMode.KeyDefinitions;

                Assert.True(keys[KeypadKey.Subtract].Command.CanExecute(null));
                keys[KeypadKey.Subtract].Command.Execute(null);   // −: minor
                var minor = Assert.Single(changes);
                Assert.Same(chord, minor.Chord);
                Assert.Equal(new[] { 60, 63, 67 }, minor.Change.Pitches);

                keys[KeypadKey.Num2].Command.Execute(null);   // 6: first inversion
                Assert.Equal(new[] { 72, 64, 67 }, changes[1].Change.Pitches);

                keys[KeypadKey.Add].Command.Execute(null);   // its own quality: a doubling
                Assert.Same(chord, Assert.Single(doublings));
                Assert.Equal(2, changes.Count);

                Assert.False(keys[KeypadKey.Num1].Command.CanExecute(null));   // the position it is in
                Assert.False(keys[KeypadKey.Num5].Command.CanExecute(null));   // a seventh chord's
            });
        }

        [Fact]
        public void The_lane_writes_the_change_into_the_chords_own_tones_in_one_undo_step()
        {
            RunOnSta(() =>
            {
                var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
                var chord = CMajor();
                c.Measures[0].GetChannelBar(1)!.AddEvent(chord, c);
                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { 1 } };

                var (p, s) = (chord.Notes.Select(n => n.MidiNoteNum).ToList(), chord.Notes.Select(n => n.Accidental).ToList());
                var change = ChordQualityAndPosition.WithQuality(p, s, TriadQuality.Minor, out string why)!;
                Assert.True(lane.TryChangePlacedChord(chord, change, why));

                Assert.Equal(new[] { 60, 63, 67 }, chord.Notes.Select(n => n.MidiNoteNum).OrderBy(x => x));
                Assert.Contains(c.Measures[0].GetChannelBar(1)!.Events, e => ReferenceEquals(e, chord));

                UndoRedoManager.Instance.Undo();
                var restored = c.Measures[0].GetChannelBar(1)!.Events.OfType<ZyChord>().Single();
                Assert.Equal(new[] { 60, 64, 67 }, restored.Notes.Select(n => n.MidiNoteNum).OrderBy(x => x));
            });
        }

        private static void RunOnSta(Action body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    typeof(StreamListTests).GetMethod("EnsureApplicationResources", BindingFlags.Static | BindingFlags.NonPublic)!
                        .Invoke(null, null);
                    UndoRedoManager.Instance.Clear();
                    body();
                }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}
