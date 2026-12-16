using System;

namespace Zylafaun.Services.Settings;

/// <summary>
/// Whether a part named for the alto voice (Alto, Contralto, Altus, Alt) opens in the alto
/// clef on the Notation (D552 sixth amendment, his words 2026-12-11: "The alto should really
/// have a C clef, but some people have problems with that. Can we make that an option in
/// settings?"). Chosen in the Settings window's box "Alto voices in the alto clef"; off as
/// shipped. Read once a session from the shared settings; the Settings window sets it on OK
/// and says so through <see cref="Changed"/>, so an open Notation draws its clefs again.
/// </summary>
public static class AltoClefChoice
{
    private static bool? s_inForce;

    /// <summary>Raised on the UI thread after the Settings window's OK has set a new value.</summary>
    public static event EventHandler? Changed;

    /// <summary>True when an alto voice opens in the alto clef; false until the box is ticked.</summary>
    public static bool InForce
    {
        get
        {
            if (s_inForce == null)
            {
                bool inForce = false;
                try { inForce = new SharedSettingsStore().Load().AltoVoiceInAltoClef; }
                catch { /* no settings file to read: off */ }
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
