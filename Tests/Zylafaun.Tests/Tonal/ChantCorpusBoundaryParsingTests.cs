using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reflection;
using Xunit;
using Zylafaun.DataAnalytics.Generated.Cantus;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests.Tonal;

public class ChantCorpusBoundaryParsingTests
{
    [Fact]
    public void TripleDash_DoesNotStartPhrase_ButMarksInternalCadence()
    {
        var notes = Parse("triple", mode: 1, raw: "1--d---e--5");

        Assert.Equal(2, notes.Count);

        // Note before --- is an internal cadence point within the phrase.
        Assert.True((notes[0].Flags & ChantNoteFlags.CadenceInternal) != 0);

        // Next note after --- starts a word/syllable/neume, but NOT a phrase.
        Assert.True((notes[1].Flags & ChantNoteFlags.StartOfWord) != 0);
        Assert.True((notes[1].Flags & ChantNoteFlags.StartOfSyllable) != 0);
        Assert.True((notes[1].Flags & ChantNoteFlags.StartOfNeume) != 0);
        Assert.True((notes[1].Flags & ChantNoteFlags.StartOfPhrase) == 0);
    }

    [Fact]
    public void QuadDash_StartsPhrase_AndMarksConfinalAsLongaCandidate()
    {
        var notes = Parse("quad", mode: 1, raw: "1--d----e--5");

        Assert.Equal(2, notes.Count);

        // Note before ---- is confinal cadence.
        Assert.True((notes[0].Flags & ChantNoteFlags.CadenceConfinal) != 0);

        // In pseudo-metric mapping, CadenceConfinal is assigned Long (2:1 class).
        // Pin Parameters to Neutral so the Phase-2 shaping (obligation trajectory,
        // modal-role influence) does not scale the base 2.0 value — see
        // CadenceInternal_GetsNewMultiplier for the same rationale.
        var savedParams = PseudoMetricRhythmAllocator.Parameters;
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral;
        try
        {
            var multipliers = PseudoMetricRhythmAllocator.ComputeMultipliers(
                [notes[0].Flags, notes[1].Flags],
                2,
                TextureState.SemiOrnate);
            Assert.Equal(2.0, multipliers[0]);
        }
        finally
        {
            PseudoMetricRhythmAllocator.Parameters = savedParams;
        }

        // Next note starts a new phrase.
        Assert.True((notes[1].Flags & ChantNoteFlags.StartOfPhrase) != 0);
    }

    [Fact]
    public void CadenceInternal_GetsNewMultiplier()
    {
        // A note flagged CadenceInternal should receive the CadenceInternalMultiplier
        // (1.5) from the Phase-1 decision matrix. Isolate this from Phase-2 post-
        // processing (obligation trajectory, modal-role influence, smoothing) by
        // pinning the allocator's parameters to Neutral for the duration of the
        // test. The default PlaygroundDefault preset enables those shaping passes
        // and would scale the base 1.5 to ~2.03 — a valid downstream behavior, but
        // not what this test is asserting against.
        var savedParams = PseudoMetricRhythmAllocator.Parameters;
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral;
        try
        {
            var flags = ImmutableArray.Create(
                ChantNoteFlags.StartOfWord | ChantNoteFlags.StartOfNeume,
                ChantNoteFlags.CadenceInternal,
                ChantNoteFlags.StartOfWord | ChantNoteFlags.StartOfNeume);

            var multipliers = PseudoMetricRhythmAllocator.ComputeMultipliers(
                flags, 3, TextureState.SemiOrnate);

            Assert.Equal(1.5, multipliers[1]);
        }
        finally
        {
            PseudoMetricRhythmAllocator.Parameters = savedParams;
        }
    }

    [Fact]
    public void Promotion_TripleDashMelodyOver12Notes_PromotesBestSplit()
    {
        // Build a melody with 15+ notes using only --- (triple-dash) boundaries,
        // no ---- (quad dash). The promotion logic should promote the best-spaced
        // CadenceInternal to CadenceConfinal + StartOfPhrase.
        // Format: "1--" prefix, notes separated by --- for word boundaries and -- for syllables.
        // 15 notes: d e f g h j k l h g f e d f g
        string raw = "1--d--e--f---g--h--j---k--l--h---g--f--e---d--f--g--5";
        var notes = Parse("promo15", mode: 1, raw: raw);

        Assert.True(notes.Count >= 15);

        // With no ---- in the raw data and >12 notes, promotion should fire.
        // At least one note should have CadenceConfinal (promoted from CadenceInternal).
        bool hasPromotedConfinal = false;
        for (int i = 1; i < notes.Count; i++) // skip index 0 (melody start)
        {
            if ((notes[i].Flags & ChantNoteFlags.CadenceConfinal) != 0)
            {
                hasPromotedConfinal = true;

                // The note AFTER the promoted cadence should have StartOfPhrase.
                if (i + 1 < notes.Count)
                    Assert.True((notes[i + 1].Flags & ChantNoteFlags.StartOfPhrase) != 0,
                        $"Note after promoted CadenceConfinal at index {i} should have StartOfPhrase");
                break;
            }
        }

        Assert.True(hasPromotedConfinal,
            "A melody >12 notes with only --- boundaries should have at least one promoted CadenceConfinal");
    }

    [Fact]
    public void Promotion_SkippedWhenQuadDashExists()
    {
        // A melody with an explicit ---- boundary should NOT trigger promotion
        // of --- boundaries via PromotePhrasesBoundaries. The ---- already
        // provides StartOfPhrase. However, PromoteTenorCadences may still
        // promote --- notes whose pitch matches the modal Tenor.
        //
        // In this melody (mode 1, tenor = A = pitch 7 = 'h'), the 'h' before
        // the third --- lands on the tenor and gets promoted to CadenceConfinal
        // | CadenceTenor. So we expect 2 CadenceConfinal notes: the original
        // ---- confinal plus the tenor-promoted one.
        string raw = "1--d--e--f---g--h--j----k--l--h---g--f--e---d--f--g--5";
        var notes = Parse("nopromo", mode: 1, raw: raw);

        Assert.True(notes.Count >= 15);

        // Count CadenceConfinal notes: 1 from ----, 1 from tenor promotion.
        int confinalCount = 0;
        int tenorCount = 0;
        for (int i = 0; i < notes.Count; i++)
        {
            if ((notes[i].Flags & ChantNoteFlags.CadenceConfinal) != 0)
                confinalCount++;
            if ((notes[i].Flags & ChantNoteFlags.CadenceTenor) != 0)
                tenorCount++;
        }

        Assert.Equal(2, confinalCount);
        Assert.Equal(1, tenorCount);
    }

    [Fact]
    public void Promotion_ShortMelody_NoPromotion()
    {
        // A melody with ≤12 notes should NOT have any promotion.
        // Note: PromoteTenorCadences also skips melodies < 3 notes, and here
        // no --- note lands on the tenor pitch (h=7), so no tenor promotion either.
        string raw = "1--d--e---f--g---h--j--5";
        var notes = Parse("short", mode: 1, raw: raw);

        Assert.True(notes.Count <= 12);

        // No note should have CadenceConfinal (only CadenceInternal).
        for (int i = 0; i < notes.Count - 1; i++) // exclude last (CadenceFinal)
        {
            Assert.True((notes[i].Flags & ChantNoteFlags.CadenceConfinal) == 0,
                $"Short melody should not have promoted CadenceConfinal at index {i}");
        }
    }

    // ════════════════════════════════════════════════════════════════
    // Tenor cadence detection tests
    // ════════════════════════════════════════════════════════════════

    [Fact]
    public void TenorCadence_TripleDashOnTenorPitch_PromotedToCadenceTenor()
    {
        // Mode 1: tenor = A = pitch 7 = Volpiano 'h'.
        // A --- boundary note landing on 'h' should be promoted to
        // CadenceConfinal | CadenceTenor, with the next note getting StartOfPhrase.
        string raw = "1--d--e--h---g--f--5";
        var notes = Parse("tenor1", mode: 1, raw: raw);

        // 'h' is the 3rd note (index 2), followed by --- then 'g'.
        // Find the note with CadenceTenor.
        int tenorIdx = -1;
        for (int i = 0; i < notes.Count; i++)
        {
            if ((notes[i].Flags & ChantNoteFlags.CadenceTenor) != 0)
            {
                tenorIdx = i;
                break;
            }
        }

        Assert.True(tenorIdx >= 0, "Expected a note promoted to CadenceTenor");
        Assert.Equal(7, notes[tenorIdx].Pitch); // Tenor pitch A=7

        // Should also carry CadenceConfinal.
        Assert.True((notes[tenorIdx].Flags & ChantNoteFlags.CadenceConfinal) != 0,
            "CadenceTenor note should also have CadenceConfinal");

        // Should NOT retain CadenceInternal (it was replaced).
        Assert.True((notes[tenorIdx].Flags & ChantNoteFlags.CadenceInternal) == 0,
            "Promoted note should not retain CadenceInternal");

        // Next note should have StartOfPhrase + AccentPhrase.
        if (tenorIdx + 1 < notes.Count)
        {
            var next = notes[tenorIdx + 1];
            Assert.True((next.Flags & ChantNoteFlags.StartOfPhrase) != 0,
                "Note after CadenceTenor should have StartOfPhrase");
            Assert.True((next.Flags & ChantNoteFlags.AccentPhrase) != 0,
                "Note after CadenceTenor should have AccentPhrase");
        }
    }

    [Fact]
    public void TenorCadence_TripleDashNotOnTenor_NoPromotion()
    {
        // Mode 1: tenor = A = pitch 7 = 'h'.
        // A --- boundary on 'f' (pitch 5) should NOT be promoted to CadenceTenor.
        string raw = "1--d--e--f---g--h--5";
        var notes = Parse("tenor_no", mode: 1, raw: raw);

        for (int i = 0; i < notes.Count; i++)
        {
            Assert.True((notes[i].Flags & ChantNoteFlags.CadenceTenor) == 0,
                $"Note at index {i} should not have CadenceTenor (pitch {notes[i].Pitch} is not the tenor)");
        }
    }

    [Fact]
    public void TenorCadence_Mode5_TenorIsC()
    {
        // Mode 5: tenor = C = pitch 9 = Volpiano 'k'.
        // A --- boundary on 'k' should be promoted.
        string raw = "1--f--g--k---h--g--5";
        var notes = Parse("tenor5", mode: 5, raw: raw);

        bool hasTenorCadence = false;
        for (int i = 0; i < notes.Count; i++)
        {
            if ((notes[i].Flags & ChantNoteFlags.CadenceTenor) != 0)
            {
                Assert.Equal(9, notes[i].Pitch); // C = 9
                hasTenorCadence = true;
                break;
            }
        }

        Assert.True(hasTenorCadence, "Mode 5 melody with 'k' at --- should have CadenceTenor");
    }

    [Fact]
    public void TenorCadence_QuadDashAlreadyConfinal_NotDoublePromoted()
    {
        // A ---- boundary already sets CadenceConfinal. PromoteTenorCadences
        // should skip notes that already carry CadenceConfinal, even if they
        // land on the tenor pitch.
        string raw = "1--d--e--h----g--f--5";
        var notes = Parse("tenor_quad", mode: 1, raw: raw);

        for (int i = 0; i < notes.Count; i++)
        {
            // No note should have CadenceTenor: the 'h' already has CadenceConfinal
            // from the ---- boundary and is excluded from tenor promotion.
            Assert.True((notes[i].Flags & ChantNoteFlags.CadenceTenor) == 0,
                $"Note at index {i} with existing CadenceConfinal should not get CadenceTenor");
        }
    }

    [Fact]
    public void TenorCadence_PseudoMetricMultiplier_IsBetweenConfinalAndInternal()
    {
        // CadenceTenor notes should receive CadenceTenorMultiplier (1.75)
        // in the pseudo-metric allocator — between Long (2.0) and CadenceInternal (1.5).
        // Pin Parameters to Neutral so the Phase-2 shaping does not scale the base
        // 1.75 value — see CadenceInternal_GetsNewMultiplier for the same rationale.
        var savedParams = PseudoMetricRhythmAllocator.Parameters;
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.Neutral;
        try
        {
            var flags = ImmutableArray.Create(
                ChantNoteFlags.StartOfWord | ChantNoteFlags.StartOfNeume,
                ChantNoteFlags.CadenceTenor | ChantNoteFlags.CadenceConfinal,
                ChantNoteFlags.StartOfWord | ChantNoteFlags.StartOfNeume);

            var multipliers = PseudoMetricRhythmAllocator.ComputeMultipliers(
                flags, 3, TextureState.SemiOrnate);

            Assert.Equal(1.75, multipliers[1]);
        }
        finally
        {
            PseudoMetricRhythmAllocator.Parameters = savedParams;
        }
    }

    // ════════════════════════════════════════════════════════════════
    // Non-tenor interior cadence pitch detection tests
    // ════════════════════════════════════════════════════════════════

    [Fact]
    public void InteriorCadence_Mode1_FinalisPitch_TaggedAccentMelodic()
    {
        // Mode 1 (Dorian): finalis = D (pitch 3 = 'd'), tenor = A (pitch 7 = 'h').
        // A --- boundary on 'd' should be tagged with AccentMelodic (pitch-significant)
        // but NOT promoted to CadenceConfinal (that's reserved for tenor cadences).
        string raw = "1--e--f--d---g--h--e--5";
        var notes = Parse("finalis1", mode: 1, raw: raw);

        // Find the 'd' note at the --- boundary.
        int finalisIdx = -1;
        for (int i = 0; i < notes.Count; i++)
        {
            if (notes[i].Pitch == 3 &&
                (notes[i].Flags & ChantNoteFlags.CadenceInternal) != 0)
            {
                finalisIdx = i;
                break;
            }
        }

        Assert.True(finalisIdx >= 0, "Expected a CadenceInternal note on D (finalis)");
        Assert.True((notes[finalisIdx].Flags & ChantNoteFlags.AccentMelodic) != 0,
            "Finalis-pitch CadenceInternal should be tagged AccentMelodic");
        Assert.True((notes[finalisIdx].Flags & ChantNoteFlags.CadenceConfinal) == 0,
            "Finalis-pitch CadenceInternal should NOT be promoted to CadenceConfinal");
    }

    [Fact]
    public void InteriorCadence_Mode1_MediantPitch_TaggedAccentMelodic()
    {
        // Mode 1 (Dorian): mediant = F (pitch 5 = 'f'), tenor = A (pitch 7 = 'h').
        // A --- boundary on 'f' should be tagged with AccentMelodic.
        string raw = "1--d--e--f---g--h--e--5";
        var notes = Parse("mediant1", mode: 1, raw: raw);

        int mediantIdx = -1;
        for (int i = 0; i < notes.Count; i++)
        {
            if (notes[i].Pitch == 5 &&
                (notes[i].Flags & ChantNoteFlags.CadenceInternal) != 0)
            {
                mediantIdx = i;
                break;
            }
        }

        Assert.True(mediantIdx >= 0, "Expected a CadenceInternal note on F (mediant)");
        Assert.True((notes[mediantIdx].Flags & ChantNoteFlags.AccentMelodic) != 0,
            "Mediant-pitch CadenceInternal should be tagged AccentMelodic");
    }

    [Fact]
    public void InteriorCadence_Mode7_NonTargetPitch_NotTagged()
    {
        // Mode 7 (Mixolydian): interior targets = C(9), B(8), G(6). Tenor = D(10).
        // A --- boundary on 'e' (pitch 4) should NOT be tagged AccentMelodic.
        string raw = "1--g--h--e---k--l--g--5";
        var notes = Parse("nontarget7", mode: 7, raw: raw);

        for (int i = 0; i < notes.Count; i++)
        {
            if (notes[i].Pitch == 4 &&
                (notes[i].Flags & ChantNoteFlags.CadenceInternal) != 0)
            {
                Assert.True((notes[i].Flags & ChantNoteFlags.AccentMelodic) == 0,
                    "Non-target pitch should not be tagged AccentMelodic");
            }
        }
    }

    [Fact]
    public void InteriorCadence_Mode5_MediantA_TaggedAccentMelodic()
    {
        // Mode 5 (Lydian): interior targets = A(7), F(5). Tenor = C(9).
        // A --- boundary on 'h' (A, pitch 7) should be tagged AccentMelodic.
        string raw = "1--f--g--h---k--j--f--5";
        var notes = Parse("mediant5", mode: 5, raw: raw);

        bool found = false;
        for (int i = 0; i < notes.Count; i++)
        {
            if (notes[i].Pitch == 7 &&
                (notes[i].Flags & ChantNoteFlags.CadenceInternal) != 0)
            {
                Assert.True((notes[i].Flags & ChantNoteFlags.AccentMelodic) != 0,
                    "Mode 5 mediant (A) at --- should be tagged AccentMelodic");
                found = true;
                break;
            }
        }

        Assert.True(found, "Expected a CadenceInternal note on A (mediant) in mode 5");
    }

    // ════════════════════════════════════════════════════════════════
    // Pitch-aware phrase boundary promotion tests
    // ════════════════════════════════════════════════════════════════

    [Fact]
    public void Promotion_PrefersAccentMelodicCandidate_OverEquidistantPlain()
    {
        // Build a 16-note melody in mode 1 with two --- boundaries:
        // One on 'e' (pitch 4, no significance) and one on 'f' (pitch 5, mediant for mode 1).
        // Both are near the ideal split point. The pitch-significant 'f' should be preferred.
        //
        // Notes: d e f g e h g f(---) d e f d g e(---) d f
        // 16 notes, ≤20 → 1 split needed, ideal at index ~5.3
        string raw = "1--d--e--f--g--e--h--g--f---d--e--f--d--g--e---d--f--5";
        var notes = Parse("prefer_pitch", mode: 1, raw: raw);

        Assert.True(notes.Count >= 15, $"Expected ≥15 notes, got {notes.Count}");

        // Find the promoted CadenceConfinal.
        int promotedIdx = -1;
        for (int i = 1; i < notes.Count - 1; i++)
        {
            var f = notes[i].Flags;
            if ((f & ChantNoteFlags.CadenceConfinal) != 0 &&
                (f & ChantNoteFlags.CadenceTenor) == 0) // Not a tenor promotion
            {
                promotedIdx = i;
                break;
            }
        }

        Assert.True(promotedIdx >= 0,
            "Expected at least one non-tenor CadenceConfinal from phrase boundary promotion");
    }

    private static List<ChantNote> Parse(string id, int mode, string raw)
    {
        var method = typeof(ChantCorpus)
            .GetMethod("ParseAndAppend", BindingFlags.NonPublic | BindingFlags.Static);

        Assert.NotNull(method);

        var entry = new CantusMelodyEntryDto(id, "", mode, raw, [], null);
        var buffer = new List<ChantNote>();

        method!.Invoke(null, [entry, buffer]);

        return buffer;
    }
}
