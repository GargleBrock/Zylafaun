using System;

namespace Zylafaun.Services.Settings
{
    /// <summary>
    /// What a key of the ROW KEYPAD does to the row's stream — the entry of the drop
    /// list at the pad's foot (D390 fourth and fifth amendments, 2026-10-22, replacing
    /// the piano roll's three lane buttons on this pad: "Consider all the variants of
    /// this and see if you can make cogent short terms for them. We'll put them all on
    /// a drop list at the bottom of the keypad buttons rather than the three buttons we
    /// have now"). The pitches of a row are fixed (D388), so there are three operations
    /// a length key can mean and two scopes for the move they cause.
    /// </summary>
    public enum RowStreamMode
    {
        /// <summary>
        /// A length key INSERTS a note of that length, at the selected note's pitch,
        /// before the selected note; a rest key inserts a rest there. What follows on
        /// this staff moves later by that length.
        /// </summary>
        Insert = 0,

        /// <summary><see cref="Insert"/>, every staff moving.</summary>
        InsertAll = 1,

        /// <summary>
        /// A length key RESIZES the selected note: it takes that length, and what
        /// follows on this staff moves by the difference, later when the note grows and
        /// earlier when it shrinks (D388 first amendment). A rest key inserts a rest
        /// before the selected note, this staff moving.
        /// </summary>
        Resize = 2,

        /// <summary><see cref="Resize"/>, every staff moving.</summary>
        ResizeAll = 3,

        /// <summary>
        /// Nothing moves (D390 first to third amendments). The selected note takes the
        /// pressed length: shorter, an artifact holds the remainder (D390 twenty-first
        /// amendment); longer, it is written over what follows. A rest takes the start of the
        /// selected note and the note's remainder follows it.
        /// </summary>
        Overwrite = 4,

        /// <summary>
        /// A length key shorter than the selected note DECOMPOSES it: the note becomes as
        /// many notes of that length as fit, of its own pitch, and a note of the remainder
        /// when one is left; its total length stands and nothing moves (D390 tenth
        /// amendment, 2026-10-22: "the note is decomposed into as many notes of the
        /// selected length as it can"). A key as long as the note or longer does nothing.
        /// A rest key and the Delete key act as under <see cref="Overwrite"/>.
        /// </summary>
        Decompose = 5,
    }

    /// <summary>
    /// The row keypad's stream mode in the shared settings file: read at the moment a
    /// key is pressed, so the list's pick takes effect on the next edit. It is the row
    /// pad's own setting, apart from the piano roll's <see cref="LengthenModeSetting"/>,
    /// so a pick on one pad never moves the other's lane.
    /// </summary>
    public static class RowStreamModeSetting
    {
        /// <summary>The list's entries in the order they are offered, by mode.</summary>
        public static readonly (RowStreamMode Mode, string Name)[] Entries =
        {
            (RowStreamMode.Insert,    "Insert"),
            (RowStreamMode.InsertAll, "Insert all"),
            (RowStreamMode.Resize,    "Resize"),
            (RowStreamMode.ResizeAll, "Resize all"),
            (RowStreamMode.Overwrite, "Overwrite"),
            (RowStreamMode.Decompose, "Decompose"),
        };

        /// <summary>The list entry's text for a mode.</summary>
        public static string NameOf(RowStreamMode mode)
        {
            foreach (var (m, name) in Entries)
                if (m == mode) return name;
            return mode.ToString();
        }

        /// <summary>The mode a list entry's text names; false for text that is no entry.</summary>
        public static bool TryParseName(string? name, out RowStreamMode mode)
        {
            foreach (var (m, entry) in Entries)
                if (string.Equals(entry, name, StringComparison.OrdinalIgnoreCase)) { mode = m; return true; }
            mode = RowStreamMode.ResizeAll;
            return false;
        }

        /// <summary>
        /// The stream rule a mode's move follows: the scope of what moves, which the
        /// stream service takes as the piano roll's three — nothing, this channel, every
        /// channel.
        /// </summary>
        public static LengthenMode ScopeOf(RowStreamMode mode) => mode switch
        {
            RowStreamMode.Insert => LengthenMode.Push,
            RowStreamMode.Resize => LengthenMode.Push,
            RowStreamMode.Overwrite => LengthenMode.Overwrite,
            RowStreamMode.Decompose => LengthenMode.Overwrite,
            _ => LengthenMode.PushAll,
        };

        /// <summary>True for the two modes whose length keys insert a note.</summary>
        public static bool Inserts(RowStreamMode mode) => mode is RowStreamMode.Insert or RowStreamMode.InsertAll;

        /// <summary>True for the mode whose length keys decompose the selected note.</summary>
        public static bool Decomposes(RowStreamMode mode) => mode == RowStreamMode.Decompose;

        /// <summary>
        /// The mode in force. A settings file with nothing stored here — every file from
        /// before 2026-10-22 — answers from the pad's old lane: the piano roll's
        /// Overwrite, Push and Push All were the row pad's three until then, and they
        /// are this list's Overwrite, Resize and Resize all, so his saved choice carries
        /// over and Insert is the new thing. An unreadable file falls back to Resize all,
        /// the default of D388's second amendment.
        /// </summary>
        public static RowStreamMode Read()
        {
            try
            {
                var settings = new SharedSettingsStore().Load();
                if (!string.IsNullOrWhiteSpace(settings.RowStreamMode)
                    && Enum.TryParse(settings.RowStreamMode.Trim(), ignoreCase: false, out RowStreamMode stored))
                    return stored;
                return LengthenModeSetting.Read() switch
                {
                    LengthenMode.Overwrite => RowStreamMode.Overwrite,
                    LengthenMode.Push => RowStreamMode.Resize,
                    _ => RowStreamMode.ResizeAll,
                };
            }
            catch
            {
                return RowStreamMode.ResizeAll;
            }
        }

        /// <summary>
        /// Stores the mode. False when the settings file could not be written, so the
        /// list can be left where it was rather than say something untrue.
        /// </summary>
        public static bool Write(RowStreamMode mode)
        {
            try
            {
                var store = new SharedSettingsStore();
                var settings = store.Load();
                settings.RowStreamMode = mode.ToString();
                store.Save(settings);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
