using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Views.Controls;

namespace Zylafaun.Views
{
    /// <summary>
    /// D617 (his order 2026-12-31: "The default number of measures displayed on the screen should
    /// be set to 10."): a piece or an asset opened in the roll is shown ten measures across the
    /// roll's visible width, until the zoom is changed by hand.
    /// </summary>
    public partial class PianoRollView
    {
        /// <summary>How many measures stand across the roll when a piece or an asset opens.</summary>
        internal const int DefaultMeasuresAcross = 10;

        // The scale the default last gave. While the zoom still stands there the default is in
        // force and follows the roll's width; any other zoom (W with the wheel or a click) ends it.
        private double? _defaultScaleSet;
        private bool _defaultZoomWanted;

        // The piece or asset the zoom belongs to, and the zoom each earlier one was left at.
        private object? _zoomMaterial;
        private string? _zoomMaterialName;
        private readonly ConditionalWeakTable<object, ZoomLeft> _zoomOfMaterial = new();
        private sealed record ZoomLeft(double Scale, bool Default);

        private DispatcherTimer? _defaultZoomTimer;

        private bool DefaultZoomInForce =>
            _defaultZoomWanted || (_defaultScaleSet is { } set && Math.Abs(_horizontalScale - set) < 1e-9);

        /// <summary>
        /// Before the roll is drawn: a piece or asset not shown before takes the default zoom; one
        /// shown before gets back the zoom it was left at; one made again under the name of the
        /// one on show (a chant drawn again by its studio) keeps the zoom that stands.
        /// </summary>
        private void SetZoomForMaterial()
        {
            object? material = IsWorkspaceTimelineActive ? VM?.InputWorkspace : _composition;
            if (!ReferenceEquals(material, _zoomMaterial))
            {
                if (_zoomMaterial != null)
                    _zoomOfMaterial.AddOrUpdate(_zoomMaterial, new ZoomLeft(_horizontalScale, DefaultZoomInForce));

                string? name = material == null ? null
                    : IsWorkspaceTimelineActive ? VM?.ActiveAssetNameId is { Length: > 0 } asset ? "asset " + asset : null
                    : _composition!.Title is { Length: > 0 } title && title != Composition.DefaultTitle ? "piece " + title : null;
                if (material != null)
                {
                    if (_zoomOfMaterial.TryGetValue(material, out var left))
                        (_horizontalScale, _defaultZoomWanted) = (left.Scale, left.Default);   // the default is fitted to the width there is now
                    else if (name == null || name != _zoomMaterialName)
                        _defaultZoomWanted = true;
                    _zoomMaterialName = name;
                }
                _zoomMaterial = material;
            }
            if (_defaultZoomWanted) TakeDefaultScale();
        }

        /// <summary>Sets the scale of the default zoom while it is in force and the roll has a width; true when the scale changed.</summary>
        private bool TakeDefaultScale()
        {
            if (!DefaultZoomInForce || TimelineScrollViewer is not { ViewportWidth: > 0 } scroller) return false;
            var lane = DeepHost == null ? null : FindVisualChildren<NoteChannelLane>(DeepHost).FirstOrDefault();
            double before = lane?.NotesCanvas is { } canvas ? Math.Max(0, OriginInView(canvas) + scroller.HorizontalOffset) : 0;
            double scale = MeasureSteps.ScaleShowing(GetActiveMeasures(), DefaultMeasuresAcross,
                scroller.ViewportWidth - before, PixelsPerChrononAt(1.0));
            if (scale <= 0) return false;

            scale = Math.Clamp(scale, MinScaleHorizontal, MaxScale);
            bool changed = Math.Abs(scale - _horizontalScale) > 1e-9;
            _horizontalScale = scale;
            _defaultScaleSet = scale;
            _defaultZoomWanted = false;
            return changed;
        }

        /// <summary>How far from the left of the roll's visible area a lane's time 0 stands.</summary>
        private double OriginInView(FrameworkElement notesCanvas)
        {
            try { return notesCanvas.TranslatePoint(new Point(0, 0), TimelineScrollViewer).X; }
            catch { return -(TimelineScrollViewer?.HorizontalOffset ?? 0); }
        }

        /// <summary>
        /// The roll became wider or narrower while the default zoom stands: once the width has
        /// come to rest the ten measures are fitted to it again, the left edge staying where it is.
        /// </summary>
        private void RefitDefaultZoomToWidth()
        {
            if (!DefaultZoomInForce || GetActiveMeasures() is not { Count: > 0 }) return;
            if (_defaultZoomTimer == null)
            {
                _defaultZoomTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = System.TimeSpan.FromMilliseconds(150) };
                _defaultZoomTimer.Tick += (_, _) =>
                {
                    _defaultZoomTimer.Stop();
                    double perChronon = PixelsPerChrononAt(_horizontalScale);
                    var lane = DeepHost == null ? null : FindVisualChildren<NoteChannelLane>(DeepHost).FirstOrDefault();
                    double origin = lane?.NotesCanvas is { } canvas ? OriginInView(canvas) : 0;
                    if (!TakeDefaultScale()) return;
                    _zoomAnchor = (Math.Max(0, -origin) / perChronon, Math.Max(0, origin));
                    UpdateZoomDisplay();
                    ApplyHorizontalZoom();
                };
            }
            _defaultZoomTimer.Stop();
            _defaultZoomTimer.Start();
        }
    }
}
