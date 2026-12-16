using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Services.Settings;

/// <summary>
/// Keeps the chant crotchet reference (D479, <see cref="ChantTempo"/>) between sessions in the
/// shared settings: restored once a session, when the Diatonic Modal Monophony Studio first
/// opens; written when a rhythm tuning page is accepted. A melody's recipe, applied after the
/// studio opens, still sets its own.
/// </summary>
public static class ChantTempoSettings
{
    private static bool s_restored;

    /// <summary>Sets <see cref="ChantTempo.CrotchetMilliseconds"/> from the shared settings,
    /// the first time it is called in a session; later calls do nothing.</summary>
    public static void RestoreOnce()
    {
        if (s_restored) return;
        s_restored = true;
        try
        {
            if (new SharedSettingsStore().Load().ChantCrotchetMilliseconds is double saved)
                ChantTempo.CrotchetMilliseconds = saved;
        }
        catch { }
    }

    /// <summary>Writes <see cref="ChantTempo.CrotchetMilliseconds"/> to the shared settings.</summary>
    public static void Persist()
    {
        try
        {
            var store = new SharedSettingsStore();
            var settings = store.Load();
            settings.ChantCrotchetMilliseconds = ChantTempo.CrotchetMilliseconds;
            store.Save(settings);
        }
        catch { }
    }
}
