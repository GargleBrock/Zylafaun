using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Settings;
using Zylafaun.Views.Dialogs;
using Zylafaun.Views.Controls;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Infrastructure.StochasticChant.UI;

namespace Zylafaun.Views
{
    public partial class StochasticChantGenerator : UserControl
    {
        private StochasticChantConfig _config;
        private StochasticChantEvaluator? _evaluator;
        private List<int> _currentMelody = new();
        private bool _isPlaying = false;
        private bool _hasGeneratedMelody = false;
        private Composition? _composition;
        private SoundfontPlayer? _soundfontPlayer;
        private ScheduledPlaybackService? _scheduledPlayback;
        private CancellationTokenSource? _playbackCancellation;
        private int _basePitch = 60;
        private readonly bool _usesSharedSoundfontPlayer;
        private readonly PlaybackEngine _playbackEngine = new();
        private readonly GenerationCoordinator _generationCoordinator = new();
        private bool _isSyncingUi;
        private int _generationNonce;

        // The shared status/audition bar (and its TestGenerationHostViewModel) was
        // removed from the studio. Audition now happens in the piano roll. The
        // single bit of state this control still needs from that bar — whether the
        // generation seed should stay locked between runs — is kept here as a
        // local flag with no UI binding (defaults to false: seed advances each run).
        private bool _lockSeed;
        private ChantFormControl? _formControl;
        private ChantResourceStorageControl? _resourceStorageControl;

        /// <summary>
        /// The ModeProfileEditor now lives on the window-level Mode/Framework tab.
        /// This property is wired from the Loaded handler.
        /// </summary>
        internal Controls.ModeProfileEditorControl? ModeProfileEditor { get; set; }

        private void CollapseAllExceptMode()
        {
            if (MainStack == null) return;

            foreach (var gb in MainStack.Children.OfType<GroupBox>())
            {
                gb.ApplyTemplate();
                if (gb.Template == null) continue;
                if (gb.Template.FindName("HeaderToggle", gb) is ToggleButton toggle)
                {
                    toggle.IsChecked = false;
                }
            }
        }

        private void LockGroupsUntilModeSelected()
        {
            if (MainStack == null) return;
            foreach (var gb in MainStack.Children.OfType<GroupBox>())
            {
                gb.IsEnabled = false;
                gb.ApplyTemplate();
                if (gb.Template == null) continue;
                if (gb.Template.FindName("HeaderToggle", gb) is ToggleButton toggle)
                {
                    toggle.IsChecked = false;
                    toggle.IsEnabled = false;
                }
            }
        }

        private void UnlockGroupsAfterModeSelected()
        {
            if (MainStack == null) return;
            foreach (var gb in MainStack.Children.OfType<GroupBox>())
            {
                gb.IsEnabled = true;
                gb.ApplyTemplate();
                if (gb.Template == null) continue;
                if (gb.Template.FindName("HeaderToggle", gb) is ToggleButton toggle)
                {
                    toggle.IsEnabled = true;
                }
            }
        }

        public StochasticChantGenerator() : this(composition: null, sharedSoundfontPlayer: null)
        {
        }

        public StochasticChantGenerator(Composition? composition = null, SoundfontPlayer? sharedSoundfontPlayer = null)
        {
            InitializeComponent();
            _composition = composition;
            _config = StochasticChantConfig.CreateDefault();
            ApplyCorpusDerivedModeProfileDefaults(_config.Mode.ModeNumber, syncUi: false);
            ApplyCorpusDerivedConstraintDefaults(_config.Mode.ModeNumber, syncUi: false);
            ApplyCorpusDerivedLeapAndScoringDefaults(_config.Mode.ModeNumber, syncUi: false);
            InitializeUI();
            _usesSharedSoundfontPlayer = sharedSoundfontPlayer != null;
            InitializeSoundfontPlayer(sharedSoundfontPlayer);

            Loaded += (_, __) =>
            {
                // The window-hosted status/audition bar was removed; only the
                // form control + resource storage are still pulled from the host.
                var hostWindow = Window.GetWindow(this) as DiatonicModalMonophonyStudioWindow;
                _formControl = hostWindow?.FormControl;
                _resourceStorageControl = hostWindow?.ResourceStorage;

                // ModeProfileEditor now lives on the window-level Mode/Framework tab
                ModeProfileEditor = hostWindow?.ModeProfileEditor;
                InitializeModeProfileEditor();
            };

            Loaded += (_, __) =>
            {
                Dispatcher.BeginInvoke(new Action(CollapseAllExceptMode), System.Windows.Threading.DispatcherPriority.Background);
            };

            // Keep the inner ScrollViewer's MaxHeight clamped to the room
            // actually available below this control inside the host window.
            // The host dialog uses SizeToContent="Height", so without an
            // explicit cap the ScrollViewer would always be arranged tall
            // enough to show every child — the dark thumb would then fill
            // the whole track and the scroll bar would look empty /
            // non-scrollable. Recomputing on size changes (window resize,
            // sections expanding/collapsing) keeps the thumb correctly
            // sized whenever the content actually overflows.
            Loaded += (_, __) =>
            {
                var host = Window.GetWindow(this);
                if (host != null)
                {
                    host.SizeChanged += (_, _) => UpdateScrollerMaxHeight();
                    host.LocationChanged += (_, _) => UpdateScrollerMaxHeight();
                }
                SizeChanged += (_, _) => UpdateScrollerMaxHeight();
                UpdateScrollerMaxHeight();
            };
        }

        private void UpdateScrollerMaxHeight()
        {
            if (HostScroller == null) return;
            var host = Window.GetWindow(this);
            if (host == null || !IsLoaded) return;

            try
            {
                // Y offset of this control's top edge inside the host window.
                var origin = TransformToAncestor(host).Transform(new Point(0, 0));
                // Reserve a small bottom margin so the scroll bar isn't flush
                // against the window's bottom chrome.
                const double bottomReserve = 12;
                double available = host.ActualHeight - origin.Y - bottomReserve;
                if (available < 80) available = 80;
                HostScroller.MaxHeight = available;
            }
            catch
            {
                // TransformToAncestor can throw during teardown; ignore.
            }
        }

        private void OnSharedSeedChanged(int seed)
        {
            _config.Seed = seed;
        }

        private void UpdateAnalysisPanel()
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(UpdateAnalysisPanel);
                return;
            }

            try
            {
                if (AnalysisTextBox == null)
                    return;

                var mode = _config?.Mode?.ModeNumber ?? 0;

                var leapReport = ChantCorpusDiagnostics.DescribeLeapDefaultsForAllModes();

                AnalysisTextBox.Text =
                    $"Mode: {mode}" + Environment.NewLine +
                    "" + Environment.NewLine +
                    "=== Corpus-derived leap defaults (all modes) ===" + Environment.NewLine +
                    leapReport;
            }
            catch
            {
                // Keep analysis panel best-effort; never break generation/UI.
            }
        }

        private async Task GenerateFromScratchAsyncAndDisplay()
        {
            UpdateStatus("Generating melody...");

            _currentMelody.Clear();

            // If seed is not locked, advance it for the next generation
            if (!_lockSeed)
            {
                // Increment seed for variation
                _config.Seed++;
            }

            await GenerateFromScratchAsync();
            DisplayMelody();
            _hasGeneratedMelody = _currentMelody.Count > 0;
            UpdateAnalysisPanel();
        }

        private void ResetMelody()
        {
            _currentMelody.Clear();
            _hasGeneratedMelody = false;

            UpdateStatus("Cleared.");
        }

        private void ResetWithConfirmation()
        {
            var result = Zylafaun.Views.Dialogs.HouseMessageBox.Show(
                "This will clear the current melody and reset all sliders and parameters to their default values for the selected mode.\n\nDo you want to continue?",
                "Reset to Defaults",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                ResetToDefaults();
            }
        }

        private void ResetToDefaults()
        {
            // Clear current melody
            _currentMelody.Clear();
            _hasGeneratedMelody = false;

            // If mode is selected, reset all parameters to corpus-derived defaults for that mode
            if (_modeSelected && _config?.Mode != null)
            {
                int currentMode = _config.Mode.ModeNumber;

                // Reapply all corpus-derived defaults for the current mode
                ApplyCorpusDerivedModeProfileDefaults(currentMode, syncUi: false);
                ApplyCorpusDerivedConstraintDefaults(currentMode, syncUi: false);
                ApplyCorpusDerivedLeapAndScoringDefaults(currentMode, syncUi: false);

                // Sync UI to reflect the reset config
                SyncUiFromConfig();

                UpdateStatus($"Reset to Mode {currentMode} defaults.");
            }
            else
            {
                // If no mode selected, just clear the melody
                UpdateStatus("Cleared. Select a mode to enable full reset.");
            }

            UpdateAnalysisPanel();
        }

        private void RandomizeSeed()
        {
            var seed = Random.Shared.Next(int.MinValue, int.MaxValue);
            _config.Seed = seed;
            UpdateStatus("Seed randomized.");
        }

        private async Task PlayStopAsync()
        {
            if (_isPlaying)
            {
                StopPlayback();
                _isPlaying = false;
                UpdateStatus("Stopped");
                return;
            }

            if (!_hasGeneratedMelody || _currentMelody.Count == 0)
            {
                UpdateStatus("Generate a melody first.");
                return;
            }

            _isPlaying = true;

            try
            {
                var settings = new SharedSettingsStore().Load();

                if (_soundfontPlayer?.IsInitialized != true && !string.IsNullOrWhiteSpace(settings.DefaultSoundfontPath))
                {
                    if (_soundfontPlayer?.Initialize(settings.DefaultSoundfontPath) == true)
                    {
                        _soundfontPlayer.SetProgram(0, settings.DefaultProgram);
                    }
                }

                bool usingSoundfont = _soundfontPlayer?.IsInitialized == true;

                if (!usingSoundfont)
                {
                    UpdateStatus("No playback device found. Load a SoundFont in Audio Settings.");
                    _isPlaying = false;
                    return;
                }

                UpdateStatus("Playing (SoundFont)");

                try
                {
                    await PlayMelodyThroughSoundfont();
                }
                catch (OperationCanceledException) when (_playbackCancellation?.IsCancellationRequested == true)
                {
                }

                if (!_playbackCancellation?.Token.IsCancellationRequested ?? false)
                    UpdateStatus("Playback completed");
            }
            finally
            {
                _isPlaying = false;
            }
        }

        private void StopPlayback()
        {
            _isPlaying = false;
            _playbackCancellation?.Cancel();
            _soundfontPlayer?.Stop();
        }

        public StochasticChantConfig CurrentConfig => _config;

        /// <summary>
        /// Replaces the live configuration with the given one and pushes its
        /// values into the UI controls. Used by recipe-driven studio reload.
        /// </summary>
        public void ApplyConfig(StochasticChantConfig config)
        {
            if (config == null) return;
            _config = config.Clone();
            try
            {
                ApplyCorpusDerivedModeProfileDefaults(_config.Mode.ModeNumber, syncUi: false);
            }
            catch { /* defensive: keep recipe values even if defaults helper fails */ }
            SyncUiFromConfig();
        }

        private bool _modeSelected;
        private bool _suppressModePresetChange;

        private string ToRoman(int number)
        {
            return number switch
            {
                1 => "I",
                2 => "II",
                3 => "III",
                4 => "IV",
                5 => "V",
                6 => "VI",
                7 => "VII",
                8 => "VIII",
                _ => number.ToString()
            };
        }

        private void InitializeModeProfileEditor()
        {
            if (ModeProfileEditor == null) return;

            // Populate mode presets (all 8 modes; grouped)
            var items = ModePresetCatalog.All;

            // Mirror presets into the editor and clear its fields
            ModeProfileEditor.ModePresetsSource = items;
            ModeProfileEditor.SelectedModePreset = null;
            ModeProfileEditor.ModeProfile = null;
            ModeProfileEditor.ClearFields();
            ModeProfileEditor.ModePresetChanged += (_, __) =>
            {
                if (_suppressModePresetChange) return;
                if (ModeProfileEditor.SelectedModePreset is ModePresetCatalog.ModePresetItem preset)
                {
                    ApplyModePreset(preset);
                }
                else
                {
                    ResetModeSelection();
                }
            };

            // Cadence-list edits (Final Approach Set / Mediation Cadence Set) need to flow
            // into _config.Mode immediately. Without this subscription the edits sit in the
            // editor's local list and are only flushed when some unrelated UI control happens
            // to trigger ApplyUiToConfig, so a user who edits a cadence and then saves the
            // asset directly loses their changes. ApplyUiToConfig calls
            // ModeProfileEditor.ValidateAndSave under the hood, which writes
            // FinalApproachPatterns / MediationCadencePatterns onto _config.Mode.
            ModeProfileEditor.CadenceSetChanged += (_, __) => ApplyUiToConfig();

            // Start with no mode selected; lock other groups until user selects a mode
            _modeSelected = false;
            LockGroupsUntilModeSelected();

            // Sync mode editor to current config
            SyncUiFromConfig();
        }

        private void InitializeUI()
        {
            // Stub: Use a default 4-phrase plan (will be replaced when the Form drawer is completed)
            _config.PhrasePlan = PhrasePlanPresets.PsalmTone;

            // Initialize evaluator
            _evaluator = new StochasticChantEvaluator(_config);

            // Initialize remaining boolean constraint checkboxes
            HardRejectAmbitusViolationCheckBox.IsChecked = _config.HardRejectAmbitusViolation;
            HardRejectMaxRepeatRunExceededCheckBox.IsChecked = _config.HardRejectMaxRepeatRunExceeded;
            HardRejectMaxLeapSizeExceededCheckBox.IsChecked = _config.HardRejectMaxLeapSizeExceeded;
            HardRejectForbiddenDegreesCheckBox.IsChecked = _config.HardRejectForbiddenDegrees;
            HardRejectUnreachableCadenceCheckBox.IsChecked = _config.HardRejectUnreachableCadence;

            // Initialize probability-based constraint sliders (if they exist in XAML)
            if (OscillationAllowanceSlider != null)
            {
                OscillationAllowanceSlider.Value = _config.OscillationAllowance;
                SmoothHillContourLimitSlider.Value = _config.SmoothHillContourLimit;
                RepeatedPatternAllowanceSlider.Value = _config.RepeatedPatternAllowance;
                ConsecutiveLeapsAllowanceSlider.Value = _config.ConsecutiveLeapsAllowance;
                UnhealedLeapsAllowanceSlider.Value = _config.UnhealedLeapsAllowance;
                MaxDirectionalRunSlider.Value = _config.MaxDirectionalRun;
            }

            // Initialize leap policy numeric controls
            if (_config?.LeapPolicy != null)
            {
                if (MaxAllowedLeapSizeSlider != null)
                {
                    MaxAllowedLeapSizeSlider.Value = _config.LeapPolicy.MaxAllowedLeapSize;
                }
            }

            // Initialize repeat-run control (now in Pattern and Contour Controls)
            if (MaxRepeatRunSlider != null)
            {
                MaxRepeatRunSlider.Value = _config.MaxRepeatRun;
            }

            // Ensure UI reflects config (and does not drift from it)
            SyncUiFromConfig();

            UpdateStatus("Ready. Configure parameters and click Generate.");
        }

        private void InitializeFormModeSelector()
        {
            if (_formControl == null)
                return;

            _formControl.FormModePresetsSource = ModePresetCatalog.All;
            _formControl.FormModePresetChanged -= OnFormModePresetChanged;
            _formControl.FormModePresetChanged += OnFormModePresetChanged;

            if (!ReferenceEquals(ModeProfileEditor.SelectedModePreset, _formControl.SelectedFormModePreset))
            {
                ModeProfileEditor.SelectedModePreset = _formControl.SelectedFormModePreset;
            }
        }

        private void OnFormModePresetChanged(object? sender, EventArgs e)
        {
            if (_formControl == null)
                return;

            if (_formControl.SelectedFormModePreset is ModePresetCatalog.ModePresetItem preset)
            {
                try
                {
                    _suppressModePresetChange = true;
                    if (!ReferenceEquals(ModeProfileEditor.SelectedModePreset, preset))
                    {
                        ModeProfileEditor.SelectedModePreset = preset;
                    }
                }
                finally
                {
                    _suppressModePresetChange = false;
                }

                ApplyModePreset(preset);
                return;
            }

            ResetModeSelection();
        }

        private void InitializeSoundfontPlayer(SoundfontPlayer? sharedSoundfontPlayer = null)
        {
            // Keep existing SF2 UI fields working, but prefer unified backend selection for actual playback.
            _soundfontPlayer = sharedSoundfontPlayer ?? _playbackEngine.Player;
            _scheduledPlayback = new ScheduledPlaybackService(_soundfontPlayer);

            InstrumentComboBox.ItemsSource = new[]
            {
                new { Name = "0 - Acoustic Grand Piano", Program = 0 },
                new { Name = "8 - Celesta", Program = 8 },
                new { Name = "11 - Vibraphone", Program = 11 },
                new { Name = "13 - Marimba", Program = 13 },
                new { Name = "19 - Church Organ", Program = 19 },
                new { Name = "24 - Acoustic Guitar (nylon)", Program = 24 },
                new { Name = "40 - Violin", Program = 40 },
                new { Name = "52 - Choir Aahs", Program = 52 },
                new { Name = "73 - Flute", Program = 73 },
                new { Name = "74 - Recorder", Program = 74 }
            };
            InstrumentComboBox.DisplayMemberPath = "Name";

            var store = new SharedSettingsStore();
            var settings = store.Load();

            // Apply chant defaults
            _basePitch = Math.Clamp(settings.ChantBasePitch, 0, 127);
            BasePitchTextBox.Text = _basePitch.ToString();

            // Default to 750ms if missing/invalid.
            var chantNoteDuration = settings.ChantNoteDurationMs;
            if (chantNoteDuration <= 0)
                chantNoteDuration = 750;

            NoteDurationSlider.Value = Math.Clamp(chantNoteDuration, 10, 10000);

            // Priority order: 
            // 1. If shared player is provided and initialized, use it
            // 2. Try chant-specific soundfont path (ChantSoundfontPath)
            // 3. Fall back to default soundfont path
            // 4. If all fail, fall back to Windows MIDI (handled by PlaybackEngine)

            int programToUse = settings.ChantProgram;

            if (_soundfontPlayer.IsInitialized == true)
            {
                // Shared player already initialized
                SoundfontPathTextBox.Text = _soundfontPlayer.LoadedSoundfont ?? string.Empty;
                _soundfontPlayer.SetProgram(0, programToUse);
            }
            else
            {
                // Try chant-specific soundfont first, then fall back to default
                string? soundfontToLoad = !string.IsNullOrWhiteSpace(settings.ChantSoundfontPath)
                    ? settings.ChantSoundfontPath
                    : settings.DefaultSoundfontPath;

                if (!string.IsNullOrWhiteSpace(soundfontToLoad))
                {
                    if (_soundfontPlayer.Initialize(soundfontToLoad))
                    {
                        _soundfontPlayer.SetProgram(0, programToUse);
                        SoundfontPathTextBox.Text = soundfontToLoad;
                        UpdateStatus($"Loaded soundfont: {System.IO.Path.GetFileName(soundfontToLoad)}");
                    }
                    else
                    {
                        // Soundfont load failed - will fall back to Windows MIDI
                        UpdateStatus("Soundfont load failed - using Windows MIDI");
                    }
                }
            }

            // Set UI selection to saved program
            int idx = programToUse switch
            {
                0 => 0,
                8 => 1,
                11 => 2,
                13 => 3,
                19 => 4,
                24 => 5,
                40 => 6,
                52 => 7,
                73 => 8,
                74 => 9,
                _ => 7  // Default to Choir Aahs (52)
            };
            InstrumentComboBox.SelectedIndex = Math.Clamp(idx, 0, 9);

            // Initialize velocity UI from shared settings
            if (VelocitySlider != null)
            {
                VelocitySlider.Value = Math.Clamp(settings.DefaultVelocity, 0, 127);
            }
        }

        private void SaveConfigButton_Click(object sender, RoutedEventArgs e)
        {
            // ConfigNameTextBox is no longer part of this settings-only view; keep a stable default name.
            _config.Name ??= "Untitled Config";

            var selectedScope = _resourceStorageControl?.SelectedScope ?? ResourceStorageScope.Local;
            _config.Scope = selectedScope switch
            {
                ResourceStorageScope.System => ResourceScope.System,
                ResourceStorageScope.Both => ResourceScope.Both,
                _ => ResourceScope.Local
            };

            _config.CompositionId = _composition?.Title;
            _config.ModifiedAt = DateTime.UtcNow;

            Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Configuration '{_config.Name}' saved as {_config.Scope} resource.",
                "Saved", MessageBoxButton.OK, MessageBoxImage.Information);

            UpdateStatus($"Config '{_config.Name}' saved");
        }

        private void EvaluateButton_Click(object sender, RoutedEventArgs e)
        {
            if (_currentMelody.Count == 0)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("No melody to evaluate. Generate a melody first.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // Evaluate the last note
            var precedingNotes = _currentMelody.Take(_currentMelody.Count - 1).ToList();
            int lastNote = _currentMelody.Last();

            var detailed = _evaluator!.EvaluateDetailed(precedingNotes, lastNote);

            string message = $"Last Note Evaluation:\n\n" +
                           $"Degree: {detailed.Degree}\n" +
                           $"Score: {detailed.Score:P0}\n" +
                           $"Valid: {detailed.IsValid}\n\n" +
                           $"Feature Scores:\n";

            foreach (var feature in detailed.FeatureScores.OrderByDescending(f => Math.Abs(f.Value)))
            {
                message += $"  {feature.Key}: {feature.Value:F2}\n";
            }

            Zylafaun.Views.Dialogs.HouseMessageBox.Show(message, "Evaluation Result", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void GenerateFromScratch()
        {
            // Legacy sync path; prefer async.
            GenerateFromScratchAsync().GetAwaiter().GetResult();
        }












        private async Task GenerateFromScratchAsync()
        {
            ApplyUiToConfig();

            // Treat 0-allowance as "hard reject" so sliders work as expected.
            // (Non-zero values remain probabilistic as implemented in ConstraintFilter.)
            bool hardRejectSiteOscillation = _config.OscillationAllowance <= 0.0f;
            bool hardRejectSmoothHillContours = _config.SmoothHillContourLimit >= 2;
            bool hardRejectRepeatedPatterns3To5 = _config.RepeatedPatternAllowance <= 0.0f;
            bool hardRejectConsecutiveLeapsInStrictMode = _config.ConsecutiveLeapsAllowance <= 0.0f;
            bool hardRejectUnhealedLeapsInStrictMode = _config.UnhealedLeapsAllowance <= 0.0f;

            var materialGenerator = new StochasticChantMaterialGenerator(_config);

            var context = new Services.GenerationContext
            {
                StartMeasure = 1,
                EndMeasure = _config.PhrasePlan.NumPhrases,
                TargetChannels = new List<int> { 0 }
            };

            context.Parameters[StochasticChantCompositionGenerator.GenerationModeParameterKey] = "Exploratory";
            
            // When seed is locked, use a fixed nonce to ensure identical results
            // When unlocked, increment nonce for variation
            int nonceToUse = _lockSeed ? 0 : unchecked(++_generationNonce);
            context.Parameters[StochasticChantCompositionGenerator.GenerationNonceParameterKey] = nonceToUse;

            var result = await _generationCoordinator.ExecuteMaterialGeneratorAsync(materialGenerator, context);

            if (result.Success)
            {
                // Reuse existing UI preview: degrees.
                var bridge = new Services.GenerationResult();
                foreach (var kvp in result.AdditionalData)
                    bridge.AdditionalData[kvp.Key] = kvp.Value;

                _currentMelody = ExtractMelodyFromResult(bridge);
                UpdateStatus($"Generated {_currentMelody.Count} notes successfully");
            }
            else
            {
                throw new InvalidOperationException(result.ErrorMessage ?? "Unknown error");
            }
        }

        private void GenerateAdditionalNotes()
        {
            // In real-time mode, extend the current melody by a few notes
            var proposer = new CandidateProposer(_config.Mode, _config.LeapPolicy);
            bool hardRejectSiteOscillation = _config.OscillationAllowance <= 0.0f;
            bool hardRejectSmoothHillContours = _config.SmoothHillContourLimit >= 2;
            bool hardRejectRepeatedPatterns3To5 = _config.RepeatedPatternAllowance <= 0.0f;
            bool hardRejectConsecutiveLeapsInStrictMode = _config.ConsecutiveLeapsAllowance <= 0.0f;
            bool hardRejectUnhealedLeapsInStrictMode = _config.UnhealedLeapsAllowance <= 0.0f;

            var filter = new ConstraintFilter(
                _config.Mode,
                _config.LeapPolicy,
                maxRepeatRun: _config.MaxRepeatRun,
                hardRejectSiteOscillation: hardRejectSiteOscillation,
                hardRejectAmbitusViolation: _config.HardRejectAmbitusViolation,
                hardRejectMaxRepeatRunExceeded: _config.HardRejectMaxRepeatRunExceeded,
                hardRejectMaxLeapSizeExceeded: _config.HardRejectMaxLeapSizeExceeded,
                hardRejectForbiddenDegrees: _config.HardRejectForbiddenDegrees,
                hardRejectSmoothHillContours: hardRejectSmoothHillContours,
                hardRejectRepeatedPatterns3To5: hardRejectRepeatedPatterns3To5,
                hardRejectConsecutiveLeapsInStrictMode: hardRejectConsecutiveLeapsInStrictMode,
                hardRejectUnhealedLeapsInStrictMode: hardRejectUnhealedLeapsInStrictMode,
                hardRejectUnreachableCadence: _config.HardRejectUnreachableCadence,
                oscillationAllowance: _config.OscillationAllowance,
                smoothHillContourLimit: _config.SmoothHillContourLimit,
                repeatedPatternAllowance: _config.RepeatedPatternAllowance,
                consecutiveLeapsAllowance: _config.ConsecutiveLeapsAllowance,
                unhealedLeapsAllowance: _config.UnhealedLeapsAllowance,
                maxDirectionalRun: _config.MaxDirectionalRun);

            var scorer = new ScoringModel(_config.Mode, _config.LeapPolicy, _config.Weights);
            var selector = new StochasticSelector(_config.Seed);

            int notesToAdd = 5;  // Add 5 more notes

            for (int i = 0; i < notesToAdd; i++)
            {
                int currentDegree = _currentMelody.Count > 0 ? _currentMelody[^1] : _config.Mode.Final;

                var candidates = proposer.ProposeCandidates(currentDegree);

                var genContext = new StochasticChantPitchContext
                {
                    History = new List<int>(_currentMelody),
                    CurrentPhraseIndex = 0,
                    CurrentZone = PhraseZone.Recitation,
                    PhrasePosition = 0.5f,
                    StepsSinceLastLeap = int.MaxValue,
                    RequiredStepwiseWindow = 0
                };

                var validCandidates = filter.FilterCandidates(candidates, genContext);

                if (validCandidates.Count == 0)
                {
                    validCandidates = new List<int> { currentDegree };
                }

                var scored = validCandidates.Select(c => scorer.ScoreCandidate(c, genContext)).ToList();
                var selection = selector.Select(scored);

                _currentMelody.Add(selection.Selected.Degree);
            }

            UpdateStatus($"Extended melody to {_currentMelody.Count} notes");
        }

        private List<int> ExtractMelodyFromResult(Services.GenerationResult result)
        {
            if (result.AdditionalData.TryGetValue("MelodyDegrees", out var value) && value is List<int> degrees)
                return degrees;

            if (result.AdditionalData.TryGetValue("MelodyDegrees", out value) && value is int[] degreeArray)
                return degreeArray.ToList();

            if (result.AdditionalData.TryGetValue("MelodyDegrees", out value) && value is IEnumerable<int> degreeEnumerable)
                return degreeEnumerable.ToList();

            // Fallback (legacy/stub) to avoid hard-failing older generators/results.
            var random = new Random(_config.Seed);
            var melody = new List<int>();

            int current = 0;  // Start on final
            for (int i = 0; i < 30; i++)
            {
                var next = random.Next(-1, 2);  // Simple step motion
                current = Math.Clamp(current + next, _config.Mode.AmbitusLow, _config.Mode.AmbitusHigh);
                melody.Add(current);
            }

            return melody;
        }

        private void DisplayMelody()
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() => DisplayMelody());
                return;
            }

            if (_currentMelody.Count == 0)
            {
                UpdateStatus("No melody generated.");
                return;
            }
        }

        private void UpdateStatus(string message)
        {
            // The shared status bar was removed; status text is intentionally
            // dropped on the floor here. Kept as a method so the existing call
            // sites continue to compile and so a future re-introduction of a
            // status surface only needs to fill this in.
            _ = message;
        }

        private void ApplyCorpusDerivedModeProfileDefaults(int modeNumber, bool syncUi)
        {
            try
            {
                var defaults = CorpusDerivedEmbeddedModeDefaults.GetOrThrow(modeNumber);

                _config.Mode.ModeNumber = defaults.ModeNumber;
                _config.Mode.IsAuthentic = defaults.IsAuthentic;
                _config.Mode.Final = defaults.Final;
                _config.Mode.Dominant = defaults.Dominant;
                _config.Mode.AmbitusLow = defaults.AmbitusLow;
                _config.Mode.AmbitusHigh = defaults.AmbitusHigh;
                _config.Mode.PreferredDegrees = new Dictionary<int, float>(defaults.PreferredDegrees);
                _config.Mode.AvoidedDegrees = new Dictionary<int, float>(defaults.AvoidedDegrees);
                _config.Mode.IncipitPreferredDegrees = new Dictionary<int, float>(defaults.IncipitPreferredDegrees);
                _config.Mode.RecitingTonePolicy = defaults.RecitingTonePolicy ?? new RecitingTonePolicy();

                if (syncUi)
                {
                    ModeProfileEditor.ModeProfile = _config.Mode;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Corpus-derived mode defaults unavailable: {ex.Message}");
            }
        }

        private void ApplyCorpusDerivedConstraintDefaults(int modeNumber, bool syncUi)
        {
            try
            {
                var derived = CorpusDerivedConstraintDefaultsProvider.GetForModeOrFallback(modeNumber);

                _config.OscillationAllowance = derived.OscillationAllowance;
                _config.SmoothHillContourLimit = derived.SmoothHillContourLimit;
                _config.RepeatedPatternAllowance = derived.RepeatedPatternAllowance;
                _config.ConsecutiveLeapsAllowance = derived.ConsecutiveLeapsAllowance;
                _config.UnhealedLeapsAllowance = derived.UnhealedLeapsAllowance;
                _config.MaxDirectionalRun = derived.MaxDirectionalRun;
                _config.ExceedUpperLimitProbability = derived.PercentAboveDominant;

                if (syncUi)
                {
                    SyncUiFromConfig();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Corpus constraint defaults unavailable: {ex.Message}");
            }
        }

        private void ApplyCorpusDerivedLeapAndScoringDefaults(int modeNumber, bool syncUi)
        {
            try
            {
                _config.LeapPolicy = CorpusDerivedLeapPolicyProvider.GetForModeOrFallback(modeNumber);
                _config.Weights = CorpusDerivedScoringWeightsProvider.GetForModeOrFallback(modeNumber);

                if (syncUi)
                {
                    SyncUiFromConfig();
                }

                UpdateAnalysisPanel();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Corpus leap/scoring defaults unavailable: {ex.Message}");
            }
        }

        private void ApplyModeToExtremaEditor()
        {
            var extremaEditor = _formControl?.ExtremaFunctionEditorControl;
            if (extremaEditor == null || _config?.Mode == null) return;

            const int ambitusPadding = 5;
            int finalMidi = _basePitch + _config.Mode.Final;
            int ambitusHighMidi = Math.Clamp(finalMidi + _config.Mode.AmbitusHigh, 0, 127);
            int ambitusLowMidi = Math.Clamp(finalMidi + _config.Mode.AmbitusLow, 0, 127);
            int topMidi = Math.Clamp(finalMidi + _config.Mode.AmbitusHigh + ambitusPadding, 0, 127);
            int bottomMidi = Math.Clamp(finalMidi + _config.Mode.AmbitusLow - ambitusPadding, 0, 127);

            extremaEditor.ApplyModeContext(
                _config.Mode.ModeNumber,
                _config.Mode.ModeName,
                _config.Mode.IsAuthentic,
                finalMidi,
                topMidi,
                bottomMidi,
                ambitusHighMidi,
                ambitusLowMidi);
        }

        private void SyncUiFromConfig()
        {
            if (_config == null) return;
            if (_isSyncingUi) return;

            try
            {
                _isSyncingUi = true;

                // Leap policy
                if (_config.LeapPolicy != null)
                {
                    if (StrictModeCheckBox != null)
                        StrictModeCheckBox.IsChecked = _config.LeapPolicy.StrictMode;

                    if (SmallLeapPenaltySlider != null)
                        SmallLeapPenaltySlider.Value = _config.LeapPolicy.SmallLeapPenalty;
                    if (MediumLeapPenaltySlider != null)
                        MediumLeapPenaltySlider.Value = _config.LeapPolicy.MediumLeapPenalty;
                    if (LargeLeapPenaltySlider != null)
                        LargeLeapPenaltySlider.Value = _config.LeapPolicy.LargeLeapPenalty;
                    if (UnhealedLeapPenaltySlider != null)
                        UnhealedLeapPenaltySlider.Value = _config.LeapPolicy.UnhealedLeapPenalty;
                    if (MaxAllowedLeapSizeSlider != null)
                        MaxAllowedLeapSizeSlider.Value = _config.LeapPolicy.MaxAllowedLeapSize;
                }

                // Weights / motion / modal
                if (_config.Weights != null)
                {
                    if (StepBonusSlider != null) StepBonusSlider.Value = _config.Weights.StepBonus;
                    if (DirectionChangePenaltySlider != null) DirectionChangePenaltySlider.Value = _config.Weights.DirectionChangePenalty;
                    if (NewExtremePenaltySlider != null) NewExtremePenaltySlider.Value = _config.Weights.NewExtremePenalty;
                    if (DirectionalRunBonusSlider != null) DirectionalRunBonusSlider.Value = _config.Weights.DirectionalRunBonus;
                }

                // Ceiling policy now via distribution control
                if (CeilingPolicyDistribution != null)
                {
                    CeilingPolicyDistribution.PrimaryParameterValue = _config.Mode.Dominant + _config.DegreesAboveDominantLimit;
                    CeilingPolicyDistribution.SecondaryParameterValue = _config.ExceedUpperLimitProbability * 10.0; // Map probability to spread
                    CeilingPolicyDistribution.LowerBoundValue = _config.Mode.Dominant;
                    CeilingPolicyDistribution.UpperBoundValue = _config.Mode.AmbitusHigh;
                }

                // Phrase style
                if (PhraseStyleComboBox != null)
                {
                    int idx = (int)_config.PhraseStyle;
                    if (idx >= 0 && idx < PhraseStyleComboBox.Items.Count)
                        PhraseStyleComboBox.SelectedIndex = idx;
                }

                // Pattern/contour
                if (MaxRepeatRunSlider != null) MaxRepeatRunSlider.Value = _config.MaxRepeatRun;
                if (OscillationAllowanceSlider != null) OscillationAllowanceSlider.Value = _config.OscillationAllowance;
                if (SmoothHillContourLimitSlider != null) SmoothHillContourLimitSlider.Value = _config.SmoothHillContourLimit;
                if (RepeatedPatternAllowanceSlider != null) RepeatedPatternAllowanceSlider.Value = _config.RepeatedPatternAllowance;
                if (ConsecutiveLeapsAllowanceSlider != null) ConsecutiveLeapsAllowanceSlider.Value = _config.ConsecutiveLeapsAllowance;
                if (UnhealedLeapsAllowanceSlider != null) UnhealedLeapsAllowanceSlider.Value = _config.UnhealedLeapsAllowance;
                if (MaxDirectionalRunSlider != null) MaxDirectionalRunSlider.Value = _config.MaxDirectionalRun;

                // Hard constraints are always enforced
                if (HardRejectAmbitusViolationCheckBox != null) HardRejectAmbitusViolationCheckBox.IsChecked = true;
                if (HardRejectMaxRepeatRunExceededCheckBox != null) HardRejectMaxRepeatRunExceededCheckBox.IsChecked = true;
                if (HardRejectMaxLeapSizeExceededCheckBox != null) HardRejectMaxLeapSizeExceededCheckBox.IsChecked = true;
                if (HardRejectForbiddenDegreesCheckBox != null) HardRejectForbiddenDegreesCheckBox.IsChecked = true;
                if (HardRejectUnreachableCadenceCheckBox != null) HardRejectUnreachableCadenceCheckBox.IsChecked = true;

                // Cadence
                if (CadenceWindowSlider != null) CadenceWindowSlider.Value = _config.CadenceWindowK;
                if (CadenceExactMatchCheckBox != null) CadenceExactMatchCheckBox.IsChecked = _config.CadenceMustMatchExactly;

                // Verbose logging
                if (VerboseLoggingCheckBox != null) VerboseLoggingCheckBox.IsChecked = _config.VerboseLogging;

                // Incipit constraints
                if (ModeProfileEditor != null)
                {
                    ModeProfileEditor.AvoidSubtonicInIncipit = _config.AvoidSubtonicInIncipit;
                    ModeProfileEditor.IncipitWindowSize = _config.IncipitWindowSize;
                }

                // Reciting tone policy
                if (RecitingTonePolicyControl != null && _config.Mode?.RecitingTonePolicy != null)
                {
                    RecitingTonePolicyControl.LoadData(_config.Mode.RecitingTonePolicy);
                }
            }
            finally
            {
                _isSyncingUi = false;
            }
        }

        private void ApplyUiToConfig()
        {
            if (_config == null) return;
            if (_isSyncingUi) return;

            // Sync mode profile editor changes to config (includes Dominant, Ambitus, etc.)
            // If validation fails, still keep whatever ModeProfile is present so Dominant changes propagate.
            UpdateModeProfileSummary();
            if (ModeProfileEditor?.ModeProfile != null)
            {
                _config.Mode = ModeProfileEditor.ModeProfile;
            }

            // Leap policy
            if (_config.LeapPolicy != null)
            {
                _config.LeapPolicy.StrictMode = StrictModeCheckBox.IsChecked == true;

                _config.LeapPolicy.SmallLeapPenalty = (float)SmallLeapPenaltySlider.Value;
                _config.LeapPolicy.MediumLeapPenalty = (float)MediumLeapPenaltySlider.Value;
                _config.LeapPolicy.LargeLeapPenalty = (float)LargeLeapPenaltySlider.Value;
                _config.LeapPolicy.UnhealedLeapPenalty = (float)UnhealedLeapPenaltySlider.Value;
                _config.LeapPolicy.MaxAllowedLeapSize = (int)MaxAllowedLeapSizeSlider.Value;
            }

            // Weights
            if (_config.Weights != null)
            {
                _config.Weights.StepBonus = (float)StepBonusSlider.Value;
                _config.Weights.DirectionChangePenalty = (float)DirectionChangePenaltySlider.Value;
                _config.Weights.NewExtremePenalty = (float)NewExtremePenaltySlider.Value;
                _config.Weights.DirectionalRunBonus = (float)DirectionalRunBonusSlider.Value;
            }

            // Pattern/contour
            _config.MaxRepeatRun = (int)MaxRepeatRunSlider.Value;
            _config.OscillationAllowance = (float)OscillationAllowanceSlider.Value;
            _config.SmoothHillContourLimit = (int)SmoothHillContourLimitSlider.Value;
            _config.RepeatedPatternAllowance = (float)RepeatedPatternAllowanceSlider.Value;
            _config.ConsecutiveLeapsAllowance = (float)ConsecutiveLeapsAllowanceSlider.Value;
            _config.UnhealedLeapsAllowance = (float)UnhealedLeapsAllowanceSlider.Value;
            _config.MaxDirectionalRun = (int)MaxDirectionalRunSlider.Value;

            // Ceiling policy from distribution control
            if (CeilingPolicyDistribution != null)
            {
                int ceiling = (int)CeilingPolicyDistribution.PrimaryParameterValue;
                int dominant = (int)CeilingPolicyDistribution.LowerBoundValue;
                double flex = CeilingPolicyDistribution.SecondaryParameterValue;
                
                _config.DegreesAboveDominantLimit = ceiling - dominant;
                _config.ExceedUpperLimitProbability = (float)(flex / 10.0); // Map spread back to probability
                _config.ReturnToDominantDecayBiasStrength = (float)(3.0 - flex); // Higher flex = lower return bias
                _config.ReturnToDominantDecayRate = 0.6f;
            }
            _config.EnableReturnToDominantDecayBias = _config.ReturnToDominantDecayBiasStrength > 0.0f;

            // Phrase style
            if (PhraseStyleComboBox?.SelectedItem is ComboBoxItem item && item.Tag is string tagStr)
            {
                _config.PhraseStyle = tagStr switch
                {
                    "Melodic" => PhraseStyle.Melodic,
                    "Recitative" => PhraseStyle.Recitative,
                    "Mixed" => PhraseStyle.Mixed,
                    _ => PhraseStyle.Melodic
                };
            }

            // Hard constraints: always enforced
            _config.HardRejectAmbitusViolation = true;
            _config.HardRejectMaxRepeatRunExceeded = true;
            _config.HardRejectMaxLeapSizeExceeded = true;
            _config.HardRejectForbiddenDegrees = true;
            _config.HardRejectUnreachableCadence = true;

            // Cadence
            _config.CadenceWindowK = (int)CadenceWindowSlider.Value;
            _config.CadenceMustMatchExactly = CadenceExactMatchCheckBox.IsChecked == true;

            // Logging
            _config.VerboseLogging = VerboseLoggingCheckBox.IsChecked == true;

            // Incipit constraints from ModeProfileEditor
            if (ModeProfileEditor != null)
            {
                _config.AvoidSubtonicInIncipit = ModeProfileEditor.AvoidSubtonicInIncipit;
                _config.IncipitWindowSize = ModeProfileEditor.IncipitWindowSize;
            }

            // Reciting tone policy from dedicated editor
            if (RecitingTonePolicyControl != null)
            {
                _config.Mode.RecitingTonePolicy = RecitingTonePolicyControl.GetData();
            }

            _evaluator = new StochasticChantEvaluator(_config);
        }
        private async Task PlayMelodyThroughSoundfont()
        {
            if (_currentMelody.Count == 0 || _soundfontPlayer == null)
                return;

            _playbackCancellation?.Cancel();
            _playbackCancellation = new CancellationTokenSource();

            var noteDuration = System.TimeSpan.FromMilliseconds(NoteDurationSlider.Value);
            var velocity = VelocitySlider != null ? (int)VelocitySlider.Value : 80;

            int finalMidiPitch = _basePitch;
            var midiPitches = Zylafaun.Services.Generators.GregorianChant.ModalPitchMapper.DegreesToMidiPitches(_config.Mode.ModeNumber, _currentMelody, finalMidiPitch);

            await _soundfontPlayer.PlayScheduledAsync(
                Services.Playback.PerformanceTimeConverter.FromPitchSequence(midiPitches, noteDuration, channel: 0, velocity: velocity),
                _playbackCancellation.Token);
        }

        private int ConvertDegreeToMidiPitch(int degree)
        {
            return _basePitch + degree;
        }

        private void UpdateModeProfileSummary()
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() => UpdateModeProfileSummary());
                return;
            }

            // Sync changes from embedded control back to config.
            // Always defer to the user-edited ModeProfile (even if validation fails),
            // because user edits should override corpus/theory defaults.
            if (ModeProfileEditor != null)
            {
                ModeProfileEditor.ValidateAndSave(out _); // best-effort validation, non-blocking
                var editedProfile = ModeProfileEditor.GetModeProfile();
                if (editedProfile != null)
                {
                    _config.Mode = editedProfile;
                    _evaluator = new StochasticChantEvaluator(_config);
                }
            }
        }



        private void BrowseSoundfontButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "SoundFont Files (*.sf2)|*.sf2|All Files (*.*)|*.*",
                Title = "Select SoundFont File"
            };

            if (dialog.ShowDialog() == true)
            {
                string soundfontPath = dialog.FileName;

                if (_soundfontPlayer?.Initialize(soundfontPath) == true)
                {
                    SoundfontPathTextBox.Text = soundfontPath;

                    var store = new SharedSettingsStore();
                    var settings = store.Load();
                    settings.ChantSoundfontPath = soundfontPath;
                    store.Save(settings);

                    UpdateStatus($"Loaded soundfont: {System.IO.Path.GetFileName(soundfontPath)}");
                }
                else
                {
                    UpdateStatus("Failed to load soundfont");
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show("Failed to load the selected soundfont file.", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void InstrumentComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_soundfontPlayer?.IsInitialized != true) return;
            if (InstrumentComboBox.SelectedItem == null) return;

            dynamic selected = InstrumentComboBox.SelectedItem;
            int program = selected.Program;

            _soundfontPlayer.SetProgram(0, program);

            var store = new SharedSettingsStore();
            var settings = store.Load();
            settings.ChantProgram = program;
            store.Save(settings);

            UpdateStatus($"Instrument changed to program {program}");
        }

        private void BasePitchTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isSyncingUi) return;
            if (int.TryParse(BasePitchTextBox.Text, out int pitch))
            {
                _basePitch = Math.Clamp(pitch, 0, 127);

                var store = new SharedSettingsStore();
                var settings = store.Load();
                settings.ChantBasePitch = _basePitch;
                store.Save(settings);

                ApplyModeToExtremaEditor();
            }
        }

        // ===== Configuration Change Handlers =====

        private void ApplyModePreset(ModePresetCatalog.ModePresetItem item)
        {
            _config.Mode = item.Profile;
            ApplyCorpusDerivedModeProfileDefaults(_config.Mode.ModeNumber, syncUi: false);
            ApplyCorpusDerivedConstraintDefaults(_config.Mode.ModeNumber, syncUi: false);
            ApplyCorpusDerivedLeapAndScoringDefaults(_config.Mode.ModeNumber, syncUi: false);
            ModeProfileEditor.ModeProfile = _config.Mode;
            try
            {
                _suppressModePresetChange = true;
                if (!ReferenceEquals(ModeProfileEditor.SelectedModePreset, item))
                {
                    ModeProfileEditor.SelectedModePreset = item;
                }
                ModeProfileEditor.ModeIsAssigned = true;
            }
            finally
            {
                _suppressModePresetChange = false;
            }

            UpdateModeProfileSummary();
            SyncUiFromConfig();
            UpdateAnalysisPanel();
            UpdateStatus($"Mode changed to {item.DisplayName} (corpus defaults applied)");
            ApplyModeToExtremaEditor();

            _modeSelected = true;
            UnlockGroupsAfterModeSelected();
        }

        private void ResetModeSelection()
        {
            _modeSelected = false;
            ModeProfileEditor.ModeProfile = null;
            try
            {
                _suppressModePresetChange = true;
                ModeProfileEditor.SelectedModePreset = null;
            }
            finally
            {
                _suppressModePresetChange = false;
            }
            ModeProfileEditor.ModeIsAssigned = false;
            ModeProfileEditor.ClearFields();
            LockGroupsUntilModeSelected();
        }

        // Stub: PhrasePlanComboBox_SelectionChanged removed - will be reimplemented when the Form drawer is completed

        private void PhraseStyleComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isSyncingUi) return;
            if (_config == null) return;
            if (PhraseStyleComboBox?.SelectedItem is not ComboBoxItem item) return;

            var style = (item.Tag as string) switch
            {
                "Melodic" => PhraseStyle.Melodic,
                "Recitative" => PhraseStyle.Recitative,
                "Mixed" => PhraseStyle.Mixed,
                _ => PhraseStyle.Melodic
            };

            _config.PhraseStyle = style;
            UpdateStatus($"Phrase style changed to {style}");
        }

        private void StrictModeCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (_isSyncingUi) return;
            if (_config?.LeapPolicy == null) return;

            ApplyUiToConfig();
            UpdateStatus(_config.LeapPolicy.StrictMode ? "Strict mode enabled (hard constraints)" : "Soft mode enabled (penalties)");
        }

        private void LeapPenaltySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isSyncingUi) return;
            ApplyUiToConfig();
        }

        private void MotionSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isSyncingUi) return;
            ApplyUiToConfig();
        }

        private void ModalSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isSyncingUi) return;
            ApplyUiToConfig();
        }

        private void UpperLimitSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isSyncingUi) return;
            ApplyUiToConfig();
        }

        private void MaxAllowedLeapSizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isSyncingUi) return;
            ApplyUiToConfig();
        }

        private void MaxRepeatRunSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isSyncingUi) return;
            ApplyUiToConfig();
        }

        private void AdvancedScoring_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isSyncingUi) return;

            if (_config?.Weights == null) return;

            _config.RangeCompressionBias = (float)RangeCompressionSlider.Value;
            if (_config.IntervalCost != null)
            {
                _config.IntervalCost[0] = (float)RepeatPenaltySlider.Value;
            }

            if (_config.Mode?.RecitingTonePolicy != null)
            {
                _config.Mode.RecitingTonePolicy.RecitationStabilityBonus = (float)RecitationStabilitySlider.Value;
            }

            _evaluator = new StochasticChantEvaluator(_config);
        }

        private void CadenceConfig_ValueChanged(object sender, RoutedEventArgs e)
        {
            if (_isSyncingUi) return;
            ApplyUiToConfig();
        }

        private void CadenceConfig_CheckChanged(object sender, RoutedEventArgs e)
        {
            if (_isSyncingUi) return;
            ApplyUiToConfig();
        }

        private void PatternContourSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isSyncingUi) return;
            ApplyUiToConfig();
        }

        private void VerboseLogging_Changed(object sender, RoutedEventArgs e)
        {
            if (_isSyncingUi) return;
            ApplyUiToConfig();
            UpdateStatus($"Verbose logging {(_config.VerboseLogging ? "enabled" : "disabled")}");
        }

        private void HardConstraintToggle_Changed(object sender, RoutedEventArgs e)
        {
            if (_isSyncingUi) return;

            // Sliders are always enforced; hard-constraint gating is not user-toggleable.
            // If the user clicks these, snap the UI back to enforced state.
            ApplyUiToConfig();
            SyncUiFromConfig();
        }
    }
}
