using System.Collections.Generic;

namespace Zylafaun.Views.Controls.StyleTimeline;

/// <summary>
/// The Diatonic Modality style vocabulary — the research deliverable of
/// `Design, etc/DIATONIC_MODALITY_STYLE_TIMELINE.md` (2026-07-07) as data.
/// Mainline spine + concurrent regional lanes, c. 750–1750; every name is
/// academically standard, with its provenance class recorded. StationRefs tie
/// labels to the ISS-094 station chain and the ISS-093 triangle corners.
/// </summary>
public static class DiatonicModalityStyleCatalog
{
    /// <summary>The idiom this catalog belongs to (user naming ruling, 2026-07-07).</summary>
    public const string IdiomName = "Diatonic Modality";

    public static IReadOnlyList<StyleSpan> All { get; } = new List<StyleSpan>
    {
        // ── the mainline spine ──
        new(750,  900,  "Plainchant",                    "mainline", ProvenanceClass.Retrospective, StationRef: "Chant"),
        // The chant over a drone (ruling C211, his order 2026-12-28: "place it in our list of
        // styles before Organum, but it needs to be marked clearly that it's contended"). The
        // mark is in the name, so it stands wherever the name does. The years run to 900, the
        // Scolica enchiriadis, which describes it; that it was sung before is conjecture.
        new(750,  900,  "Drone (contended)",             "mainline", ProvenanceClass.Modern),
        new(890,  1080, "Early organum",                 "mainline", ProvenanceClass.Contemporary,  StationRef: "ParallelOrganum"),
        new(1080, 1160, "Aquitanian polyphony",          "mainline", ProvenanceClass.Modern),
        new(1160, 1250, "Notre Dame polyphony",          "mainline", ProvenanceClass.Modern,        StationRef: "NotreDameDiscant"),
        new(1250, 1320, "Ars antiqua",                   "mainline", ProvenanceClass.Retrospective),
        new(1315, 1377, "Ars nova",                      "mainline", ProvenanceClass.Contemporary,  StationRef: "IsorhythmicMotet"),
        // Narrow spans carry wheel-short labels; the full scholarly names
        // ("Ockeghem generation", "Burgundian — the Du Fay generation") live
        // in the design doc — the generation spans sit under the Franco-Flemish
        // umbrella lane, which carries the family name for them.
        // "Late Renaissance polyphony" (ruling C155 fourth amendment,
        // 2026-11-24; "Classical polyphony" until then) is the entry that holds
        // Palestrina, Byrd and Lassus. It is the longest name over the shortest
        // span, 26 letters over 50 years, and it set the wheel's scale
        // (StyleTimelineControl.VisibleYears): a test holds every name here to
        // the width of its span, so a longer name or a shorter span fails it.
        new(1377, 1420, "Ars subtilior",                 "mainline", ProvenanceClass.Modern),
        new(1420, 1470, "Burgundian (Du Fay)",           "mainline", ProvenanceClass.Modern,        StationRef: "BurgundianFauxbourdon"),
        new(1450, 1560, "Franco-Flemish polyphony",      "mainline", ProvenanceClass.Modern,        StationRef: "FrancoFlemishImitation"),
        new(1450, 1485, "Ockeghem",                      "mainline", ProvenanceClass.Modern),
        new(1480, 1521, "Josquin",                       "mainline", ProvenanceClass.Modern,        StationRef: "FrancoFlemishImitation"),
        new(1520, 1560, "Gombert–Willaert",              "mainline", ProvenanceClass.Modern,        StationRef: "FrancoFlemishImitation"),
        new(1550, 1600, "Late Renaissance polyphony",    "mainline", ProvenanceClass.Modern,        StationRef: "Triangle"),
        new(1600, 1750, "Stile antico",                  "mainline", ProvenanceClass.Contemporary),

        // ── concurrent regional lanes ──
        new(1330, 1420, "Trecento polyphony",            "italian",  ProvenanceClass.Modern),
        new(1400, 1453, "Contenance angloise",           "english",  ProvenanceClass.Contemporary),
        new(1540, 1623, "English Tudor polyphony",       "english",  ProvenanceClass.Modern,        StationRef: "Triangle:Byrd"),
        new(1550, 1610, "Venetian school",               "venetian", ProvenanceClass.Modern),
        new(1550, 1620, "Roman school",                  "roman",    ProvenanceClass.Modern,        StationRef: "Triangle:Palestrina"),
    };
}
