using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Serialization;
using AtAccidentalMode = AlphaTab.Model.NoteAccidentalMode;
using AtBarSubElement = AlphaTab.Model.BarSubElement;
using AtClef = AlphaTab.Model.Clef;
using AtOttavia = AlphaTab.Model.Ottavia;
using AtImageBridge = AlphaTab.Platform.Skia.AlphaSkiaBridge.AlphaSkiaImage;
using AtRenderArgs = AlphaTab.Rendering.RenderFinishedEventArgs;
using AtScoreRenderer = AlphaTab.Rendering.ScoreRenderer;
using AtSettings = AlphaTab.Settings;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D408 and its first amendment: a chant mode's key-signature marker, set authentic or
    /// plagal, is drawn as the initial of the mode's base name with a subscript A or P, in
    /// the Aboensis font, where a staff draws its key signature. Covers the letters, the
    /// file round trip, the placeholder signature the notation builds under the letter, the
    /// accidentals of a chant bar, and the engine path that swaps the placeholder for the
    /// letter (set ZYLAFAUN_SPIKE_OUT to a folder to get the rendered staff as a PNG). The
    /// second amendment: the letter fills the staff and carries the clef as a superscript,
    /// G or F with +8 or -8, the clef sign transparent beneath it.
    /// </summary>
    public class ChantModeLetterTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private readonly ITestOutputHelper _out;

        public ChantModeLetterTests(ITestOutputHelper output) { _out = output; }

        // A chant mode's signature (D414): its final by letter, the mode, authentic or plagal.
        private static ChantModeSignature Key(string mode, ModeAmbitus ambitus, int letter = 1, int alteration = 0)
            => new(letter, alteration, Enum.Parse<ChantMode>(mode), ambitus);

        // Aeolian on A or Ionian on C, unless another final is named (D408 eighth amendment).
        private static GlareanModeSignature Glarean(GlareanMode mode, ModeAmbitus ambitus, int? letter = null)
            => new(letter ?? (mode == GlareanMode.Aeolian ? 5 : 0), 0, mode, ambitus);

        [Theory]
        [InlineData("Dorian", ModeAmbitus.Authentic, "D", "A")]
        [InlineData("Dorian", ModeAmbitus.Plagal, "D", "P")]
        [InlineData("Phrygian", ModeAmbitus.Plagal, "P", "P")]
        [InlineData("Lydian", ModeAmbitus.Authentic, "L", "A")]
        [InlineData("Mixolydian", ModeAmbitus.Plagal, "M", "P")]
        public void LetteredModes_TakeTheirInitialAndSubscript(string mode, ModeAmbitus ambitus, string letter, string subscript)
        {
            var mark = ChantModeLetter.For(Key(mode, ambitus));
            Assert.Equal(new ChantModeMark(letter, subscript), mark);
            Assert.Equal(mark, StaffLetterMap.ForSignature(Key(mode, ambitus)).ModeMark);
        }

        [Theory]
        [InlineData("Locrian")]   // not a Gregorian mode (D414 13th amendment)
        [InlineData("PhrygianDominant")]
        [InlineData("Major")]     // a key, not a mode with a letter
        [InlineData("Minor")]
        public void OtherKeys_DrawNoLetter(string mode)
        {
            var signature = IdiomSignature.FromKey(new KeySignature(1, 0, mode), ModeAmbitus.Plagal);
            Assert.IsNotAssignableFrom<LetteredModeSignature>(signature);
            Assert.Null(StaffLetterMap.ForSignature(signature).ModeMark);
        }

        /// <summary>D408 eighth amendment (his "yes, give them the letters A and I", 2026-12-11):
        /// Aeolian and Ionian take a letter too, authentic or plagal, and are no chant modes.</summary>
        [Theory]
        [InlineData(GlareanMode.Aeolian, ModeAmbitus.Authentic, "A", "A", "A Aeolian (authentic)")]
        [InlineData(GlareanMode.Aeolian, ModeAmbitus.Plagal, "A", "P", "A Hypoaeolian (plagal)")]
        [InlineData(GlareanMode.Ionian, ModeAmbitus.Authentic, "I", "A", "C Ionian (authentic)")]
        [InlineData(GlareanMode.Ionian, ModeAmbitus.Plagal, "I", "P", "C Hypoionian (plagal)")]
        public void AeolianAndIonian_TakeTheLettersAAndI(GlareanMode mode, ModeAmbitus ambitus, string letter, string subscript, string laneName)
        {
            var signature = Glarean(mode, ambitus);
            Assert.Equal(signature, IdiomSignature.FromKey(signature.Key, ambitus));
            Assert.Equal(new ChantModeMark(letter, subscript), StaffLetterMap.ForSignature(signature).ModeMark);
            Assert.Equal(laneName, signature.LaneName);
            Assert.False(IdiomSignature.IsChantMode(mode.ToString()));
            Assert.Equal(SignatureIdiom.None, signature.Idiom);

            // The letters a pitch is written on stay the scale's: Aeolian on D keeps its B flat.
            Assert.Equal(StaffLetterMap.ForKey(new KeySignature(1, 0, mode.ToString())).Signature,
                StaffLetterMap.ForSignature(Glarean(mode, ambitus, letter: 1)).Signature);

            // The composition file keeps the mode and its form.
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 2);
            comp.PlaceRootMarker(0, new ZyKeySignature(signature));
            var restored = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));
            Assert.Equal(signature, restored.RootKeySignatureAt(Q)!.Signature);
        }

        [Fact]
        public void TheFullName_PlagalTakesHypo()
        {
            Assert.Equal("Hypodorian", Key("Dorian", ModeAmbitus.Plagal).FullName);
            Assert.Equal("Mixolydian", Key("Mixolydian", ModeAmbitus.Authentic).FullName);
            Assert.Equal("D Hypodorian (plagal)", Views.Dialogs.KeySignatureMarkerDialog.DisplayText(Key("Dorian", ModeAmbitus.Plagal)));
            Assert.Equal("D Dorian (authentic)", Key("Dorian", ModeAmbitus.Authentic).LaneName);
        }

        [Fact]
        public void StaffLetters_KeepTheModesLetters_AndCarryTheMark()
        {
            // D Dorian and a transposed Dorian on G: the letters a pitch is written on are
            // the mode's, the same as the plain key's (D142's contract decides them).
            var dDorian = StaffLetterMap.ForSignature(Key("Dorian", ModeAmbitus.Authentic));
            Assert.Equal(StaffLetterMap.ForKey(new KeySignature(1, 0, "Dorian")).Signature, dDorian.Signature);
            Assert.Equal(new ChantModeMark("D", "A"), dDorian.ModeMark);
            var gDorian = StaffLetterMap.ForSignature(Key("Dorian", ModeAmbitus.Plagal, letter: 4));
            Assert.Equal(StaffLetterMap.ForKey(new KeySignature(4, 0, "Dorian")).Signature, gDorian.Signature);
            Assert.Equal(new ChantModeMark("D", "P"), gDorian.ModeMark);
            Assert.Null(StaffLetterMap.ForKey(new KeySignature(1, 0, "Dorian")).ModeMark);
        }

        [Fact]
        public void FileRoundTrip_KeepsTheAmbitus()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            comp.PlaceRootMarker(0, new ZyKeySignature(Key("Dorian", ModeAmbitus.Plagal)));
            // A plain key in a chant mode is placed as that mode, authentic (D414 12th amendment).
            comp.PlaceRootMarker(2 * W, new ZyKeySignature(new KeySignature(4, 0, "Mixolydian")));

            var restored = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));

            Assert.Equal(Key("Dorian", ModeAmbitus.Plagal), restored.RootKeySignatureAt(Q)!.Signature);
            Assert.Equal(Key("Mixolydian", ModeAmbitus.Authentic, letter: 4), restored.RootKeySignatureAt(3 * W)!.Signature);
        }

        private static ZyNote N(ulong start, int midi) => new(start, Q, midi, 80, 0, EventSourceKind.Generated);

        [Fact]
        public void Placeholder_IsWideEnough_AvoidsTheChantsAlterations_AndChangesAtEveryNewLetter()
        {
            var authentic = StaffLetterMap.ForSignature(Key("Dorian", ModeAmbitus.Authentic));
            var plagal = StaffLetterMap.ForSignature(Key("Dorian", ModeAmbitus.Plagal));
            var cMajor = StaffLetterMap.ForKey(new KeySignature(0, "Major"));
            var letters = new StaffLetterMap?[] { authentic, authentic, plagal, plagal, cMajor };
            // The plagal run holds a B♭: a flat placeholder would hide its flat.
            var notes = new Dictionary<int, ZyNote[]>
            {
                [0] = new[] { N(0, 62), N(Q, 65) },
                [2] = new[] { N(0, 70), N(Q, 69) },
            };

            var drawn = CompositionToAlphaTab.DrawnKeySignatures(letters, s => notes.TryGetValue(s, out var n) ? n : Array.Empty<ZyNote>());

            Assert.Equal(new ChantModeMark("D", "A"), drawn[0].Mark);
            Assert.Equal(drawn[0], drawn[1]);
            Assert.True(drawn[0].Signature >= 4);                    // a D and its subscript: about four accidentals' room
            Assert.Equal(new ChantModeMark("D", "P"), drawn[2].Mark);
            Assert.True(drawn[2].Signature > 0);                     // sharps: the run lowers B
            Assert.NotEqual(drawn[1].Signature, drawn[2].Signature); // a new letter is a change alphaTab draws
            Assert.Null(drawn[4].Mark);
            Assert.Equal(0, drawn[4].Signature);
        }

        /// <summary>
        /// D408 tenth amendment (2026-12-12): while the left button is held on a mode's letter,
        /// the sharps or flats of the mode's own signature stand in its place, set as the
        /// engine itself sets a key signature; the release puts the letter back. Set
        /// ZYLAFAUN_SPIKE_OUT to a folder for a picture of each state.
        /// </summary>
        [Fact]
        public void HeldOnTheLetter_TheModesAccidentalsStandInItsPlace_AndTheLetterComesBack()
        {
            RunOnStaThread(() =>
            {
                Assert.True(EngravedModeLetters.EnsureFont(), "Aboensis-Regular.otf beside the test assembly");
                const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Public
                    | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

                // Two bars in Dorian on G, whose own signature is one flat.
                var measures = new List<Measure>();
                for (int i = 0; i < 2; i++)
                {
                    var m = new Measure(i + 1, 1);
                    var bar = new ChannelBar_Voice(0, i + 1);
                    for (int b = 0; b < 4; b++) bar.AddEventDirect(N((ulong)b * Q, 67));
                    m.SetChannelBar(0, bar);
                    measures.Add(m);
                }
                var gDorian = StaffLetterMap.ForSignature(Key("Dorian", ModeAmbitus.Authentic, letter: 4));
                // The scale's own flat; the map's Signature counts the chant contract's native E♭ too.
                Assert.Equal(-1, gDorian.ModeSignature);
                Assert.Equal(0, StaffLetterMap.ForSignature(Key("Dorian", ModeAmbitus.Authentic)).ModeSignature);
                var score = CompositionToAlphaTab.Build(measures, new[] { 0 }, "", null, null, (ch, m) => gDorian);
                var bars = score.Tracks[0].Staves[0].Bars;
                int placeholder = (int)bars[0].KeySignature;
                Assert.True(placeholder > 0, "the placeholder is sharps: the notes alter nothing");

                var settings = new AtSettings();
                settings.Display.Scale = 1.0;
                settings.Display.LayoutMode = AlphaTab.LayoutMode.Page;
                settings.Core.EnableLazyLoading = true;
                var renderer = new AtScoreRenderer(settings) { Width = 900 };
                var partials = new List<AtRenderArgs>();
                var painted = new List<(AtRenderArgs args, BitmapSource bmp)>();
                var errors = new List<Exception>();

                // What stands in the key signature's place: each glyph's kind and where it is.
                List<(string Kind, double X, double Y)> Standing()
                {
                    var list = new List<(string, double, double)>();
                    var barRenderer = EngravedModeLetters.RendererFor(renderer, bars[0])!;
                    object? pre = null;
                    for (var t = barRenderer.GetType(); t != null && pre == null; t = t.BaseType)
                        pre = t.GetField("_preBeatGlyphs", any | System.Reflection.BindingFlags.DeclaredOnly)?.GetValue(barRenderer);
                    foreach (var g in (System.Collections.IEnumerable)pre!.GetType().GetProperty("Glyphs")!.GetValue(pre)!)
                    {
                        if (g.GetType().Name != "KeySignatureGlyph") continue;
                        foreach (var k in (System.Collections.IEnumerable)g.GetType().GetProperty("Glyphs")!.GetValue(g)!)
                            list.Add((k.GetType().Name,
                                Math.Round((double)k.GetType().GetProperty("X")!.GetValue(k)!, 3),
                                Math.Round((double)k.GetType().GetProperty("Y")!.GetValue(k)!, 3)));
                    }
                    return list;
                }

                List<(string Kind, double X, double Y)>? enginesOwn = null;
                renderer.PartialLayoutFinished.On(a =>
                {
                    partials.Add(a);
                    if (a.FirstMasterBarIndex < 0) return;
                    enginesOwn = Standing();   // the placeholder's sharps, as the engine set them
                    EngravedModeLetters.Apply(renderer, score, a.FirstMasterBarIndex, a.LastMasterBarIndex);
                });
                renderer.PartialRenderFinished.On(a => painted.Add((a, ToBitmap(a))));
                renderer.Error.On(e => errors.Add(e));
                renderer.RenderScore(score, new List<double> { 0 });
                Assert.Empty(errors);
                Assert.NotNull(enginesOwn);
                Assert.Equal(placeholder, enginesOwn!.Count);
                Assert.Equal(new[] { "TextGlyph", "TextGlyph" }, Standing().Select(s => s.Kind).ToArray());

                // The letter's place is known, inside the bar, right of the clef; the second
                // bar draws no letter (neither a line's first bar nor a change).
                var place = EngravedModeLetters.DrawnPlaceOf(bars[0]);
                Assert.NotNull(place);
                Assert.InRange(place!.X, 20, 80);
                Assert.InRange(place.Width, 10, 80);
                Assert.Null(EngravedModeLetters.DrawnPlaceOf(bars[1]));
                Assert.False(EngravedModeLetters.ShowAccidentals(renderer, bars[1], show: true));

                void Paint(string name)
                {
                    painted.Clear();
                    foreach (var a in partials.ToList()) renderer.RenderResult(a.Id);
                    Assert.Empty(errors);
                    string? outDir = System.Environment.GetEnvironmentVariable("ZYLAFAUN_SPIKE_OUT");
                    if (string.IsNullOrEmpty(outDir)) return;
                    Directory.CreateDirectory(outDir);
                    SaveComposite(painted, Path.Combine(outDir, name));
                }
                Paint("mode-letter-at-rest.png");

                // Held: one flat, on the middle line of the treble staff (B).
                Assert.True(EngravedModeLetters.ShowAccidentals(renderer, bars[0], show: true));
                var held = Standing();
                var flat = Assert.Single(held);
                Assert.Equal("AccidentalGlyph", flat.Kind);
                Assert.Equal(0.0, flat.X);
                Paint("mode-letter-held.png");

                // Released: the letter and its subscript again.
                Assert.True(EngravedModeLetters.ShowAccidentals(renderer, bars[0], show: false));
                Assert.Equal(new[] { "TextGlyph", "TextGlyph" }, Standing().Select(s => s.Kind).ToArray());

                // The accidentals are set where the engine sets its own: asked for the
                // placeholder's own sharps, the same glyphs stand in the same places.
                EngravedModeLetters.Register(bars[0], EngravedModeLetters.MarkOf(bars[0])!, placeholder);
                Assert.True(EngravedModeLetters.ShowAccidentals(renderer, bars[0], show: true));
                Assert.Equal(enginesOwn, Standing());
                Assert.True(EngravedModeLetters.ShowAccidentals(renderer, bars[0], show: false));
            });
        }

        [Fact]
        public void Placeholder_TakesFlats_WhenTheChantRaisesF()
        {
            var mixo = StaffLetterMap.ForSignature(Key("Mixolydian", ModeAmbitus.Authentic, letter: 4));
            var drawn = CompositionToAlphaTab.DrawnKeySignatures(new StaffLetterMap?[] { mixo },
                _ => new[] { new ZyNote(0, Q, 66, 80, 0, EventSourceKind.Generated) { Accidental = Accidental.Sharp } });
            Assert.True(drawn[0].Signature < 0);
        }

        [Fact]
        public void TheMark_IsTheLetterAndItsSubscript_AndTakesTheKeySignaturesRoomOnly()
        {
            // D408 sixth amendment (2026-11-22): the letter stands in the key signature's
            // place; it carries no clef, and the clef sign keeps its own room.
            // D408 tenth amendment (2026-12-12, his "small enough to fit within the staff"): the
            // whole mark stands inside the staff. Each letter's ink, its descender included,
            // is 3.8 spaces tall and stands a tenth of a space inside the bottom line; so does
            // the subscript's foot, and its head (0.7 em of 1.75 spaces) is inside the staff.
            foreach (string letter in new[] { "D", "P", "L", "M", "A", "I" })
            {
                double size = ChantModeLetter.LetterSizeStaffSpaces(letter);
                Assert.InRange(size, 3.3, 4.6);
                Assert.True(size * ChantModeLetter.CapHeightEm < 4.0, letter);
                Assert.InRange(ChantModeLetter.LetterBaselineAboveBottomLineStaffSpaces(letter), 0.1, 2.3);
            }
            // P's descender is the deepest: its baseline stands highest above the bottom line.
            Assert.True(ChantModeLetter.LetterBaselineAboveBottomLineStaffSpaces("P")
                > ChantModeLetter.LetterBaselineAboveBottomLineStaffSpaces("L"));
            Assert.Equal(0.1, ChantModeLetter.SubscriptBaselineAboveBottomLineStaffSpaces, 9);
            Assert.True(ChantModeLetter.SubscriptBaselineAboveBottomLineStaffSpaces
                + ChantModeLetter.SubscriptSizeStaffSpaces * ChantModeLetter.CapHeightEm < 4.0);
            var mark = new ChantModeMark("D", "A");
            Assert.Equal(ChantModeLetter.WidthStaffSpaces(mark), ChantModeLetter.PlaceholderWidthStaffSpaces(mark), 9);
            Assert.True(ChantModeLetter.WidthStaffSpaces(new ChantModeMark("M", "P")) > ChantModeLetter.WidthStaffSpaces(new ChantModeMark("L", "P")));
        }

        [Fact]
        public void NotationStaff_TakesTheClefMarkerInForce_ElseTheMetadata()
        {
            // D408 second amendment: the Notation tab reads clef markers; a marker inside a
            // bar takes effect at the next bar, as alphaTab's clef is per bar.
            var measures = new List<Measure>();
            for (int i = 0; i < 4; i++)
            {
                var m = new Measure(i + 1, 2) { StartTime = (ulong)i * W };
                var bar = new ChannelBar_Voice(1, i + 1);
                m.SetChannelBar(1, bar);
                measures.Add(m);
            }
            measures[1].GetChannelBar(1)!.AddEventDirect(new ZyClef(ClefType.BassF_OctaveDown) { StartTime = 0 });
            measures[2].GetChannelBar(1)!.AddEventDirect(new ZyClef(ClefType.AltoC) { StartTime = Q });

            var clefs = new StaffClefs(measures, 1, null);
            // Before the first marker nothing names the clef: since D552 the program chooses
            // it, the treble for a part with no notes and no name.
            Assert.Equal(ClefType.TrebleG, clefs.At(0));
            Assert.Equal(ClefType.BassF_OctaveDown, clefs.At(W));
            Assert.Equal(ClefType.BassF_OctaveDown, clefs.At(2 * W));
            Assert.Equal(ClefType.AltoC, clefs.At(3 * W));

            Assert.Equal((AtClef.F4, AtOttavia._8vb), CompositionToAlphaTab.EngravedClef(ClefType.BassF_OctaveDown));
            Assert.Equal((AtClef.C3, AtOttavia.Regular), CompositionToAlphaTab.EngravedClef(ClefType.AltoC));
            Assert.Equal((AtClef.G2, AtOttavia.Regular), CompositionToAlphaTab.EngravedClef(ClefType.SopranoC));
            Assert.Null(CompositionToAlphaTab.EngravedClef(ClefType.Percussion));
        }

        [Fact]
        public void ChantBar_DrawsEachAlterationOnce_AndANaturalAfterIt()
        {
            var drawnInBar = new Dictionary<(int Letter, int Octave), int>();
            const int B = 6, F = 3;
            Assert.Equal(AtAccidentalMode.ForceNone, CompositionToAlphaTab.ChantAccidentalMode(drawnInBar, F, 4, 0, false));
            Assert.Equal(AtAccidentalMode.ForceFlat, CompositionToAlphaTab.ChantAccidentalMode(drawnInBar, B, 4, -1, false));
            Assert.Equal(AtAccidentalMode.ForceFlat, CompositionToAlphaTab.ChantAccidentalMode(drawnInBar, B, 4, -1, false));
            Assert.Equal(AtAccidentalMode.ForceNatural, CompositionToAlphaTab.ChantAccidentalMode(drawnInBar, B, 4, 0, false));
            Assert.Equal(AtAccidentalMode.ForceNone, CompositionToAlphaTab.ChantAccidentalMode(drawnInBar, B, 3, 0, false));
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() => { try { body(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        [Fact]
        public void Engine_ReplacesThePlaceholderWithTheLetter_AtEveryLineStartAndChange()
        {
            RunOnStaThread(() =>
            {
                Assert.True(EngravedModeLetters.EnsureFont(), "Aboensis-Regular.otf beside the test assembly");

                // Eight bars of a Dorian line: four authentic, three plagal (with a B♭), one C major.
                int[] line = { 62, 64, 65, 67, 69, 70, 69, 67 };
                var measures = new List<Measure>();
                for (int i = 0; i < 8; i++)
                {
                    var m = new Measure(i + 1, 1);
                    var bar = new ChannelBar_Voice(0, i + 1);
                    for (int b = 0; b < 4; b++)
                        bar.AddEventDirect(N((ulong)b * Q, line[(i + b) % line.Length]));
                    m.SetChannelBar(0, bar);
                    measures.Add(m);
                }
                var authentic = StaffLetterMap.ForSignature(Key("Dorian", ModeAmbitus.Authentic));
                var plagal = StaffLetterMap.ForSignature(Key("Dorian", ModeAmbitus.Plagal));
                var cMajor = StaffLetterMap.ForKey(new KeySignature(0, "Major"));
                StaffLetterMap LettersFor(int ch, Measure m)
                {
                    int i = measures.IndexOf(m);
                    return i < 4 ? authentic : i < 7 ? plagal : cMajor;
                }

                // D408 second amendment: the plagal bars stand in the bass clef an octave
                // down (a clef marker); the rest take the register's treble.
                ClefType? ClefFor(int ch, Measure m)
                {
                    int i = measures.IndexOf(m);
                    return i >= 4 && i < 7 ? ClefType.BassF_OctaveDown : null;
                }

                var score = CompositionToAlphaTab.Build(measures, new[] { 0 }, "", null, null, LettersFor, clefForBar: ClefFor);
                var bars = score.Tracks[0].Staves[0].Bars;
                Assert.Equal(new ChantModeMark("D", "A"), EngravedModeLetters.MarkOf(bars[0]));
                Assert.Equal(new ChantModeMark("D", "P"), EngravedModeLetters.MarkOf(bars[4]));
                Assert.Null(EngravedModeLetters.MarkOf(bars[7]));
                // D408 sixth amendment: the letter leaves the clef alone — the bass clef an
                // octave down stays the bass clef an octave down, and every clef sign is drawn.
                Assert.Equal(AtClef.F4, bars[4].Clef);
                Assert.Equal(AtOttavia._8vb, bars[4].ClefOttava);
                Assert.Equal(AtClef.G2, bars[0].Clef);
                Assert.Equal(AtClef.G2, bars[7].Clef);
                Assert.All(new[] { 0, 4, 7 }, i => Assert.Null(bars[i].Style));

                var settings = new AtSettings();
                settings.Display.Scale = 1.0;
                settings.Display.LayoutMode = AlphaTab.LayoutMode.Page;
                settings.Core.EnableLazyLoading = true;
                var renderer = new AtScoreRenderer(settings) { Width = 900 };
                int changed = 0;
                var partials = new List<AtRenderArgs>();
                var painted = new List<(AtRenderArgs args, BitmapSource bmp)>();
                renderer.PartialLayoutFinished.On(a =>
                {
                    partials.Add(a);
                    if (a.FirstMasterBarIndex >= 0)
                        changed += EngravedModeLetters.Apply(renderer, score, a.FirstMasterBarIndex, a.LastMasterBarIndex);
                });
                renderer.PartialRenderFinished.On(a => painted.Add((a, ToBitmap(a))));
                var errors = new List<Exception>();
                renderer.Error.On(e => errors.Add(e));

                renderer.RenderScore(score, new List<double> { 0 });
                Assert.Empty(errors);

                // The first bar (a line start) and the first plagal bar (a change) hold the
                // letter and its subscript, after their clef signs; the C major bar's
                // cancelling naturals are gone.
                Assert.Equal(new[] { "TextGlyph", "TextGlyph" }, EngravedModeLetters.KeySignatureContents(renderer, bars[0]));
                Assert.Equal(new[] { "TextGlyph", "TextGlyph" }, EngravedModeLetters.KeySignatureContents(renderer, bars[4]));
                Assert.Contains("ClefGlyph", EngravedModeLetters.PreBeatGlyphNames(renderer, bars[0]) ?? Array.Empty<string>());
                Assert.Contains("ClefGlyph", EngravedModeLetters.PreBeatGlyphNames(renderer, bars[4]) ?? Array.Empty<string>());
                Assert.Empty(EngravedModeLetters.KeySignatureContents(renderer, bars[7]) ?? new[] { "unreachable" });
                Assert.True(changed >= 3, $"changed {changed}");

                foreach (var a in partials.ToList()) renderer.RenderResult(a.Id);
                Assert.Empty(errors);
                Assert.NotEmpty(painted);

                string? outDir = System.Environment.GetEnvironmentVariable("ZYLAFAUN_SPIKE_OUT");
                if (!string.IsNullOrEmpty(outDir))
                {
                    Directory.CreateDirectory(outDir);
                    SaveComposite(painted, Path.Combine(outDir, "chant-mode-letters.png"));
                    _out.WriteLine($"wrote {Path.Combine(outDir, "chant-mode-letters.png")}");
                }
            });
        }

        [Fact]
        public void Engine_DrawsTheLettersAAndI()
        {
            RunOnStaThread(() =>
            {
                Assert.True(EngravedModeLetters.EnsureFont(), "Aboensis-Regular.otf beside the test assembly");

                // Two bars each of A Aeolian, A Hypoaeolian, C Ionian and C Hypoionian.
                var signatures = new[]
                {
                    Glarean(GlareanMode.Aeolian, ModeAmbitus.Authentic), Glarean(GlareanMode.Aeolian, ModeAmbitus.Plagal),
                    Glarean(GlareanMode.Ionian, ModeAmbitus.Authentic), Glarean(GlareanMode.Ionian, ModeAmbitus.Plagal),
                };
                int[] line = { 69, 71, 72, 74, 72, 71, 69, 67 };
                var measures = new List<Measure>();
                for (int i = 0; i < 8; i++)
                {
                    var m = new Measure(i + 1, 1);
                    var bar = new ChannelBar_Voice(0, i + 1);
                    for (int b = 0; b < 4; b++)
                        bar.AddEventDirect(N((ulong)b * Q, line[(i + b) % line.Length]));
                    m.SetChannelBar(0, bar);
                    measures.Add(m);
                }
                StaffLetterMap LettersFor(int ch, Measure m) => StaffLetterMap.ForSignature(signatures[measures.IndexOf(m) / 2]);
                ClefType? ClefFor(int ch, Measure m) => ClefType.TrebleG;

                var score = CompositionToAlphaTab.Build(measures, new[] { 0 }, "", null, null, LettersFor, clefForBar: ClefFor);
                var bars = score.Tracks[0].Staves[0].Bars;
                var marks = new[] { new ChantModeMark("A", "A"), new ChantModeMark("A", "P"), new ChantModeMark("I", "A"), new ChantModeMark("I", "P") };
                for (int i = 0; i < 8; i++) Assert.Equal(marks[i / 2], EngravedModeLetters.MarkOf(bars[i]));

                var settings = new AtSettings();
                settings.Display.Scale = 1.0;
                settings.Display.LayoutMode = AlphaTab.LayoutMode.Page;
                settings.Core.EnableLazyLoading = true;
                var renderer = new AtScoreRenderer(settings) { Width = 900 };
                var partials = new List<AtRenderArgs>();
                var painted = new List<(AtRenderArgs args, BitmapSource bmp)>();
                renderer.PartialLayoutFinished.On(a =>
                {
                    partials.Add(a);
                    if (a.FirstMasterBarIndex >= 0)
                        EngravedModeLetters.Apply(renderer, score, a.FirstMasterBarIndex, a.LastMasterBarIndex);
                });
                renderer.PartialRenderFinished.On(a => painted.Add((a, ToBitmap(a))));
                var errors = new List<Exception>();
                renderer.Error.On(e => errors.Add(e));
                renderer.RenderScore(score, new List<double> { 0 });
                Assert.Empty(errors);

                // Every change of mode holds the letter and its subscript, after the clef sign.
                foreach (int i in new[] { 0, 2, 4, 6 })
                    Assert.Equal(new[] { "TextGlyph", "TextGlyph" }, EngravedModeLetters.KeySignatureContents(renderer, bars[i]));
                Assert.Contains("ClefGlyph", EngravedModeLetters.PreBeatGlyphNames(renderer, bars[0]) ?? Array.Empty<string>());

                foreach (var a in partials.ToList()) renderer.RenderResult(a.Id);
                Assert.Empty(errors);
                string? outDir = System.Environment.GetEnvironmentVariable("ZYLAFAUN_SPIKE_OUT");
                if (!string.IsNullOrEmpty(outDir))
                {
                    Directory.CreateDirectory(outDir);
                    SaveComposite(painted, Path.Combine(outDir, "aeolian-ionian-letters.png"));
                }
            });
        }

        [Fact]
        public void UnderAChantLetter_TheClefSignStands_SoTheBarAfterItNeedsNoneAgain()
        {
            // D408 sixth amendment: two bars of D Dorian under its letter, then two of C
            // major, all in the treble clef, on one line. The letter stands after the clef
            // sign of the line's start, so no bar needs it drawn again (D414 part 3a's
            // stand-in bar, which drew it after a letter that had hidden it, is withdrawn).
            int[] line = { 62, 64, 65, 67, 69, 67, 65, 64 };
            var measures = new List<Measure>();
            for (int i = 0; i < 4; i++)
            {
                var m = new Measure(i + 1, 1);
                var bar = new ChannelBar_Voice(0, i + 1);
                for (int b = 0; b < 4; b++)
                    bar.AddEventDirect(N((ulong)b * Q, line[(i * 4 + b) % line.Length]));
                m.SetChannelBar(0, bar);
                measures.Add(m);
            }
            var dorian = StaffLetterMap.ForSignature(Key("Dorian", ModeAmbitus.Authentic));
            var cMajor = StaffLetterMap.ForKey(new KeySignature(0, "Major"));
            StaffLetterMap LettersFor(int ch, Measure m) => measures.IndexOf(m) < 2 ? dorian : cMajor;
            ClefType? ClefFor(int ch, Measure m) => ClefType.TrebleG;

            var score = CompositionToAlphaTab.Build(measures, new[] { 0 }, "", null, null, LettersFor, clefForBar: ClefFor);
            var bars = score.Tracks[0].Staves[0].Bars;

            // No bar is relinked to a stand-in.
            Assert.Same(bars[0], bars[1].PreviousBar);
            Assert.Same(bars[1], bars[2].PreviousBar);
            Assert.Same(bars[2], bars[3].PreviousBar);

            RunOnStaThread(() =>
            {
                Assert.True(EngravedModeLetters.EnsureFont(), "Aboensis-Regular.otf beside the test assembly");
                var settings = new AtSettings();
                settings.Display.Scale = 1.0;
                settings.Display.LayoutMode = AlphaTab.LayoutMode.Page;
                settings.Core.EnableLazyLoading = true;
                var renderer = new AtScoreRenderer(settings) { Width = 1600 };
                var partials = new List<AtRenderArgs>();
                renderer.PartialLayoutFinished.On(a =>
                {
                    partials.Add(a);
                    if (a.FirstMasterBarIndex >= 0)
                        EngravedModeLetters.Apply(renderer, score, a.FirstMasterBarIndex, a.LastMasterBarIndex);
                });
                var errors = new List<Exception>();
                renderer.Error.On(e => errors.Add(e));
                renderer.RenderScore(score, new List<double> { 0 });
                Assert.Empty(errors);

                // One line: the four bars share one staff of one system.
                object? StaffOf(int i) => EngravedModeLetters.RendererFor(renderer, bars[i])?.GetType()
                    .GetProperty("Staff", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                    ?.GetValue(EngravedModeLetters.RendererFor(renderer, bars[i]));
                Assert.NotNull(StaffOf(0));
                Assert.All(new[] { 1, 2, 3 }, i => Assert.Same(StaffOf(0), StaffOf(i)));

                // The clef sign at the line's start, with the letter after it; none again.
                var first = EngravedModeLetters.PreBeatGlyphNames(renderer, bars[0]) ?? Array.Empty<string>();
                Assert.Contains("ClefGlyph", first);
                Assert.True(Array.IndexOf(first, "ClefGlyph") < Array.IndexOf(first, "KeySignatureGlyph"));
                Assert.Equal(new[] { "TextGlyph", "TextGlyph" }, EngravedModeLetters.KeySignatureContents(renderer, bars[0]));
                Assert.All(new[] { 1, 2, 3 }, i =>
                    Assert.DoesNotContain("ClefGlyph", EngravedModeLetters.PreBeatGlyphNames(renderer, bars[i]) ?? new[] { "unreachable" }));

                foreach (var a in partials.ToList()) renderer.RenderResult(a.Id);
                Assert.Empty(errors);
            });
        }

        private static BitmapSource ToBitmap(AtRenderArgs a)
        {
            var bridge = (AtImageBridge)a.RenderResult!;
            try
            {
                var img = bridge.Image;
                var wb = new WriteableBitmap(img.Width, img.Height, 96, 96, PixelFormats.Pbgra32, null);
                wb.Lock();
                img.ReadPixels(wb.BackBuffer, (ulong)wb.BackBufferStride);
                wb.AddDirtyRect(new Int32Rect(0, 0, img.Width, img.Height));
                wb.Unlock();
                wb.Freeze();
                return wb;
            }
            finally { bridge.Dispose(); }
        }

        private static void SaveComposite(List<(AtRenderArgs args, BitmapSource bmp)> painted, string path)
        {
            int width = (int)Math.Ceiling(painted.Max(p => p.args.X + p.bmp.PixelWidth));
            int height = (int)Math.Ceiling(painted.Max(p => p.args.Y + p.bmp.PixelHeight));
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
                foreach (var (args, bmp) in painted)
                    dc.DrawImage(bmp, new Rect(args.X, args.Y, bmp.PixelWidth, bmp.PixelHeight));
            }
            var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = File.Create(path);
            enc.Save(fs);
        }
    }
}
