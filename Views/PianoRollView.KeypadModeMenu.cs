using System;
using System.Collections.Generic;
using System.Windows;
using Zylafaun.Models;
using Zylafaun.Services.Settings;
using Zylafaun.Views.Controls;
using InputKey = System.Windows.Input.Key;

namespace Zylafaun.Views
{
    /// <summary>
    /// D541 (his order 2026-11-22): "When the keypad is open and M is pressed, the circular menu
    /// should open with each of the keyboard's modes displayed as menu options." The keypad's
    /// modes are its five palettes, his words of D382: N notes, R rests, A articulations (D431),
    /// C chords, M MIDI record. First amendment, the same day: "I want the menu to show up at the
    /// mouse cursor's current position." Second amendment, the same day: "switch that activation
    /// from the M key to the J key. When the L key is pressed the application method should be
    /// displayed in the circular menu that has the menu at the bottom of the keypad" — L opens a
    /// second circular menu holding the entries of the drop list at the keypad's foot (Insert,
    /// Insert all, Resize, Resize all, Overwrite, Decompose: how a length key is applied).
    /// </summary>
    public partial class PianoRollView
    {
        /// <summary>The palette keys in the order of the keypad's own list and letter buttons.</summary>
        internal static readonly KeypadKey[] KeypadModeMenuKeys =
            { KeypadKey.FuncN, KeypadKey.FuncR, KeypadKey.FuncA, KeypadKey.FuncH, KeypadKey.FuncM, KeypadKey.FuncP };   // P: D555

        /// <summary>
        /// D541 second amendment: J opens the circular menu of the keypad's modes and L the
        /// circular menu of the drop list at its foot. Fourth amendment (his order 2026-11-24:
        /// "The J and L keys only operate if the keypad is open. What they should do instead is
        /// open the keypad if it is not already open"): with the keypad shut, the letter opens
        /// it where K would, then its menu at the pointer — the session's reading, both at one
        /// press. The menu waits until the keypad has been drawn, so the pad cannot come up over
        /// it.
        /// </summary>
        public bool TryOpenKeypadMenu(InputKey key)
        {
            if (key != InputKey.J && key != InputKey.L) return false;
            if (!IsKeypadAvailable) return false;
            try
            {
                if (!IsKeypadOpen)
                {
                    // Where the pointer stands at the press, not where it has gone by the time the
                    // pad is drawn.
                    if (!NearInvocationPlacement.TryGetCursorPos(out var at)) return false;
                    OpenKeypad();
                    if (!IsKeypadOpen) return false;
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        try { OpenKeypadMenu(key, at); } catch { }
                    }), System.Windows.Threading.DispatcherPriority.Background);
                    return true;
                }
                return OpenKeypadMenu(key, null);
            }
            catch { }
            return false;
        }

        /// <summary>J's menu or L's, centred on <paramref name="at"/> (physical pixels), or on the
        /// pointer where it stands when null.</summary>
        private bool OpenKeypadMenu(InputKey key, NearInvocationPlacement.POINT? at)
            => key == InputKey.J ? OpenKeypadModeMenu(at) : OpenKeypadApplyMenu(at);

        /// <summary>
        /// The circular menu's options for <paramref name="mode"/>: one per palette the mode
        /// declares, the palette showing lit (matched as the title bar's letters are: the name
        /// outright or by its ending). A pick runs <paramref name="pick"/> with the palette's
        /// key. Each palette's letter picks its option while the menu is open; J, the key that
        /// opened it, closes it.
        /// <para>D541 third amendment (his order 2026-11-23: "The L menu has the look I like, so
        /// convert the J to look the same. You can fold phrases within the circles"): each
        /// option shows the palette's NAME alone, in the L menu's word size and weight, folded
        /// onto a second line inside its circle where it is too wide for one — no large letter
        /// and no caption. The letters still pick their options, unseen.</para>
        /// </summary>
        internal static List<RadialMenuItem> KeypadModeMenuItems(KeypadModeDefinition? mode, Action<KeypadKey> pick)
        {
            var items = new List<RadialMenuItem>();
            if (mode == null) return items;
            string name = mode.Name ?? string.Empty;
            foreach (var key in KeypadModeMenuKeys)
            {
                if (!mode.KeyDefinitions.TryGetValue(key, out var def)) continue;
                if (def.Content is not string label || string.IsNullOrWhiteSpace(label)) continue;
                string letter = KeypadShortcut.LetterOf(key);
                if (letter.Length == 0) continue;
                bool lit = string.Equals(label, name, StringComparison.OrdinalIgnoreCase)
                           || name.EndsWith(label, StringComparison.OrdinalIgnoreCase);
                var chosen = key;
                // The title bar's tooltip names the fifth page "MIDI record" (D382 second amendment).
                string shown = key == KeypadKey.FuncM ? "MIDI record" : label;
                items.Add(new RadialMenuItem
                {
                    Header = FoldableInCircle(shown),
                    HeaderFontSize = ApplyMenuWordSize,   // D541 third amendment: the L menu's look
                    IsCurrent = lit,
                    AccessKey = AccessKeyOf(letter),
                    Picked = () => pick(chosen)
                });
            }
            return items;
        }

        /// <summary>
        /// D541 second amendment: the options of the L menu — the entries of the drop list at the
        /// keypad's foot, in its order, the entry in force lit. A pick runs <paramref name="pick"/>
        /// with the entry's text.
        /// </summary>
        internal static List<RadialMenuItem> KeypadApplyMenuItems(RowStreamMode inForce, Action<string> pick)
        {
            var items = new List<RadialMenuItem>();
            foreach (var (mode, name) in RowStreamModeSetting.Entries)
            {
                var entry = name;
                items.Add(new RadialMenuItem
                {
                    Header = name,
                    HeaderFontSize = ApplyMenuWordSize,
                    IsCurrent = mode == inForce,
                    Picked = () => pick(entry)
                });
            }
            return items;
        }

        /// <summary>The word size of both circular menus' options (the L menu's, D541 second amendment).</summary>
        internal const double ApplyMenuWordSize = 11;

        /// <summary>
        /// D541 third amendment: a name that may fold inside its circle. A slash gets a break
        /// opportunity after it (a zero-width space), so "Rests/Artifacts" folds after the slash
        /// as "MIDI record" folds at its space. A single word too wide for its circle at the L
        /// menu's size is folded at a syllable with a hyphen, from <see cref="SyllableFolds"/>:
        /// measured 2026-11-23, "Articulations" is 63.4 units wide and a circle gives its words 60.
        /// </summary>
        internal static string FoldableInCircle(string name)
            => SyllableFolds.TryGetValue(name, out var folded) ? folded : name.Replace("/", "/​");

        /// <summary>The words folded at a syllable (dictionary hyphenation: ar-tic-u-la-tions).</summary>
        private static readonly Dictionary<string, string> SyllableFolds = new(StringComparer.Ordinal)
        {
            ["Articulations"] = "Articu-\nlations",
        };

        /// <summary>The name an option's header stands for, its folds taken out (for tests).</summary>
        internal static string UnfoldedName(string header)
            => header.Replace("​", "").Replace("-\n", "");

        private static InputKey? AccessKeyOf(string letter)
            => Enum.TryParse<InputKey>(letter, out var k) ? k : null;

        /// <summary>
        /// Opens the circular menu of the keypad's modes, centred on the pointer where it stands
        /// when J is pressed (D541 first and second amendments). A pick switches the keypad's
        /// palette exactly as its letter button does.
        /// </summary>
        private bool OpenKeypadModeMenu(NearInvocationPlacement.POINT? at)
        {
            var items = KeypadModeMenuItems(VM?.KeypadMode, key =>
            {
                try { ExecuteKeypadKey(key); } catch { }
            });
            // D541 fourth amendment: L on this menu swaps it for the L menu in the same place.
            return ShowKeypadMenu(items, InputKey.J, at, InputKey.L, centre => OpenKeypadApplyMenu(centre));
        }

        /// <summary>
        /// D541 second amendment: opens the circular menu of the drop list at the keypad's foot,
        /// centred on the pointer. A pick does what a pick from that list does — the piano roll's
        /// saved entry changes and the list shows it. The Chords palette, whose foot holds its two
        /// analysis buttons instead of the list, takes the pick too: the entry is saved and shows
        /// on the other palettes.
        /// </summary>
        private bool OpenKeypadApplyMenu(NearInvocationPlacement.POINT? at)
        {
            var items = KeypadApplyMenuItems(PianoRollStreamModeSetting.Read(), entry =>
            {
                try
                {
                    if (VM?.KeypadMode?.LaneList?.Picked is { } picked)
                    {
                        picked(entry);
                        PianoKeypad?.ShowLaneListEntry(VM.KeypadMode.LaneList.Selected);
                    }
                    else if (RowStreamModeSetting.TryParseName(entry, out var mode))
                    {
                        PianoRollStreamModeSetting.Write(mode);
                    }
                }
                catch { }
            });
            // D541 fourth amendment (his order 2026-11-24): "Hitting the J key while the L key
            // menu is open should switch the menu to the J key menu" — in the same place.
            return ShowKeypadMenu(items, InputKey.L, at, InputKey.J, centre => OpenKeypadModeMenu(centre));
        }

        /// <summary>
        /// Shows a keypad menu centred on <paramref name="at"/>, or on the pointer when null.
        /// <paramref name="switchKey"/> closes it and opens the other menu, through
        /// <paramref name="openOther"/>, on the same centre.
        /// </summary>
        private bool ShowKeypadMenu(List<RadialMenuItem> items, InputKey closeKey,
            NearInvocationPlacement.POINT? at, InputKey switchKey,
            Func<NearInvocationPlacement.POINT, bool> openOther)
        {
            var owner = Window.GetWindow(this);
            if (owner == null || items.Count == 0) return false;
            NearInvocationPlacement.POINT centre;
            if (at is { } given) centre = given;
            else if (!NearInvocationPlacement.TryGetCursorPos(out centre)) return false;
            RadialMenu.ShowAt(owner, centre, items, closeKey, switchKey, () => openOther(centre));
            return true;
        }
    }
}
