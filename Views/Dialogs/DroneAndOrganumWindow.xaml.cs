using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Infrastructure;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Help;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// The window for early organum and for the chant over a drone (rulings C214 and C218): it gathers
/// a <see cref="DroneAndOrganumRequest"/>, has <see cref="DroneAndOrganumComposer"/> compose it, and
/// hands the piece to the main window. It stays open.
/// </summary>
public partial class DroneAndOrganumWindow : DialogLiteWindow
{
    /// <summary>The first entry of the Chant list.</summary>
    public const string GeneratedChant = "Generated";

    /// <summary>The warning of very low notes, among the notices Settings can show again.</summary>
    internal const string LowNotesWarning = "droneAndOrganum.lowNotes";

    private static readonly string[] Styles = { StyleSettingsPresets.EarlyOrganum, StyleSettingsPresets.Drone };
    private static readonly string[] VoiceCounts = { "Two voices", "Three voices", "Four voices" };

    /// <summary>The intervals the three voices' lists hold now: with Audax on, more.</summary>
    private IReadOnlyList<ParallelInterval> _intervals = ParallelIntervals.Choices(audax: false);

    /// <summary>Each voice's last interval of the style's own, which it takes again when Audax is turned off.</summary>
    private readonly ParallelInterval[] _ofTheStyle = DroneAndOrganumComposer.StartingIntervals.ToArray();

    /// <summary>Raised when a piece is composed.</summary>
    public event EventHandler<Inspector.FirstCompositionResult>? PieceComposed;

    /// <summary>Asked before a piece is composed, which replaces the one in the piano roll. False = nothing is composed.</summary>
    public Func<bool>? MayReplaceThePiece { get; set; }

    /// <summary>The program's blackboard; null = each piece has one of its own.</summary>
    public InMemoryBlackboard? Blackboard { get; set; }

    protected override bool IsSingleInstance => true;

    public DroneAndOrganumWindow()
    {
        InitializeComponent();
        StyleList.ItemsSource = Styles;
        ModeList.ItemsSource = Enumerable.Range(1, 8).Select(number => PolyphonyModeSignature.OfNumber(number)!.Value)
            .Select(mode => PolyphonyModeSignature.NameOf(mode.Mode, mode.Ambitus)).ToList();
        SungByList.ItemsSource = Enum.GetValues<SungBy>().Select(NameOf).ToList();
        AlternationList.ItemsSource = Enum.GetValues<ChoirAlternation>().Select(NameOf).ToList();
        VoicesList.ItemsSource = VoiceCounts;
        SoundingList.ItemsSource = Enum.GetValues<DroneSounding>().Select(NameOf).ToList();

        // The style's own values are what the window begins with.
        StyleList.SelectedIndex = 0;
        ModeList.SelectedIndex = 0;
        SungByList.SelectedIndex = 0;
        VoicesList.SelectedIndex = 0;
        AlternationList.SelectedIndex = (int)(StyleSettingsPresets.For(StyleSettingsPresets.EarlyOrganum)?.OrganumProfile?.Alternation ?? default);
        SoundingList.SelectedIndex = (int)(StyleSettingsPresets.For(StyleSettingsPresets.Drone)?.DroneProfile?.Sounding ?? default);
        SeedBox.Text = NewSeed();
        ListChants();
        ListIntervals(_ofTheStyle);
        ShowWhatApplies();

        MelodyAssetManager.Instance.AssetsChanged += MelodyStore_AssetsChanged;
        Closed += (_, _) => MelodyAssetManager.Instance.AssetsChanged -= MelodyStore_AssetsChanged;
    }

    private DropList[] VoiceLists => new[] { SecondVoiceList, ThirdVoiceList, FourthVoiceList };

    private bool IsOrganum => StyleList.SelectedIndex == 0;

    /// <summary>"EveryOtherPhrase" as it is shown: "Every other phrase".</summary>
    private static string NameOf<T>(T value) where T : struct, Enum
        => string.Concat(value.ToString().Select((c, i) => i > 0 && char.IsUpper(c) ? " " + char.ToLowerInvariant(c) : c.ToString()));

    private static string NewSeed() => Random.Shared.Next(1, 1_000_000).ToString(CultureInfo.InvariantCulture);

    private void ListChants()
    {
        string? picked = ChantList.SelectedItem as string;
        var chants = new List<string> { GeneratedChant };
        chants.AddRange(ContrapuntalStylesWindow.UsableMelodyNames());
        ChantList.ItemsSource = chants;
        ChantList.SelectedIndex = picked is null ? 0 : Math.Max(0, chants.IndexOf(picked));
    }

    /// <summary>The store tells of a change on whichever thread made it.</summary>
    private void MelodyStore_AssetsChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(() =>
    {
        ListChants();
        ShowWhatApplies();
    });

    private void ListIntervals(IReadOnlyList<ParallelInterval> picked)
    {
        _intervals = ParallelIntervals.Choices(AudaxButton.IsChecked == true);
        foreach (var (list, interval) in VoiceLists.Zip(picked))
        {
            list.ItemsSource = _intervals.Select(ParallelIntervals.NameOf).ToList();
            list.SelectedIndex = _intervals.ToList().IndexOf(interval);
        }
    }

    private ParallelInterval[] PickedIntervals() => VoiceLists.Select(list => _intervals[list.SelectedIndex]).ToArray();

    /// <summary>The rows the style and the chant chosen do not have are disabled.</summary>
    private void ShowWhatApplies()
    {
        ModeName.IsEnabled = ModeList.IsEnabled = ChantList.SelectedIndex == 0;
        VoicesName.IsEnabled = VoicesList.IsEnabled = AudaxButton.IsEnabled = IsOrganum;
        var names = new[] { SecondVoiceName, ThirdVoiceName, FourthVoiceName };
        for (int i = 0; i < names.Length; i++)
            names[i].IsEnabled = VoiceLists[i].IsEnabled = IsOrganum && i <= VoicesList.SelectedIndex;
        SoundingName.IsEnabled = SoundingList.IsEnabled = !IsOrganum;
    }

    private void StyleList_SelectedItemChanged(object? sender, EventArgs e) => ShowWhatApplies();

    private void ChantList_SelectedItemChanged(object? sender, EventArgs e) => ShowWhatApplies();

    private void VoicesList_SelectedItemChanged(object? sender, EventArgs e) => ShowWhatApplies();

    private void NewSeedButton_Click(object sender, RoutedEventArgs e) => SeedBox.Text = NewSeed();

    private void AudaxButton_Click(object sender, RoutedEventArgs e) => AudaxTurned();

    private void AudaxTurned()
    {
        var picked = PickedIntervals();
        for (int i = 0; i < picked.Length; i++)
            if (!ParallelIntervals.IsAudax(picked[i])) _ofTheStyle[i] = picked[i];
        ListIntervals(AudaxButton.IsChecked == true ? picked : _ofTheStyle);
    }

    /// <summary>What the window asks for as it stands. An empty Seed box is given a seed.</summary>
    internal DroneAndOrganumRequest Gather()
    {
        if (SeedText.Resolve(SeedBox.Text).IsEmpty) SeedBox.Text = NewSeed();
        return new DroneAndOrganumRequest(
            Styles[StyleList.SelectedIndex],
            SeedText.Resolve(SeedBox.Text).Seed,
            new DroneAndOrganumSettings(
                (ChoirAlternation)AlternationList.SelectedIndex,
                IsOrganum ? PickedIntervals().Take(VoicesList.SelectedIndex + 1).ToList() : null,
                (DroneSounding)SoundingList.SelectedIndex,
                (SungBy)SungByList.SelectedIndex),
            Chant: ChantList.SelectedIndex > 0 ? MelodyAssetManager.Instance.Get((string)ChantList.SelectedItem) : null,
            ModeNumber: ModeList.SelectedIndex + 1,
            Audax: IsOrganum && AudaxButton.IsChecked == true);
    }

    private async void ComposeButton_Click(object sender, RoutedEventArgs e)
    {
        var request = Gather();
        if (DroneAndOrganumComposer.Refusal(request) is { } outsideTheStyle)
        {
            if (MessageBoxLite.ShowChoices(outsideTheStyle, DialogTitle, this, new[] { "Turn Audax on and compose" }) != 0) return;
            AudaxButton.IsChecked = true;
            AudaxTurned();
            request = Gather();
        }
        if (MayReplaceThePiece?.Invoke() == false) return;

        ComposeButton.IsEnabled = false;
        try
        {
            CounterpointAgentDeployment.DeploymentResult result;
            using (LongRunningWork.Begin($"{request.Style}: composing"))
                result = await Task.Run(() => DroneAndOrganumComposer.Compose(request, Blackboard));
            TraceLogger.LogInspectorEvent("DroneAndOrganum", $"{request.Style}, seed {request.Seed}: {result.Message}");
            if (result is { Success: true, Assembled: { } assembled, Piece: { } piece })
            {
                PieceComposed?.Invoke(this, new Inspector.FirstCompositionResult(assembled.Composition, piece.StructureTree));
                if (DroneAndOrganumComposer.Warning(result) is { } low)
                    MessageBoxLite.Show(low, DialogTitle, this, suppressionKey: LowNotesWarning);
            }
            else
                MessageBoxLite.Show(result.Message, DialogTitle, this);
        }
        catch (Exception ex)
        {
            TraceLogger.LogInspectorEvent("DroneAndOrganum", $"Composing failed: {ex}");
            MessageBoxLite.Show($"The piece could not be composed: {ex.Message}", DialogTitle, this);
        }
        finally { ComposeButton.IsEnabled = true; }
    }

    /// <summary>The "?" in the title bar.</summary>
    protected override void OnHelpRequested() => HelpService.Show("drone-and-early-organum", this);
}