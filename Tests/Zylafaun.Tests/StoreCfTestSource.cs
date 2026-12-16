using System;
using System.Linq;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Tests;

/// <summary>
/// The one place store-backed tests obtain a cantus-firmus asset from the LIVE
/// melody-asset store (ISS-112). Every result is gated by the well-formedness
/// check the counterpoint pipeline itself enforces (FormTreeBuilder: the last
/// phrase run must end exactly at TotalChronons), so an asset the user saves in
/// the app can never break the test suite — a malformed or unsuitable asset is
/// simply not returned, and the caller self-skips as it does on an empty store.
/// </summary>
internal static class StoreCfTestSource
{
    /// <summary>
    /// True when <paramref name="asset"/> can serve as a counterpoint CF: metric,
    /// recipe-bearing, and its phrase-run partition ends exactly at TotalChronons.
    /// </summary>
    public static bool IsWellFormedMetricCf(MelodyAsset asset)
    {
        if (asset.Recipe is null || asset.BarKind == SurfaceBarKind.Ametric)
            return false;

        try
        {
            var leaves = PhraseSpanExtractor.Extract(asset);
            return leaves.Count > 0 && leaves[^1].Span.End == asset.TotalChronons;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// The first (by name, case-insensitive) well-formed metric CF asset in the
    /// live store, or null — callers self-skip on null.
    /// </summary>
    public static MelodyAsset? FirstWellFormedMetricCf()
    {
        try
        {
            return MelodyAssetManager.Instance.GetAll()
                .Where(IsWellFormedMetricCf)
                .OrderBy(a => a.ResourceNameId, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// The named store asset when present and well-formed, or null — callers
    /// self-skip on null.
    /// </summary>
    public static MelodyAsset? WellFormedMetricCf(string resourceNameId)
    {
        try
        {
            var asset = MelodyAssetManager.Instance.Get(resourceNameId);
            return asset is not null && IsWellFormedMetricCf(asset) ? asset : null;
        }
        catch
        {
            return null;
        }
    }
}
