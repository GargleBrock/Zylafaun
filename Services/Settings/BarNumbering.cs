using System;

namespace Zylafaun.Services.Settings;

/// <summary>
/// How often a bar number is shown (D568, his order 2026-12-05: "In settings, add an entry for
/// how frequently the numbers appear. Add a checkbox if this is to apply to the piano roll.").
/// Chosen in the Settings window's "Bar numbers" list; kept in the shared settings by name.
/// </summary>
public enum BarNumberInterval
{
    /// <summary>Every bar has its number.</summary>
    EveryBar = 0,

    /// <summary>Bar 1 and every second bar (2, 4, 6 …).</summary>
    EverySecondBar = 1,

    /// <summary>Bar 1 and every fourth bar (4, 8, 12 …).</summary>
    EveryFourthBar = 2,

    /// <summary>Bar 1 and every fifth bar (5, 10, 15 …).</summary>
    EveryFifthBar = 3,

    /// <summary>Bar 1 and every tenth bar (10, 20, 30 …).</summary>
    EveryTenthBar = 4,

    /// <summary>The first bar of each line of the Notation. The piano roll has no lines and
    /// keeps a number on every bar under this choice.</summary>
    FirstBarOfEachLine = 5,
}

/// <summary>
/// The bar numbering in force (D568): where the Notation writes bar numbers in its span lane,
/// and, when the Settings window's "Also in the piano roll" box is ticked, where the piano roll
/// writes them in its bar-number lane. Read once a session from the shared settings; the
/// Settings window sets it on OK and says so through <see cref="Changed"/>, so an open Notation
/// and an open roll draw their numbers again at once.
/// </summary>
public static class BarNumbering
{
    private static BarNumberInterval? s_interval;
    private static bool s_inPianoRoll;

    /// <summary>Raised on the UI thread after the Settings window's OK has set new values.</summary>
    public static event EventHandler? Changed;

    /// <summary>How often a number is shown; every bar until a choice is saved.</summary>
    public static BarNumberInterval Interval
    {
        get
        {
            EnsureRead();
            return s_interval!.Value;
        }
    }

    /// <summary>True when the piano roll follows <see cref="Interval"/> too.</summary>
    public static bool InPianoRoll
    {
        get
        {
            EnsureRead();
            return s_inPianoRoll;
        }
    }

    private static void EnsureRead()
    {
        if (s_interval != null) return;
        var interval = BarNumberInterval.EveryBar;
        bool inRoll = false;
        try
        {
            var settings = new SharedSettingsStore().Load();
            interval = Read(settings);
            inRoll = settings.BarNumbersInPianoRoll;
        }
        catch { /* no settings file to read: every bar, the roll as it was */ }
        s_interval = interval;
        s_inPianoRoll = inRoll;
    }

    /// <summary>The choice <paramref name="settings"/> holds; every bar for an unknown value.</summary>
    public static BarNumberInterval Read(SharedSettings settings)
        => Enum.IsDefined(settings.BarNumberInterval) ? settings.BarNumberInterval : BarNumberInterval.EveryBar;

    /// <summary>Puts the values in force and tells the open windows.</summary>
    public static void Set(BarNumberInterval interval, bool inPianoRoll)
    {
        bool changed = s_interval != interval || s_inPianoRoll != inPianoRoll;
        s_interval = interval;
        s_inPianoRoll = inPianoRoll;
        if (changed) Changed?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>Tests only: forget the values in force, so the next read takes them from the file again.</summary>
    internal static void ResetForTests()
    {
        s_interval = null;
        s_inPianoRoll = false;
    }

    /// <summary>
    /// True when bar <paramref name="barNumber"/> (counted from 1) has its number under
    /// <paramref name="interval"/>. <paramref name="startsALine"/> says whether the bar is the
    /// first of a line of the Notation; it decides only under
    /// <see cref="BarNumberInterval.FirstBarOfEachLine"/>. Under every other choice bar 1 is
    /// numbered and then each bar whose number the interval divides.
    /// </summary>
    public static bool Shows(BarNumberInterval interval, int barNumber, bool startsALine)
    {
        if (barNumber < 1) return false;
        int every = interval switch
        {
            BarNumberInterval.EveryBar => 1,
            BarNumberInterval.EverySecondBar => 2,
            BarNumberInterval.EveryFourthBar => 4,
            BarNumberInterval.EveryFifthBar => 5,
            BarNumberInterval.EveryTenthBar => 10,
            BarNumberInterval.FirstBarOfEachLine => 0,
            _ => 1,
        };
        if (every == 0) return startsALine;
        return barNumber == 1 || barNumber % every == 0;
    }

    /// <summary>True when the Notation writes bar <paramref name="barNumber"/>'s number.</summary>
    public static bool ShowsInNotation(int barNumber, bool startsALine) => Shows(Interval, barNumber, startsALine);

    /// <summary>
    /// True when the piano roll writes bar <paramref name="barNumber"/>'s number at its ordinary
    /// zoom: every bar, unless the box "Also in the piano roll" is ticked; then as the Notation,
    /// except that the roll, having no lines, numbers every bar under "First bar of each line".
    /// </summary>
    public static bool ShowsInPianoRoll(int barNumber)
    {
        if (!InPianoRoll) return true;
        var interval = Interval;
        if (interval == BarNumberInterval.FirstBarOfEachLine) return true;
        return Shows(interval, barNumber, startsALine: false);
    }

    /// <summary>The words the Settings window's list shows for each choice.</summary>
    public static string Words(BarNumberInterval interval) => interval switch
    {
        BarNumberInterval.EveryBar => "Every bar",
        BarNumberInterval.EverySecondBar => "Every 2nd bar",
        BarNumberInterval.EveryFourthBar => "Every 4th bar",
        BarNumberInterval.EveryFifthBar => "Every 5th bar",
        BarNumberInterval.EveryTenthBar => "Every 10th bar",
        BarNumberInterval.FirstBarOfEachLine => "First bar of each line",
        _ => interval.ToString(),
    };
}
