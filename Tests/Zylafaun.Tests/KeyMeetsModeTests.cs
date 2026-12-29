using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Symbols;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;
using Zylafaun.Views;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// D592 second amendment (his "Yes, add that question", 2026-12-28): a key signature set where a Mode
/// attribute already names another mode is asked about first, in the Sketch's drawer, at a drop and
/// in the score. The style here sets C Ionian over the whole piece.
/// </summary>
public class KeyMeetsModeTests
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static SketchKeySignature Key(int letter, string mode) => new() { TonicLetter = letter, Mode = mode };
    private static readonly SketchKeySignature DDorian = Key(1, "Dorian");

    private static ZyAttribute Mode(string mode, string name = "Mode") =>
        new() { Name = name, PrimarySymbol = ZySymbol.Mode, ValueType = "Symbol", Value = mode };

    /// <summary>Two voices, sections A (bars 1-4) and B (5-8), no key signature, the style as asked.</summary>
    private static (Composition Score, FormSection A, FormSection B) Piece(string? styleMode = "Ionian")
    {
        var score = new Composition(surfaceChannelCount: 2, initialMeasureCount: 8) { Title = "Eight bars" };
        var a = new FormSection { Label = "A" };
        var b = new FormSection { Label = "B" };
        score.SketchForm.Members.Add(a);
        score.SketchForm.Members.Add(b);
        for (int i = 0; i < 8; i++) score.Measures[i].SketchLeafId = (i < 4 ? a : b).Id;
        var style = score.Idioms[0];
        style.Name = "Modal";
        style.Idiom = IdiomDefaults.DefaultCMajorLike();
        if (styleMode != null) style.Attributes.TryAdd(Mode(styleMode));
        return (score, a, b);
    }

    private static bool TheFormPlacesTheStylesMode(Composition score) =>
        score.Idioms[0].Attributes["Mode"]!.Atoms.Any(a => a.Symbol == ZySymbol.OrganizingElement);

    private static string? Agent(Composition score, int firstBar, int bars) =>
        CounterpointModeReader.ModeOver(score, new ChrononSpan((ulong)(firstBar - 1) * W, (ulong)bars * W), out _)?.LaneName;

    private static string Keys(Composition score) => string.Join(", ", score.Measures.SelectMany(m => m.GetChannelBar(1)!.Events
        .OfType<ZyKeySignature>().Select(k => $"{m.MeasureNumber} {k.Signature.LaneName}")));

    // ------------------------------------------------------------------ the question itself

    [Fact]
    public void AStylesMode_IsMetByAnotherKey_AndTheTextSaysWhatHappens()
    {
        var (score, _, b) = Piece();
        var met = KeyMeetsMode.InSketch(score, b, DDorian)!;
        Assert.Equal("The style Modal sets C Ionian over the whole piece. You are setting the key signature of section B to D Dorian. "
            + "Two modes cannot stand at one place.\n\nIf you set it, C Ionian still stands wherever no key signature is set.",
            met.Question("the key signature of section B"));
        Assert.Equal(("Set the key signature to D Dorian", "Keep C Ionian"), (met.SetText, met.KeepText));
        Assert.False(TheFormPlacesTheStylesMode(score));   // asking changes nothing

        Assert.Equal("D Dorian takes the place of C Ionian in the whole piece.", KeyMeetsMode.InSketch(score, null, DDorian)!.Outcome);
    }

    [Fact]
    public void NothingIsAsked_ForTheSameMode_ForAKeyThatStandsAlready_OrWhenTheFormPlacesTheModes()
    {
        var (score, _, b) = Piece();
        Assert.Null(KeyMeetsMode.InSketch(score, b, Key(0, "Ionian")));

        b.KeySignature = DDorian.Copy();
        Assert.Null(KeyMeetsMode.InSketch(score, b, DDorian));
        Assert.NotNull(KeyMeetsMode.InSketch(score, b, Key(2, "Phrygian")));   // the style's mode is still in its way

        KeyMeetsMode.InSketch(score, b, Key(2, "Phrygian"))!.Approve();
        Assert.True(TheFormPlacesTheStylesMode(score));
        Assert.Null(KeyMeetsMode.InSketch(score, b, Key(2, "Phrygian")));   // asked once

        Assert.Null(KeyMeetsMode.InSketch(Piece(styleMode: null).Score, null, DDorian));
    }

    [Fact]
    public void Approved_TheStoredStylesOwnAttributeIsNotTouched_AndTheStepsGoBackAndForth()
    {
        var (score, _, b) = Piece();
        var stored = score.Idioms[0].Attributes["Mode"]!;
        var undo = new List<Action>();
        var redo = new List<Action>();
        KeyMeetsMode.InSketch(score, b, DDorian)!.Approve(undo, redo);
        Assert.True(TheFormPlacesTheStylesMode(score));
        Assert.Empty(stored.Atoms);
        undo.ForEach(s => s());
        Assert.Same(stored, score.Idioms[0].Attributes["Mode"]);
        redo.ForEach(s => s());
        Assert.True(TheFormPlacesTheStylesMode(score));
        Assert.Single(score.Idioms[0].Attributes);
    }

    [Fact]
    public void AModePlacedOnTheComposition_GoesWhenTheKeyTakesItsWholePlace_AndStaysWhereASectionAloneIsSet()
    {
        var (score, a, b) = Piece(styleMode: null);
        score.Attributes.TryAdd(Mode("Aeolian", "Old mode"));

        var onB = KeyMeetsMode.InSketch(score, b, DDorian)!;
        Assert.Equal("The attribute 'Old mode' sets A Aeolian for the composition.", onB.Says);
        Assert.Equal("A Aeolian still stands wherever no key signature is set.", onB.Outcome);
        onB.Approve();
        Assert.Single(score.Attributes);
        b.KeySignature = DDorian.Copy();
        Assert.Null(KeyMeetsMode.InSketch(score, b, Key(2, "Phrygian")));   // a key signature stands nearer now

        var onA = KeyMeetsMode.InSketch(score, a, DDorian)!;   // the first section's key is the composition's
        Assert.Equal("the attribute 'Old mode' is taken off the composition.", onA.Outcome);
        onA.Approve();
        Assert.Empty(score.Attributes);
    }

    [Fact]
    public void AModePlacedOnASectionInside_IsMetByTheCompositionsKey()
    {
        var (score, _, b) = Piece(styleMode: null);
        b.TimelineAttributes.Add(Mode("Phrygian", "On B"));
        var met = KeyMeetsMode.InSketch(score, null, DDorian)!;
        Assert.Equal("The attribute 'On B' sets E Phrygian for section 'B'.", met.Says);
        met.Approve();
        Assert.Empty(b.TimelineAttributes);
        b.KeySignature = Key(2, "Phrygian");
        b.TimelineAttributes.Add(Mode("Phrygian", "On B"));
        Assert.Null(KeyMeetsMode.InSketch(score, null, DDorian));   // B sets a key of its own
    }

    // ------------------------------------------------------------------ the score

    [Fact]
    public void InTheScore_OneUndoTakesBackTheKeyAndTheStylesModeTogether()
    {
        var (score, _, _) = Piece();
        UndoRedoManager.Instance.Clear();
        EditHistory.Reset();
        try
        {
            ulong at = 4 * W;
            var signature = IdiomSignature.FromKey(DDorian.Key);
            var staves = BarSignatureEditor.PitchedStaves(score);
            Assert.Equal("C Ionian still stands wherever no key signature is set.", KeyMeetsMode.InScore(score, staves, at, null, signature)!.Outcome);
            Assert.Equal("C Ionian (authentic)", Agent(score, 5, 4));

            var edit = new BarSignatureEdit(null, false, DDorian.Key, null, KeyAllStaves: true, KeyOverMode: true);
            var result = BarSignatureEditor.Apply(score, 1, 5, edit);
            Assert.True(result.KeyChanged);
            Assert.Contains("C Ionian still stands", result.Summary);
            Assert.True(TheFormPlacesTheStylesMode(score));
            Assert.Equal(("C Ionian (authentic)", "D Dorian (authentic)"), (Agent(score, 1, 4), Agent(score, 5, 4)));
            Assert.Null(KeyMeetsMode.InScore(score, staves, at, null, signature));

            UndoRedoManager.Instance.Undo();
            Assert.False(TheFormPlacesTheStylesMode(score));
            Assert.Equal("", Keys(score));
            UndoRedoManager.Instance.Redo();
            Assert.True(TheFormPlacesTheStylesMode(score));
            Assert.Equal("5 D Dorian (authentic)", Keys(score));
        }
        finally { UndoRedoManager.Instance.Clear(); EditHistory.Reset(); }
    }

    [Fact]
    public void AKeyMarkerChangedInTheMarkerLane_MeetsTheStylesMode_InOneStep()
    {
        var (score, _, _) = Piece();
        UndoRedoManager.Instance.Clear();
        EditHistory.Reset();
        try
        {
            Assert.Equal("C Ionian", KeyMeetsMode.StandingAt(score, 1, 4 * W)!.Name);   // a marker placed there starts in it
            var marker = new ZyKeySignature(IdiomSignature.FromKey(Key(0, "Ionian").Key), 0, 1);
            MarkerPlacement.PlaceMarker(score.Measures, 4 * W, marker, 1);
            var dorian = IdiomSignature.FromKey(DDorian.Key);
            var met = MarkerEdits.ModeMet(score, marker, dorian);
            Assert.NotNull(met);
            MarkerEdits.ChangeKey(score, score, marker, dorian, null, met);
            Assert.True(TheFormPlacesTheStylesMode(score));
            Assert.Equal("D Dorian (authentic)", Agent(score, 5, 4));
            UndoRedoManager.Instance.Undo();
            Assert.False(TheFormPlacesTheStylesMode(score));
            Assert.Equal("C Ionian (authentic)", Agent(score, 5, 4));
        }
        finally { UndoRedoManager.Instance.Clear(); EditHistory.Reset(); }
    }

    [Fact]
    public void TheSignaturesEditor_Asks_StaysOpenAtKeep_AndPassesTheAnswerOn() => TestApplication.RunOnApplicationThread(() =>
    {
        var (score, _, _) = Piece();
        var measure = score.Measures[4];
        var lane = BarSignatures.Build(score, measure).First(l => l.ChannelIndex == 1);
        var dialog = new BarSignatureEditDialog(lane, score, measure, Array.Empty<ZyMeter>())
        {
            Left = -20000, Top = -20000, ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual,
        };
        var before = BarSignatureEditDialog.AskAboutStandingMode;
        var asked = new List<string>();
        bool answer = false;
        BarSignatureEditDialog.AskAboutStandingMode = (met, setting, _) => { asked.Add(met.Question(setting)); return answer; };
        dialog.Show();
        try
        {
            dialog.UpdateLayout();

            Select(dialog, "LetterList", "D");
            Select(dialog, "ModeList", "Dorian");
            Accept(dialog);
            Assert.True(dialog.IsVisible);
            Assert.Null(dialog.Result);
            Assert.Contains("You are setting the key signature at measure 5 to D Dorian.", Assert.Single(asked));

            answer = true;
            Accept(dialog);
            Assert.Equal(2, asked.Count);
            Assert.True(dialog.Result!.KeyOverMode);
        }
        finally
        {
            BarSignatureEditDialog.AskAboutStandingMode = before;
            if (dialog.IsVisible) dialog.Close();
        }

        static void Accept(BarSignatureEditDialog d)
        {
            try { typeof(BarSignatureEditDialog).GetMethod("Accept", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(d, null); }
            catch (TargetInvocationException ex) when (ex.InnerException is InvalidOperationException) { }   // shown, not as a dialog
        }
    });

    private static void Select(FrameworkElement owner, string list, string entry)
    {
        var selector = (Selector)owner.FindName(list);
        selector.SelectedIndex = selector.Items.Cast<object>().ToList().FindIndex(i => i.ToString()!.StartsWith(entry, StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------ the Sketch

    private static void Pump(int rounds = 12)
    {
        for (int i = 0; i < rounds; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }

    private static void Call(object target, string method, params object?[] args)
    {
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.Invoke(target, args);
        Pump();
    }

    /// <summary>The Sketch off the screen, its score's notices answered as the main window answers them.
    /// <paramref name="body"/> is given the questions asked; it sets the answer.</summary>
    private static void OnSketch(Composition score, Action<SketchView, List<string>, Action<int>> body) => TestApplication.RunOnApplicationThread(() =>
    {
        UndoRedoManager.Instance.Clear();
        var asked = new List<string>();
        int answer = -1;
        var view = new SketchView { ModeDropAskOverride = (text, _) => { asked.Add(text); return answer; } };
        var window = new Window
        {
            Content = view, Left = -20000, Top = -20000, Width = 1400, Height = 900,
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual,
        };
        view.ScoreWritten += (_, _) => AsTheMainWindow(view, score);
        window.Show();
        try
        {
            view.SetComposition(score);
            Pump();
            Call(view, "OpenComposition");
            body(view, asked, a => answer = a);
        }
        finally { window.Close(); UndoRedoManager.Instance.Clear(); }
    });

    private static void AsTheMainWindow(SketchView view, Composition score)
    {
        view.ReadTimesTemposAndStylesFromScore();
        if (SketchKeyMirror.FromScore(score, out _)) view.ScoreKeysChanged();
        else view.RedrawIfKeysShownDiffer();
    }

    private static CheckBox SetHere(SketchView view) => (CheckBox)view.FindName("SigOwnKeyCheck");
    private static string Shown(SketchView view, string list) => ((Selector)view.FindName(list)).SelectedItem?.ToString() ?? "";

    [Fact]
    public void InTheDrawer_KeepLeavesEverything_AndSetIsOneStepOfUndo()
    {
        var (score, _, b) = Piece();
        OnSketch(score, (view, asked, answer) =>
        {
            Call(view, "OpenSignatureDrawer", b, "B");
            SetHere(view).IsChecked = true;   // starts from the mode standing there: nothing to ask
            Pump();
            Assert.Empty(asked);
            Assert.Equal("C Ionian", b.KeySignature!.Name);
            Assert.Equal(("C", "Ionian"), (Shown(view, "SigLetterList"), Shown(view, "SigModeList")));
            Call(view, "CommitPendingSketchEdit");

            Select(view, "SigLetterList", "D");
            Pump();
            Assert.Contains("You are setting the key signature of section 'B' to D Ionian.", Assert.Single(asked));
            Assert.Equal("C Ionian", ((FormSection)score.SketchForm.Members[1]).KeySignature!.Name);
            Assert.Equal("C", Shown(view, "SigLetterList"));   // the drawer shows again what stands
            Assert.False(TheFormPlacesTheStylesMode(score));

            answer(0);
            Select(view, "SigLetterList", "D");
            Pump();
            Select(view, "SigModeList", "Dorian");
            Pump();
            Assert.Equal(2, asked.Count);   // once for each key refused, once for the one set, none after it
            Call(view, "CommitPendingSketchEdit");
            Assert.True(TheFormPlacesTheStylesMode(score));
            Assert.Equal(("C Ionian (authentic)", "D Dorian (authentic)"), (Agent(score, 1, 4), Agent(score, 5, 4)));

            Call(view, "UndoSketchEdit");
            Assert.False(TheFormPlacesTheStylesMode(score));
            Assert.Equal("C Ionian", ((FormSection)score.SketchForm.Members[1]).KeySignature!.Name);
            Call(view, "RedoSketchEdit");
            Assert.True(TheFormPlacesTheStylesMode(score));
            Assert.Equal("D Dorian (authentic)", Agent(score, 5, 4));

            // Cancel, bottom right: the piece as it was opened, the style's mode with it; Ctrl+Z brings all back.
            view.SketchCancelAskOverride = _ => true;
            Call(view, "SketchCancelButton_Click", view, new RoutedEventArgs());
            Assert.False(TheFormPlacesTheStylesMode(score));
            Assert.Equal("C Ionian (authentic)", Agent(score, 5, 4));
            Call(view, "UndoSketchEdit");
            Assert.True(TheFormPlacesTheStylesMode(score));
            Assert.Equal("D Dorian (authentic)", Agent(score, 5, 4));
        });
    }

    [Fact]
    public void AModeDroppedWhereOnlyTheStyleGivesOne_IsAskedAbout_WithTheSectionsOffered()
    {
        var (score, _, b) = Piece();
        OnSketch(score, (view, asked, answer) =>
        {
            view.ApplyAssetToMember(b, Mode("Mixolydian", "Mixo"));
            Pump();
            Assert.Equal("The style Modal sets C Ionian over the whole piece. The attribute 'Mixo' says G Mixolydian. Two modes cannot stand at one place."
                + "\n\nIf you set it, C Ionian still stands wherever no key signature is set.", Assert.Single(asked));
            Assert.Null(b.KeySignature);
            Assert.False(TheFormPlacesTheStylesMode(score));

            answer(1);   // a new section after B
            view.ApplyAssetToMember(b, Mode("Mixolydian", "Mixo"));
            Pump();
            Call(view, "CommitPendingSketchEdit");
            Assert.Equal(3, score.SketchForm.Members.Count);
            Assert.True(TheFormPlacesTheStylesMode(score));
            Assert.Equal(("C Ionian (authentic)", "G Mixolydian (authentic)"), (Agent(score, 5, 4), Agent(score, 9, 1)));

            Call(view, "UndoSketchEdit");
            Assert.Equal(2, score.SketchForm.Members.Count);
            Assert.False(TheFormPlacesTheStylesMode(score));
        });
    }

    [Fact]
    public void AKeySetInTheScore_IsTakenIntoTheSketch_AndItsUndoDoesNotBringTheCollisionBack()
    {
        var (score, _, _) = Piece();
        OnSketch(score, (view, asked, _) =>
        {
            var edit = new BarSignatureEdit(null, false, DDorian.Key, null, KeyAllStaves: true, KeyOverMode: true);
            BarSignatureEditor.Apply(score, 1, 5, edit, () => AsTheMainWindow(view, score));
            AsTheMainWindow(view, score);
            Pump();
            Call(view, "CommitPendingSketchEdit");
            Assert.Equal("D Dorian", ((FormSection)score.SketchForm.Members[1]).KeySignature!.Name);
            Assert.True(TheFormPlacesTheStylesMode(score));

            Call(view, "UndoSketchEdit");   // the key goes; the style's mode, changed in the score, stays with the form
            Assert.Equal("C Ionian (authentic)", Agent(score, 5, 4));
            Assert.True(TheFormPlacesTheStylesMode(score));
            Assert.Empty(asked);
        });
    }
}
