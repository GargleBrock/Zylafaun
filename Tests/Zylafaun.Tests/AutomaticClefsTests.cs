using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Midi;
using Zylafaun.Services.Notation;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D552 (2026-11-27): where nothing names a part's clef, the program chooses it bar by
    /// bar from the clefs the part's instrument is written in by common practice.
    /// </summary>
    public class AutomaticClefsTests
    {
        private readonly ITestOutputHelper _out;
        public AutomaticClefsTests(ITestOutputHelper output) { _out = output; }

        [Theory]
        [InlineData("Flauto", "Flute")]
        [InlineData("Oboe 1", "Oboe")]
        [InlineData("Clarinetto 1 in Bb", "Clarinet")]
        [InlineData("Fagotto 1", "Bassoon")]
        [InlineData("Corno 1 in Bb (basso)", "Horn")]
        [InlineData("Tromba 1 in Bb", "Trumpet")]
        [InlineData("Timpani in Bb, F", "Timpani")]
        [InlineData("Violino 1", "Violin")]
        [InlineData("Viola", "Viola")]
        [InlineData("Violoncello", "Cello")]
        [InlineData("Basso", "Double bass")]
        [InlineData("Oboi", "Oboe")]
        [InlineData("Corni in F", "Horn")]
        [InlineData("Violas 1", "Viola")]
        [InlineData("Celli", "Cello")]
        [InlineData("Vln. 1", "Violin")]
        [InlineData("Contrafagotto", "Contrabassoon")]
        [InlineData("Corno inglese", "English horn")]
        [InlineData("Corno di bassetto", "Basset horn")]
        [InlineData("Flûte", "Flute")]
        [InlineData("Hörner in F", "Horn")]
        [InlineData("Violoncelle", "Cello")]
        [InlineData("Contrebasse", "Double bass")]
        [InlineData("Bratsche", "Viola")]
        [InlineData("Tenor Trombone", "Trombone")]
        [InlineData("Trombone alto", "Alto trombone")]
        [InlineData("Bass Clarinet", "Bass clarinet")]
        [InlineData("Piccolo", "Piccolo")]
        [InlineData("Tenor", "Tenor voice")]
        [InlineData("Altus", "Alto voice")]
        [InlineData("Alto", "Alto voice")]
        [InlineData("Contralto", "Alto voice")]
        [InlineData("Soprano", "Soprano voice")]
        [InlineData("Mezzo-soprano", "Soprano voice")]
        [InlineData("Bassus", "Bass voice")]
        [InlineData("Cantus", "Voice")]
        [InlineData("Pianoforte", "Keyboard or harp")]
        [InlineData("Voice 1", "Unknown")]
        [InlineData("MIDI channel 3", "Unknown")]
        public void Names_AreRecognised(string name, string family)
            => Assert.Equal(family, ClefPractice.For(null, name).Family);

        // D411 fourth amendment: a voice the file leaves unnamed is named for its General
        // MIDI sound, numbered where several share one; the names are read as instruments.
        [Theory]
        [InlineData("Bassoon", "Bassoon")]
        [InlineData("French Horn 2", "Horn")]
        [InlineData("Oboe", "Oboe")]
        [InlineData("Contrabass", "Double bass")]
        [InlineData("Acoustic Bass", "Double bass")]
        [InlineData("Slap Bass 1", "Bass guitar")]
        [InlineData("Synth Bass 2", "Bass guitar")]
        [InlineData("Electric Bass (finger)", "Bass guitar")]
        [InlineData("Orchestral Harp", "Keyboard or harp")]
        [InlineData("Clavi", "Keyboard or harp")]
        [InlineData("Honky-tonk Piano", "Keyboard or harp")]
        [InlineData("Tango Accordion", "Keyboard or harp")]
        [InlineData("Fiddle", "Violin")]
        [InlineData("Choir Aahs", "Voice")]
        [InlineData("Voice Oohs", "Voice")]
        [InlineData("Trombone", "Trombone")]
        [InlineData("Acoustic Guitar (nylon)", "Guitar or lute")]
        [InlineData("Lead 8 (bass + lead)", "Unknown")]
        [InlineData("Pad 4 (choir)", "Unknown")]
        [InlineData("String Ensemble 1 (2)", "Unknown")]
        [InlineData("Pizzicato Strings", "Unknown")]
        public void GeneralMidiSoundNames_AreRecognised(string name, string family)
            => Assert.Equal(family, ClefPractice.For(null, name).Family);

        [Fact]
        public void TheInstrumentNameComesBeforeThePartName()
            => Assert.Equal("Cello", ClefPractice.For("Violoncello", "Voice 3").Family);

        [Theory]
        [InlineData(60, ClefType.TrebleG, 1)]     // middle C below the treble staff
        [InlineData(60, ClefType.BassF, 1)]       // and above the bass staff
        [InlineData(60, ClefType.AltoC, 0)]
        [InlineData(88, ClefType.TrebleG, 3)]     // E6: A5, C6, E6
        [InlineData(40, ClefType.BassF, 1)]       // E2: the first ledger line under the bass staff
        [InlineData(69, ClefType.BassF, 3)]       // A4 above the bass staff: C4, E4, G4 under it
        [InlineData(69, ClefType.TenorC, 1)]      // A4 in the tenor clef: one line above
        [InlineData(36, ClefType.BassF_OctaveDown, 0)]   // C2 sounding: the double bass's written C3
        public void LedgerLines_AreCounted(int midi, ClefType clef, int lines)
            => Assert.Equal(lines, AutomaticClefs.LedgerLines(midi, clef));

        private static ClefBar Bar(params int[] pitches) => new(pitches, false, false, false);
        private static ClefBar RestBar() => new(Array.Empty<int>(), true, true, false);

        [Fact]
        public void Cello_StaysInBass_ForAFewHighNotes()
        {
            var bars = new List<ClefBar>
            {
                Bar(48, 50, 52, 53), Bar(55, 69, 55, 53),   // one A4 among bass notes
                Bar(50, 48, 47, 45),
            };
            var clefs = AutomaticClefs.Choose(bars, ClefPractice.For(null, "Violoncello"));
            Assert.All(clefs, c => Assert.Equal(ClefType.BassF, c));
        }

        [Fact]
        public void Cello_GoesToTenor_ForAPassageAndBack()
        {
            var high = new[] { 67, 69, 71, 72, 71, 69, 67, 69 };   // G4 to C5, on three or four lines in bass
            var bars = new List<ClefBar> { Bar(48, 50, 52, 53), Bar(55, 53, 52, 50) };
            for (int i = 0; i < 4; i++) bars.Add(Bar(high));
            for (int i = 0; i < 3; i++) bars.Add(Bar(50, 48, 45, 43));   // back down to G2
            var clefs = AutomaticClefs.Choose(bars, ClefPractice.For(null, "Violoncello"));
            _out.WriteLine(string.Join(", ", clefs));
            Assert.Equal(ClefType.BassF, clefs[0]);
            Assert.Equal(ClefType.BassF, clefs[1]);
            Assert.All(clefs.Skip(2).Take(4), c => Assert.Equal(ClefType.TenorC, c));
            Assert.All(clefs.Skip(6), c => Assert.Equal(ClefType.BassF, c));
        }

        [Fact]
        public void Viola_GoesToTreble_HighUp_AndPrefersAlto()
        {
            var bars = new List<ClefBar> { Bar(60, 62, 64, 65), Bar(65, 64, 62, 60) };
            for (int i = 0; i < 4; i++) bars.Add(Bar(81, 83, 84, 83, 81, 79, 81, 83));   // A5 to C6
            var clefs = AutomaticClefs.Choose(bars, ClefPractice.For(null, "Viola"));
            Assert.All(clefs.Take(2), c => Assert.Equal(ClefType.AltoC, c));
            Assert.All(clefs.Skip(2), c => Assert.Equal(ClefType.TrebleG, c));

            // D552 third amendment: ONE alto bar before the high passage is too short a
            // stretch; the part is in the treble clef from the start.
            bars.RemoveAt(1);
            Assert.All(AutomaticClefs.Choose(bars, ClefPractice.For(null, "Viola")), c => Assert.Equal(ClefType.TrebleG, c));
        }

        [Fact]
        public void AChange_FallsAtTheRest()
        {
            // Bass notes, then a passage high up; the rest stands at the start of bar 3, one
            // bar before the passage's first high note would put the change.
            var high = new[] { 69, 71, 72, 74, 72, 71, 69, 71 };
            var bars = new List<ClefBar>
            {
                Bar(48, 50, 52, 53),
                new(new[] { 50, 52 }, false, true, false),          // ends with a rest
                new(new[] { 62, 64 }, true, false, false),          // D4, E4: one or two lines in bass, none in tenor
            };
            for (int i = 0; i < 4; i++) bars.Add(Bar(high));
            var clefs = AutomaticClefs.Choose(bars, ClefPractice.For(null, "Fagotto"));
            _out.WriteLine(string.Join(", ", clefs));
            Assert.Equal(ClefType.BassF, clefs[1]);
            Assert.Equal(ClefType.TenorC, clefs[2]);
        }

        [Fact]
        public void AChange_OverRests_FallsWhereThePartComesIn()
        {
            var high = new[] { 69, 71, 72, 74, 72, 71, 69, 71 };
            var bars = new List<ClefBar> { new(new[] { 48, 50, 52, 53 }, false, true, false) };
            for (int i = 0; i < 5; i++) bars.Add(RestBar());
            for (int i = 0; i < 4; i++) bars.Add(new ClefBar(high, i == 0, false, false));
            var clefs = AutomaticClefs.Choose(bars, ClefPractice.For(null, "Violoncello"));
            Assert.All(clefs.Take(6), c => Assert.Equal(ClefType.BassF, c));
            Assert.All(clefs.Skip(6), c => Assert.Equal(ClefType.TenorC, c));
        }

        // D552 third amendment (his words 2026-11-28): "at least two bars, that also applies
        // to low passages".

        [Fact]
        public void OneHighBar_StaysInTheOwnClef()
        {
            // Mozart's Symphony No. 25, first movement, the bassoon's bars 1 to 6: a rest, four
            // G4s (three ledger lines in the bass clef), then D4, E-flat 4 and lower. Before
            // the amendment the G4 bar alone went to the tenor clef.
            var bars = new List<ClefBar>
            {
                RestBar(),
                new(new[] { 67, 67, 67, 67 }, false, true, false),
                new(new[] { 62, 62, 62, 62 }, false, true, false),
                new(new[] { 63, 63, 63, 63 }, false, true, false),
                new(new[] { 54, 54, 54, 54 }, false, true, false),
                new(new[] { 55, 58, 57, 55, 54, 55 }, false, true, false),
            };
            var clefs = AutomaticClefs.Choose(bars, ClefPractice.For(null, "Bassoon"));
            Assert.All(clefs, c => Assert.Equal(ClefType.BassF, c));
        }

        [Fact]
        public void OneLowBar_InsideAHighPassage_StaysInTheOtherClef()
        {
            var high = new[] { 67, 69, 71, 72, 71, 69, 67, 69 };
            var bars = new List<ClefBar> { Bar(48, 50, 52, 53), Bar(55, 53, 52, 50) };
            for (int i = 0; i < 3; i++) bars.Add(Bar(high));
            bars.Add(Bar(48, 47, 45, 47));                      // one bar down to A2
            for (int i = 0; i < 3; i++) bars.Add(Bar(high));
            for (int i = 0; i < 2; i++) bars.Add(Bar(50, 48, 45, 43));
            var clefs = AutomaticClefs.Choose(bars, ClefPractice.For(null, "Violoncello"));
            _out.WriteLine(string.Join(", ", clefs));
            Assert.All(clefs.Skip(2).Take(7), c => Assert.Equal(ClefType.TenorC, c));
            Assert.All(clefs.Skip(9), c => Assert.Equal(ClefType.BassF, c));
        }

        [Fact]
        public void EveryStretchInOneClef_LastsTwoBars_OnceThePartChanges()
        {
            // Bars alternating between low and high, one bar each: no stretch of one bar.
            var rnd = new Random(7);
            for (int trial = 0; trial < 50; trial++)
            {
                var bars = new List<ClefBar>();
                int count = 4 + rnd.Next(20);
                for (int i = 0; i < count; i++)
                    bars.Add(rnd.Next(4) == 0 ? RestBar()
                        : Bar(Enumerable.Range(0, 4).Select(_ => rnd.Next(2) == 0 ? 40 + rnd.Next(14) : 64 + rnd.Next(12)).ToArray()));
                var clefs = AutomaticClefs.Choose(bars, ClefPractice.For(null, "Violoncello"));
                int firstNotes = bars.FindIndex(b => b.Pitches.Count > 0);
                var starts = Enumerable.Range(1, count - 1).Where(i => clefs[i] != clefs[i - 1]).ToList();
                if (starts.Count == 0) continue;
                // Each stretch, from its first bar with notes to its end, is two bars or more.
                var bounds = new List<int> { 0 };
                bounds.AddRange(starts);
                bounds.Add(count);
                for (int s = 0; s + 1 < bounds.Count; s++)
                {
                    int from = bounds[s], to = bounds[s + 1];
                    int first = Enumerable.Range(from, to - from).FirstOrDefault(i => bars[i].Pitches.Count > 0, -1);
                    Assert.True(first >= 0 && to - first >= AutomaticClefs.MinBarsInAClef,
                        $"trial {trial}: stretch {from}..{to - 1} in {clefs[from]}, first notes at {first}");
                }
            }
        }

        [Fact]
        public void Voices_KeepTheirOpeningClef_WhereNoPhraseGoesBeyondThreeLedgerLines()
        {
            var bars = new List<ClefBar> { Bar(48, 50, 52), Bar(64, 65, 67), Bar(55, 57, 59) };
            Assert.All(AutomaticClefs.Choose(bars, ClefPractice.For(null, "Tenor")), c => Assert.Equal(ClefType.TrebleG_OctaveDown, c));
            var low = new List<ClefBar> { Bar(41, 43, 45), Bar(48, 50, 52), Bar(43, 45, 47) };
            Assert.All(AutomaticClefs.Choose(low, ClefPractice.Unknown), c => Assert.Equal(ClefType.BassF, c));
        }

        /// <summary>
        /// D552 sixth amendment (his order 2026-12-11): the four voices of the Counterpoint
        /// agent's "ByLengthPitchTogether Ionian seed 1", each a fifth to an octave below the
        /// range its name gives, open in the clef on which their highest and lowest notes need
        /// the fewest ledger lines. His words on that piece: "given its ambitus the soprano line
        /// should be treble clef suboctave"; "For the bass voice, treble clef with a 15 below
        /// makes no sense whatsoever."
        /// </summary>
        [Fact]
        public void Voices_OpenInTheClefTheirRangeNeeds()
        {
            ClefType[] Choose(string name, params ClefBar[] bars) => AutomaticClefs.Choose(bars, ClefPractice.For(null, name));
            // Soprano E3 to F4: the treble clef would put E3 on three lines; an octave down, none.
            Assert.All(Choose("Soprano", Bar(52, 55, 57, 59), Bar(60, 62, 64, 65), Bar(60, 59, 57, 55)),
                c => Assert.Equal(ClefType.TrebleG_OctaveDown, c));
            // Alto D3 to E4: the same.
            Assert.All(Choose("Alto", Bar(50, 52, 53, 55), Bar(57, 59, 60, 62), Bar(64, 60, 57, 55)),
                c => Assert.Equal(ClefType.TrebleG_OctaveDown, c));
            // Tenor G2 to B3: the bass staff, all of it.
            Assert.All(Choose("Tenor", Bar(43, 45, 47, 48), Bar(50, 52, 53, 55), Bar(57, 59, 52, 50)),
                c => Assert.Equal(ClefType.BassF, c));
            // Bass C2 to D3: the bass clef, C2 on two ledger lines; never the treble clef two
            // octaves down, which is on no part's list.
            Assert.All(Choose("Bass", Bar(36, 38, 40, 41), Bar(40, 43, 40, 38), Bar(45, 47, 48, 50)),
                c => Assert.Equal(ClefType.BassF, c));
            foreach (var name in new[] { "Soprano", "Alto", "Tenor", "Baritone", "Bass", "Cantus", "Voice 1" })
                Assert.DoesNotContain(ClefType.TrebleG_DoubleOctaveDown, ClefPractice.For(null, name).Clefs);

            // Voices in the ranges their names give keep the clefs their names give.
            Assert.All(Choose("Soprano", Bar(60, 64, 67, 72), Bar(74, 76, 77, 79), Bar(72, 69, 67, 64)),
                c => Assert.Equal(ClefType.TrebleG, c));
            Assert.All(Choose("Altus", Bar(60, 62, 64, 65), Bar(65, 67, 69, 72), Bar(69, 67, 64, 60)),
                c => Assert.Equal(ClefType.TrebleG, c));
            Assert.All(Choose("Tenor", Bar(48, 50, 52, 55), Bar(57, 60, 62, 64), Bar(65, 62, 60, 57)),
                c => Assert.Equal(ClefType.TrebleG_OctaveDown, c));
            Assert.All(Choose("Bassus", Bar(41, 43, 45, 48), Bar(50, 52, 53, 55), Bar(57, 60, 55, 48)),
                c => Assert.Equal(ClefType.BassF, c));

            // G3 to B3 stands on the staff of the treble clef an octave down and of the bass
            // clef alike: the clef the name gives wins the tie; a part of unknown name, whose
            // own treble clef would put the notes below the staff, takes the bass clef, the
            // next in the list.
            var middle = new[] { Bar(55, 57, 59, 57), Bar(55, 59, 57, 55) };
            Assert.All(Choose("Tenor", middle), c => Assert.Equal(ClefType.TrebleG_OctaveDown, c));
            Assert.All(Choose("Bass", middle), c => Assert.Equal(ClefType.BassF, c));
            Assert.All(Choose("Voice 1", middle), c => Assert.Equal(ClefType.BassF, c));
        }

        // A tenor's piece, C3 to A5, in phrases parted by rests: bars 0-1, bar 2, then a rest
        // bar, a phrase in bars 4-5, a rest bar, and bars 7-8. The whole range needs four
        // ledger lines at its worst in the treble clef an octave down (A5) and in the treble
        // clef (C3), so the tenor opens in its name's clef, the treble clef an octave down.
        private static ClefBar EndsInRest(params int[] pitches) => new(pitches, false, true, false);
        private static ClefBar AfterARest(params int[] pitches) => new(pitches, true, false, false);

        private static ClefType[] TenorWith(ClefBar highBar4, ClefBar bar5)
            => AutomaticClefs.Choose(new[]
            {
                Bar(48, 50, 52, 53), EndsInRest(55, 57, 59), Bar(64, 65, 67, 69), RestBar(),
                highBar4, bar5, RestBar(), Bar(60, 59, 57, 55), Bar(52, 48),
            }, ClefPractice.For(null, "Tenor"));

        [Fact]
        public void APhraseBeyondThreeLedgerLines_TakesTheClefItNeeds_ForItsBars_AndTheVoiceComesBack()
        {
            // Bars 4-5, G5 A5 G5 F5 E5 D5 C5: three notes on four ledger lines in the treble
            // clef an octave down; in the treble clef none on more than one.
            var clefs = TenorWith(Bar(79, 81, 79, 77), EndsInRest(76, 74, 72));
            var T8vb = ClefType.TrebleG_OctaveDown;
            Assert.Equal(new[] { T8vb, T8vb, T8vb, T8vb, ClefType.TrebleG, ClefType.TrebleG, T8vb, T8vb, T8vb }, clefs);
        }

        [Fact]
        public void OneNoteBeyondThreeLedgerLines_IsTolerated()
        {
            // Bar 4, C5 D5 A5 E5: only A5 stands on four ledger lines.
            var clefs = TenorWith(Bar(72, 74, 81, 76), EndsInRest(74, 72));
            Assert.All(clefs, c => Assert.Equal(ClefType.TrebleG_OctaveDown, c));
        }

        [Fact]
        public void AChangeForAOneBarPhrase_HoldsTwoBars()
        {
            // The high phrase fills bar 4 alone; the change runs on into bar 5, whose notes
            // (after a rest) stand on no more than one ledger line in the treble clef either.
            var clefs = TenorWith(EndsInRest(79, 81, 79), AfterARest(60, 62));
            Assert.Equal(ClefType.TrebleG, clefs[4]);
            Assert.Equal(ClefType.TrebleG, clefs[5]);
            Assert.All(clefs.Take(4).Concat(clefs.Skip(6)), c => Assert.Equal(ClefType.TrebleG_OctaveDown, c));
        }

        [Fact]
        public void TheOpeningClef_HoldsTheFirstTwoBars_EvenForAPhraseBeyondThreeLines()
        {
            // His words: "The assigned clef is always shown at the beginning."
            var clefs = AutomaticClefs.Choose(new[]
            {
                EndsInRest(79, 81, 79, 81), Bar(48, 50, 52, 53), Bar(55, 57, 59, 60), Bar(64, 65, 67, 69),
            }, ClefPractice.For(null, "Tenor"));
            Assert.All(clefs, c => Assert.Equal(ClefType.TrebleG_OctaveDown, c));
        }

        [Fact]
        public void Phrases_EndAtRests_InsideABar_AndAtBarLines()
        {
            var bars = new[]
            {
                new ClefBar(new[] { 79, 81, 60, 62 }, false, false, false, new[] { 2 }),
                Bar(64, 65),
                EndsInRest(67),
                Bar(69, 71),
            };
            var phrases = AutomaticClefs.PhrasesOf(bars);
            Assert.Equal(3, phrases.Count);
            Assert.Equal(new[] { 79, 81 }, phrases[0].Pitches);
            Assert.Equal((0, 0), (phrases[0].FirstBar, phrases[0].LastBar));
            Assert.Equal(new[] { 60, 62, 64, 65, 67 }, phrases[1].Pitches);
            Assert.Equal((0, 2), (phrases[1].FirstBar, phrases[1].LastBar));
            Assert.Equal(new[] { 69, 71 }, phrases[2].Pitches);
        }

        [Fact]
        public void TheBarsOfAPart_SayWhichNotesComeAfterARest()
        {
            var m = new Measure(1, 4) { StartTime = 0 };
            var bar = new ChannelBar_Voice(1, 1);
            bar.AddEventDirect(new ZyNote(0, Q, 79, 80, 0, EventSourceKind.Generated));
            bar.AddEventDirect(new ZyRest(Q, Q, 1, EventSourceKind.Generated));
            bar.AddEventDirect(new ZyNote(2 * Q, Q, 60, 80, 0, EventSourceKind.Generated));
            bar.AddEventDirect(new ZyNote(3 * Q, Q, 62, 80, 0, EventSourceKind.Generated));
            m.SetChannelBar(1, bar);
            var bars = AutomaticClefs.BarsOf(new[] { m }, 1);
            Assert.Equal(new[] { 79, 60, 62 }, bars[0].Pitches);
            Assert.Equal(new[] { 1 }, bars[0].AfterRest);
        }

        /// <summary>
        /// D552 sixth amendment (his words 2026-12-11: "The alto should really have a C clef,
        /// but some people have problems with that. Can we make that an option in settings?"):
        /// with the box "Alto voices in the alto clef" ticked an alto voice opens in the alto
        /// clef whatever its range; no other voice is touched.
        /// </summary>
        [Fact]
        public void AnAltoVoice_OpensInTheAltoClef_WhenTheBoxIsTicked()
        {
            var ionianAlto = new[] { Bar(50, 52, 53, 55), Bar(57, 59, 60, 62), Bar(64, 60, 57, 55) };
            var alto = ClefPractice.For(null, "Alto");
            Assert.All(AutomaticClefs.Choose(ionianAlto, ClefPractice.WithAltoClefChoice(alto, true)), c => Assert.Equal(ClefType.AltoC, c));
            Assert.All(AutomaticClefs.Choose(ionianAlto, ClefPractice.WithAltoClefChoice(alto, false)), c => Assert.Equal(ClefType.TrebleG_OctaveDown, c));
            foreach (var name in new[] { "Soprano", "Tenor", "Bass", "Cantus", "Voice 1", "Viola" })
            {
                var practice = ClefPractice.For(null, name);
                Assert.Same(practice, ClefPractice.WithAltoClefChoice(practice, true));
            }
        }

        [Fact]
        public void APartWithoutNotes_TakesItsOwnClef()
        {
            var bars = new List<ClefBar> { RestBar(), RestBar() };
            Assert.All(AutomaticClefs.Choose(bars, ClefPractice.For(null, "Viola")), c => Assert.Equal(ClefType.AltoC, c));
        }

        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        /// <summary>Bars of four quarter notes on channel 1, one bar per line of pitches.</summary>
        private static List<Measure> Measures(params int[][] lines)
        {
            var measures = new List<Measure>();
            for (int i = 0; i < lines.Length; i++)
            {
                var m = new Measure(i + 1, 2) { StartTime = (ulong)i * 4 * Q };
                var bar = new ChannelBar_Voice(1, i + 1);
                for (int b = 0; b < lines[i].Length; b++)
                    bar.AddEventDirect(new ZyNote((ulong)b * Q, Q, lines[i][b], 80, 0, EventSourceKind.Generated));
                m.SetChannelBar(1, bar);
                measures.Add(m);
            }
            return measures;
        }

        [Fact]
        public void ANamedClef_IsThePartsOwn_WhereItsPracticeChangesClef()
        {
            // D552 first amendment: a cello channel named in the bass clef still goes to the
            // tenor clef for a high passage.
            int[] low = { 48, 50, 52, 53 }, high = { 67, 69, 71, 72 };
            var measures = Measures(low, low, high, high, high, high, high, high, low, low, low, low);
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var md = comp.GetChannelMetadata(1)!;
            md.Name = "Violoncello";
            md.Parameters["Clef"] = "Bass";
            var clefs = new StaffClefs(measures, 1, md);
            Assert.Equal("Cello", clefs.Practice!.Family);
            Assert.Equal(ClefType.BassF, clefs.At(measures[0].StartTime));
            Assert.Equal(ClefType.TenorC, clefs.At(measures[4].StartTime));
            Assert.Equal(ClefType.BassF, clefs.At(measures[11].StartTime));

            // Named in the tenor clef, the cello's own place goes to the tenor clef: it opens
            // there and goes to the bass clef only for a passage that needs it.
            md.Parameters["Clef"] = "Tenor";
            var tenorFirst = new StaffClefs(measures, 1, md);
            Assert.Equal(ClefType.TenorC, tenorFirst.Practice!.Clefs[0]);
            Assert.Equal(ClefType.TenorC, tenorFirst.At(measures[4].StartTime));

            // A clef the cello is not written in stands for the whole piece.
            md.Parameters["Clef"] = "Alto";
            var alto = new StaffClefs(measures, 1, md);
            Assert.Null(alto.Practice);
            Assert.All(measures, m => Assert.Equal(ClefType.AltoC, alto.At(m.StartTime)));
        }

        [Fact]
        public void ANamedClef_StandsForTheWholePiece_ForAVoiceOrAnUnknownPart()
        {
            int[] low = { 41, 43, 45, 47 }, high = { 72, 74, 76, 77 };
            var measures = Measures(high, high, high, low, low, low, low);
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var md = comp.GetChannelMetadata(1)!;
            md.Parameters["Clef"] = "Treble";
            foreach (var name in new[] { "Voice 1", "Soprano", "Flauto" })
            {
                md.Name = name;
                var clefs = new StaffClefs(measures, 1, md);
                Assert.Null(clefs.Practice);
                Assert.All(measures, m => Assert.Equal(ClefType.TrebleG, clefs.At(m.StartTime)));
            }
        }

        [Fact]
        public void StaffClefs_ChoosesWhereNothingNamesTheClef_AndKeepsANamedOne()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 3);
            var md0 = comp.GetChannelMetadata(0)!;
            var md1 = comp.GetChannelMetadata(1)!;
            md0.Name = "Viola";
            md1.Name = "Viola";
            md1.Parameters["Clef"] = "Bass";
            var clefs0 = new StaffClefs(comp.Measures, 0, md0);
            var clefs1 = new StaffClefs(comp.Measures, 1, md1);
            Assert.Equal(ClefType.AltoC, clefs0.At(comp.Measures[1].StartTime));
            Assert.Equal("Viola", clefs0.Practice!.Family);
            Assert.Equal(ClefType.BassF, clefs1.At(comp.Measures[1].StartTime));
            Assert.Null(clefs1.Practice);
        }

        /// <summary>
        /// A measurement, not a rule: Beethoven's Fourth, first movement, from the symphony
        /// corpus (skipped where the file is absent), part by part, the clefs chosen and the
        /// bars where they change.
        /// </summary>
        [Fact]
        public void Probe_BeethovenFourth_FirstMovement()
        {
            const string path = @"E:\ZylaphonX\SymphonyMIDI\Annotated\Beethoven\Beethoven_Sym4_Op60_mvt1.mid";
            if (!File.Exists(path)) return;
            var comp = MidiFileImporter.Import(path).Composition;
            foreach (var md in comp.ChannelMetadata.Values.Where(m => m.IsSurface).OrderBy(m => m.ChannelIndex))
            {
                var clefs = new StaffClefs(comp.Measures, md.ChannelIndex, md);
                var bars = comp.Measures.Select(m => clefs.At(m.StartTime)!.Value).ToList();
                var changes = new List<string>();
                for (int b = 0; b < bars.Count; b++)
                    if (b == 0 || bars[b] != bars[b - 1]) changes.Add($"{b + 1}:{Short(bars[b])}");
                var pitches = AutomaticClefs.BarsOf(comp.Measures, md.ChannelIndex).SelectMany(x => x.Pitches).ToList();
                double meanLines = pitches.Count == 0 ? 0 : AutomaticClefs.BarsOf(comp.Measures, md.ChannelIndex)
                    .Select((bar, i) => bar.Pitches.Sum(p => AutomaticClefs.LedgerLines(p, bars[i]))).Sum() / (double)pitches.Count;
                int onFour = AutomaticClefs.BarsOf(comp.Measures, md.ChannelIndex)
                    .Select((bar, i) => bar.Pitches.Count(p => AutomaticClefs.LedgerLines(p, bars[i]) >= 4)).Sum();
                _out.WriteLine($"{md.Name,-24} {clefs.Practice?.Family,-14} {changes.Count - 1,3} changes  mean ledger lines {meanLines:0.00}  notes on 4+ lines {onFour}  | {string.Join(" ", changes.Take(40))}");
            }
        }

        private static string Short(ClefType c) => c switch
        {
            ClefType.TrebleG => "G",
            ClefType.BassF => "F",
            ClefType.AltoC => "C3",
            ClefType.TenorC => "C4",
            ClefType.TrebleG_OctaveDown => "G8vb",
            ClefType.TrebleG_OctaveUp => "G8va",
            ClefType.BassF_OctaveDown => "F8vb",
            _ => c.ToString()
        };
    }
}
