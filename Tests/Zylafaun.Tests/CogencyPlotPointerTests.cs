using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using Xunit;
using Zylafaun.Services.Analysis.Cogency;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// The Harmonic Flow Analysis plot's pointer (C91 fourteenth amendment, his report
/// 2026-11-02): over a stretch where no event was measured, the plot still reports a
/// place for the piano roll's cursor — the start of the bar under the pointer, never
/// earlier than the end of the event before it.
/// </summary>
public class CogencyPlotPointerTests
{
    private static CogencyEvent Event(ulong start, ulong end) => new(
        start, end, Measure: 1, Beat: 1, RootPc: 2, RootName: "D", Quality: "min", Position: "root",
        FifthPresent: true, Kind: "complete triad", Authority: 1, Degree: 0,
        HindemithRootPc: 2, HindemithRank: 1, HindemithStrength: 1,
        DissonanceRelease: false, DissonantCapture: false, DissonanceReleaseKind: "",
        EventsToClose: 0, ClosesAtPause: true,
        Prospect: double.NaN, Retrospect: double.NaN, Revelation: double.NaN, PieceSoFar: double.NaN,
        Contour: double.NaN, Stretch: 0);

    [Fact]
    public void BlankStretch_ReportsTheBarStart_NotBeforeThePreviousEventsEnd()
    {
        Exception? error = null;
        var reported = new List<ulong?>();
        var hovered = new List<int>();
        var t = new Thread(() =>
        {
            try
            {
                // Ten bars of 1000 chronons; events over [0, 1500) and [6000, 7000).
                var measurement = new CogencyMeasurement
                {
                    Mode = "Dorian", FinalPc = 2, Provenance = "",
                    Events = new[] { Event(0, 1500), Event(6000, 7000) },
                    Series = Array.Empty<CogencySeries>(),
                };
                var plot = new CogencyPlotControl();
                // The plot area is the width less its 34 + 30 pixel scale columns:
                // 1000 pixels, one pixel per 10 chronons.
                plot.Measure(new Size(1064, 300));
                plot.Arrange(new Rect(0, 0, 1064, 300));
                plot.SetMeasurement(measurement, 10_000,
                    Enumerable.Range(0, 10).Select(i => ((ulong)(i * 1000), i + 1)).ToList());
                plot.HoveredBlankChanged += (_, c) => reported.Add(c);
                plot.HoveredEventChanged += (_, i) => hovered.Add(i);

                double X(ulong chronon) => 34 + chronon / 10.0;
                plot.PointerAt(X(1200));   // on the first event
                plot.PointerAt(X(1800));   // bar 2, after the event: its end, 1500
                plot.PointerAt(X(3500));   // bar 4: its start
                plot.PointerAt(X(3900));   // the same bar: nothing new
                plot.PointerAt(X(6500));   // on the second event
                plot.PointerAt(X(8200));   // bar 9: its start
                plot.PointerAt(2);         // the left scale column: off the plot
            }
            catch (Exception ex) { error = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());

        Assert.Equal(new ulong?[] { 1500, 3000, null, 8000, null }, reported);
        Assert.Equal(new[] { 0, -1, 1, -1 }, hovered);
    }
}
