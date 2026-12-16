using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// A narrow vertical dial control operated by hover + scroll wheel. Arrows
    /// brighten while the pointer is over the dial.
    /// </summary>
    public partial class ScrollWheelThumbDial : UserControl
    {
        private static readonly SolidColorBrush ArrowDim = new(Color.FromRgb(0x0A, 0x85, 0x88));
        private static readonly SolidColorBrush ArrowBright = new(Color.FromRgb(0x02, 0xD1, 0xD4));

        static ScrollWheelThumbDial()
        {
            ArrowDim.Freeze();
            ArrowBright.Freeze();
        }

        public ScrollWheelThumbDial()
        {
            InitializeComponent();
        }

        #region Events

        /// <summary>
        /// Raised when this dial becomes active or inactive.
        /// </summary>
        public event EventHandler<bool>? IsActiveChanged;

        /// <summary>
        /// Raised when the value changes while active.
        /// </summary>
        public event EventHandler? ValueChangedWhileActive;

        #endregion

        #region Dependency Properties

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(
                nameof(Value),
                typeof(double),
                typeof(ScrollWheelThumbDial),
                new FrameworkPropertyMetadata(
                    0.0,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                    OnValueChanged,
                    CoerceValue));

        public double Value
        {
            get => (double)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public static readonly DependencyProperty MinimumProperty =
            DependencyProperty.Register(
                nameof(Minimum),
                typeof(double),
                typeof(ScrollWheelThumbDial),
                new PropertyMetadata(-100.0, OnRangeChanged));

        public double Minimum
        {
            get => (double)GetValue(MinimumProperty);
            set => SetValue(MinimumProperty, value);
        }

        public static readonly DependencyProperty MaximumProperty =
            DependencyProperty.Register(
                nameof(Maximum),
                typeof(double),
                typeof(ScrollWheelThumbDial),
                new PropertyMetadata(100.0, OnRangeChanged));

        public double Maximum
        {
            get => (double)GetValue(MaximumProperty);
            set => SetValue(MaximumProperty, value);
        }

        public static readonly DependencyProperty StepProperty =
            DependencyProperty.Register(
                nameof(Step),
                typeof(double),
                typeof(ScrollWheelThumbDial),
                new PropertyMetadata(1.0));

        public double Step
        {
            get => (double)GetValue(StepProperty);
            set => SetValue(StepProperty, value);
        }

        public static readonly DependencyProperty LabelProperty =
            DependencyProperty.Register(
                nameof(Label),
                typeof(string),
                typeof(ScrollWheelThumbDial),
                new PropertyMetadata(string.Empty));

        public string Label
        {
            get => (string)GetValue(LabelProperty);
            set => SetValue(LabelProperty, value);
        }

        public static readonly DependencyProperty UseIntegerDisplayProperty =
            DependencyProperty.Register(
                nameof(UseIntegerDisplay),
                typeof(bool),
                typeof(ScrollWheelThumbDial),
                new PropertyMetadata(false, OnDisplayFormatChanged));

        public bool UseIntegerDisplay
        {
            get => (bool)GetValue(UseIntegerDisplayProperty);
            set => SetValue(UseIntegerDisplayProperty, value);
        }

        public static readonly DependencyProperty DecimalPlacesProperty =
            DependencyProperty.Register(
                nameof(DecimalPlaces),
                typeof(int),
                typeof(ScrollWheelThumbDial),
                new PropertyMetadata(2, OnDisplayFormatChanged));

        public int DecimalPlaces
        {
            get => (int)GetValue(DecimalPlacesProperty);
            set => SetValue(DecimalPlacesProperty, value);
        }

        public static readonly DependencyProperty IsActiveProperty =
            DependencyProperty.Register(
                nameof(IsActive),
                typeof(bool),
                typeof(ScrollWheelThumbDial),
                new PropertyMetadata(false, OnIsActiveChanged));

        public bool IsActive
        {
            get => (bool)GetValue(IsActiveProperty);
            set => SetValue(IsActiveProperty, value);
        }

        public static readonly DependencyProperty DisplayValueProperty =
            DependencyProperty.Register(
                nameof(DisplayValue),
                typeof(string),
                typeof(ScrollWheelThumbDial),
                new PropertyMetadata("0"));

        public string DisplayValue
        {
            get => (string)GetValue(DisplayValueProperty);
            private set => SetValue(DisplayValueProperty, value);
        }

        #endregion

        #region Property Changed Callbacks

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ScrollWheelThumbDial dial)
            {
                dial.UpdateDisplayValue();
                if (dial.IsActive)
                {
                    dial.ValueChangedWhileActive?.Invoke(dial, EventArgs.Empty);
                }
            }
        }

        private static object CoerceValue(DependencyObject d, object baseValue)
        {
            if (d is ScrollWheelThumbDial dial && baseValue is double value)
            {
                return Math.Clamp(value, dial.Minimum, dial.Maximum);
            }
            return baseValue;
        }

        private static void OnRangeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ScrollWheelThumbDial dial)
            {
                dial.CoerceValue(ValueProperty);
                dial.UpdateDisplayValue();
            }
        }

        private static void OnDisplayFormatChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ScrollWheelThumbDial dial)
            {
                dial.UpdateDisplayValue();
            }
        }

        private static void OnIsActiveChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ScrollWheelThumbDial dial)
            {
                dial.UpdateArrowBrightness();
                dial.IsActiveChanged?.Invoke(dial, (bool)e.NewValue);
            }
        }

        private void UpdateArrowBrightness()
        {
            var brush = IsActive ? ArrowBright : ArrowDim;
            UpArrow.Foreground = brush;
            DownArrow.Foreground = brush;
        }

        private void UpdateDisplayValue()
        {
            if (UseIntegerDisplay)
            {
                DisplayValue = ((int)Math.Round(Value)).ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                string format = "F" + DecimalPlaces;
                DisplayValue = Value.ToString(format, CultureInfo.InvariantCulture);
            }
        }

        #endregion

        #region Mouse Interaction

        private void OnMouseEnter(object sender, MouseEventArgs e)
        {
            IsActive = true;
        }

        private void OnMouseLeave(object sender, MouseEventArgs e)
        {
            IsActive = false;
        }

        private void OnMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (!IsActive)
            {
                return;
            }

            double delta = e.Delta > 0 ? Step : -Step;
            double newValue = Value + delta;
            Value = Math.Clamp(newValue, Minimum, Maximum);
            e.Handled = true;
        }

        #endregion
    }
}
