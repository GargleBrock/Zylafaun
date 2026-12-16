using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Tests;

// ─────────────────────────────────────────────────────────────────────────────
// Ruling C12 (2026-08-03) as AMENDED 2026-08-09 and 2026-11-08: an imported
// MODAL CHANT melody serving as a cantus firmus is normalized PROPORTIONALLY —
// one factor scales every duration so the MOST COMMON sounding value (tied
// chains merged; equally common values go to the longer) becomes a semibreve
// and the chant keeps its rhythmic profile. Nothing is absorbed (third
// amendment): every tone snaps to the practice lattice (minim / dotted minim /
// semibreve / dotted semibreve / breve, ties down), a value below the minim
// lengthened to it. The inter-phrase breath stays exactly one semibreve. C15's
// word-level breath stands: no time inserted, the preceding tone gives up its
// last crotchet. Provenance carried; non-chant assets and already-normalized
// assets returned as the same instance.
// ─────────────────────────────────────────────────────────────────────────────
public class CantusFirmusSemibreveNormalizerTests
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private static readonly ulong E8 = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
    private static readonly ulong S16 = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;
    private static readonly ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
    private static readonly ulong Minim = ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2;

    private static ZyNote Note(ulong start, ulong dur, int pitch, TieFlags tie = TieFlags.None)
    {
        var n = new ZyNote(start, dur, pitch, velocity: 100, channel: 0,
            sourceKind: EventSourceKind.Generated);
        if (tie != TieFlags.None)
            n.Tie = tie;
        return n;
    }

    /// <summary>A metric asset carrying the Gregorian provenance stamp (the C12 gate).</summary>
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
    public void EighthLevelChant_ScalesProportionally_EveryNoteKept()
    {
        // A chant fragment at the eighth-note level: dotted 8th, 16th, 8th,
        // quarter — each length once, so the most common is the longer of the
        // tie, the quarter: ×4. The dotted 8th scales to a dotted minim, the
        // 16th to a crotchet — KEPT under the third amendment and lengthened
        // to the minim — the 8th to a minim, the quarter to the semibreve.
        var asset = ChantAsset(
            Note(0, E8 + S16, 69),
            Note(E8 + S16, S16, 67),
            Note(Q, E8, 67),
            Note(Q + E8, Q, 69));

        var normalized = CantusFirmusSemibreveNormalizer.Normalize(asset);

        var notes = NotesOf(normalized);
        Assert.Equal(new[] { 69, 67, 67, 69 }, notes.Select(n => n.MidiNoteNum).ToArray());
        Assert.Equal(new[] { W / 4 * 3, Minim, Minim, W },
            notes.Select(n => n.MetricChronons!.Value).ToArray());
        Assert.Equal(new[] { 0UL, W / 4 * 3, W / 4 * 5, W / 4 * 7 },
            notes.Select(n => n.AbsoluteStartTime).ToArray());
        Assert.All(notes, n => Assert.Equal(TieFlags.None, n.Tie));
        Assert.Equal(W / 4 * 11, normalized.TotalChronons);
    }

    [Fact]
    public void MostCommonValue_BecomesTheSemibreve_NotTheLongest()
    {
        // His case (2026-11-08): a chant written mostly in eighths with one long
        // note. The eighths are the most common value, so each becomes a
        // semibreve; the quarter a breve; the whole note held to the breve.
        // Under the old reference (the longest) the whole note set ×1 and every
        // eighth fell under the minim floor and was absorbed.
        var asset = ChantAsset(
            Note(0, E8, 62),
            Note(E8, E8, 64),
            Note(2 * E8, Q, 65),
            Note(2 * E8 + Q, E8, 64),
            Note(3 * E8 + Q, W, 62));

        var normalized = CantusFirmusSemibreveNormalizer.Normalize(asset);

        var notes = NotesOf(normalized);
        Assert.Equal(new[] { 62, 64, 65, 64, 62 }, notes.Select(n => n.MidiNoteNum).ToArray());
        Assert.Equal(new[] { W, W, 2 * W, W, 2 * W },
            notes.Select(n => n.MetricChronons!.Value).ToArray());
        Assert.Equal(7UL * W, normalized.TotalChronons);
    }

    [Fact]
    public void TiedChain_IsOneSound_AndSetsTheScaleAsTheLongest()
    {
        // A tied pair (one sound stored as struck base + tail) plus an untied
        // note. The merged chain (a quarter) is the longest sound → ×4: the
        // chain becomes the semibreve, the lone eighth a minim.
        var asset = ChantAsset(
            Note(0, E8, 62, TieFlags.Right),
            Note(E8, E8, 62, TieFlags.Left),
            Note(2 * E8, E8, 64));

        var normalized = CantusFirmusSemibreveNormalizer.Normalize(asset);

        var notes = NotesOf(normalized);
        Assert.Equal(2, notes.Count);
        Assert.Equal(62, notes[0].MidiNoteNum);
        Assert.Equal(W, notes[0].MetricChronons!.Value);
        Assert.Equal(64, notes[1].MidiNoteNum);
        Assert.Equal(Minim, notes[1].MetricChronons!.Value);
        Assert.Equal(W, notes[1].AbsoluteStartTime);
        Assert.Equal(W + Minim, normalized.TotalChronons);
    }

    [Fact]
    public void InterPhraseBreath_SurvivesAsExactlyOneSemibreve()
    {
        // A quarter-note breath between phrases becomes one semibreve of silence.
        var asset = ChantAsset(
            Note(0, E8, 62),
            Note(E8 + Q, E8, 65));

        var normalized = CantusFirmusSemibreveNormalizer.Normalize(asset);

        var notes = NotesOf(normalized);
        Assert.Equal(0UL, notes[0].AbsoluteStartTime);
        Assert.Equal(2UL * W, notes[1].AbsoluteStartTime); // one silent semibreve between
        Assert.Equal(3UL * W, normalized.TotalChronons);
    }

    [Fact]
    public void RepeatedPitches_KeptAsSeparateSemibreves()
    {
        // RULED 2026-08-09 (D124 third amendment, answering the C12 flag):
        // repercussions are KEPT as repeated cantus tones — every strike here
        // scales to a full semibreve, well above the floor, so all survive.
        var asset = ChantAsset(
            Note(0, E8, 67),
            Note(E8, E8, 67),
            Note(2 * E8, E8, 67));

        var normalized = CantusFirmusSemibreveNormalizer.Normalize(asset);

        var notes = NotesOf(normalized);
        Assert.Equal(3, notes.Count);
        Assert.All(notes, n => Assert.Equal(67, n.MidiNoteNum));
        Assert.All(notes, n => Assert.Equal(W, n.MetricChronons!.Value));
    }

    [Fact]
    public void ShortRepeatedStrike_IsKept_LengthenedToTheMinim()
    {
        // The case the 2026-08-09 repercussion rule fused: a strike scaling
        // below the minim before a same-pitch note. Nothing is absorbed now
        // (third amendment): each length occurs once, so the longer of the tie,
        // the quarter, sets ×4 — 62 → a semibreve; the 16th 67 → a crotchet,
        // lengthened to the minim; the 8th 67 → a minim. Both 67s are kept.
        var asset = ChantAsset(
            Note(0, Q, 62),
            Note(Q, S16, 67),
            Note(Q + S16, E8, 67));

        var normalized = CantusFirmusSemibreveNormalizer.Normalize(asset);

        var notes = NotesOf(normalized);
        Assert.Equal(new[] { 62, 67, 67 }, notes.Select(n => n.MidiNoteNum).ToArray());
        Assert.Equal(new[] { W, Minim, Minim },
            notes.Select(n => n.MetricChronons!.Value).ToArray());
        Assert.Equal(new[] { 0UL, W, W + Minim }, notes.Select(n => n.AbsoluteStartTime).ToArray());
        Assert.Equal(2UL * W, normalized.TotalChronons);
    }

    [Fact]
    public void RunOfTheMostCommonValue_EachStrikeASemibreve_TheLongNoteHeldToTheBreve()
    {
        // Three 16ths are the most common value (×16): each strike becomes a
        // semibreve, all kept; the quarter (four semibreves at ×16) is held to
        // the breve, the lattice's longest value.
        var asset = ChantAsset(
            Note(0, Q, 62),
            Note(Q, S16, 67),
            Note(Q + S16, S16, 67),
            Note(Q + 2 * S16, S16, 67));

        var normalized = CantusFirmusSemibreveNormalizer.Normalize(asset);

        var notes = NotesOf(normalized);
        Assert.Equal(new[] { 62, 67, 67, 67 }, notes.Select(n => n.MidiNoteNum).ToArray());
        Assert.Equal(new[] { 2 * W, W, W, W },
            notes.Select(n => n.MetricChronons!.Value).ToArray());
        Assert.Equal(5UL * W, normalized.TotalChronons);
    }

    [Fact]
    public void NoteProvenance_SurvivesNormalization()
    {
        // Phrase form is note-level provenance (PhraseSpanExtractor), so the
        // word link must ride each normalized note.
        var link = new ProgenitorLink(
            Guid.NewGuid(), Guid.NewGuid().ToString(), 0,
            default, default);
        var a = Note(0, E8, 62);
        a.ProgenitorLink = link;
        var b = Note(E8, E8, 64);
        var asset = ChantAsset(a, b);

        var normalized = CantusFirmusSemibreveNormalizer.Normalize(asset);

        var notes = NotesOf(normalized);
        Assert.Equal(link, notes[0].ProgenitorLink);
        Assert.Null(notes[1].ProgenitorLink);
    }

    [Fact]
    public void NonChantAsset_ReturnsSameInstance()
    {
        var asset = ChantAsset(Note(0, E8, 62)) with { GeneratorProvenance = null };
        Assert.Same(asset, CantusFirmusSemibreveNormalizer.Normalize(asset));
    }

    [Fact]
    public void Normalization_IsIdempotent()
    {
        var asset = ChantAsset(
            Note(0, E8, 62),
            Note(E8, S16, 64),
            Note(E8 + S16 + Q, E8, 65)); // includes a breath

        var once = CantusFirmusSemibreveNormalizer.Normalize(asset);
        var twice = CantusFirmusSemibreveNormalizer.Normalize(once);

        Assert.NotSame(asset, once);
        Assert.Same(once, twice);
    }

    // ── Ruling C15/C18.3 (2026-08-03): word-level breaths ────────────────────
    // A gap between two notes of the SAME phrase inserts no time: the
    // preceding note sounds a dotted half and the last quarter of its
    // semibreve is the breath rest. A gap between DIFFERENT phrases keeps the
    // C12 full semibreve of silence.

    /// <summary>A recipe whose suite holds two phrases: (w1 w2) (w3).</summary>
    private static (ChantGenerationRecipe Recipe, Guid W1, Guid W2, Guid W3) TwoPhraseRecipe()
    {
        Guid w1 = Guid.NewGuid(), w2 = Guid.NewGuid(), w3 = Guid.NewGuid();
        ChantTimelineNodeSnapshot Word(Guid id) => new() { Kind = "Word", NodeId = id };
        var suite = new ChantSuiteNodeSnapshot();
        suite.Children.Add(new ChantTimelineNodeSnapshot
        {
            Kind = "Phrase",
            NodeId = Guid.NewGuid(),
            Children = { Word(w1), Word(w2) },
        });
        suite.Children.Add(new ChantTimelineNodeSnapshot
        {
            Kind = "Phrase",
            NodeId = Guid.NewGuid(),
            Children = { Word(w3) },
        });
        return (new ChantGenerationRecipe { Suite = suite }, w1, w2, w3);
    }

    private static ZyNote WordNote(ulong start, ulong dur, int pitch, Guid wordId)
    {
        var n = Note(start, dur, pitch);
        n.ProgenitorLink = new ProgenitorLink(
            Guid.NewGuid(), wordId.ToString(), 0, default, default);
        return n;
    }

    [Fact]
    public void WordLevelBreath_ShortensTheNote_InsertsNoTime()
    {
        var (recipe, w1, w2, w3) = TwoPhraseRecipe();
        // n1 | word gap | n2 | phrase gap | n3
        var asset = ChantAsset(
            WordNote(0, E8, 62, w1),
            WordNote(E8 + S16, E8, 64, w2),
            WordNote(3 * E8, E8, 65, w3)) with
        { Recipe = recipe };

        var normalized = CantusFirmusSemibreveNormalizer.Normalize(asset);

        var notes = NotesOf(normalized);
        Assert.Equal(3, notes.Count);
        // The word-level breath: note shortened to a dotted half, next note
        // still at the very next semibreve — no time inserted.
        Assert.Equal(0UL, notes[0].AbsoluteStartTime);
        Assert.Equal(W / 4 * 3, notes[0].MetricChronons!.Value);
        Assert.Equal(W, notes[1].AbsoluteStartTime);
        // The phrase-level breath keeps its full inserted semibreve, and a
        // phrase-final note is never shortened.
        Assert.Equal(W, notes[1].MetricChronons!.Value);
        Assert.Equal(3UL * W, notes[2].AbsoluteStartTime);
        Assert.Equal(4UL * W, normalized.TotalChronons);
    }

    [Fact]
    public void WordLevelBreath_NormalizationStaysIdempotent()
    {
        var (recipe, w1, w2, w3) = TwoPhraseRecipe();
        var asset = ChantAsset(
            WordNote(0, E8, 62, w1),
            WordNote(E8 + S16, E8, 64, w2),
            WordNote(3 * E8, E8, 65, w3)) with
        { Recipe = recipe };

        var once = CantusFirmusSemibreveNormalizer.Normalize(asset);
        var twice = CantusFirmusSemibreveNormalizer.Normalize(once);

        Assert.NotSame(asset, once);
        Assert.Same(once, twice);
    }

    [Fact]
    public void GapWithNoResolvableProvenance_StaysPhraseLevel()
    {
        // No recipe: the C12 behavior — every gap is one inserted semibreve.
        var asset = ChantAsset(
            Note(0, E8, 62),
            Note(E8 + S16, E8, 64));

        var normalized = CantusFirmusSemibreveNormalizer.Normalize(asset);

        var notes = NotesOf(normalized);
        Assert.Equal(W, notes[0].MetricChronons!.Value);
        Assert.Equal(2UL * W, notes[1].AbsoluteStartTime);
        Assert.Equal(3UL * W, normalized.TotalChronons);
    }

    [Fact]
    public void ReadCfEvents_OnNormalizedAsset_YieldsTheProportionalLine()
    {
        // Each length once, so the longer of the tie, the dotted 8th, sets a
        // NON-INTEGER factor: it becomes the semibreve, the 16th a third of a
        // semibreve (kept, lengthened to the minim) and the 8th two-thirds
        // (snapping to a dotted minim). The multi-voice reader sees exactly the
        // snapped proportional line — varied durations, no flattening.
        var asset = ChantAsset(
            Note(0, E8 + S16, 69),
            Note(E8 + S16, S16, 67),
            Note(Q, E8, 65));

        var normalized = CantusFirmusSemibreveNormalizer.Normalize(asset);
        var events = MultiVoiceComposer.ReadCfEvents(normalized);

        Assert.Equal(3, events.Count);
        Assert.Equal(0L, events[0].StartChronons);
        Assert.Equal((long)W, events[0].LengthChronons);              // semibreve
        Assert.Equal((long)W, events[1].StartChronons);
        Assert.Equal((long)Minim, events[1].LengthChronons);          // minim
        Assert.Equal((long)(W + Minim), events[2].StartChronons);
        Assert.Equal((long)(W / 4 * 3), events[2].LengthChronons);   // dotted minim
    }

    [Fact]
    public void PhraseInitialShortNote_IsKept_NotAbsorbed()
    {
        // A short note opening phrase 2 used to be absorbed forward into the
        // tone after it, its pitch dropped. Under the third amendment it stays:
        // ×4 (the quarters are the most common value) — 62 → a semibreve; the
        // 16th 64 → a crotchet, lengthened to the minim; 65 → a semibreve. The
        // phrase gap before 64 keeps its inserted semibreve.
        var (recipe, w1, _, w3) = TwoPhraseRecipe();
        var asset = ChantAsset(
            WordNote(0, Q, 62, w1),
            WordNote(Q + S16, S16, 64, w3),
            WordNote(Q + 2 * S16, Q, 65, w3)) with
        { Recipe = recipe };

        var normalized = CantusFirmusSemibreveNormalizer.Normalize(asset);

        var notes = NotesOf(normalized);
        Assert.Equal(new[] { 62, 64, 65 }, notes.Select(n => n.MidiNoteNum).ToArray());
        Assert.Equal(new[] { W, Minim, W }, notes.Select(n => n.MetricChronons!.Value).ToArray());
        Assert.Equal(2UL * W, notes[1].AbsoluteStartTime); // one inserted semibreve between
        Assert.Equal(2UL * W + Minim, notes[2].AbsoluteStartTime);
        Assert.Equal(3UL * W + Minim, normalized.TotalChronons);
    }
}
