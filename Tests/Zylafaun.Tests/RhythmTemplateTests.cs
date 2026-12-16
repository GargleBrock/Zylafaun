using System;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Rhythms;
using Zylafaun.Services;
using Zylafaun.Services.Generators.Periodicity;

namespace Zylafaun.Tests;

/// <summary>
/// The CELL library (ruling D213, 2026-08-22): 49 cells, each an ordered sequence of
/// event lengths and nothing else - the six rhythmic modes, the eighteen classical feet,
/// three sub-measure figures, four dotted, the two dotted D244 added and the sixteen
/// triplet cells D249 added. The catalog geometries are the complete-catalog
/// specification's §§44-46 and §48 - its normalized short=1/long=2 units, which is the
/// form a cell keeps. A cell carries no meter, no bar count and no accents, so there is
/// nothing else here to assert. What bounds a cell is its EVENT COUNT and not its
/// duration (D254, 2026-08-28).
/// </summary>
public class RhythmCellLibraryTests
{
    private static RhythmCell CellNamed(string name) =>
        SystemRhythmCells.All.Single(c => c.Name == name);

    [Theory]
    [InlineData("Rhythmic Mode I (Trochee)", new[] { 2, 1 })]
    [InlineData("Rhythmic Mode II (Iamb)", new[] { 1, 2 })]
    [InlineData("Rhythmic Mode III (Dactyl)", new[] { 2, 1, 1 })]
    [InlineData("Rhythmic Mode IV (Anapest)", new[] { 1, 1, 2 })]
    [InlineData("Rhythmic Mode V (Spondee)", new[] { 2, 2 })]
    [InlineData("Rhythmic Mode VI (Tribrach)", new[] { 1, 1, 1 })]
    [InlineData("Iamb", new[] { 1, 2 })]
    [InlineData("Trochee", new[] { 2, 1 })]
    [InlineData("Dactyl", new[] { 2, 1, 1 })]
    [InlineData("Anapest", new[] { 1, 1, 2 })]
    [InlineData("Spondee", new[] { 2, 2 })]
    [InlineData("Tribrach", new[] { 1, 1, 1 })]
    [InlineData("Amphibrach", new[] { 1, 2, 1 })]
    [InlineData("Amphimacer", new[] { 2, 1, 2 })]
    [InlineData("Bacchius", new[] { 1, 2, 2 })]
    [InlineData("Antibacchius", new[] { 2, 2, 1 })]
    [InlineData("Molossus", new[] { 2, 2, 2 })]
    [InlineData("Choriamb", new[] { 2, 1, 1, 2 })]
    [InlineData("Ionic Major", new[] { 2, 2, 1, 1 })]
    [InlineData("Ionic Minor", new[] { 1, 1, 2, 2 })]
    [InlineData("Paeon I", new[] { 2, 1, 1, 1 })]
    [InlineData("Paeon II", new[] { 1, 2, 1, 1 })]
    [InlineData("Paeon III", new[] { 1, 1, 2, 1 })]
    [InlineData("Paeon IV", new[] { 1, 1, 1, 2 })]
    [InlineData("Scotch Snap", new[] { 1, 3 })]
    [InlineData("Gallop", new[] { 2, 1, 1 })]
    [InlineData("Reverse Gallop", new[] { 1, 1, 2 })]
    public void EachCell_HasItsCatalogLengths(string name, int[] lengths)
    {
        Assert.Equal(lengths, CellNamed(name).Lengths);
    }

    [Fact]
    public void TheLibraryHoldsFortyNineCells_EachNamedOnce()
    {
        var all = SystemRhythmCells.All;
        Assert.Equal(49, all.Count);
        Assert.Equal(all.Count, all.Select(c => c.Name).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void OnsetsAreTheRunningTotalsOfTheLengths()
    {
        Assert.Equal(new[] { 0, 2, 3 }, CellNamed("Dactyl").Onsets);
        Assert.Equal(new[] { 0, 1 }, CellNamed("Scotch Snap").Onsets);
        Assert.Equal(new[] { 0, 2, 4 }, CellNamed("Molossus").Onsets);

        foreach (var cell in SystemRhythmCells.All)
        {
            Assert.Equal(cell.EventCount, cell.Onsets.Length);
            Assert.Equal(0, cell.Onsets[0]);
            int last = cell.Onsets.Length - 1;
            Assert.Equal(cell.TotalUnits, cell.Onsets[last] + cell.Lengths[last]);
        }
    }

    /// <summary>
    /// D254: what makes a cell SHORT is its EVENT COUNT, not its length. A cell holds at
    /// most eight events; nothing about its duration is bounded. The old TotalUnits bound
    /// of 2 to 6 is gone (ISS-185): TotalUnits counts steps on each cell's own lattice,
    /// which is the authored unit for a plain cell and a derived divisor for a tuplet one,
    /// so it was never comparable between cells and never measured length.
    /// </summary>
    [Fact]
    public void EveryCellIsShort_AndItsLengthsAreReal()
    {
        foreach (var cell in SystemRhythmCells.All)
        {
            Assert.InRange(cell.EventCount, 2, 8);
            Assert.All(cell.Lengths, length => Assert.True(length >= 1));
        }
    }

    [Fact]
    public void ACellRefusesAnEmptyDefinition()
    {
        Assert.Throws<ArgumentException>(() => RhythmCell.FromLengths("Nothing"));
        Assert.Throws<ArgumentOutOfRangeException>(() => RhythmCell.FromLengths("Zero", 1, 0));
        Assert.Throws<ArgumentException>(() => RhythmCell.FromLengths("  ", 1, 1));
    }

    /// <summary>
    /// D254 first amendment: thirty-two events is the ceiling for ANY cell, the ones the
    /// user authors included, and both factories hold it. The shipped library's tighter
    /// eight is asserted separately, above.
    /// </summary>
    [Fact]
    public void ACellRefusesMoreThanThirtyTwoEvents()
    {
        Assert.Equal(32, RhythmCell.MaximumEvents);

        var thirtyTwo = Enumerable.Repeat(1, RhythmCell.MaximumEvents).ToArray();
        Assert.Equal(RhythmCell.MaximumEvents, RhythmCell.FromLengths("At the limit", thirtyTwo).EventCount);

        var thirtyThree = Enumerable.Repeat(1, RhythmCell.MaximumEvents + 1).ToArray();
        Assert.Throws<ArgumentException>(() => RhythmCell.FromLengths("One too many", thirtyThree));

        var notes = Enumerable.Repeat(Duration.FromMetric(new MetricLength(8)), RhythmCell.MaximumEvents + 1).ToArray();
        Assert.Throws<ArgumentException>(() => RhythmCell.FromNotes("One too many, notated", 8, notes));
    }
}

/// <summary>
/// The TRADITIONAL RHYTHM library (ruling D213 and its third amendment): 17 rhythms,
/// each a measure or more, carrying its meter and an absolute accent level per attack.
/// </summary>
public class TraditionalRhythmLibraryTests
{
    private static RhythmAsset RhythmNamed(string name) =>
        SystemTraditionalRhythms.All.Single(r => r.ResourceNameId == name);

    private static int[] OnsetsOf(string name) =>
        RhythmNamed(name).Onsets.Select(o => o.Index).ToArray();

    [Theory]
    // The four the tradition notates as one 2/4 bar (D213 third amendment).
    [InlineData("Tresillo", 8, new[] { 0, 3, 6 })]
    [InlineData("Habanera", 8, new[] { 0, 3, 4, 6 })]
    [InlineData("Cinquillo", 8, new[] { 0, 2, 3, 5, 6 })]
    [InlineData("Alla Zoppa", 4, new[] { 0, 1, 3 })]
    // Afro-Caribbean and Latin-derived.
    [InlineData("Double Tresillo", 16, new[] { 0, 3, 6, 9, 12, 14 })]
    [InlineData("Son Clave 3-2", 16, new[] { 0, 3, 6, 10, 12 })]
    [InlineData("Son Clave 2-3", 16, new[] { 2, 4, 8, 11, 14 })]
    [InlineData("Rumba Clave 3-2", 16, new[] { 0, 3, 7, 10, 12 })]
    [InlineData("Rumba Clave 2-3", 16, new[] { 2, 4, 8, 11, 15 })]
    [InlineData("6/8 Clave Son", 12, new[] { 0, 2, 4, 7, 9 })]
    [InlineData("Bembe Bell Timeline", 12, new[] { 0, 2, 4, 5, 7, 9, 11 })]
    // Jazz and popular.
    // Re-phased by D276's second amendment: an eighth rest opens the measure
    // (UpbeatPositions 1, asserted by its own fact below).
    [InlineData("Charleston", 8, new[] { 1, 4 })]
    [InlineData("Reverse Charleston", 8, new[] { 1, 4 })]
    [InlineData("Four-on-the-Floor Pattern", 16, new[] { 0, 4, 8, 12 })]
    [InlineData("Two-Beat Pattern", 16, new[] { 0, 8 })]
    [InlineData("Backbeat Pattern", 16, new[] { 4, 12 })]
    public void EachTraditionalRhythm_HasItsCatalogGeometry(string name, int cycleUnits, int[] onsets)
    {
        Assert.Equal(cycleUnits, RhythmNamed(name).TotalPositions);
        Assert.Equal(onsets, OnsetsOf(name));
    }

    [Fact]
    public void TheCharleston_BeginsOnTheUpbeat_AndTheFieldSurvivesTheStore()
    {
        // D276 second amendment: the Charleston is cyclically anacrustic — one
        // lattice position of rest opens its measure, and the encoding survives a
        // round trip through the registry's JSON. Every other shipped rhythm
        // begins on the downbeat until he rules otherwise.
        var charleston = RhythmNamed("Charleston");
        Assert.Equal(1, charleston.UpbeatPositions);
        Assert.All(SystemTraditionalRhythms.All.Where(r => r.ResourceNameId != "Charleston"),
            r => Assert.Equal(0, r.UpbeatPositions));

        var reloaded = RhythmAssetRegistry.DeserializeAssets(
            RhythmAssetRegistry.SerializeAssets(new[] { charleston }));
        Assert.Equal(1, Assert.Single(reloaded).UpbeatPositions);
    }

    [Fact]
    public void AnUpbeatDisagreeingWithTheGrid_IsRefused()
    {
        // The validation rule: the first attack must sit exactly where the opening
        // rest ends.
        var levels = new int[8];
        levels[2] = 1;
        Assert.Throws<ArgumentException>(() => RhythmAsset.FromLevelGrid(
            "Bad Upbeat", new TimeSignature(4, 4), 1, 8, levels, upbeatPositions: 1));
    }

    [Fact]
    public void TheLibraryHoldsSeventeenRhythms_EachCarryingAMeter_WithSystemProvenance()
    {
        var all = SystemTraditionalRhythms.All;
        Assert.Equal(17, all.Count);
        Assert.Equal(all.Count, all.Select(r => r.ResourceNameId).Distinct(StringComparer.Ordinal).Count());
        Assert.All(all, r => Assert.True(r.IsSystemRhythm));
        Assert.All(all, r => Assert.True(r.BarCount >= 1));
        Assert.All(all, r => Assert.True(r.Signature.Numerator > 0 && r.Signature.Denominator > 0));
    }

    [Fact]
    public void NoCellNameSurvivesInTheRhythmLibrary()
    {
        // D213: the two libraries are disjoint, and every cell name is retired from the
        // rhythm store so a copy seeded by an earlier build is removed.
        var cellNames = SystemRhythmCells.All.Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
        Assert.DoesNotContain(SystemTraditionalRhythms.All, r => cellNames.Contains(r.ResourceNameId));
        Assert.All(cellNames, name => Assert.Contains(name, SystemTraditionalRhythms.Retired));
    }

    [Fact]
    public void TheBoDiddleyBeat_IsNotALibraryEntry_AndItsGeometryIsCarriedOnceAsSonClave32()
    {
        // His ruling of 2026-08-20: the geometry is stored once and the beat's relation
        // to it is explained in the glossary instead.
        Assert.DoesNotContain(SystemTraditionalRhythms.All,
            r => r.ResourceNameId.Contains("Diddley", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(new[] { 0, 3, 6, 10, 12 }, OnsetsOf("Son Clave 3-2"));
    }

    [Theory]
    // Accents are ABSOLUTE (D213 third amendment) and stand only where the tradition puts
    // one the meter would not give. Scotch Snap's old accent went with it to the cell
    // library: it fell on the beat, so any meter reproduces it.
    [InlineData("Alla Zoppa", new[] { 1 })]
    [InlineData("Backbeat Pattern", new[] { 4, 12 })]
    public void AnAccentedRhythm_RaisesExactlyItsCatalogPositions(string name, int[] accented)
    {
        Assert.Equal(accented, RhythmNamed(name).Onsets.Where(o => o.Level > 1).Select(o => o.Index));
    }

    [Fact]
    public void EveryUnaccentedRhythm_IsLevelOneThroughout()
    {
        var accentBearing = new[] { "Alla Zoppa", "Backbeat Pattern", "Bossa-Nova Timeline" };
        foreach (var rhythm in SystemTraditionalRhythms.All.Where(r => !accentBearing.Contains(r.ResourceNameId)))
            Assert.All(rhythm.Onsets, o => Assert.Equal(1, o.Level));
    }

    [Theory]
    // The specification's InterOnsetUnits, read back off the built grid.
    [InlineData("Tresillo", new[] { 3, 3, 2 })]
    [InlineData("Cinquillo", new[] { 2, 1, 2, 1, 2 })]
    [InlineData("Son Clave 3-2", new[] { 3, 3, 4, 2, 4 })]
    [InlineData("Bembe Bell Timeline", new[] { 2, 2, 1, 2, 2, 2, 1 })]
    public void InterOnsetUnits_ReadBackFromTheGrid(string name, int[] expected)
    {
        var rhythm = RhythmNamed(name);
        var onsets = OnsetsOf(name);
        var gaps = new int[onsets.Length];
        for (int i = 0; i < onsets.Length; i++)
            gaps[i] = (i + 1 < onsets.Length ? onsets[i + 1] : rhythm.TotalPositions) - onsets[i];

        Assert.Equal(expected, gaps);
    }

    [Fact]
    public void BossaNovaTimeline_MatchesTheSpecification_AndItsRecipeRegeneratesIt()
    {
        var rhythm = RhythmNamed("Bossa-Nova Timeline");

        // Attacks at 0,3,6,10,13 of 16 sixteenths; accents 1,0,0,1,0 as grid levels
        // 2,1,1,2,1 under the 0-based mapping.
        Assert.Equal(new[] { 0, 3, 6, 10, 13 }, rhythm.Onsets.Select(o => o.Index));
        Assert.Equal(new[] { 2, 1, 1, 2, 1 }, rhythm.Onsets.Select(o => o.Level));

        // The attached recipe is not decoration: run it and the surface comes back. A
        // recipe records how ONE fixed rhythm was derived; it does not make this a
        // template.
        var run = RhythmRecipeRunner.Generate(rhythm.Recipe!);
        Assert.True(run.Success, run.FailureReason);
        Assert.Equal(new[] { 3, 3, 4, 3, 3 }, run.Rhythm!.Events.Select(e => e.Duration));
        Assert.Equal(new[] { 1, 0, 0, 1, 0 }, run.Rhythm!.Events.Select(e => e.Accent));
    }

    [Fact]
    public void EveryLatticePosition_DividesTheChrononClockExactly()
    {
        // A position width that truncates would silently shorten the rhythm. Chronons
        // divide by 3, 5 and 12 as well as by powers of two, so every catalog signature
        // and resolution must come out whole.
        foreach (var rhythm in SystemTraditionalRhythms.All)
        {
            Assert.True(rhythm.GridPositionChronons > 0, rhythm.ResourceNameId);
            Assert.Equal(rhythm.TotalChronons, rhythm.GridPositionChronons * (ulong)rhythm.TotalPositions);
        }
    }
}

/// <summary>
/// The stage-1 template realizer: determinism, hard constraints, the fidelity gate
/// on rotation, and the shipped Waltz template staying inside its own definition.
/// </summary>
public class RhythmTemplateRealizerTests
{
    // "Waltz 3/4" since D237 (2026-08-25) filled the catalog with the four meter
    // families in three denominations each; the 3/4 member is §30's Waltz unchanged.
    private static RhythmTemplate Waltz() => SystemRhythmTemplates.All.Single(t => t.Name == "Waltz 3/4");

    [Fact]
    public void SameSeedSameParameters_SameRealization()
    {
        var p = new RhythmTemplateParameters { ChoiceFreedom = 0.8 }; // chance in play, so the seed matters
        var a = RhythmTemplateRealizer.Realize(Waltz(), p, seed: 99);
        var b = RhythmTemplateRealizer.Realize(Waltz(), p, seed: 99);

        Assert.Equal(a.Onsets, b.Onsets);
        Assert.Equal(a.Accents, b.Accents);
    }

    [Fact]
    public void Waltz_StaysInsideItsOwnDefinition_OverManySeeds()
    {
        // §30, re-expressed without orchestration (D274): an event on beat 1 always,
        // and every other event on beat 2 or beat 3 — never anywhere else.
        for (ulong seed = 0; seed < 32; seed++)
        {
            var realization = RhythmTemplateRealizer.Realize(
                Waltz(), new RhythmTemplateParameters { ChoiceFreedom = 1.0 }, seed);

            Assert.Contains(0, realization.Onsets);
            Assert.All(realization.Onsets, o => Assert.Contains(o, new[] { 0, 2, 4 }));
            Assert.True(realization.Onsets.Count > 1, "the second stream struck nothing");
        }
    }

    [Fact]
    public void ChoiceFreedomZero_IgnoresTheSeed()
    {
        var p = new RhythmTemplateParameters { ChoiceFreedom = 0 };
        var a = RhythmTemplateRealizer.Realize(Waltz(), p, seed: 1);
        var b = RhythmTemplateRealizer.Realize(Waltz(), p, seed: 2);

        Assert.Equal(a.Onsets, b.Onsets);
    }

    // ── What a template produces: events with accents, and nothing else (D274) ──

    [Fact]
    public void ARealizationIsOneEventListWithOneAccentEach_Sorted_AndWithoutDuplicates()
    {
        var realization = RhythmTemplateRealizer.Realize(Waltz(), new RhythmTemplateParameters(), seed: 0);

        Assert.Contains(0, realization.Onsets);
        Assert.Equal(realization.Onsets.OrderBy(o => o), realization.Onsets);
        Assert.Equal(realization.Onsets.Distinct().Count(), realization.Onsets.Count);
        Assert.Equal(realization.Onsets.Count, realization.Accents.Count);
        Assert.All(realization.Accents, a => Assert.InRange(a, 1, 8));
    }

    [Fact]
    public void MetricAccents_PutTheDownbeatAboveTheOtherBeats()
    {
        var realization = RhythmTemplateRealizer.Realize(
            Waltz(),
            new RhythmTemplateParameters { AccentSource = RhythmAccentPattern.Metric },
            seed: 0);

        int downbeat = realization.Accents[realization.Onsets.ToList().IndexOf(0)];
        for (int i = 0; i < realization.Onsets.Count; i++)
            if (realization.Onsets[i] != 0)
                Assert.True(realization.Accents[i] < downbeat,
                    $"position {realization.Onsets[i]} accents {realization.Accents[i]}, "
                    + $"the downbeat only {downbeat}");
    }

    [Fact]
    public void CoincidenceDepthAccents_RiseWhereTheStreamsAgree()
    {
        // Two streams told to strike the SAME position: that event is the deepest and
        // takes the top level, and the events only one stream struck fall below it.
        var template = new RhythmTemplate
        {
            Name = "DepthProbe",
            Signature = new TimeSignature(4, 4),
            UnitsPerBeat = 1,
            StrongPositions = new[] { 0 },
            Streams = new TemplateOnsetStream[]
            {
                new()
                {
                    Sources = new TemplatePatternSource[]
                    {
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 0, 2 }, CycleUnits = 4 }
                    }
                },
                new()
                {
                    Sources = new TemplatePatternSource[]
                    {
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 0, 3 }, CycleUnits = 4 }
                    }
                }
            }
        };

        var realization = RhythmTemplateRealizer.Realize(
            template,
            new RhythmTemplateParameters { AccentSource = RhythmAccentPattern.CoincidenceDepth },
            seed: 0);

        Assert.Equal(new[] { 0, 2, 3 }, realization.Onsets);
        Assert.Equal(8, realization.Accents[0]);          // both streams struck position 0
        Assert.True(realization.Accents[1] < 8);          // one stream only
        Assert.True(realization.Accents[2] < 8);
    }

    [Fact]
    public void TheAccentRuleMovesTheAccentsAndNothingElse()
    {
        var metric = RhythmTemplateRealizer.Realize(
            Waltz(), new RhythmTemplateParameters { AccentSource = RhythmAccentPattern.Metric }, seed: 7);
        var depth = RhythmTemplateRealizer.Realize(
            Waltz(), new RhythmTemplateParameters { AccentSource = RhythmAccentPattern.CoincidenceDepth }, seed: 7);

        Assert.Equal(metric.Onsets, depth.Onsets);
    }

    [Fact]
    public void NoTemplateNamesAnythingThatWouldPlayIt()
    {
        // D274: no orchestration at this level. The type carries no name to hold one,
        // so this stands guard over the CATALOG — that no template smuggles a part
        // name back in through its own name or its tradition.
        string[] orchestration =
        {
            "bass", "chord", "drum", "snare", "kick", "hat", "voice", "guitar", "piano"
        };

        foreach (var template in SystemRhythmTemplates.All)
        {
            string text = (template.Name + " " + (template.Tradition ?? "")).ToLowerInvariant();
            foreach (string word in orchestration)
                Assert.DoesNotContain(word, text);
        }
    }

    [Fact]
    public void CellFidelityOne_ForbidsRotation_LowerFidelityAllowsIt()
    {
        // One source striking position 0 of a 4-unit cycle, but the role REQUIRES
        // an attack at position 1: only a rotation can satisfy it, and rotation is
        // open only below fidelity 1 (spec §27's quotation/seed distinction).
        RhythmTemplate Template() => new()
        {
            Name = "FidelityProbe",
            Signature = new TimeSignature(4, 4),
            UnitsPerBeat = 1,
            StrongPositions = new[] { 0 },
            Streams = new TemplateOnsetStream[]
            {
                new()
                {
                    AllowRotation = true,
                    Sources = new TemplatePatternSource[]
                    {
                        new() { Kind = PatternSourceKind.ExplicitPattern, Onsets = new[] { 0 }, CycleUnits = 4 }
                    },
                    RequireAttackAt = new[] { 1 }
                }
            }
        };

        Assert.Throws<InvalidOperationException>(() => RhythmTemplateRealizer.Realize(
            Template(), new RhythmTemplateParameters { CellFidelity = 1.0 }, seed: 0));

        var realized = RhythmTemplateRealizer.Realize(
            Template(), new RhythmTemplateParameters { CellFidelity = 0.5 }, seed: 0);
        Assert.Contains(1, realized.Onsets);
    }

    [Fact]
    public void NamedCellSource_TilesAcrossTheCycle()
    {
        // A 4-unit cell [0,1] over an 8-unit cycle lands at [0,1,4,5].
        var template = new RhythmTemplate
        {
            Name = "TileProbe",
            Signature = new TimeSignature(2, 4),
            UnitsPerBeat = 4,
            StrongPositions = new[] { 0, 4 },
            Streams = new TemplateOnsetStream[]
            {
                new()
                {
                    Sources = new TemplatePatternSource[]
                    {
                        new() { Kind = PatternSourceKind.NamedCell, CellName = "Probe", CycleUnits = 4 }
                    }
                }
            }
        };

        var realized = RhythmTemplateRealizer.Realize(
            template, new RhythmTemplateParameters(), seed: 0,
            cellOnsetsByName: name => name == "Probe" ? new[] { 0, 1 } : null);

        Assert.Equal(new[] { 0, 1, 4, 5 }, realized.Onsets);
    }

    [Fact]
    public void PeriodicInterferenceSource_IsACandidateLikeAnyOther()
    {
        // Spec §23/§44: interference generates geometry; the template judges it.
        var template = new RhythmTemplate
        {
            Name = "InterferenceProbe",
            Signature = new TimeSignature(4, 4),
            UnitsPerBeat = 3,
            StrongPositions = new[] { 0, 3, 6, 9 },
            Streams = new TemplateOnsetStream[]
            {
                new()
                {
                    Sources = new TemplatePatternSource[]
                    {
                        new() { Kind = PatternSourceKind.PeriodicInterference, Periods = new[] { 3, 4 } }
                    }
                }
            }
        };

        var realized = RhythmTemplateRealizer.Realize(template, new RhythmTemplateParameters(), seed: 0);
        // 3-against-4 over 12 units: 0,3,4,6,8,9.
        Assert.Equal(new[] { 0, 3, 4, 6, 8, 9 }, realized.Onsets);
    }
}
