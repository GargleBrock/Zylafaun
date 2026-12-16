using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// One impulse clock's rate control: a very large digit display of the clock's
    /// rate with a small knurled thumb wheel beside it (a margin apart, the wheel
    /// the same height as the digits). Turning the wheel rolls its knurls and steps
    /// the digit. A self-contained value control — <see cref="Rate"/> plus a
    /// <see cref="RateChanged"/> event — with no engine wiring yet.
    /// <para>Rate 0 is available on every clock and means SILENT: the clock is still
    /// here, and still holds its place and its display row, but strikes nothing. Its
    /// digit is dimmed so a silenced clock is legible at a glance across the row.</para>
    /// </summary>
    public partial class ImpulseClockRateControl : UserControl
    {
        // The digit's two conditions. A silent clock (rate 0) is dimmed to the passive
        // outline gray; a striking clock is at full brightness.
        private static readonly Brush StrikingDigitBrush = Frozen("#FFEEEEEE");
        private static readonly Brush SilentDigitBrush = Frozen("#FF5A5A5A"); // ZyPassiveOutline

        public ImpulseClockRateControl()
        {
            InitializeComponent();
            Minimum = 0;
            Wheel.ValueChanged += (_, _) =>
            {
                ShowRate();
                RateChanged?.Invoke(this, EventArgs.Empty);
            };
            ShowRate();
        }

        /// <summary>
        /// The clock's rate (period), 0 meaning silent. Drives the digit and the wheel
        /// together.
        /// </summary>
        public int Rate
        {
            get => Wheel.Value;
            set
            {
                Wheel.Value = value;
                ShowRate();
            }
        }

        /// <summary>True when this clock strikes at all — that is, when its rate is not 0.</summary>
        public bool Strikes => Wheel.Value >= 1;

        private void ShowRate()
        {
            RateText.Text = Wheel.Value.ToString();
            RateText.Foreground = Strikes ? StrikingDigitBrush : SilentDigitBrush;
        }

        private static Brush Frozen(string color)
        {
            var brush = (Brush)new BrushConverter().ConvertFromString(color)!;
            brush.Freeze();
            return brush;
        }

        public int Minimum
        {
            get => Wheel.Minimum;
            set => Wheel.Minimum = value;
        }

        public int Maximum
        {
            get => Wheel.Maximum;
            set => Wheel.Maximum = value;
        }

        public event EventHandler? RateChanged;
    }
}
