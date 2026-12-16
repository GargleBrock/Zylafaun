using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Settings
{
    /// <summary>
    /// Tracks which informational <c>MessageBoxLite</c> notices the user has
    /// suppressed via "don't show again". Persisted in <see cref="SharedSettings"/>
    /// so suppression survives app restarts. A future settings screen can call
    /// <see cref="ListSuppressed"/> and <see cref="Restore"/> to bring any back.
    /// </summary>
    public static class InfoDialogSuppression
    {
        /// <summary>True if the user previously chose not to show this notice again.</summary>
        public static bool IsSuppressed(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            try
            {
                var list = new SharedSettingsStore().Load().SuppressedInfoDialogs;
                return list != null && list.Any(e => e.Key == key);
            }
            catch { return false; }
        }

        /// <summary>Records that <paramref name="key"/> should no longer be shown.</summary>
        public static void Suppress(string key, string title)
        {
            if (string.IsNullOrEmpty(key)) return;
            try
            {
                var store = new SharedSettingsStore();
                var s = store.Load();
                s.SuppressedInfoDialogs ??= new List<SuppressedInfoDialog>();
                if (s.SuppressedInfoDialogs.Any(e => e.Key == key)) return;
                s.SuppressedInfoDialogs.Add(new SuppressedInfoDialog { Key = key, Title = title ?? string.Empty });
                store.Save(s);
            }
            catch { /* suppression is best-effort; never block the UI */ }
        }

        /// <summary>Re-enables a previously suppressed notice (for the restore UI).</summary>
        public static void Restore(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            try
            {
                var store = new SharedSettingsStore();
                var s = store.Load();
                if (s.SuppressedInfoDialogs == null) return;
                int removed = s.SuppressedInfoDialogs.RemoveAll(e => e.Key == key);
                if (removed > 0) store.Save(s);
            }
            catch { }
        }

        /// <summary>
        /// Re-enables every suppressed notice. Returns the number cleared. Notices
        /// reappear until the user individually suppresses them again.
        /// </summary>
        public static int RestoreAll()
        {
            try
            {
                var store = new SharedSettingsStore();
                var s = store.Load();
                int count = s.SuppressedInfoDialogs?.Count ?? 0;
                if (count == 0) return 0;
                s.SuppressedInfoDialogs!.Clear();
                store.Save(s);
                return count;
            }
            catch { return 0; }
        }

        /// <summary>All currently suppressed notices, for a restore/management screen.</summary>
        public static IReadOnlyList<SuppressedInfoDialog> ListSuppressed()
        {
            try
            {
                return new SharedSettingsStore().Load().SuppressedInfoDialogs?.ToList()
                       ?? (IReadOnlyList<SuppressedInfoDialog>)Array.Empty<SuppressedInfoDialog>();
            }
            catch { return Array.Empty<SuppressedInfoDialog>(); }
        }
    }
}
