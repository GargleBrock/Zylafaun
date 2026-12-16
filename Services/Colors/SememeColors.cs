using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Services.Colors
{
    /// <summary>
    /// What an attribute's palette button stands with and the color of its outline,
    /// read from the attribute's Sememe — its own symbol, the
    /// <see cref="ZyAttribute.PrimarySymbol"/> (D252 fifteenth amendment, his answer
    /// 2026-12-06 to "now that the Type is gone, what decides an attribute button's
    /// outline color on a palette, and which buttons stand together": "1. yes", the
    /// symbol group of its Sememe; one color per group, the buttons of a group
    /// together).
    /// <para>
    /// THE STANDING of a Sememe is the top-level symbol group holding it (MODES,
    /// METERS, TEMPO_MARKINGS, …). A Sememe in no group — Cadence, Tempo, Mode and the
    /// other symbols numbered 1000 to 1999, Rhythm, Melody and their neighbours —
    /// stands by itself: its standing is the symbol alone, so the attributes whose
    /// Sememe is Cadence stand together and those whose Sememe is Tempo stand
    /// together, each in a color of its own. That reading is the session's, named to
    /// him when built: his choice said "the symbol group", and the Sememes his
    /// attributes use (Cadence, Tempo) are in no group, so read literally every one of
    /// them would stand in one gray run. No Sememe (Undefined) has no standing and
    /// keeps the passive gray, as the attributes of no Type did.
    /// </para>
    /// <para>
    /// THE COLORS continue <see cref="AttributeTypeColors"/>' picks: the same picker,
    /// the same taken colors and candidates, asked for more. The picker never changes
    /// an earlier pick when more are asked for, so the asset types keep theirs exactly,
    /// and every
    /// standing's color is kept apart from them. The standings are picked in a fixed
    /// order: the top-level groups by number, then the symbols in no group by number.
    /// </para>
    /// <para>
    /// TWO STANDINGS TAKE AN ASSET TYPE'S COLOR: Rhythm the Rhythms' blue, RhythmicCells
    /// the Rhythmic Cells' violet (D252 sixteenth amendment). The rhythms and cells on a
    /// palette are attributes of those Sememes since 2026-12-13, and their buttons keep
    /// the colors they had as assets. The colors picked for those two standings are left
    /// unused, so no other standing's color changes.
    /// </para>
    /// </summary>
    public static class SememeColors
    {
        /// <summary>One standing: a top-level symbol group, or a symbol in no group.</summary>
        public readonly record struct Standing(ZySymbolGroup? Group, ZySymbol Symbol)
        {
            /// <summary>The key two buttons stand together by: "Group:MODES", "Sememe:Cadence".</summary>
            public string Key => Group != null ? "Group:" + Group.Name : "Sememe:" + Symbol;

            /// <summary>As a window shows it: "Modes", "Cadence".</summary>
            public string DisplayName => Group != null ? Group.DisplayName : Symbol.ToString();
        }

        private static readonly Lazy<IReadOnlyList<Standing>> Order = new(BuildOrder);
        private static readonly Lazy<IReadOnlyDictionary<string, RgbColor>> Table = new(BuildTable);

        /// <summary>
        /// The standing of a Sememe: its top-level group, or the symbol itself when it
        /// is in no group; null for Undefined and for a sentinel, which no attribute
        /// should hold.
        /// </summary>
        public static Standing? StandingOf(ZySymbol sememe)
        {
            if (sememe == ZySymbol.Undefined || ZySymbolGroups.IsSentinel(sememe)) return null;
            var group = ZySymbolGroups.TopLevelGroupOf(sememe);
            return group != null ? new Standing(group, default) : new Standing(null, sememe);
        }

        /// <summary>The outline color of a Sememe's buttons; the passive gray for none.</summary>
        public static RgbColor Of(ZySymbol sememe) =>
            StandingOf(sememe) is { } standing && Table.Value.TryGetValue(standing.Key, out var color)
                ? color
                : AttributeTypeColors.PassiveOutline;

        /// <summary>Every standing with its color, in the order they were picked.</summary>
        public static IReadOnlyList<KeyValuePair<Standing, RgbColor>> All() =>
            Order.Value.Select(s => KeyValuePair.Create(s, Table.Value[s.Key])).ToList();

        private static IReadOnlyList<Standing> BuildOrder()
        {
            var groups = ZySymbolGroups.TopLevel
                .OrderBy(g => (int)g.Begin)
                .Select(g => new Standing(g, default));
            var loose = Enum.GetValues<ZySymbol>()
                .Distinct()
                .Where(s => s != ZySymbol.Undefined && !ZySymbolGroups.IsSentinel(s)
                            && ZySymbolGroups.GroupOf(s) == null)
                .OrderBy(s => (int)s)
                .Select(s => new Standing(null, s));
            return groups.Concat(loose).ToList();
        }

        private static IReadOnlyDictionary<string, RgbColor> BuildTable()
        {
            int typeCount = AttributeTypeColors.All().Count;
            var standings = Order.Value;
            var picks = DistinctColorPicker.Pick(typeCount + standings.Count, AttributeTypeColors.Taken,
                DistinctColorPicker.CandidateGrid(
                    AttributeTypeColors.GridStep, AttributeTypeColors.MinLightness, AttributeTypeColors.MinChroma));

            var table = new Dictionary<string, RgbColor>(standings.Count);
            for (int i = 0; i < standings.Count && typeCount + i < picks.Count; i++)
                table[standings[i].Key] = picks[typeCount + i];

            // The kinds of asset that became attributes on a palette keep the colors
            // their buttons had (D252 sixteenth amendment), and every asset class made an
            // attribute since takes the color of its asset type the same way (D252
            // seventeenth amendment). Cadence keeps the color it has had as a Sememe
            // since D252 fifteenth; Idiom, which has no asset type, keeps its own pick.
            table[new Standing(null, ZySymbol.Rhythm).Key] = AttributeTypeColors.Of(AttributeType.Rhythms);
            table[new Standing(null, ZySymbol.RhythmicCells).Key] = AttributeTypeColors.Of(AttributeType.RhythmicCells);
            table[new Standing(null, ZySymbol.Meter).Key] = AttributeTypeColors.Of(AttributeType.Meters);
            table[new Standing(null, ZySymbol.Melody).Key] = AttributeTypeColors.Of(AttributeType.Melodies);
            table[new Standing(null, ZySymbol.CounterpointAgent).Key] = AttributeTypeColors.Of(AttributeType.CounterpointAgents);
            table[new Standing(null, ZySymbol.Motif).Key] = AttributeTypeColors.Of(AttributeType.Motifs);
            table[new Standing(null, ZySymbol.Row).Key] = AttributeTypeColors.Of(AttributeType.Rows);
            table[new Standing(null, ZySymbol.IdeeFixe).Key] = AttributeTypeColors.Of(AttributeType.IdeeFixe);
            table[new Standing(null, ZySymbol.Leitmotif).Key] = AttributeTypeColors.Of(AttributeType.Leitmotifs);
            table[new Standing(null, ZySymbol.Tuning).Key] = AttributeTypeColors.Of(AttributeType.Tunings);
            return table;
        }
    }
}
