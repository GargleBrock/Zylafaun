using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Dynamics;

namespace Zylafaun.Tests.Dynamics;

/// <summary>
/// Tests for the Tier 1/2/3 synthesis rules in
/// <see cref="SemiologicalSynthesisService"/>. Pitch values are absolute
/// diatonic letter-name indices (A=0, B=1, …, G=6, A'=7, …) — the same
/// convention as <see cref="Zylafaun.DataAnalytics.Analysis.VolpianoParser"/>.
/// Mode 1 anchors: ModalFinalPitch = 3 (D), ModalTenorPitch = 7 (A).
/// </summary>
public class SemiologicalSynthesisServiceTests
{
    // Letter-name diatonic indices for compact test composition.
    private const int C = 2, D = 3, E = 4, F = 5, G = 6, A = 7;

    // Mode 1 modal anchors.
    private const int Mode1Final = 3;
    private const int Mode1Tenor = 7;

    /// <summary>
    /// Construct a one-syllable, one-word, one-phrase note record. All notes
    /// inherit the same modal anchors; <paramref name="syllableSize"/> is
    /// applied uniformly to every note.
    /// </summary>
    private static ChantNoteAccentData N(
        int idx,
        int pitch,
        int syllableSize,
        int neumePos,
        bool firstOfSyllable,
        bool lastOfSyllable,
        bool firstOfWord = false,
        bool firstOfPhrase = false,
        bool atSyllableBoundary = false,
        bool atWordBoundary = false,
        bool atPhraseBoundary = false,
        bool isTonic = false,
        int phraseTotal = 1,
        int modalFinal = Mode1Final,
        int modalTenor = Mode1Tenor) => new()
        {
            NoteIndex = idx,
            Pitch = pitch,
            IsFirstNoteOfSyllable = firstOfSyllable,
            IsLastNoteOfSyllable = lastOfSyllable,
            NeumePositionIndex = neumePos,
            NeumeGroupSize = syllableSize,
            IsFirstNoteOfWord = firstOfWord,
            IsFirstNoteOfPhrase = firstOfPhrase,
            IsAtSyllableBoundary = atSyllableBoundary,
            IsAtWordBoundary = atWordBoundary,
            IsAtPhraseBoundary = atPhraseBoundary,
            IsTonicAccentSyllable = isTonic,
            PhraseNoteIndex = idx,
            PhraseTotalNotes = phraseTotal,
            ModalFinalPitch = modalFinal,
            ModalTenorPitch = modalTenor,
        };

    // ─────────────────────────────────────────────────────────────────────
    //  Tier 1 — stropha
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void Stropha_Flags_Repeated_Pitch_In_Syllable()
    {
        // [d, d, e] all in one 3-note syllable.
        var data = new[]
        {
            N(0, D, syllableSize: 3, neumePos: 0, firstOfSyllable: true,  lastOfSyllable: false, firstOfPhrase: true,  phraseTotal: 3),
            N(1, D, syllableSize: 3, neumePos: 1, firstOfSyllable: false, lastOfSyllable: false, phraseTotal: 3),
            N(2, E, syllableSize: 3, neumePos: 2, firstOfSyllable: false, lastOfSyllable: true,  atPhraseBoundary: true, phraseTotal: 3),
        };

        var o = SemiologicalSynthesisService.Synthesize(data);

        Assert.False(o[0].IsStropha);
        Assert.True(o[1].IsStropha);
        Assert.False(o[2].IsStropha);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Tier 2 — phrase apex
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void PhraseApex_Flags_Single_Maximum()
    {
        // [d, e, g, e, d] all one syllable, one phrase. Max = g at idx 2.
        var data = MakeSingleSyllablePhrase(D, E, G, E, D);
        var o = SemiologicalSynthesisService.Synthesize(data);

        Assert.True(o[2].IsPhraseApex);
        Assert.False(o[0].IsPhraseApex);
        Assert.False(o[1].IsPhraseApex);
        Assert.False(o[3].IsPhraseApex);
        Assert.False(o[4].IsPhraseApex);
    }

    [Fact]
    public void PhraseApex_Flags_All_Tied_Maxima()
    {
        // [d, g, e, g, d] one syllable, one phrase. Max = g at idx 1 and 3.
        var data = MakeSingleSyllablePhrase(D, G, E, G, D);
        var o = SemiologicalSynthesisService.Synthesize(data);

        Assert.True(o[1].IsPhraseApex);
        Assert.True(o[3].IsPhraseApex);
        Assert.False(o[0].IsPhraseApex);
        Assert.False(o[2].IsPhraseApex);
        Assert.False(o[4].IsPhraseApex);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Tier 2 — melisma apex
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void MelismaApex_Flags_Maximum_Of_Five_Note_Syllable()
    {
        // 5-note syllable [d, e, f, e, d]. Max = f at idx 2.
        var data = MakeSingleSyllablePhrase(D, E, F, E, D);
        var o = SemiologicalSynthesisService.Synthesize(data);

        Assert.True(o[2].IsMelismaApex);
        for (int i = 0; i < 5; i++)
            if (i != 2) Assert.False(o[i].IsMelismaApex);
    }

    [Fact]
    public void MelismaApex_Does_Not_Fire_For_Three_Note_Syllable()
    {
        // 3-note syllable below threshold.
        var data = MakeSingleSyllablePhrase(D, E, F);
        var o = SemiologicalSynthesisService.Synthesize(data);

        foreach (var ov in o)
            Assert.False(ov.IsMelismaApex);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Tier 2 — pre-cadential drive
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void PreCadentialDrive_Fires_When_Terminal_Lands_On_Modal_Final()
    {
        // [e, d] — mode 1, terminal d = ModalFinalPitch (3). Penult (e) flagged.
        var data = new[]
        {
            N(0, E, syllableSize: 2, neumePos: 0, firstOfSyllable: true,  lastOfSyllable: false, firstOfPhrase: true,  phraseTotal: 2),
            N(1, D, syllableSize: 2, neumePos: 1, firstOfSyllable: false, lastOfSyllable: true,  atPhraseBoundary: true, phraseTotal: 2),
        };

        var o = SemiologicalSynthesisService.Synthesize(data);

        Assert.True(o[0].IsPreCadentialDrive);
        Assert.False(o[1].IsPreCadentialDrive);
    }

    [Fact]
    public void PreCadentialDrive_Does_Not_Fire_For_Non_Structural_Terminal()
    {
        // [e, f] — mode 1, terminal f (5) neither final (3) nor tenor (7).
        var data = new[]
        {
            N(0, E, syllableSize: 2, neumePos: 0, firstOfSyllable: true,  lastOfSyllable: false, firstOfPhrase: true,  phraseTotal: 2),
            N(1, F, syllableSize: 2, neumePos: 1, firstOfSyllable: false, lastOfSyllable: true,  atPhraseBoundary: true, phraseTotal: 2),
        };

        var o = SemiologicalSynthesisService.Synthesize(data);

        Assert.False(o[0].IsPreCadentialDrive);
        Assert.False(o[1].IsPreCadentialDrive);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Tier 2 — podatus first note
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void PodatusFirstNote_Flags_First_Of_Two_Note_Ascending_Syllable()
    {
        // 2-note syllable [d, f] — first note ascends to second.
        var data = MakeSingleSyllablePhrase(D, F);
        var o = SemiologicalSynthesisService.Synthesize(data);

        Assert.True(o[0].IsPodatusFirstNote);
        Assert.False(o[1].IsPodatusFirstNote);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Tier 2 — tonic neume initial
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void TonicNeumeInitial_Flags_First_Of_Tonic_Syllable()
    {
        // Single note that is both first-of-syllable AND tonic.
        var data = new[]
        {
            N(0, D, syllableSize: 1, neumePos: 0, firstOfSyllable: true, lastOfSyllable: true,
                firstOfPhrase: true, atPhraseBoundary: true, isTonic: true, phraseTotal: 1),
        };

        var o = SemiologicalSynthesisService.Synthesize(data);

        Assert.True(o[0].IsTonicNeumeInitial);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Tier 2 — episema-strength aggregation + clamp
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void SyntheticEpisemaStrength_Accumulates_Across_Rules()
    {
        // [g, e]: g is phrase apex (+0.4) AND tonic-initial (+0.3) = 0.7.
        // e is not final (3) or tenor (7), so no pre-cadential drive on g.
        var data = new[]
        {
            N(0, G, syllableSize: 1, neumePos: 0, firstOfSyllable: true, lastOfSyllable: true,
                firstOfPhrase: true, isTonic: true, phraseTotal: 2),
            N(1, E, syllableSize: 1, neumePos: 0, firstOfSyllable: true, lastOfSyllable: true,
                atPhraseBoundary: true, phraseTotal: 2),
        };

        var o = SemiologicalSynthesisService.Synthesize(data);

        Assert.True(o[0].IsPhraseApex);
        Assert.True(o[0].IsTonicNeumeInitial);
        Assert.False(o[0].IsPreCadentialDrive);
        Assert.Equal(0.7, o[0].SyntheticEpisemaStrength, precision: 6);
    }

    [Fact]
    public void SyntheticEpisemaStrength_Clamps_At_One()
    {
        // [g, d]: g is apex (+0.4) AND tonic-initial (+0.3); next d = final → pre-cadential drive (+0.4).
        // Sum = 1.1, clamped to 1.0.
        var data = new[]
        {
            N(0, G, syllableSize: 1, neumePos: 0, firstOfSyllable: true, lastOfSyllable: true,
                firstOfPhrase: true, isTonic: true, phraseTotal: 2),
            N(1, D, syllableSize: 1, neumePos: 0, firstOfSyllable: true, lastOfSyllable: true,
                atPhraseBoundary: true, phraseTotal: 2),
        };

        var o = SemiologicalSynthesisService.Synthesize(data);

        Assert.True(o[0].IsPhraseApex);
        Assert.True(o[0].IsTonicNeumeInitial);
        Assert.True(o[0].IsPreCadentialDrive);
        Assert.Equal(1.0, o[0].SyntheticEpisemaStrength, precision: 6);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Tier 3 — synthetic quilisma approach
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void SyntheticQuilismaApproach_Flags_Interior_Ascending_Third()
    {
        // 4-note syllable [d, e, g, e]. data[1]=e → next=g, delta=+2 letter-steps.
        var data = MakeSingleSyllablePhrase(D, E, G, E);
        var o = SemiologicalSynthesisService.Synthesize(data);

        Assert.True(o[1].IsSyntheticQuilismaApproach);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Tier 3 — synthetic oriscus position
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void SyntheticOriscusPosition_Flags_Repeated_Pitch_Before_Step_Down()
    {
        // 5-note syllable [f, e, d, d, c]. data[3] (second d): prev2=e≥prev=d, prev=d≥this=d,
        // next=c == this-1.
        var data = MakeSingleSyllablePhrase(F, E, D, D, C);
        var o = SemiologicalSynthesisService.Synthesize(data);

        Assert.True(o[3].IsSyntheticOriscusPosition);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Tier 3 — synthetic salicus middle
    // ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void SyntheticSalicusMiddle_Flags_Mid_Note_Of_Ascending_Trio()
    {
        // 3-note syllable [d, e, g]. data[1]=e flanked by ascending neighbors.
        var data = MakeSingleSyllablePhrase(D, E, G);
        var o = SemiologicalSynthesisService.Synthesize(data);

        Assert.True(o[1].IsSyntheticSalicusMiddle);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Helpers
    // ─────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Builds a single-syllable single-phrase note record from a pitch list.
    /// First note flagged as syllable/word/phrase start; last note flagged as
    /// syllable/phrase end. Used for the apex/contour-rule tests where word/
    /// phrase structure isn't the focus.
    /// </summary>
    private static ChantNoteAccentData[] MakeSingleSyllablePhrase(params int[] pitches)
    {
        int n = pitches.Length;
        var result = new ChantNoteAccentData[n];
        for (int i = 0; i < n; i++)
        {
            bool first = i == 0;
            bool last = i == n - 1;
            result[i] = N(
                idx: i,
                pitch: pitches[i],
                syllableSize: n,
                neumePos: i,
                firstOfSyllable: first,
                lastOfSyllable: last,
                firstOfWord: first,
                firstOfPhrase: first,
                atSyllableBoundary: last,
                atWordBoundary: last,
                atPhraseBoundary: last,
                phraseTotal: n);
        }
        return result;
    }
}
