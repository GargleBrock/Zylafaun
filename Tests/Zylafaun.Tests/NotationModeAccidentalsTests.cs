using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Notation;
using Zylafaun.ViewModels;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The left button held on a key signature in the Notation. D408 tenth amendment
    /// (2026-12-12): a mode's letter gives way to the mode's accidentals until the release (what
    /// the engine then draws is covered by <c>ChantModeLetterTests</c>). D408 eleventh amendment
    /// (the same day, his "when you hold down the left mouse button while you're over a mode
    /// symbol, or a regular sharp and flat tonal key signature, in either case, the name of the
    /// key signature appears several staff lines above the staff"): on either kind its name
    /// stands above the staff until the release. Set ZYLAFAUN_SPIKE_OUT to a folder for pictures.
    /// </summary>
    [Collection(PianoRollWindowAloneCollection.Name)]
    public class NotationModeAccidentalsTests
    {
        private const BindingFlags Inst = BindingFlags.NonPublic | BindingFlags.Instance;

        private static bool Press(NotationView view, Point at)
            => (bool)typeof(NotationView).GetMethod("BeginSignatureHoldAt", Inst)!.Invoke(view, new object[] { at })!;

        private static void Release(NotationView view)
            => typeof(NotationView).GetMethod("EndSignatureHold", Inst)!.Invoke(view, null);

        private static object? Held(NotationView view)
            => typeof(NotationView).GetField("_heldSignatureBar", Inst)!.GetValue(view);

        private static void Picture(NotationView view, string name)
        {
            string? folder = Environment.GetEnvironmentVariable("ZYLAFAUN_SPIKE_OUT");
            if (string.IsNullOrEmpty(folder)) return;
            Directory.CreateDirectory(folder);
            view.UpdateLayout();
            var bitmap = new RenderTargetBitmap(1800, 1200, 192, 192, PixelFormats.Pbgra32);
            bitmap.Render(view);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(Path.Combine(folder, name));
            encoder.Save(file);
        }

        // The composition laid out in a Notation of 900 by 600, handed to the body, and shut down.
        private static void WithNotation(Composition composition, Action<NotationView, AlphaTabEngineHost> body)
        {
            var vm = new PianoRollViewModel { Composition = composition };
            var view = new NotationView();
            var host = (AlphaTabEngineHost)view.FindName("NotationHost");
            Exception? engineError = null;
            host.Error += (_, ex) => engineError = ex;
            void Layout() { view.Measure(new Size(900, 600)); view.Arrange(new Rect(0, 0, 900, 600)); view.UpdateLayout(); }
            try
            {
                Layout();
                view.LoadFromPianoRoll(vm);
                Assert.True(NotationSpanLaneTests.PumpUntil(() => { Layout(); return host.Bounds != null && view.IsDrawn && host.IsSettled; }, 20000),
                    "the composition should be laid out");
                body(view, host);
                Assert.Null(engineError);
            }
            finally { view.Shutdown(); }
        }

        [Fact]
        public void TheLettersPlaceIsFoundUnderThePointer_AndAPressHoldsItUntilTheRelease()
        {
            NotationSpanLaneTests.RunOnStaThread(() =>
            {
                var composition = Composition.CreateTestComposition();
                // Hypodorian on D on every staff from bar 1.
                var hypodorian = new ChantModeSignature(1, 0, ChantMode.Dorian, ModeAmbitus.Plagal);
                Assert.True(GeneratedPieceMode.PutOnEveryStaff(composition, hypodorian) > 0);
                WithNotation(composition, (view, host) =>
                {
                    // The first bar of the first line, top staff: its letter's place is known.
                    var system = host.Bounds!.StaffSystems.Where(s => s?.Bars != null && s.Bars.Count > 0)
                        .OrderBy(s => s.VisualBounds.Y).First();
                    var staffBar = system.Bars[0].Bars.Where(b => b?.Bar != null).OrderBy(b => b.VisualBounds.Y).First();
                    var place = EngravedModeLetters.DrawnPlaceOf(staffBar.Bar);
                    Assert.NotNull(place);
                    var lines = staffBar.VisualBounds;
                    double middle = lines.Y + lines.H / 2;
                    var onTheLetter = new Point(lines.X + place!.X + place.Width / 2, middle);

                    Assert.Same(staffBar.Bar, view.KeySignatureAt(onTheLetter));
                    // On the staff's top and bottom lines too; not above the staff, not on the
                    // clef to the letter's left, not right of the letter's room.
                    Assert.Same(staffBar.Bar, view.KeySignatureAt(new Point(onTheLetter.X, lines.Y)));
                    Assert.Same(staffBar.Bar, view.KeySignatureAt(new Point(onTheLetter.X, lines.Y + lines.H)));
                    Assert.Null(view.KeySignatureAt(new Point(onTheLetter.X, lines.Y - 8)));
                    Assert.Null(view.KeySignatureAt(new Point(lines.X + place.X - 6, middle)));
                    Assert.Null(view.KeySignatureAt(new Point(lines.X + place.X + place.Width + 6, middle)));
                    // The second bar of the line draws no letter.
                    if (system.Bars.Count > 1)
                    {
                        var second = system.Bars[1].Bars.Where(b => b?.Bar != null).OrderBy(b => b.VisualBounds.Y).First();
                        Assert.Null(view.KeySignatureAt(new Point(second.VisualBounds.X + 30, middle)));
                    }

                    // A press there holds the bar; the release lets it go; a press elsewhere holds nothing.
                    Assert.False(Press(view, new Point(onTheLetter.X, lines.Y - 8)));
                    Assert.Null(Held(view));
                    Assert.Null(view.ShownKeyName);
                    Assert.True(Press(view, onTheLetter));
                    Assert.Same(staffBar.Bar, Held(view));

                    // D408 eleventh amendment: the mode's name stands above the staff, its foot
                    // three staff spaces over the top line.
                    Assert.Equal("D Hypodorian (plagal)", view.ShownKeyName);
                    Assert.Equal(lines.Y - 3 * lines.H / 4, view.ShownKeyNamePlace.Bottom, 1);
                    NotationSpanLaneTests.PumpUntil(() => false, 400);   // the line is painted again
                    Picture(view, "key-name-mode.png");
                    Release(view);
                    Assert.Null(Held(view));
                    Assert.Null(view.ShownKeyName);
                    Assert.True(view.ShownKeyNamePlace.IsEmpty);
                    NotationSpanLaneTests.PumpUntil(() => false, 400);
                });
            });
        }

        [Fact]
        public void HeldOnSharpsOrFlats_TheKeysNameStandsAboveItsOwnStaff_AndGoesAtTheRelease()
        {
            NotationSpanLaneTests.RunOnStaThread(() =>
            {
                var composition = Composition.CreateTestComposition();
                var staves = BarSignatureEditor.PitchedStaves(composition);
                Assert.True(staves.Count >= 2, "two staves are needed");
                // Each staff in a key of its own: E major (four sharps) and C minor (three flats).
                BarSignatureEditor.Apply(composition, staves[0], 1,
                    new BarSignatureEdit(null, true, new KeySignature(4, "Major"), null));
                BarSignatureEditor.Apply(composition, staves[1], 1,
                    new BarSignatureEdit(null, true, new KeySignature(0, "Minor"), null));
                WithNotation(composition, (view, host) =>
                {
                    var system = host.Bounds!.StaffSystems.Where(s => s?.Bars != null && s.Bars.Count > 0)
                        .OrderBy(s => s.VisualBounds.Y).First();
                    var drawn = system.Bars[0].Bars.Where(b => b?.Bar != null).ToList();
                    foreach (var (channel, name) in new[] { (staves[0], "E Major"), (staves[1], "C Minor") })
                    {
                        int staff = Enumerable.Range(0, staves.Count).First(i => staves[i] == channel);
                        var staffBar = drawn.First(b => (int)b.Bar.Staff.Track.Index == staff);
                        Assert.Null(EngravedModeLetters.MarkOf(staffBar.Bar));
                        var place = EngravedModeLetters.DrawnPlaceOf(staffBar.Bar);
                        Assert.NotNull(place);
                        var lines = staffBar.VisualBounds;
                        double space = lines.H / 4;
                        var on = new Point(lines.X + place!.X + place.Width / 2, lines.Y + lines.H / 2);

                        // Found on the sharps or flats, and half a space over the top line, where
                        // the second sharp stands; not two spaces over it, not on the clef.
                        Assert.Same(staffBar.Bar, view.KeySignatureAt(on));
                        Assert.Same(staffBar.Bar, view.KeySignatureAt(new Point(on.X, lines.Y - space / 2)));
                        Assert.Null(view.KeySignatureAt(new Point(on.X, lines.Y - 2 * space)));
                        Assert.Null(view.KeySignatureAt(new Point(lines.X + place.X - 6, on.Y)));

                        Assert.True(Press(view, on));
                        Assert.Equal(name, view.ShownKeyName);
                        Assert.Equal(lines.Y - 3 * space, view.ShownKeyNamePlace.Bottom, 1);
                        Picture(view, "key-name-" + name.Replace(' ', '-') + ".png");
                        Release(view);
                        Assert.Null(view.ShownKeyName);
                        Assert.Null(Held(view));
                    }

                    // A bar inside the line draws no signature: a press there is not taken.
                    if (system.Bars.Count > 1)
                    {
                        var second = system.Bars[1].Bars.First(b => b?.Bar != null);
                        Assert.Null(EngravedModeLetters.DrawnPlaceOf(second.Bar));
                    }
                });
            });
        }

        private static MelodyAsset Melody(int? final, int mode) => new()
        {
            Bars = System.Collections.Immutable.ImmutableArray<ChannelBar>.Empty,
            ResourceNameId = "key-signature-name-test",
            FinalisMidi = final,
            Mode = mode,
        };

        /// <summary>The name is read where the drawn signature is read: the marker, else the
        /// channel's melody, else the declared key when it has the sharps or flats drawn.</summary>
        [Fact]
        public void TheName_IsTheMarkersOwn_OrTheMelodysFinalAndMode()
        {
            var composition = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            Assert.Null(KeySignatureName.At(null, 1, 0));
            BarSignatureEditor.Apply(composition, 1, 1,
                new BarSignatureEdit(null, true, new KeySignature(2, -1, "Major"), null));   // the letter E, one flat
            Assert.Equal("E♭ Major", KeySignatureName.At(composition, 1, 0));
            Assert.Equal("E♭ Major", KeySignatureName.At(composition, 1, composition.Measures[2].StartTime));
            BarSignatureEditor.Apply(composition, 1, 3,
                new BarSignatureEdit(null, true, new KeySignature(6, "Minor"), null));
            Assert.Equal("E♭ Major", KeySignatureName.At(composition, 1, composition.Measures[1].StartTime));
            Assert.EndsWith(" Minor", KeySignatureName.At(composition, 1, composition.Measures[2].StartTime));

            Assert.Equal("G Dorian (authentic)", KeySignatureName.OfMelody(Melody(67, 1)));
            Assert.Equal("D Hypomixolydian (plagal)", KeySignatureName.OfMelody(Melody(62, 8)));
            Assert.Equal("A Aeolian (authentic)", KeySignatureName.OfMelody(Melody(57, 9)));
            Assert.Null(KeySignatureName.OfMelody(Melody(null, 1)));
        }
    }
}
