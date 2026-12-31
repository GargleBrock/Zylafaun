using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Lully;
using Zylafaun.Services.Infrastructure;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Help;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// The window for pieces in Lully's style (ruling D608): it gathers a <see cref="LullyStyleRequest"/>,
/// has <see cref="LullyStyleComposer"/> compose it, and hands the piece to the main window. It stays open.
/// </summary>
public partial class LullyStyleWindow : DialogLiteWindow
{
    private const int SlowestTempo = 20, FastestTempo = 400;

    private static readonly string[] Repeats = { "Each strain twice", "Each strain once" };
    private static readonly string[] Parts = { "All five", "Dessus and basse" };
    private static readonly string[] Instruments = { "Strings and woodwinds", "Strings alone" };
    private static readonly string[] Trills = { "Left out", "Written in notes" };

    /// <summary>What each entry of the Key list asks for.</summary>
    private readonly List<(string Name, bool? Minor, int? Tonic)> _keys = new()
    {
        ("Any key", null, null), ("Any major key", false, null), ("Any minor key", true, null),
    };

    /// <summary>What each entry of the Strains list asks for; the first, null, is Any.</summary>
    private IReadOnlyList<int[]?> _strains = Array.Empty<int[]?>();

    /// <summary>Raised when a piece is composed.</summary>
    public event EventHandler<Inspector.FirstCompositionResult>? PieceComposed;

    /// <summary>Asked before a piece is composed, which replaces the piece in the piano roll. False = nothing is composed.</summary>
    public Func<bool>? MayReplaceThePiece { get; set; }

    protected override bool IsSingleInstance => true;

    public LullyStyleWindow()
    {
        InitializeComponent();
        foreach (bool minor in new[] { false, true })
            foreach (int tonic in LullyStyleComposer.TonicsOf(minor))
                _keys.Add(($"{KeySignature.OnLineOfFifths(tonic, "Major").TonicName} {(minor ? "minor" : "major")}", minor, tonic));
        KeyList.ItemsSource = _keys.Select(k => k.Name).ToList();
        KeyList.SelectedIndex = 0;
        RepeatsList.ItemsSource = Repeats;
        RepeatsList.SelectedIndex = 0;
        PartsList.ItemsSource = Parts;
        PartsList.SelectedIndex = 0;
        InstrumentsList.ItemsSource = Instruments;
        InstrumentsList.SelectedIndex = 0;
        TrillsList.ItemsSource = Trills;
        TrillsList.SelectedIndex = 0;
        SeedBox.Text = NewSeed();
        KindList.ItemsSource = LullyStyleComposer.Kinds;
        KindList.SelectedIndex = 0;
        ShowWhatTheKindHas();
    }

    private string Kind => (string)KindList.SelectedItem;

    private static string NewSeed() => Random.Shared.Next(1, 1_000_000).ToString(CultureInfo.InvariantCulture);

    /// <summary>"8 and 12", "8, 8 and 8", "57".</summary>
    private static string NameOf(int[] strains) => (strains.Length > 1 ? $"{string.Join(", ", strains[..^1])} and " : "") + strains[^1];

    /// <summary>The forms and the tempo are the kind's own.</summary>
    private void ShowWhatTheKindHas()
    {
        _strains = new int[]?[] { null }.Concat(LullyStyleComposer.FormsOf(Kind)).ToList();
        StrainsList.ItemsSource = _strains.Select(s => s is null ? "Any" : NameOf(s)).ToList();
        StrainsList.SelectedIndex = 0;
        RepeatsList.IsEnabled = !LullyStyleComposer.HasOneStrain(Kind);
        TempoBox.Text = LullyStyleComposer.TempoOf(Kind).ToString(CultureInfo.InvariantCulture);
    }

    private void KindList_SelectedItemChanged(object? sender, EventArgs e) => ShowWhatTheKindHas();

    private void NewSeedButton_Click(object sender, RoutedEventArgs e) => SeedBox.Text = NewSeed();

    /// <summary>What the window asks for as it stands; null when the Tempo box holds no usable number.
    /// An empty Seed box is given a seed.</summary>
    internal LullyStyleRequest? Gather()
    {
        if (!int.TryParse(TempoBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int tempo) || tempo is < SlowestTempo or > FastestTempo) return null;
        if (SeedText.Resolve(SeedBox.Text).IsEmpty) SeedBox.Text = NewSeed();
        var (_, minor, tonic) = _keys[KeyList.SelectedIndex];
        return new LullyStyleRequest(Kind, SeedText.Resolve(SeedBox.Text).Seed, minor, tonic, _strains[StrainsList.SelectedIndex],
            (LullyParts)PartsList.SelectedIndex, RepeatsList.SelectedIndex == 0, (LullyTrillWriting)TrillsList.SelectedIndex, tempo, (LullyInstruments)InstrumentsList.SelectedIndex);
    }

    private async void ComposeButton_Click(object sender, RoutedEventArgs e)
    {
        if (Gather() is not { } request)
        {
            MessageBoxLite.Show($"The Tempo box takes a whole number from {SlowestTempo} to {FastestTempo}.", DialogTitle, this);
            return;
        }
        if (MayReplaceThePiece?.Invoke() == false) return;

        ComposeButton.IsEnabled = false;
        try
        {
            LullyStylePiece piece;
            using (LongRunningWork.Begin($"{request.Kind}: composing"))
                piece = await Task.Run(() => LullyStyleComposer.Compose(request));
            TraceLogger.LogInspectorEvent("Lully", $"{piece.Composition.Title}: strains of {string.Join(", ", piece.Music.Strains.Select(s => s.Measures))} measures");
            PieceComposed?.Invoke(this, new Inspector.FirstCompositionResult(piece.Composition, piece.Tree));
        }
        catch (Exception ex)
        {
            TraceLogger.LogInspectorEvent("Lully", $"Composing failed: {ex}");
            MessageBoxLite.Show($"The piece could not be composed: {ex.Message}", DialogTitle, this);
        }
        finally { ComposeButton.IsEnabled = true; }
    }

    /// <summary>The "?" in the title bar.</summary>
    protected override void OnHelpRequested() => HelpService.Show("lullys-style", this);
}
