using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PalestrinaAnalysis;
using Zylafaun.Services.Analysis.Harmony;

namespace SonoritySequence;

/// <summary>One sonority class under the commission's definition: the pitch-class set's
/// root-position identity, named root + form, with octave, voicing, ordering and doubling
/// erased before classification.</summary>
public sealed class SonorityClass
{
    public required string Label;      // "G Major Triad", "E Minor Third", "D alone", ...
    public int RootPc = -1;
    public required string Form;       // the analyzer's ChordName, or "single tone"
    public bool Refused;               // the analyzer threw for this set

    /// <summary>The ROOT-BASIS tag (his order 2026-08-19, graded per his acceptance): what
    /// kind of construction the root was read from, because root authority differs by
    /// construction — a triad's root is a solid fact, a bare second's is close to noise.
    /// Values: "triad-or-larger" | "fifth-dyad" | "fourth-dyad" | "third-or-sixth-dyad" |
    /// "second-or-seventh-dyad" | "tritone-dyad" (rootless in the Hindemith system) |
    /// "single-tone". Computed from the canonical voicing (ascending within one octave),
    /// the same erasure the class name is computed from.</summary>
    public required string RootBasis;

    /// <summary>True for the constructions whose root is firm enough to found a root-motion
    /// statement: triads and larger, and the perfect fifth and fourth dyads. The headline
    /// root-motion matrix restricts to transitions between strong-rooted classes.</summary>
    public bool StrongRoot => RootBasis is "triad-or-larger" or "fifth-dyad" or "fourth-dyad";
}

/// <summary>Names pitch-class sets through the app's own Hindemith harmonic analyzer
/// (Services/Analysis/Harmony), per the commission: the class is the root-position form the
/// analyzer assigns — root plus quality — used AS-IS, no second root-finder. Two moments are
/// the same class when their sets yield the same root and form; inversions of one triad are
/// therefore one class by construction, because the pitch-class set is canonicalized (each
/// distinct pitch class voiced once, ascending within one octave) before the analyzer sees it.
///
/// The analysis runs the D25 saved-asset call (TotalAnalysis) on the PRISTINE DEFAULT analyzer
/// asset — the same configuration the tension battery published on — with a C-major key as the
/// spelling substrate (the D26 pattern: the key spells, the root and name follow interval
/// content). A single pitch class is below the analyzer's two-pitch contract and is classed
/// "single tone" on its own pitch class, no analyzer call.</summary>
public static class Classing
{
    static readonly Dictionary<string, SonorityClass> Cache = new();
    static DissonanceProfile _profile = null!;
    static KeyDiatonic _key = null!;
    public static int Refusals;

    public static void Configure()
    {
        HarmonicAnalysisService.EnsureInitialized();
        _profile = DissonanceProfile.CreateDefault();
        _key = HarmonicAnalysisService.CreateKeyFromPitchClass(0, "Major")!;
    }

    public static SonorityClass Get(int[] pcs)
    {
        string key = string.Join(",", pcs);
        if (Cache.TryGetValue(key, out var cached)) return cached;

        SonorityClass c;
        if (pcs.Length == 1)
        {
            c = new SonorityClass
            {
                Label = SkeletonBuilder.NameOfPc(pcs[0]) + " alone",
                RootPc = pcs[0],
                Form = "single tone",
                RootBasis = "single-tone",
            };
        }
        else
        {
            // Canonical voicing: one octave, ascending — the erasure of octave placement,
            // voicing, ordering and doubling the commission's class definition requires.
            int[] midis = pcs.Select(pc => 60 + pc).OrderBy(m => m).ToArray();
            string basis = RootBasisOf(pcs);
            // D101 second amendment (2026-12-22): the analyzer's note-order rule reads the order
            // of the sounding notes, and this voicing has none (ordering is erased above). The
            // rule is suspended for this call, so a class is named as it was before the rule.
            bool suspendedBefore = HarmonicAnalyzer.NoteOrderRuleSuspendedOnThisThread;
            HarmonicAnalyzer.NoteOrderRuleSuspendedOnThisThread = true;
            try
            {
                var rec = HarmonicAnalysisService.TotalAnalysis(_profile, midis, _key);
                int rootPc = rec.ChordRoot is { } root ? ((root.Midi % 12) + 12) % 12 : -1;
                // The analyzer's name table answers "?" for combinations it has no name for.
                // Two different unnamed sets must stay two classes, so an unnamed form keeps
                // its pitch-class set as its identity.
                string form = rec.ChordName is { Length: > 0 } n && n != "?"
                    ? n : "unnamed {" + PcSetText(pcs) + "}";
                c = new SonorityClass
                {
                    Label = rootPc >= 0 ? $"{SkeletonBuilder.NameOfPc(rootPc)} {form}" : form,
                    RootPc = rootPc,
                    Form = form,
                    RootBasis = basis,
                };
            }
            catch (Exception)
            {
                Refusals++;
                c = new SonorityClass
                {
                    Label = "refused {" + PcSetText(pcs) + "}",
                    Form = "refused",
                    Refused = true,
                    RootBasis = basis,
                };
            }
            finally { HarmonicAnalyzer.NoteOrderRuleSuspendedOnThisThread = suspendedBefore; }
        }
        Cache[key] = c;
        return c;
    }

    public static string PcSetText(int[] pcs) =>
        string.Join(" ", pcs.Select(SkeletonBuilder.NameOfPc));

    /// <summary>The Hindemith reading of a SOUNDING voicing (actual midi pitches, doublings
    /// included, ascending) — root pitch class, best-interval rank (lower = the root founded
    /// on a stronger interval), and the analyzer's numeric root strength. Unlike
    /// <see cref="Get"/>, nothing is canonicalized: the harmonic-cogency battery measures these
    /// as parameters of the sonority as voiced in the score (his commission 2026-09-06), beside
    /// — never instead of — the C81 score-read root. Returns (-1, -1, -1) for fewer than two
    /// pitches or an analyzer refusal.</summary>
    public static (int RootPc, double Rank, double Strength) HindemithSounding(int[] midis)
    {
        if (midis.Length < 2) return (-1, -1, -1);
        string key = string.Join(",", midis);
        if (SoundingCache.TryGetValue(key, out var cached)) return cached;
        (int, double, double) v;
        try
        {
            var rec = HarmonicAnalysisService.TotalAnalysis(_profile, midis, _key);
            v = (rec.HindemithRootPc, rec.HindemithRootRank, rec.RootStrength);
        }
        catch (Exception ex)
        {
            v = (-1, -1, -1);
            // A refusal is a data-bearing event, not a private one (the cogency window
            // draws a gap here and the user has no way to learn why): one line per
            // DISTINCT voicing — the cache guarantees no repeats.
            Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                "HindemithRefusal", $"voicing [{key}]: {ex.Message}");
        }
        SoundingCache[key] = v;
        return v;
    }
    static readonly Dictionary<string, (int, double, double)> SoundingCache = new();

    /// <summary>The root-basis tag from the canonical voicing. For a dyad the interval is
    /// the ascending distance between the two pitch classes as canonically voiced (lower pc
    /// to higher pc within one octave) — the same voicing the analyzer named the class from,
    /// so tag and name always describe the same object.</summary>
    static string RootBasisOf(int[] pcs)
    {
        if (pcs.Length >= 3) return "triad-or-larger";
        int d = pcs[1] - pcs[0];         // pcs sorted ascending, both 0..11, so d in 1..11
        return d switch
        {
            7 => "fifth-dyad",
            5 => "fourth-dyad",
            6 => "tritone-dyad",
            3 or 4 or 8 or 9 => "third-or-sixth-dyad",
            _ => "second-or-seventh-dyad",
        };
    }
}
