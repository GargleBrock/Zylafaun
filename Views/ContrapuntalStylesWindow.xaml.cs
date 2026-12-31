using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Models.Resources.Pitch;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views;

/// <summary>
/// Modeless window configuring a contrapuntal-STYLE AGENT (ISS-088): a palette of
/// the ten texture units and the universal timeline they are arranged on. The
/// timeline is the texture section a caller hands the agent — most often a single
/// texture; a multi-unit sequence expresses an inherent pattern of changing textures
/// over a longer texture section. Once configured (with default parameters set), this becomes a
/// NAMED style agent in a library the blackboard reads: it picks the appropriate
/// agent for its current goal, overrides parameters if the defaults don't suit,
/// and applies it. The taste-less caller underneath is a swappable stub module.
///
/// The palette + timeline frame itself is a self-contained
/// <see cref="Controls.ContrapuntalStyleSelector.ContrapuntalTexturePanel"/>, hosted
/// here in the drawer of a <see cref="Controls.DropdownBar"/>. The row beneath it
/// names the current configuration and saves/loads it against the
/// <see cref="CounterpointAgentLibrary"/>.
/// </summary>
public partial class ContrapuntalStylesWindow : DialogLiteWindow
{
    private readonly CounterpointAgentLibrary _library = CounterpointAgentLibrary.Instance;

    /// <summary>
    /// Single-instance (D212 amendment, 2026-08-21). MainWindow gives this window a
    /// corner minus button and parks it in the piano roll's MinimizedDialogsLane, so
    /// it takes the same rule as every other minus-carrying DialogLite: only one live
    /// Counterpoint Agent Studio at a time. Examining a second agent or audit record
    /// therefore closes the studio holding the first one.
    /// </summary>
    protected override bool IsSingleInstance => true;

    /// <summary>The palette + timeline panel hosted in the texture bar's drawer.
    /// Reached through the bar because the drawer is its own XAML name scope.</summary>
    private Controls.ContrapuntalStyleSelector.ContrapuntalTexturePanel TexturePanel =>
        (Controls.ContrapuntalStyleSelector.ContrapuntalTexturePanel)TextureBar.DrawerContent;

    /// <summary>The style-refinement panel hosted in the Configure Style bar's
    /// drawer (same name-scope reach as the texture panel).</summary>
    private Controls.ContrapuntalStyleSelector.StyleRefinementPanel RefinementPanel =>
        (Controls.ContrapuntalStyleSelector.StyleRefinementPanel)ConfigureStyleBar.DrawerContent;

    private const string CommissionAutomatically = "(commission automatically)";

    /// <summary>
    /// The live blackboard deployments run on. Set by the host (MainWindow) so the
    /// goal audit trail lands where the Blackboard inspector looks; a private board
    /// is used when no host supplied one.
    /// </summary>
    public InMemoryBlackboard? Blackboard { get; set; }

    /// <summary>
    /// Supplies the currently loaded composition (set by MainWindow). Currently
    /// unconsumed: the studio generates counterpoint AGENTS, not counterpoint,
    /// so the base idiom is chosen in the Idiom drawer's combo rather than read
    /// off a loaded composition (user ruling, 2026-07-07). The hook stays for
    /// deployment-time needs.
    /// </summary>
    public Func<Composition?>? CompositionProvider { get; set; }

    /// <summary>
    /// Supplies the composition Apply to Span writes into (set by MainWindow): the one the
    /// piano roll shows, and only while the roll is not in Asset mode — the EditSpan belongs
    /// to what the roll shows (D480), and the agent is applied to a score (D473). Null = none.
    /// </summary>
    public Func<Composition?>? SpanScoreProvider { get; set; }

    /// <summary>Raised after Apply to Span has written voices into a composition, so the
    /// host shows the new channels.</summary>
    public event EventHandler<Composition>? ScoreWrittenOverSpan;

    /// <summary>D592 third amendment: a style's Mode attribute in this composition was changed at the
    /// Apply box, or the change was undone or done again; no note was.</summary>
    public event EventHandler<Composition>? StylesModeChanged;

    /// <summary>
    /// Raised when Compose produces a piece, carrying the playable composition and
    /// the two-sided structure root — the same shape as the Inspector's
    /// first-composition event, so the host loads both views the same way.
    /// </summary>
    public event EventHandler<Inspector.FirstCompositionResult>? PieceComposed;

    /// <summary>C126 fifth amendment: amanuensis over a span puts its working piece in the
    /// piano roll; when the work ends the roll takes the user's score back.</summary>
    public event EventHandler<Composition>? ScoreRestoreRequested;

    /// <summary>The hot-spot advisor (RULINGS C118, 2026-11-06): an Audit has
    /// dead-ended and its incomplete piece has just been handed over through
    /// <see cref="PieceComposed"/>; the host shows the stop in the Notation tab and
    /// the Audit awaits its choice. A host that cannot show it answers
    /// <see cref="Zylafaun.Views.Controls.HotSpotChoice.NotShown"/>, and the
    /// dead-end dialog follows.</summary>
    public event EventHandler<Zylafaun.Views.Controls.HotSpotStop>? HotSpotStopRequested;

    // The studio opens CLEARED every time (ruling D20, 2026-07-23): no working
    // state carries over from a previous open or a previous run. This replaced
    // the 2026-07-09 retained-session snapshot (the ISS-102 sub-question);
    // saving an agent is the one way to keep work across opens.

    // The last style the user actually picked in THIS window: scrubbing past a
    // style's span clears the combo, so this remembered choice is what a save
    // carries.
    private string? _lastStyleLabel;

    // ── Style-preset seeding state (2026-07-27 integration) ──
    // Guards the seeding path while LoadAgent programmatically restores the
    // style selection, so loading never overwrites the agent's stored
    // refinement with the style's baseline.
    private bool _loadingAgent;
    // The label whose preset last seeded the drawer (or was found presetless):
    // re-selecting the same label — including the combo-rebuild restore on a
    // wheel scrub — never reseeds, so slider edits survive scrubbing.
    private string? _lastSeededStyleLabel;
    // True once the user has changed the STYLE selection since the last agent
    // load; at Audit time the live style then overrides a saved agent's stored
    // one (the same override rule the refinement and texture drawers follow).
    private bool _styleTouched;

    /// <summary>Writes the Cadence &amp; Imitation Plans drawer's controls into
    /// <see cref="Services.Generators.Counterpoint.CounterpointPlanSettings"/>.Current
    /// (rulings C20.5/C20.6). A change takes effect on the next Audit. Ruling
    /// C67 (2026-08-26): the values are part of the agent — the Audit attaches
    /// them to the deployed agent, S saves them into the agent, and loading an
    /// agent restores the drawer from its stored values.</summary>
    private void ApplyPlanSettings() =>
        Services.Generators.Counterpoint.CounterpointPlanSettings.Current
            = CapturePlanValues();

    /// <summary>Ruling C208 first amendment (2026-12-31): the first entry of the list "Soggetto
    /// tones", chosen where the user sets no number: each section's soggetto then takes its
    /// number of notes from the style.</summary>
    internal const string SoggettoTonesSetByTheProgram = "Set by the program";

    /// <summary>What the list "Soggetto tones" shows for an agent's settings.</summary>
    private static object SoggettoTonesShown(Services.Generators.Counterpoint.Imitation.ImitationPlannerOptions imitation)
        => imitation.SoggettoTonesSetByTheProgram ? SoggettoTonesSetByTheProgram : imitation.SoggettoToneCount;

    /// <summary>The Cadence &amp; Imitation Plans drawer's controls as one plan
    /// record — what an Audit deploys and S persists with the agent (C67).</summary>
    internal Services.Generators.Counterpoint.CounterpointPlanSettings.Values CapturePlanValues()
    {
        var cur = Services.Generators.Counterpoint.CounterpointPlanSettings.Current;
        var source = SoggettoSourceFromName(SoggettoSourceList.SelectedItem as string)
            ?? cur.SoggettoSource;
        return new(
            cur.Cadence with
            {
                PlanCadences = PlanCadencesCheck.IsChecked == true,
                PieceFinalIsFull = PieceFinalFullCheck.IsChecked == true,
                SuspensionsAtFullGrades = SuspensionsCheck.IsChecked == true,
                // Ruling C68: the list shows diatonic interval NAMES; the
                // stored value is the ordinal (1 = unison … 8 = octave).
                FillLeapLimitInterval =
                    FillLeapIntervalOrdinal(FillLeapLimitList.SelectedItem as string)
                    ?? cur.Cadence.FillLeapLimitInterval,
            },
            cur.Imitation with
            {
                PlanImitation = PlanImitationCheck.IsChecked == true,
                PreImitation = PreImitationCheck.IsChecked == true,
                SoggettoToneCount =
                    SoggettoToneCountList.SelectedItem as int? ?? cur.Imitation.SoggettoToneCount,
                // C208 first amendment: the list's first entry; the number last chosen is kept beside it.
                SoggettoTonesSetByTheProgram = SoggettoToneCountList.SelectedItem is string,
                // C72: EntryDelayGivenNotes has no control any more — the
                // delay is drawn per soggetto; the stored field rides along.
                MinPhraseGivenNotes =
                    MinPhraseList.SelectedItem as int? ?? cur.Imitation.MinPhraseGivenNotes,
                EveryPhrase = EveryPhraseCheck.IsChecked == true,
            })
        {
            // Ruling C73 (2026-08-28): the Soggetto source list replaced the
            // C38 freedom dial; since C125 (2026-11-09) the pick alone is the
            // engine's value (the C24 scale underneath is gone).
            SoggettoSource = source,
            // Ruling C22: the florid window reach, a user value with a
            // style-proper default.
            VoiceWindowReachSemitones =
                WindowReachList.SelectedItem as int? ?? cur.VoiceWindowReachSemitones,
            // Rulings C37.2/C42: the free-fabric length authority — the
            // number of points the form planner draws at freedom 100. C112
            // first amendment: a typed whole number, 1 or more; anything else
            // keeps the value in force.
            FormPointCount =
                int.TryParse(FormPointsBox.Text.Trim(), System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out int points) && points >= 1
                    ? points : cur.FormPointCount,
            // Ruling C140 first amendment: the list for a figure that does not fit.
            FigureMisfit = FigureMisfitList.Order,
            // Ruling C154: the writing technique (C122).
            WritingTechnique = WritingTechniqueFromName(WritingTechniqueList.SelectedItem as string)
                ?? cur.WritingTechnique,
        };
    }

    /// <summary>C112 first amendment: the Form points box is read when it is
    /// left or Enter is pressed; the text is put back to the value in force,
    /// so an unreadable entry never stands.</summary>
    private void FormPointsBox_LostFocus(object sender, RoutedEventArgs e) => CommitFormPoints();

    private void FormPointsBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != System.Windows.Input.Key.Enter) return;
        CommitFormPoints();
        e.Handled = true;
    }

    private void CommitFormPoints()
    {
        ApplyPlanSettings();
        FormPointsBox.Text = Services.Generators.Counterpoint.CounterpointPlanSettings.Current
            .FormPointCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Sets the Cadence &amp; Imitation Plans drawer's controls from a
    /// stored plan record (ruling C67: loading an agent that carries one
    /// restores the drawer), then writes the record as the live settings. A
    /// legacy agent (no stored record) never reaches here — its load leaves
    /// the drawer as it stands.</summary>
    private void LoadPlanSettings(Services.Generators.Counterpoint.CounterpointPlanSettings.Values plan)
    {
        SoggettoSourceList.SelectedItem = SoggettoSourceName(plan.SoggettoSource);
        WritingTechniqueList.SelectedItem = WritingTechniqueName(plan.WritingTechnique);
        WindowReachList.SelectedItem = plan.VoiceWindowReachSemitones;
        FormPointsBox.Text = plan.FormPointCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        PlanCadencesCheck.IsChecked = plan.Cadence.PlanCadences;
        PieceFinalFullCheck.IsChecked = plan.Cadence.PieceFinalIsFull;
        SuspensionsCheck.IsChecked = plan.Cadence.SuspensionsAtFullGrades;
        FillLeapLimitList.SelectedItem =
            FillLeapIntervalName(plan.Cadence.FillLeapLimitInterval);
        PlanImitationCheck.IsChecked = plan.Imitation.PlanImitation;
        PreImitationCheck.IsChecked = plan.Imitation.PreImitation;
        SoggettoToneCountList.SelectedItem = SoggettoTonesShown(plan.Imitation);
        MinPhraseList.SelectedItem = plan.Imitation.MinPhraseGivenNotes;
        EveryPhraseCheck.IsChecked = plan.Imitation.EveryPhrase;
        FigureMisfitList.Order = plan.FigureMisfit
            ?? Services.Generators.Counterpoint.FigureMisfitPriority.Fresh;
        // The checkbox setters above already re-applied through their
        // events; this covers the DropLists, whose SelectedItemChanged fires
        // on user picks only.
        Services.Generators.Counterpoint.CounterpointPlanSettings.Current = plan;
    }

    // Ruling C73: the Soggetto source display names, in the ruled order —
    // the enum's integer values are indices into this array.
    private static readonly string[] SoggettoSourceNames =
        { "Polyphonic model", "Chant paraphrase", "Cantus firmus", "Free invention" };

    private static string SoggettoSourceName(
        Services.Generators.Counterpoint.SoggettoSourceApproach approach) =>
        SoggettoSourceNames[(int)approach];

    private static Services.Generators.Counterpoint.SoggettoSourceApproach?
        SoggettoSourceFromName(string? name)
    {
        int i = System.Array.IndexOf(SoggettoSourceNames, name);
        return i < 0
            ? null
            : (Services.Generators.Counterpoint.SoggettoSourceApproach)i;
    }

    // Ruling C154: the Writing technique display names, in the order of the
    // enum's integer values, which are indices into this array.
    private static readonly string[] WritingTechniqueNames = { "By rhythm figure first", "By length pitch together" };

    private static string WritingTechniqueName(
        Services.Generators.Counterpoint.WritingTechnique technique) =>
        WritingTechniqueNames[(int)technique];

    private static Services.Generators.Counterpoint.WritingTechnique?
        WritingTechniqueFromName(string? name)
    {
        int i = System.Array.IndexOf(WritingTechniqueNames, name);
        return i < 0
            ? null
            : (Services.Generators.Counterpoint.WritingTechnique)i;
    }

    // Ruling C68: the fill-leap limit is a diatonic interval, shown by NAME.
    // Index + 1 is the stored ordinal (1 = a unison … 8 = an octave).
    private static readonly string[] FillLeapIntervalNames =
        { "unison", "second", "third", "fourth", "fifth", "sixth", "seventh", "octave" };

    private static string FillLeapIntervalName(int ordinal) =>
        FillLeapIntervalNames[System.Math.Clamp(ordinal, 1, 8) - 1];

    private static int? FillLeapIntervalOrdinal(string? name)
    {
        int i = System.Array.IndexOf(FillLeapIntervalNames, name);
        return i < 0 ? null : i + 1;
    }

    public ContrapuntalStylesWindow()
    {
        InitializeComponent();
        Loaded += RememberUntouchedState;

        // Move the idiom list into its DropdownBar drawer (declared as a sibling:
        // MC3093 forbids x:Name inside the drawer), pinned to the window's name scope.
        NameScope.SetNameScope(IdiomContent, NameScope.GetNameScope(this));
        ((System.Windows.Controls.Panel)IdiomContent.Parent).Children.Remove(IdiomContent);
        IdiomBar.DrawerContent = IdiomContent;

        // Cadence & Imitation Plans bar (rulings C20.5/C20.6 — the playground:
        // every plan value is user-settable data with a practice default):
        // same sibling-grid move. The controls read and write
        // CounterpointPlanSettings.Current, which the deployment reads at
        // every solve. Ruling C67 (2026-08-26): the values are part of the
        // agent — saved with it, restored on load, attached to every deploy.
        NameScope.SetNameScope(PlanSettingsContent, NameScope.GetNameScope(this));
        ((System.Windows.Controls.Panel)PlanSettingsContent.Parent).Children.Remove(PlanSettingsContent);
        PlanSettingsBar.DrawerContent = PlanSettingsContent;
        var plan = Services.Generators.Counterpoint.CounterpointPlanSettings.Current;
        // Ruling C140 first amendment (2026-11-17): the When a Figure Does Not
        // Fit bar — same sibling-grid move; its list is one of the plan values.
        NameScope.SetNameScope(FigureMisfitContent, NameScope.GetNameScope(this));
        ((System.Windows.Controls.Panel)FigureMisfitContent.Parent).Children.Remove(FigureMisfitContent);
        FigureMisfitBar.DrawerContent = FigureMisfitContent;
        FigureMisfitList.Labels = System.Linq.Enumerable.ToDictionary(
            Services.Generators.Counterpoint.FigureMisfitPriority.Options,
            o => o.Option.ToString(), o => o.Label);
        FigureMisfitList.Order = plan.FigureMisfit
            ?? Services.Generators.Counterpoint.FigureMisfitPriority.Fresh;
        FigureMisfitList.OrderChanged += (_, _) => ApplyPlanSettings();
        // C140 fourth amendment: Done is the list's OK button; the drawer rolls shut.
        FigureMisfitList.DonePressed += (_, _) => FigureMisfitBar.IsOpen = false;
        SoggettoSourceList.ItemsSource = SoggettoSourceNames;
        SoggettoSourceList.SelectedItem = SoggettoSourceName(plan.SoggettoSource);
        WritingTechniqueList.ItemsSource = WritingTechniqueNames;
        WritingTechniqueList.SelectedItem = WritingTechniqueName(plan.WritingTechnique);
        WindowReachList.ItemsSource = System.Linq.Enumerable.Range(4, 9); // 4..12
        WindowReachList.SelectedItem = plan.VoiceWindowReachSemitones;
        FormPointsBox.Text = plan.FormPointCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        PlanCadencesCheck.IsChecked = plan.Cadence.PlanCadences;
        PieceFinalFullCheck.IsChecked = plan.Cadence.PieceFinalIsFull;
        SuspensionsCheck.IsChecked = plan.Cadence.SuspensionsAtFullGrades;
        FillLeapLimitList.ItemsSource = FillLeapIntervalNames;
        FillLeapLimitList.SelectedItem =
            FillLeapIntervalName(plan.Cadence.FillLeapLimitInterval);
        PlanImitationCheck.IsChecked = plan.Imitation.PlanImitation;
        PreImitationCheck.IsChecked = plan.Imitation.PreImitation;
        // C208 first amendment: "Set by the program" first, then the numbers the user can set.
        SoggettoToneCountList.ItemsSource = System.Linq.Enumerable.Concat(
            new object[] { SoggettoTonesSetByTheProgram },
            System.Linq.Enumerable.Cast<object>(System.Linq.Enumerable.Range(
                Services.Generators.Counterpoint.Imitation.ImitationPlannerOptions.FewestSoggettoTones,
                Services.Generators.Counterpoint.Imitation.ImitationPlannerOptions.MostSoggettoTones
                    - Services.Generators.Counterpoint.Imitation.ImitationPlannerOptions.FewestSoggettoTones + 1))).ToList();
        SoggettoToneCountList.SelectedItem = SoggettoTonesShown(plan.Imitation);
        MinPhraseList.ItemsSource = System.Linq.Enumerable.Range(4, 13);
        MinPhraseList.SelectedItem = plan.Imitation.MinPhraseGivenNotes;
        EveryPhraseCheck.IsChecked = plan.Imitation.EveryPhrase;
        // Handlers attach AFTER the initial values, so the restore above never
        // writes; DropList's SelectedItemChanged already fires on user picks only.
        System.Windows.RoutedEventHandler applyPlan = (_, _) => ApplyPlanSettings();
        SoggettoSourceList.SelectedItemChanged += (_, _) => ApplyPlanSettings();
        WritingTechniqueList.SelectedItemChanged += (_, _) => ApplyPlanSettings();
        // TEMPORARY (ruling C165 sixth amendment): the least number of given notes a stretch
        // needs for a limit of its own, 12, 16 or 24, until he has decided by ear. One value
        // for the program while it runs (the Audit composes on another thread); not saved.
        LeastGivenNotesList.ItemsSource = new[] { 12, 16, 24 };
        LeastGivenNotesList.SelectedItem = Services.Composing.ByLengthPitchTogetherWriting.LeastGivenNotesOfAStretch;
        LeastGivenNotesList.SelectedItemChanged += (_, _) =>
        {
            if (LeastGivenNotesList.SelectedItem is int least)
                Services.Composing.ByLengthPitchTogetherWriting.LeastGivenNotesOfAStretch = least;
        };
        PlanCadencesCheck.Checked += applyPlan; PlanCadencesCheck.Unchecked += applyPlan;
        PieceFinalFullCheck.Checked += applyPlan; PieceFinalFullCheck.Unchecked += applyPlan;
        SuspensionsCheck.Checked += applyPlan; SuspensionsCheck.Unchecked += applyPlan;
        PlanImitationCheck.Checked += applyPlan; PlanImitationCheck.Unchecked += applyPlan;
        PreImitationCheck.Checked += applyPlan; PreImitationCheck.Unchecked += applyPlan;
        EveryPhraseCheck.Checked += applyPlan; EveryPhraseCheck.Unchecked += applyPlan;
        WindowReachList.SelectedItemChanged += (_, _) => ApplyPlanSettings();
        // The Form points box commits itself (LostFocus / Enter, C112 first amendment).
        FillLeapLimitList.SelectedItemChanged += (_, _) => ApplyPlanSettings();
        SoggettoToneCountList.SelectedItemChanged += (_, _) => ApplyPlanSettings();
        MinPhraseList.SelectedItemChanged += (_, _) => ApplyPlanSettings();


        // The texture detail's per-voice species rows (C10-11/13) key their
        // enabled state on the refinement drawer's realization manner, and
        // their starting value on the chosen style's assignment — both pushed
        // from here, since the two panels do not know each other.
        RefinementPanel.RealizationMannerChanged += (_, _) =>
            TexturePanel.SetRealizationMannerIsFux(RefinementPanel.SelectedMannerIsFux);
        TexturePanel.SetRealizationMannerIsFux(RefinementPanel.SelectedMannerIsFux);

        // The base idioms the agent-generator can be set to. Diatonic Modality
        // is the working idiom; 12-Tone Row is listed on his order (C49,
        // 2026-08-14) with the same display name the Composition
        // Initialization window's idiom lane uses — its Motivic style is a
        // STUB that says so when clicked, and Serial is greyed (no surface
        // exists behind that name anywhere yet). The combo opens BLANK on the
        // first open of a run: the user must choose an idiom (and a style)
        // before the Configure Style bar becomes actionable (user, 2026-07-08).
        BaseIdiomCombo.ItemsSource = new[]
        {
            Controls.StyleTimeline.DiatonicModalityStyleCatalog.IdiomName,
            ToneRowIdiomName,
        };
        BaseIdiomCombo.SelectionChanged += (_, _) =>
        {
            if (ToneRowIdiomSelected) FillToneRowStylesAndWheel();
            else FillStyleWheelForIdiom();
            UpdateConfigureStyleReadiness();
        };

        // The style-period wheel stays EMPTY — just its "Select Idiom" text —
        // until a base idiom is chosen; choosing one fills it with that idiom's
        // vocabulary (user, 2026-07-08). The year is prepositioned so the fill
        // opens on the classical-polyphony era (the ISS-093 triangle's home
        // ground).
        StyleTimeline.CurrentYear = 1550;
        StyleTimeline.CurrentYearChanged += StyleTimeline_CurrentYearChanged;
        YearLabel.Text = ((int)Math.Round(StyleTimeline.CurrentYear)).ToString();
        RefreshStyleCombo();

        // Ruling C155 (2026-11-24): a value changed in the style library is the
        // style's value from then on; the refinement drawer follows where its
        // values were the style's (StyleLibrary_Changed).
        Services.Styles.StyleLibrary.Current.Changed += StyleLibrary_Changed;
        Closed += (_, _) => Services.Styles.StyleLibrary.Current.Changed -= StyleLibrary_Changed;

        // The Idiom/Style bar acts only once a texture is placed; emptying the
        // timeline disables it again (user, 2026-07-08). The texture panel's
        // change signal also keeps the style graying and the auto-picked style
        // current as textures come and go.
        TexturePanel.SectionChanged += (_, _) =>
        {
            IdiomBar.IsActionable = TexturePanel.HasTextures;
            UpdateConfigureStyleReadiness();
            RefreshStyleApplicability();
            EnsureLegitimateStyleSelected();
        };
        IdiomBar.IsActionable = TexturePanel.HasTextures;

        // Clicking a placed texture scrubs the wheel to that texture's own era
        // (user, 2026-07-09): each texture reveals its period the way the
        // Cantus-Firmus-over-Drone texture reveals Early organum.
        TexturePanel.TextureSelected += (_, textureKey) => FocusChronologyOnTexture(textureKey);

        // Styles that make no sense for the placed textures gray out (never
        // removed). The texture panel raises no change event, so the filter
        // recomputes each time the Idiom drawer opens (and after agent loads).
        System.ComponentModel.DependencyPropertyDescriptor
            .FromProperty(Controls.DropdownBar.IsOpenProperty, typeof(Controls.DropdownBar))
            .AddValueChanged(IdiomBar, (_, _) =>
            {
                // Opening the Idiom/Style bar recomputes which styles the placed
                // textures permit. The Configure Style bar below stays present
                // whether or not this one is open; its actionable/grayed state
                // tracks the idiom+style selection instead (user, 2026-07-08).
                // It also compresses the Auditing Textures drawer to just its timeline
                // (user, 2026-07-10) — the palette stays rolled up until the
                // Auditing Textures bar is toggled or its empty area is double-clicked.
                if (IdiomBar.IsOpen)
                {
                    RefreshStyleApplicability();
                    TexturePanel.RollUpPalette();
                }
            });

        // Closing and reopening the Auditing Textures bar brings the palette back
        // (user, 2026-07-10) — the counterpart of the roll-up above.
        System.ComponentModel.DependencyPropertyDescriptor
            .FromProperty(Controls.DropdownBar.IsOpenProperty, typeof(Controls.DropdownBar))
            .AddValueChanged(TextureBar, (_, _) =>
            {
                if (TextureBar.IsOpen) TexturePanel.ReopenPalette();
            });

        RefreshCantusFirmusPicker();
        // A melody saved or deleted while the Studio is open reaches the list at once.
        MelodyAssetManager.Instance.AssetsChanged += MelodyStore_AssetsChanged;
        Closed += (_, _) => MelodyAssetManager.Instance.AssetsChanged -= MelodyStore_AssetsChanged;
        UpdateLocusVisual(); // System is the default locus — S starts lit

        // Each drop bar's "?" help is declared in the XAML (HelpTopic attribute);
        // the bar itself shows the topic plus the drawer's control explanations.

        // The Configure Style bar sits present but grayed until an idiom AND a
        // style are both chosen.
        UpdateConfigureStyleReadiness();
    }

    /// <summary>
    /// Grays the wheel's styles that suit none of the textures currently on
    /// the timeline (provisional mapping in <see cref="Controls.StyleTimeline.StyleTextureApplicability"/>;
    /// an empty timeline leaves everything lit).
    /// </summary>
    private void RefreshStyleApplicability()
    {
        // Under the tone-row idiom the wheel's greying is C49's rule — Serial
        // greyed, Motivic not — and never the texture mapping's to overwrite.
        if (ToneRowIdiomSelected) return;

        StyleTimeline.DisabledStyleLabels =
            Controls.StyleTimeline.StyleTextureApplicability.DisabledStyleLabels(
                TexturePanel.GetTextureSection().Select(u => u.TextureKey));
        RefreshStyleCombo(); // the exclusion set feeding the Style combo changed
    }

    // ── The 12-Tone Row idiom entry (ruling C49, 2026-08-14) ──
    // His order: the Idiom combo lists 12-Tone Row beside Diatonic Modality.
    // Serial is greyed ("not in the works at this time"); Motivic is "in the
    // works but hasn't reached the counterpoint agent yet" — clicking it
    // raises a message box saying it is a stub, and the selection clears so
    // nothing downstream (the Configure Style bar, an Audit) can arm on it.
    // The display name matches the Composition Initialization window's idiom
    // lane exactly, so the two surfaces name the idiom the same way.
    private const string ToneRowIdiomName = "12-Tone Row";
    private const string ToneRowMotivicLabel = "Motivic";
    private const string ToneRowSerialLabel = "Serial";

    private bool ToneRowIdiomSelected =>
        BaseIdiomCombo.SelectedItem as string == ToneRowIdiomName;

    /// <summary>
    /// The tone-row idiom's own wheel lanes (C49 amendment, 2026-08-14, his
    /// words: "Motivic twelve-tone row is an experimental methodology. So its
    /// year is 2026. For Serial, the year is 1923. So put that in there too
    /// and just gray it out."). The START years are his ruling; the end
    /// years are presentation only — Serial runs from Schoenberg's
    /// announcement to the present (the practice continued), and Motivic
    /// takes a fifteen-year working bracket so its label has room to draw at
    /// the wheel's scale ([DESIGNER], named in row 0bh for his correction).
    /// </summary>
    private static readonly Controls.StyleTimeline.StyleSpan[] ToneRowWheelSpans =
    {
        new(1923, 2026, ToneRowSerialLabel, "mainline",
            Controls.StyleTimeline.ProvenanceClass.Contemporary),
        new(2026, 2041, ToneRowMotivicLabel, "mainline",
            Controls.StyleTimeline.ProvenanceClass.Contemporary),
    };

    // The modal wheel's reticle year, remembered across a stay in the
    // tone-row idiom so switching back lands where the user left off.
    private bool _wheelShowsToneRow;
    private double _modalWheelYear = 1550;

    /// <summary>
    /// Fills the Style combo with the tone-row idiom's two styles — Motivic
    /// (selectable; a stub that reports itself when clicked) and Serial
    /// (greyed — nothing exists behind that name) — and puts the idiom's own
    /// lanes on the style-period wheel: Serial from 1923 greyed, Motivic at
    /// 2026 with the reticle moved onto it.
    /// </summary>
    private void FillToneRowStylesAndWheel()
    {
        // Force the modal fill to rebuild from scratch when the user switches
        // back — its change key would otherwise see "nothing changed".
        _styleComboKey = "\0tonerow";
        StyleCombo.ItemsSource = null;
        StyleCombo.Items.Clear();
        StyleCombo.Items.Add(new System.Windows.Controls.ComboBoxItem
        { Content = ToneRowMotivicLabel });
        StyleCombo.Items.Add(new System.Windows.Controls.ComboBoxItem
        { Content = ToneRowSerialLabel, IsEnabled = false });
        StyleCombo.SelectedIndex = -1;
        StyleCombo.PickedEntry = null;

        if (!_wheelShowsToneRow) _modalWheelYear = StyleTimeline.CurrentYear;
        _wheelShowsToneRow = true;
        StyleTimeline.Spans = ToneRowWheelSpans;
        StyleTimeline.DisabledStyleLabels =
            new HashSet<string>(StringComparer.Ordinal) { ToneRowSerialLabel };
        StyleTimeline.CurrentYear = 2026;
    }

    // The Style combo's current contents, as a change key so scrubbing only
    // rebuilds the list when a span boundary (or the exclusion set) is crossed.
    private string _styleComboKey = "\0unset";

    /// <summary>
    /// Fills the Style combo with the styles under the year cursor, mainline
    /// first, EXCLUDING texture-inapplicable styles (user, 2026-07-07 — the
    /// wheel keeps those visible grayed; the combo omits them). A style the
    /// user picked by hand stays selected as long as it remains in the list;
    /// otherwise the mainline entry is selected.
    /// </summary>
    private void RefreshStyleCombo()
    {
        // The tone-row idiom's fixed two-entry list (C49) is not the wheel's:
        // year scrubs and applicability refreshes must not clobber it.
        if (ToneRowIdiomSelected) return;

        var disabled = StyleTimeline.DisabledStyleLabels;
        var labels = StyleTimeline.SpansAtCurrentYear
            .OrderBy(s => s.LaneTag == "mainline" ? 0 : 1)
            .Select(s => s.Label)
            .Where(l => !disabled.Contains(l))
            .ToList();

        string key = string.Join("|", labels);
        if (key == _styleComboKey) return;
        _styleComboKey = key;

        string? prior = StyleLabel;
        // C155 ninth amendment: the list holds styles and style categories, a
        // category as the house list's submenu entry holding its styles, the ones
        // with no values yet greyed.
        _settingStyle = true;
        try
        {
            StyleCombo.ItemsSource = null;
            StyleCombo.Items.Clear();
            StyleCombo.PickedEntry = null;
            foreach (string label in labels)
            {
                var held = StylesHeldBy(label);
                if (held.Any(s => s.HasSettings))
                    StyleCombo.Items.Add(new Controls.DropListSubmenu(label,
                        held.Select(s => s.HasSettings ? (object)s.Name : new Controls.DropListGreyedEntry(s.Name)).ToList()));
                else
                    StyleCombo.Items.Add(label);
            }
        }
        finally { _settingStyle = false; }
        // The style that stood picked stays picked while it is in the list. Otherwise
        // BLANK (not the mainline entry) so the Style list opens unselected — the
        // user actively chooses a style (user, 2026-07-08).
        SelectStyle(prior is not null && labels.Contains(CategoryHolding(prior) ?? prior) ? prior : null);
    }

    // ── The Style list's styles and style categories (C155 ninth amendment) ──

    /// <summary>True while this window itself changes the Style list's entries or
    /// selection, so <see cref="StyleCombo_SelectionChanged"/> leaves the box as the
    /// code set it.</summary>
    private bool _settingStyle;

    /// <summary>The styles the style library holds under <paramref name="label"/>
    /// (Palestrina, Byrd, Lassus and Gesualdo under Late Renaissance polyphony); empty for a
    /// style that holds none.</summary>
    private static IReadOnlyList<Services.Styles.StyleLibraryEntry> StylesHeldBy(string label) =>
        Services.Styles.StyleLibrary.Current.Index.Where(e => e.HeldBy == label).ToList();

    /// <summary>The category whose list holds the style <paramref name="style"/>, or
    /// null when the style stands in the Style list itself.</summary>
    private static string? CategoryHolding(string? style) =>
        style is null ? null
        : Services.Styles.StyleLibrary.Current.Index.FirstOrDefault(e => e.Name == style && e.HeldBy is not null)?.HeldBy;

    /// <summary>The style the Style box shows: a style picked in the list itself, or
    /// one picked in the list a style category opens beside it (Palestrina, reached
    /// through Late Renaissance polyphony). Null while nothing is picked. This is the
    /// style the Style Library button opens and the Configure Style bar names.</summary>
    internal string? StyleShown => StyleCombo.PickedEntry as string;

    /// <summary>The name under which the agent is composed and saved: the name of the style
    /// picked, in the list itself or in a category's list (Palestrina, Lassus, Gesualdo). A
    /// category's own name is only for finding a style by, and is never an agent's style
    /// (D599 third amendment, his words 2026-12-26: "The collection name is just a convenience
    /// for the user for locating a particular style"). Null while nothing is picked.</summary>
    internal string? StyleLabel => StyleCombo.SelectedItem as string ?? StyleShown;

    /// <summary>
    /// Picks a style by code, as a click in the list would: <paramref name="label"/> is
    /// a style of the list or a style of one of its categories. Null empties the box. A
    /// name the list does not hold as a style, a category's own among them, changes nothing,
    /// as setting a list's selection to an absent entry changes nothing.
    /// </summary>
    internal void SelectStyle(string? label)
    {
        if (label is null)
        {
            _settingStyle = true;
            try { StyleCombo.SelectedIndex = -1; StyleCombo.PickedEntry = null; }
            finally { _settingStyle = false; }
            StyleChanged();
            return;
        }
        if (StyleCombo.Items.OfType<string>().FirstOrDefault(s => s == label) is { } plain)
        {
            if (ReferenceEquals(StyleCombo.SelectedItem, plain) || (StyleCombo.SelectedItem as string) == plain)
            {
                StyleCombo.PickedEntry = plain;
                return;
            }
            StyleCombo.SelectedItem = plain;   // StyleCombo_SelectionChanged does the rest
            return;
        }
        if (!StyleCombo.Items.OfType<Controls.DropListSubmenu>().Any(c => c.Entries.OfType<string>().Contains(label))) return;
        if (StyleCombo.SelectedItem is null && StyleShown == label) return;
        _settingStyle = true;
        try { StyleCombo.SelectedIndex = -1; StyleCombo.PickedEntry = label; }
        finally { _settingStyle = false; }
        StyleChanged();
    }

    /// <summary>Picks the list's first entry, as the window does where a style must
    /// stand picked: a style, or a category's first style that can be picked.</summary>
    private void PickFirstStyle()
    {
        if (StyleCombo.Items.Count == 0) return;
        if (StyleCombo.Items[0] is Controls.DropListSubmenu category) SelectStyle(category.Entries.OfType<string>().First());
        else if (StyleCombo.Items[0] is string style) SelectStyle(style);
        else StyleCombo.SelectedIndex = 0;
    }

    /// <summary>A style picked in a category's list: the house list has already put it
    /// in the box. The selection in the Style list itself is taken off, so that the
    /// style that stood selected there can be picked again afterwards.</summary>
    private void StyleCombo_SubmenuEntryPicked(object? sender, Controls.DropListSubmenuPickedEventArgs e)
    {
        _settingStyle = true;
        try { StyleCombo.SelectedIndex = -1; }
        finally { _settingStyle = false; }
        StyleChanged();
    }

    /// <summary>
    /// The style-refinement bar's title names the style currently selected in the
    /// Style combo, so it always reads "Configure Style: &lt;that style&gt;
    /// Refinement". With no style selected (all grayed, or the reticle between
    /// spans) it falls back to the bare "Configure Style Refinement".
    /// </summary>
    private void StyleCombo_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_settingStyle) return;
        // The tone-row idiom's styles (C49): Motivic is a STUB — it exists in
        // the program but has not reached the counterpoint agent, so clicking
        // it clears the selection and says so; nothing downstream ever holds
        // it. Serial never arrives here (its entry is disabled). The clear
        // re-fires this handler with no selection, which falls through the
        // inner branch and does nothing further.
        if (ToneRowIdiomSelected)
        {
            if (StyleCombo.SelectedItem is System.Windows.Controls.ComboBoxItem picked
                && picked.Content as string == ToneRowMotivicLabel)
            {
                StyleCombo.SelectedIndex = -1;
                Dialogs.MessageBoxLite.Show(
                    "Motivic is a stub in this window. The Motivic tone-row machinery exists "
                    + "in the program, but it is not connected to the Counterpoint Agent "
                    + "Studio yet, so nothing was selected: the Configure Style bar stays "
                    + "grayed and no Audit can deploy this idiom.",
                    "Motivic — not connected here yet", this);
            }
            UpdateConfigureStyleReadiness();
            return;
        }

        // C155 ninth amendment: the box shows the list's PickedEntry, for a style of
        // the list itself as for one of a category. A category can be selected only
        // by code (a click on it opens its list); it then stands for its first style
        // that can be picked, and is not left selected.
        switch (StyleCombo.SelectedItem)
        {
            case string name:
                StyleCombo.PickedEntry = name;
                break;
            case Controls.DropListSubmenu category:
                _settingStyle = true;
                try { StyleCombo.SelectedIndex = -1; }
                finally { _settingStyle = false; }
                StyleCombo.PickedEntry = category.Entries.OfType<string>().FirstOrDefault();
                break;
            default:
                StyleCombo.PickedEntry = null;
                break;
        }
        StyleChanged();
    }

    /// <summary>
    /// What follows a change of the style picked, by a click in the Style list, by a
    /// click in a category's list, or by code: the remembered pick, the Configure
    /// Style bar's title and readiness, and the refinement drawer's values.
    /// </summary>
    private void StyleChanged()
    {
        if (ToneRowIdiomSelected)
        {
            UpdateConfigureStyleReadiness();
            return;
        }

        string? style = StyleLabel;
        string? shown = StyleShown;
        // Scrubbing past a style's span clears the combo; keep the remembered
        // choice so the session snapshot (and a save) still carry the last real pick.
        if (style is not null) _lastStyleLabel = style;
        ConfigureStyleBar.Title = string.IsNullOrEmpty(shown)
            ? "Configure Style Refinement"
            : $"Configure Style: {shown} Refinement";
        UpdateConfigureStyleReadiness();

        // Style-preset seeding (2026-07-27): choosing a style loads its
        // baseline settings into the refinement drawer. Only a REAL change of
        // label seeds — a combo rebuild restoring the same label, or LoadAgent
        // restoring a saved selection, never does — so slider edits survive
        // scrubbing and loading never clobbers stored refinement.
        if (!_loadingAgent && style is not null
            && !string.Equals(style, _lastSeededStyleLabel, StringComparison.Ordinal))
        {
            _styleTouched = true;
            SeedRefinementFromStyle(style);
        }
    }

    /// <summary>
    /// Loads the style's settings preset (StyleSettingsPresets — the integrated
    /// DIATONIC_MODALITY_STYLE_SETTINGS research) into the refinement drawer:
    /// its dissonance-judgment method and its baseline weight bag. The drawer
    /// counts as touched afterwards, so the seeded values deploy at Audit like
    /// any hand-set values. A label without a preset leaves the drawer alone.
    /// </summary>
    /// <remarks>Ruling C155: the preset read is the one IN FORCE, the shipped
    /// values with the values he changed in the style library.</remarks>
    private void SeedRefinementFromStyle(string styleLabel)
    {
        _lastSeededStyleLabel = styleLabel;

        // C10-11/13: the style's species assignment is each per-voice picker's
        // starting value — every style pushes it (a presetless style still has
        // an assignment: first species), so this sits before the preset gate.
        TexturePanel.SetFuxSpeciesDefault(
            RealizationMannerPolicy.StyleAssignedSpecies(styleLabel));

        var preset = StyleSettingsPresets.For(styleLabel, (int)Math.Round(StyleTimeline.CurrentYear));
        if (preset is null)
        {
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"Style '{styleLabel}' carries no settings preset; the refinement drawer keeps its values.");
            return;
        }

        RefinementPanel.LoadFrom(preset.DissonanceMethodId, preset.IntervalTableId, preset.RuleWeightSettings);
        RefinementPanel.MarkTouched();
        TraceLogger.LogInspectorEvent("CounterpointAgents",
            $"Style preset seeded: {styleLabel} — method {preset.DissonanceMethodId}, interval table {preset.IntervalTableId}, "
            + $"{preset.RuleWeightSettings.Count} baseline values"
            + (preset.FloridProfile is null ? "." : ", per-style florid profile."));
    }

    /// <summary>Ruling C155 first amendment: the Style Library button under the
    /// style wheel opens the library's window on the style the Style box shows (ninth
    /// amendment: Palestrina, where it was picked in Late Renaissance polyphony's list); of a
    /// style that has values for the number of voices the texture timeline sets, on those
    /// (ruling C209 first amendment).</summary>
    private void StyleLibraryButton_Click(object sender, RoutedEventArgs e) =>
        StyleLibraryWindow.ShowFor(StyleReadForTheVoicesSet());

    /// <summary>The style whose values a piece composed with the settings shown here reads: the
    /// style of the Style box, by the number of voices the texture timeline sets.</summary>
    internal string? StyleReadForTheVoicesSet()
    {
        string? style = StyleShown ?? StyleLabel;
        int voices = (CounterpointStyleAgentDefinition.CreateNew("", TexturePanel.GetTextureSection())
            with { StyleLabel = style, StyleYear = (int)Math.Round(StyleTimeline.CurrentYear), UsesStylePresets = true }).NumberOfVoices;
        return Services.Styles.StyleLibrary.Current.NameForVoices(style, voices);
    }

    /// <summary>
    /// Ruling C155: a value of the style picked here was changed in the style
    /// library (or its defaults restored). The refinement drawer shows the style's
    /// method, interval table and rule weights with whatever he moved here, and
    /// Audit and Save read the drawer as his changes from the style's values in
    /// force. So the drawer is set again: the style's new values, and over them
    /// the values he had moved away from the style's values before the change. A
    /// drawer left as it was would show the old value as if he had chosen it, and
    /// a save would then keep it in the agent.
    /// </summary>
    private void StyleLibrary_Changed(object? sender, Services.Styles.StyleLibraryChangedEventArgs e)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(() => StyleLibrary_Changed(sender, e)));
            return;
        }
        if (StyleLabel is not { } styleLabel) return;
        var shipped = StyleSettingsPresets.ShippedFor(styleLabel, (int)Math.Round(StyleTimeline.CurrentYear));
        if (shipped is null) return;
        var before = e.PresetBefore(shipped);
        var now = Services.Styles.StyleLibrary.Current.Effective(shipped);
        if (ReferenceEquals(before, now)) return;
        bool sameWeights = before.RuleWeightSettings.Count == now.RuleWeightSettings.Count
            && before.RuleWeightSettings.All(kv => now.RuleWeightSettings.TryGetValue(kv.Key, out double w) && w == kv.Value);
        if (sameWeights && before.DissonanceMethodId == now.DissonanceMethodId
            && before.IntervalTableId == now.IntervalTableId)
            return;   // the change was of a value the drawer does not show

        bool touched = RefinementPanel.Touched;
        var weights = new Dictionary<string, double>(now.RuleWeightSettings, StringComparer.Ordinal);
        foreach (var (rule, weight) in RefinementPanel.DeviationsFrom(before.RuleWeightSettings)) weights[rule] = weight;
        string method = RefinementPanel.SelectedMethodId == before.DissonanceMethodId
            ? now.DissonanceMethodId : RefinementPanel.SelectedMethodId;
        string table = RefinementPanel.SelectedIntervalTableId == before.IntervalTableId
            ? now.IntervalTableId : RefinementPanel.SelectedIntervalTableId;
        RefinementPanel.LoadFrom(method, table, weights);
        if (touched) RefinementPanel.MarkTouched();
        TraceLogger.LogInspectorEvent("CounterpointAgents",
            $"Style library: the values of '{styleLabel}' changed; the refinement drawer was set again from them, "
            + "the values moved here kept.");
    }

    /// <summary>
    /// The Configure Style bar is actionable — its twirly chevron lit and the bar
    /// openable — only once at least one texture is placed AND the agent has both
    /// an idiom and a style chosen. Until then it sits present but grayed
    /// (user, 2026-07-08; the texture requirement cascades from the Idiom/Style
    /// bar's own gating).
    /// </summary>
    private void UpdateConfigureStyleReadiness()
    {
        // The tone-row idiom can never arm the Configure Style bar (C49):
        // its one live entry is a stub whose selection always clears. The
        // explicit term makes that a rule rather than a side effect.
        ConfigureStyleBar.IsActionable =
            TexturePanel.HasTextures
            && !ToneRowIdiomSelected
            && BaseIdiomCombo.SelectedItem != null && StyleLabel != null;
    }

    /// <summary>
    /// Fills the style wheel with the chosen idiom's vocabulary the first time an
    /// idiom is selected (before that it shows only "Select Idiom"; user,
    /// 2026-07-08). Re-restores the session's remembered style, then makes sure a
    /// legitimate style sits under the reticle if textures are already placed.
    /// </summary>
    private void FillStyleWheelForIdiom()
    {
        if (BaseIdiomCombo.SelectedItem is null) return;
        if (_wheelShowsToneRow)
        {
            // A RETURN to the modal idiom from the tone-row entry (C49): the
            // wheel takes the modal catalog back, the reticle lands where the
            // user left it, the texture-applicability greying is recomputed
            // (replacing the tone-row Serial greying), and the Style combo —
            // its change key set aside when the tone-row list went in —
            // rebuilds from the wheel with the remembered style restored.
            _wheelShowsToneRow = false;
            StyleTimeline.Spans = Controls.StyleTimeline.DiatonicModalityStyleCatalog.All;
            StyleTimeline.CurrentYear = _modalWheelYear;
            RefreshStyleApplicability();
            if (_lastStyleLabel is not null) SelectStyle(_lastStyleLabel);
            EnsureLegitimateStyleSelected();
            return;
        }
        if (StyleTimeline.Spans.Count > 0) return;

        StyleTimeline.Spans = Controls.StyleTimeline.DiatonicModalityStyleCatalog.All;
        RefreshStyleApplicability();
        if (_lastStyleLabel is not null) SelectStyle(_lastStyleLabel);
        EnsureLegitimateStyleSelected();
    }

    /// <summary>
    /// After a texture lands (or the wheel first fills with textures already
    /// placed), the wheel scrubs itself so a LEGITIMATE — texture-applicable —
    /// style sits under the reticle and the Style combo holds a value (user,
    /// 2026-07-08). An existing legitimate selection is left alone; the combo
    /// only ever lists applicable styles under the reticle, so a non-null
    /// selection is already legitimate.
    /// </summary>
    private void EnsureLegitimateStyleSelected()
    {
        // Never auto-pick under the tone-row idiom (C49): its first entry is
        // the Motivic stub, and an auto-pick would raise the stub's message
        // box with no click behind it.
        if (ToneRowIdiomSelected) return;
        if (StyleTimeline.Spans.Count == 0 || !TexturePanel.HasTextures) return;
        if (StyleLabel is not null) return;

        // A style under the current year suffices: pick the first (mainline-first).
        if (StyleCombo.Items.Count > 0)
        {
            PickFirstStyle();
            return;
        }

        // Nothing applicable under the reticle: scrub into the MIDDLE of the
        // nearest GROUP of applicable styles (user, 2026-07-08). Landing on a
        // span's edge is not enough — end years are exclusive, so the reticle
        // would sit just outside the style and nothing would highlight. Merging
        // overlapping/adjoining applicable spans first means the reticle settles
        // centrally among whatever valid styles cluster there.
        var disabled = StyleTimeline.DisabledStyleLabels;
        var clusters = MergeIntoClusters(
            StyleTimeline.Spans.Where(s => !disabled.Contains(s.Label)));
        if (clusters.Count == 0) return; // every style inapplicable — stay blank

        double year = StyleTimeline.CurrentYear;
        var (start, end) = clusters
            .OrderBy(c => Math.Abs(Math.Clamp(year, c.Start, c.End) - year))
            .First();
        StyleTimeline.CurrentYear = MiddleYear(start, end,
            TexturePanel.GetTextureSection().FirstOrDefault()?.TextureKey);

        // The year change rebuilt the combo's list for the new reticle position.
        if (StyleLabel is null && StyleCombo.Items.Count > 0)
            PickFirstStyle();
    }

    /// <summary>
    /// Scrubs the wheel's reticle to the MIDDLE of the clicked texture's own
    /// applicable-period zone (user, 2026-07-09), so each placed texture reveals
    /// its era. When the texture applies to more than one disjoint stretch of
    /// history the cluster nearest the current year is chosen; a reticle already
    /// inside that era is left where it is (no jarring jump). A style at the new
    /// position is then selected so the Style combo reflects the focused texture.
    /// </summary>
    private void FocusChronologyOnTexture(string? textureKey)
    {
        if (textureKey is null || StyleTimeline.Spans.Count == 0) return;

        var applicable = new HashSet<string>(
            Controls.StyleTimeline.StyleTextureApplicability.ApplicableStyleLabels(textureKey),
            StringComparer.Ordinal);
        if (applicable.Count == 0) return; // e.g. Plainchant-only — nothing to reveal

        var clusters = MergeIntoClusters(
            StyleTimeline.Spans.Where(s => applicable.Contains(s.Label)));
        if (clusters.Count == 0) return;

        double year = StyleTimeline.CurrentYear;
        var (start, end) = clusters
            .OrderBy(c => Math.Abs(Math.Clamp(year, c.Start, c.End) - year))
            .First();
        // Only jump when the reticle is OUTSIDE this texture's era; if it already
        // sits within, its period is already on screen.
        if (year < start || year >= end)
            StyleTimeline.CurrentYear = MiddleYear(start, end, textureKey);

        // The scrub rebuilt the combo for the new reticle position; pick a style
        // there so the selection follows the texture the user just focused.
        if (StyleLabel is null && StyleCombo.Items.Count > 0)
            PickFirstStyle();
    }

    /// <summary>The year the wheel goes to for a texture: the middle of the years it suits, or,
    /// for a texture that is one style's own (the chant over a drone, ruling C211), the middle of
    /// that style's years.</summary>
    private double MiddleYear(double start, double end, string? textureKey)
    {
        string? own = Controls.StyleTimeline.StyleTextureApplicability.OwnStyleLabel(textureKey);
        var span = own is null ? null : StyleTimeline.Spans.FirstOrDefault(s => s.Label == own);
        return span is null ? (start + end) / 2.0 : (span.StartYear + span.EndYear) / 2.0;
    }

    /// <summary>
    /// Merges spans into contiguous (overlapping or adjoining) year intervals,
    /// ordered by start year. Every year strictly inside an interval lies inside
    /// at least one of its spans.
    /// </summary>
    private static List<(double Start, double End)> MergeIntoClusters(
        IEnumerable<Controls.StyleTimeline.StyleSpan> spans)
    {
        var clusters = new List<(double Start, double End)>();
        foreach (var span in spans.OrderBy(s => s.StartYear))
        {
            if (clusters.Count > 0 && span.StartYear <= clusters[^1].End)
                clusters[^1] = (clusters[^1].Start, Math.Max(clusters[^1].End, span.EndYear));
            else
                clusters.Add((span.StartYear, span.EndYear));
        }
        return clusters;
    }

    // Logs only when the SET of styles under the reticle changes, so a long
    // scrub emits one line per boundary crossed, not one per year.
    private string _lastReticleStyles = "";

    private void StyleTimeline_CurrentYearChanged(object? sender, EventArgs e)
    {
        YearLabel.Text = ((int)Math.Round(StyleTimeline.CurrentYear)).ToString();
        RefreshStyleCombo();

        string styles = string.Join(" + ", StyleTimeline.SpansAtCurrentYear.Select(s => s.Label));
        if (styles == _lastReticleStyles) return;
        _lastReticleStyles = styles;
        TraceLogger.LogInspectorEvent("CounterpointAgents",
            $"Style reticle {(int)Math.Round(StyleTimeline.CurrentYear)}: "
            + (styles.Length == 0 ? "(between styles)" : styles));
    }

    /// <summary>Chrome "?" button: the dialog-function overview.</summary>
    protected override void OnHelpRequested()
    {
        Help.HelpService.Show("contrapuntal-textures", this);
    }

    protected override void Accept()
    {
        Close();
    }

    protected override void Cancel()
    {
        Close();
    }

    // ───────────────────── Agent library row ─────────────────────

    private void SaveAgent_Click(object sender, RoutedEventArgs e) => SaveAgentToLibrary();

    /// <summary>D212 fourth amendment (his order 2026-11-11, "put a clear button next to the
    /// save button"): the main window replaces this studio with a fresh, empty one in the
    /// same place. D212 fifth amendment ("Nothing should ever be deleted without asking"):
    /// a studio that holds anything asks first — Save &amp; Clear, Clear, or Cancel; an empty
    /// studio has nothing to lose, and its Clear does nothing.</summary>
    public event EventHandler? ClearRequested;

    private void ClearStudio_Click(object sender, RoutedEventArgs e)
    {
        if (_auditInFlight) return;      // a run is writing; Clear waits for it
        if (ConfirmClear()) ClearRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// D212 fifth amendment: whether Clear may go ahead. An empty studio (third amendment)
    /// returns false, there being nothing to clear. Otherwise the question is put; Cancel,
    /// or a Save &amp; Clear whose save could not be made, returns false and nothing is lost.
    /// </summary>
    private bool ConfirmClear()
    {
        if (HoldsNoAgent) return false;

        var choice = SaveClearConfirmDialog.Show(
            this,
            message: "Clear empties this Counterpoint Agent Studio, as it is when first opened. "
                     + "The agent in it is lost unless it is saved.",
            title: "Clear the Counterpoint Agent Studio",
            saveLabel: "Save & Clear",
            discardLabel: "Clear",
            saveToolTip: "Saves this studio's agent to the library, then clears the studio.",
            discardToolTip: "Clears the studio without saving its agent.",
            cancelToolTip: "Clears nothing; the studio stays as it is.");
        if (choice == SaveClearChoice.Cancel) return false;
        if (choice == SaveClearChoice.SaveAndClear && !SaveAgentToLibrary())
        {
            NotificationWindow.Show(
                "The agent could not be saved: it needs a name in the Agent name box, and "
                + "its texture timeline needs at least one texture.\n\nNothing was cleared.",
                owner: this);
            return false;
        }
        return true;
    }

    /// <summary>
    /// Saves the agent the studio currently holds into the Counterpoint Agent
    /// library — the same operation the Save button performs, callable without a
    /// click (the "Save &amp; Close the open studio" route in MainWindow uses it).
    /// Returns false, having saved nothing, when the agent has no name in the
    /// Agent name box or the texture timeline holds no textures; both cases are
    /// written to the Inspector log, as they are on the button route.
    /// </summary>
    /// <summary>
    /// True while this studio holds no agent: nothing in the Agent name box and no texture
    /// on the texture timeline. Loading an asset then needs no question about what to do
    /// with this studio — there is nothing in it to save or lose (D212 third amendment).
    /// </summary>
    /// It is empty only while it is COMPLETELY as it opened — his words: "completely devoid
    /// of any input or any residual data": no agent or audit record was ever loaded into
    /// it, and everything it holds (agent name, idiom and style, wheel year, judgment
    /// method, refinement drawer, texture timeline, seed, cantus firmus, realization
    /// manner, plan settings) still reads exactly as it did when the window first showed.
    public bool HoldsNoAgent =>
        !_assetLoaded && _untouchedState != null && StateFingerprint() == _untouchedState;

    // Set by every load of an agent or of a recorded studio state.
    private bool _assetLoaded;

    // What the studio held when it first showed, with nothing loaded; null when an asset
    // was loaded before it showed, or when the state could not be read.
    private string? _untouchedState;

    private void RememberUntouchedState(object sender, RoutedEventArgs e)
    {
        Loaded -= RememberUntouchedState;
        if (!_assetLoaded) _untouchedState = StateFingerprint();
    }

    // The whole of the studio's state as text; null when it cannot be read, which
    // HoldsNoAgent then takes as "not empty".
    private string? StateFingerprint()
    {
        try
        {
            return System.Text.Json.JsonSerializer.Serialize(CaptureStudioState())
                 + System.Text.Json.JsonSerializer.Serialize(
                       Services.Generators.Counterpoint.CounterpointPlanSettings.Current);
        }
        catch (Exception ex)
        {
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                "The studio's state could not be read to tell whether it is empty: " + ex.Message);
            return null;
        }
    }

    public bool SaveAgentToLibrary()
    {
        string name = AgentNameBox.Text.Trim();
        if (name.Length == 0)
        {
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                "Save skipped: the agent needs a name.");
            return false;
        }

        var textureSection = TexturePanel.GetTextureSection();
        if (textureSection.Count == 0)
        {
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                "Save skipped: the timeline has no textures.");
            return false;
        }

        // Saving under an existing name updates that agent (same identity);
        // a new name creates a new agent. The style-refinement drawer's values
        // are part of the definition: its judgment method, and its share of
        // the weight bag merged over the agent's (other groups' keys pass
        // through untouched; what the drawer shows is what saves).
        var existing = _library.All.FirstOrDefault(a =>
            string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));
        var definition = existing is null
            ? CounterpointStyleAgentDefinition.CreateNew(name, textureSection)
            : existing with { Name = name, TextureSection = textureSection };

        // Preset semantics (2026-07-27): saving under a style that carries a
        // settings preset stores the drawer as DEVIATIONS from that preset's
        // baseline and marks the agent preset-borne; a presetless (or absent)
        // style stores the drawer's absolute values, the legacy reading — an
        // agent that HAD been preset-borne is flattened to its resolved bag
        // first, so its effective weights never change from losing the label.
        string? styleLabel = StyleLabel;
        int styleYear = (int)Math.Round(StyleTimeline.CurrentYear);
        var stylePreset = StyleSettingsPresets.For(styleLabel, styleYear);
        definition = definition with
        {
            DissonanceMethodId = RefinementPanel.SelectedMethodId,
            IntervalTableId = RefinementPanel.SelectedIntervalTableId,
            RuleWeightValues = stylePreset is not null
                ? RefinementPanel.DeviationsFrom(stylePreset.RuleWeightSettings)
                : RefinementPanel.MergeInto(definition.ResolvedRuleWeightValues),
            UsesStylePresets = stylePreset is not null ? true : null,
            // The Idiom/Style drawer's selections persist with the agent
            // (user, 2026-07-08); the year is stored so the style can be
            // restored (the combo only lists styles under the reticle year).
            BaseIdiomName = BaseIdiomCombo.SelectedItem as string,
            StyleLabel = styleLabel,
            StyleYear = styleYear,
            // Ruling C43 (2026-08-12): the SeamBacktrackingLimit stopped being
            // a user setting — nothing writes it any more; agents saved before
            // this date keep their stored value, which deployment ignores.
            // Rulings C10-5/11: the realization manner saves with the agent —
            // what the drawer shows is what saves. The per-voice species picks
            // (C10-13) ride inside the texture section above.
            RealizationManner = RefinementPanel.SelectedRealizationMannerStored,
            // Ruling C67 (2026-08-26): the plan settings are part of the
            // agent — S writes the Cadence & Imitation Plans drawer's current
            // values into the saved definition.
            PlanSettings = CapturePlanValues(),
            // D583 third amendment: the agent is given the seed of the last audit.
            Seed = SeedToSave(existing),
        };

        _library.Save(definition);
        SetSavePending(false);

        TraceLogger.LogInspectorEvent("CounterpointAgents",
            $"Saved style agent '{name}' ({textureSection.Count} texture unit(s), " +
            $"idiom {definition.IdiomId}, method {definition.DissonanceMethodId}, interval table {definition.ResolveIntervalTable().Id}" +
            (definition.StyleLabel is null ? ")." : $", style {definition.StyleLabel}).")
            + (stylePreset is null ? "" :
                $" Preset-borne: {definition.RuleWeightValues.Count} deviation(s) from the {definition.StyleLabel} baseline."));

        return true;
    }

    /// <summary>
    /// His order 2026-11-07: the save button lights once an Audit has produced a
    /// piece (a dead end or a stopped run does not light it) — the disk symbol
    /// and its border both in the locus teal — never before, and goes
    /// out when the agent is saved (and when an agent is loaded, which is then
    /// the stored agent as it stands: the session's choice). Unlit, the button
    /// takes its style's own colors again.
    /// </summary>
    private void SetSavePending(bool pending)
    {
        if (pending)
        {
            SaveAgentButton.BorderBrush = LocusActiveBrush;
            SaveAgentButton.Foreground = LocusActiveBrush;
        }
        else
        {
            SaveAgentButton.ClearValue(System.Windows.Controls.Control.BorderBrushProperty);
            SaveAgentButton.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
        }
    }

    // ── Agent search (L · S · box) ──

    /// <summary>
    /// Raised when a locus button asks for the Asset Explorer's Counterpoint
    /// Agents folder; MainWindow brings the pane forward and expands the lane.
    /// </summary>
    public event EventHandler? AgentsFolderRequested;

    // The locus the search box looks in: true = Local (composition-side) assets,
    // false = System. The agent library appears under SYSTEM assets in the
    // explorer, so S is the locus that searches it; no composition-local agent
    // store exists today, so the L locus legitimately finds nothing yet.
    private bool _searchLocusLocal = false;

    private static readonly System.Windows.Media.Brush LocusActiveBrush =
        new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x1D, 0xDD, 0xE0));
    private static readonly System.Windows.Media.Brush LocusPassiveBrush =
        new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x66, 0x66, 0x66));

    /// <summary>
    /// The active locus holds a teal 1px border as a TOGGLE: it stays lit while
    /// focus moves into the search box and only switches when the other locus
    /// button is pressed.
    /// </summary>
    private void UpdateLocusVisual()
    {
        LocalLocusButton.BorderBrush = _searchLocusLocal ? LocusActiveBrush : LocusPassiveBrush;
        SystemLocusButton.BorderBrush = _searchLocusLocal ? LocusPassiveBrush : LocusActiveBrush;
    }

    private void LocalLocus_Click(object sender, RoutedEventArgs e)
    {
        _searchLocusLocal = true;
        UpdateLocusVisual();
        AgentsFolderRequested?.Invoke(this, EventArgs.Empty);
        RunAgentSearch();
    }

    private void SystemLocus_Click(object sender, RoutedEventArgs e)
    {
        _searchLocusLocal = false;
        UpdateLocusVisual();
        AgentsFolderRequested?.Invoke(this, EventArgs.Empty);
        RunAgentSearch();
    }

    // Guards RunAgentSearch while a pick writes the chosen name back into the box.
    private bool _suppressAgentSearch;

    // Ruling C40 (2026-08-10): with "(commission automatically)" chosen, every
    // Audit click commissions a NEW chant. The mechanism: this remembers the
    // seed each deployment attempt actually used, and the next commissioning
    // click advances the Seed box by one when it still holds that value — a
    // typed-in seed is always used exactly as typed, so any chant can be
    // brought back by typing its seed (the ISS-037 reproducibility handle).
    private long? _lastAuditedSeed;

    // D583 third amendment (2026-12-15, his words: "initialize it with the seed that
    // generated the last audit before saving"): the seed of the last audit that was
    // FINISHED for the agent this window holds; what a save gives the agent. Not
    // _lastAuditedSeed, which is the last seed tried, a dead end's or a stopped run's
    // included. A load sets it to the loaded agent's own seed, or to the seed of the
    // audit record reopened.
    private long? _seedOfLastAudit;

    // Counts the loads, so that an audit finishing after another agent was loaded into
    // this window does not give that agent its seed.
    private int _loads;

    /// <summary>The seed a save gives the agent: the last finished audit's; with none, the
    /// seed the agent saved under that name already holds (null when it holds none).</summary>
    internal long? SeedToSave(CounterpointStyleAgentDefinition? existing) =>
        _seedOfLastAudit ?? existing?.Seed;

    /// <summary>An audit was finished from <paramref name="seed"/>, started when
    /// <paramref name="loadsAtStart"/> loads had been made (<see cref="LoadsMade"/>).</summary>
    internal void RememberFinishedAudit(long seed, int loadsAtStart)
    {
        if (loadsAtStart == _loads) _seedOfLastAudit = seed;
    }

    /// <summary>How many agents and audit records have been loaded into this window.</summary>
    internal int LoadsMade => _loads;

    // ISS-148: true while an Audit deployment is running on its worker
    // thread. The Audit button is disabled for the run's duration; this flag
    // also refuses any other entry path, so two deployments can never run at
    // once over the shared stores.
    private bool _auditInFlight;

    private void AgentSearchBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (!_suppressAgentSearch)
            RunAgentSearch();
    }

    /// <summary>
    /// Live search over the selected locus: closest matches first (name starts
    /// with the query, then name contains it), alphabetical within each rank.
    /// The drop-list shows while there is a query with matches.
    /// </summary>
    private void RunAgentSearch()
    {
        string query = AgentSearchBox.Text.Trim();
        if (query.Length == 0)
        {
            AgentSearchPopup.IsOpen = false;
            return;
        }

        var source = _searchLocusLocal
            ? Array.Empty<CounterpointStyleAgentDefinition>() // no composition-local agent store yet
            : (IReadOnlyList<CounterpointStyleAgentDefinition>)_library.All;

        var matches = source
            .Where(a => a.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderBy(a => a.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        AgentSearchList.ItemsSource = matches;
        AgentSearchPopup.IsOpen = matches.Count > 0;
    }

    /// <summary>Clicking a match loads that agent's configuration onto the timeline.</summary>
    private void AgentSearchList_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (AgentSearchList.SelectedItem is not CounterpointStyleAgentDefinition definition)
            return;

        AgentSearchPopup.IsOpen = false;
        LoadAgent(definition);

        TraceLogger.LogInspectorEvent("CounterpointAgents",
            $"Loaded style agent '{definition.Name}' onto the timeline " +
            $"({definition.TextureSection.Count} texture unit(s)).");
    }

    /// <summary>
    /// Populates the studio from <paramref name="definition"/> — texture timeline,
    /// refinement drawer, idiom/style selection and name box — the same population
    /// the L/S agent picker performs. Public so a reloaded audit record can bring
    /// its embedded agent back for examination.
    /// </summary>
    public void LoadAgent(CounterpointStyleAgentDefinition definition)
    {
        _assetLoaded = true;
        _loads++;
        _loadingAgent = true;
        try
        {
            TexturePanel.LoadTextureSection(definition.TextureSection);
            // Ruling C67 (2026-08-26): the plan settings are part of the
            // agent — an agent that carries them restores the Cadence &
            // Imitation Plans drawer; a legacy agent (null) leaves the drawer
            // as it stands, since it stored nothing to restore.
            if (definition.PlanSettings is not null)
                LoadPlanSettings(definition.PlanSettings);
            // A preset agent's drawer shows the RESOLVED values (its style's
            // baseline overlaid by the stored deviations); a legacy agent's
            // drawer shows its stored bag verbatim — ResolvedRuleWeightValues
            // is both readings.
            RefinementPanel.LoadFrom(definition.DissonanceMethodId, definition.IntervalTableId, definition.ResolvedRuleWeightValues);
            RefinementPanel.LoadRealization(definition.RealizationManner);
            RefreshStyleApplicability();

            // Restore the agent's persisted idiom/style selection: the year scrubs
            // first (the Style combo only lists styles under the reticle), then the
            // combos. Agents saved before these fields existed leave everything as-is.
            if (definition.StyleYear is int year) StyleTimeline.CurrentYear = year;
            if (definition.BaseIdiomName is not null) BaseIdiomCombo.SelectedItem = definition.BaseIdiomName;
            if (definition.StyleLabel is not null) SelectStyle(definition.StyleLabel);

            AgentNameBox.Text = definition.Name;
            _suppressAgentSearch = true;
            AgentSearchBox.Text = definition.Name;
            _suppressAgentSearch = false;
        }
        finally
        {
            _loadingAgent = false;
        }

        // The loaded selection counts as already-seeded: only a LATER change of
        // style reseeds the drawer or overrides the agent's stored style at Audit.
        _lastSeededStyleLabel = definition.StyleLabel;
        _styleTouched = false;
        TexturePanel.SetFuxSpeciesDefault(
            RealizationMannerPolicy.StyleAssignedSpecies(definition.StyleLabel));
        SetSavePending(false);

        // D583 third amendment: the agent's seed goes into the Seed box, and the next
        // Audit uses it as it stands (C40 would otherwise advance it by one where this
        // window tried that seed last). An agent with no seed leaves the box as it is.
        _seedOfLastAudit = definition.Seed;
        if (definition.Seed is long agentSeed)
        {
            SeedBox.Text = agentSeed.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _lastAuditedSeed = null;
        }
    }

    /// <summary>
    /// Loads an agent together with the seed and cantus firmus that produced a
    /// recorded audit, so the reloaded studio shows the exact conditions of that
    /// output. Used when an Asset Testing record is reopened for examination.
    /// </summary>
    public void LoadAgentForExamination(
        CounterpointStyleAgentDefinition agent, long seed,
        string? cantusFirmusName, bool cantusFirmusCommissioned)
    {
        LoadAgent(agent);

        SeedBox.Text = seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
        _seedOfLastAudit = seed;   // this audit is the last one made of the agent shown

        // Reflect the cantus firmus the audit actually used: a commissioned CF (or
        // one no longer in the melody store) shows as "(commission automatically)";
        // a named CF still present is reselected.
        RefreshCantusFirmusPicker();
        if (cantusFirmusCommissioned
            || cantusFirmusName is null
            || !CantusFirmusPicker.Items.Contains(cantusFirmusName))
        {
            CantusFirmusPicker.SelectedItem = CommissionAutomatically;
        }
        else
        {
            CantusFirmusPicker.SelectedItem = cantusFirmusName;
        }
    }

    /// <summary>
    /// The studio's full control state right now, as an Audit records it
    /// (ruling D71, 2026-07-31, for debugging): every control the audit reads,
    /// plus the state that explains WHAT WOULD deploy — the Style combo's shown
    /// selection, the remembered last pick, the wheel year, and the touched
    /// flags. The refinement bag is the drawer AS DISPLAYED (absolute values).
    /// </summary>
    public CounterpointStudioStateDto CaptureStudioState() => new(
        AgentNameText: AgentNameBox.Text,
        BaseIdiomName: BaseIdiomCombo.SelectedItem as string,
        StyleComboSelection: StyleLabel,
        LastStyleLabel: _lastStyleLabel,
        WheelYear: StyleTimeline.CurrentYear,
        DissonanceMethodId: RefinementPanel.SelectedMethodId,
        IntervalTableId: RefinementPanel.SelectedIntervalTableId,
        RefinementValues: new Dictionary<string, double>(
            RefinementPanel.MergeInto(new Dictionary<string, double>())),
        RefinementTouched: RefinementPanel.Touched,
        TextureSection: TexturePanel.GetTextureSection()
            .Select(TextureUnitEntryDto.FromEntry).ToList(),
        TextureTouched: TexturePanel.Touched,
        StyleTouched: _styleTouched,
        SeedText: SeedBox.Text,
        CantusFirmusSelection: CantusFirmusPicker.SelectedItem as string,
        RealizationManner: RefinementPanel.SelectedRealizationMannerStored,
        RealizationTouched: RefinementPanel.RealizationTouched);

    /// <summary>
    /// Restores the studio to a captured state (ruling D71): the counterpart of
    /// <see cref="CaptureStudioState"/>, used when an Asset Testing record is
    /// reloaded — the studio comes back exactly as it stood when that audit ran.
    /// The wheel scrubs first (the Style combo only lists styles under the
    /// reticle), then the combo takes the SHOWN selection verbatim — including a
    /// blank one from a pre-D69 record — and the touched flags and remembered
    /// pick are re-asserted last so no control event overwrites them.
    /// <paramref name="auditSeed"/> is the seed the record's audit was finished from, which
    /// a save then gives the agent (D583 third amendment).
    /// </summary>
    public void RestoreStudioState(CounterpointStudioStateDto state, long? auditSeed = null)
    {
        _assetLoaded = true;
        _loads++;
        _seedOfLastAudit = auditSeed;
        _loadingAgent = true;
        try
        {
            TexturePanel.LoadTextureSection(state.TextureSection.Select(t => t.ToEntry()).ToList());
            RefinementPanel.LoadFrom(state.DissonanceMethodId, state.IntervalTableId, state.RefinementValues);
            RefinementPanel.LoadRealization(state.RealizationManner);
            RefreshStyleApplicability();

            StyleTimeline.CurrentYear = state.WheelYear;
            if (state.BaseIdiomName is not null) BaseIdiomCombo.SelectedItem = state.BaseIdiomName;
            // Verbatim, null included: idiom selection can auto-pick a style
            // (FillStyleWheelForIdiom), so the captured selection is re-asserted
            // over whatever that machinery chose.
            SelectStyle(state.StyleComboSelection);

            AgentNameBox.Text = state.AgentNameText;
            _suppressAgentSearch = true;
            AgentSearchBox.Text = state.AgentNameText;
            _suppressAgentSearch = false;

            SeedBox.Text = state.SeedText;
            RefreshCantusFirmusPicker();
            if (state.CantusFirmusSelection is not null
                && CantusFirmusPicker.Items.Contains(state.CantusFirmusSelection))
            {
                CantusFirmusPicker.SelectedItem = state.CantusFirmusSelection;
            }
        }
        finally
        {
            _loadingAgent = false;
        }

        _lastStyleLabel = state.LastStyleLabel;
        _lastSeededStyleLabel = state.StyleComboSelection;
        _styleTouched = state.StyleTouched;
        if (state.RefinementTouched) RefinementPanel.MarkTouched();
        if (state.TextureTouched) TexturePanel.MarkTouched();
        if (state.RealizationTouched) RefinementPanel.MarkRealizationTouched();
        TexturePanel.SetFuxSpeciesDefault(
            RealizationMannerPolicy.StyleAssignedSpecies(state.StyleComboSelection));
    }

    // ───────────────────── Deployment row ─────────────────────

    /// <summary>
    /// The melody assets the piece pipeline can take, by name: every metric melody in the
    /// store, the chant generator's and those drawn by hand alike (2026-11-13: drawn ones,
    /// having no generator recipe, were left out; their phrases are now told by their rests,
    /// <see cref="CounterpointAgentDeployment.ReadDrawnMelody"/>). A-metric melodies stay out;
    /// the pipeline reads metric melodies only. A melody with no notes (named, never filled)
    /// stays out too. Shared with the Apply box's "Soggetti from".
    /// </summary>
    internal static IReadOnlyList<string> UsableMelodyNames() => MelodyAssetManager.Instance.GetAll()
        .Where(a => a.BarKind != SurfaceBarKind.Ametric && MultiVoiceComposer.ReadCfEvents(a).Count > 0)
        .Select(a => a.ResourceNameId)
        .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
        .ToList();

    /// <summary>
    /// Fills the Cantus firmus list: "(commission automatically)" first, then
    /// <see cref="UsableMelodyNames"/>. With <paramref name="keepPick"/> the melody picked
    /// stays picked while it is still in the store (a melody saved or deleted while the
    /// Studio is open); otherwise the list starts on "(commission automatically)".
    /// </summary>
    private void RefreshCantusFirmusPicker(bool keepPick = false)
    {
        string? picked = keepPick ? CantusFirmusPicker.SelectedItem as string : null;
        var items = new List<string> { CommissionAutomatically };
        items.AddRange(UsableMelodyNames());
        CantusFirmusPicker.ItemsSource = items;
        CantusFirmusPicker.SelectedIndex = picked is null ? 0 : Math.Max(0, items.IndexOf(picked));
    }

    /// <summary>
    /// The melody store changed (2026-11-13, his report: a melody made while the Studio was
    /// open did not appear in the Cantus firmus list, which was filled only when the Studio
    /// opened). Raised on whichever thread saved; the list is refilled on this window's.
    /// </summary>
    private void MelodyStore_AssetsChanged(object? sender, EventArgs e)
    {
        if (Dispatcher.CheckAccess()) RefreshCantusFirmusPicker(keepPick: true);
        else Dispatcher.BeginInvoke(() => RefreshCantusFirmusPicker(keepPick: true));
    }

    /// <summary>
    /// The Audit button: deploys the agent and records what came out. The result
    /// goes to three places — the Asset Testing lane of the Asset Explorer (the
    /// kept library of audit results), the single-slot retained-composition store,
    /// and the piano roll for listening.
    /// </summary>
    private async void Audit_Click(object sender, RoutedEventArgs e)
    {
        // ISS-148: one deployment at a time (the button is disabled while one
        // runs; this guard covers any other path in).
        if (_auditInFlight) return;

        // The agent, the style and the seed as this window holds them (shared with
        // Apply to Span, C126); every missing piece is listed in one message (C51).
        var missing = new List<string>();
        var agent = GatherAgent(missing, out var seedResolution, out var live);

        // C51: a cantus firmus pick that no longer exists in the melody store
        // is a missing piece like the rest, checked up front with them.
        MelodyAsset? suppliedCf = null;
        if (CantusFirmusPicker.SelectedItem is string cfName
            && cfName != CommissionAutomatically)
        {
            suppliedCf = MelodyAssetManager.Instance.Get(cfName);
            if (suppliedCf is null)
            {
                RefreshCantusFirmusPicker();
                missing.Add($"A cantus firmus. '{cfName}' is no longer in the "
                    + "melody store; the picker has been refreshed. Pick another "
                    + "entry, or '(commission automatically)'.");
            }
        }

        if (missing.Count > 0)
        {
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"Audit refused: {missing.Count} missing piece(s) of definition.");
            Zylafaun.Views.Dialogs.MessageBoxLite.Show(
                "The audit cannot run yet. It still needs:\n\n— "
                + string.Join("\n\n— ", missing),
                "Counterpoint Agent Studio", this,
                mode: Zylafaun.Views.Dialogs.MessageBoxLiteMode.Informational);
            return;
        }

        // Every path that leaves the agent null added a missing entry above
        // and returned, so it stands here (saved or transient).
        agent = WithLiveSettings(agent!, live);

        long seed = seedResolution.Seed;
        if (seedResolution.FromText)
        {
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"Seed text '{SeedBox.Text.Trim()}' → {seed}.");
        }

        // Ruling C40 (2026-08-10): commissioning audits get a NEW chant per
        // click. When the box still holds the seed the last attempt used, the
        // seed advances by one and the box shows the advanced value — the box
        // always names the seed actually deployed, so typing a seed back in
        // reproduces that run exactly. A seed the user just typed is used as
        // typed, and a chant picked from the store is never regenerated (its
        // audit keeps the seed exactly as it stands).
        if (suppliedCf is null && _lastAuditedSeed == seed)
        {
            seed++;
            SeedBox.Text = seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"Commissioning: seed advanced to {seed} for a fresh chant (C40).");
        }

        // The composition's attributes enter the store for this pass (D534), and the
        // Inspector says afterward what became of them. The Audit writes on no score
        // and in a mode of its own (D473 second amendment), so it uses none of them.
        var attributeStore = CompositionAttributePass.PublishFrom(CompositionProvider?.Invoke());

        // C12 fourth amendment (2026-11-13, his "I expected the eighth notes to be
        // interpreted as quavers"): a melody picked in the Cantus firmus list keeps its
        // rhythm as written, and no note of it is shorter than a quaver. Where it holds
        // shorter notes he is asked what is done with them, before any search starts.
        IReadOnlyList<(long Start, long End)> cantusEmptyStretches = System.Array.Empty<(long, long)>();
        if (suppliedCf is not null
            && suppliedCf.BarKind != Zylafaun.Services.Generators.GregorianChant.SurfaceBarKind.Ametric)
        {
            Zylafaun.Services.Generators.Counterpoint.ShortCantusNoteTreatment? treatment = null;
            int shortNotes = Zylafaun.Services.Generators.Counterpoint.CantusFirmusAsWritten.ShortNoteCount(suppliedCf);
            // Ruling C165 (2026-12-03): under 'By length pitch together' the agent scouts the
            // melody itself and changes none of its notes, so a melody holding notes shorter
            // than a quaver is handed over as it stands and this question is not put.
            bool scoutedByTheAgent = shortNotes > 0
                && (agent.PlanInForce ?? Zylafaun.Services.Generators.Counterpoint.CounterpointPlanSettings.Values.PracticeDefault)
                    .WritingTechnique == Zylafaun.Services.Generators.Counterpoint.WritingTechnique.ByLengthPitchTogether;
            if (shortNotes > 0 && !scoutedByTheAgent)
            {
                int pick = Zylafaun.Views.Dialogs.MessageBoxLite.ShowChoices(
                    $"The cantus firmus '{suppliedCf.ResourceNameId}' holds {shortNotes} note(s) shorter than a quaver. "
                    + "A cantus firmus may hold no note shorter than a quaver. What is done with them?",
                    "Counterpoint Agent Studio", this,
                    new[]
                    {
                        "Remove them and move the later notes back to close the space (the melody becomes shorter)",
                        "Lengthen the whole melody until its shortest note is a quaver",
                        "Remove them and give their time to the notes before and after",
                        "Remove them and leave their time empty for me to fill in the piano roll",
                    },
                    cancelButtonText: "Cancel");
                if (pick < 0 || pick > 3)
                {
                    TraceLogger.LogInspectorEvent("CounterpointAgents",
                        "Audit: the short-note question was cancelled; nothing composed.");
                    return;
                }
                treatment = (Zylafaun.Services.Generators.Counterpoint.ShortCantusNoteTreatment)pick;
            }
            if (scoutedByTheAgent)
            {
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"C165: cantus firmus '{suppliedCf.ResourceNameId}' holds {shortNotes} note(s) shorter than a quaver; "
                    + "the agent scouts it as it stands and changes none of its notes.");
            }
            else
            {
                var keptCantus = Zylafaun.Services.Generators.Counterpoint.CantusFirmusAsWritten.Keep(suppliedCf, treatment);
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"C12 fourth amendment: cantus firmus '{suppliedCf.ResourceNameId}' keeps its rhythm as written"
                    + (treatment is { } t ? $"; {shortNotes} note(s) shorter than a quaver: {t}" : "")
                    + $"; {keptCantus.Melody.TotalChronons / (double)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE:0.##} bar(s).");
                suppliedCf = keptCantus.Melody;
                cantusEmptyStretches = keptCantus.EmptyStretches;
            }
        }

        _auditInFlight = true;
        AuditButton.IsEnabled = false;
        try
        {
            await RunAuditAsync(agent, seed, suppliedCf, attributeStore, cantusEmptyStretches);
        }
        finally
        {
            _auditInFlight = false;
            AuditButton.IsEnabled = true;
        }
    }

    /// <summary>What <see cref="GatherAgent"/> learned about which of the window's live
    /// settings govern the run, for <see cref="WithLiveSettings"/>.</summary>
    private readonly record struct LiveDraft(bool TransientAgent, bool LiveStyleGoverns, string? LiveStyle);

    /// <summary>
    /// The agent this window would run, its style and its seed, as Audit has always read
    /// them (moved out of Audit unchanged, C126, so Apply to Span reads the same): the saved
    /// agent named in the name box, else the timeline as an unsaved agent; the style chosen;
    /// the seed. Each missing piece is added to <paramref name="missing"/> (C51); the agent is
    /// null only when one is.
    /// </summary>
    private CounterpointStyleAgentDefinition? GatherAgent(
        List<string> missing, out Zylafaun.Services.SeedResolution seedResolution, out LiveDraft live)
    {
        // The agent: the saved agent named in the name box (a loaded/saved agent
        // leaves its name there); else the current timeline as an unsaved,
        // transient agent so composing does not require a save first.
        string agentName = AgentNameBox.Text.Trim();
        CounterpointStyleAgentDefinition? agent = agentName.Length == 0
            ? null
            : _library.All.FirstOrDefault(a =>
                string.Equals(a.Name, agentName, StringComparison.OrdinalIgnoreCase));
        bool transientAgent = agent is null;

        // Ruling C51 (2026-08-16): the audit REFUSES to start until its
        // definition is adequate, and the refusal names EVERY missing piece in
        // one message. Before this, a click with no texture or no seed wrote
        // one Inspector line and returned — on screen nothing happened at all;
        // only the missing-style case (D69) spoke.

        if (agent is null)
        {
            var textureSection = TexturePanel.GetTextureSection();
            if (textureSection.Count == 0)
                missing.Add(agentName.Length == 0
                    ? "A texture. The texture timeline holds no texture units and "
                      + "no saved agent is named in the agent name box. Add at least "
                      + "one texture unit in the Auditing Textures bar, or load a saved agent."
                    : $"An agent. '{agentName}' names no saved agent, and the "
                      + "texture timeline holds no texture units to run instead. "
                      + "Correct the name, or add a texture unit in the Auditing Textures bar.");
            else
                agent = CounterpointStyleAgentDefinition.CreateNew(
                    "(unsaved agent)", textureSection);
        }

        // A style must be CHOSEN for an audit to run (ruling D69, 2026-07-31).
        // The style that deploys is the Style combo's selection (or, for a
        // saved agent whose style the user has not touched, the stored one).
        // Scrubbing the year wheel past a style's span blanks the combo, and
        // the audit used to fall back silently to the last remembered pick —
        // three of his auditions deployed styles he never chose that day.
        string? liveStyle = StyleLabel;
        bool liveStyleGoverns = transientAgent || _styleTouched;
        string? deployStyle = liveStyleGoverns ? liveStyle : agent?.StyleLabel;
        if (deployStyle is null)
            missing.Add("A style. Nothing is chosen in the Style combo. Open the "
                + "Idiom/Style bar and pick one. Scrubbing the year wheel past "
                + "the selected style's period clears the choice — the combo "
                + "lists the styles present at the year under the reticle.");

        // The seed box takes ANY text (user request 2026-07-11): a literal
        // whole number is used as-is; any other text is translated to a number
        // deterministically (SeedText — same phrase, same piece, forever).
        seedResolution = SeedText.Resolve(SeedBox.Text);
        if (seedResolution.IsEmpty)
            missing.Add("A seed. The Seed box is empty. Type a whole number, or "
                + "any text — text becomes a number deterministically, so the "
                + "same phrase names the same piece forever.");
        live = new LiveDraft(transientAgent, liveStyleGoverns, liveStyle);
        return agent;
    }

    /// <summary>
    /// The window's live settings laid over the agent by the override rules Audit has always
    /// used (moved out of Audit unchanged, C126): the style, the refinement drawer, the
    /// texture timeline, the realization manner, and the plan settings.
    /// </summary>
    private CounterpointStyleAgentDefinition WithLiveSettings(CounterpointStyleAgentDefinition agent, LiveDraft live)
    {
        bool transientAgent = live.TransientAgent;
        bool liveStyleGoverns = live.LiveStyleGoverns;
        string? liveStyle = live.LiveStyle;
        // The Idiom/Style selection applies by the live-override rule too
        // (2026-07-27): a transient agent always carries the drawer's current
        // style — before this, a transient audit deployed with NO style label,
        // so the florid styles never realized florid unsaved — and a saved
        // agent takes the live style only when the user changed it since load.
        if (liveStyleGoverns)
        {
            agent = agent with
            {
                BaseIdiomName = BaseIdiomCombo.SelectedItem as string ?? agent.BaseIdiomName,
                StyleLabel = liveStyle,
                StyleYear = (int)Math.Round(StyleTimeline.CurrentYear),
            };
        }

        // The style-refinement drawer applies live: a transient agent always
        // carries its values; a saved agent gets them only when the user has
        // touched the drawer since the last load (an untouched drawer either
        // mirrors the loaded agent already, or is stale display for an agent
        // named by hand — never override stored refinement with that).
        // Under a preset-bearing style the drawer stores as DEVIATIONS from
        // the style baseline (the same reading Save writes).
        if (transientAgent || RefinementPanel.Touched)
        {
            var stylePreset = StyleSettingsPresets.For(agent.StyleLabel, agent.StyleYear);
            agent = agent with
            {
                DissonanceMethodId = RefinementPanel.SelectedMethodId,
                IntervalTableId = RefinementPanel.SelectedIntervalTableId,
                RuleWeightValues = stylePreset is not null
                    ? RefinementPanel.DeviationsFrom(stylePreset.RuleWeightSettings)
                    : RefinementPanel.MergeInto(agent.ResolvedRuleWeightValues),
                UsesStylePresets = stylePreset is not null ? true : null,
            };
        }

        // The texture timeline applies by the SAME rule (2026-07-08 fix): before
        // this, composing with a named agent silently ignored every live texture
        // edit — the drone checkbox/octave/extent changes never deployed unless
        // the agent was re-saved first.
        if (agent.Name != "(unsaved agent)" && TexturePanel.Touched)
        {
            var liveSection = TexturePanel.GetTextureSection();
            if (liveSection.Count > 0)
            {
                agent = agent with { TextureSection = liveSection };
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    "Audit: the timeline (edited since load) overrides the saved agent's texture section.");
            }
        }

        // The realization manner (rulings C10-5/11) by the same override rule:
        // its own touched flag, so changing the manner never drags stale slider
        // values along and vice versa. A saved agent with no stored manner keeps
        // its null — the pre-C10 realization — until the user touches the
        // section. The per-voice species picks (C10-13) ride with the texture
        // section, under ITS override rule above.
        if (transientAgent || RefinementPanel.RealizationTouched)
        {
            agent = agent with
            {
                RealizationManner = RefinementPanel.SelectedRealizationMannerStored,
            };
        }

        // Ruling C67 (2026-08-26): the plan settings are part of the agent.
        // The drawer is the agent's live plan surface — loading an agent
        // seeded it from the stored values — so every Audit deploys the
        // drawer's current values attached to the agent, and the frozen agent
        // copy inside the Asset Testing record says which plan values made
        // that run.
        agent = agent with { PlanSettings = CapturePlanValues() };
        return agent;
    }

    /// <summary>
    /// Apply to Span from outside the window — the piano roll's cursor lane, Apply agent ▸
    /// Counterpoint agent (D480 second amendment, 2026-11-10): the same press as the button.
    /// </summary>
    /// <remarks>
    /// D212 sixth amendment (his words 2026-11-12: "agents shouldn't be applied from the
    /// agent. They're applied by right-clicking the span in the piano roll. The Agent Studio
    /// is for creating agents"): the Studio has no Apply to Span button and this method reads
    /// none of the window's controls. The agent, the seed and the melody asset that is the
    /// source of the soggetti come from the piano roll's Apply box
    /// (<see cref="Zylafaun.Views.Dialogs.ApplyCounterpointAgentDialog"/>). The code still
    /// stands in this class because amanuensis over a span shares the Audit's loop here; the
    /// main window runs it on a Studio it never shows when none is open.
    /// Ruling C172 (2026-12-05): the answer is what was generated into the score, or null
    /// when nothing was; the Apply box, kept open, reads it.
    /// </remarks>
    public async System.Threading.Tasks.Task<CounterpointAgentApplication.Outcome?> ApplyAgentOverSpanAsync(
        CounterpointStyleAgentDefinition savedAgent, long seed, MelodyAsset? soggettoAsset,
        IReadOnlyList<CounterpointAgentApplication.VoiceStaff>? voiceStaves = null,
        IReadOnlyList<ChordalBlockOpeningChoice>? blockOpeningsAnswered = null)

    /// <summary>
    /// Apply to Span (C126, his "please" to connecting the agent to the EditSpan,
    /// 2026-11-09): the agent this window holds, applied over the EditSpan marked in the
    /// piano roll's cursor lane (D480), writing its voices into the composition the roll shows
    /// — the AGENT-shaped request on the same deployment entry Audit uses. The score is read
    /// and written on this window's thread; the search runs on a worker (ISS-148). One attempt:
    /// a dead end or a stop writes nothing.
    /// </summary>
    {
        if (_auditInFlight)
        {
            Zylafaun.Views.Dialogs.MessageBoxLite.Show(
                "A counterpoint run is still working. Apply the agent again when it has finished.",
                "Apply agent", this,
                mode: Zylafaun.Views.Dialogs.MessageBoxLiteMode.Informational);
            return null;
        }

        var missing = new List<string>();
        var score = SpanScoreProvider?.Invoke();
        if (score is null)
            missing.Add("A composition. The agent writes into the composition open in the "
                + "piano roll, in Composition mode; none is open there, or the roll is in Asset mode.");
        var span = CounterpointAgentApplication.SpanOf(Zylafaun.Models.Spans.MarkedSpans.EditSpan, out string whySpan);
        if (span is null)
            missing.Add(whySpan);
        var agent = savedAgent;

        if (missing.Count > 0)
        {
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"Apply to Span refused: {missing.Count} missing piece(s).");
            Zylafaun.Views.Dialogs.MessageBoxLite.Show(
                "The agent cannot be applied yet. It still needs:\n\n— "
                + string.Join("\n\n— ", missing),
                "Counterpoint Agent Studio", this,
                mode: Zylafaun.Views.Dialogs.MessageBoxLiteMode.Informational);
            return null;
        }

        // C126 first amendment (his words 2026-11-10): one channel with notes in the span is
        // the melody; with several, the agent asks which is the melody. The others stand.
        // C126 second amendment (his "we want to be able to specify a melody asset to be used
        // as the source of soggetti, as an alternative"): a melody asset named in the Cantus
        // firmus row, with the Soggetto source not Cantus firmus, is the source of the
        // soggetti; then no channel of the span is the melody and none is asked for.
        bool sourceIsCantusFirmus = (agent.PlanInForce
                ?? Zylafaun.Services.Generators.Counterpoint.CounterpointPlanSettings.Values.PracticeDefault).SoggettoSource
            == Zylafaun.Services.Generators.Counterpoint.SoggettoSourceApproach.CantusFirmus;
        if (sourceIsCantusFirmus) soggettoAsset = null;     // ignored under Cantus firmus (C126 second amendment)
        // Ruling C168 (2026-12-04): under the writing technique By length pitch together the
        // melody standing in the span is the given melody and sounds; a melody asset named
        // in the Cantus firmus row is not read, so with several staves holding notes the
        // melody is asked for as under Cantus firmus.
        bool byLengthPitchTogether = (agent.PlanInForce
                ?? Zylafaun.Services.Generators.Counterpoint.CounterpointPlanSettings.Values.PracticeDefault).WritingTechnique
            == Zylafaun.Services.Generators.Counterpoint.WritingTechnique.ByLengthPitchTogether;
        if (byLengthPitchTogether) soggettoAsset = null;
        if (soggettoAsset is not null)
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"Apply to Span: soggetti from the melody asset '{soggettoAsset.ResourceNameId}'.");

        int? melodyChannel = null;
        // Ruling D560 (his "1", 2026-12-04): the staves he chose for the generated voices are
        // written over in the span, so none of them is the melody or asked about.
        var withNotes = CounterpointAgentApplication.ChannelsWithNotesIn(score!, span!.Value)
            .Where(c => voiceStaves is null || voiceStaves.All(v => v.Channel != c))
            .ToList();
        if (soggettoAsset is null && withNotes.Count > 1)
        {
            var names = withNotes
                .Select(c => score!.GetChannelMetadata(c)?.Name is { Length: > 0 } n ? n : $"Channel {c}")
                .ToList();
            var staffOrder = score!.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList();
            var labels = names
                .Select((n, i) => names.Count(m => m == n) > 1
                    ? $"{n} (staff {staffOrder.IndexOf(withNotes[i]) + 1} from the top)"
                    : n)
                .ToList();
            int pick = Zylafaun.Views.Dialogs.MessageBoxLite.ShowChoices(
                $"{withNotes.Count} channels have notes in the span. Which one is the melody? "
                + "The others are kept as they are, and the new voices are written against them.",
                "Counterpoint Agent Studio", this, labels, cancelButtonText: "Cancel");
            if (pick < 0 || pick >= withNotes.Count)
            {
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    "Apply to Span: the melody question was cancelled; nothing written.");
                return null;
            }
            melodyChannel = withNotes[pick];
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"Apply to Span: melody = {labels[pick]} (channel {melodyChannel}).");
        }

        bool captureAnnotations = new Zylafaun.Services.Settings.SharedSettingsStore()
            .Load().CaptureFullNoteAnnotations;
        // C43: the same time question Audit asks, without the new-seed choice — the span's
        // melody is given, so another seed is simply another press.
        var timeGovernor = new Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.SearchTimeGovernor(
            Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.SearchTimeGovernor.DefaultAllotment,
            elapsed =>
            {
                try
                {
                    int answer = Dispatcher.Invoke(() =>
                        Zylafaun.Views.Dialogs.MessageBoxLite.ShowChoices(
                            $"The counterpoint search has been working for "
                            + $"{(int)Math.Round(elapsed.TotalSeconds)} seconds without reaching an answer.",
                            "Counterpoint Agent Studio", this,
                            new[] { "Keep working" },
                            cancelButtonText: "Stop"));
                    return answer == 0;
                }
                catch (Exception)
                {
                    return false;
                }
            });

        var board = Blackboard ?? new InMemoryBlackboard();
        var prepared = PrepareOverAStylesMode(score!, () => CounterpointAgentApplication.Prepare(
            score!, span!.Value, agent, seed, melodyChannel, soggettoAsset, timeGovernor, captureAnnotations,
            voiceStaves, blockOpeningsAnswered, board));
        if (prepared is null) return null;
        if (prepared.Request is null)
        {
            Zylafaun.Views.Dialogs.MessageBoxLite.Show(
                "Nothing was written.\n\n" + prepared.Message,
                "Counterpoint Agent Studio", this,
                mode: Zylafaun.Views.Dialogs.MessageBoxLiteMode.Informational);
            return null;
        }

        var request = prepared.Request;
        _auditInFlight = true;
        AuditButton.IsEnabled = false;
        // Ruling C154 limitation (i), now reached from here too (C168): a deployment under By
        // length pitch together leaves the live plan record at the technique's own values;
        // the drawer's values are put back when this Apply ends, however it ends.
        var planBeforeApply = Zylafaun.Services.Generators.Counterpoint.CounterpointPlanSettings.Current;
        try
        {
            CounterpointAgentDeployment.DeploymentResult result;
            using (Zylafaun.Services.Infrastructure.LongRunningWork.Begin(
                $"Counterpoint agent {agent.Name}: writing over the span, seed {seed}"))
            {
                result = await System.Threading.Tasks.Task.Run(() =>
                    CounterpointAgentDeployment.Deploy(board, request));
            }

            // C126 fourth amendment (his words 2026-11-11): "when the agent finds no way
            // through against the sounding melody, it should open up a titleless dialog that
            // gives the option of working in amanuensis mode or trying seeds for X minutes,
            // where X is a text box." Amanuensis here writes what the search composed before
            // it stopped, for him to carry on by hand; the seed trial takes the seeds after
            // this one in order, each stopped when the minutes run out, and writes the first
            // that finds a way.
            bool incomplete = false;
            bool amanuensis = false;
            // Ruling C147: a seed he rejected for its last chord is offered the same seed
            // trial (there is no dead end to work on in amanuensis mode).
            while (!result.Success && (result.DeadEnd is not null || result.LastChordRejected))
            {
                bool rejected = result.DeadEnd is null;
                // Ruling C171 (2026-12-05, his "which is where we need to go next"): amanuensis
                // mode over a span is offered under By length pitch together too. (C168 had
                // left it out: its stops and its continuation had not been tried there.)
                bool offerAmanuensis = !rejected;
                var (choice, minutesText) = Zylafaun.Views.Dialogs.MessageBoxLite.ShowChoicesWithNumber(
                    rejected
                        ? $"Nothing was written from seed {seed}.\n\n{result.Message}"
                        : $"The agent found no way through with seed {seed}.\n\n{result.Message}",
                    this,
                    offerAmanuensis ? new[] { "Work in amanuensis mode" } : System.Array.Empty<string>(),
                    "Try other seeds for", "2", "minutes",
                    cancelButtonText: "Cancel");
                if (offerAmanuensis && choice == 0)
                {
                    amanuensis = true;
                    break;
                }
                if (choice != (offerAmanuensis ? 1 : 0)) break;
                if (!double.TryParse(minutesText.Trim(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.CurrentCulture, out double minutes)
                    || minutes <= 0 || minutes > 600)
                {
                    Zylafaun.Views.Dialogs.MessageBoxLite.Show(
                        $"'{minutesText.Trim()}' is not a number of minutes. Type a number above zero, such as 2 or 0.5.",
                        "Counterpoint Agent Studio", this,
                        mode: Zylafaun.Views.Dialogs.MessageBoxLiteMode.Informational);
                    continue;
                }
                // C126 tenth amendment (2026-11-13): the seeds are tried at the same time, one
                // search per processor core, each on a blackboard of its own; the first to
                // find a way is written.
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var limit = System.TimeSpan.FromMinutes(minutes);
                long firstSeed = seed;
                CounterpointAgentApplication.SeedTrial trial;
                using (var work = Zylafaun.Services.Infrastructure.LongRunningWork.Begin(
                    $"Counterpoint agent {agent.Name}: trying other seeds for {minutes:0.##} minute(s)"))
                {
                    trial = await System.Threading.Tasks.Task.Run(() =>
                        CounterpointAgentApplication.TryOtherSeeds(request, firstSeed, limit));
                }
                int tried = trial.SeedsStarted;
                seed = trial.Seed;
                if (trial.Result is not null) result = trial.Result;
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"Apply to Span: {tried} seed(s) tried after {firstSeed}, {trial.Workers} at a time, "
                    + $"in {clock.Elapsed.TotalSeconds:F0} s; "
                    + (result.Success ? $"seed {seed} found a way." : "none found a way."));
                if (!result.Success)
                {
                    Zylafaun.Views.Dialogs.MessageBoxLite.Show(
                        $"Nothing was written. {tried} more seed(s) were tried in {minutes:0.##} minute(s), "
                        + $"up to seed {seed}; none found a way through.",
                        "Counterpoint Agent Studio", this,
                        mode: Zylafaun.Views.Dialogs.MessageBoxLiteMode.Informational);
                    return null;
                }
            }
            if (amanuensis)
            {
                // C126 fifth amendment (his "Implement and connect them", 2026-11-11): the
                // Audit's amanuensis over the span. His score comes back to the roll when
                // the work ends, however it ends.
                try
                {
                    (result, incomplete, seed) = await RunSpanAmanuensisAsync(
                        score!, span.Value, agent, seed, request, prepared, board, result);
                }
                finally
                {
                    ScoreRestoreRequested?.Invoke(this, score!);
                }
            }
            else if (!result.Success && (result.DeadEnd is not null || result.LastChordRejected))
            {
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"Apply to Span (seed {seed}): the {(result.DeadEnd is null ? "rejected seed's" : "dead-end")} choice was cancelled; nothing written.");
                return null;
            }

            // His report 2026-12-05 ("undo does not work to remove the agent application's
            // changes to the score"): the write is one step of the roll's undo history. After
            // an undo or a redo the roll is drawn again as it is after the write itself.
            var writtenScore = score!;
            var outcome = CounterpointAgentApplication.PlaceRecorded(
                writtenScore, span.Value, prepared, result, incomplete,
                $"Apply the counterpoint agent '{agent.Name}' over the span (seed {seed})",
                () => ScoreWrittenOverSpan?.Invoke(this, writtenScore));
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"Apply to Span (seed {seed}{(incomplete ? ", amanuensis: the music before the dead end" : "")}): "
                + $"{(outcome.Success ? "" : "nothing written — ")}{outcome.Message}");
            if (outcome.Success)
            {
                ScoreWrittenOverSpan?.Invoke(this, score!);
                var names = (outcome.ChannelsWritten ?? Array.Empty<int>())
                    .Select(c => score!.GetChannelMetadata(c)?.Name ?? $"Channel {c}");
                Zylafaun.Views.Dialogs.MessageBoxLite.Show(
                    (incomplete
                        ? $"Amanuensis mode: the agent wrote what it had composed before it stopped, "
                          + $"{outcome.ChannelsWritten?.Count ?? 0} voice(s), "
                        : $"The agent wrote {outcome.ChannelsWritten?.Count ?? 0} voice(s) over the span, ")
                    + $"seed {seed}, "
                    + (prepared.VoiceStaves is null ? "into new channels: " : "into the staves chosen for them: ")
                    + $"{string.Join(", ", names)}.",
                    "Counterpoint Agent Studio", this,
                    mode: Zylafaun.Views.Dialogs.MessageBoxLiteMode.Informational);
                // C172: music that went through amanuensis mode may hold notes he changed or
                // entered; the Apply box, kept open, never takes it out without asking.
                if (amanuensis && outcome.Recorded is { } recorded) recorded.HoldsHandWork = true;
                // C172: his choices at the phrases opened in long even notes go back to the
                // box, which hands them in again at its next Apply.
                return outcome with { BlockOpeningAnswers = prepared.BlockOpeningAnswers };
            }
            Zylafaun.Views.Dialogs.MessageBoxLite.Show(
                $"Nothing was written (seed {seed}).\n\n{outcome.Message}",
                "Counterpoint Agent Studio", this,
                mode: Zylafaun.Views.Dialogs.MessageBoxLiteMode.Informational);
            return null;
        }
        finally
        {
            if (byLengthPitchTogether)
                Zylafaun.Services.Generators.Counterpoint.CounterpointPlanSettings.Current = planBeforeApply;
            _auditInFlight = false;
            AuditButton.IsEnabled = true;
        }
    }

    /// <summary>
    /// The box shown when a style's mode stands in the way of the sections' (D592 third amendment,
    /// his "yes, add that button", 2026-12-29): true for "Let the sections give the mode", false for
    /// Cancel and for any other way of closing the box. Tests put their own answer here.
    /// </summary>
    internal static Func<StyleModeCollision, Window?, bool> AskAboutAStylesMode { get; set; } = (collision, owner)
        => Zylafaun.Views.Dialogs.MessageBoxLite.ShowChoices(collision.Question, "Counterpoint Agent Studio", owner,
            new[] { StyleModeCollision.LetTheSectionsText }) == 0;

    /// <summary>
    /// What <paramref name="prepare"/> gives; where a style's mode is why nothing can be written, the
    /// composer is asked, and once they let the sections give the mode it is prepared again. Null
    /// when they cancel: nothing is changed.
    /// </summary>
    internal CounterpointAgentApplication.Preparation? PrepareOverAStylesMode(
        Composition score, Func<CounterpointAgentApplication.Preparation> prepare)
    {
        var prepared = prepare();
        if (prepared.StyleModeCollision is not { } collision) return prepared;
        if (!AskAboutAStylesMode(collision, this))
        {
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"Apply to Span: {collision.Says} Cancelled; nothing written.");
            return null;
        }
        collision.LetTheSectionsGiveTheMode(score, () => StylesModeChanged?.Invoke(this, score));
        TraceLogger.LogInspectorEvent("CounterpointAgents",
            $"Apply to Span: the sections give the mode; {string.Join(" and ", collision.Modes)} of the style stands where they give none.");
        StylesModeChanged?.Invoke(this, score);
        return prepare();
    }

    /// <summary>
    /// The deployment loop and result delivery behind the Audit button. Each
    /// attempt runs on a worker thread (ISS-148) so the window keeps painting
    /// and taking input for the length of the solve instead of standing
    /// unresponsive; everything between and after the attempts — the dead-end
    /// choice dialog, the retry seed write, the retained snapshot, the Asset
    /// Testing record, the piano-roll load — resumes on the window's thread
    /// after each await. The caller read every control before the first
    /// attempt, so the run never touches a control from the worker.
    /// </summary>
    /// <summary>Ruling C123 (2026-11-07): what the next attempt keeps after he
    /// accepts a change to the given line at a dead end — the music the dead end
    /// showed, the changed note's start (the search backs up one bar before it),
    /// and the relief step the run had reached. Null when the dead end carried no
    /// music to keep; the next attempt then writes the whole piece.</summary>
    /// <summary>Ruling C124 (2026-11-08): the continuation after a change — the
    /// kept music, the first changed note's start, and the stretch to write before
    /// the next stop (the changed bar and two more). Null when nothing can be kept;
    /// the next attempt then writes from the start, still stopping after the stretch.</summary>
    private static Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.ContinueAfterChange ContinueFrom(
        IReadOnlyList<Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.KeptVoice?>? keptVoices,
        long changedNoteStart, bool seamPlansDropped, long approvedUntil, HandChanges hand)
        => new(keptVoices is { Count: > 0 } kept && kept.Any(v => v is not null)
                ? kept
                : System.Array.Empty<Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.KeptVoice?>(),
            changedNoteStart, seamPlansDropped,
            PreviewBars: StretchBarsAfterChange, BackUp: true, ApprovedUntilChronons: approvedUntil,
            UserNotes: hand.Notes);

    /// <summary>C124: reads every change he made in the score — the cantus's tones (in
    /// Cantus Firmus mode, where the cantus is his given line) and the composed voices'
    /// notes — into <paramref name="accepted"/> and <paramref name="hand"/>. Returns a
    /// description and the earliest changed start; null when nothing was changed.</summary>
    private static (string Description, long Earliest)? ReadHandChanges(
        CounterpointAgentDeployment.DeploymentResult result, string stuckVoiceName,
        List<Zylafaun.Services.Generators.Counterpoint.CantusToneSuggestion> accepted, HandChanges hand)
    {
        bool cantusGiven = Zylafaun.Services.Generators.Counterpoint.CounterpointPlanSettings.Current.SoggettoSource
            == Zylafaun.Services.Generators.Counterpoint.SoggettoSourceApproach.CantusFirmus;
        var cantusEdits = cantusGiven
            ? ReadCantusEdits(result, stuckVoiceName)
            : System.Array.Empty<Zylafaun.Services.Generators.Counterpoint.CantusToneSuggestion>();
        var (voiceLines, voiceEarliest) = hand.Take(result);
        if (cantusEdits.Count == 0 && voiceLines.Count == 0) return null;
        accepted.AddRange(cantusEdits);
        long earliest = cantusEdits.Select(e => e.StartChronons)
            .Concat(voiceEarliest is long v ? new[] { v } : System.Array.Empty<long>()).Min();
        string description = string.Join("; ",
            cantusEdits.Select(e => $"cantus note {e.NoteNumber} {e.FromPitch}→{e.ToPitch}").Concat(voiceLines));
        return (description, earliest);
    }

    /// <summary>C124 fourth amendment: the style the agent writes in, as the pane names
    /// it — "Palestrina 1580".</summary>
    private static string StyleNameOf(CounterpointStyleAgentDefinition agent)
        => string.IsNullOrWhiteSpace(agent.StyleLabel) ? "the agent's style"
            : agent.StyleYear is int year ? $"{agent.StyleLabel} {year}" : agent.StyleLabel!;

    /// <summary>C124: how many bars past the changed note's bar a stretch writes
    /// before it stops for approval (his "a measure or two beyond").</summary>
    private const int StretchBarsAfterChange = 2;

    /// <summary>The engine's voice names to the staves they stand on in the score,
    /// so the advisor pane names what he sees (Soprano, Alto, …; the cantus as
    /// "Alto, the cantus").</summary>
    private static Dictionary<string, string> StaffNamesOf(CounterpointAgentDeployment.DeploymentResult result)
    {
        var staffNames = new Dictionary<string, string>(StringComparer.Ordinal);
        if (result.Assembled is not { } assembled || result.Piece is not { } piece) return staffNames;
        var comp = assembled.Composition;
        for (int i = 0; i < piece.Voices.Count && i < assembled.VoiceChannelIndices.Count; i++)
            if (comp.GetChannelMetadata(assembled.VoiceChannelIndices[i])?.Name is { Length: > 0 } staff)
                staffNames[piece.Voices[i].Name] = staff;
        if (assembled.CfChannelIndex >= 0
            && comp.GetChannelMetadata(assembled.CfChannelIndex)?.Name is { Length: > 0 } cfStaff)
        {
            staffNames.TryAdd("Cantus", $"{cfStaff}, the cantus");
            staffNames.TryAdd("Cantus voice", $"{cfStaff}, the cantus");
        }
        return staffNames;
    }

    /// <summary>Puts the result's piece in the piano roll (view-only) and the stop in
    /// the Notation tab, and waits for his choice there. NotShown when no tab can
    /// show it; the caller then falls back to its dialog.</summary>
    private async System.Threading.Tasks.Task<Zylafaun.Views.Controls.HotSpotChoice> ShowStopInNotationAsync(
        CounterpointAgentDeployment.DeploymentResult result, Zylafaun.Views.Controls.HotSpotStop stop)
    {
        if (HotSpotStopRequested is null || result.Assembled is null || result.Piece is null)
            return Zylafaun.Views.Controls.HotSpotChoice.NotShown;
        PieceComposed?.Invoke(this, new Inspector.FirstCompositionResult(
            result.Assembled.Composition, result.Piece.StructureTree, ViewOnly: true));
        HotSpotStopRequested.Invoke(this, stop);
        return await stop.Choice;
    }

    /// <summary>
    /// C126 fifth amendment (2026-11-11, his "Implement and connect them"): the Audit's
    /// amanuensis (C124) over a span. From the dead end on, the working piece stands in the
    /// piano roll and the Notation, the material standing in the span shown with it; he
    /// changes notes of the new voices there and continues, the search backs up a bar before
    /// his first change and writes a stretch (the changed bar and two more), stops for his
    /// approval, and goes on from what he approved until the span is written. The standing
    /// notes are HIS to change there too (C126 sixth amendment: the system never changes
    /// them, he may): his changes are carried into his score and heard by the search. Returns the last result, whether it is
    /// unfinished, and the seed it was written with.
    /// </summary>
    private async System.Threading.Tasks.Task<(CounterpointAgentDeployment.DeploymentResult Result, bool Incomplete, long Seed)>
        RunSpanAmanuensisAsync(
            Composition score, ChrononSpan span,
            CounterpointStyleAgentDefinition agent, long seed, CounterpointRequest request,
            CounterpointAgentApplication.Preparation prepared, InMemoryBlackboard board,
            CounterpointAgentDeployment.DeploymentResult result)
    {
        const long WholeNote = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        long approvedUntil = 0;
        long? lastChangeStart = null;
        var hand = new HandChanges();
        var given = new List<Zylafaun.Services.Generators.Counterpoint.CantusToneSuggestion>();
        // Ruling C171 (2026-12-05): under By length pitch together the melody standing in the
        // span always sounds as the given line (C168), whatever the agent's Soggetto source, so
        // his changes to its tones on the working piece are read there too. They are taken
        // into the request's own melody (the plan and the soggetti are cut from it again), not
        // sent as given-tone changes, which number the notes as the first technique reads them.
        bool byLengthPitchTogether = (agent.PlanInForce ?? Zylafaun.Services.Generators.Counterpoint.CounterpointPlanSettings.Values.PracticeDefault).WritingTechnique
            == Zylafaun.Services.Generators.Counterpoint.WritingTechnique.ByLengthPitchTogether;
        bool cantusGiven = byLengthPitchTogether
            || (agent.PlanInForce ?? Zylafaun.Services.Generators.Counterpoint.CounterpointPlanSettings.Values.PracticeDefault).SoggettoSource
                == Zylafaun.Services.Generators.Counterpoint.SoggettoSourceApproach.CantusFirmus;
        void TakeMelodyChange(Zylafaun.Services.Generators.Counterpoint.CantusToneSuggestion change)
        {
            if (!byLengthPitchTogether) { given.Add(change); return; }
            prepared = CounterpointAgentApplication.WithMelodyChange(prepared, change);
            request = request with { GivenMelody = prepared.Request!.GivenMelody };
        }

        async System.Threading.Tasks.Task<CounterpointAgentDeployment.DeploymentResult> DeployAgain(
            Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.ContinueAfterChange? keep)
        {
            var again = request with
            {
                Seed = seed,
                ContinueAfterChange = keep,
                GivenToneChanges = given.Count > 0 ? given.ToArray() : null,
                TimeGovernor = new Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.SearchTimeGovernor(
                    Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.SearchTimeGovernor.DefaultAllotment,
                    elapsed =>
                    {
                        try
                        {
                            return Dispatcher.Invoke(() =>
                                Zylafaun.Views.Dialogs.MessageBoxLite.ShowChoices(
                                    $"The counterpoint search has been working for "
                                    + $"{(int)Math.Round(elapsed.TotalSeconds)} seconds without reaching an answer.",
                                    "Counterpoint Agent Studio", this,
                                    new[] { "Keep working" }, cancelButtonText: "Stop")) == 0;
                        }
                        catch (Exception) { return false; }
                    }),
            };
            using (Zylafaun.Services.Infrastructure.LongRunningWork.Begin(
                $"Counterpoint agent {agent.Name}: amanuensis over the span, seed {seed}"))
            {
                return await System.Threading.Tasks.Task.Run(() =>
                    CounterpointAgentDeployment.Deploy(board, again));
            }
        }

        void NewSeed()
        {
            seed++;
            approvedUntil = 0; lastChangeStart = null; hand.Clear();
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"Amanuensis over the span: retrying '{agent.Name}' at seed {seed}.");
        }

        while (true)
        {
            // Ruling C147: a new seed's piece he rejected for its last chord gives way to
            // the next seed, as his "new seed" does.
            if (result.LastChordRejected)
            {
                NewSeed();
                result = await DeployAgain(null);
                continue;
            }
            bool whole = result.Success && result.Piece is not null && result.WrittenUntilChronons is null;
            if (whole) return (result, false, seed);
            if (result.Assembled is null || result.Piece is null
                || (!result.Success && result.DeadEnd is null))
                return (result, true, seed);
            if (result.DeadEnd is { Cause: Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.DeadEndCause.TimeAllotmentDeclined })
                return (result, true, seed);

            CounterpointAgentApplication.ShowStandingMaterialIn(result.Assembled, prepared);
            long? writtenUntil = result.Success ? result.WrittenUntilChronons : null;
            var dead = result.DeadEnd;
            // A change to the melody sounding as the cantus is SUGGESTED, never made: it is
            // his when he accepts it (C118; C126 sixth amendment).
            var suggestion = cantusGiven && writtenUntil is null ? result.GivenToneSuggestion : null;
            var stop = new Zylafaun.Views.Controls.HotSpotStop(result.Assembled.Composition,
                writtenUntil is null ? dead?.HotSpot : null, suggestion, seed, seed + 1, agent.Name)
            {
                StaffNames = StaffNamesOf(result),
                PreviewUntilChronons = writtenUntil,
                ChangedNoteStart = writtenUntil is null ? null : lastChangeStart,
                UserNoteVerdicts = result.Piece.UserNoteVerdicts,
                StyleName = StyleNameOf(agent),
            };
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                writtenUntil is long w0
                    ? $"Amanuensis over the span (seed {seed}): written to the end of bar {w0 / WholeNote} of the span; waiting for his approval in the Notation."
                    : $"Amanuensis over the span (seed {seed}): the dead end shown in the Notation ({dead?.VoiceName}, {dead?.Cause}).");
            var answer = await ShowStopInNotationAsync(result, stop);
            if (answer == Zylafaun.Views.Controls.HotSpotChoice.NotShown)
            {
                Zylafaun.Views.Dialogs.MessageBoxLite.Show(
                    "The Notation could not show the stop, so amanuensis mode cannot go on. "
                    + "The music composed so far is written into the score.",
                    "Counterpoint Agent Studio", this,
                    mode: Zylafaun.Views.Dialogs.MessageBoxLiteMode.Informational);
                return (result, true, seed);
            }
            if (answer == Zylafaun.Views.Controls.HotSpotChoice.NewSeed)
            {
                NewSeed();
                result = await DeployAgain(null);
                continue;
            }
            if (answer is Zylafaun.Views.Controls.HotSpotChoice.Approve
                or Zylafaun.Views.Controls.HotSpotChoice.ContinueWithEdits
                or Zylafaun.Views.Controls.HotSpotChoice.AcceptSuggestion)
            {
                // C126 sixth amendment (his "The user should be free to change the notes of a
                // composition being created anywhere … the system could not change them"): his
                // changes to the standing notes and to the melody sounding as the cantus are
                // read too, carried into his score, and heard by the search from now on.
                var (lines, earliest) = hand.Take(result);
                void Earlier(long start) => earliest = earliest is long e0 ? Math.Min(e0, start) : start;
                if (answer == Zylafaun.Views.Controls.HotSpotChoice.AcceptSuggestion && suggestion is not null)
                {
                    TakeMelodyChange(suggestion);
                    if (prepared.MelodyChannel is int mc0)
                        CounterpointAgentApplication.CarryMelodyChange(score, span, mc0, suggestion);
                    Earlier(suggestion.StartChronons);
                    lines.Add($"suggested change accepted: melody note {suggestion.NoteNumber} {suggestion.FromPitch}→{suggestion.ToPitch}");
                }
                if (cantusGiven)
                    foreach (var edit in ReadCantusEdits(result, dead?.VoiceName ?? ""))
                    {
                        TakeMelodyChange(edit);
                        if (prepared.MelodyChannel is int mc1)
                            CounterpointAgentApplication.CarryMelodyChange(score, span, mc1, edit);
                        Earlier(edit.StartChronons);
                        lines.Add($"melody note {edit.NoteNumber} {edit.FromPitch}→{edit.ToPitch}");
                    }
                try
                {
                    var (after, standingEarliest, standingLines) =
                        CounterpointAgentApplication.TakeStandingEdits(score, span, result.Assembled, prepared);
                    if (standingEarliest is long se)
                    {
                        prepared = after;
                        request = request with { StandingMaterial = after.Request!.StandingMaterial };
                        Earlier(se);
                        lines.AddRange(standingLines);
                    }
                }
                catch (InvalidOperationException ex)
                {
                    Zylafaun.Views.Dialogs.MessageBoxLite.Show(ex.Message, "Counterpoint Agent Studio", this,
                        mode: Zylafaun.Views.Dialogs.MessageBoxLiteMode.Informational);
                }
                var kept = writtenUntil is null ? dead?.KeptVoices : result.KeptVoices;
                bool seamsDropped = writtenUntil is null ? dead?.SeamPlansDropped ?? false : result.SeamPlansDropped;
                if (earliest is long first)
                {
                    if (first < approvedUntil) approvedUntil = 0;
                    lastChangeStart = first;
                    TraceLogger.LogInspectorEvent("CounterpointAgents",
                        $"Amanuensis over the span: his change(s): {string.Join("; ", lines)}; seed {seed} continues "
                        + "from the bar before the first and stops after the stretch for his approval.");
                    result = await DeployAgain(ContinueFrom(kept, first, seamsDropped, approvedUntil, hand));
                    continue;
                }
                if (writtenUntil is not long until
                    || answer == Zylafaun.Views.Controls.HotSpotChoice.ContinueWithEdits)
                {
                    Zylafaun.Views.Dialogs.MessageBoxLite.ShowChoices(
                        "No note has been changed on any staff. Change a note (in the "
                        + "Notation or in the piano roll), then press the button again.",
                        "Counterpoint Agent Studio", this, new[] { "OK" });
                    continue;
                }
                approvedUntil = until;
                bool anyKept = kept is { Count: > 0 } k && k.Any(v => v is not null);
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"Amanuensis over the span: he approved the music to the end of bar {until / WholeNote} of the span; "
                    + (anyKept ? "the search goes on from there." : "nothing could be kept, so the span is composed again."));
                result = await DeployAgain(anyKept || hand.Notes is not null
                    ? new(anyKept ? kept! : System.Array.Empty<Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.KeptVoice?>(),
                        until, seamsDropped,
                        PreviewBars: 0, BackUp: false, ApprovedUntilChronons: until, UserNotes: hand.Notes)
                    : null);
                continue;
            }
            // Stop, or the Notation closed on it: the music as the search last left it.
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"Amanuensis over the span: stopped at his word (seed {seed}).");
            return (result, true, seed);
        }
    }

    /// <summary>C124: his own changes to the cantus staff, read back from the score
    /// as it stands; empty when he changed nothing there.</summary>
    private static IReadOnlyList<Zylafaun.Services.Generators.Counterpoint.CantusToneSuggestion> ReadCantusEdits(
        CounterpointAgentDeployment.DeploymentResult result, string stuckVoiceName)
        => result.Assembled is { } assembled && result.Piece is { } piece
            ? GivenLineEdits.Read(assembled, piece.CantusFirmus, stuckVoiceName)
            : System.Array.Empty<Zylafaun.Services.Generators.Counterpoint.CantusToneSuggestion>();


    private async System.Threading.Tasks.Task RunAuditAsync(
        CounterpointStyleAgentDefinition agent, long seed, MelodyAsset? suppliedCf,
        Zylafaun.Models.Attributes.SharedAttributeStore? attributeStore,
        IReadOnlyList<(long Start, long End)>? cantusEmptyStretches = null)
    {
        int loadsAtStart = _loads;
        var board = Blackboard ?? new InMemoryBlackboard();
        board.BeginAttributePass(attributeStore ?? new Zylafaun.Models.Attributes.SharedAttributeStore());
        // Ruling C50: the full-record capture switch, read once before the
        // first attempt like every other control-state fact (ISS-148).
        bool captureAnnotations = new Zylafaun.Services.Settings.SharedSettingsStore()
            .Load().CaptureFullNoteAnnotations;
        CounterpointAgentDeployment.DeploymentResult result;
        // ISS-141 Phase 2 (his decision 2026-08-08: the restart path only —
        // true mid-search resume is deferred, see RULINGS.md C30's Phase 2
        // note): a dead end is now an ACTIONABLE choice rather than a passive
        // notice he had to act on elsewhere. Each retry is a full, ordinary
        // deploy at seed + 1 — a deterministic, reported next attempt, not a
        // silent one; A4 still holds for it like any other seed.
        // C118: the changes to the given line he has accepted at this seed's dead
        // ends; emptied whenever the seed changes.
        var acceptedGivenChanges = new List<Zylafaun.Services.Generators.Counterpoint.CantusToneSuggestion>();
        // Ruling C123 (2026-11-07, his "back up a measure or two, but I don't want to
        // have to restart the whole process"): after an accepted change, the music
        // the dead end showed is kept, and the next attempt backs up one bar before
        // the changed note and works from there. Cleared whenever the seed changes.
        Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.ContinueAfterChange? continueAfterChange = null;
        // Ruling C124 (2026-11-08, the amanuensis writes in stretches): the start of
        // the music he has not approved yet (0 = none approved), and the start of
        // the last change he made, for the stretch pane's wording. Both cleared
        // with the seed.
        long approvedUntil = 0;
        long? lastChangeStart = null;
        // C124 first amendment: the notes he set by hand in the composed voices
        // (free slot → note start → pitch), fixed for the rest of this seed's run.
        var hand = new HandChanges();
        const long WholeNote = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        while (true)
        {
            // Every attempted seed is remembered (C40): the next commissioning
            // click advances past whatever this run last tried, whether it
            // solved, dead-ended, or was stopped.
            _lastAuditedSeed = seed;
            // Ruling C43: the run's time allotment. Each attempt gets a fresh
            // clock (the user answered a dialog between attempts, so carrying
            // elapsed time across would charge his reading time to the search).
            // The ask runs on the worker; the dialog is marshaled to this
            // window's thread, which is free to show it (the solve owns the
            // worker). A window torn down mid-ask counts as "stop".
            // C43 second amendment (2026-11-05, his "both those would be good"):
            // the time question also offers the next seed. Choosing it stops
            // this attempt like "Stop" does, and the loop below then retries at
            // seed + 1 instead of ending the audit.
            bool newSeedChosenAtTimeQuestion = false;
            bool amanuensisChosenAtTimeQuestion = false;
            long seedAtAsk = seed;
            var timeGovernor = new Zylafaun.Services.Generators.Counterpoint
                .JointVoiceSearch.SearchTimeGovernor(
                Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
                    .SearchTimeGovernor.DefaultAllotment,
                elapsed =>
                {
                    try
                    {
                        int answer = Dispatcher.Invoke(() =>
                            Zylafaun.Views.Dialogs.MessageBoxLite.ShowChoices(
                                $"The counterpoint search has been working for "
                                + $"{(int)System.Math.Round(elapsed.TotalSeconds)} seconds "
                                + "without reaching an answer.",
                                "Counterpoint Agent Studio", this,
                                new[] { "Keep working", $"Try a new seed ({seedAtAsk + 1})", "Work in amanuensis mode" },
                                cancelButtonText: "Stop"));
                        if (answer == 1) newSeedChosenAtTimeQuestion = true;
                        // C43 third amendment (2026-11-13, his "Shouldn't it give me the
                        // option of opening it up in amanuenses mode?"): the search stops
                        // here and what it has written goes to the Notation's advisor, as
                        // at a dead end.
                        if (answer == 2) amanuensisChosenAtTimeQuestion = true;
                        return answer == 0;
                    }
                    catch (System.Exception)
                    {
                        return false;
                    }
                });
            // D430 first amendment: the attempt shows in the box at the main window's
            // corner for as long as it runs, one entry per attempt (seed).
            // The hot-spot advisor (RULINGS C118, 2026-11-06, his ruling: a change to
            // the given line is a suggestion put to the user, never an act): no
            // handler asks during the search; a suggested change comes back WITH
            // the dead end and is put to him after the run, in the Notation tab's
            // advisor pane (or the dialog below when the tab cannot show it). The
            // changes he has accepted for this seed ride into the run.
            var changesForRun = acceptedGivenChanges.ToArray();
            var continueForRun = continueAfterChange;
            continueAfterChange = null;
            using (Zylafaun.Services.Infrastructure.LongRunningWork.Begin(
                $"Counterpoint agent {agent.Name}: composing, seed {seed}"))
            {
                // Ruling C126 (2026-11-09): the Audit builds the TEST-shaped request — the
                // seed, the melody picked in the store or none, and the chant generator to
                // commission one in the requested mode (D221 first amendment; D473 second
                // amendment: the whole mode request is the agent's to send while testing —
                // none is named yet, so the default modal home stands). The score builds the
                // agent-shaped request for the same entry; the engine never learns which.
                var request = new CounterpointRequest(
                    agent, seed,
                    GivenMelody: suppliedCf,
                    Commissioner: new GregorianCantusFirmusCommissioner(),
                    TimeGovernor: timeGovernor,
                    CaptureAnnotations: captureAnnotations,
                    GivenToneChanges: changesForRun,
                    ContinueAfterChange: continueForRun);
                // Ruling C154: the ByLengthPitchTogether technique deploys the agent with plan
                // values of its own (the melody a source of soggetti, the voices resting
                // until they enter), and a deployment leaves the live plan record at the
                // deployed agent's values. The drawer's own values are put back after
                // it, so an Audit under ByRhythmFigureFirst that follows composes as before.
                var planBeforeAudit = Zylafaun.Services.Generators.Counterpoint.CounterpointPlanSettings.Current;
                result = await System.Threading.Tasks.Task.Run(() =>
                    CounterpointAgentDeployment.Deploy(board, request));
                if (ByLengthPitchTogetherWriting.IsAskedFor(request) || agent.AddedVoicesFollowTheStylesRule)
                    Zylafaun.Services.Generators.Counterpoint.CounterpointPlanSettings.Current = planBeforeAudit;
            }
            // C12 fourth amendment: the time of the removed short notes he chose to fill
            // himself stands in the cantus staff as undefined time (artifacts).
            if (result.Assembled is not null && cantusEmptyStretches is { Count: > 0 })
                PieceAssembler.MarkEmptyStretches(
                    result.Assembled.Composition, result.Assembled.CfChannelIndex, cantusEmptyStretches);

            if (result.Success && result.Assembled is not null && result.Piece is not null)
            {
                // Ruling C124: a STRETCH written after a change stops here — the piece
                // so far goes into the Notation tab with the last written bar marked,
                // and the Audit waits for his approval before the search goes on.
                if (result.WrittenUntilChronons is long writtenUntil)
                {
                    bool goOn = false, ended = false;
                    while (true)
                    {
                        var stop = new Zylafaun.Views.Controls.HotSpotStop(result.Assembled.Composition,
                            null, null, seed, seed + 1, agent.Name)
                        {
                            StaffNames = StaffNamesOf(result),
                            PreviewUntilChronons = writtenUntil,
                            ChangedNoteStart = lastChangeStart,
                            // C124 fourth amendment: his notes judged by the style.
                            UserNoteVerdicts = result.Piece.UserNoteVerdicts,
                            StyleName = StyleNameOf(agent),
                        };
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"C124 stretch (seed {seed}): written to the end of bar {writtenUntil / WholeNote}; "
                            + "waiting for his approval in the Notation tab.");
                        var answer = await ShowStopInNotationAsync(result, stop);
                        if (answer == Zylafaun.Views.Controls.HotSpotChoice.NotShown)
                        {
                            int fallback = Zylafaun.Views.Dialogs.MessageBoxLite.ShowChoices(
                                $"The search wrote to the end of bar {writtenUntil / WholeNote} after your change "
                                + "and stopped for your approval.",
                                "Counterpoint Agent Studio", this,
                                new[] { "Approve and continue", $"Try a new seed ({seed + 1})" },
                                cancelButtonText: "Stop");
                            answer = fallback == 0 ? Zylafaun.Views.Controls.HotSpotChoice.Approve
                                : fallback == 1 ? Zylafaun.Views.Controls.HotSpotChoice.NewSeed
                                : Zylafaun.Views.Controls.HotSpotChoice.Stop;
                        }
                        if (answer is Zylafaun.Views.Controls.HotSpotChoice.Approve
                            or Zylafaun.Views.Controls.HotSpotChoice.ContinueWithEdits)
                        {
                            // C124 second amendment: either button reads what he changed in
                            // the score first; a change is never lost because Approve was
                            // pressed instead (the session's choice, named in the ruling).
                            var changed = ReadHandChanges(result, "", acceptedGivenChanges, hand);
                            if (changed is { } c)
                            {
                                if (c.Earliest < approvedUntil) approvedUntil = 0;
                                lastChangeStart = c.Earliest;
                                continueAfterChange = ContinueFrom(result.KeptVoices, c.Earliest, result.SeamPlansDropped, approvedUntil, hand);
                                TraceLogger.LogInspectorEvent("CounterpointAgents",
                                    $"C124: his own change(s) at the stretch: {c.Description}"
                                    + $"; seed {seed} continues from the bar before the first and stops again after the stretch.");
                                goOn = true;
                                break;
                            }
                            if (answer == Zylafaun.Views.Controls.HotSpotChoice.ContinueWithEdits)
                            {
                                Zylafaun.Views.Dialogs.MessageBoxLite.ShowChoices(
                                    "No note has been changed in the score. Change a note on any staff (in the "
                                    + "Notation or in the piano roll), then press the button again.",
                                    "Counterpoint Agent Studio", this, new[] { "OK" });
                                continue;
                            }
                            approvedUntil = writtenUntil;
                            bool anyKept = result.KeptVoices is { Count: > 0 } kept && kept.Any(v => v is not null);
                            continueAfterChange = anyKept || hand.Notes is not null
                                ? new(anyKept ? result.KeptVoices! : System.Array.Empty<Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.KeptVoice?>(),
                                    writtenUntil, result.SeamPlansDropped,
                                    PreviewBars: 0, BackUp: false, ApprovedUntilChronons: writtenUntil, UserNotes: hand.Notes)
                                : null;
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"C124: he approved the music to the end of bar {writtenUntil / WholeNote}; "
                                + (anyKept
                                    ? $"seed {seed} continues from bar {writtenUntil / WholeNote + 1}, the music before it fixed."
                                    : $"nothing could be kept, so seed {seed} is composed again from the start."));
                            goOn = true;
                            break;
                        }
                        if (answer == Zylafaun.Views.Controls.HotSpotChoice.NewSeed)
                        {
                            seed++;
                            acceptedGivenChanges.Clear(); approvedUntil = 0; lastChangeStart = null; hand.Clear();
                            SeedBox.Text = seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
                            TraceLogger.LogInspectorEvent("CounterpointAgents",
                                $"Stretch: retrying '{agent.Name}' at seed {seed}.");
                            goOn = true;
                            break;
                        }
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"C124: stopped at his word after bar {writtenUntil / WholeNote} (seed {seed}); "
                            + "the unfinished piece stands in the piano roll (view-only).");
                        CompositionAttributePass.Report(attributeStore);
                        ended = true;
                        break;
                    }
                    if (goOn) continue;
                    if (ended) return;
                }
                CompositionAttributePass.Report(attributeStore);
                // His order 2026-11-07: a SUCCESSFUL Audit lights the save button
                // (a dead end or a stopped run does not).
                SetSavePending(true);
                RememberFinishedAudit(seed, loadsAtStart);
                break;
            }

            // Ruling C147: he rejected the seed for its last chord; the Audit goes on with
            // the next seed, as at the time question's "new seed".
            if (result.LastChordRejected)
            {
                seed++;
                acceptedGivenChanges.Clear(); approvedUntil = 0; lastChangeStart = null; hand.Clear();
                SeedBox.Text = seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"Last chord: the seed was rejected at his word; retrying '{agent.Name}' at seed {seed}.");
                continue;
            }

            // The failure itself carries the SEARCH FAILURE heading so the
            // Inspector's heading filter can show these lines alone (his order
            // 2026-08-19: a notification of the failure reaches the Inspector
            // before the task is given up completely).
            TraceLogger.LogInspectorEvent("SearchFailure",
                $"Deploy '{agent.Name}' (seed {seed}): {result.Message}");

            // Ruling C9-26: an exhausted joint-voice-search search offers a
            // choice — we are at a dead end, and one or more of the
            // constraining/given voices has to be altered, OR he tries a
            // fresh seed at once.
            if (result.DeadEnd is not { } dead)
            {
                CompositionAttributePass.Report(attributeStore);
                return;
            }

            // Ruling C43: a run the user has already told to stop (declining
            // more time at the allotment dialog) asks nothing further — one
            // Inspector line records the fact and the audit ends.
            if (dead.Cause == Zylafaun.Services.Generators.Counterpoint
                    .JointVoiceSearch.DeadEndCause.TimeAllotmentDeclined
                && !amanuensisChosenAtTimeQuestion)
            {
                if (newSeedChosenAtTimeQuestion)
                {
                    seed++;
                    acceptedGivenChanges.Clear(); approvedUntil = 0; lastChangeStart = null; hand.Clear();
                    SeedBox.Text = seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    TraceLogger.LogInspectorEvent("CounterpointAgents",
                        $"Time question: retrying '{agent.Name}' at seed {seed}.");
                    continue;
                }
                TraceLogger.LogInspectorEvent("SearchFailure",
                    $"Audit stopped at the user's word (seed {seed}: more time declined "
                    + $"while composing {dead.VoiceName} at note {dead.OnsetIndex + 1}, "
                    + $"phrase {dead.PhraseIndex + 1}).");
                CompositionAttributePass.Report(attributeStore);
                return;
            }

            long nextSeed = seed + 1;
            // His ruling of 2026-08-30 ("2b"): when the dead end carries the
            // incomplete piece, a third button loads it into the piano roll
            // for examination and ends the run. View-only: the load event
            // carries the flag and the save paths refuse it.
            bool hasPartial = result.Assembled is not null && result.Piece is not null;
            var suggestion = result.GivenToneSuggestion;

            // The hot-spot advisor in the Notation tab (RULINGS C118, step 1 of the
            // Notation work, his "Let's try it", 2026-11-06): the incomplete piece goes
            // into the piano roll, the Notation tab opens on it with the stuck column
            // marked and the advisor pane beside the score, and the Audit waits —
            // without blocking anything — for his choice there. The dialog below is the
            // fallback when there is no piece to show or no tab to show it in.
            if (hasPartial && HotSpotStopRequested is not null)
            {
                bool goOn = false, ended = false;
                while (true)
                {
                    // The pane names voices by the staves they stand on (his report: the
                    // score's staves read Soprano, Alto, Tenor, Bass, the pane's "Free voice 1
                    // (above)"): each composed voice's channel name, and the cantus's — the
                    // given line ("Cantus") or the composed cantus voice — on its channel.
                    var stop = new Zylafaun.Views.Controls.HotSpotStop(result.Assembled!.Composition,
                        dead.HotSpot, suggestion, seed, nextSeed, agent.Name)
                    {
                        StaffNames = StaffNamesOf(result),
                        // C124 fourth amendment: his notes judged by the style.
                        UserNoteVerdicts = result.Piece?.UserNoteVerdicts,
                        StyleName = StyleNameOf(agent),
                    };
                    TraceLogger.LogInspectorEvent("SearchFailure",
                        $"Hot spot shown in the Notation tab (seed {seed}): {dead.VoiceName}, {dead.Cause}"
                        + (suggestion is not null
                            ? $"; suggested: note {suggestion.NoteNumber} of the cantus {suggestion.FromPitch}→{suggestion.ToPitch}."
                            : "; no change to the given line suggested."));
                    var answer = await ShowStopInNotationAsync(result, stop);
                    if (answer == Zylafaun.Views.Controls.HotSpotChoice.AcceptSuggestion && suggestion is not null)
                    {
                        acceptedGivenChanges.Add(suggestion);
                        // C124 second amendment: notes he changed by hand before taking the
                        // suggestion are kept as his too.
                        var (handLines, handEarliest) = hand.Take(result);
                        long fromHere = handEarliest is long he ? Math.Min(he, suggestion.StartChronons) : suggestion.StartChronons;
                        if (fromHere < approvedUntil) approvedUntil = 0;
                        lastChangeStart = fromHere;
                        continueAfterChange = ContinueFrom(dead.KeptVoices, fromHere, dead.SeamPlansDropped, approvedUntil, hand);
                        if (handLines.Count > 0)
                            TraceLogger.LogInspectorEvent("CounterpointAgents", "Hot spot: his own change(s) too: " + string.Join("; ", handLines));
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"Hot spot: he accepted the change to note {suggestion.NoteNumber} of the cantus "
                            + $"({suggestion.FromPitch}→{suggestion.ToPitch}); "
                            + (continueAfterChange is { Voices.Count: > 0 }
                                ? $"seed {seed} continues from the bar before it, the music before that kept (C123), "
                                : $"seed {seed} is composed again from the start (nothing could be kept), ")
                            + "and stops after the changed bar and two more for his approval (C124).");
                        goOn = true;
                        break;
                    }
                    if (answer == Zylafaun.Views.Controls.HotSpotChoice.ContinueWithEdits)
                    {
                        // Ruling C124 and its second amendment: his own changes — any note
                        // of any staff, changed in the Notation or in the piano roll.
                        if (ReadHandChanges(result, dead.VoiceName, acceptedGivenChanges, hand) is not { } c)
                        {
                            Zylafaun.Views.Dialogs.MessageBoxLite.ShowChoices(
                                "No note has been changed in the score. Change a note on any staff (in the "
                                + "Notation or in the piano roll), then press the button again.",
                                "Counterpoint Agent Studio", this, new[] { "OK" });
                            continue;
                        }
                        if (c.Earliest < approvedUntil) approvedUntil = 0;
                        lastChangeStart = c.Earliest;
                        continueAfterChange = ContinueFrom(dead.KeptVoices, c.Earliest, dead.SeamPlansDropped, approvedUntil, hand);
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"Hot spot: his own change(s): {c.Description}"
                            + $"; seed {seed} continues from the bar before the first and stops after the stretch for his approval (C124).");
                        goOn = true;
                        break;
                    }
                    if (answer == Zylafaun.Views.Controls.HotSpotChoice.NewSeed)
                    {
                        seed = nextSeed;
                        acceptedGivenChanges.Clear(); approvedUntil = 0; lastChangeStart = null; hand.Clear();
                        SeedBox.Text = seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"Hot spot: retrying '{agent.Name}' at seed {seed}.");
                        goOn = true;
                        break;
                    }
                    if (answer != Zylafaun.Views.Controls.HotSpotChoice.NotShown)
                    {
                        TraceLogger.LogInspectorEvent("SearchFailure",
                            $"Given up at the hot spot: '{agent.Name}' at seed {seed} — the incomplete piece "
                            + "stands in the piano roll (view-only).");
                        CompositionAttributePass.Report(attributeStore);
                        ended = true;
                    }
                    break; // NotShown: the dialog below
                }
                if (goOn) continue;
                if (ended) return;
            }

            var choiceButtons = new List<string>();
            int acceptIndex = -1, newSeedIndex, showIndex = -1;
            if (suggestion is not null)
            {
                acceptIndex = choiceButtons.Count;
                choiceButtons.Add($"Change note {suggestion.NoteNumber} of the cantus to "
                    + $"{Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.HotSpotAccount.PitchName(suggestion.ToPitch)} "
                    + "and continue from the bar before it");
            }
            newSeedIndex = choiceButtons.Count;
            choiceButtons.Add($"Try a new seed ({nextSeed})");
            if (hasPartial)
            {
                showIndex = choiceButtons.Count;
                choiceButtons.Add("Show what was composed");
            }
            // The hot-spot advisor, S0 (2026-11-06): the dialog names where the
            // search labored and what refused there, and says whether a given
            // voice is among the obstacles — the old sentence claimed one always
            // was, which in the default texture (the Cantus line composed) is
            // usually not so.
            string where = dead.HotSpot is { } hs
                ? "Where it was stuck: " + hs.Describe() + "\n\n"
                  + (hs.InvolvesFixedVoice
                      ? "A given voice would have to be altered to continue from here, "
                        + "or softer rule settings tried."
                      : "Another seed, or softer rule settings, may get past it.")
                : "One or more of the constraining/given voices would have to be altered "
                  + "to continue from here, or softer rule settings tried.";
            int choice = Zylafaun.Views.Dialogs.MessageBoxLite.ShowChoices(
                $"The counterpoint search is at a dead end: composing {dead.VoiceName} "
                + $"at note {dead.OnsetIndex + 1} of the cantus (phrase {dead.PhraseIndex + 1}).\n\n"
                + where,
                "Counterpoint Agent Studio", this,
                choiceButtons,
                cancelButtonText: "Stop");

            if (choice == acceptIndex && suggestion is not null)
            {
                acceptedGivenChanges.Add(suggestion);
                if (suggestion.StartChronons < approvedUntil) approvedUntil = 0;
                lastChangeStart = suggestion.StartChronons;
                continueAfterChange = ContinueFrom(dead.KeptVoices, suggestion.StartChronons,
                    dead.SeamPlansDropped, approvedUntil, hand);
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"Dead end: he accepted the change to note {suggestion.NoteNumber} of the cantus "
                    + $"({suggestion.FromPitch}→{suggestion.ToPitch}); "
                    + (continueAfterChange is { Voices.Count: > 0 }
                        ? $"seed {seed} continues from the bar before it, the music before that kept (C123), "
                        : $"seed {seed} is composed again from the start (nothing could be kept), ")
                    + "and stops after the changed bar and two more for his approval (C124).");
                continue;
            }

            if (hasPartial && choice == showIndex)
            {
                TraceLogger.LogInspectorEvent("SearchFailure",
                    $"Showing the incomplete piece (seed {seed}): the search died composing "
                    + $"{dead.VoiceName} at note {dead.OnsetIndex + 1}, phrase {dead.PhraseIndex + 1} "
                    + $"({dead.Cause}). View-only - it cannot be saved.");
                PieceComposed?.Invoke(this, new Inspector.FirstCompositionResult(
                    result.Assembled!.Composition, result.Piece!.StructureTree, ViewOnly: true));
                CompositionAttributePass.Report(attributeStore);
                return;
            }

            if (choice == newSeedIndex)
            {
                seed = nextSeed;
                acceptedGivenChanges.Clear(); approvedUntil = 0; lastChangeStart = null; hand.Clear();
                SeedBox.Text = seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"Dead end: retrying '{agent.Name}' at seed {seed}.");
                continue;
            }

            // Search Replay used to load here on a dead end (ruling D39) — the
            // feature is DETACHED (D140, 2026-08-11; code in
            // RetiredFeatures/SearchReplay), so a stopped dead end now shows
            // nothing in the piano roll.
            TraceLogger.LogInspectorEvent("SearchFailure",
                $"Given up: '{agent.Name}' at seed {seed} — dead end composing {dead.VoiceName} "
                + $"at note {dead.OnsetIndex + 1}, phrase {dead.PhraseIndex + 1} ({dead.Cause}).");
            CompositionAttributePass.Report(attributeStore);
            return;
        }

        TraceLogger.LogInspectorEvent("CounterpointAgents",
            $"Deployed '{agent.Name}' (seed {seed}, idiom {agent.IdiomId}, method {agent.DissonanceMethodId}, interval table {agent.ResolveIntervalTable().Id}): "
            + (result.CantusFirmusWasCommissioned
                ? $"CF commissioned ('{result.CantusFirmusUsed?.ResourceNameId}'). "
                : $"CF supplied ('{result.CantusFirmusUsed?.ResourceNameId}'). ")
            + result.Message);
        if (agent.TextureSection.Count > 1)
        {
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"Agent '{agent.Name}' carries {agent.TextureSection.Count} texture units; "
                + "the two-voice realization uses the first unit's parameters across the whole texture section "
                + "(multi-texture realization is a later phase).");
        }

        // Drone transparency: what the realizer actually received and produced,
        // so a setting that failed to arrive is visible immediately.
        var deployedUnit = agent.TextureSection.FirstOrDefault();
        var droneVoice = result.Piece.Voices.FirstOrDefault(v => v.Name == "Drone");
        if (droneVoice is not null && deployedUnit is not null)
        {
            TraceLogger.LogInspectorEvent("CounterpointAgents",
                $"Drone: structuralRests={deployedUnit.DroneRestsAtStructuralBreaks == true}, "
                + $"octave={deployedUnit.DroneOctave ?? TextureUnitEntry.DefaultDroneOctave}, "
                + $"extent={deployedUnit.DroneExtent ?? "entire"}, "
                + $"headStart={deployedUnit.DroneHeadStartChronons ?? 0}, "
                + $"breakRest={(deployedUnit.DroneInternalRestChronons is ulong r ? r.ToString() : "whole gap")}, "
                + $"{droneVoice.Events.Count} note(s).");
        }

        // Retain the result the moment it exists (user ruling 2026-07-11): one
        // slot, replaced by the next composition, deleted when a new melody
        // asset is created. An audition is never lost with the window.
        var retainedVoices = new List<RetainedVoice>
        {
            new("Cantus", result.Piece.CantusFirmus
                .Select(ev => new RetainedVoiceEvent(ev.StartChronons, ev.LengthChronons, ev.Pitch))
                .ToList()),
        };
        foreach (var voice in result.Piece.Voices)
        {
            retainedVoices.Add(new RetainedVoice(voice.Name, voice.Events
                .Select(ev => new RetainedVoiceEvent(ev.StartChronons, ev.LengthChronons, ev.Pitch))
                .ToList()));
        }
        // C50 fourth amendment (2026-08-17): the assembled composition is also
        // written whole as a companion .zycomp file, so the per-note annotation
        // records, roles, provenance, theme table, frozen source layer and the
        // derived tension tags all outlive the program — the bare voices below
        // cannot carry them. The snapshot and the Asset Testing record hold the
        // file's path; reloading either prefers the file.
        // The record name LEADS with the seed (his order 2026-08-22): the seed is
        // the name he knows a piece by, so it is the first thing a lane row shows.
        // One string for both the companion file and the registry entry, so the
        // two can never disagree on the timestamp.
        string recordDisplayName =
            $"{seed} · {agent.Name} · {DateTime.Now:yyyy-MM-dd HH.mm.ss}";
        string? companionPath = AuditCompositionFileStore.Instance.Save(
            result.Assembled.Composition, recordDisplayName);

        var snapshot = new LastCompositionSnapshot(
            ComposedAt: DateTimeOffset.Now.ToString("O"),
            AgentName: agent.Name,
            Seed: seed,
            CantusFirmusName: result.CantusFirmusUsed?.ResourceNameId,
            CantusFirmusCommissioned: result.CantusFirmusWasCommissioned,
            DissonanceMethodId: agent.DissonanceMethodId,
            IntervalTableId: agent.ResolveIntervalTable().Id,
            TextureKeys: agent.TextureSection.Select(u => u.TextureKey).ToList(),
            DeployMessage: result.Message,
            Voices: retainedVoices,
            CompositionFilePath: companionPath);
        LastCompositionStore.Instance.Save(snapshot);

        // The audit result is kept as an asset: one entry per Audit run in the
        // Asset Testing lane of the Asset Explorer, so results stay available for
        // comparison instead of living only in the piano roll.
        // A frozen copy of the exact agent is stored WITH the result, so a
        // reloaded audit can bring that agent back for examination — even this
        // unsaved transient agent, and unaffected by any later edit to a saved one.
        // The studio's full control state rides along too (ruling D71, for
        // debugging): reloading the record restores the studio as it stood.
        string recordName = AssetTestingRegistry.Instance.Add(
            recordDisplayName, snapshot,
            CounterpointStyleAgentDto.FromDefinition(agent),
            CaptureStudioState());
        TraceLogger.LogInspectorEvent("AssetTesting",
            $"Audit result recorded in Asset Testing as '{recordName}' "
            + $"({retainedVoices.Count} voice(s), {retainedVoices.Sum(v => v.Events.Count)} notes).");

        PieceComposed?.Invoke(this, new Inspector.FirstCompositionResult(
            result.Assembled.Composition, result.Piece.StructureTree));
    }
}
