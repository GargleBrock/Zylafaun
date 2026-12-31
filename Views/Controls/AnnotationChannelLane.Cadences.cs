using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;
using Zylafaun.Services.Notation;
using Zylafaun.Views.Help;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// The cadence boxes (C50 sixth amendment, his order 2026-12-15: "in the metadata lane, in
    /// the piano roll: At each cadence's final events, place a small square box at the bottom of
    /// that lane, color-coded by cadence type. Clicking on the box should identify the cadence
    /// type by name"). Each is an outline, the tension bar drawn over it, and a click moves the
    /// roll's cursor to the event as well (seventh amendment, the same day).
    /// </summary>
    public partial class AnnotationChannelLane
    {
        internal const double CadenceBoxSize = 10;
        private const double CadenceOutline = 1.5;

        private IReadOnlyList<CompositionCadence> _drawnCadences = Array.Empty<CompositionCadence>();
        private CompositionChangeRelay? _cadenceRelay;
        private DispatcherTimer? _cadenceSettle;
        private Popup? _cadenceName;
        internal bool CadenceNameIsOpen => _cadenceName?.IsOpen == true;
        internal StackPanel? CadenceText => (_cadenceName?.Child as Border)?.Child as StackPanel;
        private double _cadencePxPerChronon;
        private double _cadenceLaneHeight;

        /// <summary>The unseen surface over each box that takes the pointer, by the box's onset.</summary>
        private readonly Dictionary<ulong, Border> _cadencePointerSurfaces = new();

        /// <summary>The box's colour, by the kind of cadence. The lane's light blue (the tension
        /// bars) and magenta (the cursor, a search's dead end) are left out.</summary>
        internal static Color CadenceColor(NoteCadenceRecord cadence) => cadence.Evaded
            ? Color.FromRgb(0xB4, 0x7C, 0xFF)                                                           // violet
            : cadence.Kind switch
            {
                NoteCadenceKind.LowestFromTheFifth => Color.FromRgb(0xFF, 0xD4, 0x2A),                  // yellow
                NoteCadenceKind.LowestStepsDownAWholeTone => Color.FromRgb(0x2E, 0xD5, 0x5B),           // green
                NoteCadenceKind.LowestFromTheFourth => Color.FromRgb(0x3D, 0x6B, 0xFF),                 // deep blue
                NoteCadenceKind.LowestStepsDownASemitone => Color.FromRgb(0xFF, 0x4B, 0x3A),            // red
                NoteCadenceKind.LowestRisesByStep => Color.FromRgb(0xFF, 0x95, 0x2B),                   // orange
                NoteCadenceKind.LowestByAnotherWay => Color.FromRgb(0xF2, 0xF2, 0xF2),                  // white
                NoteCadenceKind.Occursus or NoteCadenceKind.Clausula => Color.FromRgb(0xFF, 0x9A, 0xC2), // pink
                NoteCadenceKind.HalfCadence => Color.FromRgb(0x00, 0xB8, 0xA0),                         // teal
                _ => Color.FromRgb(0x8A, 0x8A, 0x8A),                                                   // gray
            };

        private void DrawCadenceBoxes(double pxPerChronon, double height)
        {
            CloseCadenceName();
            _cadencePointerSurfaces.Clear();
            _cadencePxPerChronon = pxPerChronon;
            _cadenceLaneHeight = height;
            _drawnCadences = CompositionCadences.Read(Composition);
            foreach (var cadence in _drawnCadences)
            {
                // Drawn before the tension bars, so the bar of the same onset stands over it.
                PlaceCadenceSquare(new Border
                {
                    BorderBrush = new SolidColorBrush(CadenceColor(cadence.Cadence)),
                    BorderThickness = new Thickness(CadenceOutline),
                    SnapsToDevicePixels = true,
                    IsHitTestVisible = false,
                    Tag = cadence,
                }, cadence);

                // The bar runs through the middle of the box: the pointer is taken above both.
                var surface = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand };
                Panel.SetZIndex(surface, 10);
                // The press is kept from the lane; the name opens on the release, so the same
                // click does not close it.
                surface.MouseLeftButtonDown += (_, e) => e.Handled = true;
                surface.MouseLeftButtonUp += (_, e) => { OnCadenceClicked(cadence); e.Handled = true; };
                PlaceCadenceSquare(surface, cadence);
                _cadencePointerSurfaces[cadence.Arrival] = surface;
            }
        }

        private void PlaceCadenceSquare(Border square, CompositionCadence cadence)
        {
            var at = CadenceBoxPlace(cadence);
            square.Width = at.Width;
            square.Height = at.Height;
            Canvas.SetLeft(square, at.Left);
            Canvas.SetTop(square, at.Top);
            _plotCanvas.Children.Add(square);
        }

        /// <summary>The box's place in the lane: centred on the onset, inside the lower edge.</summary>
        private Rect CadenceBoxPlace(CompositionCadence cadence) => new(
            cadence.Arrival * _cadencePxPerChronon - CadenceBoxSize / 2, _cadenceLaneHeight - CadenceBoxSize - 2,
            CadenceBoxSize, CadenceBoxSize);

        /// <summary>The roll's cursor goes to the cadence's final event, as it does on a click on a
        /// note there; the name opens once a scroll that brings the cursor clear of the window's
        /// edge is done.</summary>
        private void OnCadenceClicked(CompositionCadence cadence)
        {
            DependencyObject? at = this;
            while (at != null && at is not PianoRollView) at = VisualTreeHelper.GetParent(at);
            (at as PianoRollView)?.SeekToTicks(cadence.Arrival);
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { if (IsLoaded) ShowCadenceName(cadence); }));
        }

        /// <summary>The name of the cadence and the lines under it, above its box, until the next click elsewhere.</summary>
        internal Popup ShowCadenceName(CompositionCadence cadence)
        {
            CloseCadenceName();
            var lines = new StackPanel();
            var linked = new HashSet<string>();
            foreach (string line in EventPropertiesDialog.CadenceLines(cadence))
                lines.Children.Add(InformationCard.Line(line, title: lines.Children.Count == 0, linked,
                    slug => OpenGlossaryBeside(lines, slug)));
            // C50 ninth amendment: the two beats before the cadence's chord, the chord, and the beat after it.
            foreach (var (heading, text) in CadencePassageWords.Lines(Composition, cadence))
            {
                var told = InformationCard.Line(text, title: false, linked, slug => OpenGlossaryBeside(lines, slug));
                if (heading) { told.FontWeight = FontWeights.Bold; told.Margin = new Thickness(0, 7, 0, 0); }
                else told.Margin = new Thickness(12, 0, 0, 0);
                lines.Children.Add(told);
            }
            // The help card's look (D567 second amendment), the box's colour a thin line round it.
            // The plate stands 4 above the box, its left edge on the box's.
            _cadenceName = new Popup
            {
                Child = InformationCard.Frame(lines, CadenceColor(cadence.Cadence)),
                PlacementTarget = _plotCanvas,
                PlacementRectangle = CadenceBoxPlace(cadence),
                Placement = PlacementMode.Top,
                VerticalOffset = InformationCard.ShadowRoom - 4,
                HorizontalOffset = -InformationCard.ShadowRoom,
                StaysOpen = false,
                AllowsTransparency = true,
            };
            _cadenceName.IsOpen = true;
            return _cadenceName;
        }

        /// <summary>Opens the entry in the Glossary window, beside the cadence's text.</summary>
        private void OpenGlossaryBeside(FrameworkElement text, string slug)
        {
            if (Window.GetWindow(this) is not { } window) return;
            var place = new Rect(window.Left, window.Top, window.ActualWidth, window.ActualHeight);
            if (PresentationSource.FromVisual(text)?.CompositionTarget is { } target)
                place = new Rect(target.TransformFromDevice.Transform(text.PointToScreen(new Point(0, 0))),
                    target.TransformFromDevice.Transform(text.PointToScreen(new Point(text.ActualWidth, text.ActualHeight))));
            GlossaryWindow.ShowLinkedEntry(slug, window, place);
        }

        private void CloseCadenceName()
        {
            if (_cadenceName != null) _cadenceName.IsOpen = false;
            _cadenceName = null;
        }

        // ── The boxes follow the notes ──

        private void HookCadenceNotes()
        {
            UnhookCadenceNotes();
            if (!IsLoaded || _responsorialSectionsOverride != null || Composition is not { } composition) return;
            _cadenceRelay = new CompositionChangeRelay(composition.Measures, composition);
            _cadenceRelay.ContentChanged += (_, _) =>
            {
                _cadenceSettle ??= NewCadenceSettle();
                _cadenceSettle.Stop();
                _cadenceSettle.Start();
            };
        }

        private void UnhookCadenceNotes()
        {
            _cadenceSettle?.Stop();
            _cadenceRelay?.Dispose();
            _cadenceRelay = null;
            CloseCadenceName();
        }

        /// <summary>A burst of edits is read once, when it has settled, and the lane drawn again
        /// only where a cadence has moved, come or gone.</summary>
        private DispatcherTimer NewCadenceSettle()
        {
            var timer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = System.TimeSpan.FromMilliseconds(200) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                if (!CompositionCadences.Read(Composition).SequenceEqual(_drawnCadences)) RenderContent();
            };
            return timer;
        }
    }
}
