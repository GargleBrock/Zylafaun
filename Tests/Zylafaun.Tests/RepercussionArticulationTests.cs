using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Stream A guards for "repercussion as articulation" — a single structural degree carrying
/// a sounding count (bistropha/tristropha) that expands into N soundings at realization
/// (the MULTIPLY time model), with the melodic skeleton left clean.
/// </summary>
public class RepercussionArticulationTests
{
    private const ulong Budget = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    // ── RepercussionExpansion (pure) ───────────────────────────────────────

    [Fact]
    public void Expansion_HasExpansion_OnlyWhenSomeCountExceedsOne()
    {
        Assert.False(RepercussionExpansion.HasExpansion(default));
        Assert.False(RepercussionExpansion.HasExpansion([]));
        Assert.False(RepercussionExpansion.HasExpansion([1, 1, 1]));
        Assert.True(RepercussionExpansion.HasExpansion([1, 3, 1]));
    }

    [Fact]
    public void Expansion_IndexMaps_TristrophaOnOpening()
    {
        var (structural, sub) = RepercussionExpansion.BuildIndexMaps([3, 1, 1, 1, 1], 5);
        Assert.Equal(new[] { 0, 0, 0, 1, 2, 3, 4 }, structural);
        Assert.Equal(new[] { 0, 1, 2, 0, 0, 0, 0 }, sub);
    }

    [Fact]
    public void Expansion_TailFlags_KeepOnlyStartOfNeume()
    {
        var src = new[]
        {
            ChantNoteFlags.StartOfWord | ChantNoteFlags.StartOfNeume | ChantNoteFlags.AccentWord,
            ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceFinal,
        };
        var (structural, sub) = RepercussionExpansion.BuildIndexMaps([3, 1], 2);
        var expanded = RepercussionExpansion.ExpandFlags(src, structural, sub);

        // First sounding keeps the structural note's full flags; tails keep StartOfNeume only.
        Assert.Equal(src[0], expanded[0]);
        Assert.Equal(ChantNoteFlags.StartOfNeume, expanded[1]);
        Assert.Equal(ChantNoteFlags.StartOfNeume, expanded[2]);
        Assert.Equal(src[1], expanded[3]); // the single E note is untouched
    }

    [Fact]
    public void Expansion_TailAccents_AreDampedGeometrically_WithFloor()
    {
        // A long run (count 5) with no floor decays geometrically …
        var (structural, sub) = RepercussionExpansion.BuildIndexMaps([5], 1);
        var noFloor = RepercussionExpansion.ExpandAccents(
            [1.0], structural, sub, tailDamping: 0.5, tailFloor: 0.0);
        Assert.Equal(1.0, noFloor[0], 6);
        Assert.Equal(0.5, noFloor[1], 6);
        Assert.Equal(0.0625, noFloor[4], 6); // 0.5^4 — would be near-inaudible

        // … but the floor keeps the later soundings of a recitation run audible.
        var floored = RepercussionExpansion.ExpandAccents(
            [1.0], structural, sub, tailDamping: 0.5, tailFloor: 0.5);
        Assert.Equal(1.0, floored[0], 6);
        Assert.Equal(0.5, floored[1], 6);
        Assert.Equal(0.5, floored[4], 6); // floored, not 0.0625
    }

    // ── Collapse (recitation-dial unification, Stream B) ──────────────────

    [Fact]
    public void Collapse_RunsOfIdenticalDegrees_BecomeSkeletonPlusCounts()
    {
        // A recitation drone into a cadence: A-A-A-G-F-E-D collapses to the clean
        // skeleton with the reciting-tone run captured as a count.
        var (skel, counts) = RepercussionExpansion.Collapse([4, 4, 4, 3, 2, 1, 0]);
        Assert.Equal(new[] { 4, 3, 2, 1, 0 }, skel);
        Assert.Equal(new[] { 3, 1, 1, 1, 1 }, counts);
    }

    [Fact]
    public void Collapse_NoRepeats_ReturnsEmptyCounts()
    {
        var (skel, counts) = RepercussionExpansion.Collapse([4, 3, 2, 1, 0]);
        Assert.Equal(new[] { 4, 3, 2, 1, 0 }, skel);
        Assert.True(counts.IsDefaultOrEmpty); // byte-identical: nothing repercusses
    }

    [Fact]
    public void Collapse_ThenExpand_RoundTripsToOriginalDegrees()
    {
        int[] original = { 4, 4, 4, 3, 2, 2, 0 };
        var (skel, counts) = RepercussionExpansion.Collapse([.. original]);
        var (sIdx, _) = RepercussionExpansion.BuildIndexMaps(counts, skel.Length);
        Assert.Equal(original, RepercussionExpansion.ExpandValues(skel, sIdx));
    }

    // ── D278: final-sounding extension ────────────────────────────────────

    [Fact]
    public void FinalSoundingExtension_ExtendsOnlyLastSoundingOfLongRun()
    {
        // Tristropha (count 3) + two singles: only the tristropha's LAST sounding
        // gains the increment. The increment is ABSOLUTE (D278 amendment: the
        // extension follows the run's velocity — a quick sounding gains
        // proportionally more than a long one; the run's count never reduces it).
        var (sIdx, subIdx) = RepercussionExpansion.BuildIndexMaps([3, 1, 1], 3);
        var durations = new ulong[] { 100, 100, 100, 100, 100 };
        RepercussionExpansion.ApplyFinalSoundingExtension(durations, sIdx, subIdx, 40, 3);
        Assert.Equal(new ulong[] { 100, 100, 140, 100, 100 }, durations);
    }

    [Fact]
    public void FinalSoundingExtension_BistrophaIsUntouched()
    {
        // "Greater than two in number" — a count-2 run is below the minimum.
        var (sIdx, subIdx) = RepercussionExpansion.BuildIndexMaps([2, 1], 2);
        var durations = new ulong[] { 100, 100, 100 };
        RepercussionExpansion.ApplyFinalSoundingExtension(durations, sIdx, subIdx, 40, 3);
        Assert.Equal(new ulong[] { 100, 100, 100 }, durations);
    }

    [Fact]
    public void FinalSoundingExtension_LongRunGetsTheSameIncrementAsATristropha()
    {
        // His exclusion, verbatim guard: the lengthening is NOT reduced because of
        // the length of the run — a count-5 run's last sounding gains exactly the
        // same increment as a tristropha's.
        var (sIdx3, subIdx3) = RepercussionExpansion.BuildIndexMaps([3], 1);
        var tristropha = new ulong[] { 100, 100, 100 };
        RepercussionExpansion.ApplyFinalSoundingExtension(tristropha, sIdx3, subIdx3, 40, 3);

        var (sIdx5, subIdx5) = RepercussionExpansion.BuildIndexMaps([5], 1);
        var longRun = new ulong[] { 100, 100, 100, 100, 100 };
        RepercussionExpansion.ApplyFinalSoundingExtension(longRun, sIdx5, subIdx5, 40, 3);

        Assert.Equal(140UL, tristropha[^1]);
        Assert.Equal(140UL, longRun[^1]);
    }

    [Fact]
    public void FinalSoundingExtension_ZeroIncrement_IsNoOp()
    {
        var (sIdx, subIdx) = RepercussionExpansion.BuildIndexMaps([4], 1);
        var durations = new ulong[] { 100, 100, 100, 100 };
        RepercussionExpansion.ApplyFinalSoundingExtension(durations, sIdx, subIdx, 0, 3);
        Assert.Equal(new ulong[] { 100, 100, 100, 100 }, durations);
    }

    [Fact]
    public void Parameters_PreD278Recipe_RehydratesAsNoOp_WhileDefaultIsActive()
    {
        // A recipe saved before the field existed carries no
        // FinalSoundingExtensionChronons — it must deserialize to the no-op 0 so
        // stored assets regenerate byte-identically. Fresh runs (Default) get an
        // eighth note.
        var old = System.Text.Json.JsonSerializer.Deserialize<RepercussionArticulationParameters>(
            "{\"Enabled\":true,\"CadentialTenorCount\":2,\"MaxRun\":3}");
        Assert.NotNull(old);
        Assert.Equal(0UL, old!.FinalSoundingExtensionChronons);
        Assert.Equal(3, old.FinalSoundingExtensionMinimumCount);
        // Corpus cell treatment (2026-09-04): the sampled-run probability likewise
        // rehydrates to the no-op 0. D527: the stored "CadentialTenorCount" (the retired
        // Direct Cadence's strophicus) names no field any more and is skipped on load.
        Assert.Equal(0.0, old.CadentialWordRunProbability);
        Assert.Equal(3, old.MaxRun);

        Assert.Equal(ChrononTime.CHRONONS_PER_EIGHTH_NOTE,
            RepercussionArticulationParameters.Default.FinalSoundingExtensionChronons);
        Assert.Equal(0.104, RepercussionArticulationParameters.Default.CadentialWordRunProbability);
    }

    [Fact]
    public void Process_Tristropha_LastSoundingIsExtended()
    {
        var prior = RepercussionArticulationParameters.Current;
        try
        {
            RepercussionArticulationParameters.Current =
                RepercussionArticulationParameters.Default; // +1 eighth on the run final
            var extended = new SchematicProcessor
            {
                Length = Budget, TargetChannel = 0, RhythmApproach = RhythmApproach.PseudoMetric
            };
            extended.Process(Cadence([3, 1, 1, 1, 1]));

            RepercussionArticulationParameters.Current =
                RepercussionArticulationParameters.Default with { FinalSoundingExtensionChronons = 0 };
            var plain = new SchematicProcessor
            {
                Length = Budget, TargetChannel = 0, RhythmApproach = RhythmApproach.PseudoMetric
            };
            plain.Process(Cadence([3, 1, 1, 1, 1]));

            var e = extended.Output!.Entries;
            var p = plain.Output!.Entries;
            Assert.Equal(p.Length, e.Length);

            // The tristropha's last sounding (expanded index 2) gains exactly one
            // eighth; every other sounding keeps its unextended duration.
            Assert.Equal(p[2].ChrononDuration + ChrononTime.CHRONONS_PER_EIGHTH_NOTE,
                e[2].ChrononDuration);
            for (int i = 0; i < p.Length; i++)
            {
                if (i == 2) continue;
                Assert.Equal(p[i].ChrononDuration, e[i].ChrononDuration);
            }
        }
        finally
        {
            RepercussionArticulationParameters.Current = prior;
        }
    }

    // ── ChantSchematic.IsValid ────────────────────────────────────────────

    [Fact]
    public void Schematic_IsValid_RejectsMismatchedOrSubOneCounts()
    {
        var baseS = new ChantSchematic { Degrees = [4, 3, 2, 1, 0], Mode = 1, FinalisMidi = 62 };

        Assert.True((baseS with { RepercussionCounts = [] }).IsValid);          // empty OK
        Assert.True((baseS with { RepercussionCounts = [3, 1, 1, 1, 1] }).IsValid);
        Assert.False((baseS with { RepercussionCounts = [3, 1, 1] }).IsValid);  // wrong length
        Assert.False((baseS with { RepercussionCounts = [0, 1, 1, 1, 1] }).IsValid); // count < 1
    }

    // ── SchematicProcessor expansion (realization) ────────────────────────

    private static ChantSchematic Cadence(ImmutableArray<int> reps)
        => new()
        {
            Degrees = [4, 3, 2, 1, 0], // A-G-F-E-D
            NoteFlags = ImmutableArray.Create(
                ChantNoteFlags.StartOfWord | ChantNoteFlags.StartOfNeume,
                ChantNoteFlags.StartOfNeume,
                ChantNoteFlags.StartOfNeume,
                ChantNoteFlags.StartOfNeume,
                ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceFinal),
            RepercussionCounts = reps,
            Mode = 1,
            FinalisMidi = 62,
            Texture = TextureState.SemiOrnate,
            SegmentKind = MelodicSegmentKind.Termination,
        };

    [Fact]
    public void Process_TristrophaOnTenor_ExpandsToSevenSoundings()
    {
        var sp = new SchematicProcessor
        {
            Length = Budget, TargetChannel = 0, RhythmApproach = RhythmApproach.PseudoMetric
        };
        sp.Process(Cadence([3, 1, 1, 1, 1]));

        Assert.NotNull(sp.Output);
        var entries = sp.Output.Entries;
        Assert.Equal(7, entries.Length);

        // First three soundings share the tenor pitch; then a strict descent.
        Assert.Equal(entries[0].MidiPitch, entries[1].MidiPitch);
        Assert.Equal(entries[0].MidiPitch, entries[2].MidiPitch);
        Assert.True(entries[2].MidiPitch > entries[3].MidiPitch);
        Assert.True(entries[3].MidiPitch > entries[4].MidiPitch);
        Assert.True(entries[4].MidiPitch > entries[5].MidiPitch);
        Assert.True(entries[5].MidiPitch > entries[6].MidiPitch);

        // ProgenitorLink: every sounding resolves to its structural slot; tails sub-indexed.
        Assert.Equal(new[] { 0, 0, 0, 1, 2, 3, 4 },
            entries.Select(e => e.ProgenitorLink!.Value.EntryIndex).ToArray());
        Assert.Equal(new[] { 0, 1, 2, 0, 0, 0, 0 },
            entries.Select(e => e.ProgenitorLink!.Value.AttackSubIndex).ToArray());

        // Every sounding is a real note (≥ an eighth).
        foreach (var e in entries)
            Assert.True(e.ChrononDuration >= ChrononTime.CHRONONS_PER_EIGHTH_NOTE);

        // MULTIPLY: the tristropha word is LONGER than the same skeleton without it.
        var plain = new SchematicProcessor
        {
            Length = Budget, TargetChannel = 0, RhythmApproach = RhythmApproach.PseudoMetric
        };
        plain.Process(Cadence([]));
        ulong tristrophaTotal = entries.Aggregate(0UL, (sum, e) => sum + e.ChrononDuration);
        ulong plainTotal = plain.Output!.Entries.Aggregate(0UL, (sum, e) => sum + e.ChrononDuration);
        Assert.True(tristrophaTotal > plainTotal,
            $"Tristropha word should be longer (MULTIPLY): {tristrophaTotal} vs {plainTotal}.");

        // The strophic tails are lifted (lighter) than the first sounding.
        Assert.True(entries[1].AccentWeight < entries[0].AccentWeight);
        Assert.True(entries[2].AccentWeight < entries[1].AccentWeight);
    }

    // ── The closing cell through Project (D527: its approach walked, the fixed descent retired) ──

    private static ChantSchematic? ProjectMode1ClosingCell(RepercussionArticulationParameters parameters, int seed = 0, int previousTail = 4)
    {
        var prior = RepercussionArticulationParameters.Current;
        RepercussionArticulationParameters.Current = parameters;
        try
        {
            // The mode-1 PhraseFinal/ModeFinal cell F-E-D, planned exactly as the
            // orchestrator does. Until D527 Project prepended the fixed tenor descent
            // (A-G-F-E-D); now the approach is walked from the previous word's end.
            var cell = new SyllableCell
            {
                FinalRelative = [2, 1, 0],
                PitchSequence = ["F", "E", "D"],
            };
            var placement = CellPlacement.FromResolved(
                new CellSlotRequest(1, CellFunction.PhraseFinal, CellTargetRole.ModeFinal), cell);

            var request = new ChantWordProjectionRequest(
                SegmentKind: MelodicSegmentKind.Termination,
                CadentialRole: CadentialEventRole.Terminatio,
                InternalCadentialKind: InternalCadentialKind.Unspecified,
                Texture: TextureState.SemiOrnate,
                Hint: RealizationHint.Stochastic,
                CentoReference: null,
                Mode: 1,
                FinalisMidi: 62,
                TargetDegreeCount: 0,
                EndAnchorDegree: null,
                FragmentPicker: null,
                Rng: new Random(seed),
                ObligationState: null,
                FormulaMemory: null,
                FormulaRoleId: null,
                PreviousTailDegree: previousTail, // the tenor by default
                NextWordOpeningHint: null,
                InflectionPolicy: null,
                PlannedCellPlacement: placement);

            return ChantWordProjectionEngine.Project(request);
        }
        finally
        {
            RepercussionArticulationParameters.Current = prior;
        }
    }

    /// <summary>D527: the closing cell still lands (the word ends on the final), but its
    /// approach is the walker's, continuing from the previous word's last note — not the fixed
    /// A-G descent, which climbed back to the tenor whatever came before. After a word ending
    /// on E the approach starts on E in every seed, and the approaches vary.</summary>
    [Fact]
    public void ClosingCell_ApproachIsWalked_AndTheCellLands()
    {
        var approaches = new HashSet<string>();
        for (int seed = 0; seed < 40; seed++)
        {
            var schematic = ProjectMode1ClosingCell(RepercussionArticulationParameters.Disabled, seed, previousTail: 1);
            Assert.NotNull(schematic);
            var d = schematic!.Degrees;
            Assert.Equal(0, d[^1]);
            Assert.NotEqual(4, d[0]);
            approaches.Add(string.Join(",", d.Take(Math.Max(0, d.Length - 3))));
        }
        Assert.True(approaches.Count > 1, "every seed gave the same approach — a fixed descent is back");
    }

    [Fact]
    public void ClosingCell_Disabled_HasNoCounts()
    {
        var schematic = ProjectMode1ClosingCell(RepercussionArticulationParameters.Disabled);
        Assert.NotNull(schematic);
        Assert.Equal(0, schematic!.Degrees[^1]);
        Assert.True(schematic.RepercussionCounts.IsDefaultOrEmpty);
    }

    [Fact]
    public void BuildRepercussionCounts_MaxRun_ClampsAnOverlargeOpeningCount()
    {
        var prior = RepercussionArticulationParameters.Current;
        RepercussionArticulationParameters.Current = RepercussionArticulationParameters.Default with { MaxRun = 3 };
        try
        {
            var counts = ChantWordProjectionEngine.BuildRepercussionCounts(5, 2, [], 9);
            Assert.Equal(3, counts[0]); // clamped to MaxRun
        }
        finally
        {
            RepercussionArticulationParameters.Current = prior;
        }
    }

    [Fact]
    public void Process_EmptyCounts_IsByteIdenticalToNoCounts()
    {
        SchematicProcessor Run(ChantSchematic s)
        {
            var sp = new SchematicProcessor
            {
                Length = Budget, TargetChannel = 0, RhythmApproach = RhythmApproach.PseudoMetric
            };
            sp.Process(s);
            return sp;
        }

        var withEmpty = Run(Cadence([])).Output!;
        var withoutField = Run(Cadence(default)).Output!;

        Assert.Equal(5, withEmpty.Entries.Length);
        Assert.Equal(withoutField.Entries.Length, withEmpty.Entries.Length);
        for (int i = 0; i < withEmpty.Entries.Length; i++)
        {
            Assert.Equal(withoutField.Entries[i].MidiPitch, withEmpty.Entries[i].MidiPitch);
            Assert.Equal(withoutField.Entries[i].ChrononDuration, withEmpty.Entries[i].ChrononDuration);
            Assert.Equal(withoutField.Entries[i].ProgenitorLink!.Value.EntryIndex,
                         withEmpty.Entries[i].ProgenitorLink!.Value.EntryIndex);
            Assert.Equal(0, withEmpty.Entries[i].ProgenitorLink!.Value.AttackSubIndex);
        }
    }
}
