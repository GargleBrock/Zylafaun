using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Symbols;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Editing;

namespace Zylafaun.Tests;

/// <summary>
/// D589 second amendment: the Sketch's key signatures and the score's key-signature events are
/// one truth, the score's; the Sketch's members read theirs from the score and write theirs
/// into it.
/// </summary>
public class SketchKeyMirrorTests
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    /// <summary>Eight bars, two voices: division "One" holding sections A (bars 1-2) and B (3-4), then section C (5-8).</summary>
    private static (Composition Score, FormDivision One, FormSection A, FormSection B, FormSection C) Sketched()
    {
        var score = new Composition(surfaceChannelCount: 2, initialMeasureCount: 8);
        var a = new FormSection { Label = "A" };
        var b = new FormSection { Label = "B" };
        var c = new FormSection { Label = "C" };
        var one = new FormDivision { Label = "One", Sections = { a, b } };
        score.SketchForm.Members.Add(one);
        score.SketchForm.Members.Add(c);
        var leaves = new[] { a, a, b, b, c, c, c, c };
        for (int i = 0; i < leaves.Length; i++) score.Measures[i].SketchLeafId = leaves[i].Id;
        return (score, one, a, b, c);
    }

    private static SketchKeySignature Key(int letter, string mode, bool plagal = false) =>
        new() { TonicLetter = letter, Mode = mode, Plagal = plagal };

    private static int[] Voices(Composition score) =>
        score.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToArray();

    private static void KeyInScore(Composition score, int channel, int atBar, int letter, string mode, bool plagal = false)
    {
        var signature = IdiomSignature.FromKey(new KeySignature(letter, 0, mode), plagal ? ModeAmbitus.Plagal : ModeAmbitus.Authentic);
        Assert.NotNull(MarkerPlacement.PlaceMarker(score.Measures, (ulong)(atBar - 1) * W, new ZyKeySignature(signature), channel));
    }

    private static string? KeyOf(Composition score, int channel, int atBar) =>
        score.ChannelKeySignatureAt(channel, (ulong)(atBar - 1) * W)?.Signature.LaneName;

    [Fact]
    public void FromScore_ReadsEachMembersKeyAtItsFirstBar_AndAMemberFollowingSetsNone()
    {
        var (score, one, a, b, c) = Sketched();
        foreach (int v in Voices(score))
        {
            KeyInScore(score, v, 1, 1, "Dorian");
            KeyInScore(score, v, 5, 2, "Phrygian", plagal: true);
        }

        Assert.True(SketchKeyMirror.FromScore(score, out var said));
        Assert.Empty(said);
        Assert.Equal("D Dorian", score.SketchForm.KeySignature!.Name);
        Assert.Null(one.KeySignature);
        Assert.Null(a.KeySignature);
        Assert.Null(b.KeySignature);
        Assert.Equal("E Hypophrygian", c.KeySignature!.Name);

        Assert.False(SketchKeyMirror.FromScore(score, out _));   // settled: reading again changes nothing
    }

    [Fact]
    public void FromScore_KeepsAMembersOwnKeyWhenItIsTheOneTheScoreHolds()
    {
        var (score, _, a, _, _) = Sketched();
        a.KeySignature = Key(1, "Dorian");
        foreach (int v in Voices(score)) KeyInScore(score, v, 1, 1, "Dorian");
        SketchKeyMirror.FromScore(score, out _);
        Assert.Equal("D Dorian", score.SketchForm.KeySignature!.Name);
        Assert.Equal("D Dorian", a.KeySignature!.Name);   // set here, and the same: kept
    }

    [Fact]
    public void FromScore_VoicesDisagreeing_LeaveTheMemberFollowing_AndSaySo()
    {
        var (score, _, _, _, c) = Sketched();
        var voices = Voices(score);
        KeyInScore(score, voices[0], 5, 2, "Phrygian");
        KeyInScore(score, voices[1], 5, 4, "Dorian");
        c.KeySignature = Key(1, "Dorian");
        Assert.True(SketchKeyMirror.FromScore(score, out var said));
        Assert.Null(c.KeySignature);
        Assert.Contains(said, s => s.Contains("measure 5") && s.Contains("do not agree"));
    }

    [Fact]
    public void FromScore_AKeyChangeInsideAMember_StaysInTheScore_AndIsSaid()
    {
        var (score, _, _, _, c) = Sketched();
        foreach (int v in Voices(score)) KeyInScore(score, v, 7, 4, "Mixolydian");   // inside C (bars 5-8)
        SketchKeyMirror.FromScore(score, out var said);
        Assert.Null(c.KeySignature);
        Assert.Contains(said, s => s.Contains("measure 7") && s.Contains("section 'C'"));
    }

    [Fact]
    public void ToScore_WritesTheSketchsKeysOnEveryVoice_AndReadingBackChangesNothing()
    {
        var (score, _, a, b, c) = Sketched();
        a.KeySignature = Key(1, "Dorian");
        c.KeySignature = Key(2, "Phrygian");

        Assert.Equal(6, SketchKeyMirror.ToScore(score));   // three keys on two voices
        foreach (int v in Voices(score))
        {
            Assert.Equal("D Dorian (authentic)", KeyOf(score, v, 1));
            Assert.Equal("C Major", KeyOf(score, v, 3));   // B follows One, which follows the composition: C major
            Assert.Equal("E Phrygian (authentic)", KeyOf(score, v, 5));
        }
        Assert.Equal(0, SketchKeyMirror.ToScore(score));

        // Read back, the Sketch takes the score's shape: the composition's key is the key at
        // bar 1, and B, in C major against it, now says so itself. The keys at every bar stand.
        Assert.True(SketchKeyMirror.FromScore(score, out _));
        Assert.Equal("D Dorian", score.SketchForm.KeySignature!.Name);
        Assert.Equal("D Dorian", a.KeySignature!.Name);
        Assert.Equal("C major", b.KeySignature!.Name);
        Assert.Equal("E Phrygian", c.KeySignature!.Name);
        Assert.False(SketchKeyMirror.FromScore(score, out _));
        Assert.Equal(0, SketchKeyMirror.ToScore(score));
    }

    [Fact]
    public void Reconcile_WritesWhatTheSketchHeldAndTheScoreLacked_ThenAgrees()
    {
        // A file like "01 Two sections, the melody alone": the modes in the Sketch alone.
        var (score, _, a, b, c) = Sketched();
        a.KeySignature = Key(1, "Dorian");
        b.KeySignature = Key(1, "Dorian");
        c.KeySignature = Key(2, "Phrygian");

        var (written, _, _) = SketchKeyMirror.Reconcile(score);
        Assert.True(written > 0);
        Assert.Equal("D Dorian", a.KeySignature!.Name);
        Assert.Equal("D Dorian", b.KeySignature!.Name);
        Assert.Equal("E Phrygian", c.KeySignature!.Name);
        Assert.Equal("D Dorian (authentic)", CounterpointModeReader.ModeOver(score, new ChrononSpan(0, 4 * W), out _)!.LaneName);
        Assert.Equal("E Phrygian (authentic)", CounterpointModeReader.ModeOver(score, new ChrononSpan(4 * W, 4 * W), out _)!.LaneName);
    }

    // ---------------------------------------------------------------- a Mode attribute as a key (D592)

    [Fact]
    public void KeyOf_ReadsTheModeAndTheTonic_FromTheValueOrTheAtoms()
    {
        var valued = new ZyAttribute { Name = "m", PrimarySymbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Hypophrygian" };
        valued.Atoms.Add(new Atom { Symbol = ZySymbol.Tonic, ValueType = "String", Value = "B♭" });
        Assert.Equal("B♭ Hypophrygian", SketchKeyMirror.KeyOf(valued)!.Name);

        var byAtoms = new ZyAttribute { Name = "m", PrimarySymbol = ZySymbol.Mode };
        byAtoms.Atoms.Add(new Atom { Symbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Dorian" });
        byAtoms.Atoms.Add(new Atom { Symbol = ZySymbol.Tonic, ValueType = "int64", Value = "67" });
        Assert.Equal("G Dorian", SketchKeyMirror.KeyOf(byAtoms)!.Name);

        var bare = new ZyAttribute { Name = "m", PrimarySymbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Mixolydian" };
        Assert.Equal("G Mixolydian", SketchKeyMirror.KeyOf(bare)!.Name);   // the untransposed final

        Assert.Null(SketchKeyMirror.KeyOf(new ZyAttribute { Name = "t", PrimarySymbol = ZySymbol.Tempo, Value = "Dorian" }));
        Assert.Null(SketchKeyMirror.KeyOf(new ZyAttribute { Name = "m", PrimarySymbol = ZySymbol.Mode, Value = "Pelog" }));
    }

    [Fact]
    public void AKeyEnteredInTheScore_ReachesTheSketchsSection()
    {
        var (score, _, _, _, c) = Sketched();
        SketchKeyMirror.FromScore(score, out _);
        Assert.Null(c.KeySignature);
        foreach (int v in Voices(score)) KeyInScore(score, v, 5, 4, "Mixolydian");
        Assert.True(SketchKeyMirror.FromScore(score, out _));
        Assert.Equal("G Mixolydian", c.KeySignature!.Name);
    }

    // ---------------------------------------------------------------- a key taken away in the Sketch

    /// <summary>
    /// His piece of 2026-12-20: three sections, D Dorian (bars 1-3), G Mixolydian (4-5) and
    /// E Phrygian (6-8), two voices, as the Sketch and the score stand once the piece is open.
    /// </summary>
    private static (Composition Score, FormSection[] Sections) InThreeModes()
    {
        var score = new Composition(surfaceChannelCount: 2, initialMeasureCount: 8);
        var sections = new[]
        {
            new FormSection { Label = "Dorian section", KeySignature = Key(1, "Dorian") },
            new FormSection { Label = "Mixolydian section", KeySignature = Key(4, "Mixolydian") },
            new FormSection { Label = "Phrygian section", KeySignature = Key(2, "Phrygian") },
        };
        score.SketchForm.Members.AddRange(sections);
        int[] leaves = { 0, 0, 0, 1, 1, 2, 2, 2 };
        for (int i = 0; i < leaves.Length; i++) score.Measures[i].SketchLeafId = sections[leaves[i]].Id;
        SketchKeyMirror.Reconcile(score);
        return (score, sections);
    }

    /// <summary>The key signatures written on the voices: "1 D Dorian (authentic), 4 C Major"; every voice must have the same.</summary>
    private static string Written(Composition score)
    {
        var each = Voices(score).Select(v => string.Join(", ", score.Measures
            .SelectMany(m => m.GetChannelBar(v)!.Events.OfType<ZyKeySignature>().Select(k => $"{m.MeasureNumber} {k.Signature.LaneName}")))).Distinct();
        return Assert.Single(each);
    }

    /// <summary>A section's key taken away as the drawer's "Set here" box does it, and the score read back.</summary>
    private static void Drop(Composition score, FormTimelineMember member)
    {
        member.KeySignature = null;
        Assert.True(SketchKeyMirror.ToScore(score) > 0);
        SketchKeyMirror.FromScore(score, out _);
        Assert.Null(member.KeySignature);
        Assert.Equal(0, SketchKeyMirror.ToScore(score));   // settled
    }

    [Fact]
    public void KeysTakenAwayFromSections_OneAfterAnother_LeaveTheScoreToo()
    {
        var (score, sections) = InThreeModes();
        Assert.Equal("1 D Dorian (authentic), 4 G Mixolydian (authentic), 6 E Phrygian (authentic)", Written(score));
        Drop(score, sections[1]);
        Assert.Equal("1 D Dorian (authentic), 6 E Phrygian (authentic)", Written(score));
        Drop(score, sections[2]);   // the section before it follows the composition as well
        Assert.Equal("1 D Dorian (authentic)", Written(score));
        Assert.Equal("D Dorian (authentic)", CounterpointModeReader.ModeOver(score, new ChrononSpan(0, 8 * W), out _)!.LaneName);
    }

    [Fact]
    public void TheOnlyKeyOfAPiece_TakenAway_LeavesNoneInTheScore()
    {
        var (score, _, _, b, _) = Sketched();
        b.KeySignature = Key(4, "Mixolydian");
        SketchKeyMirror.Reconcile(score);
        Assert.Equal("3 G Mixolydian (authentic), 5 C Major", Written(score));   // the C major after it, written for it
        Drop(score, b);
        Assert.Equal("", Written(score));
    }

    [Fact]
    public void AKeyTakenAway_LeavesTheNextSectionItsOwn()
    {
        var (score, _, a, b, c) = Sketched();
        a.KeySignature = Key(1, "Dorian");
        b.KeySignature = Key(2, "Phrygian");
        c.KeySignature = Key(2, "Phrygian");
        SketchKeyMirror.Reconcile(score);
        Assert.Equal("1 D Dorian (authentic), 3 E Phrygian (authentic)", Written(score));
        Drop(score, b);
        Assert.Equal("1 D Dorian (authentic), 5 E Phrygian (authentic)", Written(score));
        Assert.Equal("E Phrygian", c.KeySignature!.Name);
    }

    [Fact]
    public void AKeyTakenAway_LeavesVoicesThatDisagreeElsewhereAlone()
    {
        var (score, _, a, b, _) = Sketched();
        var voices = Voices(score);
        a.KeySignature = Key(1, "Dorian");
        b.KeySignature = Key(3, "Lydian");
        SketchKeyMirror.Reconcile(score);   // C major written at bar 5, after the Lydian
        score.Measures[4].GetChannelBar(voices[0])!.Events.OfType<ZyKeySignature>().Single().Signature =
            IdiomSignature.FromKey(new KeySignature(2, 0, "Phrygian"), ModeAmbitus.Authentic);
        score.Measures[4].GetChannelBar(voices[1])!.Events.OfType<ZyKeySignature>().Single().Signature =
            IdiomSignature.FromKey(new KeySignature(4, 0, "Dorian"), ModeAmbitus.Authentic);
        SketchKeyMirror.FromScore(score, out _);

        b.KeySignature = null;
        Assert.True(SketchKeyMirror.ToScore(score) > 0);
        Assert.Equal("D Dorian (authentic)", KeyOf(score, voices[0], 3));
        Assert.Equal("E Phrygian (authentic)", KeyOf(score, voices[0], 5));
        Assert.Equal("G Dorian (authentic)", KeyOf(score, voices[1], 5));
    }

    [Fact]
    public void AtAPiecesOpening_AKeyOfTheScoreTheSketchLacks_Stands()
    {
        var (score, _, a, _, c) = Sketched();
        foreach (int v in Voices(score))
        {
            KeyInScore(score, v, 1, 1, "Dorian");
            KeyInScore(score, v, 5, 2, "Phrygian");
        }
        score.SketchForm.KeySignature = Key(1, "Dorian");
        SketchKeyMirror.Reconcile(score);
        Assert.Equal("1 D Dorian (authentic), 5 E Phrygian (authentic)", Written(score));
        Assert.Equal("E Phrygian", c.KeySignature!.Name);
        Assert.Null(a.KeySignature);
    }
}
