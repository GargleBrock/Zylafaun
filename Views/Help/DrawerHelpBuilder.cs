using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Zylafaun.Views.Help
{
    /// <summary>
    /// Builds the "controls in this drawer" part of a <see cref="Controls.DropdownBar"/>'s
    /// help page by walking the drawer content's logical tree at click time. Each element
    /// carrying <see cref="ElementExplanation.TextProperty"/> contributes one bullet, in
    /// declaration order. An interactive element (button, slider, combo/list box, text box)
    /// with no explanation on itself or any ancestor contributes a loud
    /// "no explanation written yet" bullet instead — missing help is visible, never silent.
    /// </summary>
    public static class DrawerHelpBuilder
    {
        /// <summary>
        /// Markdown for the drawer's control list, or an empty string when the drawer
        /// holds nothing that carries or needs an explanation.
        /// </summary>
        public static string BuildControlsSection(object? drawerContent)
        {
            if (drawerContent is not DependencyObject root) return string.Empty;

            var entries = new List<string>();
            Walk(root, covered: false, entries);
            if (entries.Count == 0) return string.Empty;

            var sb = new StringBuilder();
            sb.AppendLine("## The controls in this drawer");
            sb.AppendLine();
            foreach (string entry in entries)
                sb.AppendLine("- " + entry);
            return sb.ToString().TrimEnd();
        }

        private static void Walk(DependencyObject node, bool covered, List<string> entries)
        {
            // A nested DropdownBar has its own "?" and its own topic; popups, tooltips and
            // context menus are transient chrome whose opener carries the explanation.
            if (node is Controls.DropdownBar || node is Popup || node is ToolTip || node is ContextMenu)
                return;

            string text = ElementExplanation.GetText(node);
            bool hasText = !string.IsNullOrWhiteSpace(text);
            if (hasText)
            {
                string label = ElementExplanation.GetLabel(node);
                entries.Add(string.IsNullOrWhiteSpace(label) ? text : $"**{label}** — {text}");
            }

            bool nowCovered = covered || hasText;

            if (!nowCovered && IsInteractive(node))
            {
                // Flag it once and do not descend: the whole element lacks an explanation.
                entries.Add($"**{DescribeElement(node)}** — no explanation written yet.");
                return;
            }

            foreach (object child in LogicalTreeHelper.GetChildren(node))
                if (child is DependencyObject d)
                    Walk(d, nowCovered, entries);
        }

        /// <summary>The element kinds whose presence demands an explanation.</summary>
        private static bool IsInteractive(DependencyObject node) =>
            node is ButtonBase or Slider or Selector or System.Windows.Controls.Primitives.TextBoxBase;

        /// <summary>Best available name for an unexplained element: its x:Name, else a
        /// string Content (a button's caption), else its type name.</summary>
        private static string DescribeElement(DependencyObject node)
        {
            if (node is FrameworkElement { Name.Length: > 0 } fe) return fe.Name;
            if (node is ContentControl { Content: string caption } && caption.Length > 0) return caption;
            return node.GetType().Name;
        }
    }
}
