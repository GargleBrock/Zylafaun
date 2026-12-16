using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Controls;
using System.Windows.Media;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Settings;
using Zylafaun.ViewModels;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D547 (his order 2026-11-25): "When the keypad is in the note mode and a note is clicked
    /// its state should appear as highlighted buttons on the keypad. If it's a dotted quarter,
    /// the dot would highlight, and the quarter would highlight in our highlight color. If it
    /// was tied right, the tied-right button would highlight. The same with tied left. Clicking
    /// the highlighted tie, or dot, or double dot, would undo those. Clicking the note would
    /// raise a single menu item that would say 'Convert to rest'. Clicking anywhere off that
    /// menu item would close it. Clicking on it would convert the selected note to a rest."
    /// </summary>
    public class KeypadNoteStateTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int Ch = 1;

        /// <summary>A 4/4 bar on one channel: a dotted quarter C tied to an eighth C, then a half D.</summary>
        private static (Composition c, ZyNote dotted, ZyNote eighth, ZyNote half) TiedBar()
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var measures = c.Measures.ToList();
            var dotted = NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 60, new MetricLength(4, 1), 100, Ch)!;
            var eighth = NotePlacement.PlaceNote(measures, c.ChannelCount, 3 * Q / 2, 60, new MetricLength(8), 100, Ch)!;
            var half = NotePlacement.PlaceNote(measures, c.ChannelCount, 2 * Q, 62, new MetricLength(2), 100, Ch)!;
            dotted.Tie |= TieFlags.Right;
            eighth.Tie |= TieFlags.Left;
            return (c, dotted, eighth, half);
        }

        [Fact]
        public void A_selected_notes_length_dots_and_ties_are_the_lit_keys_of_the_Notes_page_and_of_no_other()
        {
            RunOnSta(() =>
            {
                var (_, dotted, eighth, half) = TiedBar();
                var vm = new PianoRollViewModel();
                Assert.Equal("NOTES", vm.KeypadMode!.Name);

                Assert.Empty(vm.NoteKeypadLitKeys);   // nothing selected

                vm.SelectedNote = dotted;   // the quarter, the dot, and TieRight on the 7 key
                Assert.Equal(new[] { KeypadKey.Num4, KeypadKey.Decimal, KeypadKey.Num7 }.OrderBy(k => k),
                    vm.NoteKeypadLitKeys.OrderBy(k => k));
                // The palette-change event (D351) carries the same keys on this page, so it never puts them out.
                Assert.Equal(vm.NoteKeypadLitKeys.OrderBy(k => k), vm.ChordKeypadLitKeys.OrderBy(k => k));

                vm.SelectedNote = eighth;   // the eighth and TieLeft on Num Lock
                Assert.Equal(new[] { KeypadKey.NumLock, KeypadKey.Num8 }.OrderBy(k => k), vm.NoteKeypadLitKeys.OrderBy(k => k));

                vm.SelectedNote = half;
                Assert.Equal(new[] { KeypadKey.Num2 }, vm.NoteKeypadLitKeys);

                // Another page lights none of them.
                vm.KeypadMode.KeyDefinitions[KeypadKey.FuncR].Command.Execute(null);
                Assert.Equal("RESTS/ARTIFACTS", vm.KeypadMode.Name);
                Assert.Empty(vm.NoteKeypadLitKeys);
                Assert.Empty(vm.ChordKeypadLitKeys);
            });
        }

        [Fact]
        public void The_lit_length_key_opens_the_menu_and_every_other_length_key_goes_its_ordinary_way()
        {
            RunOnSta(() =>
            {
                PianoRollStreamModeSetting.TestOverride = RowStreamMode.Overwrite;
                try
                {
                    var (_, _, _, half) = TiedBar();
                    var vm = new PianoRollViewModel();
                    var menus = new List<KeypadKey>();
                    var lengths = new List<MetricLength>();
                    bool padOpen = true;
                    vm.SelectedNoteKeyMenuRequested = key => { if (!padOpen) return false; menus.Add(key); return true; };
                    vm.SelectedNoteLengthChangeRequested += (_, l) => lengths.Add(l);
                    vm.SelectedNote = half;
                    var keys = vm.KeypadMode!.KeyDefinitions;

                    keys[KeypadKey.Num2].Command.Execute(null);   // lit: the half's own key
                    Assert.Equal(new[] { KeypadKey.Num2 }, menus);
                    Assert.Empty(lengths);

                    keys[KeypadKey.Num4].Command.Execute(null);   // not lit: a length change
                    Assert.Single(menus);
                    Assert.Equal(4, Assert.Single(lengths).BaseNote);

                    // With the keypad shut (a keyboard press) the lit key does what it did before.
                    padOpen = false;
                    keys[KeypadKey.Num2].Command.Execute(null);
                    Assert.Single(menus);
                    Assert.Equal(2, lengths.Last().BaseNote);

                    // The pick: the view is asked to make the selected note a rest.
                    ZyNote? converted = null;
                    vm.SelectedNoteConvertToRestRequested += (_, n) => converted = n;
                    vm.ConvertSelectedNoteToRest();
                    Assert.Same(half, converted);
                }
                finally { PianoRollStreamModeSetting.TestOverride = null; }
            });
        }

        [Fact]
        public void The_lit_dot_key_takes_the_dot_off_under_every_entry_of_the_list()
        {
            RunOnSta(() =>
            {
                try
                {
                    var (_, dotted, _, _) = TiedBar();
                    var vm = new PianoRollViewModel();
                    var lengths = new List<MetricLength>();
                    vm.SelectedNoteLengthChangeRequested += (_, l) => lengths.Add(l);
                    vm.SelectedNote = dotted;
                    var keys = vm.KeypadMode!.KeyDefinitions;

                    foreach (var (mode, _) in RowStreamModeSetting.Entries)
                    {
                        PianoRollStreamModeSetting.TestOverride = mode;
                        lengths.Clear();
                        keys[KeypadKey.Decimal].Command.Execute(null);   // lit: the note's one dot
                        var made = Assert.Single(lengths);
                        Assert.Equal(4, made.BaseNote);
                        Assert.Equal(0, made.Dots);
                    }

                    // Under Decompose an UNLIT dot key still waits for the length key (D439).
                    PianoRollStreamModeSetting.TestOverride = RowStreamMode.Decompose;
                    lengths.Clear();
                    keys[KeypadKey.Num0].Command.Execute(null);
                    Assert.Empty(lengths);
                }
                finally { PianoRollStreamModeSetting.TestOverride = null; }
            });
        }

        [Fact]
        public void Convert_to_rest_puts_a_rest_of_the_notes_length_in_its_place_unties_its_partner_and_undoes_in_one_step()
        {
            RunOnSta(() =>
            {
                var undo = Zylafaun.Services.UndoRedoManager.Instance;
                try
                {
                    var (c, dotted, eighth, half) = TiedBar();
                    var bar = c.Measures.First().GetChannelBar(Ch)!;
                    var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };
                    undo.Clear();

                    Assert.True(lane.TryConvertNoteToRest(dotted));

                    var rest = Assert.IsType<ZyRest>(bar.Events.Single(e => e.AbsoluteStartTime == 0 && e is not ChronLine));
                    Assert.Equal(3 * Q / 2, rest.MetricChronons);
                    Assert.Equal(4, rest.WrittenValue!.BaseNote);
                    Assert.Equal(1, rest.WrittenValue.Dots);
                    // Its partner is no longer tied to it; nothing moved.
                    Assert.False(eighth.TiedLeft);
                    Assert.Equal(3 * Q / 2, eighth.AbsoluteStartTime);
                    Assert.Equal(2 * Q, half.AbsoluteStartTime);
                    Assert.DoesNotContain(dotted, bar.Events.OfType<ZyNote>());

                    undo.Undo();
                    var back = bar.Events.OfType<ZyNote>().Single(n => n.AbsoluteStartTime == 0);
                    Assert.Equal(60, back.MidiNoteNum);
                    Assert.Equal(3 * Q / 2, back.MetricChronons);
                    Assert.True(back.TiedRight);
                    Assert.True(bar.Events.OfType<ZyNote>().Single(n => n.AbsoluteStartTime == 3 * Q / 2).TiedLeft);
                    Assert.Empty(bar.Events.OfType<ZyRest>());
                }
                finally { undo.Clear(); }
            });
        }

        [Fact]
        public void Convert_to_rest_on_a_tuplet_member_leaves_a_rest_of_the_members_length_in_the_group()
        {
            RunOnSta(() =>
            {
                var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
                var measures = c.Measures.ToList();
                var trip = new MetricLength(4, 0, 3, 2);
                NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 60, trip, 100, Ch);
                var middle = NotePlacement.PlaceNote(measures, c.ChannelCount, 2 * Q / 3, 62, trip, 100, Ch)!;
                NotePlacement.PlaceNote(measures, c.ChannelCount, 4 * Q / 3, 64, trip, 100, Ch);
                NotePlacement.PlaceNote(measures, c.ChannelCount, 2 * Q, 65, new MetricLength(2), 100, Ch);
                var measure = measures[0];
                var bar = measure.GetChannelBar(Ch)!;
                TupletGroups.Place(bar, measure.StartTime, measure.MeasureNumber, 0, 2 * Q, 3, 2, c);
                TupletGroups.NotateMembers(bar);
                var lane = new NoteChannelLane { Composition = c, ChannelIndices = new List<int> { Ch } };

                Assert.True(lane.TryConvertNoteToRest(middle));

                var rest = Assert.IsType<ZyRest>(bar.Events.Single(e => TupletGroups.IsMemberKind(e) && e.AbsoluteStartTime == 2 * Q / 3));
                Assert.Equal(2 * Q / 3, rest.MetricChronons);
                Assert.Equal(4, rest.Notated.BaseNote);
                Assert.Equal(3, rest.Notated.Tuplet);
                Assert.Equal(3, Assert.Single(TupletGroups.GroupsIn(bar)).Members.Count);
                Zylafaun.Services.UndoRedoManager.Instance.Clear();
            });
        }

        [Fact]
        public void The_pad_lights_the_keys_its_page_names_in_the_highlight_colour_and_puts_them_out_again()
        {
            RunOnSta(() =>
            {
                var (_, dotted, _, _) = TiedBar();
                var vm = new PianoRollViewModel();
                var pad = new KeypadControl { CurrentMode = vm.KeypadMode! };

                vm.SelectedNote = dotted;
                pad.RefreshKeyStates();
                Assert.Equal(new[] { KeypadKey.Num4, KeypadKey.Decimal, KeypadKey.Num7 }.OrderBy(k => k), pad.LitKeys.OrderBy(k => k));
                var quarter = (Button)pad.FindName("BtnNum4");
                Assert.Equal(Color.FromRgb(0x1D, 0xDD, 0xE0), ((SolidColorBrush)quarter.Background).Color);
                Assert.Equal(Colors.Black, ((SolidColorBrush)quarter.Foreground).Color);

                vm.SelectedNote = null;
                pad.RefreshKeyStates();
                Assert.Empty(pad.LitKeys);
                Assert.Equal(Color.FromRgb(0x55, 0x55, 0x55), ((SolidColorBrush)quarter.Background).Color);
            });
        }

        private static void RunOnSta(Action body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try { body(); }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}
