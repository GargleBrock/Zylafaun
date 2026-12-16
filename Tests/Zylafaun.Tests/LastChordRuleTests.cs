using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;

using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>The question about the last chord changes static state every composing test
/// reads (a rejecting asker would fail their pieces); these run with nothing else.</summary>
[CollectionDefinition("LastChordQuestion", DisableParallelization = true)]
public sealed class LastChordQuestionCollection { }

/// <summary>
/// Ruling C147 (2026-11-20): at the piece's close a voice the cadence plan did not give the
/// major third may not take one; a piece the search cannot close so is written once more with
/// the rule lifted, and the user may be asked whether to keep it or reject the seed (Settings,
/// Notifications). D Dorian, the last chord on D3 (50) unless a test says otherwise.
/// </summary>
[Collection("LastChordQuestion")]
public class LastChordRuleTests
{
    private static readonly long W = checked((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE);

    /// <summary>A solved piece of free voices, each a semibreve then its closing semibreve
    /// at bar 2: the given closing pitches, top voice first.</summary>
    private static JointVoiceSearchSuccess Closing(params int[] closes)
    {
        var voices = closes.Select(p => new SolvedVoice(null!,
            new List<VoiceEvent> { new(0, W, p + 2), new(W, W, p) },
            Array.Empty<RuleViolation>())).ToList();
        return new JointVoiceSearchSuccess(voices,
            new SearchDiagnostics(0, 0, 0, Array.Empty<double>(), new Dictionary<string, long>()));
    }

    /// <summary>The plan of the last close (phrase 0): each listed slot closes on the given tone.</summary>
    private static IReadOnlyList<CadencePlanEntry> Plan(params (int Slot, int Close)[] closes)
        => new[]
        {
            new CadencePlanEntry(0, CadenceGrade.Full, 50,
                closes.Select(c => new CadenceVoicePlan(c.Slot, CadenceRole.Altizans, CadenceDevice.None,
                    Array.Empty<PlannedShape>(),
                    new[] { new PlannedPitch(1, -1, c.Close, ClosingTone: true) })).ToList()),
        };

    // ── The style carries the rule ───────────────────────────────────────────

    [Fact]
    public void LateRenaissancePolyphony_RefusesTheMajorThirdToAVoiceThePlanDidNotGiveIt()
    {
        var preset = StyleSettingsPresets.For(StyleSettingsPresets.LateRenaissancePolyphony)!;
        Assert.True(preset.SonorityProfile!.LastSonorityUnplannedMajorThirdRefused);
        Assert.True(PalestrinaCorpusProfiles.Sonority.LastSonorityUnplannedMajorThirdRefused);
    }

    // ── What the last chord holds, told in words ─────────────────────────────

    [Fact]
    public void AChordOfTheFinalItsFifthAndThePlannedThird_HoldsNothingRefused()
    {
        // D3, A3, F sharp 4 (planned in slot 1), D4.
        var written = Closing(62, 66, 57, 50);
        Assert.Null(MultiVoiceComposer.LastChordLapse(written, null, Plan((1, 66)), 0));
        // An open chord, no third at all, holds nothing refused either.
        Assert.Null(MultiVoiceComposer.LastChordLapse(Closing(62, 57, 50), null, Plan(), 0));
    }

    [Fact]
    public void AMajorThirdTheVoiceWasNotGiven_IsTold()
    {
        // The plan drew no third; the inner voice took F sharp.
        string? lapse = MultiVoiceComposer.LastChordLapse(Closing(62, 66, 57, 50), null, Plan((1, 57)), 0);
        Assert.NotNull(lapse);
        Assert.Contains("major third (F sharp over D)", lapse);
        Assert.Contains("did not give", lapse);
        // The plan gave the third to slot 2; slot 1 took it instead.
        Assert.NotNull(MultiVoiceComposer.LastChordLapse(Closing(62, 66, 57, 50), null, Plan((2, 66)), 0));
    }

    [Fact]
    public void AMinorThirdOrAnotherTone_IsTold()
    {
        string? minor = MultiVoiceComposer.LastChordLapse(Closing(62, 65, 57, 50), null, Plan(), 0);
        Assert.Contains("a minor third (F over D)", minor);
        string? sixth = MultiVoiceComposer.LastChordLapse(Closing(62, 59, 57, 50), null, Plan(), 0);
        Assert.Contains("a tone other than the final", sixth);
        Assert.Contains("B over D", sixth);
    }

    [Fact]
    public void TheSoundingChant_CountsInTheLastChord()
    {
        // The chant sounds and closes on F natural over the voices' D: a minor third.
        var chant = new List<VoiceEvent> { new(0, W, 64), new(W, W, 65) };
        Assert.Contains("minor third", MultiVoiceComposer.LastChordLapse(Closing(62, 57, 50), chant, Plan(), 0));
    }

    // ── The question: asked, or kept without asking ──────────────────────────

    [Fact]
    public void WithTheSwitchOn_TheUserIsAsked_AndHisAnswerStands()
    {
        var oldAsker = LastChordNegotiation.Asker;
        try
        {
            LastChordNegotiation.AskSettingOverride = () => true;
            var asked = new List<string>();
            LastChordNegotiation.Asker = m => { asked.Add(m); return false; };
            Assert.False(LastChordNegotiation.Keeps(17, "the last chord holds a minor third (F over D)"));
            LastChordNegotiation.Asker = m => { asked.Add(m); return true; };
            Assert.True(LastChordNegotiation.Keeps(18, "the last chord holds a minor third (F over D)"));
            Assert.Equal(2, asked.Count);
            Assert.Contains("Seed 17", asked[0]);
            Assert.Contains("minor third (F over D)", asked[0]);
        }
        finally
        {
            LastChordNegotiation.Asker = oldAsker;
            LastChordNegotiation.AskSettingOverride = null;
        }
    }

    [Fact]
    public void WithTheSwitchOff_OrNoWindow_ThePieceIsKeptWithoutAsking()
    {
        var oldAsker = LastChordNegotiation.Asker;
        try
        {
            bool asked = false;
            LastChordNegotiation.Asker = _ => { asked = true; return false; };
            LastChordNegotiation.AskSettingOverride = () => false;
            Assert.True(LastChordNegotiation.Keeps(17, "the last chord holds a minor third (F over D)"));
            Assert.False(asked);

            LastChordNegotiation.Asker = null;
            LastChordNegotiation.AskSettingOverride = () => true;
            Assert.True(LastChordNegotiation.Keeps(17, "the last chord holds a minor third (F over D)"));
        }
        finally
        {
            LastChordNegotiation.Asker = oldAsker;
            LastChordNegotiation.AskSettingOverride = null;
        }
    }

    [Fact]
    public void ANewSettingsFile_AsksByDefault()
        => Assert.True(new Zylafaun.Services.Settings.SharedSettings().AskWhenLastChordBreaksStyleRule);
}
