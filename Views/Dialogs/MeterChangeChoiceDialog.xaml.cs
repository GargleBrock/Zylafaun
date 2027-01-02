using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Zylafaun.Services.Editing;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// D494 (his words 2026-11-11): asked when a time signature is changed over bars that hold
/// music — Erase, Push by X bars (with "Move all channels accordingly"), Re-bar, or Re-bar and
/// follow the new accents (D596). With an edit span active it also lists the voices, those holding music in the span ticked, and the
/// change acts on the ticked ones alone. Nothing is chosen until he picks; Apply is greyed
/// until then.
/// </summary>
public partial class MeterChangeChoiceDialog : DialogLiteWindow
{
    private readonly List<(int Channel, CheckBox Box)> _voiceBoxes = new();

    /// <param name="firstBar">The first bar the change covers.</param>
    /// <param name="lastBar">The last bar it covers.</param>
    /// <param name="timeSignature">The new time signature as text, "3/4".</param>
    /// <param name="voices">With an edit span active: every voice, by channel and name, and
    /// whether it starts ticked. Null with no span: the change acts on every channel.</param>
    /// <param name="heading">What asks, when not the bar window: the Sketch's Write to the
    /// Score names the section ("Exposition"). Null: nothing before the bars.</param>
    public MeterChangeChoiceDialog(int firstBar, int lastBar, string timeSignature,
        IReadOnlyList<(int Channel, string Name, bool Ticked)>? voices = null, string? heading = null)
    {
        InitializeComponent();
        string bars = firstBar == lastBar ? $"Bar {firstBar}" : $"Bars {firstBar} to {lastBar}";
        string hold = firstBar == lastBar ? "holds" : "hold";
        IntroText.Text = string.IsNullOrWhiteSpace(heading)
            ? $"{bars} {hold} music. The new time signature, {timeSignature}, is to be:"
            : $"{heading}: {bars.ToLowerInvariant()} {hold} music. The new time signature, {timeSignature}, is to be:";
        EraseText.Text = $"Erase — empty {(firstBar == lastBar ? "the bar" : "the bars")} and set {(firstBar == lastBar ? "it" : "them")} in {timeSignature}.";
        PushText.Text = $"Push — put new bars of {timeSignature} in at bar {firstBar}; the music there moves that many bars later, keeping its own time signature.";
        RebarText.Text = $"Re-bar — keep the music where it is in time and regroup it into bars of {timeSignature}.";
        RebarAndFollowAccentsText.Text = $"Re-bar and follow the new accents — as Re-bar, and make the notes on the strong beats of {timeSignature} louder than those on the weak beats.";
        PushBarsBox.Text = Math.Max(1, lastBar - firstBar + 1).ToString(CultureInfo.InvariantCulture);

        if (voices is { Count: > 0 })
        {
            VoicePanel.Visibility = Visibility.Visible;
            foreach (var (channel, name, ticked) in voices)
            {
                var box = new CheckBox { Content = name, IsChecked = ticked, Margin = new Thickness(0, 2, 14, 2) };
                box.Checked += (_, _) => UpdateApply();
                box.Unchecked += (_, _) => UpdateApply();
                _voiceBoxes.Add((channel, box));
                VoiceChecks.Children.Add(box);
            }
        }
        UpdateApply();
    }

    /// <summary>
    /// D494: asks how <paramref name="meter"/> is to be written over bars
    /// <paramref name="first"/> to <paramref name="last"/>, which hold music — this window, with
    /// the voices when an edit span is active (those holding music in it ticked), then, for a push
    /// carrying music past the last bar, whether to cut it at the end or add bars. Returns the
    /// change to make, or Cancelled when he dismissed a window. Used by the piano roll's
    /// signatures window and by the Sketch's Write to the Score.
    /// </summary>
    public static (bool Cancelled, MeterRewriteRequest? Request) Ask(Window? owner, Models.Composition composition,
        int first, int last, Models.ZyMeter meter, string? heading = null, Models.Spans.MarkedSpan? editSpan = null)
    {
        List<(int Channel, string Name, bool Ticked)>? voices = null;
        var span = editSpan ?? Models.Spans.MarkedSpans.EditSpan;
        if (span.IsSet)
        {
            var withMusic = MeterRewrite.ChannelsWithMusicBetween(composition, span.Start!.Value, span.End!.Value).ToHashSet();
            voices = composition.ChannelMetadata.Values
                .Where(md => md.IsSurface && composition.Measures.Any(m => m.GetChannelBar(md.ChannelIndex) is Models.ChannelBar_Voice))
                .OrderBy(md => md.ChannelIndex)
                .Select(md => (md.ChannelIndex, string.IsNullOrWhiteSpace(md.Name) ? $"Channel {md.ChannelIndex}" : md.Name, withMusic.Contains(md.ChannelIndex)))
                .ToList();
        }

        var signature = meter.Signature;
        string sigText = $"{signature.BeatsPerMeasure}/{signature.BeatUnit}";
        var choice = new MeterChangeChoiceDialog(first, last, sigText, voices, heading);
        try { if (owner != null) choice.Owner = owner; } catch { }
        if (choice.ShowDialog() != true) return (true, null);

        var request = new MeterRewriteRequest(first, last, meter, choice.Mode,
            Channels: choice.Channels, PushBars: choice.PushBars, PushAllChannels: choice.PushAllChannels || choice.Channels == null);

        if (request.Mode == MeterRewriteMode.Push && MeterRewrite.PushRunsPastEnd(composition, request))
        {
            int pick = MessageBoxLite.ShowChoices(
                "The push carries music past the last bar of the piece.",
                "Past the last bar", owner,
                new[] { "Cut it off at the end of the current bars", "Add bars to the end of every staff" });
            if (pick < 0) return (true, null);
            request = request with { Overflow = pick == 0 ? PushOverflow.CutAtEnd : PushOverflow.AddBars };
        }
        return (false, request);
    }

    /// <summary>The choice; valid when DialogResult is true.</summary>
    public MeterRewriteMode Mode { get; private set; }

    /// <summary>For a push, how many bars go in.</summary>
    public int PushBars { get; private set; } = 1;

    /// <summary>For a push, whether every channel moves.</summary>
    public bool PushAllChannels { get; private set; } = true;

    /// <summary>With an edit span active, the voices ticked; null with no span.</summary>
    public IReadOnlyList<int>? Channels { get; private set; }

    /// <summary>For a test: picks a choice with no mouse.</summary>
    internal void Choose(MeterRewriteMode mode)
    {
        (mode switch
        {
            MeterRewriteMode.Erase => EraseChoice,
            MeterRewriteMode.Push => PushChoice,
            MeterRewriteMode.RebarAndFollowAccents => RebarAndFollowAccentsChoice,
            _ => RebarChoice,
        }).IsChecked = true;
    }

    /// <summary>For a test: the push box and the voice boxes.</summary>
    internal TextBox PushBarsInput => PushBarsBox;
    internal CheckBox PushAllInput => PushAllCheck;
    internal IReadOnlyList<(int Channel, CheckBox Box)> VoiceInputs => _voiceBoxes;
    internal bool CanApply => ApplyButton.IsEnabled;

    private void Choice_Changed(object sender, RoutedEventArgs e) => UpdateApply();

    private void UpdateApply()
    {
        bool chosen = EraseChoice.IsChecked == true || PushChoice.IsChecked == true || RebarChoice.IsChecked == true
            || RebarAndFollowAccentsChoice.IsChecked == true;
        bool voices = _voiceBoxes.Count == 0 || _voiceBoxes.Any(v => v.Box.IsChecked == true);
        PushOptions.IsEnabled = PushChoice.IsChecked == true;
        PushOptions.Opacity = PushOptions.IsEnabled ? 1.0 : 0.5;
        ApplyButton.IsEnabled = chosen && voices;
    }

    private void Digits_PreviewTextInput(object sender, TextCompositionEventArgs e)
        => e.Handled = !e.Text.All(char.IsAsciiDigit);

    private void NoEnter_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Return or Key.Space) e.Handled = true;
    }

    /// <summary>Reads the window into the choice; false when nothing is chosen.</summary>
    internal bool TryAccept()
    {
        if (!ApplyButton.IsEnabled) return false;
        Mode = PushChoice.IsChecked == true ? MeterRewriteMode.Push
             : EraseChoice.IsChecked == true ? MeterRewriteMode.Erase
             : RebarAndFollowAccentsChoice.IsChecked == true ? MeterRewriteMode.RebarAndFollowAccents
             : MeterRewriteMode.Rebar;
        PushBars = int.TryParse(PushBarsBox.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int x)
            ? Math.Clamp(x, 1, 999) : 1;
        PushAllChannels = PushAllCheck.IsChecked == true;
        Channels = _voiceBoxes.Count == 0 ? null
            : _voiceBoxes.Where(v => v.Box.IsChecked == true).Select(v => v.Channel).ToList();
        TrySetDialogResult(true);
        return true;
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (TryAccept()) Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        TrySetDialogResult(false);
        Close();
    }

    protected override void OnHelpRequested() =>
        Zylafaun.Views.Help.HelpService.Show("piano-roll", this);
}
