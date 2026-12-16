using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Thin shell hosting ModeFrameworkControl.
    /// Provides expand/collapse behavior and exposes the inner control's public API.
    /// </summary>
    public partial class ModeProfileEditorControl : UserControl
    {
        private readonly ModeFrameworkControl _modeFramework;

        #region Dependency Properties

        public static readonly DependencyProperty ModeProfileProperty =
            DependencyProperty.Register(
                nameof(ModeProfile),
                typeof(ModeProfile),
                typeof(ModeProfileEditorControl),
                new PropertyMetadata(null));

        public static readonly DependencyProperty TonicNameProperty =
            DependencyProperty.Register(
                nameof(TonicName),
                typeof(string),
                typeof(ModeProfileEditorControl),
                new PropertyMetadata("D"));

        public static readonly DependencyProperty IsExpandedProperty =
            DependencyProperty.Register(
                nameof(IsExpanded),
                typeof(bool),
                typeof(ModeProfileEditorControl),
                new PropertyMetadata(false, OnIsExpandedChanged));

        public static readonly DependencyProperty ModeIsAssignedProperty =
            DependencyProperty.Register(
                nameof(ModeIsAssigned),
                typeof(bool),
                typeof(ModeProfileEditorControl),
                new PropertyMetadata(false));

        public static readonly DependencyProperty ModePresetsSourceProperty =
            DependencyProperty.Register(
                nameof(ModePresetsSource),
                typeof(object),
                typeof(ModeProfileEditorControl),
                new PropertyMetadata(null));

        public static readonly DependencyProperty SelectedModePresetProperty =
            DependencyProperty.Register(
                nameof(SelectedModePreset),
                typeof(object),
                typeof(ModeProfileEditorControl),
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

        public bool IsExpanded
        {
            get => (bool)GetValue(IsExpandedProperty);
            set => SetValue(IsExpandedProperty, value);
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

        #endregion

        #region Pass-through to ModeFrameworkControl

        public bool AvoidSubtonicInIncipit
        {
            get => _modeFramework.AvoidSubtonicInIncipit;
            set => _modeFramework.AvoidSubtonicInIncipit = value;
        }

        public int IncipitWindowSize
        {
            get => _modeFramework.IncipitWindowSize;
            set => _modeFramework.IncipitWindowSize = value;
        }

        #endregion

        #region Constructor

        public ModeProfileEditorControl()
        {
            InitializeComponent();

            _modeFramework = new ModeFrameworkControl();

            // Bind dependency properties from this shell to the inner control
            _modeFramework.SetBinding(ModeFrameworkControl.ModePresetsSourceProperty,
                new Binding(nameof(ModePresetsSource)) { Source = this });
            _modeFramework.SetBinding(ModeFrameworkControl.SelectedModePresetProperty,
                new Binding(nameof(SelectedModePreset)) { Source = this, Mode = BindingMode.TwoWay });
            _modeFramework.SetBinding(ModeFrameworkControl.ModeProfileProperty,
                new Binding(nameof(ModeProfile)) { Source = this });
            _modeFramework.SetBinding(ModeFrameworkControl.TonicNameProperty,
                new Binding(nameof(TonicName)) { Source = this });
            _modeFramework.SetBinding(ModeFrameworkControl.ModeIsAssignedProperty,
                new Binding(nameof(ModeIsAssigned)) { Source = this, Mode = BindingMode.TwoWay });

            ModeFrameworkHost.Content = _modeFramework;

            _modeFramework.ModePresetChanged += (s, e) => ModePresetChanged?.Invoke(this, e);
            _modeFramework.CadenceSetChanged += (s, e) => CadenceSetChanged?.Invoke(this, e);

            UpdateExpandedState();
        }

        #endregion

        #region Events

        public event EventHandler? ExpandedChanged;
        public event EventHandler? ModePresetChanged;

        /// <summary>
        /// Bubbled up from the embedded <see cref="ModeFrameworkControl"/> whenever the
        /// user mutates the Final Approach Set or Mediation Cadence Set. Hosts should
        /// subscribe to push the edits into the owning config so they are captured by
        /// the next asset save.
        /// </summary>
        public event EventHandler? CadenceSetChanged;

        private void RaiseExpandedChanged()
        {
            ExpandedChanged?.Invoke(this, EventArgs.Empty);
        }

        #endregion

        #region Property Changed Handlers

        private static void OnIsExpandedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ModeProfileEditorControl control)
            {
                control.UpdateExpandedState();
            }
        }

        private void UpdateExpandedState()
        {
            if (IsExpanded)
            {
                this.Height = double.NaN;
            }
            else
            {
                this.Height = 0;
            }
        }

        private static void OnSelectedModePresetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ModeProfileEditorControl control)
            {
                control.ModeIsAssigned = e.NewValue != null;
                control.ModePresetChanged?.Invoke(control, EventArgs.Empty);
            }
        }

        #endregion

        #region Public Methods

        public bool ValidateAndSave(out string error) => _modeFramework.ValidateAndSave(out error);

        public void DeselectAllTabs() => _modeFramework.DeselectAllTabs();

        public void SelectBasicPropertiesTab() => _modeFramework.SelectBasicPropertiesTab();

        public ModeProfile? GetModeProfile() => _modeFramework.GetModeProfile();

        public void ClearFields() => _modeFramework.ClearFields();

        /// <summary>D489 first amendment: the Participating field shows the shown mode's
        /// participating tones again (after a generator version is reloaded).</summary>
        public void ShowParticipatingTones() => _modeFramework.ShowParticipatingTones();

        /// <summary>
        /// Collapse the editor and clear tab selection without triggering auto-expand.
        /// </summary>
        public void CollapseAndDeselect()
        {
            IsExpanded = false;
            _modeFramework.DeselectAllTabs();
        }

        /// <summary>
        /// Programmatically opens the mode preset combo box dropdown.
        /// </summary>
        public void OpenModeCombo() => _modeFramework.OpenModeCombo();

        /// <summary>
        /// Hands the Walker tab (D229) the suite root whose parameter record it
        /// edits. Called by the studio window at construction.
        /// </summary>
        public void SetWalkerTarget(ViewModels.ChantStudio.ChantSuiteNode? suiteRoot)
            => _modeFramework.SetWalkerTarget(suiteRoot);

        #endregion
    }
}
