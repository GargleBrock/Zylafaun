using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Settings;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Group selection on the row staff (D388 fourth amendment, 2026-10-22, slice 2 of the
    /// ROW STUDIO build order; the gestures of D379): the selection's model and what the
    /// keypad's edits do to a group. The gestures themselves need the engraving and are
    /// auditioned by hand; the model and the group edits are checked here on an unrendered
    /// staff.
    /// </summary>
    public class EngravedStaffSelectionTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static List<Measure> Bars(int count)
        {
            var list = new List<Measure>();
            for (int i = 0; i < count; i++)
            {
                var m = new Measure(i + 1, 1) { StartTime = (ulong)i * W, Duration = W };
                m.SetChannelBar(0, new ChannelBar_Voice(0, i + 1));
                list.Add(m);
            }
            return list;
        }

        private static List<ZyNote> Quarters(List<Measure> bars)
        {
            var notes = new List<ZyNote>();
            for (int i = 0; i < bars.Count * 4; i++)
            {
                var m = bars[i / 4];
                var n = new ZyNote((ulong)(i % 4) * Q, Q, 60 + i, 80, 0, EventSourceKind.User);
                m.GetChannelBar(0)!.AddEventDirect(n);
                notes.Add(n);
            }
            return notes;
        }

        [Fact]
        public void TheSelection_ClickAloneShiftClickTogglesAndABoxReplacesOrAdds()
        {
            RunOnStaThread(() =>
            {
                var bars = Bars(1);
                var notes = Quarters(bars);
                var staff = new EngravedStaffControl();
                staff.SetSource(bars, 0);
                int changes = 0;
                staff.SelectedNoteChanged += (_, _) => changes++;

                staff.SelectOnly(notes[1]);
                Assert.Same(notes[1], staff.SelectedNote);
                Assert.Equal(1, staff.SelectionCount);

                // Shift+click adds, the clicked note the anchor; again removes it, and the
                // anchor falls to the first remaining in stream order.
                staff.ToggleSelected(notes[3]);
                Assert.Same(notes[3], staff.SelectedNote);
                Assert.Equal(new[] { notes[1], notes[3] }, staff.SelectedNotes);
                staff.ToggleSelected(notes[3]);
                Assert.Same(notes[1], staff.SelectedNote);
                Assert.Equal(1, staff.SelectionCount);

                // A box replaces; a Shift box adds.
                staff.SelectGroup(new[] { notes[2], notes[3] }, add: false);
                Assert.Equal(new[] { notes[2], notes[3] }, staff.SelectedNotes);
                Assert.Same(notes[2], staff.SelectedNote);
                staff.SelectGroup(new[] { notes[0] }, add: true);
                Assert.Equal(new[] { notes[0], notes[2], notes[3] }, staff.SelectedNotes);
                Assert.Same(notes[2], staff.SelectedNote);

                staff.ClearSelection();
                Assert.Null(staff.SelectedNote);
                Assert.Equal(0, staff.SelectionCount);
                Assert.Equal(6, changes);
            });
        }

        [Fact]
        public void AGroup_TakesOneLength_InOneUndoStep_AndDeleteSparesTheLonePitch()
        {
            RunOnStaThread(() =>
            {
                var bars = Bars(1);
                var notes = Quarters(bars);
                var staff = new EngravedStaffControl { Mode = LengthenMode.PushAll };
                staff.SetSource(bars, 0);
                UndoRedoManager.Instance.Clear();
                // The rule box answers Follow Rule here (D390 eleventh amendment).
                var asked = new List<string>();
                staff.RuleViolationPrompt = reason => { asked.Add(reason); return false; };

                // D388: "they can be given the same note length by selecting a note length
                // from the keypad." Two quarters made halves; the row stretches by a half.
                staff.SelectGroup(new[] { notes[1], notes[2] }, add: false);
                Assert.True(staff.SetSelectedLength(MetricLength.Half));
                Assert.Equal(2 * Q, notes[1].MetricChronons);
                // The second half crosses the bar line: a quarter tied to a quarter.
                Assert.True(StreamPush.TryChainSpan(bars, notes[2], out _, out ulong chain));
                Assert.Equal(2 * Q, chain);
                Assert.Equal(3 * Q, notes[2].AbsoluteStartTime);
                Assert.Equal(5 * Q, notes[3].AbsoluteStartTime);
                Assert.Equal(2, bars.Count);
                Assert.Equal(2, staff.SelectionCount);

                // One undo step for the group.
                Assert.True(UndoRedoManager.Instance.CanUndo);
                UndoRedoManager.Instance.Undo();
                Assert.False(UndoRedoManager.Instance.CanUndo);
                Assert.Single(bars);
                Assert.Equal(0, staff.SelectionCount);

                // Delete on a group: the repercussion goes, the lone pitch is refused and
                // stays selected.
                var fresh = bars[0].GetChannelBar(0)!.Events.OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).ToList();
                fresh[1].MidiNoteNum = fresh[0].MidiNoteNum;
                staff.SelectGroup(new[] { fresh[1], fresh[2] }, add: false);
                Assert.True(staff.DeleteSelected());
                Assert.Null(fresh[1].OwningBar);
                Assert.NotNull(fresh[2].OwningBar);
                Assert.Equal(Q, fresh[2].AbsoluteStartTime);
                Assert.Equal(new[] { fresh[2] }, staff.SelectedNotes);
                Assert.Same(fresh[2], staff.SelectedNote);
                Assert.Single(asked);
                Assert.Contains("only a note beside a repeat of its pitch class may go", asked[0]);

                // Override Rule: the lone note goes after all.
                staff.RuleViolationPrompt = _ => true;
                Assert.True(staff.DeleteSelected());
                Assert.Null(fresh[2].OwningBar);
                Assert.Equal(0, staff.SelectionCount);
            });
        }

        [Fact]
        public void TheRuleBox_AsksOncePerGroupEdit_AndItsAnswerHoldsForTheGroup()
        {
            RunOnStaThread(() =>
            {
                var bars = Bars(1);
                var notes = Quarters(bars);
                var staff = new EngravedStaffControl { Mode = LengthenMode.PushAll };
                staff.SetSource(bars, 0);
                int asks = 0;
                staff.RuleViolationPrompt = _ => { asks++; return true; };

                // Three lone pitches deleted at once: one question, one answer for all.
                staff.SelectGroup(new[] { notes[0], notes[1], notes[2] }, add: false);
                Assert.True(staff.DeleteSelected());
                Assert.Equal(1, asks);
                Assert.Null(notes[0].OwningBar);
                Assert.Null(notes[1].OwningBar);
                Assert.Null(notes[2].OwningBar);
                Assert.Equal(0UL, notes[3].AbsoluteStartTime);
            });
        }

        // D390 seventeenth amendment (2026-11-02), retiring the fifteenth's lasting approval
        // of a note: "we should not allow cascading approvals of eliminating row notes. When
        // the warning box comes up it should have a checkbox which allows approval of such
        // overwrites or deletions within the span being edited. Otherwise every time you
        // eliminate a row note, it has to be approved. The span does not remember that
        // setting after it has been closed."
        [Fact]
        public void EveryRowNoteTakenOutIsAskedAbout_UnlessTheCheckboxAllowedItUntilTheSpanCloses()
        {
            RunOnStaThread(() =>
            {
                var bars = Bars(3);
                var notes = Quarters(bars);
                var staff = new EngravedStaffControl { Mode = LengthenMode.Overwrite };
                staff.SetSource(bars, 0);
                int asks = 0;
                staff.RuleViolationPrompt = _ => { asks++; return true; };

                // Lengthening the first note writes the lone second note out: asked.
                staff.SelectOnly(notes[0]);
                Assert.True(staff.SetSelectedLength(MetricLength.Half));
                Assert.Equal(1, asks);
                Assert.False(staff.RulePermissions.Allows(RowRuleChange.WriteOver));

                // The same note lengthened again writes out more: asked again.
                Assert.True(staff.SetSelectedLength(MetricLength.Whole));
                Assert.Equal(2, asks);

                // Override Rule with the checkbox: this change and every later one go through.
                staff.RuleViolationPrompt = _ => { asks++; return new Views.Dialogs.RuleBoxAnswer(true, true); };
                staff.SelectOnly(notes[4]);
                Assert.True(staff.SetSelectedLength(MetricLength.Half));
                Assert.Equal(3, asks);
                Assert.True(staff.RulePermissions.Allows(RowRuleChange.WriteOver));
                staff.SelectOnly(notes[6]);
                Assert.True(staff.SetSelectedLength(MetricLength.Half));
                Assert.Equal(3, asks);

                // The span closed: asked again.
                staff.EndRulePermissions("the span was closed");
                Assert.False(staff.RulePermissions.Allows(RowRuleChange.WriteOver));
                staff.RuleViolationPrompt = _ => { asks++; return true; };
                staff.SelectOnly(notes[8]);
                Assert.True(staff.SetSelectedLength(MetricLength.Half));
                Assert.Equal(4, asks);

                // Other bars on the staff end it too.
                staff.RuleViolationPrompt = _ => { asks++; return new Views.Dialogs.RuleBoxAnswer(true, true); };
                staff.SelectOnly(notes[10]);
                Assert.True(staff.SetSelectedLength(MetricLength.Half));
                Assert.True(staff.RulePermissions.Allows(RowRuleChange.WriteOver));
                staff.SetSource(Bars(1), 0);
                Assert.False(staff.RulePermissions.Allows(RowRuleChange.WriteOver));

                // The checkbox with Follow Rule allows nothing.
                Assert.False(new Views.Dialogs.RuleBoxAnswer(false, false).AllowInSpan);
            });
        }

        // D390 sixteenth amendment (2026-11-02): "when I click the tied note to extend it from
        // there, nothing happens, and that is not correct. I should be able to extend it with
        // the keypad as before, with the same question asked."
        [Fact]
        public void ATiedNoteSelectedOnItsOwn_TakesTheLengthItself_AndTheRuleAsksForIt()
        {
            RunOnStaThread(() =>
            {
                var bars = Bars(3);
                var notes = Quarters(bars);
                var staff = new EngravedStaffControl { Mode = LengthenMode.Overwrite };
                staff.SetSource(bars, 0);
                int asks = 0;
                staff.RuleViolationPrompt = _ => { asks++; return true; };

                // The quarter at the end of the first bar made a half: tied across the bar
                // line to a quarter of its pitch, writing out the first note of bar 2.
                staff.SelectOnly(notes[3]);
                Assert.True(staff.SetSelectedLength(MetricLength.Half));
                Assert.Equal(1, asks);
                var tied = bars[1].GetChannelBar(0)!.Events.OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).First();
                Assert.Equal(notes[3].MidiNoteNum, tied.MidiNoteNum);
                Assert.Equal(W, tied.AbsoluteStartTime);
                Assert.Equal(Q, tied.MetricChronons);

                // The tied quarter clicked and given a half: it becomes a half itself, the
                // chain three quarters, writing out the next lone note — asked about.
                staff.SelectOnly(tied);
                Assert.Equal(MetricLength.Quarter.GetDurationInChronons(), staff.SelectedWrittenLength!.GetDurationInChronons());
                Assert.True(staff.SetSelectedLength(MetricLength.Half));
                Assert.Equal(2, asks);
                Assert.True(StreamPush.TryChainSpan(bars, notes[3], out ulong start, out ulong chain));
                Assert.Equal(3 * Q, start);
                Assert.Equal(3 * Q, chain);
                Assert.Null(notes[5].OwningBar);
                Assert.Equal(6 * Q, notes[6].AbsoluteStartTime);

                // The tied note stays selected, a half now, and extends again from there —
                // asked again (seventeenth amendment: every row note taken out is asked about).
                var stillTied = staff.SelectedNote!;
                Assert.Equal(W, stillTied.AbsoluteStartTime);
                Assert.Equal(2 * Q, staff.SelectedWrittenLength!.GetDurationInChronons());
                Assert.True(staff.SetSelectedLength(new MetricLength(2, 1)));
                Assert.Equal(3, asks);
                Assert.True(StreamPush.TryChainSpan(bars, notes[3], out _, out chain));
                Assert.Equal(4 * Q, chain);

                // The chain's first note still gives the whole chain the length (D388): a
                // half makes the four-quarter chain a half, the rest an artifact (D390
                // twenty-first amendment).
                staff.SelectOnly(notes[3]);
                Assert.Equal(4 * Q, staff.SelectedWrittenLength!.GetDurationInChronons());
                Assert.True(staff.SetSelectedLength(MetricLength.Half));
                Assert.True(StreamPush.TryChainSpan(bars, notes[3], out _, out chain));
                Assert.Equal(2 * Q, chain);
                var freed = bars.SelectMany(m => m.GetChannelBar(0)!.Events)
                    .Where(e => e.AbsoluteStartTime >= 5 * Q && e.AbsoluteStartTime < 7 * Q).ToList();
                Assert.All(freed, e => Assert.True(StreamPush.IsArtifact(e)));
                Assert.Equal(2 * Q, freed.Aggregate(0UL, (sum, e) => sum + (e.MetricChronons ?? 0UL)));
            });
        }

        // D388 seventh amendment (2026-11-02): "When a note is selected in the notation lane it
        // should move up and down by semitones in response to the up arrow and down arrow."
        [Fact]
        public void TheArrows_MoveTheSelectedNoteBySemitones_TiedChainWhole_RowRuleAsked_OneUndoStep()
        {
            RunOnStaThread(() =>
            {
                var bars = Bars(2);
                var notes = Quarters(bars);
                var staff = new EngravedStaffControl { Mode = LengthenMode.Overwrite };
                staff.SetSource(bars, 0);
                var history = new UndoRedoManager();
                staff.UndoHistory = history;
                var asked = new List<string>();
                staff.RuleViolationPrompt = reason => { asked.Add(reason); return true; };

                // A repercussion moves without asking: notes[1] repeats notes[0]'s pitch class.
                notes[1].MidiNoteNum = notes[0].MidiNoteNum + 12;
                staff.SelectOnly(notes[1]);
                Assert.True(staff.NudgeSelectedPitch(+1));
                Assert.Equal(notes[0].MidiNoteNum + 13, notes[1].MidiNoteNum);
                Assert.Empty(asked);
                Assert.Same(notes[1], staff.SelectedNote);

                // A pitch class's only note asks first; Follow Rule leaves it.
                staff.RuleViolationPrompt = reason => { asked.Add(reason); return false; };
                // G#5 between E4 and F#4: a semitone either side is still no neighbour's class.
                notes[5].MidiNoteNum = 80;
                int before = notes[5].MidiNoteNum;
                staff.SelectOnly(notes[5]);
                Assert.False(staff.NudgeSelectedPitch(-1));
                Assert.Equal(before, notes[5].MidiNoteNum);
                Assert.Single(asked);
                Assert.Contains("out of the row", asked[0]);

                // Override Rule moves it, in one undo step.
                staff.RuleViolationPrompt = reason => { asked.Add(reason); return true; };
                Assert.True(staff.NudgeSelectedPitch(-1));
                Assert.Equal(before - 1, notes[5].MidiNoteNum);
                Assert.Equal(2, asked.Count);

                // D388 eighth amendment: "Once approval is given for that particular event, no
                // further approval is needed until some operation other than moving that note
                // is selected." Further presses on the same note: not asked.
                Assert.True(staff.NudgeSelectedPitch(-1));
                Assert.True(staff.NudgeSelectedPitch(+1));
                Assert.Equal(before - 1, notes[5].MidiNoteNum);
                Assert.Equal(2, asked.Count);

                // Another operation ends the run: the note selected again (a selection
                // change), the next press asks again.
                staff.SelectOnly(notes[6]);
                staff.SelectOnly(notes[5]);
                Assert.True(staff.NudgeSelectedPitch(+1));
                Assert.Equal(3, asked.Count);
                Assert.Equal(before, notes[5].MidiNoteNum);
                history.Undo();
                history.Undo();
                history.Undo();
                history.Undo();
                var restored = bars[1].GetChannelBar(0)!.Events.OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).ElementAt(1);
                Assert.Equal(before, restored.MidiNoteNum);

                // A tied chain moves whole: the quarter at the end of bar 1 made a half is
                // tied over the bar line; its tied part selected moves the first with it.
                var fresh = bars.SelectMany(m => m.GetChannelBar(0)!.Events).OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).ToList();
                staff.SelectOnly(fresh[3]);
                Assert.True(staff.SetSelectedLength(MetricLength.Half));
                var chain = StreamPush.TiedChain(bars, fresh[3]);
                Assert.Equal(2, chain.Count);
                staff.SelectOnly(chain[1]);
                int pitch = chain[0].MidiNoteNum;
                Assert.True(staff.NudgeSelectedPitch(+1));
                Assert.All(StreamPush.TiedChain(bars, chain[0]), n => Assert.Equal(pitch + 1, n.MidiNoteNum));
            });
        }

        // D388 ninth amendment (2026-11-02): "There needs to be a third option on that message
        // box, which would be 'Compensate changed notes.' With this selected, when you raise or
        // lower a note's pitch, the note that was changed is substituted for the original
        // note, which moved from its row pitch, thus keeping the row in balance."
        [Fact]
        public void CompensateChangedNotes_KeepsEveryPitchClass_ThroughARunOfPresses()
        {
            RunOnStaThread(() =>
            {
                var bars = Bars(3);
                var notes = Quarters(bars);   // C4 to B4, one of each pitch class: a row
                var staff = new EngravedStaffControl { Mode = LengthenMode.Overwrite };
                staff.SetSource(bars, 0);
                var history = new UndoRedoManager();
                staff.UndoHistory = history;
                int asks = 0;
                staff.RuleViolationPrompt = _ => { asks++; return Views.Dialogs.RuleBoxAnswer.CompensateChangedNotes; };
                int[] Pitches() => bars.SelectMany(m => m.GetChannelBar(0)!.Events).OfType<ZyNote>()
                    .OrderBy(n => n.AbsoluteStartTime).Select(n => n.MidiNoteNum).ToArray();
                void AllTwelve() => Assert.Equal(12, Pitches().Select(p => p % 12).Distinct().Count());

                // D4 up to D#4: the D#4 beside it takes D, a semitone down.
                staff.SelectOnly(notes[2]);
                Assert.True(staff.NudgeSelectedPitch(+1));
                Assert.Equal(1, asks);
                Assert.Equal(63, notes[2].MidiNoteNum);
                Assert.Equal(62, notes[3].MidiNoteNum);
                AllTwelve();

                // Up again, to E4: the D#4 goes back, and the E4 takes D instead. Not asked.
                Assert.True(staff.NudgeSelectedPitch(+1));
                Assert.Equal(1, asks);
                Assert.Equal(64, notes[2].MidiNoteNum);
                Assert.Equal(63, notes[3].MidiNoteNum);
                Assert.Equal(62, notes[4].MidiNoteNum);
                AllTwelve();

                // Down twice, home: every other note back where it stood.
                Assert.True(staff.NudgeSelectedPitch(-1));
                Assert.True(staff.NudgeSelectedPitch(-1));
                Assert.Equal(Enumerable.Range(60, 12).ToArray(), Pitches());

                // Ctrl+Z takes back one press, the other note's change with it.
                history.Undo();
                Assert.Equal(new[] { 60, 61, 63, 62, 64, 65, 66, 67, 68, 69, 70, 71 }, Pitches());
            });
        }

        // D390 eighteenth amendment (2026-11-02): "It's going to have to keep track of all the
        // kinds of changes that have been allowed while working on a span and which settings
        // are cleared once the span is closed."
        [Fact]
        public void TheCheckbox_AllowsEachKindOfChangeOnItsOwn_WithItsAnswer_UntilTheSpanCloses()
        {
            RunOnStaThread(() =>
            {
                var bars = Bars(3);
                var notes = Quarters(bars);   // C4 to B4, one of each pitch class
                var staff = new EngravedStaffControl { Mode = LengthenMode.Overwrite };
                staff.SetSource(bars, 0);
                var asked = new List<string>();

                // A move answered Compensate Changed Notes with the checkbox: moves compensate
                // from now on, a new run on another note included, without asking.
                staff.RuleViolationPrompt = reason => { asked.Add(reason); return new Views.Dialogs.RuleBoxAnswer(true, true, true); };
                staff.SelectOnly(notes[2]);
                Assert.True(staff.NudgeSelectedPitch(+1));
                Assert.Single(asked);
                Assert.True(staff.RulePermissions.Compensates(RowRuleChange.Move));
                Assert.Equal(62, notes[3].MidiNoteNum);
                staff.SelectOnly(notes[9]);
                Assert.True(staff.NudgeSelectedPitch(-1));
                Assert.Single(asked);
                Assert.Equal(68, notes[9].MidiNoteNum);
                Assert.Equal(69, notes[8].MidiNoteNum);

                // Writing over is another kind: still asked, and allowed with the checkbox.
                staff.RuleViolationPrompt = reason => { asked.Add(reason); return new Views.Dialogs.RuleBoxAnswer(true, true); };
                staff.SelectOnly(notes[4]);
                Assert.True(staff.SetSelectedLength(MetricLength.Half));
                Assert.Equal(2, asked.Count);
                Assert.True(staff.RulePermissions.Allows(RowRuleChange.WriteOver));
                Assert.False(staff.RulePermissions.Compensates(RowRuleChange.WriteOver));

                // Deleting is a third: still asked.
                staff.RuleViolationPrompt = reason => { asked.Add(reason); return false; };
                staff.SelectOnly(notes[10]);
                Assert.False(staff.DeleteSelected());
                Assert.Equal(3, asked.Count);
                Assert.False(staff.RulePermissions.Allows(RowRuleChange.Delete));

                // The span closed: every kind is asked about again.
                staff.EndRulePermissions("the span was closed");
                Assert.Empty(staff.RulePermissions.Kinds);
                staff.SelectOnly(notes[0]);
                Assert.False(staff.NudgeSelectedPitch(+1));
                Assert.Equal(4, asked.Count);
            });
        }

        [Fact]
        public void TheSameDotKeyAgain_TakesTheDotOff_AndAMixedGroupTakesItFirst()
        {
            RunOnStaThread(() =>
            {
                var bars = Bars(2);
                var notes = Quarters(bars);
                var staff = new EngravedStaffControl { Mode = LengthenMode.Push };
                staff.SetSource(bars, 0);

                // D390 fourteenth amendment: "When I select a dotted note and then hit that
                // same dot value again, it should remove the dot."
                staff.SelectOnly(notes[0]);
                Assert.True(staff.ToggleSelectedDots(1));
                Assert.Equal(Q * 3 / 2, notes[0].MetricChronons);
                Assert.True(staff.ToggleSelectedDots(1));
                Assert.Equal(Q, notes[0].MetricChronons);

                // A different count is set, not taken off: one dot, then two.
                Assert.True(staff.ToggleSelectedDots(1));
                Assert.True(staff.ToggleSelectedDots(2));
                Assert.Equal(Q * 7 / 4, notes[0].MetricChronons);
                Assert.True(staff.ToggleSelectedDots(2));
                Assert.Equal(Q, notes[0].MetricChronons);

                // A group with one note dotted and one not: every note takes the dot; then,
                // all carrying it, every note loses it.
                staff.SelectOnly(notes[4]);
                Assert.True(staff.ToggleSelectedDots(1));
                staff.SelectGroup(new[] { notes[4], notes[5] }, add: false);
                Assert.True(staff.ToggleSelectedDots(1));
                Assert.Equal(Q * 3 / 2, notes[4].MetricChronons);
                Assert.Equal(Q * 3 / 2, notes[5].MetricChronons);
                Assert.True(staff.ToggleSelectedDots(1));
                Assert.Equal(Q, notes[4].MetricChronons);
                Assert.Equal(Q, notes[5].MetricChronons);
            });
        }

        // D390 twenty-second amendment (2026-11-03), his report: "I can select neither rests
        // nor artifacts."
        [Fact]
        public void ARestOrArtifact_IsSelectedAlone_TakesARestKey_AndDelete_OneUndoStepEach()
        {
            RunOnStaThread(() =>
            {
                var bars = Bars(1);
                var notes = Quarters(bars);
                var history = new UndoRedoManager();
                var staff = new EngravedStaffControl { Mode = LengthenMode.Overwrite, UndoHistory = history };
                staff.SetSource(bars, 0);
                staff.RuleViolationPrompt = _ => true;

                // A quarter made an eighth leaves an eighth artifact; selecting it drops the note.
                staff.SelectOnly(notes[1]);
                Assert.True(staff.SetSelectedLength(MetricLength.Eighth));
                var artifact = bars[0].GetChannelBar(0)!.Events.OfType<ZyRest>().Single();
                Assert.True(StreamPush.IsArtifact(artifact));
                staff.SelectRest(artifact);
                Assert.Same(artifact, staff.SelectedRest);
                Assert.Equal(0, staff.SelectionCount);
                Assert.Null(staff.SelectedNote);

                // A rest key fills it on purpose: an eighth rest now, nothing moving.
                Assert.True(staff.SetSelectedRestLength(MetricLength.Eighth));
                Assert.False(StreamPush.IsArtifact(artifact));
                Assert.Same(artifact, staff.SelectedRest);
                Assert.Equal(2 * Q, notes[2].AbsoluteStartTime);

                // Delete under Overwrite: the rest becomes an artifact again, nothing selected.
                Assert.True(staff.DeleteSelectedRest());
                Assert.True(StreamPush.IsArtifact(artifact));
                Assert.Null(staff.SelectedRest);

                // Each is one step for Ctrl+Z.
                history.Undo();
                Assert.False(bars[0].GetChannelBar(0)!.Events.OfType<ZyRest>().Single().SourceKind == EventSourceKind.Artifact);
                history.Undo();
                Assert.True(StreamPush.IsArtifact(bars[0].GetChannelBar(0)!.Events.OfType<ZyRest>().Single()));

                // Selecting a note drops the rest.
                var again = bars[0].GetChannelBar(0)!.Events.OfType<ZyRest>().Single();
                staff.SelectRest(again);
                staff.SelectOnly(notes[0]);
                Assert.Null(staff.SelectedRest);

                // D390 twenty-fourth amendment: a Notes key turns the selected artifact into a
                // note repeating the pitch before it; the new note is selected; one undo step.
                staff.SelectRest(again);
                Assert.True(staff.SetSelectedRestToNote(MetricLength.Eighth));
                Assert.Null(staff.SelectedRest);
                var made = staff.SelectedNote!;
                Assert.Equal(notes[1].MidiNoteNum, made.MidiNoteNum);
                Assert.Equal(Q + Q / 2, made.AbsoluteStartTime);
                Assert.Empty(bars[0].GetChannelBar(0)!.Events.OfType<ZyRest>());
                history.Undo();
                Assert.Single(bars[0].GetChannelBar(0)!.Events.OfType<ZyRest>());
            });
        }

        // D390 twenty-fifth amendment (2026-11-04), his report: "neither notes nor rests nor
        // artifacts respond to the dot buttons."
        [Fact]
        public void ASelectedRestOrArtifact_TakesTheDots_AndLosesThemOnTheSamePress_StayingWhatItIs()
        {
            RunOnStaThread(() =>
            {
                var bars = Bars(1);
                var notes = Quarters(bars);
                var staff = new EngravedStaffControl { Mode = LengthenMode.Overwrite };
                staff.SetSource(bars, 0);
                staff.RuleViolationPrompt = _ => true;

                // notes[1] made an eighth: an eighth artifact after it.
                staff.SelectOnly(notes[1]);
                Assert.True(staff.SetSelectedLength(MetricLength.Eighth));
                var artifact = bars[0].GetChannelBar(0)!.Events.OfType<ZyRest>().Single();

                // One dot: a dotted eighth artifact, still an artifact; under Overwrite its dot
                // is written over the front of notes[2].
                staff.SelectRest(artifact);
                Assert.True(staff.ToggleSelectedRestDots(1));
                Assert.True(StreamPush.IsArtifact(artifact));
                Assert.Equal(Q * 3 / 4, artifact.MetricChronons);
                Assert.Same(artifact, staff.SelectedRest);

                // The same dot again takes it off.
                Assert.True(staff.ToggleSelectedRestDots(1));
                Assert.Equal(Q / 2, artifact.MetricChronons);
                Assert.True(StreamPush.IsArtifact(artifact));
            });
        }

        // D406 eleventh amendment (2026-11-04): a span shows on the rhythm staff while it plays,
        // for the eye only — the written bars come back untouched, nothing may be edited.
        [Fact]
        public void APreview_ShowsOtherBars_RefusesEveryEdit_AndPutsTheSourceBack()
        {
            RunOnStaThread(() =>
            {
                var bars = Bars(1);
                var notes = Quarters(bars);
                var staff = new EngravedStaffControl { Mode = LengthenMode.PushAll };
                staff.SetSource(bars, 0);
                staff.RulePermissions.Allow(RowRuleChange.Delete, compensate: false);

                var other = Bars(2);
                var otherNotes = Quarters(other);
                staff.ShowPreview(other);
                Assert.True(staff.IsPreviewing);
                Assert.Equal(2, staff.MeasureCount);

                staff.SelectOnly(otherNotes[0]);
                Assert.False(staff.SetSelectedLength(MetricLength.Half));
                Assert.False(staff.DeleteSelected());
                Assert.False(staff.NudgeSelectedPitch(1));
                Assert.False(staff.PlaceRest(MetricLength.Quarter));
                Assert.Equal(Q, otherNotes[0].MetricChronons);

                staff.EndPreview();
                Assert.False(staff.IsPreviewing);
                Assert.Equal(1, staff.MeasureCount);
                Assert.Null(staff.SelectedNote);
                Assert.True(staff.RulePermissions.Allows(RowRuleChange.Delete));
                staff.SelectOnly(notes[0]);
                Assert.True(staff.SetSelectedLength(MetricLength.Eighth));
            });
        }

        [Fact]
        public void AWaitingDot_IsShownLitOnThePad()
        {
            RunOnStaThread(() =>
            {
                EnsureApplicationResources();
                var pad = new KeypadControl();
                var staff = new EngravedStaffControl();
                var keypad = new RowKeypad(staff, pad);

                // Nothing selected: the dot waits for the next length key, and is lit.
                Assert.True(keypad.TryExecute(KeypadKey.Decimal));
                Assert.Equal(1, keypad.PendingDots);
                var dot = (System.Windows.Controls.Button)pad.FindName("BtnDecimal");
                Assert.Equal(System.Windows.Media.Color.FromRgb(0x1D, 0xDD, 0xE0), ((System.Windows.Media.SolidColorBrush)dot.Background).Color);

                // Pressed again it is taken back, and the light goes.
                Assert.True(keypad.TryExecute(KeypadKey.Decimal));
                Assert.Equal(0, keypad.PendingDots);
                Assert.NotEqual(System.Windows.Media.Color.FromRgb(0x1D, 0xDD, 0xE0), ((System.Windows.Media.SolidColorBrush)dot.Background).Color);
            });
        }

        // The staff's markup reads the house brushes and styles from the application's
        // resources, which a test host has not loaded (as RowKeypadTests).
        private static void EnsureApplicationResources()
        {
            if (Application.Current != null) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
            {
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
                });
            }
        }

        private static void RunOnStaThread(ThreadStart testBody)
        {
            Exception? exception = null;
            var thread = new Thread(() =>
            {
                try { EnsureApplicationResources(); testBody(); }
                catch (Exception ex) { exception = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (exception is not null)
                throw new Xunit.Sdk.XunitException(exception.ToString());
        }
    }
}
