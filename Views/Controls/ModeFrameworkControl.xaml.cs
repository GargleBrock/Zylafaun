using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Mode/Framework tab content: Basic Properties, Participating Tones,
    /// Degree Probabilities, Cadence Sets, and Openings.
    /// </summary>
    public partial class ModeFrameworkControl : UserControl
    {
        private bool _suppressAutoExpand = true;
        private bool _ignoreNextSelection;

        #region Dependency Properties

        public static readonly DependencyProperty ModeProfileProperty =
            DependencyProperty.Register(
                nameof(ModeProfile),
                typeof(ModeProfile),
                typeof(ModeFrameworkControl),
                new PropertyMetadata(null, OnModeProfileChanged));

        public static readonly DependencyProperty TonicNameProperty =
            DependencyProperty.Register(
                nameof(TonicName),
                typeof(string),
                typeof(ModeFrameworkControl),
                new PropertyMetadata("D", OnTonicNameChanged));

        public static readonly DependencyProperty ModeIsAssignedProperty =
            DependencyProperty.Register(
                nameof(ModeIsAssigned),
                typeof(bool),
                typeof(ModeFrameworkControl),
                new PropertyMetadata(false));

        public static readonly DependencyProperty ModePresetsSourceProperty =
            DependencyProperty.Register(
                nameof(ModePresetsSource),
                typeof(object),
                typeof(ModeFrameworkControl),
                new PropertyMetadata(null));

        public static readonly DependencyProperty SelectedModePresetProperty =
            DependencyProperty.Register(
                nameof(SelectedModePreset),
                typeof(object),
                typeof(ModeFrameworkControl),
                new PropertyMetadata(null, OnSelectedModePresetChanged));

        public ModeProfile? ModeProfile
        {
            get => (ModeProfile?)GetValue(ModeProfileProperty);
            set => SetValue(ModeProfileProperty, value);
        }

        public string TonicName
        {
            get => (string)GetValue(TonicNameProperty);
            set => SetValue(TonicNameProperty, value);
        }

        public bool ModeIsAssigned
        {
            get => (bool)GetValue(ModeIsAssignedProperty);
            set => SetValue(ModeIsAssignedProperty, value);
        }

        public object? ModePresetsSource
        {
            get => GetValue(ModePresetsSourceProperty);
            set => SetValue(ModePresetsSourceProperty, value);
        }

        public object? SelectedModePreset
        {
            get => GetValue(SelectedModePresetProperty);
            set => SetValue(SelectedModePresetProperty, value);
        }

        // ===== INCIPIT CONSTRAINT PROPERTIES =====

        /// <summary>
        /// Gets or sets whether to avoid degree -2 (subtonic) in the incipit window.
        /// </summary>
        public bool AvoidSubtonicInIncipit
        {
            get => AvoidSubtonicCheckBox?.IsChecked == true;
            set
            {
                if (AvoidSubtonicCheckBox != null)
                    AvoidSubtonicCheckBox.IsChecked = value;
            }
        }

        /// <summary>
        /// Gets or sets the incipit window size (number of notes).
        /// </summary>
        public int IncipitWindowSize
        {
            get
            {
                if (IncipitWindowTextBox != null && int.TryParse(IncipitWindowTextBox.Text, out int value))
                    return value;
                return 5; // default
            }
            set
            {
                if (IncipitWindowTextBox != null)
                    IncipitWindowTextBox.Text = value.ToString();
            }
        }

        #endregion

        #region Constructor

        public ModeFrameworkControl()
        {
            InitializeComponent();

            MainTabControl.SelectedIndex = 0;

            Loaded += (_, __) =>
            {
                _suppressAutoExpand = false;
            };

            // D489: the participating tone is read by the studio's next generation (a
            // recitation word may recite on it), so the field writes itself to the profile and
            // hands itself to ModeParticipatingTones as it is typed — the studio's Generate
            // does not run ValidateAndSave. Text that is not one whole number (or empty)
            // leaves both as they were.
            ParticipatingTonesTextBox.TextChanged += (_, __) =>
            {
                if (ModeProfile is null) return;
                string text = ParticipatingTonesTextBox.Text?.Trim() ?? "";
                System.Collections.Generic.HashSet<int> tones;
                if (text.Length == 0) tones = new();
                else if (int.TryParse(text, out int degree)) tones = new() { degree };
                else return;
                ModeProfile.ParticipatingTones = tones;
                global::Zylafaun.Services.Generators.GregorianChant.Modal.ModeParticipatingTones.Set(ModeProfile.ModeNumber, tones);
            };

            // Bubble cadence-list edits (add / edit / remove inside either editor) up
            // to interested hosts so they can immediately push the new lists into their
            // owning model/config. Without this, edits sit in the editor's local list
            // and only reach the config when something else triggers ApplyUiToConfig,
            // causing user changes to be lost on save in the meantime.
            FinalApproachSetEditor.DataChanged += (_, __) => CadenceSetChanged?.Invoke(this, EventArgs.Empty);
            MediationCadenceSetEditor.DataChanged += (_, __) => CadenceSetChanged?.Invoke(this, EventArgs.Empty);
        }

        private void ModePresetCombo_OnPreviewMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (sender is ComboBox combo && !combo.IsDropDownOpen)
            {
                combo.IsDropDownOpen = true;
                e.Handled = true;
            }
        }

        #endregion

        #region Event Handlers

        private void MainTabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // SelectionChanged bubbles: combo boxes and list boxes INSIDE a tab also
            // raise it. Only the TabControl's own tab switch matters here.
            if (!ReferenceEquals(e.OriginalSource, MainTabControl))
                return;

            if (_suppressAutoExpand)
                return;

            if (_ignoreNextSelection)
            {
                _ignoreNextSelection = false;
                return;
            }

            // Lock tabs beyond Basic until a mode is assigned. Tell the user why
            // instead of silently snapping back (which read as "the tab is broken").
            if (!ModeIsAssigned && MainTabControl.SelectedIndex > 0)
            {
                _ignoreNextSelection = true;
                MainTabControl.SelectedIndex = 0;

                // Show ONE warning box, DEFERRED out of the selection pipeline.
                // Showing the modal box synchronously here looped forever
                // (2026-07-17): the clicked TabItem keeps keyboard focus, closing
                // the box restores focus to it, and a WPF TabItem selects itself
                // on GotKeyboardFocus — re-entering this handler and opening the
                // next box (overlapping closes even stacked two boxes). Parking
                // focus on the Basic tab before showing removes the re-entry;
                // the flag collapses any queued repeats into a single box.
                if (_modeLockWarningShowing)
                    return;
                _modeLockWarningShowing = true;
                Dispatcher.BeginInvoke(new System.Action(() =>
                {
                    try
                    {
                        if (MainTabControl.ItemContainerGenerator.ContainerFromIndex(0) is TabItem basicTab)
                            basicTab.Focus();
                        Dialogs.MessageBoxLite.Show(
                            "You have to select the Mode first. The other tabs edit features of the selected mode.",
                            "Select a Mode", Window.GetWindow(this));
                    }
                    finally
                    {
                        _modeLockWarningShowing = false;
                    }
                }), System.Windows.Threading.DispatcherPriority.Background);
                return;
            }
        }

        // True while the "Select a Mode" warning is queued or on screen — the guard
        // that keeps the tab lock from ever showing more than one box at a time.
        private bool _modeLockWarningShowing;

        #endregion

        #region Events

        public event EventHandler? ModePresetChanged;

        /// <summary>
        /// Raised when the user mutates either cadence list (Final Approach Set or
        /// Mediation Cadence Set). Hosts should subscribe and push the edits into the
        /// owning config so they are captured by the next asset save.
        /// </summary>
        public event EventHandler? CadenceSetChanged;

        #endregion

        #region Property Changed Handlers

        private static void OnModeProfileChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ModeFrameworkControl control && e.NewValue is ModeProfile profile)
            {
                control.LoadData(profile);
            }
            else if (d is ModeFrameworkControl controlClear && e.NewValue == null)
            {
                controlClear.ClearFields();
            }
        }

        private static void OnTonicNameChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ModeFrameworkControl control && control.ModeProfile != null)
            {
                control.UpdateModeContext();
            }
        }

        private static void OnSelectedModePresetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ModeFrameworkControl control)
            {
                control.ModeIsAssigned = e.NewValue != null;
                control.ModePresetChanged?.Invoke(control, EventArgs.Empty);
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Validates the current editor state and updates the ModeProfile.
        /// Returns true if validation succeeds.
        /// </summary>
        public bool ValidateAndSave(out string error)
        {
            error = string.Empty;

            if (ModeProfile == null)
            {
                error = "No ModeProfile is set.";
                return false;
            }

            // Mode number/name now come from selected preset (handled upstream)

            if (!int.TryParse(FinalTextBox.Text, out int final))
            {
                error = "Final must be a valid integer.";
                return false;
            }
            ModeProfile.Final = final;

            if (!int.TryParse(Tenor1TextBox.Text, out int dominant))
            {
                error = "Dominant must be a valid integer.";
                return false;
            }
            ModeProfile.Dominant = dominant;

            // Parse Participating Tone from the field. Empty = none.
            // Participating tones are SECONDARY to Final/Dominant/CadentialTarget. D489 (his
            // word, 2026-11-10): a recitation word may recite on a participating tone; its
            // first amendment: the old "NOT an alternative reciting tone" meant that the
            // Dominant always has precedence and occurs more often (Grammar.RecitationTally).
            // ModeParticipatingTones reads them for the next generation.
            // The data model is a HashSet<int> for spec-fidelity, but the UI is
            // intentionally restricted to at most ONE specifier per user preference.
            string ptText = ParticipatingTonesTextBox.Text?.Trim() ?? "";
            var participatingTones = new System.Collections.Generic.HashSet<int>();
            if (ptText.Length > 0)
            {
                if (!int.TryParse(ptText, out int degree))
                {
                    error = "Participating tone must be a single integer (or empty).";
                    return false;
                }
                participatingTones.Add(degree);
            }
            ModeProfile.ParticipatingTones = participatingTones;

            if (!int.TryParse(AmbitusHighTextBox.Text, out int ambitusHigh))
            {
                error = "Ambitus High must be a valid integer.";
                return false;
            }
            ModeProfile.AmbitusHigh = ambitusHigh;

            if (!int.TryParse(AmbitusLowTextBox.Text, out int ambitusLow))
            {
                error = "Ambitus Low must be a valid integer.";
                return false;
            }
            ModeProfile.AmbitusLow = ambitusLow;

            if (!TryParseUnitInterval(InitiumLeapFrequencyTextBox.Text, out float initiumLeapFreq))
            {
                error = "Initium leap frequency must be a number between 0.0 and 1.0.";
                return false;
            }
            ModeProfile.InitiumLeapFrequency = initiumLeapFreq;

            if (!TryParseUnitInterval(BoundaryLeapFrequencyTextBox.Text, out float boundaryLeapFreq))
            {
                error = "Boundary leap frequency must be a number between 0.0 and 1.0.";
                return false;
            }
            ModeProfile.BoundaryLeapFrequency = boundaryLeapFreq;

            ModeProfile.LeapDirectionBiasStrength = (float)Math.Clamp(LeapDirectionBiasStrengthSlider.Value, -1.0, 1.0);

            // Get histogram data and log it
            var histogramData = DegreeProbabilitiesEditor.GetData();
            System.Diagnostics.Debug.WriteLine($"[ModeFrameworkControl.ValidateAndSave] Histogram data ({histogramData.Count} entries):");
            foreach (var kvp in histogramData.OrderByDescending(x => x.Value).Take(5))
            {
                System.Diagnostics.Debug.WriteLine($"   degree {kvp.Key}: {kvp.Value:F4}");
            }
            ModeProfile.PreferredDegrees = histogramData;

            ModeProfile.AvoidedDegrees = new(); // No longer using separate avoided degrees
            ModeProfile.FinalApproachPatterns = FinalApproachSetEditor.GetData();
            ModeProfile.MediationCadencePatterns = MediationCadenceSetEditor.GetData();

            if (!ModeProfile.Validate(out string validationError))
            {
                error = $"ModeProfile validation failed: {validationError}";
                return false;
            }

            return true;
        }

        private void LeapDirectionBiasStrengthSlider_ValueChanged(object sender, System.Windows.RoutedPropertyChangedEventArgs<double> e)
            => UpdateLeapDirectionBiasReadout();

        private void UpdateLeapDirectionBiasReadout()
        {
            if (LeapDirectionBiasStrengthValueText != null && LeapDirectionBiasStrengthSlider != null)
                LeapDirectionBiasStrengthValueText.Text = LeapDirectionBiasStrengthSlider.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        }

        private static bool TryParseUnitInterval(string? text, out float value)
        {
            value = 0f;
            string trimmed = (text ?? string.Empty).Trim();
            if (trimmed.Length == 0) return true;
            if (!float.TryParse(trimmed, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsed))
                return false;
            if (parsed < 0f || parsed > 1f) return false;
            value = parsed;
            return true;
        }

        /// <summary>
        /// Deselect all tabs (used when collapsing the control).
        /// </summary>
        public void DeselectAllTabs()
        {
            MainTabControl.SelectedIndex = -1;
        }

        /// <summary>
        /// Selects the Basic Properties tab (index 0).
        /// </summary>
        public void SelectBasicPropertiesTab()
        {
            MainTabControl.SelectedIndex = 0;
        }

        /// <summary>
        /// Gets the current mode profile (for external access).
        /// </summary>
        public ModeProfile? GetModeProfile()
        {
            return ModeProfile;
        }

        /// <summary>D489 first amendment: the Participating field shows the participating tones
        /// in force for the shown mode (<c>ModeParticipatingTones</c>), and the shown profile
        /// takes them — after a generator version is reloaded, or a mode is loaded.</summary>
        public void ShowParticipatingTones()
        {
            if (ModeProfile is null) return;
            var tones = global::Zylafaun.Services.Generators.GregorianChant.Modal.ModeParticipatingTones.For(ModeProfile.ModeNumber);
            ModeProfile.ParticipatingTones = new System.Collections.Generic.HashSet<int>(tones);
            ParticipatingTonesTextBox.Text = tones.Count > 0 ? string.Join(", ", tones.OrderBy(d => d)) : "";
        }

        public void ClearFields()
        {
            ModePresetCombo.SelectedItem = null;
            FinalTextBox?.Clear();
            Tenor1TextBox?.Clear();
            ParticipatingTonesTextBox?.Clear();

            if (AmbitusHighTextBox != null)
                AmbitusHighTextBox.Clear();
            if (AmbitusLowTextBox != null)
                AmbitusLowTextBox.Clear();
            InitiumLeapFrequencyTextBox?.Clear();
            BoundaryLeapFrequencyTextBox?.Clear();

            if (LeapDirectionBiasStrengthSlider != null)
                LeapDirectionBiasStrengthSlider.Value = 1.0;
            if (DirectionBiasModeClassReadout != null)
                DirectionBiasModeClassReadout.Text = string.Empty;

            // Reset histogram to default range and uniform distribution
            if (DegreeProbabilitiesEditor != null)
            {
                DegreeProbabilitiesEditor.DomainMin = -4;
                DegreeProbabilitiesEditor.DomainMax = 7;
                DegreeProbabilitiesEditor.InitializeValues();
            }

            FinalApproachSetEditor?.LoadData(new());
            MediationCadenceSetEditor?.LoadData(new());

            // No mode chosen: the Cells tab shows all modes' sets again.
            if (CellsEditor != null)
                CellsEditor.ModeFilter = null;

            ModeIsAssigned = false;
        }

        /// <summary>
        /// Programmatically opens the mode preset combo box dropdown,
        /// selecting the Basic Properties tab first if needed.
        /// </summary>
        public void OpenModeCombo()
        {
            if (MainTabControl.SelectedIndex != 0)
                MainTabControl.SelectedIndex = 0;

            if (ModePresetCombo != null)
                ModePresetCombo.IsDropDownOpen = true;
        }

        /// <summary>
        /// Hands the Walker tab (D229) the suite root whose parameter record it
        /// edits. Called by the studio window at construction.
        /// </summary>
        public void SetWalkerTarget(ViewModels.ChantStudio.ChantSuiteNode? suiteRoot)
        {
            WalkerEditor.Target = suiteRoot;
            // D294 hundredth amendment: the Profile tab edits the same suite.
            ProfileEditor.Target = suiteRoot;
            // D572: and the Experimental tab.
            ExperimentalEditor.Target = suiteRoot;
        }

        #endregion

        #region Private Methods

        private void LoadData(ModeProfile profile)
        {
            ModePresetCombo.SelectedItem = SelectedModePreset;
            FinalTextBox.Text = profile.Final.ToString();
            Tenor1TextBox.Text = profile.Dominant.ToString();

            AmbitusHighTextBox.Text = profile.AmbitusHigh.ToString();
            AmbitusLowTextBox.Text = profile.AmbitusLow.ToString();

            InitiumLeapFrequencyTextBox.Text = profile.InitiumLeapFrequency.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            BoundaryLeapFrequencyTextBox.Text = profile.BoundaryLeapFrequency.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

            LeapDirectionBiasStrengthSlider.Value = Math.Clamp(profile.LeapDirectionBiasStrength, -1.0f, 1.0f);
            UpdateLeapDirectionBiasReadout();
            if (DirectionBiasModeClassReadout != null)
            {
                DirectionBiasModeClassReadout.Text = profile.IsAuthentic
                    ? "Active mode is authentic — full upward/downward energy table applies."
                    : "Active mode is plagal — reduced-magnitude direction table applies.";
            }

            // Show the mode's declared participating tones (comma-separated). Empty
            // when the mode declares none. Per spec, these are secondary modal degrees
            // available for local emphasis; they are NOT a single-value override.
            // D489 first amendment: what the generator reads (ModeParticipatingTones) is shown,
            // so a profile copy never shows tones other than the ones in force.
            ShowParticipatingTones();

            // Set histogram domain from ambitus
            DegreeProbabilitiesEditor.DomainMin = profile.AmbitusLow;
            DegreeProbabilitiesEditor.DomainMax = profile.AmbitusHigh;

            // Load degree probabilities from profile preferred degrees
            DegreeProbabilitiesEditor.LoadData(profile.PreferredDegrees);

            ModeIsAssigned = SelectedModePreset != null || profile != null;

            // Restrict the Cells tab to the chosen mode's cell sets.
            CellsEditor.ModeFilter = profile.ModeNumber;

            UpdateModeContext();

            FinalApproachSetEditor.LoadData(profile.FinalApproachPatterns);
            MediationCadenceSetEditor.LoadData(profile.MediationCadencePatterns);
        }

        private void UpdateModeContext()
        {
            if (ModeProfile == null) return;

            string finalNoteName = CalculateNoteName(ModeProfile.Final, TonicName);
            FinalApproachSetEditor.SetModeContext(ModeProfile.ModeName, TonicName, finalNoteName);
            MediationCadenceSetEditor.SetModeContext(ModeProfile.ModeName, TonicName, finalNoteName);
        }

        private void TextBox_OnPreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
        {
            e.Handled = true;
        }

        /// <summary>
        /// Calculate note name from interval relative to tonic (matches ChantIntervalNotationControl logic).
        /// </summary>
        private static string CalculateNoteName(int interval, string tonicName)
        {
            string[] noteNames = { "C", "D", "E", "F", "G", "A", "B" };

            int tonicIndex = 0;
            for (int i = 0; i < noteNames.Length; i++)
            {
                if (noteNames[i].Equals(tonicName, System.StringComparison.OrdinalIgnoreCase))
                {
                    tonicIndex = i;
                    break;
                }
            }

            int targetIndex = (tonicIndex + interval) % noteNames.Length;
            if (targetIndex < 0)
                targetIndex += noteNames.Length;

            return noteNames[targetIndex];
        }

        private void LoadDefaultsButton_Click(object sender, RoutedEventArgs e)
        {
            if (ModeProfile == null)
                return;

            var defaults = CorpusDerivedEmbeddedModeDefaults.GetOrThrow(ModeProfile.ModeNumber);

            DegreeProbabilitiesEditor.DomainMin = defaults.AmbitusLow;
            DegreeProbabilitiesEditor.DomainMax = defaults.AmbitusHigh;
            DegreeProbabilitiesEditor.LoadData(defaults.PreferredDegrees);
        }

        #endregion
    }
}
