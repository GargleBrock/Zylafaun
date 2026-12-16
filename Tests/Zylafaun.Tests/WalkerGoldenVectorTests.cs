using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

// The walker reads process-global ambient statics (the conjunct-dominance and
// repercussion dials). Run this byte-identity guard in its own non-parallel
// collection so no other test class mutates those statics mid-sweep.
[CollectionDefinition("WalkerGolden", DisableParallelization = true)]
public class WalkerGoldenCollection { }

/// <summary>
/// Byte-identity oracle for the stochastic walker. Captures a SHA-256 digest over a
/// deterministic matrix of (mode × segment-kind × dial × target-count × seed) walks.
/// This freezes the walker's CURRENT output so the WalkStepEvaluator extraction
/// (Phase 1) can be proven a no-op: the digest must stay identical after the refactor.
/// If a deliberate generation change is ever made, re-capture the digest in one step.
/// </summary>
[Collection("WalkerGolden")]
public class WalkerGoldenVectorTests
{
    // Re-captured 2026-12-01 for D517's SECOND AMENDMENT: an antiphon's psalm-tone ending is cut
    // off whether or not its text says "euouae" (1,711 antiphons had been read with it still on,
    // and some 2,300 left out because of it), so every table counted from the folder's antiphons
    // was counted again (the same tables as on 2026-11-30, and the word-join table). Every kind
    // of walk can change. No switch: the old reading is not kept.
    // Pre-amendment digest was 36D1C031DE0A6D89D5447E283BDA7C82ADF39681F3693F644AD770836938F2BD.
    // Re-captured 2026-11-30 for D295's FIRST AMENDMENT (his "1b, repair it"): the digit 7 of the
    // Cantus transcriptions is the manuscript's staff-line end and no longer ends a word, so every
    // table counted from the antiphons' words was counted again (the opening words' note counts,
    // last notes, reach and shapes; the ordinary words' note counts, first and last notes; the
    // closing and medial cadence words' note counts; the closing word by the note before). Every
    // kind of walk can change. No switch: the old reading is not kept.
    // Pre-amendment digest was 5744A93E9999AB59C02A4535ACE662783F4F1652DAC8A314D44DB243FC00EA89.
    // Re-captured 2026-11-25 for D236's THIRD AMENDMENT (his "1, build it"): in modes 1 and 2 the
    // scale gives the B below the final as B natural, so the walker's tritone rules keep an F from
    // it. Changes mode 2 walks that reach the low B (mode 1 never goes below C): with
    // ModalColorOptions.LowBNaturalInScale off, the digest below comes back exactly (checked).
    // Pre-amendment digest was 4A9E64B2BBFC0EFE573981FCDEA97E4B948DC388B1A14455B9A5B4E38DCC4016.
    // Re-captured 2026-11-22 for D435's SEVENTH AMENDMENT (his "continue grinding"): an opening
    // word's second note repeating its first takes a weight of its own (11.0), and the inner and
    // last-note repeat weights are fitted again (2.0, 7.5). Changes Initium walks only: with the old
    // weights (3.0 inner and second, 3.2 last) the digest below comes back exactly (checked).
    // Pre-amendment digest was 91637C2F175510EB9BD32DF669CC63395F16486957C5F0AE977F3A4A13F8D65B.
    // Re-captured 2026-11-22 for D435's SIXTH AMENDMENT (his "continue grinding"): a long opening
    // word takes its first, highest and last notes together from the corpus's opening words by mode,
    // next kind and reach, never goes above that highest note, must reach it and has three times the
    // tries; and inside an opening word a run of one pitch is no longer refused as a repeated cell
    // (run cap 12). Changes Initium walks only: with "Highest note from the corpus" and "Repeated
    // note: long runs" off, the digest below comes back exactly, run cap 12 or 4 (checked).
    // Pre-amendment digest was 4BF4637409DDB1236E50567D9F1C669A285633A9AC20A685A9E346D64FE8DA5E.
    // Re-captured 2026-11-22 for D435's FIFTH AMENDMENT (the same order, "grind away"): a long
    // opening word starts on a first note drawn from the corpus's opening words by mode, next kind
    // and reach, and an opening word of three notes or more may repeat a note by the Opening group's
    // calibrated weights (3.0, last note 3.2, run cap 4). Changes Initium walks only: with "First note
    // from the corpus" off and both repeat weights 0, the digest below comes back exactly (checked).
    // Pre-amendment digest was 5828D02ED0FFB228780F995655916DA519F44B477F80D63BAB6178CC108F3E6B.
    // Re-captured 2026-11-22 for D435's FOURTH AMENDMENT (his "grind away with the problems with the
    // opening words"): (a) a three-note opening word is a corpus three-note opening as written, by
    // mode and next kind; (b) one that need not sound the reciting tone must not (walks, drawn last
    // note and corpus figure drawn again), and one of four notes or more takes its last note from
    // the corpus's opening words that do or do not sound it. Changes Initium walks only: with the
    // two knobs ("Three-note opening from the corpus", "Opening last note by whether it reaches")
    // off, the digest below comes back exactly (checked).
    // Pre-amendment digest was F698A5D97991EF938A56B82D00D42181B796B89C198505A2EC5827E0CB7EF440.
    // Re-captured 2026-11-22 for D435's THIRD AMENDMENT (his "1, build the trial and run") and,
    // in the same commit, the corpus-figure seam fix. (1) An opening word of three notes or more
    // must sound the reciting tone only as often as the corpus's opening words do, by mode, length
    // and the next word's kind (one draw); with the Word endings knob "Opening word reaches it as
    // often as the corpus" off, the old digest below came back exactly (checked before (2)) —
    // digest with (1) alone 96C838A9DB1E85B0CFBA7AFB42B9DAED1376A07F2157567B419DE7C8BA49FF31.
    // (2) The walker now tracks the move of each corpus initium figure note (D248) as it tracks a
    // walked note's (no leap debt), so the walk after the figure keeps the stacked-thirds and
    // framed-tritone rules: the extra draw of (1) had moved two seeds of this suite's sweeps onto
    // that old fault. Changes every Initium walk that begins with a corpus figure.
    // Pre-amendment digest was 40D2AD9CF905FCF6C888ECE736213F85E6CD269FCFDF41D3D186ED4D7DB0CC4F.
    // Re-captured 2026-11-21 for D435's SECOND AMENDMENT (his "1", build both): the opening
    // word (an Initium with no word before it, no count set) draws its note count from the
    // corpus's opening words of its mode, one to ten; one or two notes with no end anchor end on
    // the drawn last note, a two-note one starting on a corpus two-note opening's first note.
    // Changes every Initium walk only: with the Opening knob "Note count from the corpus" off,
    // the old digest below comes back exactly (checked).
    // Pre-amendment digest was B73AAED3E7DC030EC41B44D7CEA136CFF41076D9B422C42DC5C3B6115141C053.
    // Re-captured 2026-11-20 for D435's FIRST AMENDMENT (his "1, build it"): the opening word
    // (Initium) of two notes or more with no end anchor ends on a last note drawn from the
    // corpus's opening words (retried; the nearest try kept), and one of three notes or more must
    // sound the reciting tone. Changes every Initium walk only: with the Walker knob "Opening
    // word reaches the reciting tone" off, the old digest below comes back exactly (checked).
    // Pre-amendment digest was 770F9353584D7C5C0C419DD915FC33E8D897E1EFC8210320617F41ABE5DC87ED.
    // Re-captured 2026-11-18 for D526 (his "1, build it"): an ordinary (Body) word of two notes
    // or more with no end anchor must end on its drawn last note (retried; the nearest try kept
    // when all miss), and the two repeat weights re-calibrated (1.1, last note 3.2). Changes
    // every Body walk.
    // Pre-D526 digest was 964A25AE3C19136A30E667539C93444A800C38FAD04250BA2BFCD057B11B8E97.
    // Re-captured 2026-11-18 for D525 (his "1, build it"): an ordinary (Body) word with no
    // word before it (a phrase opening) starts on a note drawn from the corpus's phrase-
    // opening Body words of its mode, not on the mediant. Changes every such Body walk.
    // Pre-D525 digest was 6CB523335ED2691E195A2AE2704B3891AAAB40B80766F56903C48430F5CAC2FA.
    // Re-captured 2026-11-18 for D524 (his "1, build it"): an ordinary (Body) word's note
    // count is drawn from the corpus's Body words of its mode, and it may repeat a note by
    // the two calibrated weights; the walker's valley search now reads a rise through a
    // repeated note, as the framed-tritone analyzer does. Changes every Body walk.
    // Pre-D524 digest was 6EE16F027795007054A292E3851926430BE2148E806E8B3659D63532B19AB9A6.
    // Re-captured 2026-11-16 for the D518 FIRST AMENDMENT (his "yes, build A"): an
    // ordinary (Body) word aims at a last note drawn from the corpus's Body words of
    // its mode, not at the reciting tone. Changes every Body walk.
    // Pre-amendment digest was 1DFD9698D011B3F0602A6FA8BD50068CD40BBEEAD10867E31A24AB579395DB58.
    // Re-captured 2026-09-07 for D295 (the ISS-228 corpus repair): interior
    // division marks no longer truncate, so the regenerated corpus carries the
    // BD melodies whole and recovers the previously-empty punctuated-clef
    // entries — the initium figure tables draw from a changed population, and
    // the one landed D248 constant the repaired corpus moved (Third interval
    // weight 0.716 → 0.715) was corrected in the same commit. Every seeded
    // walk changes. His order ("We best do that now").
    // Pre-D295 digest was 7C9647742C52500C233319B2B56E6D8EB4961A559B88834AA8C00FA8211DDD3C.
    // Re-captured 2026-09-04 for the audit-2001 repairs: the forcing draw now
    // honors the repercussion run cap (RunMax, D248's corpus P95 — 9-sounding
    // drones no longer ship at mid dials), and all six ornament weights were
    // recalibrated to ALSO fit the corpus departure RATE (15.1% of tenor notes
    // in recitation-like words; the walker sat at ~4%). Changes every
    // recitation walk again.
    // Pre-repair digest was DA07434CEDDBC26A87F40D2CFAF99A7FF63FBBC259BCA539ED7189A9971EE553.
    // Re-captured 2026-09-03 for the D279 FIRST AMENDMENT ("adjusts to fit the
    // corpus. My ruling overruled."): the conjunct budget and period-2 wobble
    // bans yield inside a recitation word's tenor ornament, and all six ornament
    // weights are recalibrated so the measured departure/continuation shares fit
    // the corpus (55/34/11 and 57/31/12). Changes every recitation walk again.
    // Pre-amendment digest was 32A5010833941932EAADFF7D8E92DE67EA61814FFF13B74B4E9A2C198B75E7DE.
    // Re-captured 2026-09-03 for D279: the recitation ornament profile (the
    // above-tenor event as a returning ornament) deliberately changes every
    // recitation (Sustained) walk; his order after the corpus probes.
    // Pre-D279 digest was E461F308EA0324E22359C17AFA3685AE60DB61E6804307728092633958DE64EC.
    // Re-captured 2026-08-26 for D248: the corpus-shaped walker defaults
    // (interval weights, fifth leap debt, repercussion run cap and dial
    // default, opening start weights) and the corpus initium figure table
    // (his 1b(i)) deliberately change every walk — the accepted seed-output
    // consequence of the landing, on his wholesale approval of
    // WALKER_CORPUS_DEFAULTS.md ("I'll take your word for it").
    // Pre-D248 digest was DE4F542687C2896C39620C65F0A25CA3FB76B29A97F9BA6EF96AEB11EDED22FB.
    // Pre-D236 digest was 9D98730A8F731318646EA2B7E59C31FA576F46CED8144F2C69E9B108185D3B4E.
    // Re-captured 2026-12-09 for D435 eighth amendment (his "1, build it."): the opening word's note
    // count drawn by the next word's kind with no upper limit changes every Initium walk of count 0.
    // With the switch off the digest is the one before (the test below).
    // Pre-D435-eighth digest was C36B91055C7529E2771577D466A893A8934CF1377F9490446E1D77630CEB8116.
    // Re-captured 2026-12-11 for D574 (his "1."): in modes 3, 4, 7 and 8 an F and a B a tritone apart
    // with one note between them are weighed as the antiphons sing them (Grammar.FAndBFigures).
    // Changes walks of those four modes only. With the switch off the digest is the one before (the
    // test below).
    // Pre-D574 digest was 92C3DAF53B4CEDCDA4B6AD083E78BE92D2272552B428BE104129DFB08991CFD6.
    private const string ExpectedDigest = "88C93AFEE6C6097B58CDEE5E4C074EA829214574FD7DA9BE9451E050456326D1";

    /// <summary>D574 (2026-12-11): the digest before it. With the Walker's "F and B as in the
    /// antiphons" switch off, every walk is as it was.</summary>
    private const string DigestBeforeTheFAndBFigures = "92C3DAF53B4CEDCDA4B6AD083E78BE92D2272552B428BE104129DFB08991CFD6";

    /// <summary>D435 eighth amendment (2026-12-09): the digest before it. With the Walker's
    /// "Length by the next word" switch off, every walk is as it was.</summary>
    private const string DigestBeforeTheEighthAmendment = "C36B91055C7529E2771577D466A893A8934CF1377F9490446E1D77630CEB8116";

    private static WalkerParameters WithoutTheFAndBFigures => WalkerParameters.Default with
    {
        IntervalWeights = WalkerParameters.Default.IntervalWeights with { FAndBAsInTheAntiphons = false }
    };

    [Fact]
    public void With_F_and_B_as_in_the_antiphons_off_every_walk_is_as_before()
    {
        using var scope = WalkerParameters.BeginScope(WithoutTheFAndBFigures);
        double priorRep = RepercussionParameters.Dial;
        double priorConj = ConjunctDominanceParameters.Dial;
        try
        {
            Assert.Equal(DigestBeforeTheFAndBFigures, Digest());
        }
        finally
        {
            RepercussionParameters.Dial = priorRep;
            ConjunctDominanceParameters.Dial = priorConj;
        }
    }

    [Fact]
    public void With_the_opening_length_by_the_next_word_off_every_walk_is_as_before()
    {
        // D574 came after that amendment, so its switch is off here too.
        using var scope = WalkerParameters.BeginScope(WithoutTheFAndBFigures with
        {
            Opening = WalkerParameters.Default.Opening with { LengthByNextWord = false }
        });
        double priorRep = RepercussionParameters.Dial;
        double priorConj = ConjunctDominanceParameters.Dial;
        try
        {
            Assert.Equal(DigestBeforeTheEighthAmendment, Digest());
        }
        finally
        {
            RepercussionParameters.Dial = priorRep;
            ConjunctDominanceParameters.Dial = priorConj;
        }
    }

    [Fact]
    public void Walk_GoldenVectors_AreByteIdentical()
    {
        double priorRep = RepercussionParameters.Dial;
        double priorConj = ConjunctDominanceParameters.Dial;
        try
        {
            string digest = Digest();

            // Re-capture escape (mirrors ZYLAFAUN_MORPHOLOGY_REPORT): set the
            // env var to a file path and the run writes the full digest there,
            // so a deliberate generation change updates ExpectedDigest in one
            // step instead of scraping a truncated assertion message.
            string? capturePath = Environment.GetEnvironmentVariable("ZYLAFAUN_WALKER_GOLDEN");
            if (!string.IsNullOrEmpty(capturePath))
                System.IO.File.WriteAllText(capturePath, digest);

            Assert.Equal(ExpectedDigest, digest);
        }
        finally
        {
            RepercussionParameters.Dial = priorRep;
            ConjunctDominanceParameters.Dial = priorConj;
        }
    }

    /// <summary>Every kind, mode, dial, count and seed of the golden set walked under the ambient
    /// Walker record; the SHA-256 of the lines. Sets the two dials (the callers restore them).</summary>
    private static string Digest()
    {
        {
            int[] seeds = { 1, 42, 99 };
            double[] dials = { 0.0, 0.65, 1.0 };
            int[] counts = { 0, 8 };

            var sb = new StringBuilder();
            foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
            {
                foreach (int mode in Enumerable.Range(1, 8))
                {
                    foreach (double dial in dials)
                    {
                        ConjunctDominanceParameters.Dial = dial;
                        RepercussionParameters.Dial = dial;
                        foreach (int count in counts)
                        {
                            foreach (int seed in seeds)
                            {
                                var r = StochasticWordGenerator.Generate(
                                    mode, kind, TextureState.SemiOrnate, null, count, new Random(seed));

                                sb.Append((int)kind).Append('|')
                                  .Append(mode).Append('|')
                                  .Append(dial.ToString("F2", CultureInfo.InvariantCulture)).Append('|')
                                  .Append(count).Append('|')
                                  .Append(seed).Append(':')
                                  .Append(string.Join(",", r))
                                  .Append('\n');
                            }
                        }
                    }
                }
            }

            return Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
        }
    }
}
