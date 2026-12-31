using System.Collections.Generic;
using System.Windows.Input;

namespace Zylafaun.Models
{
    public enum KeypadKey
    {
        NumLock, Divide, Multiply, Subtract,
        Num7, Num8, Num9, Add,
        Num4, Num5, Num6,
        Num1, Num2, Num3, Enter,
        Num0, Decimal,
        FuncN, FuncR, FuncA, FuncH, FuncM,
        /// <summary>The Pitches page (D555, 2026-11-28): letter P.</summary>
        FuncP
    }

    public class KeypadButtonDefinition
    {
        public object Content { get; set; }
        public ICommand Command { get; set; }
        public object CommandParameter { get; set; }

        /// <summary>
        /// The key's standard tooltip (ruling D350, 2026-10-10): what the key acts on and
        /// what results, in twelve words or fewer. Shown on a grayed key as well, so a key
        /// that cannot act now still says what it would do. Null for no tooltip.
        /// </summary>
        public string? ToolTip { get; set; }
    }

    public class KeypadModeDefinition
    {
        public string Name { get; set; } = "Default";
        public Dictionary<KeypadKey, KeypadButtonDefinition> KeyDefinitions { get; set; } = new();

        /// <summary>
        /// A drop list the mode puts in the pad's small-button lane IN PLACE of the lane's
        /// buttons (the row keypad, D390 fifth amendment: its five stream terms). Null, the
        /// usual case, leaves the lane to its buttons.
        /// </summary>
        public KeypadLaneList? LaneList { get; set; }

        /// <summary>False for a mode with nothing in the pad's small-button lane: the three buttons
        /// that say what a longer note does to the ones after it are hidden (the figure window).</summary>
        public bool HasLane { get; set; } = true;

        /// <summary>
        /// D547 (his order 2026-11-25): the keys the pad shows lit for the state of what is
        /// selected, asked at every refresh of the keys — the piano roll's Notes page lights
        /// the selected note's length, its dots and its ties. Null, the usual case, leaves the
        /// lit keys to the host's own calls of <c>KeypadControl.SetLitKeys</c>.
        /// </summary>
        public System.Func<IEnumerable<KeypadKey>>? LitKeys { get; set; }
    }

    /// <summary>
    /// The entries of a mode's lane drop list, which of them stands chosen, and what a
    /// pick does. The pad shows the list and reports the pick; what the pick means is the
    /// host's.
    /// </summary>
    public class KeypadLaneList
    {
        public IReadOnlyList<string> Entries { get; set; } = new List<string>();

        /// <summary>The entry shown chosen when the mode is put on the pad.</summary>
        public string? Selected { get; set; }

        /// <summary>Called with the entry's text when the user picks one from the open list.</summary>
        public System.Action<string>? Picked { get; set; }

        /// <summary>The list's tooltip, in the keys' twelve-word style (D350). Null for none.</summary>
        public string? ToolTip { get; set; }
    }
}
