using System.Globalization;
using System.Windows;
using System.Xml.Linq;

namespace Zylafaun.Views
{
    /// <summary>Where the Blackboard stands in a saved layout (D482 fourth amendment).</summary>
    internal enum BlackboardForm
    {
        /// <summary>Not open.</summary>
        Closed,
        /// <summary>In our window (<see cref="BlackboardWindow"/>), at <see cref="BlackboardPlace.Bounds"/>.</summary>
        Window,
        /// <summary>The docking Blackboard, wherever the docking layout itself places it.</summary>
        Docking
    }

    /// <summary>The Blackboard's form in a saved layout and, in our window, where it stood
    /// (WPF units on the screen).</summary>
    internal sealed record BlackboardPlace(BlackboardForm Form, Rect? Bounds = null);

    /// <summary>
    /// The Blackboard's place in a saved window layout (D482 fourth amendment, his order
    /// 2026-11-10: a named layout, and a layout saved with the composition, keep the
    /// Blackboard's place). The docking library writes the docking Blackboard into its layout
    /// itself; our window it knows nothing of. So one element of our own, &lt;ZyBlackboard&gt;,
    /// is added under the layout's root on saving, naming the form and, for our window, its
    /// place; it is taken out again before the docking library reads the layout. A layout
    /// saved before this holds no such element and says nothing about the Blackboard.
    /// </summary>
    internal static class BlackboardLayoutRecord
    {
        internal const string ElementName = "ZyBlackboard";

        /// <summary>Adds <paramref name="place"/> to <paramref name="layout"/>, replacing any
        /// record it held.</summary>
        internal static void Write(XDocument layout, BlackboardPlace place)
        {
            var root = layout.Root ?? throw new System.ArgumentException("The layout has no root element.", nameof(layout));
            root.Elements(ElementName).Remove();
            var e = new XElement(ElementName, new XAttribute("Form", place.Form.ToString()));
            if (place.Form == BlackboardForm.Window && place.Bounds is Rect b)
            {
                e.Add(new XAttribute("Left", Number(b.Left)), new XAttribute("Top", Number(b.Top)),
                      new XAttribute("Width", Number(b.Width)), new XAttribute("Height", Number(b.Height)));
            }
            root.Add(e);
        }

        /// <summary>Takes the record out of <paramref name="layout"/> and returns it; null
        /// when the layout holds none (saved before D482's fourth amendment) or holds one
        /// that cannot be read.</summary>
        internal static BlackboardPlace? Take(XDocument layout)
        {
            var e = layout.Root?.Element(ElementName);
            if (e == null) return null;
            layout.Root!.Elements(ElementName).Remove();

            if (!System.Enum.TryParse((string?)e.Attribute("Form"), out BlackboardForm form)) return null;
            if (form != BlackboardForm.Window) return new BlackboardPlace(form);

            if (Read(e, "Left") is double left && Read(e, "Top") is double top
                && Read(e, "Width") is double width && Read(e, "Height") is double height
                && width > 0 && height > 0)
                return new BlackboardPlace(form, new Rect(left, top, width, height));
            return new BlackboardPlace(form);
        }

        private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        private static double? Read(XElement e, string name)
            => double.TryParse((string?)e.Attribute(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
               && double.IsFinite(v) ? v : null;
    }
}
