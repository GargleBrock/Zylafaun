using System;

namespace Zylafaun.Services.Settings
{
    /// <summary>
    /// What a LENGTHENED note does to the events on the side it grows into — the
    /// sub-mode the three buttons in the keypad's bottom lane choose between (ruling
    /// D269, 2026-08-30, replacing the two-state Write Over / Push Right button of
    /// D167; renamed Overwrite / Push / Push All at his order 2026-10-08, once the
    /// stretch from a note's START — D106 fourth amendment — made "right" untrue).
    /// <para>It governs every way a note's length is changed: pressing a duration key
    /// while a note is selected, and dragging either edge of a note. It has no bearing
    /// on a note made SHORTER — the span such a note gives up becomes artifacts either
    /// way (D107), which is not a choice.</para>
    /// </summary>
    public enum LengthenMode
    {
        /// <summary>
        /// The events in the growth's way are shortened — from their front when the
        /// note's end moves later, from their end when its start moves earlier — and
        /// consumed outright where the growth covers them whole. Nothing moves. This is
        /// what the editor did before any of these buttons existed, and it is the
        /// fallback when the settings file cannot be read.
        /// </summary>
        Overwrite = 0,

        /// <summary>
        /// Everything beyond the growing edge ON THE NOTE'S OWN CHANNEL moves out of
        /// the way by the growth — later when the end moves later, earlier when the
        /// start moves earlier — so nothing on that channel is lost. The other channels
        /// stand where they are, which moves this voice out of alignment with them. A
        /// push earlier is limited to the room before the channel's earliest event,
        /// nothing being able to move before the start of the piece (D106 item 15).
        /// </summary>
        Push = 1,

        /// <summary>
        /// Everything beyond the growing edge on EVERY channel of the surface moves out
        /// of the way by the growth, so nothing is lost anywhere and the voices keep
        /// their alignment. With a channel solo running, only the soloed channels move
        /// — the same scope rule Close the Gap already uses (D259), so the two agree by
        /// construction rather than by two texts saying the same thing.
        /// </summary>
        PushAll = 2,
    }

    /// <summary>
    /// Reads and writes the <see cref="LengthenMode"/> in the shared settings file. It
    /// lives here rather than in the keypad so that the piano-roll lane, the keypad and
    /// anything later can all reach the one answer without a window between them.
    /// </summary>
    public static class LengthenModeSetting
    {
        /// <summary>
        /// Set by tests only, on their own thread, so every mode can be run without
        /// writing the user's settings file. Null — always, outside tests — reads the file.
        /// </summary>
        [ThreadStatic] internal static LengthenMode? TestOverride;

        /// <summary>
        /// The mode in force. Read at the moment a length actually changes, not cached,
        /// so a button press takes effect on the next edit with nothing having to be
        /// told about it.
        /// <para>A settings file written before D269 carries only the old two-state
        /// bool, and the mode is derived from it. An unreadable file falls back to
        /// <see cref="LengthenMode.Overwrite"/>.</para>
        /// </summary>
        public static LengthenMode Read()
        {
            if (TestOverride is { } forced) return forced;
            try
            {
                var settings = new SharedSettingsStore().Load();
                if (TryParseStored(settings.KeypadLengthenMode, out LengthenMode stored))
                    return stored;

                return settings.LengthenPushesFollowingRight
                    ? LengthenMode.Push
                    : LengthenMode.Overwrite;
            }
            catch
            {
                return LengthenMode.Overwrite;
            }
        }

        /// <summary>
        /// Reads a stored mode name. A settings file written between D269 and the
        /// renaming of 2026-10-08 carries the earlier names — "WriteOver", "PushRight",
        /// "PushAllRight" — and they resolve to the same three modes, so no saved
        /// preference is lost by the renaming.
        /// </summary>
        private static bool TryParseStored(string? name, out LengthenMode mode)
        {
            mode = LengthenMode.Overwrite;
            if (string.IsNullOrWhiteSpace(name)) return false;
            switch (name.Trim())
            {
                case "WriteOver": mode = LengthenMode.Overwrite; return true;
                case "PushRight": mode = LengthenMode.Push; return true;
                case "PushAllRight": mode = LengthenMode.PushAll; return true;
            }
            return Enum.TryParse(name, ignoreCase: false, out mode);
        }

        /// <summary>
        /// Stores the mode, so it is still in force next time the program is opened.
        /// Returns false if the settings file could not be written — the caller then
        /// leaves the buttons where they were, so the lane never says something untrue.
        /// <para>The superseded <see cref="SharedSettings.LengthenPushesFollowingRight"/>
        /// is written in step: both push modes set it true, so any reader still on the
        /// old bool sees "pushes" rather than a stale "writes over".</para>
        /// </summary>
        public static bool Write(LengthenMode mode)
        {
            try
            {
                var store = new SharedSettingsStore();
                var settings = store.Load();
                settings.KeypadLengthenMode = mode.ToString();
                settings.LengthenPushesFollowingRight = mode != LengthenMode.Overwrite;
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
