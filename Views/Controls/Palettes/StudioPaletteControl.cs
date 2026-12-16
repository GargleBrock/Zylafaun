using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using Zylafaun.Models.Palettes;

namespace Zylafaun.Views.Controls.Palettes
{
    /// <summary>
    /// What a button on the studio's palette was right-clicked or double-clicked as:
    /// its index in the palette's button list, the reference it holds, and the button
    /// itself (where a menu opens).
    /// </summary>
    public sealed class PaletteButtonEventArgs : EventArgs
    {
        public PaletteButtonEventArgs(int index, PaletteReference reference, FrameworkElement button)
        {
            Index = index;
            Reference = reference;
            Button = button;
        }

        /// <summary>The button's index in the palette's button list.</summary>
        public int Index { get; }

        /// <summary>The reference the button holds.</summary>
        public PaletteReference Reference { get; }

        /// <summary>The button on the palette.</summary>
        public FrameworkElement Button { get; }
    }

    /// <summary>
    /// The palette as the Palette Creation Studio shows it (D258 fifth amendment, his
    /// order 2026-11-29: "right-clicking on a palette button should give the option to
    /// delete. Double-clicking it should reopen it in the editor"): every function of
    /// <see cref="PaletteBase"/>, and two more, which belong to the window where a
    /// palette is made and to no window where one is used.
    /// <para>
    /// A RIGHT-CLICK on a button selects it alone, unless it is already among the
    /// selected buttons, and raises <see cref="ButtonMenuRequested"/>: the studio opens
    /// its menu there. The click is taken here, so a type's own right-click (a rhythm's
    /// read-only display in the Rhythm Studio, D276) does not also run; the studio
    /// offers it in the menu instead.
    /// </para>
    /// <para>
    /// A DOUBLE-CLICK on a button raises <see cref="ButtonDoubleClicked"/>; the first
    /// click of the two selects it, as any click does.
    /// </para>
    /// </summary>
    public sealed class StudioPaletteControl : PaletteBase
    {
        public StudioPaletteControl(PaletteConfiguration configuration) : base(configuration)
        {
            foreach (var host in ButtonHosts)
            {
                var button = host;
                int index = ButtonIndexOf(button);
                var reference = ReferenceOf(button);

                button.MouseLeftButtonDown += (_, e) =>
                {
                    if (e.ClickCount != 2) return;
                    e.Handled = true;
                    ButtonDoubleClicked?.Invoke(this, new PaletteButtonEventArgs(index, reference, button));
                };

                button.PreviewMouseRightButtonUp += (_, e) =>
                {
                    e.Handled = true;
                    if (!SelectedIndices.Contains(index)) SetSelection(new[] { index });
                    ButtonMenuRequested?.Invoke(this, new PaletteButtonEventArgs(index, reference, button));
                };
            }
        }

        /// <summary>A button was double-clicked.</summary>
        public event EventHandler<PaletteButtonEventArgs>? ButtonDoubleClicked;

        /// <summary>A button was right-clicked; it is selected by then.</summary>
        public event EventHandler<PaletteButtonEventArgs>? ButtonMenuRequested;

        /// <summary>For the tests: the double-click on the button at this index, as the mouse would give it.</summary>
        internal void DoubleClickButton(int index)
        {
            var button = ButtonHosts.First(host => ButtonIndexOf(host) == index);
            ButtonDoubleClicked?.Invoke(this, new PaletteButtonEventArgs(index, ReferenceOf(button), button));
        }

        /// <summary>For the tests: the right-click on the button at this index, as the mouse would give it.</summary>
        internal void RightClickButton(int index)
        {
            var button = ButtonHosts.First(host => ButtonIndexOf(host) == index);
            if (!SelectedIndices.Contains(index)) SetSelection(new[] { index });
            ButtonMenuRequested?.Invoke(this, new PaletteButtonEventArgs(index, ReferenceOf(button), button));
        }
    }
}
