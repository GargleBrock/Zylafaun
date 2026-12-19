using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Editing;
using Zylafaun.Views;

namespace Zylafaun.Tests;

/// <summary>
/// D592 first amendment (his words 2026-12-18: "it needs two more options: add a Mixolydian mode
/// section. Place in existing section."): a Mode attribute dropped on a section that stands in
/// another mode offers, besides changing the key signature or keeping it, a new section in the
/// attribute's mode after the section, or inside it at its end. The real SketchView in an
/// off-screen window; the box answered through its test seam.
/// </summary>
public class SketchModeSectionTests
{
    private static void EnsureApplicationResources()
    {
        if (Application.Current != null) return;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute) });
    }

    private static void RunOnStaThread(ThreadStart body)
    {
        Exception? error = null;
        var t = new Thread(() => { try { EnsureApplicationResources(); body(); } catch (Exception ex) { error = ex; } });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }

    private static void Pump(int rounds = 8)
    {
        for (int i = 0; i < rounds; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }

    private static object? Call(object target, string method, params object?[] args) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!
            .Invoke(target, args);

    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    /// <summary>Like file 01: "Dorian section" (bars 1-6, D Dorian), "Phrygian section" (bars 7-12, E Phrygian), two voices.</summary>
    private static (Composition Score, FormSection Dorian, FormSection Phrygian) TwoSections()
    {
        var score = new Composition(surfaceChannelCount: 2, initialMeasureCount: 12) { Title = "Two sections" };
        var dorian = new FormSection { Label = "Dorian section", KeySignature = new SketchKeySignature { TonicLetter = 1, Mode = "Dorian" } };
        var phrygian = new FormSection { Label = "Phrygian section", KeySignature = new SketchKeySignature { TonicLetter = 2, Mode = "Phrygian" } };
        score.SketchForm.Members.Add(dorian);
        score.SketchForm.Members.Add(phrygian);
        for (int i = 0; i < 12; i++) score.Measures[i].SketchLeafId = (i < 6 ? dorian : phrygian).Id;
        SketchKeyMirror.Reconcile(score);   // as at a composition's install
        return (score, dorian, phrygian);
    }

    /// <summary>
    /// The main window's round trip after the Sketch writes the score (D589 second amendment): the
    /// roll is drawn again, the markers are announced, and the Sketch reads its keys back from the
    /// score. Without it the fault of 2026-12-18 (a new section reading its empty new bar before
    /// its key was written there, and losing its key) cannot be seen.
    /// </summary>
    private static void ReadKeysBackAsTheMainWindowDoes(SketchView view, Composition score) =>
        view.ScoreWritten += (_, _) =>
        {
            if (SketchKeyMirror.FromScore(score, out _)) view.ScoreKeysChanged();
            else view.RedrawIfKeysShownDiffer();
        };

    private static ZyAttribute Mixo() =>
        new() { Name = "Mixo", PrimarySymbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Mixolydian" };

    private static int[] Voices(Composition score) =>
        score.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToArray();

    private static string? KeyAtBar(Composition score, int channel, int bar) =>
        score.ChannelKeySignatureAt(channel, (ulong)(bar - 1) * W)?.Signature.LaneName;

    /// <summary>Shows the composition's members on the strip, answers the box with the choice
    /// whose text starts so (null: Keep), drops Mixo on "Dorian section"; returns the choices offered.</summary>
    private static IReadOnlyList<string> Drop(Composition score, FormSection target, string? answerStartingWith)
    {
        IReadOnlyList<string> offered = Array.Empty<string>();
        var view = new SketchView();
        var window = new Window
        {
            Content = view,
            Left = -20000, Top = -20000, Width = 1400, Height = 900,
            ShowActivated = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
        };
        ReadKeysBackAsTheMainWindowDoes(view, score);
        window.Show();
        try
        {
            view.SetComposition(score);
            Pump();
            Call(view, "OpenComposition");
            Pump(12);
            view.ModeDropAskOverride = (_, choices) =>
            {
                offered = choices;
                if (answerStartingWith == null) return -1;
                for (int i = 0; i < choices.Count; i++)
                    if (choices[i].StartsWith(answerStartingWith, StringComparison.Ordinal)) return i;
                return -1;
            };
            view.ApplyAssetToMember(target, Mixo());
            Pump(12);
        }
        finally { window.Close(); }
        return offered;
    }

    [Fact]
    public void TheBoxOffers_Change_AddAfter_PlaceInside()
    {
        RunOnStaThread(() =>
        {
            var (score, dorian, _) = TwoSections();
            var offered = Drop(score, dorian, null);
            Assert.Equal(new[]
            {
                "Change the key signature to G Mixolydian",
                "Add a G Mixolydian section after \"Dorian section\"",
                "Place a G Mixolydian section inside \"Dorian section\"",
            }, offered);

            // Keep: nothing changed.
            Assert.Equal(2, score.SketchForm.Members.Count);
            Assert.Empty(dorian.Subsections);
            Assert.Equal("D Dorian", dorian.KeySignature!.Name);
            Assert.Equal(12, score.Measures.Count);
        });
    }

    [Fact]
    public void AddAfter_MakesASectionInTheMode_WithANewBar_BetweenTheTwo()
    {
        RunOnStaThread(() =>
        {
            var (score, dorian, phrygian) = TwoSections();
            Drop(score, dorian, "Add a");

            var members = score.SketchForm.Members;
            Assert.Equal(3, members.Count);
            Assert.Same(dorian, members[0]);
            var added = Assert.IsType<FormSection>(members[1]);
            Assert.Same(phrygian, members[2]);
            Assert.Equal("Mixolydian section", added.Label);
            Assert.Equal("G Mixolydian", added.KeySignature!.Name);
            Assert.Equal("D Dorian", dorian.KeySignature!.Name);

            // One new empty bar, bar 7, the new section's; the Phrygian bars follow it.
            Assert.Equal(13, score.Measures.Count);
            Assert.Equal(added.Id, score.Measures[6].SketchLeafId);
            Assert.Equal(phrygian.Id, score.Measures[7].SketchLeafId);
            foreach (int v in Voices(score))
            {
                Assert.Equal("D Dorian (authentic)", KeyAtBar(score, v, 1));
                Assert.Equal("G Mixolydian (authentic)", KeyAtBar(score, v, 7));
                Assert.Equal("E Phrygian (authentic)", KeyAtBar(score, v, 8));
            }
        });
    }

    [Fact]
    public void PlaceInside_KeepsTheSectionsBarsInAFirstPart_AndAddsTheModeAtItsEnd()
    {
        RunOnStaThread(() =>
        {
            var (score, dorian, phrygian) = TwoSections();
            Drop(score, dorian, "Place a");

            Assert.Equal(2, score.SketchForm.Members.Count);
            Assert.Equal("D Dorian", dorian.KeySignature!.Name);
            Assert.Equal(2, dorian.Subsections.Count);
            var kept = dorian.Subsections[0];
            var added = dorian.Subsections[1];
            Assert.Equal("Dorian section", kept.Label);   // named for the mode it stays in
            Assert.Null(kept.KeySignature);   // follows "Dorian section"
            Assert.Equal("Mixolydian section", added.Label);
            Assert.Equal("G Mixolydian", added.KeySignature!.Name);

            // Bars 1-6 now the first part's, bar 7 new and the Mixolydian section's.
            Assert.Equal(13, score.Measures.Count);
            for (int i = 0; i < 6; i++) Assert.Equal(kept.Id, score.Measures[i].SketchLeafId);
            Assert.Equal(added.Id, score.Measures[6].SketchLeafId);
            Assert.Equal(phrygian.Id, score.Measures[7].SketchLeafId);
            foreach (int v in Voices(score))
            {
                Assert.Equal("D Dorian (authentic)", KeyAtBar(score, v, 1));
                Assert.Equal("G Mixolydian (authentic)", KeyAtBar(score, v, 7));
                Assert.Equal("E Phrygian (authentic)", KeyAtBar(score, v, 8));
            }
        });
    }

    /// <summary>His report 2026-12-18: Add, then Ctrl+Z, then the same drop again "simply replaced
    /// Dorian with Mixolydian". Found: the new section lost its own key as soon as it was made (the
    /// score was redrawn and read back before its key was written into its new bar). Each step
    /// here keeps every key where it belongs, undo and redo included.</summary>
    [Fact]
    public void AddUndoRedo_AndTheSameDropAgain_KeepEveryKey()
    {
        RunOnStaThread(() =>
        {
            var (score, _, _) = TwoSections();
            var view = new SketchView();
            var window = new Window
            {
                Content = view,
                Left = -20000, Top = -20000, Width = 1400, Height = 900,
                ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            ReadKeysBackAsTheMainWindowDoes(view, score);
            string Own(int member) => ((FormSection)score.SketchForm.Members[member]).KeySignature?.Name ?? "follows";
            window.Show();
            try
            {
                view.SetComposition(score);
                Pump();
                Call(view, "OpenComposition");
                Pump(12);
                int asked = 0;
                string answer = "Add a";
                view.ModeDropAskOverride = (_, choices) =>
                {
                    asked++;
                    for (int i = 0; i < choices.Count; i++)
                        if (choices[i].StartsWith(answer, StringComparison.Ordinal)) return i;
                    return -1;
                };

                var dorian = (FormSection)score.SketchForm.Members[0];
                view.ApplyAssetToMember(dorian, Mixo());
                Pump(12);
                Assert.Equal(1, asked);
                Assert.Equal(3, score.SketchForm.Members.Count);
                Assert.Equal(new[] { "D Dorian", "G Mixolydian", "E Phrygian" }, new[] { Own(0), Own(1), Own(2) });
                foreach (int v in Voices(score)) Assert.Equal("G Mixolydian (authentic)", KeyAtBar(score, v, 7));

                Call(view, "UndoSketchEdit");
                Pump(12);
                Assert.Equal(2, score.SketchForm.Members.Count);
                Assert.Equal(12, score.Measures.Count);
                Assert.Equal(new[] { "D Dorian", "E Phrygian" }, new[] { Own(0), Own(1) });
                foreach (int v in Voices(score)) Assert.Equal("E Phrygian (authentic)", KeyAtBar(score, v, 7));

                Call(view, "RedoSketchEdit");
                Pump(12);
                Assert.Equal(new[] { "D Dorian", "G Mixolydian", "E Phrygian" }, new[] { Own(0), Own(1), Own(2) });
                foreach (int v in Voices(score)) Assert.Equal("G Mixolydian (authentic)", KeyAtBar(score, v, 7));

                Call(view, "UndoSketchEdit");
                Pump(12);
                view.ApplyAssetToMember((FormSection)score.SketchForm.Members[0], Mixo());
                Pump(12);
                Assert.Equal(2, asked);
                Assert.Equal(new[] { "D Dorian", "G Mixolydian", "E Phrygian" }, new[] { Own(0), Own(1), Own(2) });
            }
            finally { window.Close(); }
        });
    }

    /// <summary>His check 2026-12-18: Place inside, then Ctrl+Z, took the Dorian section's six bars
    /// of music away (the first part's bars, its part gone) and left it one empty bar. Going back
    /// now gives the section its own bars back, notes and all, with no question about deleting
    /// them; going forward passes them to the first part again.</summary>
    [Fact]
    public void PlaceInside_ThenUndoAndRedo_KeepTheDorianSectionsMusic()
    {
        RunOnStaThread(() =>
        {
            var (score, _, _) = TwoSections();
            int voice = Voices(score)[0];
            for (int bar = 1; bar <= 6; bar++)
                NotePlacement.PlaceNote(score.Measures.ToList(), score.ChannelCount, (ulong)(bar - 1) * W, 60 + bar, new MetricLength(1), 100, voice);
            var dorianBars = score.Measures.Take(6).ToList();
            int? PitchAt(int bar) => score.Measures[bar - 1].GetChannelBar(voice)!.Events.OfType<ZyNote>().SingleOrDefault()?.MidiNoteNum;

            var view = new SketchView();
            var window = new Window
            {
                Content = view,
                Left = -20000, Top = -20000, Width = 1400, Height = 900,
                ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
            };
            ReadKeysBackAsTheMainWindowDoes(view, score);
            window.Show();
            try
            {
                view.SetComposition(score);
                Pump();
                Call(view, "OpenComposition");
                Pump(12);
                int deleteAsked = 0;
                view.DeleteBarsAskOverride = _ => { deleteAsked++; return false; };
                view.ModeDropAskOverride = (_, choices) =>
                {
                    for (int i = 0; i < choices.Count; i++)
                        if (choices[i].StartsWith("Place a", StringComparison.Ordinal)) return i;
                    return -1;
                };

                view.ApplyAssetToMember((FormSection)score.SketchForm.Members[0], Mixo());
                Pump(12);
                var dorian = (FormSection)score.SketchForm.Members[0];
                Assert.Equal(2, dorian.Subsections.Count);
                Assert.Equal(13, score.Measures.Count);
                for (int bar = 1; bar <= 6; bar++) Assert.Equal(dorian.Subsections[0].Id, score.Measures[bar - 1].SketchLeafId);

                Call(view, "UndoSketchEdit");
                Pump(12);
                dorian = (FormSection)score.SketchForm.Members[0];
                Assert.Empty(dorian.Subsections);
                Assert.Equal(12, score.Measures.Count);
                for (int bar = 1; bar <= 6; bar++)
                {
                    Assert.Same(dorianBars[bar - 1], score.Measures[bar - 1]);
                    Assert.Equal(dorian.Id, score.Measures[bar - 1].SketchLeafId);
                    Assert.Equal(60 + bar, PitchAt(bar));
                }
                foreach (int v in Voices(score))
                {
                    Assert.Equal("D Dorian (authentic)", KeyAtBar(score, v, 1));
                    Assert.Equal("E Phrygian (authentic)", KeyAtBar(score, v, 7));
                }

                Call(view, "RedoSketchEdit");
                Pump(12);
                dorian = (FormSection)score.SketchForm.Members[0];
                Assert.Equal(2, dorian.Subsections.Count);
                Assert.Equal(13, score.Measures.Count);
                for (int bar = 1; bar <= 6; bar++)
                {
                    Assert.Equal(dorian.Subsections[0].Id, score.Measures[bar - 1].SketchLeafId);
                    Assert.Equal(60 + bar, PitchAt(bar));
                }
                foreach (int v in Voices(score)) Assert.Equal("G Mixolydian (authentic)", KeyAtBar(score, v, 7));

                Call(view, "UndoSketchEdit");
                Pump(12);
                Assert.Equal(12, score.Measures.Count);
                for (int bar = 1; bar <= 6; bar++) Assert.Equal(60 + bar, PitchAt(bar));
                Assert.Equal(0, deleteAsked);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void PlaceInside_ASectionAlreadyHoldingSections_AddsOnlyTheModeSectionAtItsEnd()
    {
        RunOnStaThread(() =>
        {
            var (score, dorian, _) = TwoSections();
            var first = new FormSection { Label = "a" };
            var second = new FormSection { Label = "b" };
            dorian.Subsections.Add(first);
            dorian.Subsections.Add(second);
            for (int i = 0; i < 6; i++) score.Measures[i].SketchLeafId = (i < 3 ? first : second).Id;

            Drop(score, dorian, "Place a");

            Assert.Equal(3, dorian.Subsections.Count);
            Assert.Same(first, dorian.Subsections[0]);
            Assert.Same(second, dorian.Subsections[1]);
            Assert.Equal("G Mixolydian", dorian.Subsections[2].KeySignature!.Name);
            Assert.Equal(dorian.Subsections[2].Id, score.Measures[6].SketchLeafId);
        });
    }
}
