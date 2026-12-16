using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.Models.Pitch;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Displays essential Idiom data in a compact read-only format.
    /// </summary>
    public partial class IdiomInfoDisplay : UserControl
    {
        private static readonly Brush ActiveTextBrush = new SolidColorBrush(Colors.White);
        private static readonly Brush InactiveTextBrush = new SolidColorBrush(Color.FromRgb(0x77, 0x77, 0x77));

        public IdiomInfoDisplay()
        {
            InitializeComponent();
            ClearDisplay();
        }

        /// <summary>
        /// Updates the display with Idiom data.
        /// </summary>
        /// <param name="idiom">The Idiom to display, or null to clear.</param>
        /// <param name="name">The Idiom's name.</param>
        /// <param name="order">The computed order (1=dominant).</param>
        /// <param name="isOriginLocked">Whether the origin is locked (constant).</param>
        /// <param name="isSequenceLocked">Whether the sequence is locked (constant).</param>
        /// <param name="attributesCount">Number of attributes.</param>
        /// <param name="originText">Origin display text (e.g., "C", "D").</param>
        /// <param name="sequenceText">Sequence in interval notation (e.g., "1 1 ½ 1 1 1 ½").</param>
        public void UpdateDisplay(
            Idiom? idiom,
            string name,
            int order,
            bool isOriginLocked,
            bool isSequenceLocked,
            int attributesCount,
            string originText,
            string sequenceText)
        {
            if (idiom is null)
            {
                ClearDisplay();
                return;
            }

            // Set all text to active (white)
            SetTextActive(true);

            // Name and Order
            NameValue.Text = string.IsNullOrWhiteSpace(name) ? "Unnamed" : name;
            OrderValue.Text = order.ToString();

            // Syntax
            SyntaxValue.Text = idiom.SystemKind.ToString();

            // Origin with lock icon - use the provided text
            OriginValue.Text = string.IsNullOrWhiteSpace(originText) ? "—" : originText;
            OriginLockIcon.Visibility = isOriginLocked ? Visibility.Visible : Visibility.Collapsed;

            // Sequence in interval notation (1 = whole step, ½ = half step)
            SequenceValue.Text = string.IsNullOrWhiteSpace(sequenceText) ? "—" : sequenceText;
            SequenceLockIcon.Visibility = isSequenceLocked ? Visibility.Visible : Visibility.Collapsed;

            // Attributes count
            AttributesCountValue.Text = attributesCount.ToString();
        }

        /// <summary>
        /// Clears the display to show empty/gray state.
        /// </summary>
        public void ClearDisplay()
        {
            SetTextActive(false);

            NameValue.Text = "—";
            OrderValue.Text = "—";
            SyntaxValue.Text = "—";
            OriginValue.Text = "—";
            SequenceValue.Text = "—";
            AttributesCountValue.Text = "0";

            OriginLockIcon.Visibility = Visibility.Collapsed;
            SequenceLockIcon.Visibility = Visibility.Collapsed;
        }

        private void SetTextActive(bool active)
        {
            var brush = active ? ActiveTextBrush : InactiveTextBrush;

            NameValue.Foreground = brush;
            SyntaxValue.Foreground = brush;
            OriginValue.Foreground = brush;
            SequenceValue.Foreground = brush;
            AttributesCountValue.Foreground = brush;

            // Order keeps its cyan color when active
            OrderValue.Foreground = active 
                ? new SolidColorBrush(Color.FromRgb(0x1D, 0xDD, 0xE0)) 
                : InactiveTextBrush;
        }
    }
}
