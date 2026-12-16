using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Settings
{
    /// <summary>
    /// Remembers, per dialog, whether that dialog's help cards (D95) are
    /// turned off. Written by the ⊝ button in every DialogLite's top-left corner
    /// (ruling D123, 2026-08-08).
    ///
    /// The state is PER DIALOG, not one switch for the program: a dialog is keyed by
    /// its window type name, so turning the cards off in one dialog silences that
    /// dialog and its drawers and nothing else — not the other dialogs, not the main
    /// window, and not the help window, which is reached by the "?" beside this
    /// button and is untouched by it.
    ///
    /// Persisted through <see cref="SharedSettings.DialogsWithHelpCardsHidden"/> so each
    /// dialog opens the way it was last left. A dialog not named there shows its cards,
    /// which is the default for a dialog the user has never spoken about.
    /// </summary>
    public static class HelpCardVisibility
    {
        /// <summary>True when the user has turned the cards off in this dialog.</summary>
        public static bool IsHiddenFor(string dialogKey)
        {
            if (string.IsNullOrEmpty(dialogKey)) return false;
            try
            {
                List<string>? hidden = new SharedSettingsStore().Load().DialogsWithHelpCardsHidden;
                return hidden != null && hidden.Contains(dialogKey, StringComparer.Ordinal);
            }
            catch { return false; }
        }

        /// <summary>Records this dialog's choice, adding or removing its key.</summary>
        public static void SetHiddenFor(string dialogKey, bool hidden)
        {
            if (string.IsNullOrEmpty(dialogKey)) return;
            try
            {
                var store = new SharedSettingsStore();
                SharedSettings settings = store.Load();
                settings.DialogsWithHelpCardsHidden ??= new List<string>();

                bool already = settings.DialogsWithHelpCardsHidden.Contains(dialogKey, StringComparer.Ordinal);
                if (hidden == already) return;

                if (hidden) settings.DialogsWithHelpCardsHidden.Add(dialogKey);
                else settings.DialogsWithHelpCardsHidden.RemoveAll(k => string.Equals(k, dialogKey, StringComparison.Ordinal));

                store.Save(settings);
            }
            catch { /* the toggle must still work when the settings file cannot be written */ }
        }
    }
}
