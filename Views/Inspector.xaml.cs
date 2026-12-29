using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Infrastructure;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Views
{
    /// <summary>
    /// Inspector panel for test routines, composition info, and event logging
    /// </summary>
    public partial class Inspector : UserControl
    {
        public Inspector()
        {
            InitializeComponent();
            LoadAnnotationStorageSetting();
            LoadSpeededUpCodeSetting();
            LoadCoresSetAside();
            // The heading filter starts at ALL — every line shown. Assigning
            // SelectedItem programmatically does not raise SelectedItemChanged
            // (the DropList contract), so this cannot re-enter the rebuild.
            HeadingFilter.Items.Add(AllHeadings);
            HeadingFilter.SelectedItem = AllHeadings;
            HeadingFilter.SelectedItemChanged += HeadingFilter_SelectedItemChanged;
            AddEntry(GeneralHeading, "Application started...");
            if (SpeededUpCode.CanBeSwitched && SpeededUpCode.InUse)
                AppendCategorized("SpeededUpCode", "In use.");
        }

        // ── Counterpoint engine test routines ────────────────────────────────
        // Buttons 1 & 2 run the pure counterpoint engine against a built-in
        // D-Dorian cantus firmus and write the result to the Inspector log.
        // These are text-only diagnostics; nothing is placed on a surface channel,
        // so there is no audio (auditioning is a later step). Chronons only.

        // Built-in cantus firmus + mode shared by both routines: D E F E D in D-Dorian.
        private static readonly ImmutableArray<int> WhiteKeyPitchClasses =
            ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);
        private const long CounterpointSeed = 12345;

        private static GivenVoice BuildDemoCantusFirmus()
        {
            long q = (long)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            int[] pitches = { 62, 64, 65, 64, 62 }; // D E F E D
            var notes = new List<VoiceEvent>();
            for (int i = 0; i < pitches.Length; i++)
                notes.Add(new VoiceEvent(i * q, q, pitches[i]));
            return new GivenVoice(notes);
        }

        private static ModeContext DemoMode() =>
            new(Finalis: 62, PitchClasses: WhiteKeyPitchClasses, AllowFicta: true);

        // Case 1 topology: given (pinned) lower voice + free voice above it.
        private static TextureTopology DemoTopologyFreeAbove() => new(
            new List<LateralTreeNode>
            {
                new(0, VoiceKind.Given, 1.0, new Ambitus(60, 72), SpeciesLevel.OneToOne),
                new(1, VoiceKind.Free, 1.0, new Ambitus(67, 81), SpeciesLevel.OneToOne),
            },
            new List<InterTreeObligation> { new(1, 0, true) });

        private static int IntervalClass(int a, int b) => (((Math.Abs(a - b)) % 12) + 12) % 12;

        private static string DescribeOutcome(GivenVoice cf, GenerationOutcome outcome)
        {
            var sb = new StringBuilder();
            sb.AppendLine("  idx  CF   free  interval  class");
            for (int i = 0; i < outcome.FreeVoice.Count; i++)
            {
                int cfp = cf.Notes[i].Pitch;
                int fp = outcome.FreeVoice[i].Pitch;
                int semis = Math.Abs(fp - cfp);
                sb.AppendLine($"  {i,3}  {cfp,3}  {fp,4}  {semis,8}  {IntervalClass(cfp, fp),5}");
            }
            if (outcome.Violations.Count == 0)
                sb.AppendLine("  violations: (none)");
            else
            {
                sb.AppendLine($"  violations: {outcome.Violations.Count}");
                foreach (var v in outcome.Violations)
                    sb.AppendLine($"    onset {v.AtIndex}: {v.RuleId} — {v.Detail}");
            }
            return sb.ToString();
        }

        /// <summary>
        /// Test routine 1 — solve a free voice above the built-in D-Dorian cantus
        /// firmus at MAX hardness; log the free voice, intervals, and violations.
        /// </summary>
        private void BtnTestRoutine1_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var cf = BuildDemoCantusFirmus();
                var outcome = new ContrapuntalEngine().Solve(
                    cf, DemoTopologyFreeAbove(), new ModalRuleset(),
                    RuleWeights.AllMax(), DemoMode(), CounterpointSeed);

                AppendLog("Counterpoint test 1 — modal, 1:1, free above CF, MAX hardness (D-Dorian: D E F E D):\n"
                          + DescribeOutcome(cf, outcome));
                UpdateStatus("Counterpoint test 1 written to log.");
            }
            catch (Exception ex)
            {
                UpdateStatus($"Error: {ex.Message}", System.Windows.Media.Brushes.Red);
            }
        }

        /// <summary>
        /// Test routine 2 — same cantus firmus, but with the melodic-smoothness
        /// (max-leap / stepwise-preference) slider relaxed to 0. The engine stops
        /// favouring stepwise motion and picks more angular consonances, so the
        /// free line changes visibly and gains leaps — demonstrating soft-CSP
        /// (a rule is a weight to be turned down, not hardcoded).
        /// </summary>
        private void BtnTestRoutine2_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var cf = BuildDemoCantusFirmus();

                // Solve strict first, so the log can show the before/after contrast.
                var strict = new ContrapuntalEngine().Solve(
                    cf, DemoTopologyFreeAbove(), new ModalRuleset(),
                    RuleWeights.AllMax(), DemoMode(), CounterpointSeed);

                var relaxed = RuleWeights.AllMax().With(ModalRuleKeys.MaxLeap, 0.0);
                var outcome = new ContrapuntalEngine().Solve(
                    cf, DemoTopologyFreeAbove(), new ModalRuleset(),
                    relaxed, DemoMode(), CounterpointSeed);

                AppendLog("Counterpoint test 2 — same CF, melodic-smoothness (max-leap) slider relaxed to 0 (soft-CSP):\n"
                          + $"  strict free voice:  {string.Join(" ", strict.FreeVoice.Select(v => v.Pitch))}"
                          + $"   (largest leap {LargestLeap(strict)} semitones)\n"
                          + $"  relaxed free voice: {string.Join(" ", outcome.FreeVoice.Select(v => v.Pitch))}"
                          + $"   (largest leap {LargestLeap(outcome)} semitones)\n"
                          + DescribeOutcome(cf, outcome));
                UpdateStatus("Counterpoint test 2 written to log.");
            }
            catch (Exception ex)
            {
                UpdateStatus($"Error: {ex.Message}", System.Windows.Media.Brushes.Red);
            }
        }

        // ── Test routine 3 — the first actual machine-made composition ───────────
        // Reads the phrase form-tree from a generator-backed cantus-firmus asset,
        // seats it in real sheaves (the first Sheaf.Express() run), lets the tasteless
        // caller fill each phrase leaf, assembles both voices onto two channels, logs
        // the result, and plays it. Diagnostics go to the Inspector log (never a
        // MessageBox). See Design, etc/FIRST_COMPOSITION_PLAN.md.

        private const string FirstPieceCfAssetId = "2";

        /// <summary>
        /// Payload of <see cref="FirstCompositionBuilt"/>: the built, playable
        /// <see cref="Composition"/> for the piano roll AND the SHEAF form-tree root the
        /// piece was seated in, so the host (MainWindow) can ALSO push the structure into
        /// the Navigator. Before this the form-tree was built and then dropped — only the
        /// notes reached the UI — which is why the Navigator showed no composition tree.
        /// </summary>
        public sealed record FirstCompositionResult(
            Composition Composition,
            Models.DeepStructureNode FormRoot,
            // His ruling of 2026-08-30 ("2b"): true for the incomplete piece a
            // counterpoint dead end hands over for examination - it loads and
            // plays but the save paths refuse it, because its seed regenerates
            // the FAILURE, not this partial state, so a saved copy could never
            // be reproduced from its own seed.
            bool ViewOnly = false);

        /// <summary>
        /// Raised when button 3 builds the first two-voice cantus-firmus composition,
        /// carrying the built <see cref="Composition"/> (for the piano roll) and the form
        /// tree root (for the Navigator) so the host (MainWindow) can load both.
        /// </summary>
        public event EventHandler<FirstCompositionResult>? FirstCompositionBuilt;

        /// <summary>
        /// Button 4: opens the Dissonance Profile editor (the configurable tables behind
        /// the ported harmonic analyzer's Turbulence model — Services/Analysis/Harmony).
        /// </summary>
        private void BtnDissonanceProfile_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Dialogs.DissonanceProfileDialog { Owner = Window.GetWindow(this) };
            dlg.Show();
        }

        /// <summary>
        /// Raised by button 5 to request the Voice Staff window (the app's own single-staff
        /// notation control). The host (MainWindow) owns the piano roll and the window, so
        /// the Inspector — a child control — just asks, exactly like
        /// <see cref="FirstCompositionBuilt"/>. (Button 5 requested the alphaTab notation
        /// window until 2026-10-08, when his order made that a View-menu tab; the Voice
        /// Staff button moved up from 6 to 5.)
        /// </summary>
        public event EventHandler? ShowVoiceStaffRequested;

        /// <summary>
        /// Button 5: request the Voice Staff window for the current piano-roll content.
        /// </summary>
        private void BtnShowVoiceStaff_Click(object sender, RoutedEventArgs e)
        {
            ShowVoiceStaffRequested?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Raised by button 6 to request the Engraved Staff trial window (alphaTab as the
        /// engraver under our own editing layer, 2026-10-20). Same host arrangement as
        /// <see cref="ShowVoiceStaffRequested"/>.
        /// </summary>
        public event EventHandler? ShowEngravedStaffTrialRequested;

        /// <summary>Button 6: request the Engraved Staff trial window.</summary>
        private void BtnShowEngravedStaffTrial_Click(object sender, RoutedEventArgs e)
        {
            ShowEngravedStaffTrialRequested?.Invoke(this, EventArgs.Empty);
        }

        private void BtnTestRoutine3_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var cf = Services.MelodyAssetManager.Instance.Get(FirstPieceCfAssetId);
                if (cf is null)
                {
                    UpdateStatus($"CF asset '{FirstPieceCfAssetId}' not found in the melody store.",
                                 System.Windows.Media.Brushes.Red);
                    return;
                }
                if (cf.Recipe is null ||
                    cf.BarKind == Services.Generators.GregorianChant.SurfaceBarKind.Ametric)
                {
                    UpdateStatus($"CF asset '{FirstPieceCfAssetId}' must be metric and carry a recipe.",
                                 System.Windows.Media.Brushes.Red);
                    return;
                }

                var piece = Services.Composing.CantusFirmusPieceComposer.Compose(cf, CounterpointSeed);
                var assembled = Services.Composing.PieceAssembler.Assemble(piece);

                AppendLog("First composition — two-voice cantus-firmus piece from asset '"
                          + FirstPieceCfAssetId + "':\n" + DescribePiece(cf, piece, assembled));

                // Show the score AND the structure: hand the built composition (for the
                // piano roll) and the form-tree root (for the Navigator) up to whoever owns
                // them (MainWindow). The Inspector is a child control, so it raises an event
                // rather than reaching up into those views itself.
                FirstCompositionBuilt?.Invoke(this,
                    new FirstCompositionResult(assembled.Composition, piece.StructureTree));

                // Do NOT auto-play: loading the score into the piano roll is the point.
                // The user starts/stops playback with the transport (Play button).
                UpdateStatus("First composition built and loaded into the piano roll. Press Play to hear it.");
            }
            catch (Exception ex)
            {
                UpdateStatus($"Error: {ex.Message}", System.Windows.Media.Brushes.Red);
                AppendLog("First composition FAILED: " + ex);
            }
        }

        private static string DescribePiece(
            Models.Resources.Melodies.MelodyAsset cf,
            Services.Composing.CantusFirmusPiece piece,
            Services.Composing.AssembledPiece assembled)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"  CF: mode {(cf.Mode?.ToString() ?? "?")}, finalis {(cf.FinalisMidi?.ToString() ?? "?")}, "
                          + $"{piece.CantusFirmus.Count} notes, {cf.TotalChronons} chronons.");
            sb.AppendLine($"  Form-tree: {piece.Form.Leaves.Count} phrase leaves (from {DistinctPhraseCount(piece)} distinct phrases; reprise reuses nodes).");
            sb.AppendLine($"  Free voice: {piece.FreeVoice.Count} notes, filled leaf by leaf (seed per leaf).");
            sb.AppendLine($"  Two channels: CF=ch{assembled.CfChannelIndex}, "
                          + $"free=ch{assembled.FreeChannelIndex}; "
                          + $"{assembled.PlaybackNotes.Count} placed notes (split at barlines); "
                          + $"composition '{assembled.Composition.Title}' with {assembled.Composition.ChannelCount} channels, "
                          + $"{assembled.Composition.Measures.Count} measures.");
            sb.AppendLine($"  Technique strains across all leaves: {piece.Violations.Count}.");
            return sb.ToString();
        }

        private static int DistinctPhraseCount(Services.Composing.CantusFirmusPiece piece)
            => piece.Form.Leaves.Select(l => l.Leaf.PhraseNodeId).Distinct().Count();

        /// <summary>Largest absolute melodic step (semitones) in a solved free voice.</summary>
        private static int LargestLeap(GenerationOutcome outcome)
        {
            int max = 0;
            for (int i = 1; i < outcome.FreeVoice.Count; i++)
                max = Math.Max(max, Math.Abs(outcome.FreeVoice[i].Pitch - outcome.FreeVoice[i - 1].Pitch));
            return max;
        }

        private void BtnClearDebugLog_Click(object sender, RoutedEventArgs e)
        {
            _logEntries.Clear();
            HeadingFilter.Items.Clear();
            HeadingFilter.Items.Add(AllHeadings);
            HeadingFilter.SelectedItem = AllHeadings;
            if (txtDebugLog != null)
                txtDebugLog.Text = string.Empty;
        }

        // ── Metadata storage (ruling D137) ───────────────────────────────────
        // The switch governs the DERIVED annotations only; authored tags are
        // always stored and are removed only by the user. Its state is an
        // application preference, so it is read from and written to
        // SharedSettings rather than to any composition.

        /// <summary>
        /// Puts the switch in the state the saved preference names. Called once at
        /// construction; the flag stops the resulting Checked/Unchecked from writing
        /// the value straight back out again.
        /// </summary>
        private void LoadAnnotationStorageSetting()
        {
            _suppressAnnotationStorageWrite = true;
            try
            {
                StoreDerivedAnnotationsToggle.IsChecked =
                    new Services.Settings.SharedSettingsStore().Load().StoreDerivedAnnotations;
            }
            catch (Exception ex)
            {
                // A settings file that cannot be read leaves the switch off, which is the
                // default and the pre-D137 behaviour.
                TraceLogger.LogInspectorEvent(
                    "Annotation", $"Could not read the derived-tag storage setting: {ex.Message}");
            }
            finally
            {
                _suppressAnnotationStorageWrite = false;
            }
        }

        private bool _suppressAnnotationStorageWrite;

        private void StoreDerivedAnnotationsToggle_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressAnnotationStorageWrite) return;

            bool store = StoreDerivedAnnotationsToggle.IsChecked == true;
            try
            {
                var settingsStore = new Services.Settings.SharedSettingsStore();
                var settings = settingsStore.Load();
                settings.StoreDerivedAnnotations = store;
                settingsStore.Save(settings);
                TraceLogger.LogInspectorEvent(
                    "Annotation",
                    store
                        ? "Derived annotations will be stored from the next save."
                        : "Derived annotations will not be stored; authored tags still are.");
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent(
                    "Annotation", $"Could not save the derived-tag storage setting: {ex.Message}");
            }
        }

        // ── Speeded-up code (ruling D600) ────────────────────────────────────
        // The switch only saves the setting. The program reads it at its next start
        // (App.OnStartup, SpeededUpCode.StartAgainIfNeeded).

        private bool _suppressSpeededUpCodeWrite;

        /// <summary>
        /// Puts the switch in the state the saved setting names. A released build is always
        /// optimized, so there the switch is not shown.
        /// </summary>
        private void LoadSpeededUpCodeSetting()
        {
            if (!SpeededUpCode.CanBeSwitched)
            {
                ProgramSpeedArea.Visibility = Visibility.Collapsed;
                return;
            }
            _suppressSpeededUpCodeWrite = true;
            try
            {
                SpeededUpCodeToggle.IsChecked =
                    new Services.Settings.SharedSettingsStore().Load().SpeededUpCode;
            }
            finally
            {
                _suppressSpeededUpCodeWrite = false;
            }
        }

        private void SpeededUpCodeToggle_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressSpeededUpCodeWrite) return;

            bool on = SpeededUpCodeToggle.IsChecked == true;
            try
            {
                var settingsStore = new Services.Settings.SharedSettingsStore();
                var settings = settingsStore.Load();
                settings.SpeededUpCode = on;
                settingsStore.Save(settings);
                TraceLogger.LogInspectorEvent(
                    "SpeededUpCode", $"{(on ? "On" : "Off")} from the next start of Zylafaun.");
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent(
                    "SpeededUpCode", $"The setting could not be saved: {ex.Message}");
            }
        }

        // ── Processor cores set aside while tests run (ruling D607) ──────────
        // Test runs read the number again every two seconds. Like the switch above, it is not
        // shown in a released build.

        private void LoadCoresSetAside()
        {
            int now = CoresSetAside.Read() ?? CoresSetAside.AtFirst;
            foreach (int number in Enumerable.Range(0, CoresSetAside.Most + 1)
                         .Where(n => n % 2 == 0 || n == now || n == CoresSetAside.AtFirst))
                CoresSetAsideList.Items.Add(number);
            CoresSetAsideList.SelectedItem = now;
        }

        private void CoresSetAsideList_Picked(object? sender, EventArgs e)
        {
            if (CoresSetAsideList.SelectedItem is not int number) return;
            try
            {
                CoresSetAside.Write(number);
                TraceLogger.LogInspectorEvent(
                    "TestRuns", $"{number} of {CoresSetAside.InComputer} processor cores set aside.");
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("TestRuns", $"The number could not be saved: {ex.Message}");
            }
        }

        /// <summary>
        /// Update the composition info display
        /// </summary>
        public void UpdateCompositionInfo(Composition? composition)
        {
            if (composition == null)
            {
                txtDebugCompositionInfo.Text = "No composition loaded";
                return;
            }

            var surfaceChannels = composition.GetSurfaceChannelsByScoreOrder().ToList();
            var totalEvents = composition.Measures.SelectMany(m => m.GetAllEvents()).Count();

            txtDebugCompositionInfo.Text =
                $"Title: {composition.Title}\n" +
                $"Creator: {composition.Creator}\n" +
                $"Tempo: {composition.Tempo} BPM\n" +
                $"PPQ: {composition.TicksPerQuarterNote}\n" +
                $"Channels: {composition.ChannelCount}\n" +
                $"  Surface: {surfaceChannels.Count}\n" +
                $"  Deep: {composition.ChannelCount - surfaceChannels.Count}\n" +
                $"Measures: {composition.Measures.Count}\n" +
                $"Total Duration: {composition.TotalDuration} ticks\n" +
                $"Total Events: {totalEvents}";
        }

        /// <summary>
        /// Log an event to the debug log
        /// </summary>
        public void LogEvent(string message) => AddEntry(GeneralHeading, message);

        /// <summary>
        /// Update status text
        /// </summary>
        public void UpdateStatus(string message, System.Windows.Media.Brush? brush = null)
        {
            if (txtStatus != null)
            {
                txtStatus.Text = message;
                if (brush != null)
                {
                    txtStatus.Foreground = brush;
                }
            }
        }

        /// <summary>
        /// Append a message to the log with timestamp, under the GENERAL heading.
        /// </summary>
        public void AppendLog(string message) => AddEntry(GeneralHeading, message);

        /// <summary>
        /// Append a message under a named category. The category becomes the
        /// line's capitalized heading and an entry in the heading filter.
        /// </summary>
        public void AppendCategorized(string category, string message)
            => AddEntry(HeadingOf(category), message);

        /// <summary>
        /// Append several categorized messages in ONE text update. Each line gets
        /// its own timestamp-and-heading prefix, identical to repeated
        /// <see cref="AppendCategorized"/> calls — but the text box content is
        /// touched once. Appending line-by-line re-copies the whole grown log per
        /// line (~7 ms each once the log is large); a chant generation's ~55 audit
        /// lines cost ~380 ms that way, which was most of the save's wall time.
        /// </summary>
        public void AppendCategorizedLines(IReadOnlyList<(string Category, string Message)> messages)
        {
            if (messages == null || messages.Count == 0) return;
            var ts = DateTime.Now.ToString("HH:mm:ss");
            var block = new System.Text.StringBuilder();
            foreach (var (category, message) in messages)
            {
                string heading = HeadingOf(category);
                string line = $"[{ts}] {heading}: {message}";
                _logEntries.Add((heading, line));
                EnsureHeadingListed(heading);
                if (PassesFilter(heading))
                    block.Append(line).Append('\n');
            }
            if (txtDebugLog != null && block.Length > 0)
            {
                txtDebugLog.AppendText(block.ToString());
                txtDebugLog.ScrollToEnd();
            }
        }

        // ── The heading store and filter ─────────────────────────────────────
        // Every line is RECORDED whatever the filter says; the filter governs
        // display only, so switching back to ALL always brings everything back.

        private const string AllHeadings = "ALL";
        private const string GeneralHeading = "GENERAL";
        private readonly List<(string Heading, string Line)> _logEntries = new();

        /// <summary>A category's capitalized heading: spaces at the camel-case
        /// joints, then uppercase — "CounterpointAgents" → "COUNTERPOINT AGENTS".
        /// Callers keep their category strings unchanged.</summary>
        private static string HeadingOf(string category)
        {
            if (string.IsNullOrWhiteSpace(category)) return GeneralHeading;
            var sb = new System.Text.StringBuilder(category.Length + 4);
            for (int i = 0; i < category.Length; i++)
            {
                if (i > 0 && char.IsUpper(category[i]) && char.IsLower(category[i - 1]))
                    sb.Append(' ');
                sb.Append(char.ToUpperInvariant(category[i]));
            }
            return sb.ToString();
        }

        private bool PassesFilter(string heading)
            => HeadingFilter.SelectedItem is not string sel
               || sel == AllHeadings || sel == heading;

        /// <summary>Puts a heading into the filter list the moment its first
        /// line arrives: ALL stays first, the rest alphabetical.</summary>
        private void EnsureHeadingListed(string heading)
        {
            for (int i = 1; i < HeadingFilter.Items.Count; i++)
            {
                int cmp = string.CompareOrdinal((string)HeadingFilter.Items[i], heading);
                if (cmp == 0) return;
                if (cmp > 0) { HeadingFilter.Items.Insert(i, heading); return; }
            }
            HeadingFilter.Items.Add(heading);
        }

        private void AddEntry(string heading, string message)
        {
            var ts = DateTime.Now.ToString("HH:mm:ss");
            string line = heading == GeneralHeading
                ? $"[{ts}] {message}"
                : $"[{ts}] {heading}: {message}";
            _logEntries.Add((heading, line));
            EnsureHeadingListed(heading);
            if (txtDebugLog != null && PassesFilter(heading))
            {
                txtDebugLog.AppendText(line + "\n");
                txtDebugLog.ScrollToEnd();
            }
        }

        /// <summary>Fires only on a user pick (the DropList contract), never on
        /// the programmatic assignments construction and Clear make.</summary>
        private void HeadingFilter_SelectedItemChanged(object? sender, EventArgs e)
        {
            if (txtDebugLog == null) return;
            var block = new System.Text.StringBuilder();
            foreach (var (heading, line) in _logEntries)
                if (PassesFilter(heading))
                    block.Append(line).Append('\n');
            txtDebugLog.Text = block.ToString();
            txtDebugLog.ScrollToEnd();
        }

    }
}
