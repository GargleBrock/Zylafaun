using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests.GregorianChant
{
    public class LeapPolicyTests
    {
        [Fact]
        public void CreateSoftMode_ConfiguresCorrectDefaults()
        {
            var policy = LeapPolicy.CreateSoftMode();

            Assert.False(policy.StrictMode);
            Assert.True(policy.ConsecutiveLeapAllowed);
            Assert.True(policy.RelaxedHealingAllowed);
            Assert.False(policy.RequireImmediateHealing);
        }

        [Fact]
        public void CreateStrictMode_ConfiguresCorrectDefaults()
        {
            var policy = LeapPolicy.CreateStrictMode();

            Assert.True(policy.StrictMode);
            Assert.False(policy.ConsecutiveLeapAllowed);
            Assert.False(policy.RelaxedHealingAllowed);
            Assert.True(policy.RequireImmediateHealing);
        }

        [Fact]
        public void Validate_RejectsInvalidMaxLeapSize()
        {
            var policy = new LeapPolicy { MaxAllowedLeapSize = 1 };

            bool valid = policy.Validate(out string error);

            Assert.False(valid);
            Assert.Contains("MaxAllowedLeapSize", error);
        }

        [Fact]
        public void Validate_RejectsInvalidStepwiseWindow()
        {
            var policy = new LeapPolicy
            {
                PostLeapStepwiseWindowMin = 5,
                PostLeapStepwiseWindowMax = 3
            };

            bool valid = policy.Validate(out string error);

            Assert.False(valid);
            Assert.Contains("PostLeapStepwiseWindowMin", error);
        }
    }

    public class ModeProfileTests
    {
        [Fact]
        public void Validate_RejectsInvalidAmbitus()
        {
            var mode = new ModeProfile
            {
                AmbitusLow = 5,
                AmbitusHigh = 3,
                FinalApproachPatterns = new List<CadencePattern> { BuiltInCadencePatterns.DirectToFinal }
            };

            bool valid = mode.Validate(out string error);

            Assert.False(valid);
            Assert.Contains("AmbitusLow", error);
        }

        [Fact]
        public void Validate_RejectsDominantOutsideAmbitus()
        {
            var mode = new ModeProfile
            {
                AmbitusLow = 0,
                AmbitusHigh = 8,
                Dominant = 10,
                FinalApproachPatterns = new List<CadencePattern> { BuiltInCadencePatterns.DirectToFinal }
            };

            bool valid = mode.Validate(out string error);

            Assert.False(valid);
            Assert.Contains("Dominant", error);
        }

        [Fact]
        public void Validate_RejectsEmptyFinalApproachSet()
        {
            var mode = new ModeProfile
            {
                AmbitusLow = -5,
                AmbitusHigh = 8,
                Dominant = 5,
                FinalApproachPatterns = new List<CadencePattern>()
            };

            bool valid = mode.Validate(out string error);

            Assert.False(valid);
            Assert.Contains("FinalApproachPatterns", error);
        }
    }

    public class CandidateProposerTests
    {
        [Fact]
        public void ProposeCandidates_IncludesStepwiseMotion()
        {
            var mode = ModePresets.Dorian;
            var policy = LeapPolicy.CreateSoftMode();
            var proposer = new CandidateProposer(mode, policy);

            var candidates = proposer.ProposeCandidates(0); // From final

            Assert.Contains(1, candidates);  // Up step
            Assert.Contains(-1, candidates); // Down step
        }

        [Fact]
        public void ProposeCandidates_RespectsAmbitus()
        {
            var mode = new ModeProfile
            {
                Final = 0,
                Dominant = 5,
                AmbitusLow = 0,
                AmbitusHigh = 5,
                FinalApproachPatterns = new List<CadencePattern> { BuiltInCadencePatterns.DirectToFinal },
                MediationCadencePatterns = new List<CadencePattern> { BuiltInCadencePatterns.ToDominant(5) }
            };
            var policy = LeapPolicy.CreateSoftMode();
            var proposer = new CandidateProposer(mode, policy);

            var candidates = proposer.ProposeCandidates(0); // At lower bound

            Assert.DoesNotContain(-1, candidates); // Can't go below ambitus
            Assert.Contains(1, candidates);        // Can go up
        }

        [Fact]
        public void IsLeap_CorrectlyIdentifiesLeaps()
        {
            Assert.False(CandidateProposer.IsLeap(0, 0));  // Repeat
            Assert.False(CandidateProposer.IsLeap(0, 1));  // Step
            Assert.True(CandidateProposer.IsLeap(0, 2));   // Small leap
            Assert.True(CandidateProposer.IsLeap(0, 3));   // Medium leap
        }

        [Fact]
        public void GetMotionDirection_ReturnsCorrectDirection()
        {
            Assert.Equal(0, CandidateProposer.GetMotionDirection(5, 5));   // Repeat
            Assert.Equal(1, CandidateProposer.GetMotionDirection(3, 5));   // Ascending
            Assert.Equal(-1, CandidateProposer.GetMotionDirection(5, 3));  // Descending
        }
    }

    public class ConstraintFilterTests
    {
        [Fact]
        public void FilterCandidates_RejectsAmbitusViolations()
        {
            var mode = new ModeProfile
            {
                Final = 0,
                Dominant = 0,
                AmbitusLow = 0,
                AmbitusHigh = 8,
                FinalApproachPatterns = new List<CadencePattern> { BuiltInCadencePatterns.DirectToFinal },
                MediationCadencePatterns = new List<CadencePattern> { BuiltInCadencePatterns.ToDominant(5) }
            };
            var policy = LeapPolicy.CreateSoftMode();
            policy.MaxAllowedLeapSize = 12; // isolate ambitus behavior

            var filter = new ConstraintFilter(mode, policy);
            var context = new StochasticChantPitchContext { History = new List<int> { 5 } };

            var candidates = new List<int> { -1, 0, 5, 9 }; // -1 and 9 outside ambitus

            var valid = filter.FilterCandidates(candidates, context);

            Assert.DoesNotContain(-1, valid);
            Assert.DoesNotContain(9, valid);
            Assert.Contains(0, valid);
            Assert.Contains(5, valid);
        }

        [Fact]
        public void FilterCandidates_EnforcesMaxRepeatRun()
        {
            var mode = ModePresets.Dorian;
            var policy = LeapPolicy.CreateSoftMode();
            var filter = new ConstraintFilter(mode, policy, maxRepeatRun: 3);
            
            var context = new StochasticChantPitchContext
            {
                History = new List<int> { 5, 5, 5 } // Three consecutive repeats
            };

            var candidates = new List<int> { 4, 5, 6 };

            var valid = filter.FilterCandidates(candidates, context);

            Assert.DoesNotContain(5, valid); // Fourth repeat rejected
            Assert.Contains(4, valid);
            Assert.Contains(6, valid);
        }

        [Fact]
        public void FilterCandidates_StrictMode_RejectsConsecutiveLeaps()
        {
            var mode = new ModeProfile
            {
                Final = 0,
                Dominant = 0,
                AmbitusLow = -20,
                AmbitusHigh = 20,
                FinalApproachPatterns = new List<CadencePattern> { BuiltInCadencePatterns.DirectToFinal },
                MediationCadencePatterns = new List<CadencePattern> { BuiltInCadencePatterns.ToDominant(5) }
            };
            var policy = LeapPolicy.CreateStrictMode();
            policy.RequireImmediateHealing = false; // isolate consecutive-leap rule for this test
            policy.MaxAllowedLeapSize = 12;          // avoid interval-size rejection

            var filter = new ConstraintFilter(mode, policy);

            var context = new StochasticChantPitchContext
            {
                History = new List<int> { 0, 3 } // Previous was a leap (+3)
            };

            // From currentDegree=3:
            // - 4 is a step (should be allowed)
            // - 5 is a leap (+2) and would be a consecutive leap (should be rejected)
            Assert.True(filter.IsValidCandidate(4, context, out var reasonStep), reasonStep);
            Assert.False(filter.IsValidCandidate(5, context, out var reasonLeap));
            Assert.Contains("consecutive", reasonLeap);
        }

        [Fact]
        public void FilterCandidates_StrictMode_RequiresImmediateHealing()
        {
            var mode = ModePresets.Dorian;
            var policy = LeapPolicy.CreateStrictMode();
            var filter = new ConstraintFilter(mode, policy);

            var context = new StochasticChantPitchContext
            {
                History = new List<int> { 0, 3 } // Leap up by 3
            };

            var candidates = new List<int> { 2, 4 }; // 2 is healing step down, 4 is step up

            var valid = filter.FilterCandidates(candidates, context);

            Assert.Contains(2, valid);       // Healing step allowed
            Assert.DoesNotContain(4, valid); // Wrong direction
        }

        [Fact]
        public void FilterCandidates_SiteOscillation_Rejects_ABAB_Toggle()
        {
            var mode = new ModeProfile
            {
                Final = 0,
                Dominant = 0,
                AmbitusLow = -20,
                AmbitusHigh = 20,
                FinalApproachPatterns = new List<CadencePattern> { BuiltInCadencePatterns.DirectToFinal },
                MediationCadencePatterns = new List<CadencePattern> { BuiltInCadencePatterns.ToDominant(5) }
            };

            var policy = LeapPolicy.CreateSoftMode();
            policy.MaxAllowedLeapSize = 12;

            var filter = new ConstraintFilter(mode, policy, maxRepeatRun: 10, hardRejectSiteOscillation: true);

            var context = new StochasticChantPitchContext
            {
                History = new List<int> { 0, 1, 0 }
            };

            Assert.False(filter.IsValidCandidate(1, context, out var reason));
            Assert.Contains("Oscillation", reason, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void FilterCandidates_SiteOscillation_Rejects_Pivot_Oscillation()
        {
            var mode = new ModeProfile
            {
                Final = 0,
                Dominant = 0,
                AmbitusLow = -20,
                AmbitusHigh = 20,
                FinalApproachPatterns = new List<CadencePattern> { BuiltInCadencePatterns.DirectToFinal },
                MediationCadencePatterns = new List<CadencePattern> { BuiltInCadencePatterns.ToDominant(5) }
            };

            var policy = LeapPolicy.CreateSoftMode();
            policy.MaxAllowedLeapSize = 12;

            var filter = new ConstraintFilter(mode, policy, maxRepeatRun: 10, hardRejectSiteOscillation: true);

            var context = new StochasticChantPitchContext
            {
                History = new List<int> { 0, 1, 0, -1, 0 }
            };

            Assert.False(filter.IsValidCandidate(1, context, out var reason1));
            Assert.Contains("Oscillation", reason1, StringComparison.OrdinalIgnoreCase);

            Assert.False(filter.IsValidCandidate(-1, context, out var reason2));
            Assert.Contains("Oscillation", reason2, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void FilterCandidates_Rejects_SmoothHill_Contour()
        {
            var mode = new ModeProfile
            {
                Final = 0,
                Dominant = 0,
                AmbitusLow = -50,
                AmbitusHigh = 50,
                FinalApproachPatterns = new List<CadencePattern> { BuiltInCadencePatterns.DirectToFinal },
                MediationCadencePatterns = new List<CadencePattern> { BuiltInCadencePatterns.ToDominant(5) }
            };

            var policy = LeapPolicy.CreateSoftMode();
            policy.MaxAllowedLeapSize = 12;

            var filter = new ConstraintFilter(mode, policy, maxRepeatRun: 10, hardRejectSiteOscillation: false);

            // 0, +1, +2, +3, +2, +1 then candidate 0 completes the hill
            var context = new StochasticChantPitchContext
            {
                History = new List<int> { 0, 1, 2, 3, 2, 1 }
            };

            Assert.False(filter.IsValidCandidate(0, context, out var reason));
            Assert.Contains("hill", reason, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void FilterCandidates_Rejects_RepeatedSmoothHill_Contour()
        {
            var mode = new ModeProfile
            {
                Final = 0,
                Dominant = 0,
                AmbitusLow = -50,
                AmbitusHigh = 50,
                FinalApproachPatterns = new List<CadencePattern> { BuiltInCadencePatterns.DirectToFinal },
                MediationCadencePatterns = new List<CadencePattern> { BuiltInCadencePatterns.ToDominant(5) }
            };

            var policy = LeapPolicy.CreateSoftMode();
            policy.MaxAllowedLeapSize = 12;

            var filter = new ConstraintFilter(mode, policy, maxRepeatRun: 10, hardRejectSiteOscillation: false, hardRejectRepeatedPatterns3To5: true);

            // First hill: 0,1,2,3,2,1,0
            // Then start second hill: 1,2,3,2,1 then candidate 0 completes second hill (same interval pattern)
            var context = new StochasticChantPitchContext
            {
                History = new List<int> { 0, 1, 2, 3, 2, 1, 0, 1, 2, 3, 2, 1 }
            };

            Assert.False(filter.IsValidCandidate(0, context, out var reason));

            // Some implementations may classify the second hill as a generic smooth hill rather than explicitly "repeated".
            // Either way, it must be rejected.
            Assert.Contains("hill", reason, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void FilterCandidates_Rejects_Repeated3NotePattern()
        {
            var mode = new ModeProfile
            {
                Final = 0,
                Dominant = 0,
                AmbitusLow = -50,
                AmbitusHigh = 50,
                FinalApproachPatterns = new List<CadencePattern> { BuiltInCadencePatterns.DirectToFinal },
                MediationCadencePatterns = new List<CadencePattern> { BuiltInCadencePatterns.ToDominant(5) }
            };

            var policy = LeapPolicy.CreateSoftMode();
            policy.MaxAllowedLeapSize = 12;

            var filter = new ConstraintFilter(mode, policy, maxRepeatRun: 10, hardRejectSiteOscillation: false, hardRejectRepeatedPatterns3To5: true);

            // +2, +1, 0, +2, +1 then candidate 0 repeats the 3-note pattern
            var context = new StochasticChantPitchContext
            {
                History = new List<int> { 2, 1, 0, 2, 1 }
            };

            Assert.False(filter.IsValidCandidate(0, context, out var reason));
            Assert.Contains("pattern", reason, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("3", reason, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void FilterCandidates_Rejects_Reappearing3NotePattern_InRecentWindow()
        {
            var mode = new ModeProfile
            {
                Final = 0,
                Dominant = 0,
                AmbitusLow = -50,
                AmbitusHigh = 50,
                FinalApproachPatterns = new List<CadencePattern> { BuiltInCadencePatterns.DirectToFinal },
                MediationCadencePatterns = new List<CadencePattern> { BuiltInCadencePatterns.ToDominant(5) }
            };

            var policy = LeapPolicy.CreateSoftMode();
            policy.MaxAllowedLeapSize = 12;

            var filter = new ConstraintFilter(mode, policy, maxRepeatRun: 10, hardRejectSiteOscillation: false, hardRejectRepeatedPatterns3To5: true);

            // Pattern [2, 1, 0] appears early; later candidate would recreate the same 3-gram.
            var context = new StochasticChantPitchContext
            {
                History = new List<int> { 2, 1, 0, 7, 8, 9, 2, 1 }
            };

            Assert.False(filter.IsValidCandidate(0, context, out var reason));
            Assert.Contains("pattern", reason, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("3", reason, StringComparison.OrdinalIgnoreCase);
        }
    }

    public class ScoringModelTests
    {
        [Fact]
        public void ScoreCandidate_PrefersStepping()
        {
            var mode = ModePresets.Dorian;
            var policy = LeapPolicy.CreateSoftMode();
            var weights = ScoringWeights.CreateDefault();
            var scorer = new ScoringModel(mode, policy, weights);

            var context = new StochasticChantPitchContext { History = new List<int> { 5 } };

            var stepCandidate = scorer.ScoreCandidate(6, context);   // Step
            var leapCandidate = scorer.ScoreCandidate(8, context);   // Leap

            Assert.True(stepCandidate.TotalScore > leapCandidate.TotalScore);
        }

        [Fact]
        public void ScoreCandidate_PenalizesUnhealedLeap()
        {
            var mode = ModePresets.Dorian;
            var policy = LeapPolicy.CreateSoftMode();
            var weights = ScoringWeights.CreateDefault();
            var scorer = new ScoringModel(mode, policy, weights);

            var context = new StochasticChantPitchContext
            {
                History = new List<int> { 0, 3 } // Previous leap up
            };

            var healingStep = scorer.ScoreCandidate(2, context);   // Step down (healing)
            var unhealedStep = scorer.ScoreCandidate(4, context);  // Step up (not healing)

            Assert.True(healingStep.TotalScore > unhealedStep.TotalScore);
        }

        [Fact]
        public void ScoreCandidate_InitialPlacement_PrefersFinal()
        {
            var mode = ModePresets.Dorian;
            var policy = LeapPolicy.CreateSoftMode();
            var weights = ScoringWeights.CreateDefault();
            var scorer = new ScoringModel(mode, policy, weights);

            var context = new StochasticChantPitchContext { History = new List<int>() };

            var finalScore = scorer.ScoreCandidate(0, context);      // Final
            var dominantScore = scorer.ScoreCandidate(5, context);   // Dominant
            var randomScore = scorer.ScoreCandidate(3, context);     // Random degree

            Assert.True(finalScore.TotalScore > randomScore.TotalScore);
        }
    }

    public class StochasticSelectorTests
    {
        [Fact]
        public void Select_WithSingleCandidate_ReturnsIt()
        {
            var selector = new StochasticSelector(42);
            var candidates = new List<ScoredCandidate>
            {
                new ScoredCandidate { Degree = 5 }
            };

            var result = selector.Select(candidates);

            Assert.Equal(5, result.Selected.Degree);
            Assert.Equal(1.0f, result.Probabilities[5]);
        }

        [Fact]
        public void Select_IsDeterministic_WithSameSeed()
        {
            var candidates = new List<ScoredCandidate>
            {
                new ScoredCandidate { Degree = 0 },
                new ScoredCandidate { Degree = 1 },
                new ScoredCandidate { Degree = 2 }
            };

            candidates[0].AddFeature("test", 5.0f);
            candidates[1].AddFeature("test", 3.0f);
            candidates[2].AddFeature("test", 1.0f);

            var selector1 = new StochasticSelector(42);
            var selector2 = new StochasticSelector(42);

            var result1 = selector1.Select(candidates);
            var result2 = selector2.Select(candidates);

            Assert.Equal(result1.Selected.Degree, result2.Selected.Degree);
        }

        [Fact]
        public void Select_Softmax_ProbabilitiesSumToOne()
        {
            var selector = new StochasticSelector(42, SelectionMode.Softmax);
            var candidates = new List<ScoredCandidate>
            {
                new ScoredCandidate { Degree = 0 },
                new ScoredCandidate { Degree = 1 },
                new ScoredCandidate { Degree = 2 }
            };

            candidates[0].AddFeature("test", 2.0f);
            candidates[1].AddFeature("test", 1.0f);
            candidates[2].AddFeature("test", 0.5f);

            var result = selector.Select(candidates);

            float sum = result.Probabilities.Values.Sum();
            Assert.Equal(1.0f, sum, precision: 4);
        }
    }

    public class ModePresetsTests
    {
        [Fact]
        public void DorianMode_ValidatesSuccessfully()
        {
            var dorian = ModePresets.Dorian;

            bool valid = dorian.Validate(out string error);

            Assert.True(valid, error);
        }

        [Fact]
        public void GetAllModes_ReturnsAllPresets()
        {
            var modes = ModePresets.GetAllModes();

            Assert.Equal(9, modes.Count);
            Assert.Contains(modes, m => m.ModeName.Contains("Aeolian"));
            Assert.Contains(modes, m => m.ModeName.Contains("Dorian"));
            Assert.Contains(modes, m => m.ModeName.Contains("Phrygian"));
            Assert.Contains(modes, m => m.ModeName.Contains("Lydian"));
            Assert.Contains(modes, m => m.ModeName.Contains("Mixolydian"));
            Assert.Contains(modes, m => m.ModeName.Contains("Hypodorian"));
            Assert.Contains(modes, m => m.ModeName.Contains("Hypophrygian"));
            Assert.Contains(modes, m => m.ModeName.Contains("Hypolydian"));
            Assert.Contains(modes, m => m.ModeName.Contains("Hypomixolydian"));
        }

        [Fact]
        public void GetModeByName_FindsDorian()
        {
            var mode = ModePresets.GetModeByName("dorian");

            Assert.NotNull(mode);
            Assert.Contains("Dorian", mode.ModeName);
        }

        [Fact]
        public void Presets_AuthenticAndPlagalPairs_ShareFinal()
        {
            Assert.Equal(ModePresets.Dorian.Final, ModePresets.Hypodorian.Final);
            Assert.Equal(ModePresets.Phrygian.Final, ModePresets.Hypophrygian.Final);
            Assert.Equal(ModePresets.Lydian.Final, ModePresets.Hypolydian.Final);
            Assert.Equal(ModePresets.Mixolydian.Final, ModePresets.Hypomixolydian.Final);
        }

        [Fact]
        public void Presets_AuthenticAndPlagalPairs_HaveDifferentAuthenticFlag()
        {
            Assert.True(ModePresets.Dorian.IsAuthentic);
            Assert.False(ModePresets.Hypodorian.IsAuthentic);

            Assert.True(ModePresets.Phrygian.IsAuthentic);
            Assert.False(ModePresets.Hypophrygian.IsAuthentic);

            Assert.True(ModePresets.Lydian.IsAuthentic);
            Assert.False(ModePresets.Hypolydian.IsAuthentic);

            Assert.True(ModePresets.Mixolydian.IsAuthentic);
            Assert.False(ModePresets.Hypomixolydian.IsAuthentic);
        }

        [Fact]
        public void Presets_PlugalModes_ExtendLowerThanAuthenticCounterpart()
        {
            // Plagal modes are theoretically centered a fourth below their authentic
            // counterpart, so their AmbitusLow should never sit higher than the
            // authentic mode's.  Corpus-verified bounds occasionally tie (Phrygian)
            // or cross-accommodate (Mixolydian extends down to subtonic for cadence),
            // so the structural invariant is `plagal.AmbitusLow <= authentic.AmbitusLow`,
            // not strict inequality.
            Assert.True(ModePresets.Hypodorian.AmbitusLow <= ModePresets.Dorian.AmbitusLow);
            Assert.True(ModePresets.Hypophrygian.AmbitusLow <= ModePresets.Phrygian.AmbitusLow);
            Assert.True(ModePresets.Hypolydian.AmbitusLow <= ModePresets.Lydian.AmbitusLow);
            Assert.True(ModePresets.Hypomixolydian.AmbitusLow <= ModePresets.Mixolydian.AmbitusLow);
        }

        [Fact]
        public void Presets_AllModes_HaveNonEmptyMediationAndFinalCadenceSets()
        {
            foreach (var mode in ModePresets.GetAllModes())
            {
                Assert.NotEmpty(mode.FinalApproachPatterns);
                Assert.NotEmpty(mode.MediationCadencePatterns);
            }
        }
    }

    public class PhrasePlanTests
    {
        [Fact]
        public void Validate_RejectsMismatchedPhraseCounts()
        {
            var plan = new PhrasePlan
            {
                NumPhrases = 2,
                Phrases = new List<PhraseDefinition>
                {
                    new PhraseDefinition { EndingCadenceId = "test" }
                }
            };

            bool valid = plan.Validate(out string error);

            Assert.False(valid);
            Assert.Contains("NumPhrases", error);
        }

        [Fact]
        public void CreateSimple_CreatesValidPlan()
        {
            var plan = PhrasePlan.CreateSimple(20, "test-cadence");

            Assert.Equal(1, plan.NumPhrases);
            Assert.Single(plan.Phrases);
            Assert.Equal(20, plan.Phrases[0].TargetNoteCount);
        }

        [Fact]
        public void GetZoneForNoteIndex_ReturnsCorrectZones()
        {
            var phrase = new PhraseDefinition
            {
                TargetNoteCount = 20,
                ZoneRatios = new ZoneRatios
                {
                    Intonation = 0.20f,   // 0-4
                    Recitation = 0.50f,   // 4-14
                    Mediation = 0.20f,    // 14-18
                    Termination = 0.10f   // 18-20
                }
            };

            Assert.Equal(PhraseZone.Intonation, phrase.GetZoneForNoteIndex(2));
            Assert.Equal(PhraseZone.Recitation, phrase.GetZoneForNoteIndex(10));
            Assert.Equal(PhraseZone.Mediation, phrase.GetZoneForNoteIndex(15));
            Assert.Equal(PhraseZone.Termination, phrase.GetZoneForNoteIndex(19));
        }
    }

    public class GregorianChantTextPipelineTests
    {
        [Fact]
        public void GenerateAmetricChant_CreatesAmetricChannelAndNotes()
        {
            var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var pipeline = new GregorianChantTextPipeline(baseMidi: 60);

            var notes = pipeline.GenerateAmetricChant("Gloria in excelsis Deo", composition);

            var ametricChannel = composition.GetSurfaceChannelsByScoreOrder()
                .FirstOrDefault(c => c.ChannelKind == ChannelKind.AmetricPitchSurface);

            Assert.NotNull(ametricChannel);
            Assert.All(notes, n => Assert.IsType<ZyAMNote>(n));
            Assert.True(notes.Count > 0);

            var measure = composition.Measures.First();
            var bar = measure.GetChannelBar(ametricChannel!.ChannelIndex);
            Assert.IsType<ChannelBar_AMetricVoice>(bar);
            Assert.Equal(notes.Count, bar.EventCount);
        }
    }
}
