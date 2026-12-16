using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D279 (2026-09-03): in a recitation (Sustained) word the above-tenor event is a
/// RETURNING ORNAMENT with the corpus-measured profile — departure weights govern
/// how far above the tenor the line leaves (corpus shares 55/34/11 for
/// step/third/wider), and continuation weights govern what a note above the tenor
/// does next (corpus shares 57/31/12 for return-to-tenor / stay-above /
/// pass-below). First amendment (2026-09-03, his overruling): the walker's
/// MEASURED OUTPUT fits those corpus shares — the conjunct budget and the
/// period-2 wobble bans yield inside the ornament, and the knob defaults are
/// calibrated to the fit. These are walker knobs (WalkerRecitationParameters),
/// per-unit overridable per D229.
/// </summary>
public class WalkerRecitationOrnamentTests
{
    private const int Mode = 1;
    private const int TenorDegree = 4; // mode 1: tenor A over final D

    /// <summary>Aggregates ornament transition counts over modes 1–8 × <paramref name="seeds"/>
    /// walks, the same sweep the defaults were calibrated on.</summary>
    private static (long[] Depart, long[] Contin) MeasureShares(int seeds)
    {
        long[] depart = new long[3]; // step / third / wider
        long[] contin = new long[3]; // return / stay above / pass below
        for (int mode = 1; mode <= 8; mode++)
        {
            int tenor = Zylafaun.Services.Generators.GregorianChant.Modal
                .ModalContract.Get(mode).TenorDegree;
            for (int seed = 0; seed < seeds; seed++)
            {
                var w = StochasticWordGenerator.Generate(
                    mode, MelodicSegmentKind.Tenor, TextureState.SemiOrnate,
                    null, 10, new Random(seed));
                if (w.IsDefaultOrEmpty) continue;
                for (int i = 0; i + 1 < w.Length; i++)
                {
                    if (w[i] == tenor && w[i + 1] > tenor)
                    {
                        int rise = w[i + 1] - tenor;
                        depart[rise == 1 ? 0 : rise == 2 ? 1 : 2]++;
                    }
                    if (w[i] > tenor)
                        contin[w[i + 1] == tenor ? 0 : w[i + 1] > tenor ? 1 : 2]++;
                }
            }
        }
        return (depart, contin);
    }

    private static void AssertShare(long count, long total, double target, string name)
    {
        double share = (double)count / total;
        Assert.True(Math.Abs(share - target) <= 0.10,
            $"{name} share {share:F3} should fit the corpus's {target:F2} (±0.10), n={total}");
    }

    [Fact]
    public void OrnamentShares_FitTheCorpusProfile()
    {
        // The amendment's obligation itself: measured over the calibration sweep,
        // every departure and continuation share lands on the corpus (±0.10 —
        // the sweep is deterministic; the margin covers recalibration drift).
        // Since 2026-09-04 (audit 2001) the DEPARTURE RATE is fitted too: the
        // corpus's recitation-like words leave the tenor upward on 15.1% of
        // tenor notes; the count floor below doubles as the rate guard
        // (250 seeds × 8 modes × ~9 k tenor notes ⇒ ~1.4 k departures on fit).
        var (depart, contin) = MeasureShares(250);

        long dn = depart[0] + depart[1] + depart[2];
        Assert.True(dn > 1000,
            $"departure RATE collapsed: only {dn} upward departures over the sweep " +
            "(the corpus-fit rate yields ~1,400)");
        AssertShare(depart[0], dn, 0.55, "step-departure");
        AssertShare(depart[1], dn, 0.34, "third-departure");
        AssertShare(depart[2], dn, 0.11, "wide-departure");

        long cn = contin[0] + contin[1] + contin[2];
        Assert.True(cn > 100, $"too few above-tenor events to judge (n={cn})");
        AssertShare(contin[0], cn, 0.57, "return-to-tenor");
        AssertShare(contin[1], cn, 0.31, "stay-above");
        AssertShare(contin[2], cn, 0.12, "pass-below");
    }

    [Fact]
    public void ReturnWeight_MovesTheReturnShare()
    {
        // The knob must ACT: an overwhelming return weight versus a suppressed one
        // must move the aggregate return share substantially. The assertion is
        // relative, not absolute — the remaining hard grammar (leap healing after a
        // wide departure, and the like) still keeps either extreme off 0% and 100%.
        static double ReturnShare(double returnWeight)
        {
            var wp = new WalkerParameterOverrides
            {
                OrnamentReturnToTenorWeight = returnWeight
            }.Apply(WalkerParameters.Current);

            long returnTo = 0, other = 0;
            for (int seed = 0; seed < 200; seed++)
            {
                var word = StochasticWordGenerator.Generate(
                    Mode, MelodicSegmentKind.Tenor, TextureState.SemiOrnate,
                    null, 10, new Random(seed), parameters: wp);
                if (word.IsDefaultOrEmpty) continue;
                for (int i = 0; i + 1 < word.Length; i++)
                {
                    if (word[i] <= TenorDegree) continue;
                    if (word[i + 1] == TenorDegree) returnTo++;
                    else other++;
                }
            }
            long total = returnTo + other;
            Assert.True(total > 20, $"too few above-tenor events to judge (n={total})");
            return (double)returnTo / total;
        }

        double cranked = ReturnShare(200.0);
        double suppressed = ReturnShare(0.01);
        Assert.True(cranked > suppressed + 0.25,
            $"return share must follow the knob: cranked {cranked:F2} vs suppressed {suppressed:F2}");
    }

    [Fact]
    public void Overrides_PlumbEveryOrnamentKnob()
    {
        var ov = new WalkerParameterOverrides
        {
            OrnamentDepartStepWeight = 0.1,
            OrnamentDepartThirdWeight = 0.2,
            OrnamentDepartWideWeight = 0.3,
            OrnamentReturnToTenorWeight = 0.4,
            OrnamentStayAboveWeight = 0.5,
            OrnamentBelowTenorWeight = 0.6
        };
        Assert.False(ov.IsEmpty);

        var applied = ov.Apply(WalkerParameters.Current);
        Assert.Equal(0.1, applied.Recitation.OrnamentDepartStepWeight);
        Assert.Equal(0.2, applied.Recitation.OrnamentDepartThirdWeight);
        Assert.Equal(0.3, applied.Recitation.OrnamentDepartWideWeight);
        Assert.Equal(0.4, applied.Recitation.OrnamentReturnToTenorWeight);
        Assert.Equal(0.5, applied.Recitation.OrnamentStayAboveWeight);
        Assert.Equal(0.6, applied.Recitation.OrnamentBelowTenorWeight);
    }

    [Fact]
    public void RecitationWalk_IsSeedReproducible()
    {
        var a = StochasticWordGenerator.Generate(
            Mode, MelodicSegmentKind.Tenor, TextureState.SemiOrnate, null, 10, new Random(11));
        var b = StochasticWordGenerator.Generate(
            Mode, MelodicSegmentKind.Tenor, TextureState.SemiOrnate, null, 10, new Random(11));
        Assert.Equal(a.ToArray(), b.ToArray());
    }
}
