using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Notation;
using AtBar = AlphaTab.Model.Bar;
using AtBarBounds = AlphaTab.Rendering.Utils.BarBounds;
using AtBeat = AlphaTab.Model.Beat;

namespace Zylafaun.Views
{
    /// <summary>
    /// The left button held on a key signature. D408 tenth amendment (2026-12-12, his "When the
    /// left mouse button is held down while the mouse cursor is over the key signature, the
    /// accidentals for the key/mode show instead of the signature"): on a mode's letter, the
    /// sharps or flats of the mode's own signature stand in the letter's place (none where the
    /// mode stands on its own final) until the release. D408 eleventh amendment (the same day,
    /// his "when you hold down the left mouse button while you're over a mode symbol, or a
    /// regular sharp and flat tonal key signature, in either case, the name of the key signature
    /// appears several staff lines above the staff"): on either kind, the name of the key or
    /// mode stands above the staff until the release. A key that changes inside a measure (D399
    /// seventh amendment) answers the same way where it is drawn. Nothing in the score is changed
    /// and the selection is left as it is.
    /// </summary>
    public partial class NotationView
    {
        /// <summary>How far above the staff's top line the name's foot stands, in staff spaces.</summary>
        internal const double KeyNameAboveStaffSpaces = 3.0;

        /// <summary>The bar whose key signature is held, while the button is down.</summary>
        private AtBar? _heldSignatureBar;

        /// <summary>The beat the held signature stands before, for one drawn inside a measure.</summary>
        private AtBeat? _heldSignatureBeat;

        /// <summary>The name now shown above a staff, or null (tests read it).</summary>
        internal string? ShownKeyName { get; private set; }

        /// <summary>Where the name now shown stands, in the score's coordinates (tests read it).</summary>
        internal Rect ShownKeyNamePlace { get; private set; } = Rect.Empty;

        /// <summary>The bar whose key signature, a mode's letter or sharps or flats, stands under
        /// the point; null elsewhere.</summary>
        internal AtBar? KeySignatureAt(Point at) => TryKeySignatureAt(at, out var staffBar, out _, out _) ? staffBar.Bar : null;

        // The point lies between the left and right edges of the signature's room, and on the
        // staff's lines: two pixels round them for a mode's letter, which stands inside the
        // staff; one space round them for sharps or flats, which reach past the top line.
        // A signature drawn inside the measure comes with the beat it stands before.
        private bool TryKeySignatureAt(Point at, out AtBarBounds staffBar, out EngravedModeLetters.DrawnPlace place, out AtBeat? before)
        {
            place = null!;
            before = null;
            if (!TryStaffAt(at, reach: null, out staffBar, out _, out _) || staffBar.Bar is not { } bar) return false;
            var lines = staffBar.VisualBounds;
            bool On(EngravedModeLetters.DrawnPlace drawn, bool letter)
            {
                double reach = letter ? 2.0 : lines.H / 4.0;
                double left = lines.X + drawn.X;
                return at.Y >= lines.Y - reach && at.Y <= lines.Y + lines.H + reach && at.X >= left && at.X <= left + drawn.Width;
            }

            if (EngravedModeLetters.DrawnPlaceOf(bar) is { } atStart && On(atStart, EngravedModeLetters.MarkOf(bar) != null))
            {
                place = atStart;
                return true;
            }
            foreach (var (beat, change) in EngravedKeyChanges.In(bar))
            {
                if (change.Width <= 0 || staffBar.Beats?.FirstOrDefault(b => ReferenceEquals(b?.Beat, beat)) is not { } bounds) continue;
                // The signature stands first before its beat, after the room left of it.
                var inside = new EngravedModeLetters.DrawnPlace(bounds.RealBounds.X + change.Lead - lines.X, change.Width);
                if (!On(inside, change.Mark != null)) continue;
                place = inside;
                before = beat;
                return true;
            }
            return false;
        }

        /// <summary>A press on a key signature: its name shows until the release, and a mode's
        /// letter gives way to its accidentals. False when the point is on no signature.</summary>
        private bool BeginSignatureHoldAt(Point at)
        {
            if (!TryKeySignatureAt(at, out var staffBar, out var place, out var before)) return false;
            EndSignatureHold();
            var bar = staffBar.Bar;
            _heldSignatureBar = bar;
            _heldSignatureBeat = before;
            if (before != null || EngravedModeLetters.MarkOf(bar) != null) NotationHost.ShowModeAccidentals(bar, show: true, before);
            ulong offset = before == null ? 0 : EngravedKeyChanges.In(bar).First(c => ReferenceEquals(c.Beat, before)).Change.Offset;
            ShowKeyName(KeyNameOf(bar, offset), staffBar, place);
            if (!NotationHost.IsMouseCaptured) NotationHost.CaptureMouse();
            return true;
        }

        /// <summary>The button released, or the pointer taken away: the name goes, and a mode's
        /// letter stands again.</summary>
        private void EndSignatureHold()
        {
            if (_heldSignatureBar is not { } bar) return;
            var before = _heldSignatureBeat;
            _heldSignatureBar = null;
            _heldSignatureBeat = null;
            KeyNameOverlay.Children.Clear();
            ShownKeyName = null;
            ShownKeyNamePlace = Rect.Empty;
            if (before != null || EngravedModeLetters.MarkOf(bar) != null) NotationHost.ShowModeAccidentals(bar, show: false, before);
            if (NotationHost.IsMouseCaptured) NotationHost.ReleaseMouseCapture();
        }

        // The name of the key or mode a drawn bar's signature stands for: what is in force on its
        // staff's channel at the bar's start, or at the point inside it where the signature stands.
        private string? KeyNameOf(AtBar bar, ulong offset)
        {
            try
            {
                int staff = (int)bar.Staff.Track.Index;
                if (_vm is not { } vm || _channelsSnapshot is not { } channels || staff < 0 || staff >= channels.Count) return null;
                var measure = MeasureOfDrawnBar((int)bar.Index) ?? CourtesyMeasureOf((int)bar.Index);
                if (measure == null) return null;
                return vm.IsAssetMode && vm.InputWorkspace != null
                    ? KeySignatureName.ForAsset(vm.InputWorkspace.Measures, channels[staff], measure.StartTime + offset, vm.SourceAssetTemplate)
                    : KeySignatureName.At(vm.Composition, channels[staff], measure.StartTime + offset);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "Reading the key signature's name failed: " + ex.Message);
                return null;
            }
        }

        // On a page, the bar after its last one is drawn to show a signature that changes there
        // (D400): it stands for the next page's first measure.
        private Measure? CourtesyMeasureOf(int barIndex)
        {
            if (!_renderIsPage || _measuresSnapshot is not { } measures || _currentPage < 0 || _currentPage >= _pages.Count) return null;
            var page = _pages[_currentPage];
            return barIndex == page.EndMeasureExclusive - page.StartMeasure && page.EndMeasureExclusive < measures.Count
                ? measures[page.EndMeasureExclusive]
                : null;
        }

        // Draws the name over the score, its left edge at the signature's, its foot three spaces
        // above the staff's top line, on a plate of the score's own ground so that it reads over
        // whatever music is there. Where the view is scrolled so that the name would stand above
        // its top edge, it stands as far below the staff.
        private void ShowKeyName(string? name, AtBarBounds staffBar, EngravedModeLetters.DrawnPlace place)
        {
            KeyNameOverlay.Children.Clear();
            ShownKeyName = null;
            ShownKeyNamePlace = Rect.Empty;
            if (string.IsNullOrEmpty(name)) return;

            var lines = staffBar.VisualBounds;
            double space = lines.H / 4.0;
            var plate = new Border
            {
                Background = NotationGround.Background,
                Padding = new Thickness(4, 1, 4, 2),
                Child = new TextBlock
                {
                    Text = name,
                    Foreground = LaneNumberBrush(),
                    FontFamily = new FontFamily("Segoe UI"),
                    FontWeight = FontWeights.SemiBold,
                    FontSize = Math.Clamp(2.0 * space, 15.0, 30.0)
                }
            };
            plate.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var size = plate.DesiredSize;

            double left = lines.X + place.X - plate.Padding.Left;
            if (NotationHost.ActualWidth > 0) left = Math.Min(left, NotationHost.ActualWidth - size.Width);
            left = Math.Max(0, left);
            double top = lines.Y - KeyNameAboveStaffSpaces * space - size.Height;
            double viewTop = NotationScroll.VerticalOffset - ContentMargin;
            if (top < viewTop) top = lines.Y + lines.H + KeyNameAboveStaffSpaces * space;

            Canvas.SetLeft(plate, left);
            Canvas.SetTop(plate, top);
            KeyNameOverlay.Children.Add(plate);
            ShownKeyName = name;
            ShownKeyNamePlace = new Rect(new Point(left, top), size);
        }
    }
}
