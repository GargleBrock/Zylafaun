using System;

namespace Zylafaun.Services.Settings;

/// <summary>
/// The unit a tempo is SHOWN in (D501, his order 2026-11-13: "In settings, we need to have a
/// radio button selection column. The first two members will be beats per minute and
/// milliseconds per Crochet. More will be added later with other idioms"). A new member is one
/// more value here, one more radio button in the Settings window's "Tempo shown as" column, and
/// one more arm in <see cref="TempoUnitSetting.FormatCrotchet"/>.
/// </summary>
public enum TempoUnit
{
    /// <summary>Crotchets a minute.</summary>
    BeatsPerMinute = 0,

    /// <summary>How long one crotchet lasts, in milliseconds.</summary>
    MillisecondsPerCrotchet = 1,
}

/// <summary>
/// The tempo unit in force, kept in the shared settings under <c>TempoUnit</c> by name. It
/// changes how a tempo READS, never the tempo itself. Read once a session; the Settings window
/// sets it on OK.
/// </summary>
public static class TempoUnitSetting
{
    private static TempoUnit? s_current;

    /// <summary>The unit in force; beats per minute until one is chosen.</summary>
    public static TempoUnit Current
    {
        get
        {
            if (s_current is { } known) return known;
            TempoUnit read = TempoUnit.BeatsPerMinute;
            try { read = Read(new SharedSettingsStore().Load()); } catch { }
            s_current = read;
            return read;
        }
        set => s_current = value;
    }

    /// <summary>The unit <paramref name="settings"/> names; beats per minute for none or an unknown name.</summary>
    public static TempoUnit Read(SharedSettings settings)
        => Enum.TryParse(settings.TempoUnit, out TempoUnit unit) && Enum.IsDefined(unit) ? unit : TempoUnit.BeatsPerMinute;

    /// <summary>A crotchet of <paramref name="milliseconds"/>, as text in the unit in force:
    /// "150 BPM" or "400 ms".</summary>
    public static string FormatCrotchet(double milliseconds) => FormatCrotchet(milliseconds, Current);

    /// <summary>A crotchet of <paramref name="milliseconds"/>, as text in <paramref name="unit"/>.</summary>
    public static string FormatCrotchet(double milliseconds, TempoUnit unit) => unit switch
    {
        TempoUnit.MillisecondsPerCrotchet => $"{milliseconds:0} ms",
        _ => milliseconds > 0 ? $"{60000.0 / milliseconds:0} BPM" : "- BPM",
    };
}
