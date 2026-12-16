using System.Collections.Generic;
using System.Threading;
using Zylafaun.Services.Infrastructure.StochasticChant.UI;

namespace Zylafaun.Services.Generators.GregorianChant.Modal;

/// <summary>
/// D489: the participating tones a mode declares, on which a recitation word may recite as
/// well as on the reciting tone. They are what the Mode/Framework pane's Participating field
/// shows for the mode: the field hands them here as it changes (<see cref="Set"/>), since the
/// profile the pane edits may be a copy (after a recipe reload) rather than the working
/// profile in <see cref="ModePresetCatalog"/>; until the field has spoken for a mode, the
/// catalog's working profile is read (mode N at index N - 1, the mapping the recipe reload
/// uses). Every mode ships with none. The tones last the session (they are not saved with a
/// melody). Degrees from the final, as the pane takes them.
/// </summary>
public static class ModeParticipatingTones
{
    private static readonly IReadOnlySet<int> None = new HashSet<int>();
    private static readonly IReadOnlySet<int>?[] s_set = new IReadOnlySet<int>?[10];

    /// <summary>The participating tones of <paramref name="mode"/> (1–9); empty when none are
    /// declared or the mode is out of range.</summary>
    public static IReadOnlySet<int> For(int mode)
    {
        if (mode < 1 || mode >= s_set.Length) return None;
        if (Volatile.Read(ref s_set[mode]) is { } given) return given;
        var all = ModePresetCatalog.All;
        if (mode > all.Count) return None;
        var tones = all[mode - 1].Profile.ParticipatingTones;
        return tones is { Count: > 0 } ? new HashSet<int>(tones) : None;
    }

    /// <summary>D489 first amendment: every mode that declares a participating tone, for the
    /// generator version's recipe; null when none does.</summary>
    public static Dictionary<int, int[]>? Declared()
    {
        Dictionary<int, int[]>? declared = null;
        for (int mode = 1; mode < s_set.Length; mode++)
        {
            var tones = For(mode);
            if (tones.Count == 0) continue;
            declared ??= new Dictionary<int, int[]>();
            declared[mode] = [.. System.Linq.Enumerable.Order(tones)];
        }
        return declared;
    }

    /// <summary>D489 first amendment: a generator version's participating tones, restored
    /// whole — a mode not in <paramref name="declared"/> has none (null: none at all). The
    /// working profiles in <see cref="ModePresetCatalog"/> take them too, so the
    /// Mode/Framework pane shows them.</summary>
    public static void Restore(IReadOnlyDictionary<int, int[]>? declared)
    {
        var all = ModePresetCatalog.All;
        for (int mode = 1; mode < s_set.Length; mode++)
        {
            int[] tones = declared is not null && declared.TryGetValue(mode, out var given) ? given : [];
            Set(mode, tones);
            if (mode <= all.Count) all[mode - 1].Profile.ParticipatingTones = new HashSet<int>(tones);
        }
    }

    /// <summary>The Mode/Framework pane's field for <paramref name="mode"/> now reads
    /// <paramref name="tones"/> (empty: none).</summary>
    public static void Set(int mode, IEnumerable<int> tones)
    {
        if (mode < 1 || mode >= s_set.Length) return;
        var set = new HashSet<int>(tones);
        Volatile.Write(ref s_set[mode], set.Count > 0 ? set : None);
    }
}
