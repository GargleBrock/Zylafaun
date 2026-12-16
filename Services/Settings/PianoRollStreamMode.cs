using System;

namespace Zylafaun.Services.Settings
{
    /// <summary>
    /// The piano roll keypad's stream mode — the entry of the drop list at the foot of
    /// its keypad (D439, his order 2026-11-04: "What I want is that droplist to replace
    /// the one in the piano roll keypad", the row pad's list, D390 fifth amendment). The
    /// six entries are the row pad's (<see cref="RowStreamModeSetting.Entries"/>), and each
    /// means on the piano roll what it means there:
    /// <list type="bullet">
    /// <item>INSERT / INSERT ALL: a length key with a note selected inserts a note of that
    /// length at its pitch before it; a rest or artifact key inserts a rest or artifact
    /// there; what follows moves later, on the note's channel or on every channel.</item>
    /// <item>RESIZE / RESIZE ALL: a length key gives the selected note that length; what
    /// follows moves by the difference — later when it grows, EARLIER when it shrinks — on
    /// its channel or on every channel; a rest or artifact key inserts as under Insert.</item>
    /// <item>OVERWRITE: nothing moves — the three buttons' Overwrite.</item>
    /// <item>DECOMPOSE: a length key shorter than the selected note splits it into notes of
    /// that length of its pitch, a note of the remainder after them; nothing moves.</item>
    /// </list>
    /// It is the piano roll's own pick, apart from the row pad's
    /// (<see cref="SharedSettings.RowStreamMode"/>), so a pick on one pad never moves the
    /// other's list. The old <see cref="LengthenModeSetting"/> is written in step with the
    /// scope (<see cref="RowStreamModeSetting.ScopeOf"/>), so anything still reading it — a
    /// note's edge dragged, the Rhythm Studio's pad — sees the same answer.
    /// </summary>
    public static class PianoRollStreamModeSetting
    {
        /// <summary>
        /// Set by tests only, on their own thread. A test that sets
        /// <see cref="LengthenModeSetting.TestOverride"/> alone is answered from it, as a
        /// file holding only the three buttons' setting is.
        /// </summary>
        [ThreadStatic] internal static RowStreamMode? TestOverride;

        /// <summary>
        /// The mode in force, read at the moment a key acts. A settings file with nothing
        /// stored here — every file from before 2026-11-04 — answers from the three
        /// buttons: Overwrite, Push and Push All are this list's Overwrite, Resize and
        /// Resize all. An unreadable file falls back to Overwrite, as the buttons did.
        /// </summary>
        public static RowStreamMode Read()
        {
            if (TestOverride is { } forced) return forced;
            if (LengthenModeSetting.TestOverride is { } scope) return FromScope(scope);
            try
            {
                var settings = new SharedSettingsStore().Load();
                if (!string.IsNullOrWhiteSpace(settings.PianoRollStreamMode)
                    && Enum.TryParse(settings.PianoRollStreamMode.Trim(), ignoreCase: false, out RowStreamMode stored))
                    return stored;
                return FromScope(LengthenModeSetting.Read());
            }
            catch
            {
                return RowStreamMode.Overwrite;
            }
        }

        /// <summary>The list entry that stands for one of the three buttons.</summary>
        public static RowStreamMode FromScope(LengthenMode scope) => scope switch
        {
            LengthenMode.Push => RowStreamMode.Resize,
            LengthenMode.PushAll => RowStreamMode.ResizeAll,
            _ => RowStreamMode.Overwrite,
        };

        /// <summary>
        /// Stores the mode, and the three buttons' setting in step with its scope. False when
        /// the settings file could not be written, so the list can be left where it was.
        /// </summary>
        public static bool Write(RowStreamMode mode)
        {
            try
            {
                var store = new SharedSettingsStore();
                var settings = store.Load();
                var scope = RowStreamModeSetting.ScopeOf(mode);
                settings.PianoRollStreamMode = mode.ToString();
                settings.KeypadLengthenMode = scope.ToString();
                settings.LengthenPushesFollowingRight = scope != LengthenMode.Overwrite;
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
