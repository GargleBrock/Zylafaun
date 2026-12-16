using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D399 (2026-10-24): the bar-signatures editor's writes — a time-signature change
    /// through the composition (every channel, the later measures moved, a shortened
    /// measure cut, a lengthened one filled with a rest) with its undo, and the key and
    /// clef markers on one channel at the measure's start.
    /// </summary>
    public class BarSignatureEditorTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static Composition FourBars()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            var bar = comp.Measures[0].GetChannelBar(1)!;
            bar.AddEvent(new ZyNote(0UL, 2 * Q, 60, channel: 1), comp);        // half note on beat 1
            bar.AddEvent(new ZyNote(2 * Q, Q, 62, channel: 1), comp);          // quarter on beat 3
            bar.AddEvent(new ZyNote(3 * Q, Q, 64, channel: 1), comp);          // quarter on beat 4
            return comp;
        }

        private static ZyNote[] NotesOf(Composition comp, int measureIndex, int channel)
            => comp.Measures[measureIndex].GetChannelBar(channel)!.Events.OfType<ZyNote>()
                .OrderBy(n => n.StartTime).ToArray();

        [Fact]
        public void ChangeMeter_ThroughNextChange_ShortensEveryBarAndMovesTheLaterOnes()
        {
            var comp = FourBars();
            var change = comp.ChangeMeter(1, new TimeSignature(3, 4), throughNextChange: true);

            Assert.NotNull(change);
            Assert.Equal(1, change!.FirstMeasureNumber);
            Assert.Equal(4, change.LastMeasureNumber);
            Assert.All(comp.Measures, m => Assert.Equal(3 * Q, m.Duration));
            Assert.Equal(3 * Q, comp.Measures[1].StartTime);
            Assert.Equal(9 * Q, comp.Measures[3].StartTime);

            var notes = NotesOf(comp, 0, 1);
            Assert.Equal(2, notes.Length);                       // the beat-4 quarter is gone
            Assert.Equal(1, change.RemovedEvents);
            Assert.Equal(0, change.ShortenedEvents);
        }

        [Fact]
        public void ChangeMeter_ThisMeasureOnly_CutsAtTheBarLine_AndUndoRestores()
        {
            var comp = FourBars();
            var change = comp.ChangeMeter(1, new TimeSignature(5, 8), throughNextChange: false);

            Assert.NotNull(change);
            Assert.Equal(1, change!.LastMeasureNumber);
            Assert.Equal(5 * Q / 2, comp.Measures[0].Duration);
            Assert.Equal(4 * Q, comp.Measures[1].Duration);
            Assert.Equal(5 * Q / 2, comp.Measures[1].StartTime);

            var notes = NotesOf(comp, 0, 1);
            Assert.Equal(2, notes.Length);                       // beat 4 gone; the beat-3 quarter cut to an eighth
            Assert.Equal(Q / 2, notes[1].MetricChronons);
            Assert.Equal(1, change.ShortenedEvents);

            comp.UndoMeterChange(change);
            Assert.Equal(4 * Q, comp.Measures[0].Duration);
            Assert.Equal(4 * Q, comp.Measures[1].StartTime);
            notes = NotesOf(comp, 0, 1);
            Assert.Equal(3, notes.Length);
            Assert.Equal(Q, notes[1].MetricChronons);
            Assert.Equal(3 * Q, notes[2].StartTime);

            comp.RedoMeterChange(change);
            Assert.Equal(5 * Q / 2, comp.Measures[0].Duration);
            Assert.Equal(2, NotesOf(comp, 0, 1).Length);
        }

        [Fact]
        public void ChangeMeter_Lengthening_WritesARestOnEveryVoiceChannel()
        {
            var comp = FourBars();
            var change = comp.ChangeMeter(2, new TimeSignature(5, 4), throughNextChange: false);

            Assert.NotNull(change);
            Assert.Equal(5 * Q, comp.Measures[1].Duration);
            Assert.Equal(9 * Q, comp.Measures[2].StartTime);
            Assert.Equal(2, change!.RestsAdded);
            foreach (int channel in new[] { 1, 2 })
            {
                var rest = comp.Measures[1].GetChannelBar(channel)!.Events.OfType<ZyRest>()
                    .Single(r => r.StartTime == 4 * Q);
                Assert.Equal(Q, rest.MetricChronons);
            }
            Assert.Equal(4 * Q, comp.Measures[0].Duration);     // measure 1 untouched
        }

        [Fact]
        public void ChangeMeter_SameSignature_DoesNothing()
        {
            var comp = FourBars();
            Assert.Null(comp.ChangeMeter(1, new TimeSignature(4, 4), throughNextChange: true));
            Assert.Null(comp.ChangeMeter(9, new TimeSignature(3, 4), throughNextChange: true));
        }

        [Fact]
        public void Apply_WritesKeyAndClefOnTheChannel_EditingInPlaceTheSecondTime()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 3);
            var edit = new BarSignatureEdit(null, true, new KeySignature(7, "Major"), ClefType.BassF);

            var result = BarSignatureEditor.Apply(comp, 1, 2, edit);
            Assert.True(result.KeyChanged);
            Assert.True(result.ClefChanged);
            Assert.False(result.MeterChanged);

            var bar = comp.Measures[1].GetChannelBar(1)!;
            var key = Assert.Single(bar.Events.OfType<ZyKeySignature>());
            Assert.Equal(new KeySignature(7, "Major"), key.Key);
            Assert.Equal(0UL, key.StartTime);
            Assert.Single(bar.Events.OfType<ZyClef>());
            Assert.Empty(comp.Measures[1].GetChannelBar(2)!.Events.OfType<ZyKeySignature>());

            var lanes = BarSignatures.Build(comp, comp.Measures[1]);
            Assert.Equal(1, lanes[0].KeyFifths);
            Assert.True(lanes[0].KeyIsNew);
            Assert.Equal(ClefType.BassF, lanes[0].Clef);
            Assert.Equal(0, lanes[1].KeyFifths);

            // The second write changes the markers that stand there; it does not add more.
            BarSignatureEditor.Apply(comp, 1, 2, new BarSignatureEdit(null, true, new KeySignature(2, "Dorian"), ClefType.AltoC));
            key = Assert.Single(bar.Events.OfType<ZyKeySignature>());
            Assert.Equal("Dorian", key.Key!.Value.Mode);
            Assert.Equal(ClefType.AltoC, Assert.Single(bar.Events.OfType<ZyClef>()).Clef);
        }

        // D399 second amendment: the meter drop list, the change by a library meter, the key spelling.

        [Fact]
        public void MeterDisplay_NamesTheSignatureAndAnyGrouping()
        {
            Assert.Equal("4/4", BarSignatureEditor.MeterDisplay(new ZyMeter(new TimeSignature(4, 4), label: "4-4_Standard")));
            Assert.Equal("6/8", BarSignatureEditor.MeterDisplay(new ZyMeter(new TimeSignature(6, 8), label: "6-8_Compound")));
            Assert.Equal("5/4 (2+3)", BarSignatureEditor.MeterDisplay(new ZyMeter(new TimeSignature(5, 4), label: "5-4_2plus3")));
            Assert.Equal("7/4 (3+4)", BarSignatureEditor.MeterDisplay(new ZyMeter(new TimeSignature(7, 4), label: "7-4_3plus4")));
            Assert.Equal("3/4", BarSignatureEditor.MeterDisplay(new ZyMeter(new TimeSignature(3, 4))));
        }

        [Fact]
        public void MeterChoices_OneEntryPerName_TheMeasuresOwnPicked()
        {
            var comp = FourBars();
            var library = new[]
            {
                new ZyMeter(new TimeSignature(4, 4), label: "4-4_Standard"),
                new ZyMeter(new TimeSignature(6, 8), label: "6-8_Compound"),
                new ZyMeter(new TimeSignature(3, 4), label: "3-4_Standard"),
            };
            var choices = BarSignatureEditor.MeterChoices(comp, comp.Measures[0], library, out int selected);
            Assert.Equal(new[] { "3/4", "4/4", "6/8" }, choices.Select(c => c.Display).ToArray());
            Assert.Equal("4/4", choices[selected].Display);
        }

        [Fact]
        public void ChangeMeter_ByALibraryMeter_RegistersIt_AndRunsToTheNextChange()
        {
            var comp = FourBars();
            comp.ChangeMeter(4, new TimeSignature(2, 4), throughNextChange: false);   // measure 4 differs
            var waltz = new ZyMeter(new TimeSignature(3, 4), label: "3-4_Standard");

            var change = comp.ChangeMeter(1, waltz, throughNextChange: true);
            Assert.NotNull(change);
            Assert.Equal(3, change!.LastMeasureNumber);                 // stops where the meter already differs
            Assert.True(comp.Meters.ContainsKey(waltz.Id));
            Assert.Equal(waltz.Id, comp.Measures[0].MeterId);
            Assert.Equal(new TimeSignature(3, 4), comp.Measures[2].Meter!.Signature);
            Assert.Equal(new TimeSignature(2, 4), comp.Measures[3].Meter!.Signature);
            Assert.Null(comp.ChangeMeter(1, waltz, throughNextChange: true));   // already there

            var result = BarSignatureEditor.Apply(comp, 1, 1,
                new BarSignatureEdit(null, false, null, null, Meter: new ZyMeter(new TimeSignature(6, 8), label: "6-8_Compound")));
            Assert.True(result.MeterChanged);
            Assert.Equal(new TimeSignature(6, 8), comp.Measures[0].Meter!.Signature);
            Assert.Equal(new TimeSignature(3, 4), comp.Measures[1].Meter!.Signature);
        }

        [Theory]
        [InlineData(0, 0, 9)]    // A
        [InlineData(2, 0, 0)]    // C
        [InlineData(5, 1, 6)]    // F sharp
        [InlineData(1, -1, 10)]  // B flat
        [InlineData(2, -1, 11)]  // C flat
        [InlineData(4, 1, 5)]    // E sharp
        public void TonicPitchClass_FromLetterAndAccidental(int letter, int alteration, int expected)
            => Assert.Equal(expected, KeySignatureSpelling.TonicPitchClass(letter, alteration));

        [Fact]
        public void SpellTonic_WhiteKeysPlain_BlackKeysFlat_AndModesReadAsMajorOrMinor()
        {
            Assert.Equal((2, 0), KeySignatureSpelling.SpellTonic(0));    // C
            Assert.Equal((3, -1), KeySignatureSpelling.SpellTonic(1));   // D flat
            Assert.Equal((1, -1), KeySignatureSpelling.SpellTonic(10));  // B flat
            Assert.Equal((0, 0), KeySignatureSpelling.SpellTonic(9));    // A
            Assert.Equal(false, KeySignatureSpelling.IsMinorMode("Major"));
            Assert.Equal(true, KeySignatureSpelling.IsMinorMode("HarmonicMinor"));
            Assert.Null(KeySignatureSpelling.IsMinorMode("Dorian"));
        }

        // D399 first amendment: the key on all staves, and before a clicked note.

        private static Composition ThreeVoices()
        {
            var comp = new Composition(surfaceChannelCount: 3, initialMeasureCount: 2);
            foreach (int ch in new[] { 1, 2, 3 })
            {
                var bar = comp.Measures[0].GetChannelBar(ch)!;
                bar.AddEvent(new ZyNote(0UL, 2 * Q, 60 + ch, channel: ch), comp);
                bar.AddEvent(new ZyNote(2 * Q, 2 * Q, 64 + ch, channel: ch), comp);
            }
            return comp;
        }

        [Fact]
        public void Apply_KeyOnAllStaves_WritesAMarkerOnEveryPitchedChannel()
        {
            var comp = ThreeVoices();
            var result = BarSignatureEditor.Apply(comp, 2, 1,
                new BarSignatureEdit(null, true, new KeySignature(2, "Major"), null, KeyAllStaves: true));

            Assert.True(result.KeyChanged);
            foreach (int ch in new[] { 1, 2, 3 })
            {
                var key = Assert.Single(comp.Measures[0].GetChannelBar(ch)!.Events.OfType<ZyKeySignature>());
                Assert.Equal(new KeySignature(2, "Major"), key.Key);
                Assert.Equal(0UL, key.StartTime);
            }
        }

        [Fact]
        public void Apply_KeyBeforeTheClickedNote_StandsAtThatPoint_OnThisStaffOnly()
        {
            var comp = ThreeVoices();
            var result = BarSignatureEditor.Apply(comp, 2, 1,
                new BarSignatureEdit(null, true, new KeySignature(9, "Minor"), null, KeyAllStaves: false, KeyOffset: 2 * Q));

            Assert.True(result.KeyChanged);
            var key = Assert.Single(comp.Measures[0].GetChannelBar(2)!.Events.OfType<ZyKeySignature>());
            Assert.Equal(2 * Q, key.StartTime);
            Assert.Equal(2 * Q, key.AbsoluteStartTime);
            Assert.Empty(comp.Measures[0].GetChannelBar(1)!.Events.OfType<ZyKeySignature>());
            Assert.Empty(comp.Measures[0].GetChannelBar(3)!.Events.OfType<ZyKeySignature>());

            // In force from that note on: the measure's lane reads the new key as new here.
            var lane = BarSignatures.Build(comp, comp.Measures[0]).Single(l => l.ChannelIndex == 2);
            Assert.True(lane.KeyIsNew);
        }

        private static ulong?[] PointsOf(Composition comp, ulong at)
            => KeyChangePoints.Of(comp, at, BarSignatureEditor.PitchedStaves(comp)).Select(p => p.TakesAt).ToArray();

        /// <summary>
        /// D399 eighth amendment (his ruling 2026-12-13, "yes, at its next note or rest, but only
        /// after a message box has popped up"): a staff in the middle of a note or a rest takes the
        /// key at its next one; without the user's agreement nothing is written on any staff.
        /// </summary>
        [Fact]
        public void AKeyBeforeANoteOnAllStaves_IsTakenByAStaffHoldingANoteAtItsNextOne_OnlyWhenAgreed()
        {
            var comp = ThreeVoices();
            var m = comp.Measures[0];
            ulong bar2 = comp.Measures[1].StartTime;
            UndoRedoManager.Instance.Clear();
            Assert.Equal(new ulong?[] { 2 * Q, 2 * Q, 2 * Q }, PointsOf(comp, 2 * Q));   // every staff attacks on beat 3
            Assert.Equal(new ulong?[] { 2 * Q, 2 * Q, 2 * Q }, PointsOf(comp, Q));       // nothing starts on beat 2
            Assert.Equal(new ulong?[] { 0, 0, 0 }, PointsOf(comp, 0));                   // a measure's start is always free

            // Channel 3's beat-3 event continues a tie: it takes a key written there at bar 2.
            var bar3 = m.GetChannelBar(3)!;
            foreach (var n in bar3.Events.OfType<ZyNote>().Where(n => n.StartTime == 2 * Q).ToList()) bar3.RemoveEvent(n);
            bar3.AddEventDirect(new ZyChord { StartTime = 2 * Q, MetricChronons = 2 * Q, Channel = 3, Tie = TieFlags.Left });
            Assert.Equal(new ulong?[] { 2 * Q, 2 * Q, bar2 }, PointsOf(comp, 2 * Q));

            // Not agreed to: nothing is written, on any staff.
            var dorian = new BarSignatureEdit(null, true, new KeySignature(2, "Dorian"), null, KeyOffset: 2 * Q);
            Assert.False(BarSignatureEditor.Apply(comp, 1, 1, dorian).KeyChanged);
            Assert.All(new[] { 1, 2, 3 }, ch => Assert.Empty(m.GetChannelBar(ch)!.Events.OfType<ZyKeySignature>()));

            // Agreed to: two staves at beat 3, the third at bar 2; one undo step for the three.
            Assert.True(BarSignatureEditor.Apply(comp, 1, 1, dorian with { KeyLaterOnHeldStaves = true }).KeyChanged);
            Assert.All(new[] { 1, 2 }, ch => Assert.Equal(2 * Q, Assert.Single(m.GetChannelBar(ch)!.Events.OfType<ZyKeySignature>()).StartTime));
            Assert.Empty(bar3.Events.OfType<ZyKeySignature>());
            var later = Assert.Single(comp.Measures[1].GetChannelBar(3)!.Events.OfType<ZyKeySignature>());
            Assert.Equal((0UL, bar2), (later.StartTime, later.AbsoluteStartTime));
            UndoRedoManager.Instance.Undo();
            Assert.All(new[] { 1, 2, 3 }, ch => Assert.Null(comp.ChannelKeySignatureAt(ch, bar2)));
            UndoRedoManager.Instance.Redo();
            Assert.All(new[] { 1, 2, 3 }, ch => Assert.IsType<ChantModeSignature>(comp.ChannelKeySignatureAt(ch, bar2)!.Signature));

            // Another mode put at the same note changes the later staff's marker too, not a fourth.
            Assert.True(BarSignatureEditor.Apply(comp, 2, 1,
                new BarSignatureEdit(null, true, new KeySignature(4, "Phrygian"), null, KeyOffset: 2 * Q, KeyLaterOnHeldStaves: true)).KeyChanged);
            Assert.All(new[] { 1, 2, 3 }, ch => Assert.Equal(ChantMode.Phrygian,
                Assert.IsType<ChantModeSignature>(comp.ChannelKeySignatureAt(ch, bar2)!.Signature).Mode));
            Assert.Single(comp.Measures[1].GetChannelBar(3)!.Events.OfType<ZyKeySignature>());
        }

        /// <summary>A key change of the staff's own standing before its next note is left as it is,
        /// and a note tied to the end of the piece keeps the key it has.</summary>
        [Fact]
        public void AStaffHoldingANote_KeepsItsKey_WhereAnotherChangeComesFirst_OrThePieceEnds()
        {
            var comp = ThreeVoices();
            ulong bar2 = comp.Measures[1].StartTime;
            var bar3 = comp.Measures[0].GetChannelBar(3)!;
            foreach (var n in bar3.Events.OfType<ZyNote>().Where(n => n.StartTime == 2 * Q).ToList()) bar3.RemoveEvent(n);
            bar3.AddEventDirect(new ZyChord { StartTime = 2 * Q, MetricChronons = 2 * Q, Channel = 3, Tie = TieFlags.Both });

            MarkerPlacement.PlaceMarker(comp.Measures, bar2, new ZyKeySignature(new KeySignature(7, "Major"), 0, 3), 3);
            Assert.Equal(new ulong?[] { 2 * Q, 2 * Q, null }, PointsOf(comp, 2 * Q));
            comp.Measures[1].GetChannelBar(3)!.RemoveEvent(comp.ChannelKeySignatureAt(3, bar2)!);

            comp.Measures[1].GetChannelBar(3)!.AddEventDirect(new ZyChord { StartTime = 0, MetricChronons = 4 * Q, Channel = 3, Tie = TieFlags.Left });
            Assert.Equal(new ulong?[] { 2 * Q, 2 * Q, null }, PointsOf(comp, 2 * Q));

            var dorian = IdiomSignature.FromKey(new KeySignature(2, "Dorian"));
            var held = KeyChangePoints.Held(comp, 2 * Q, BarSignatureEditor.PitchedStaves(comp), dorian);
            string question = KeyChangePoints.Question(comp, 2 * Q, held, dorian, "At the note you clicked");
            Assert.StartsWith("At the note you clicked, ", question);
            Assert.Contains("is in the middle of a note or a rest", question);
            Assert.Contains("would keep its mode", question);
        }

        [Fact]
        public void Apply_OneUndoStepTakesBackKeyClefAndTime()
        {
            var comp = FourBars();
            UndoRedoManager.Instance.Clear();
            var edit = new BarSignatureEdit(new TimeSignature(3, 4), true, new KeySignature(5, "Major"), ClefType.TenorC);

            var result = BarSignatureEditor.Apply(comp, 1, 1, edit);
            Assert.True(result.MeterChanged && result.KeyChanged && result.ClefChanged);
            Assert.True(UndoRedoManager.Instance.CanUndo);
            Assert.Equal(3 * Q, comp.Measures[0].Duration);

            UndoRedoManager.Instance.Undo();
            Assert.Equal(4 * Q, comp.Measures[0].Duration);
            Assert.Equal(3, NotesOf(comp, 0, 1).Length);
            var bar = comp.Measures[0].GetChannelBar(1)!;
            Assert.Empty(bar.Events.OfType<ZyKeySignature>());
            Assert.Empty(bar.Events.OfType<ZyClef>());

            UndoRedoManager.Instance.Redo();
            Assert.Equal(3 * Q, comp.Measures[0].Duration);
            Assert.Single(bar.Events.OfType<ZyKeySignature>());
            Assert.Single(bar.Events.OfType<ZyClef>());
        }

        /// <summary>
        /// Found 2026-12-12: modes he had set in the signatures editor were lost when his copy
        /// was closed, because the Save button was not lit and closing gave no warning. A key
        /// or a clef written by the editor, its undo and its redo, each leave the composition
        /// holding unsaved changes; an edit that writes nothing leaves a saved composition saved.
        /// </summary>
        [Fact]
        public void AKeyOrClefWritten_ItsUndoAndItsRedo_AreUnsavedChanges()
        {
            var comp = FourBars();
            UndoRedoManager.Instance.Clear();

            comp.MarkSaved();
            Assert.False(comp.HasUnsavedChanges);
            Assert.True(BarSignatureEditor.Apply(comp, 1, 2,
                new BarSignatureEdit(null, true, new KeySignature(7, "Major"), null)).KeyChanged);
            Assert.True(comp.HasUnsavedChanges);

            comp.MarkSaved();
            UndoRedoManager.Instance.Undo();
            Assert.True(comp.HasUnsavedChanges);
            comp.MarkSaved();
            UndoRedoManager.Instance.Redo();
            Assert.True(comp.HasUnsavedChanges);

            // The same key asked for again writes nothing: the saved piece stays saved.
            comp.MarkSaved();
            Assert.False(BarSignatureEditor.Apply(comp, 1, 2,
                new BarSignatureEdit(null, true, new KeySignature(7, "Major"), null)).KeyChanged);
            Assert.False(comp.HasUnsavedChanges);

            Assert.True(BarSignatureEditor.Apply(comp, 1, 2,
                new BarSignatureEdit(null, true, null, ClefType.TenorC)).ClefChanged);
            Assert.True(comp.HasUnsavedChanges);

            // A mode goes on every staff: unsaved as well.
            comp.MarkSaved();
            Assert.True(BarSignatureEditor.Apply(comp, 1, 3,
                new BarSignatureEdit(null, true, new KeySignature(2, "Dorian"), null)).KeyChanged);
            Assert.True(comp.HasUnsavedChanges);
        }
    }
}
