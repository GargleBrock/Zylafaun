using System;

namespace Zylafaun.Services.Settings;

/// <summary>
/// Whether the Notation highlights the part of the score covered by a node clicked in the
/// Navigator's tree (D515 fifth amendment, his words 2026-12-27: "have that highlighting feature
/// be an option in settings"). Chosen in the Settings window's box "Highlight clicked tree node";
/// on as shipped. Read once a session from the shared settings; the Settings window sets it on OK
/// and says so through <see cref="Changed"/>, so an open Notation draws or removes the highlight.
/// </summary>
public static class HighlightClickedTreeNode
{
    private static bool? s_inForce;

    /// <summary>Raised on the UI thread after the Settings window's OK has set a new value.</summary>
    public static event EventHandler? Changed;

    /// <summary>True when the highlight is drawn; true until the box is unticked.</summary>
    public static bool InForce
    {
        get
        {
            if (s_inForce == null)
            {
                bool inForce = true;
                try { inForce = new SharedSettingsStore().Load().HighlightClickedTreeNode; }
                catch { /* no settings file to read: on */ }
                s_inForce = inForce;
            }
            return s_inForce.Value;
        }
    }

    /// <summary>Puts the choice in force and tells the open windows.</summary>
    public static void Set(bool inForce)
    {
        bool changed = s_inForce != inForce;
        s_inForce = inForce;
        if (changed) Changed?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>Tests only: forget the choice in force, so the next read takes it from the file again.</summary>
    internal static void ResetForTests() => s_inForce = null;
}
