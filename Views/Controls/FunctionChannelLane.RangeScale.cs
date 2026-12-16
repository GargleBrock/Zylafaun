using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Zylafaun.Models.Curves;

namespace Zylafaun.Views.Controls
{
    // D520 (his order 2026-11-16): the range scale of a function lane — one number, −1 to +1,
    // that squeezes every value on the lane toward the control points' average (D520 fourth
    // amendment; the dimension minimum before it) or spreads them
    // across the whole dimension, the control points' set values untouched. The arithmetic is
    // the curve's (IRangeScaledCurve); this file holds the lane's side of it: drawing by shown
    // values, turning a drag on the drawn line back into set values, and the vertical slider
    // an Alt+click opens.
    public partial class FunctionChannelLane
    {
        private IRangeScaledCurve? Scaled => Curve as IRangeScaledCurve;

        /// <summary>The height a set value is drawn at under the lane's present range scale.</summary>
        private double Shown(double setValue) =>
            Scaled is { } scaled ? scaled.ShownValue(setValue) : Math.Clamp(setValue, 0, 1);

        // The range scale's gain and offset as they stood when the gesture in hand began. A
        // drag is turned back into set values by these and not by the live ones: above 0 the
        // live ones follow the lowest and highest set values, which the drag itself may move.
        private double _editGain = 1.0;
        private double _editOffset;

        private void CaptureRangeMapForEdit()
        {
            _editGain = Scaled?.RangeGain ?? 1.0;
            _editOffset = Scaled?.RangeOffset ?? 0.0;
        }

        /// <summary>
        /// A distance dragged on the drawn line, as a distance in set values. At range scale
        /// −1 every value is drawn on the points' average and no height can be read back:
        /// the drag then changes no height.
        /// </summary>
        private double SetDeltaFromShown(double shownDelta) => _editGain > 1e-6 ? shownDelta / _editGain : 0.0;

        /// <summary>The set value that is drawn at <paramref name="shown"/>; <paramref name="fallback"/> at range scale −1.</summary>
        private double SetValueFromShown(double shown, double fallback) =>
            _editGain > 1e-6 ? Math.Clamp((shown - _editOffset) / _editGain, 0, 1) : fallback;

        // ---- the slider ----

        private Popup? _rangeScalePopup;

        /// <summary>The slider's border colour for a range scale: hue 0 at −1, 116 at 0, 273 at
        /// +1, in a straight line between; saturation 98 and brightness 75 throughout.</summary>
        internal static Color RangeScaleBorderColor(double rangeScale)
        {
            double m = Math.Clamp(rangeScale, -1.0, 1.0);
            double hue = m <= 0 ? 116.0 * (1.0 + m) : 116.0 + (273.0 - 116.0) * m;
            return ColorFromHsb(hue, 0.98, 0.75);
        }

        internal static Color ColorFromHsb(double hueDegrees, double saturation, double brightness)
        {
            double h = ((hueDegrees % 360.0) + 360.0) % 360.0 / 60.0;
            double c = brightness * saturation;
            double x = c * (1.0 - Math.Abs(h % 2.0 - 1.0));
            double m = brightness - c;
            (double r, double g, double b) = (int)Math.Floor(h) switch
            {
                0 => (c, x, 0.0),
                1 => (x, c, 0.0),
                2 => (0.0, c, x),
                3 => (0.0, x, c),
                4 => (x, 0.0, c),
                _ => (c, 0.0, x),
            };
            static byte B(double v) => (byte)Math.Round(Math.Clamp(v, 0, 1) * 255.0);
            return Color.FromRgb(B(r + m), B(g + m), B(b + m));
        }

        /// <summary>
        /// Opens the range-scale slider at the pointer (Alt+click on the lane). The whole stay
        /// of the slider on screen is one undo step, recorded when it closes.
        /// </summary>
        private void OpenRangeScaleSlider()
        {
            if (Scaled is not { } scaled) { LogLane("This lane's line has no range scale."); return; }
            if (_rangeScalePopup is { IsOpen: true }) return;

            var slider = new ZySlider
            {
                Minimum = -1.0,
                Maximum = 1.0,
                Value = scaled.RangeScale,
                Width = 180,
                SmallChange = 0.01,
                LargeChange = 0.1,
                IsMoveToPointEnabled = true,
                // The house slider is horizontal; turned a quarter turn its low end is at the bottom.
                LayoutTransform = new RotateTransform(-90),
                // D520 seventh amendment: the mark where it opened, and the pull onto it.
                ReferenceValue = scaled.RangeScale,
                ReferenceSnapDistance = SliderPurposeGlyph.ReferenceSnapDistance,
            };
            var border = new Border
            {
                BorderThickness = new Thickness(2),
                BorderBrush = new SolidColorBrush(RangeScaleBorderColor(scaled.RangeScale)),
                Background = (Brush?)TryFindResource("ZyWndBackground") ?? Brushes.Black,
                Padding = new Thickness(6),
                // D520 sixth amendment: Δ at the top names the range-scale slider.
                Child = SliderPurposeGlyph.Over(slider, SliderPurposeGlyph.RangeScale, Brushes.White,
                    SliderPurposeGlyph.LaneRangeScaleTitle, SliderPurposeGlyph.LaneRangeScaleText, "function-lane-range-scale-slider"),
                SnapsToDevicePixels = true,
            };
            slider.ValueChanged += (_, e) =>
            {
                // Within two hundredths of the middle the slider rests on 0, the set values.
                double v = Math.Abs(e.NewValue) < 0.02 ? 0.0 : e.NewValue;
                if (Curve is IRangeScaledCurve live) live.RangeScale = v;
                border.BorderBrush = new SolidColorBrush(RangeScaleBorderColor(v));
            };

            var popup = new Popup
            {
                Child = border,
                Placement = PlacementMode.MousePoint,
                StaysOpen = false,
                AllowsTransparency = false,
                PlacementTarget = this,
            };
            popup.Closed += (_, _) =>
            {
                CommitCurveEdit();
                if (ReferenceEquals(_rangeScalePopup, popup)) _rangeScalePopup = null;
            };
            _rangeScalePopup = popup;
            BeginCurveEdit("Change the lane's range scale");
            popup.IsOpen = true;
        }

        // ---- D520 first amendment: the move-all slider (Shift+click) ----
        //
        // His words 2026-11-16: "for velocity and for all the others, we're going to shift that
        // from an alt-click to a shift-click because all of them will want [a] move all the
        // points together slider. Alt clicks will bring up the new dynamic range slider." The
        // Velocity / Aftertouch lane has had such a slider per voice since D284; this is the
        // same thing for a lane that holds a line: every control point's set value moves up or
        // down by one amount, measured from where the points stood when the slider opened.

        private Popup? _moveAllPopup;

        /// <summary>
        /// Opens the move-all slider at the pointer. Moving it adds one distance to every
        /// control point's set value as it stood at the opening, so the line moves up or down
        /// whole and its shape never changes. D520 fourth amendment (his words 2026-11-17: "the
        /// shift-click slider is supposed to displace everything equally, so that when it
        /// starts out, the highest point, when it reaches the top, that's it ... when moving
        /// down, it can only shift the curve vertically. It cannot change its shape"): the
        /// slider's top is the place where the highest point reaches the top of the lane, its
        /// bottom the place where the lowest point reaches the bottom; before, the slider ran
        /// the lane's whole height and each point stopped at an edge on its own, flattening the
        /// line. It opens where the points stand. Sliding back to the opening place restores
        /// the starting values exactly. One undo step for the slider's stay.
        /// </summary>
        private void OpenMoveAllSlider()
        {
            if (Curve is not IEditablePiecewiseMeteredCurve edit || Curve.Anchors.Count == 0) return;
            if (_moveAllPopup is { IsOpen: true }) return;

            var baseline = new double[Curve.Anchors.Count];
            double lowest = 1.0, highest = 0.0;
            for (int i = 0; i < baseline.Length; i++)
            {
                baseline[i] = Curve.Anchors[i].Y;
                lowest = Math.Min(lowest, baseline[i]);
                highest = Math.Max(highest, baseline[i]);
            }
            // The slider's value is the distance moved: from −lowest (the lowest point on the
            // bottom) to 1 − highest (the highest point on the top).
            const double openValue = 0.0;
            double down = -Math.Max(0.0, lowest), up = Math.Max(0.0, 1.0 - highest);

            var slider = new ZySlider
            {
                Minimum = down,
                Maximum = up,
                Value = openValue,
                Width = 180,
                SmallChange = 0.005,
                LargeChange = 0.05,
                IsMoveToPointEnabled = false,
                LayoutTransform = new RotateTransform(-90),
                // D520 seventh amendment: the mark where it opened, and the pull onto it.
                ReferenceValue = openValue,
                ReferenceSnapDistance = SliderPurposeGlyph.ReferenceSnapDistance,
            };
            var border = new Border
            {
                BorderThickness = new Thickness(2),
                BorderBrush = (Brush?)TryFindResource("ZyPassiveOutline") ?? Brushes.Gray,
                Background = (Brush?)TryFindResource("ZyWndBackground") ?? Brushes.Black,
                Padding = new Thickness(6),
                // D520 sixth amendment: ↕ at the top names the level slider.
                Child = SliderPurposeGlyph.Over(slider, SliderPurposeGlyph.Level, Brushes.White,
                    SliderPurposeGlyph.LaneLevelTitle, SliderPurposeGlyph.LaneLevelText, "function-lane-level-slider"),
                SnapsToDevicePixels = true,
            };
            slider.ValueChanged += (_, e) =>
            {
                if (Curve is not IEditablePiecewiseMeteredCurve live || live.Anchors.Count != baseline.Length) return;
                double delta = Math.Clamp(e.NewValue - openValue, down, up);
                try
                {
                    _suppressCurveChangeRedraw = true;
                    for (int i = 0; i < baseline.Length; i++)
                    {
                        var a = live.Anchors[i];
                        live.SetAnchor(i, new MeteredAnchor(a.Position, baseline[i] + delta, a.In, a.Out));
                    }
                }
                finally { _suppressCurveChangeRedraw = false; }
                Redraw();
                UpdateValueDisplay();
            };

            var popup = new Popup
            {
                Child = border,
                Placement = PlacementMode.MousePoint,
                StaysOpen = false,
                AllowsTransparency = false,
                PlacementTarget = this,
            };
            popup.Closed += (_, _) =>
            {
                CommitCurveEdit();
                if (ReferenceEquals(_moveAllPopup, popup)) _moveAllPopup = null;
            };
            _moveAllPopup = popup;
            BeginCurveEdit("Move every control point of the lane");
            popup.IsOpen = true;
        }
    }
}
