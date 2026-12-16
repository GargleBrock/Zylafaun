using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;
using AtAccidentalMode = AlphaTab.Model.NoteAccidentalMode;
using AtNote = AlphaTab.Model.Note;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The Notation tab's pitch edit (D397): the model operation over a tied chain, its
    /// refusal of a chord's tone, the drag's step arithmetic, and the engraving spelled by
    /// the staff letters.
    /// </summary>
    public class NotationPitchEditTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        /// <summary>Every note of the first track, bar by bar, in order.</summary>
        private static List<AtNote> NotesOf(AlphaTab.Model.Score score)
            => ((IEnumerable<AlphaTab.Model.Bar>)score.Tracks[0].Staves[0].Bars)
                .SelectMany(bar => (IEnumerable<AlphaTab.Model.Beat>)bar.Voices[0].Beats)
                .SelectMany(b => (IEnumerable<AtNote>)b.Notes).ToList();

        // Bar 1: a quarter on D4, then a dotted half on G4 tied over the bar line into bar 2's
        // quarter on G4. One channel.
        private static List<Measure> TwoBars(out ZyNote first, out ZyNote tiedHead, out ZyNote tiedTail)
        {
            var measures = new List<Measure>();
            var m1 = new Measure(1, 1);
            var b1 = new ChannelBar_Voice(0, 1);
            first = new ZyNote(0, Q, 62, 80, 0, EventSourceKind.Generated);
            tiedHead = new ZyNote(Q, 3 * Q, 67, 80, 0, EventSourceKind.Generated);
            tiedHead.Tie = TieFlags.Right;
            b1.AddEventDirect(first);
            b1.AddEventDirect(tiedHead);
            m1.SetChannelBar(0, b1);
            measures.Add(m1);

            var m2 = new Measure(2, 1) { StartTime = 4 * Q };
            var b2 = new ChannelBar_Voice(0, 2);
            tiedTail = new ZyNote(0, Q, 67, 80, 0, EventSourceKind.Generated);
            tiedTail.Tie = TieFlags.Left;
            b2.AddEventDirect(tiedTail);
            m2.SetChannelBar(0, b2);
            measures.Add(m2);
            return measures;
        }

        [Fact]
        public void SetSteps_MovesTheWholeTiedChain_AndZeroRestoresIt()
        {
            var measures = TwoBars(out _, out var head, out var tail);
            var letters = StaffLetterMap.CMajor;

            Assert.Equal(2, NotationPitchEdit.Chain(measures, tail).Count);

            Assert.Equal(69, NotationPitchEdit.SetSteps(measures, tail, 67, Accidental.Natural, 1, letters));   // from the tail: G4 → A4
            Assert.Equal(69, head.MidiNoteNum);
            Assert.Equal(69, tail.MidiNoteNum);

            Assert.Equal(65, NotationPitchEdit.SetSteps(measures, tail, 67, Accidental.Natural, -1, letters));  // G4 → F4
            Assert.Equal(65, head.MidiNoteNum);
            Assert.Equal(65, tail.MidiNoteNum);

            Assert.Equal(67, NotationPitchEdit.SetSteps(measures, tail, 67, Accidental.Natural, 0, letters));
            Assert.Equal(67, head.MidiNoteNum);
            Assert.Equal(67, tail.MidiNoteNum);
            Assert.False(head.AlteredByUser);

            NotationPitchEdit.MarkUserSet(measures, tail);
            Assert.True(head.AlteredByUser);
            Assert.True(tail.AlteredByUser);
        }

        [Fact]
        public void SetSteps_WritesTheSpellingTheLetterNeeds()
        {
            var measures = TwoBars(out var first, out _, out _);
            var dMajor = StaffLetterMap.FromSignature(2);

            Assert.Equal(61, NotationPitchEdit.SetSteps(measures, first, 62, Accidental.Natural, -1, dMajor));  // D4 → C♯4
            Assert.Equal(Accidental.Sharp, first.Accidental);
            Assert.False(first.IsSpellingManual);

            Assert.Equal(64, NotationPitchEdit.SetSteps(measures, first, 62, Accidental.Natural, 1, dMajor));   // D4 → E4
            Assert.Equal(Accidental.Natural, first.Accidental);

            Assert.Equal(62, NotationPitchEdit.SetSteps(measures, first, 62, Accidental.Natural, 0, dMajor));
            Assert.Equal(Accidental.Natural, first.Accidental);
        }

        [Fact]
        public void CanEdit_RefusesANoteThatStandsInNoBar()
        {
            var measures = TwoBars(out var first, out _, out _);
            Assert.True(NotationPitchEdit.CanEdit(first));
            var clone = (ZyNote)first.Clone();   // a chord's tone as the engraving shows it
            Assert.False(NotationPitchEdit.CanEdit(clone));
            Assert.Null(NotationPitchEdit.SetSteps(measures, clone, 62, Accidental.Natural, 1, StaffLetterMap.CMajor));
            Assert.Equal(62, clone.MidiNoteNum);
        }

        [Fact]
        public void Drag_CountsStaffPositionsFromThePress()
        {
            TwoBars(out var first, out _, out _);
            var drag = new NotationPitchDrag(first, 100, 4);
            Assert.Equal(62, drag.OriginalMidi);
            Assert.False(drag.Update(100));
            Assert.False(drag.Update(98.5));      // 0.375 of a position: no step
            Assert.False(drag.Moved);
            Assert.True(drag.Update(97));         // 0.75: one step up
            Assert.Equal(1, drag.Steps);
            Assert.True(drag.Moved);
            Assert.True(drag.Update(110));        // 2.5 down rounds away from zero: three
            Assert.Equal(-3, drag.Steps);
            Assert.True(drag.Update(100));        // back to the press
            Assert.Equal(0, drag.Steps);
            Assert.True(drag.Moved);
            Assert.False(drag.Update(101));

            Assert.Equal(4.5, NotationPitchDrag.StepPixelsFrom(36, 9));   // a staff 36 px tall: eight positions
            Assert.Equal(4.5, NotationPitchDrag.StepPixelsFrom(0, 9));    // no staff height: half a head
            Assert.Equal(1.0, new NotationPitchDrag(first, 0, 0).StepPixels);
        }

        [Fact]
        public void Builder_SpellsByTheLetters_OnlyWhenGiven()
        {
            var measures = new List<Measure>();
            var m = new Measure(1, 1);
            var bar = new ChannelBar_Voice(0, 1);
            var bFlat = new ZyNote(0, Q, 70, 80, 0, EventSourceKind.Generated);           // B♭4, the flat default
            var cSharp = new ZyNote(Q, Q, 61, 80, 0, EventSourceKind.Generated) { Accidental = Accidental.Sharp };
            var fNatural = new ZyNote(2 * Q, Q, 65, 80, 0, EventSourceKind.Generated);    // F♮4
            var e = new ZyNote(3 * Q, Q, 64, 80, 0, EventSourceKind.Generated);
            foreach (var n in new[] { bFlat, cSharp, fNatural, e }) bar.AddEventDirect(n);
            m.SetChannelBar(0, bar);
            measures.Add(m);

            // D major letters: B♭ is a lowered B, C♯ the key's own C, F♮ the natural of the key's F;
            // and the bar carries the key signature (D397 first amendment).
            var dMajor = CompositionToAlphaTab.Build(measures, new[] { 0 }, "", null, null, (_, _) => StaffLetterMap.FromSignature(2));
            var spelled = NotesOf(dMajor);
            Assert.Equal(AtAccidentalMode.ForceFlat, spelled[0].AccidentalMode);
            Assert.Equal(AtAccidentalMode.ForceSharp, spelled[1].AccidentalMode);
            Assert.Equal(AtAccidentalMode.ForceNatural, spelled[2].AccidentalMode);
            Assert.Equal(AtAccidentalMode.Default, spelled[3].AccidentalMode);
            Assert.Equal(AlphaTab.Model.KeySignature.D, dMajor.Tracks[0].Staves[0].Bars[0].KeySignature);
            Assert.Equal(AlphaTab.Model.KeySignatureType.Major, dMajor.Tracks[0].Staves[0].Bars[0].KeySignatureType);

            // No letters: the engine's own spelling and C, as before.
            var plain = CompositionToAlphaTab.Build(measures, new[] { 0 });
            Assert.All(NotesOf(plain), n => Assert.Equal(AtAccidentalMode.Default, n.AccidentalMode));
            Assert.Equal(AlphaTab.Model.KeySignature.C, plain.Tracks[0].Staves[0].Bars[0].KeySignature);
        }

        [Fact]
        public void Builder_SetsEachBarsKeyFromItsOwnLetters_PerChannel()
        {
            var measures = TwoBars(out _, out _, out _);
            // Bar 1 in C minor (three flats, named minor), bar 2 back in C major: the change is
            // drawn at bar 2. The letters are asked per channel and per bar.
            var asked = new List<(int Channel, int Measure)>();
            var score = CompositionToAlphaTab.Build(measures, new[] { 0 }, "", null, null, (ch, m) =>
            {
                asked.Add((ch, m.MeasureNumber));
                return m.MeasureNumber == 1 ? StaffLetterMap.FromSignature(-3, isMinor: true) : StaffLetterMap.CMajor;
            });
            var bars = score.Tracks[0].Staves[0].Bars;
            Assert.Equal(AlphaTab.Model.KeySignature.Eb, bars[0].KeySignature);
            Assert.Equal(AlphaTab.Model.KeySignatureType.Minor, bars[0].KeySignatureType);
            Assert.Equal(AlphaTab.Model.KeySignature.C, bars[1].KeySignature);
            Assert.Equal(AlphaTab.Model.KeySignatureType.Major, bars[1].KeySignatureType);
            Assert.Equal(new[] { (0, 1), (0, 2) }, asked);
            // The G4 of bar 1 is the key's own G under three flats: no forcing; in bar 2 likewise.
            Assert.All(NotesOf(score), n => Assert.Equal(AtAccidentalMode.Default, n.AccidentalMode));
        }
    }
}
