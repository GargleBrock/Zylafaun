using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Animates a Grid <see cref="RowDefinition.Height"/> between two pixel values.
    /// WPF ships no GridLength animation; this one interpolates pixel units only.
    /// From/To are dependency properties because BeginAnimation freezes the timeline —
    /// plain CLR properties would be lost in the freeze-time clone.
    /// </summary>
    public class GridLengthAnimation : AnimationTimeline
    {
        public static readonly DependencyProperty FromProperty = DependencyProperty.Register(
            nameof(From), typeof(double), typeof(GridLengthAnimation), new PropertyMetadata(0.0));
        public double From { get => (double)GetValue(FromProperty); set => SetValue(FromProperty, value); }

        public static readonly DependencyProperty ToProperty = DependencyProperty.Register(
            nameof(To), typeof(double), typeof(GridLengthAnimation), new PropertyMetadata(0.0));
        public double To { get => (double)GetValue(ToProperty); set => SetValue(ToProperty, value); }

        public static readonly DependencyProperty EasingProperty = DependencyProperty.Register(
            nameof(Easing), typeof(IEasingFunction), typeof(GridLengthAnimation), new PropertyMetadata(null));
        public IEasingFunction? Easing { get => (IEasingFunction?)GetValue(EasingProperty); set => SetValue(EasingProperty, value); }

        public override Type TargetPropertyType => typeof(GridLength);

        protected override Freezable CreateInstanceCore() => new GridLengthAnimation();

        public override object GetCurrentValue(object defaultOriginValue, object defaultDestinationValue, AnimationClock animationClock)
        {
            double progress = animationClock.CurrentProgress ?? 0.0;
            if (Easing != null) progress = Easing.Ease(progress);
            return new GridLength(Math.Max(0.0, From + (To - From) * progress), GridUnitType.Pixel);
        }
    }

    /// <summary>
    /// Rolls a channel lane's content row open or closed over a fixed duration, so the
    /// lane visibly travels to its new position instead of snapping (user request
    /// 2026-07-20). While the row is smaller than its content, WPF's layout clip hides
    /// the excess; the lanes' content elements are top-anchored so the footer bar
    /// appears to sweep over stationary content. The chevron twirl in the
    /// HeaderOpenCloseToggle style is delayed by this same duration so it turns only
    /// after the bar has settled.
    /// </summary>
    public static class LaneRoll
    {
        // The roll time is a function of the height being rolled (user request
        // 2026-07-20): a lane of typical height (56px content) rolls in MinDuration,
        // the time grows linearly with height, and tops out at MaxDuration so even the
        // full piano-roll canvas never takes longer than 0.4s. The two anchor heights
        // are session choices, not rulings. The chevron delay in
        // Styles/ButtonStyles.xaml (HeaderOpenCloseToggle, BeginTime) equals
        // MaxDuration — the latest any roll can finish.
        public static readonly TimeSpan MinDuration = TimeSpan.FromMilliseconds(250);
        public static readonly TimeSpan MaxDuration = TimeSpan.FromMilliseconds(400);
        private const double MinDurationHeightPx = 56.0;
        private const double MaxDurationHeightPx = 600.0;

        /// <summary>The roll time for content of the given pixel height: MinDuration at
        /// or below 56px, MaxDuration at or above 600px, linear between.</summary>
        public static TimeSpan DurationFor(double heightPx)
        {
            double t = (heightPx - MinDurationHeightPx) / (MaxDurationHeightPx - MinDurationHeightPx);
            t = Math.Max(0.0, Math.Min(1.0, t));
            double ms = MinDuration.TotalMilliseconds
                        + (MaxDuration.TotalMilliseconds - MinDuration.TotalMilliseconds) * t;
            return TimeSpan.FromMilliseconds(ms);
        }

        private static GridLengthAnimation Make(double from, double to) => new()
        {
            From = from,
            To = to,
            Easing = new QuadraticEase { EasingMode = EasingMode.EaseOut },
            Duration = new Duration(DurationFor(Math.Max(from, to)))
        };

        /// <summary>Rolls the row from its current height to 0, then runs
        /// <paramref name="collapse"/> — the lane's original instant-collapse logic.</summary>
        public static void Close(RowDefinition row, Action collapse)
        {
            double from = row.ActualHeight;
            if (from < 0.5) { collapse(); return; }
            var animation = Make(from, 0.0);
            animation.Completed += (_, __) =>
            {
                row.BeginAnimation(RowDefinition.HeightProperty, null);
                collapse();
            };
            row.BeginAnimation(RowDefinition.HeightProperty, animation);
        }

        /// <summary>Rolls the row from 0 up to <paramref name="targetHeight"/>. The
        /// caller restores content and the row's base height first; when the roll
        /// completes the animation is removed and the base height takes over.</summary>
        public static void Open(RowDefinition row, double targetHeight)
        {
            if (targetHeight < 0.5) return;
            var animation = Make(0.0, targetHeight);
            animation.Completed += (_, __) => row.BeginAnimation(RowDefinition.HeightProperty, null);
            row.BeginAnimation(RowDefinition.HeightProperty, animation);
        }
    }
}
