using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// His orders of 2026-11-17 on the attribute symbol list: the symbol groups are read
/// from the bracketed sections of the ZySymbol enum, the begin sentinel a capital group
/// name (MODES, SCALES, TEMPO_MARKINGS); the search has two settings, Alphabetic (names
/// starting with the text first) and Groups ("modes" shows all and only the mode
/// symbols); no sentinel is a choosable symbol.
/// </summary>
public class ZySymbolGroupSearchTests
{
    private static readonly string[] Choosable = AttributeDefinitionControl.AllSymbolNames;

    [Fact]
    public void TheGroups_AreReadFromTheEnum_EachBeginPairedWithItsEnd()
    {
        var names = ZySymbolGroups.All.Select(t => t.Name).ToArray();
        Assert.Equal(new[]
        {
            "MODES", "SCALES", "TONAL_SCALES", "CLEFS", "TEMPO_MARKINGS", "BARLINES",
            "METERS", "HARMONIC_ANALYSIS_TYPES", "TEXTURE_TYPES", "TUNINGS",
        }, names);

        var modes = ZySymbolGroups.All.Single(t => t.Name == "MODES");
        Assert.Equal(ZySymbol.MODES, modes.Begin);
        Assert.Equal(ZySymbol.ModesRangeEnd, modes.End);
        var tempo = ZySymbolGroups.All.Single(t => t.Name == "TEMPO_MARKINGS");
        Assert.Equal(ZySymbol.TempoMarkingsRangeEnd, tempo.End);

        // No name ending in RangeBegin is left; every capital name is a group.
        Assert.DoesNotContain(Enum.GetNames<ZySymbol>(), n => n.EndsWith("RangeBegin", StringComparison.Ordinal));
        Assert.Equal(names.OrderBy(n => n), Enum.GetNames<ZySymbol>().Where(ZySymbolGroups.IsBeginSentinelName).OrderBy(n => n));
    }

    [Fact]
    public void TonalScales_NestInScales_AndOnlyTopLevelGroupsAnswerToText()
    {
        var tonal = ZySymbolGroups.All.Single(t => t.Name == "TONAL_SCALES");
        Assert.Equal("SCALES", tonal.Parent?.Name);
        Assert.All(ZySymbolGroups.All.Where(t => t.Name != "TONAL_SCALES"), t => Assert.True(t.IsTopLevel));

        Assert.Null(ZySymbolGroups.Named("tonal scales"));
        Assert.Equal("TONAL_SCALES", ZySymbolGroups.GroupOf(ZySymbol.Major)?.Name);
        Assert.Equal("SCALES", ZySymbolGroups.TopLevelGroupOf(ZySymbol.Major)?.Name);
        Assert.Equal("SCALES", ZySymbolGroups.GroupOf(ZySymbol.AeolianMinor)?.Name);
        // A symbol in no bracketed section, and a sentinel, have no group.
        Assert.Null(ZySymbolGroups.GroupOf(ZySymbol.Tonic));
        Assert.Null(ZySymbolGroups.GroupOf(ZySymbol.MODES));
    }

    [Theory]
    [InlineData("modes", "MODES")]
    [InlineData("Modes", "MODES")]
    [InlineData(" MODES ", "MODES")]
    [InlineData("tempo markings", "TEMPO_MARKINGS")]
    [InlineData("TempoMarkings", "TEMPO_MARKINGS")]
    [InlineData("harmonic analysis types", "HARMONIC_ANALYSIS_TYPES")]
    [InlineData("texture-types", "TEXTURE_TYPES")]
    public void AGroupIsNamed_WhateverTheLetterCaseAndSpacing(string text, string group)
        => Assert.Equal(group, ZySymbolGroups.Named(text)?.Name);

    /// <summary>His order 2026-11-19: the capitals stay in the symbol file, the windows
    /// show capitalized words, and a shown name still names its group.</summary>
    [Theory]
    [InlineData("MODES", "Modes")]
    [InlineData("TEMPO_MARKINGS", "Tempo Markings")]
    [InlineData("HARMONIC_ANALYSIS_TYPES", "Harmonic Analysis Types")]
    [InlineData("TUNINGS", "Tunings")]
    public void AGroupShowsInCapitalizedWords_AndThatNameStillNamesIt(string name, string shown)
    {
        var group = ZySymbolGroups.All.Single(t => t.Name == name);
        Assert.Equal(shown, group.DisplayName);
        Assert.Same(group, ZySymbolGroups.Named(shown));
    }

    /// <summary>His order 2026-11-19: Tunings is a group, empty until the tunings are added.</summary>
    [Fact]
    public void Tunings_IsATopLevelGroup_WithNoSymbolsYet()
    {
        var tunings = ZySymbolGroups.Named("tunings");
        Assert.NotNull(tunings);
        Assert.Equal(ZySymbol.TUNINGS, tunings!.Begin);
        Assert.Equal(ZySymbol.TuningsRangeEnd, tunings.End);
        Assert.Empty(ZySymbolGroups.MembersOf(tunings));
        var found = ZySymbolSearch.Find("Tunings", ZySymbolSearchMode.Groups, Choosable);
        Assert.False(found.AreGroupNames);
        Assert.Empty(found.Names);
    }

    [Theory]
    [InlineData("")]
    [InlineData("mode")]
    [InlineData("mod")]
    [InlineData("Dorian")]
    public void LessOrOtherThanAWholeGroupName_NamesNoGroup(string text)
        => Assert.Null(ZySymbolGroups.Named(text));

    [Fact]
    public void Modes_InTheGroupsSetting_ShowsAllAndOnlyTheModeSymbols()
    {
        var found = ZySymbolSearch.Find("modes", ZySymbolSearchMode.Groups, Choosable);
        Assert.False(found.AreGroupNames);
        Assert.Equal("MODES", found.Group?.Name);
        Assert.Equal(new[]
        {
            "Aeolian", "Dorian", "Hypodorian", "Hypoionian", "Hypolocrian", "Hypolydian",
            "Hypomixolydian", "Hypophrygian", "Ionian", "Locrian", "Lydian", "Mixolydian", "Phrygian",
        }, found.Names);
        // The scale of the same pitches is a scale, not a mode.
        Assert.DoesNotContain("AeolianMinor", found.Names);
    }

    [Fact]
    public void Scales_ShowsTheTonalScalesToo()
    {
        var found = ZySymbolSearch.Find("scales", ZySymbolSearchMode.Groups, Choosable);
        Assert.Equal(new[]
        {
            "AeolianMinor", "Chromatic", "HarmonicMinor", "Major", "MajorPentatonic", "MelodicMinor",
            "Minor", "MinorPentatonic", "Pentatonic", "WholeTone",
        }, found.Names);
    }

    [Fact]
    public void InTheGroupsSetting_TextShortOfAGroupName_ShowsTheGroupNames()
    {
        var all = ZySymbolSearch.Find("", ZySymbolSearchMode.Groups, Choosable);
        Assert.True(all.AreGroupNames);
        Assert.Equal(new[]
        {
            "Barlines", "Clefs", "Harmonic Analysis Types", "Meters", "Modes", "Scales",
            "Tempo Markings", "Texture Types", "Tunings",
        }, all.Names);

        var m = ZySymbolSearch.Find("m", ZySymbolSearchMode.Groups, Choosable);
        Assert.True(m.AreGroupNames);
        // Starting with M first, then holding an M elsewhere.
        Assert.Equal(new[] { "Meters", "Modes", "Harmonic Analysis Types", "Tempo Markings" }, m.Names);

        var none = ZySymbolSearch.Find("xyz", ZySymbolSearchMode.Groups, Choosable);
        Assert.True(none.AreGroupNames);
        Assert.Empty(none.Names);
    }

    [Fact]
    public void InTheGroupsSetting_ASymbolsWholeName_ShowsItsGroup()
    {
        var modes = ZySymbolSearch.Find("modes", ZySymbolSearchMode.Groups, Choosable).Names;
        var dorian = ZySymbolSearch.Find("Dorian", ZySymbolSearchMode.Groups, Choosable);
        Assert.False(dorian.AreGroupNames);
        Assert.Equal(modes, dorian.Names);
        // A tonal scale shows the scales, its top-level group.
        Assert.Equal("SCALES", ZySymbolSearch.Find("major", ZySymbolSearchMode.Groups, Choosable).Group?.Name);
        // A symbol in no bracketed section has no group to show: the group names
        // its text is part of, as for any other text.
        var tempo = ZySymbolSearch.Find("Tempo", ZySymbolSearchMode.Groups, Choosable);
        Assert.True(tempo.AreGroupNames);
        Assert.Equal(new[] { "Tempo Markings" }, tempo.Names);
    }

    [Fact]
    public void InTheAlphabeticSetting_NamesStartingWithTheTextComeFirst()
    {
        var found = ZySymbolSearch.Find("h", ZySymbolSearchMode.Alphabetic, Choosable);
        Assert.False(found.AreGroupNames);
        int starting = found.Names.TakeWhile(n => n.StartsWith("h", StringComparison.OrdinalIgnoreCase)).Count();
        Assert.True(starting > 0);
        Assert.Equal("Half", found.Names[0]);
        // Every name after the H names holds an h but does not start with one, and
        // each of the two parts is in alphabetic order.
        Assert.All(found.Names.Skip(starting), n =>
        {
            Assert.False(n.StartsWith("h", StringComparison.OrdinalIgnoreCase));
            Assert.Contains("h", n, StringComparison.OrdinalIgnoreCase);
        });
        Assert.Contains("Chromatic", found.Names.Skip(starting));
        Assert.Equal(found.Names.Take(starting).OrderBy(n => n, StringComparer.OrdinalIgnoreCase), found.Names.Take(starting));
        Assert.Equal(found.Names.Skip(starting).OrderBy(n => n, StringComparer.OrdinalIgnoreCase), found.Names.Skip(starting));
        // Nothing found by the old search is lost.
        Assert.Equal(Choosable.Count(n => n.Contains("h", StringComparison.OrdinalIgnoreCase)), found.Names.Count);

        Assert.Equal(Choosable, ZySymbolSearch.Find("", ZySymbolSearchMode.Alphabetic, Choosable).Names);
    }

    [Fact]
    public void NoSentinel_IsAChoosableSymbol()
    {
        Assert.DoesNotContain("MODES", Choosable);
        Assert.DoesNotContain(Choosable, ZySymbolGroups.IsSentinel);
        Assert.True(ZySymbolGroups.IsSentinel(ZySymbol.MODES));
        Assert.True(ZySymbolGroups.IsSentinel(ZySymbol.ModesRangeEnd));
        Assert.True(ZySymbolGroups.IsSentinel("TONAL_SCALES"));
        Assert.False(ZySymbolGroups.IsSentinel(ZySymbol.Mode));
        Assert.False(ZySymbolGroups.IsSentinel("Dorian"));
        // The alphabetic search never offers a group name either.
        Assert.DoesNotContain("MODES", ZySymbolSearch.Find("mode", ZySymbolSearchMode.Alphabetic, Choosable).Names);
    }

    [Fact]
    public void AVocabularyWhoseBracketsDoNotPairOrNest_IsRefused()
    {
        // A begin without its end.
        Assert.Throws<InvalidOperationException>(() => ZySymbolGroups.Build(new[] { ("MODES", 10), ("Dorian", 11) }));
        // An end without its begin.
        Assert.Throws<InvalidOperationException>(() => ZySymbolGroups.Build(new[] { ("Dorian", 11), ("ModesRangeEnd", 19) }));
        // An end numbered below its begin.
        Assert.Throws<InvalidOperationException>(() => ZySymbolGroups.Build(new[] { ("MODES", 20), ("ModesRangeEnd", 10) }));
        // Two ranges that cross.
        Assert.Throws<InvalidOperationException>(() => ZySymbolGroups.Build(new[]
        {
            ("MODES", 10), ("SCALES", 15), ("ModesRangeEnd", 19), ("ScalesRangeEnd", 25),
        }));
        // Apart, and nested, are accepted.
        var groups = ZySymbolGroups.Build(new[]
        {
            ("MODES", 10), ("ModesRangeEnd", 19),
            ("SCALES", 20), ("TONAL_SCALES", 22), ("TonalScalesRangeEnd", 24), ("ScalesRangeEnd", 29),
        });
        Assert.Equal(3, groups.Length);
        Assert.Equal("SCALES", groups.Single(t => t.Name == "TONAL_SCALES").Parent?.Name);
    }

    // ── The attribute control in the Groups setting ─────────────────────────────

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

    private static void Pump()
    {
        for (int i = 0; i < 3; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }

    private static Window Host(FrameworkElement content) => new()
    {
        Content = content,
        Left = -20000, Top = -20000, Width = 1200, Height = 500,
        ShowActivated = false, ShowInTaskbar = false,
        WindowStartupLocation = WindowStartupLocation.Manual,
    };

    [Fact]
    public void TheControl_InTheGroupsSetting_ListsAGroupsSymbols_AndChoosesOnlyByAClick()
    {
        RunOnStaThread(() =>
        {
            var control = new AttributeDefinitionControl { ErrorSink = _ => { } };
            var window = Host(control);
            window.Show();
            try
            {
                Pump();
                Assert.Equal(ZySymbolSearchMode.Alphabetic, control.SymbolSearchMode);
                control.SymbolSearchMode = ZySymbolSearchMode.Groups;

                // "tempo" is on the way to a group name: the Tempo symbol is not chosen.
                control.AtomSymbolBox.Text = "tempo";
                Pump();
                Assert.Equal(new[] { "Tempo Markings" }, control.SymbolList.Items.Cast<string>());
                Assert.False(control.AddAtomToAttributeButton.IsEnabled);

                // A whole group name: all and only that group's symbols.
                control.AtomSymbolBox.Text = "modes";
                Pump();
                Assert.Equal(13, control.SymbolList.Items.Count);
                Assert.Contains("Hypodorian", control.SymbolList.Items.Cast<string>());
                Assert.False(control.AddAtomToAttributeButton.IsEnabled);

                // A click on a symbol chooses it and writes it into the box; the list
                // keeps the group's symbols.
                control.SymbolList.SelectedItem = "Hypodorian";
                Pump();
                Assert.Equal("Hypodorian", control.AtomSymbolBox.Text);
                Assert.True(control.AddAtomToAttributeButton.IsEnabled);
                Assert.Equal(13, control.SymbolList.Items.Count);

                // The box emptied: the group names; a click on one shows its symbols
                // and chooses nothing.
                control.AtomSymbolBox.Text = "";
                Pump();
                Assert.Equal(9, control.SymbolList.Items.Count);
                Assert.False(control.AddAtomToAttributeButton.IsEnabled);
                control.SymbolList.SelectedItem = "Clefs";
                Pump();
                Assert.Equal("Clefs", control.AtomSymbolBox.Text);
                Assert.Equal(8, control.SymbolList.Items.Count);
                Assert.Contains("TrebleClef", control.SymbolList.Items.Cast<string>());
                Assert.False(control.AddAtomToAttributeButton.IsEnabled);

                // Back in the Alphabetic setting the same text is read as part of a name.
                control.SymbolSearchMode = ZySymbolSearchMode.Alphabetic;
                Pump();
                Assert.Equal(Choosable.Where(n => n.Contains("clefs", StringComparison.OrdinalIgnoreCase)),
                             control.SymbolList.Items.Cast<string>());
            }
            finally { window.Close(); }
        });
    }

    /// <summary>D521 first amendment: the Alphabetic / Groups button, a two-path
    /// button whose lit edge and label follow the setting; a press on it ties the list
    /// to the Symbol box when no box is tied, and never ends a tie or chooses.</summary>
    [Fact]
    public void TheAlphabeticGroupsButton_SwitchesTheSetting_AndTiesTheListToTheSymbolBox()
    {
        RunOnStaThread(() =>
        {
            var control = new AttributeDefinitionControl { ErrorSink = _ => { } };
            var window = Host(control);
            window.Show();
            try
            {
                Pump();
                var toggle = control.SearchModeToggle;
                Assert.Equal("Alphabetic", toggle.Content);
                Assert.Equal(SplitBorderToggleState.Initial, SplitBorderToggle.GetState(toggle));
                // No box tied: every symbol shows (D444 fifth amendment).
                Assert.Equal(Choosable, control.SymbolList.Items.Cast<string>());

                toggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump();
                Assert.Equal(ZySymbolSearchMode.Groups, control.SymbolSearchMode);
                Assert.Equal("Groups", toggle.Content);
                Assert.Equal(SplitBorderToggleState.Alternate, SplitBorderToggle.GetState(toggle));
                // No box was tied: the list is tied to the Symbol box and shows the group names.
                Assert.Equal(Visibility.Visible, control.SymbolBoxHighlight.Visibility);
                Assert.Equal(9, control.SymbolList.Items.Count);
                Assert.Contains("Modes", control.SymbolList.Items.Cast<string>());

                control.SymbolFilterBox.Text = "modes";
                Pump();
                Assert.Equal(13, control.SymbolList.Items.Count);

                toggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump();
                Assert.Equal(ZySymbolSearchMode.Alphabetic, control.SymbolSearchMode);
                Assert.Equal("Alphabetic", toggle.Content);
                Assert.Equal(SplitBorderToggleState.Initial, SplitBorderToggle.GetState(toggle));
                // "modes" is now part of a name: no symbol holds it, and no group name is offered.
                Assert.Empty(control.SymbolList.Items);
                Assert.Equal(Visibility.Visible, control.SymbolBoxHighlight.Visibility);
            }
            finally { window.Close(); }
        });
    }
}
