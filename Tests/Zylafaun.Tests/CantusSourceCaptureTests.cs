using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

// ─────────────────────────────────────────────────────────────────────────────
// D124 Stage C, the source half: the C12 normalizer captures the ORIGINAL
// pre-normalization chant as the frozen embedded source (D124.2) and stamps
// each derived cantus tone's provenance — Identical / Rescaled for a
// single-source tone (Merged, ruling C36, for a fused same-pitch repercussion
// run, is no longer written: since the C12 third amendment, 2026-11-08,
// nothing fuses). The capture is pure: pitches,
// times and durations are byte-identical to the pre-capture normalizer (the
// standing CantusFirmusSemibreveNormalizerTests pins are that guarantee).
// ─────────────────────────────────────────────────────────────────────────────
public class CantusSourceCaptureTests
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private static readonly ulong E8 = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
    private static readonly ulong S16 = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;
    private static readonly ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    private static ZyNote Note(ulong start, ulong dur, int pitch, TieFlags tie = TieFlags.None)
    {
        var n = new ZyNote(start, dur, pitch, velocity: 100, channel: 0,
            sourceKind: EventSourceKind.Generated);
        if (tie != TieFlags.None)
            n.Tie = tie;
        return n;
    }

    private static MelodyAsset ChantAsset(params ZyNote[] notes)
    {
        var bar = new ChannelBar_Voice(channelIndex: 0, measureNumber: 1);
        foreach (var n in notes)
            bar.AddEventDirect(n);

        ulong total = notes.Length == 0
            ? 0UL
            : notes.Max(n => n.AbsoluteStartTime + (n.MetricChronons ?? 0UL));

        return new MelodyAsset
        {
            Bars = ImmutableArray.Create<ChannelBar>(bar),
            BarKind = SurfaceBarKind.Metric,
            RhythmApproach = RhythmApproach.PseudoMetric,
            ChannelKey = 0,
            ResourceNameId = "test-chant-cf",
            Mode = 1,
            FinalisMidi = 62,
            TotalChronons = total,
            GeneratorProvenance = MelodyAsset.GeneratorGregorian,
        };
    }

    private static List<ZyNote> NotesOf(MelodyAsset asset) =>
        asset.Bars.OfType<ChannelBar_Voice>()
            .SelectMany(b => b.Notes)
            .OrderBy(n => n.AbsoluteStartTime)
            .ToList();

    [Fact]
    public void ScaledChant_StampsRescaledProvenance_AndEmbedsTheSource()
    {
        // Three distinct-pitch tones at the eighth level; the quarter is the
        // longest so everything scales ×4 and every tone survives the floor.
        var asset = ChantAsset(
            Note(0, E8 + S16, 69),
            Note(E8 + S16, E8, 67),
            Note(E8 + S16 + E8, Q, 65));

        var normalized = CantusFirmusSemibreveNormalizer.Normalize(asset);
        var notes = NotesOf(normalized);

        Assert.Equal(3, notes.Count);
        Assert.Equal(
            new[]
            {
                new NoteProvenance(0, SourceRelationKind.Rescaled),
                new NoteProvenance(1, SourceRelationKind.Rescaled),
                new NoteProvenance(2, SourceRelationKind.Rescaled),
            },
            notes.Select(n => n.Provenance).ToArray());

        // The frozen source: the ORIGINAL tones, row for row.
        Assert.Equal(
            new[]
            {
                new CantusSourceTone(0, E8 + S16, 69, TieFlags.None),
                new CantusSourceTone(E8 + S16, E8, 67, TieFlags.None),
                new CantusSourceTone(E8 + S16 + E8, Q, 65, TieFlags.None),
            },
            normalized.CantusSourceTones.ToArray());
    }

    [Fact]
    public void RepeatedStrike_IsKept_EachToneNamingItsOwnSource()
    {
        // The normalizer suite's migrated repercussion fixture. Before the C12
        // third amendment (2026-11-08) the short 16th (source index 1) fell
        // under the minim floor and fused forward into the eighth of its own
        // pitch, recorded Merged (ruling C36). Now nothing is absorbed: every
        // strike stays a cantus tone and names its own source tone, Rescaled
        // (every length changed: the quarter, the longest of four lengths
        // each heard once, becomes the semibreve; the 16th is lengthened to
        // the minim). No tone is Merged.
        var asset = ChantAsset(
            Note(0, E8 + S16, 69),
            Note(E8 + S16, S16, 67),
            Note(Q, E8, 67),
            Note(Q + E8, Q, 69));

        var normalized = CantusFirmusSemibreveNormalizer.Normalize(asset);
        var notes = NotesOf(normalized);

        Assert.Equal(new[] { 69, 67, 67, 69 }, notes.Select(n => n.MidiNoteNum).ToArray());
        Assert.Equal(
            new[]
            {
                new NoteProvenance(0, SourceRelationKind.Rescaled),
                new NoteProvenance(1, SourceRelationKind.Rescaled),
                new NoteProvenance(2, SourceRelationKind.Rescaled),
                new NoteProvenance(3, SourceRelationKind.Rescaled),
            },
            notes.Select(n => n.Provenance).ToArray());
        Assert.Equal(4, normalized.CantusSourceTones.Length);
        Assert.Equal(67, normalized.CantusSourceTones[1].Pitch);
    }

    [Fact]
    public void TiedChain_PointsAtTheChainHead_AndTheSourceKeepsItsTieFlags()
    {
        // A tied pair (one sound) plus an untied quarter: the derived tone's
        // index names the chain HEAD (D124.3.5); the source rows keep the
        // Right/Left flags a reader walks the chain with.
        var asset = ChantAsset(
            Note(0, E8, 60, TieFlags.Right),
            Note(E8, E8, 60, TieFlags.Left),
            Note(Q, Q, 62));

        var normalized = CantusFirmusSemibreveNormalizer.Normalize(asset);
        var notes = NotesOf(normalized);

        Assert.Equal(2, notes.Count);
        Assert.Equal(new NoteProvenance(0, SourceRelationKind.Rescaled), notes[0].Provenance);
        Assert.Equal(new NoteProvenance(2, SourceRelationKind.Rescaled), notes[1].Provenance);

        Assert.Equal(3, normalized.CantusSourceTones.Length);
        Assert.Equal(TieFlags.Right, normalized.CantusSourceTones[0].Tie);
        Assert.Equal(TieFlags.Left, normalized.CantusSourceTones[1].Tie);
        Assert.Equal(TieFlags.None, normalized.CantusSourceTones[2].Tie);
    }

    [Fact]
    public void AlreadyNormalizedAsset_SameInstance_NoSourceLayer()
    {
        // An asset already in cantus shape has no distinct original: the
        // normalizer returns the same instance and attaches nothing.
        var asset = ChantAsset(Note(0, W, 62), Note(W, W, 64));

        var normalized = CantusFirmusSemibreveNormalizer.Normalize(asset);

        Assert.Same(asset, normalized);
        Assert.True(normalized.CantusSourceTones.IsEmpty);
    }

    [Fact]
    public void SecondNormalize_ReturnsTheStampedInstance_SourceIntact()
    {
        var asset = ChantAsset(
            Note(0, E8 + S16, 69),
            Note(E8 + S16, E8, 67),
            Note(E8 + S16 + E8, Q, 65));

        var once = CantusFirmusSemibreveNormalizer.Normalize(asset);
        var twice = CantusFirmusSemibreveNormalizer.Normalize(once);

        Assert.Same(once, twice);
        Assert.Equal(3, twice.CantusSourceTones.Length);
        Assert.All(NotesOf(twice), n => Assert.True(n.Provenance.HasSource));
    }

    [Fact]
    public void NormalizedGivens_CarryProvenanceIntoTheEngineEvents()
    {
        // The composer's given-voice reader merges through the shared adapter;
        // the chain head's provenance must ride each merged VoiceEvent — this
        // is how the engine request and the assembled cantus receive it.
        var asset = ChantAsset(
            Note(0, E8 + S16, 69),
            Note(E8 + S16, E8, 67),
            Note(E8 + S16 + E8, Q, 65));

        var normalized = CantusFirmusSemibreveNormalizer.Normalize(asset);
        var events = MultiVoiceComposer.ReadCfEvents(normalized);

        Assert.Equal(3, events.Count);
        Assert.Equal(
            new[] { 0, 1, 2 },
            events.Select(e => e.Provenance.SourceIndex).ToArray());
        Assert.All(events, e =>
            Assert.Equal(SourceRelationKind.Rescaled, e.Provenance.Relation));
    }

    [Fact]
    public void CompositionRoundTrip_CarriesTheFrozenSource()
    {
        var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1)
        {
            Title = "source layer roundtrip",
            CantusSource = new List<CantusSourceTone>
            {
                new(0, E8, 60, TieFlags.Right),
                new(E8, E8, 60, TieFlags.Left),
                new(Q, Q, 62, TieFlags.None),
            },
        };

        var dto = CompositionMapper.ToDto(comp);
        Assert.NotNull(dto.CantusSource);
        Assert.Equal(3, dto.CantusSource!.Count);
        Assert.Equal("Right", dto.CantusSource[0].Tie);
        Assert.Null(dto.CantusSource[2].Tie); // None is omitted, like note ties

        var back = CompositionMapper.FromDto(dto);
        Assert.NotNull(back.CantusSource);
        Assert.Equal(comp.CantusSource, back.CantusSource!.ToList());
    }

    [Fact]
    public void CompositionWithoutSource_WritesNoTable_AndLegacyLoadsNull()
    {
        var dto = CompositionMapper.ToDto(
            new Composition(surfaceChannelCount: 1, initialMeasureCount: 1));
        Assert.Null(dto.CantusSource);

        var back = CompositionMapper.FromDto(dto);
        Assert.Null(back.CantusSource);
    }

    [Fact]
    public void AssembledPiece_EmbedsTheSourceOnTheComposition()
    {
        // The assembler's one duty here: MultiVoicePiece.CantusSource lands on
        // Composition.CantusSource, set once at assembly.
        var cf = new List<VoiceEvent> { new(0, (long)W, 62), new((long)W, (long)W, 64) };
        var source = new List<CantusSourceTone> { new(0, Q, 62, TieFlags.None) };
        var piece = new MultiVoicePiece(
            cf,
            new List<ComposedVoice>(),
            new ModeContext(
                Finalis: 62,
                PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11),
                AllowFicta: true),
            new DeepStructureNode(),
            new List<InterVoiceStrain>(),
            CantusSource: source);

        var assembled = PieceAssembler.Assemble(piece, "source embed probe");

        Assert.Same(source, assembled.Composition.CantusSource);
    }
}
