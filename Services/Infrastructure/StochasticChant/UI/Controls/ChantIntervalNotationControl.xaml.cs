using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Custom control for displaying chant interval notation.
    /// Shows intervals as signed integers above their corresponding note names.
    /// </summary>
    public partial class ChantIntervalNotationControl : UserControl, INotifyPropertyChanged
    {
        #region Dependency Properties

        /// <summary>
        /// List of signed integer interval values.
        /// </summary>
        public static readonly DependencyProperty IntervalValuesProperty =
            DependencyProperty.Register(
                nameof(IntervalValues),
                typeof(IEnumerable<int>),
                typeof(ChantIntervalNotationControl),
                new PropertyMetadata(null, OnIntervalValuesChanged));

        /// <summary>
        /// Mode name to display.
        /// </summary>
        public static readonly DependencyProperty ModeNameProperty =
            DependencyProperty.Register(
                nameof(ModeName),
                typeof(string),
                typeof(ChantIntervalNotationControl),
                new PropertyMetadata(string.Empty));

        /// <summary>
        /// Root note name (e.g., "D", "E", "F").
        /// Reference pitch for interval calculation (~~Tonic~~).
        /// </summary>
        public static readonly DependencyProperty TonicNameProperty =
            DependencyProperty.Register(
                nameof(TonicName),
                typeof(string),
                typeof(ChantIntervalNotationControl),
                new PropertyMetadata("C", OnTonicNameChanged));

        /// <summary>
        /// Final note name (the root/ending note of the mode).
        /// Typically same as root for authentic modes.
        /// </summary>
        public static readonly DependencyProperty FinalNameProperty =
            DependencyProperty.Register(
                nameof(FinalName),
                typeof(string),
                typeof(ChantIntervalNotationControl),
                new PropertyMetadata("C"));

        #endregion

        #region Properties

        public IEnumerable<int>? IntervalValues
        {
            get => (IEnumerable<int>?)GetValue(IntervalValuesProperty);
            set => SetValue(IntervalValuesProperty, value);
        }

        public string ModeName
        {
            get => (string)GetValue(ModeNameProperty);
            set => SetValue(ModeNameProperty, value);
        }

        public string TonicName
        {
            get => (string)GetValue(TonicNameProperty);
            set => SetValue(TonicNameProperty, value);
        }

        public string FinalName
        {
            get => (string)GetValue(FinalNameProperty);
            set => SetValue(FinalNameProperty, value);
        }

        private ObservableCollection<IntervalDisplayItem> _intervals = new();
        public ObservableCollection<IntervalDisplayItem> Intervals
        {
            get => _intervals;
            private set => SetProperty(ref _intervals, value);
        }

        #endregion

        #region Constructor

        public ChantIntervalNotationControl()
        {
            InitializeComponent();
            DataContext = this;
        }

        #endregion

        #region Private Methods

        private static void OnIntervalValuesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ChantIntervalNotationControl control)
            {
                control.UpdateIntervals();
            }
        }

        private static void OnTonicNameChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ChantIntervalNotationControl control)
            {
                control.UpdateIntervals();
            }
        }

        private void UpdateIntervals()
        {
            var intervals = new ObservableCollection<IntervalDisplayItem>();

            if (IntervalValues != null)
            {
                foreach (var intervalValue in IntervalValues)
                {
                    var noteName = CalculateNoteName(intervalValue, TonicName);
                    intervals.Add(new IntervalDisplayItem
                    {
                        IntervalValue = FormatIntervalValue(intervalValue),
                        NoteName = noteName
                    });
                }
            }

            Intervals = intervals;
        }

        /// <summary>
        /// Format interval value with sign (+ for positive, - for negative, space for zero).
        /// </summary>
        private static string FormatIntervalValue(int value)
        {
            if (value > 0)
                return $"+{value}";
            else if (value < 0)
                return value.ToString();
            else
                return "0";
        }

        /// <summary>
        /// Calculate note name from interval relative to root.
        /// Uses diatonic scale degrees (C D E F G A B).
        /// </summary>
        private static string CalculateNoteName(int interval, string tonicName)
        {
            // Diatonic note names
            string[] noteNames = { "C", "D", "E", "F", "G", "A", "B" };

            // Find root index (~~tonic~~)
            int tonicIndex = 0;
            for (int i = 0; i < noteNames.Length; i++)
            {
                if (noteNames[i].Equals(tonicName, System.StringComparison.OrdinalIgnoreCase))
                {
                    tonicIndex = i;
                    break;
                }
            }

            // Calculate target note index (wrapping around the octave)
            int targetIndex = (tonicIndex + interval) % noteNames.Length;
            if (targetIndex < 0)
                targetIndex += noteNames.Length;

            // Determine octave offset for display
            // Integer division correctly handles octave boundaries:
            // -1 to -6 / 7 = 0 (same octave)
            // -7 to -13 / 7 = -1 (one octave down)
            // 7 to 13 / 7 = 1 (one octave up)
            int octaveOffset = (tonicIndex + interval) / noteNames.Length;

            // Return note name with optional octave indicator
            if (octaveOffset > 0)
                return $"{noteNames[targetIndex]}?{octaveOffset}";
            else if (octaveOffset < 0)
                return $"{noteNames[targetIndex]}?{-octaveOffset}";
            else
                return noteNames[targetIndex];
        }

        #endregion

        #region INotifyPropertyChanged

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
                return false;
            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        #endregion
    }

    /// <summary>
    /// Display item for a single interval (interval value + note name).
    /// </summary>
    public class IntervalDisplayItem
    {
        public string IntervalValue { get; set; } = string.Empty;
        public string NoteName { get; set; } = string.Empty;
    }
}
