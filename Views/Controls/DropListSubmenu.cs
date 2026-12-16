using System;
using System.Collections.Generic;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// An entry of a <see cref="DropList"/> that opens a SUBMENU instead of being
    /// selected (ruling D422, 2026-10-31: the piano roll's Mode list, whose "Asset"
    /// entry opens the list of asset kinds). A click on the entry opens a second list
    /// to the right of the open list, its first entry level with this one; a click on
    /// one of those entries raises <see cref="DropList.SubmenuEntryPicked"/> and leaves
    /// the drop list's selection as it was. <see cref="DropList.SubmenuOpening"/> may
    /// hold the submenu back and close the list instead (D422 third amendment).
    /// <para>The entry is shown by <see cref="Label"/>; the submenu's entries by their
    /// own ToString.</para>
    /// </summary>
    public sealed class DropListSubmenu
    {
        public DropListSubmenu(string label, IReadOnlyList<object> entries)
        {
            Label = label;
            Entries = entries;
        }

        /// <summary>The text the entry shows in the list, and in the closed box when it
        /// is the selected item.</summary>
        public string Label { get; }

        /// <summary>The submenu's entries, top to bottom.</summary>
        public IReadOnlyList<object> Entries { get; }

        public override string ToString() => Label;
    }

    /// <summary>
    /// An entry of a submenu that is listed so it can be seen but cannot be picked:
    /// shown grey, and a click on it does nothing, both lists staying open (D546
    /// second amendment, 2026-12-12: Byrd and Lassus under Late Renaissance polyphony
    /// in the idiom editor's Style list). The same convention as a greyed entry of
    /// the main list, which is a ComboBoxItem with IsEnabled false.
    /// </summary>
    public sealed class DropListGreyedEntry
    {
        public DropListGreyedEntry(string label) => Label = label;

        /// <summary>The text the entry shows.</summary>
        public string Label { get; }

        public override string ToString() => Label;
    }

    /// <summary>True for a <see cref="DropListGreyedEntry"/>; the submenu's entry
    /// template reads it to grey the entry.</summary>
    public sealed class DropListGreyedEntryConverter : System.Windows.Data.IValueConverter
    {
        public static DropListGreyedEntryConverter Instance { get; } = new();

        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
            => value is DropListGreyedEntry;

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
            => System.Windows.Data.Binding.DoNothing;
    }

    /// <summary>What <see cref="DropList.SubmenuEntryPicked"/> reports: the submenu
    /// entry of the main list, and the entry picked in its submenu.</summary>
    public sealed class DropListSubmenuPickedEventArgs : EventArgs
    {
        public DropListSubmenuPickedEventArgs(DropListSubmenu submenu, object entry)
        {
            Submenu = submenu;
            Entry = entry;
        }

        public DropListSubmenu Submenu { get; }

        public object Entry { get; }
    }

    /// <summary>What <see cref="DropList.SubmenuOpening"/> reports: the submenu entry
    /// clicked. Setting <see cref="Cancel"/> keeps the submenu shut and closes the
    /// list (D422 third amendment).</summary>
    public sealed class DropListSubmenuOpeningEventArgs : EventArgs
    {
        public DropListSubmenuOpeningEventArgs(DropListSubmenu submenu) => Submenu = submenu;

        public DropListSubmenu Submenu { get; }

        public bool Cancel { get; set; }
    }
}
