using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Dynamics;

namespace Zylafaun.Tests.Dynamics;

/// <summary>
/// Tests for <see cref="SemiologicalDynamicInterpreter"/>. The interpreter
/// produces signed MIDI offsets (centered per-syllable so the syllable's
/// average is unchanged; structural mora-vocis pulldowns added uncentered
/// after centering). Each test feeds a hand-built (data, overlay) pair through
/// the internal <c>Compute</c> entry so the math is exercised independently
/// of the synthesis rules (those have their own test file).
/// </summary>
public class SemiologicalDynamicInterpreterTests
{
    private const int D = 3; // arbitrary letter-name index — interpreter ignores pitch arithmetic.
    private const int Mode1Final = 3;
    private const int Mode1Tenor = 7;

    private static readonly SemiologicalAccentOverlay Empty = new();

    private static ChantNoteAccentData MakeData(
        bool firstOfSyllable,
        int neumePos,
        int neumeGroupSize,
        bool isLiquescent = false,
        bool atPhraseBoundary = false,
        bool atMajorDivisio = false) => new()
        {
            NoteIndex = 0,
            Pitch = D,
            IsFirstNoteOfSyllable = firstOfSyllable,
            IsLastNoteOfSyllable = (neumePos == neumeGroupSize - 1),
            NeumePositionIndex = neumePos,
            NeumeGroupSize = neumeGroupSize,
            IsFirstNoteOfWord = firstOfSyllable,
            IsFirstNoteOfPhrase = firstOfSyllable,
            IsAtPhraseBoundary = atPhraseBoundary,
            IsAtMajorDivisio = atMajorDivisio,
            IsLiquescent = isLiquescent,
            ModalFinalPitch = Mode1Final,
            ModalTenorPitch = Mode1Tenor,
        };

    private static int[] Run(
        ChantNoteAccentData[] data,
        SemiologicalAccentOverlay[]? overlays = null,
        SemiologicalDynamicsConfig? cfg = null)
    {
        overlays ??= new SemiologicalAccentOverlay[data.Length];
        for (int i = 0; i < overlays.Length; i++) overlays[i] ??= Empty;
        return new SemiologicalDynamicInterpreter(cfg).Compute(data, overlays);
    }

    private static int RunSingle(
        ChantNoteAccentData data,
        SemiologicalAccentOverlay? overlay = null,
        SemiologicalDynamicsConfig? cfg = null)
        => Run(new[] { data }, new[] { overlay ?? Empty }, cfg)[0];

    // ─────────────────────────────────────────────────────────────────────
    //  Single-note syllables — centering forces shape to zero
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void SingleNoteSyllable_ZeroShape_ZeroOffset()
    {
        Assert.Equal(0, RunSingle(MakeData(firstOfSyllable: true, neumePos: 0, neumeGroupSize: 1)));
    }

    [Fact]
    public void SingleNoteSyllable_With_Liquescent_Still_Centers_To_Zero()
    {
        // Liquescent is a within-syllable shape modifier; on a 1-note syllable
        // there is no other note to differentiate against, so the centering
        // pass erases it. Musically defensible: a single isolated note has no
        // internal articulation to report.
        var d = MakeData(firstOfSyllable: true, neumePos: 0, neumeGroupSize: 1, isLiquescent: true);
        Assert.Equal(0, RunSingle(d));
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Multi-note syllable — raw shape is centered around the syllable mean
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void TwoNoteSyllable_Centers_Around_Mean()
    {
        // raw = [75, 70], mean = 72.5 → offsets [+2.5, −2.5] → rounded [3, −2].
        // (Math.Round uses banker's rounding: ±2.5 round to even ⇒ 2 in both cases,
        //  but +2.5 → 2 and −2.5 → −2 — verify with assertion.)
        var data = new[]
        {
            MakeData(firstOfSyllable: true, neumePos: 0, neumeGroupSize: 2),
            MakeData(firstOfSyllable: false, neumePos: 1, neumeGroupSize: 2),
        };
        int[] offs = Run(data);
        Assert.Equal(2, offs[0]);
        Assert.Equal(-2, offs[1]);
    }

    [Fact]
    public void ThreeNoteSyllable_With_Stropha_Drops_Middle_And_Lifts_Others()
    {
        // raw = [75, 70−20, max(55, 75−10)] = [75, 50, 65]. mean = 63.33.
        // centered = [+11.67, −13.33, +1.67] → rounded [12, −13, 2].
        var data = new[]
        {
            MakeData(firstOfSyllable: true, neumePos: 0, neumeGroupSize: 3),
            MakeData(firstOfSyllable: false, neumePos: 1, neumeGroupSize: 3),
            MakeData(firstOfSyllable: false, neumePos: 2, neumeGroupSize: 3),
        };
        var overlays = new[]
        {
            new SemiologicalAccentOverlay(),
            new SemiologicalAccentOverlay { IsStropha = true },
            new SemiologicalAccentOverlay(),
        };
        int[] offs = Run(data, overlays);
        Assert.Equal(12, offs[0]);
        Assert.Equal(-13, offs[1]);
        Assert.Equal(2, offs[2]);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Tier-2 episema — boosts one note relative to its syllable
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void Tier2_Episema_Lifts_Marked_Note_Within_Syllable()
    {
        // raw = [75+20, 70, max(55, 75−10)] = [95, 70, 65]. mean = 76.67.
        // centered = [+18.33, −6.67, −11.67] → rounded [18, −7, −12].
        var data = new[]
        {
            MakeData(firstOfSyllable: true, neumePos: 0, neumeGroupSize: 3),
            MakeData(firstOfSyllable: false, neumePos: 1, neumeGroupSize: 3),
            MakeData(firstOfSyllable: false, neumePos: 2, neumeGroupSize: 3),
        };
        var overlays = new[]
        {
            new SemiologicalAccentOverlay { SyntheticEpisemaStrength = 1.0 },
            new SemiologicalAccentOverlay(),
            new SemiologicalAccentOverlay(),
        };
        int[] offs = Run(data, overlays);
        Assert.Equal(18, offs[0]);
        Assert.Equal(-7, offs[1]);
        Assert.Equal(-12, offs[2]);
    }

    [Fact]
    public void Tier2_Episema_Master_Slider_Half_Scales_Boost()
    {
        // Tier2SynthesisStrength = 0.5. raw = [75+10, 70, 65] = [85, 70, 65].
        // mean = 73.33. centered = [+11.67, −3.33, −8.33] → [12, −3, −8].
        var data = new[]
        {
            MakeData(firstOfSyllable: true, neumePos: 0, neumeGroupSize: 3),
            MakeData(firstOfSyllable: false, neumePos: 1, neumeGroupSize: 3),
            MakeData(firstOfSyllable: false, neumePos: 2, neumeGroupSize: 3),
        };
        var overlays = new[]
        {
            new SemiologicalAccentOverlay { SyntheticEpisemaStrength = 1.0 },
            new SemiologicalAccentOverlay(),
            new SemiologicalAccentOverlay(),
        };
        var cfg = SemiologicalDynamicsConfig.Default with { Tier2SynthesisStrength = 0.5 };
        int[] offs = Run(data, overlays, cfg);
        Assert.Equal(12, offs[0]);
        Assert.Equal(-3, offs[1]);
        Assert.Equal(-8, offs[2]);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Tier-3 ornaments — applied inside the centered shape
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void Tier3_Quilisma_Lightens_Marked_Note_Relative_To_Syllable()
    {
        // raw = [75, 70−15] = [75, 55]. mean = 65. centered = [+10, −10].
        var data = new[]
        {
            MakeData(firstOfSyllable: true, neumePos: 0, neumeGroupSize: 2),
            MakeData(firstOfSyllable: false, neumePos: 1, neumeGroupSize: 2),
        };
        var overlays = new[]
        {
            new SemiologicalAccentOverlay(),
            new SemiologicalAccentOverlay { IsSyntheticQuilismaApproach = true },
        };
        int[] offs = Run(data, overlays);
        Assert.Equal(10, offs[0]);
        Assert.Equal(-10, offs[1]);
    }

    [Fact]
    public void Tier3_Quilisma_At_Zero_Strength_Leaves_Plain_Shape()
    {
        // raw = [75, 70] (no quilisma reduction). mean = 72.5. centered = [+2.5, −2.5] → [2, −2].
        var data = new[]
        {
            MakeData(firstOfSyllable: true, neumePos: 0, neumeGroupSize: 2),
            MakeData(firstOfSyllable: false, neumePos: 1, neumeGroupSize: 2),
        };
        var overlays = new[]
        {
            new SemiologicalAccentOverlay(),
            new SemiologicalAccentOverlay { IsSyntheticQuilismaApproach = true },
        };
        var cfg = SemiologicalDynamicsConfig.Default with { Tier3QuilismaStrength = 0.0 };
        int[] offs = Run(data, overlays, cfg);
        Assert.Equal(2, offs[0]);
        Assert.Equal(-2, offs[1]);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Structural pulldowns (mora vocis) — added uncentered
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void Phrase_Boundary_On_Single_Note_Pulls_Down_By_PhraseBoundaryReduction()
    {
        // Single-note syllable, no shape (centered to 0), structural −10.
        var d = MakeData(firstOfSyllable: true, neumePos: 0, neumeGroupSize: 1, atPhraseBoundary: true);
        Assert.Equal(-10, RunSingle(d));
    }

    [Fact]
    public void Major_Divisio_On_Single_Note_Pulls_Down_By_MajorDivisioReduction()
    {
        var d = MakeData(firstOfSyllable: true, neumePos: 0, neumeGroupSize: 1, atMajorDivisio: true);
        Assert.Equal(-14, RunSingle(d));
    }

    [Fact]
    public void Phrase_Boundary_On_Last_Note_Of_Multi_Note_Syllable_Adds_To_Centered_Shape()
    {
        // 2-note syllable, last note at phrase boundary.
        // raw = [75, 70]. mean = 72.5. centered = [+2.5, −2.5]. Last note also gets −10.
        // Final offsets: [+2.5, −12.5] → [2, −12] (or −13; Math.Round half-to-even).
        var data = new[]
        {
            MakeData(firstOfSyllable: true, neumePos: 0, neumeGroupSize: 2),
            MakeData(firstOfSyllable: false, neumePos: 1, neumeGroupSize: 2, atPhraseBoundary: true),
        };
        int[] offs = Run(data);
        Assert.Equal(2, offs[0]);
        Assert.Equal(-12, offs[1]); // −2.5 + −10 = −12.5 → banker's rounding to nearest even (−12).
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Multi-syllable run — each syllable centers independently
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void Two_Adjacent_Syllables_Center_Independently()
    {
        // Syllable A: [75, 70] → centered [+2.5, −2.5].
        // Syllable B: [80] (single note) → centered [0].
        // Final offsets: [2, −2, 0].
        var data = new[]
        {
            MakeData(firstOfSyllable: true, neumePos: 0, neumeGroupSize: 2),
            MakeData(firstOfSyllable: false, neumePos: 1, neumeGroupSize: 2),
            MakeData(firstOfSyllable: true, neumePos: 0, neumeGroupSize: 1),
        };
        int[] offs = Run(data);
        Assert.Equal(2, offs[0]);
        Assert.Equal(-2, offs[1]);
        Assert.Equal(0, offs[2]);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  No clamping at the interpreter — large boosts pass through
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void Interpreter_Does_Not_Clamp_Large_Boosts()
    {
        // Extreme EpisemaMaxBoost makes the centered value exceed any prior 0..127
        // clamp the absolute-velocity implementation imposed. Interpreter is
        // unbounded — composer clamps later.
        var cfg = SemiologicalDynamicsConfig.Default with { EpisemaMaxBoost = 200 };
        var data = new[]
        {
            MakeData(firstOfSyllable: true, neumePos: 0, neumeGroupSize: 2),
            MakeData(firstOfSyllable: false, neumePos: 1, neumeGroupSize: 2),
        };
        var overlays = new[]
        {
            new SemiologicalAccentOverlay { SyntheticEpisemaStrength = 1.0 },
            new SemiologicalAccentOverlay(),
        };
        int[] offs = Run(data, overlays, cfg);
        // raw = [75+200, 70] = [275, 70]. mean = 172.5. centered = [+102.5, −102.5].
        Assert.Equal(102, offs[0]); // banker's rounding for ±102.5 → 102 (nearest even).
        Assert.Equal(-102, offs[1]);
    }
}
