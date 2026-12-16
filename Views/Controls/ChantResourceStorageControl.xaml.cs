using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Views.Controls
{
    public partial class ChantResourceStorageControl : UserControl
    {
        public static readonly RoutedEvent ResourceTitleChangedEvent =
            EventManager.RegisterRoutedEvent(nameof(ResourceTitleChanged), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(ChantResourceStorageControl));

        public event RoutedEventHandler ResourceTitleChanged
        {
            add => AddHandler(ResourceTitleChangedEvent, value);
            remove => RemoveHandler(ResourceTitleChangedEvent, value);
        }

        public static readonly RoutedEvent SaveRequestedEvent =
            EventManager.RegisterRoutedEvent(nameof(SaveRequested), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(ChantResourceStorageControl));

        public event RoutedEventHandler SaveRequested
        {
            add => AddHandler(SaveRequestedEvent, value);
            remove => RemoveHandler(SaveRequestedEvent, value);
        }

        public static readonly RoutedEvent ExportRequestedEvent =
            EventManager.RegisterRoutedEvent(nameof(ExportRequested), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(ChantResourceStorageControl));

        public event RoutedEventHandler ExportRequested
        {
            add => AddHandler(ExportRequestedEvent, value);
            remove => RemoveHandler(ExportRequestedEvent, value);
        }

        public static readonly RoutedEvent ResetRequestedEvent =
            EventManager.RegisterRoutedEvent(nameof(ResetRequested), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(ChantResourceStorageControl));

        public event RoutedEventHandler ResetRequested
        {
            add => AddHandler(ResetRequestedEvent, value);
            remove => RemoveHandler(ResetRequestedEvent, value);
        }

        public static readonly RoutedEvent ScopeChangedEvent =
            EventManager.RegisterRoutedEvent(nameof(ScopeChanged), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(ChantResourceStorageControl));

        public event RoutedEventHandler ScopeChanged
        {
            add => AddHandler(ScopeChangedEvent, value);
            remove => RemoveHandler(ScopeChangedEvent, value);
        }

        public static readonly DependencyProperty ResourceTitleProperty =
            DependencyProperty.Register(
                nameof(ResourceTitle),
                typeof(string),
                typeof(ChantResourceStorageControl),
                new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnResourceTitleChanged));

        public string ResourceTitle
        {
            get => (string)GetValue(ResourceTitleProperty);
            set => SetValue(ResourceTitleProperty, value);
        }

        public static readonly DependencyProperty SelectedScopeProperty =
            DependencyProperty.Register(
                nameof(SelectedScope),
                typeof(ResourceStorageScope),
                typeof(ChantResourceStorageControl),
                new FrameworkPropertyMetadata(ResourceStorageScope.Local, OnSelectedScopeChanged));

        public static readonly DependencyProperty AreAssetActionsAllowedProperty =
            DependencyProperty.Register(
                nameof(AreAssetActionsAllowed),
                typeof(bool),
                typeof(ChantResourceStorageControl),
                new FrameworkPropertyMetadata(false, OnAreAssetActionsAllowedChanged));

        public ResourceStorageScope SelectedScope
        {
            get => (ResourceStorageScope)GetValue(SelectedScopeProperty);
            set => SetValue(SelectedScopeProperty, value);
        }

        public bool AreAssetActionsAllowed
        {
            get => (bool)GetValue(AreAssetActionsAllowedProperty);
            set => SetValue(AreAssetActionsAllowedProperty, value);
        }

        // Save-button mode (ISS-054). False = the chant is not yet bound to a persisted
        // originator, so the button performs the first Save ("Save Asset"). True = the
        // chant is already persisted, so the button forks a numbered surface variant
        // ("Save Variant"). The owning window flips this from CurrentRecipeAssetId.
        public static readonly DependencyProperty IsVariantModeProperty =
            DependencyProperty.Register(
                nameof(IsVariantMode),
                typeof(bool),
                typeof(ChantResourceStorageControl),
                new FrameworkPropertyMetadata(false, OnIsVariantModeChanged));

        public bool IsVariantMode
        {
            get => (bool)GetValue(IsVariantModeProperty);
            set => SetValue(IsVariantModeProperty, value);
        }

        private static void OnIsVariantModeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ChantResourceStorageControl control)
                control.UpdateSaveButtonLabel();
        }

        private void UpdateSaveButtonLabel()
        {
            if (SavePresetButton == null) return;
            SavePresetButton.Content = IsVariantMode ? "Save Variant" : "Save Asset";
            SavePresetButton.ToolTip = IsVariantMode
                ? "Generate a fresh surface variant (re-rolls every unlocked word) and auto-save it under the next numbered name."
                : "Save the completed chant asset (enabled when all structural elements are complete).";
        }

        // RNG seed surface. Previously, the seed value and randomize command were
        // sourced from the (now-removed) Test Generation status/audition bar's
        // DataContext. After that bar was deleted, the RND TextBox and dice button
        // bound to "Seed"/"RandomizeSeedCommand" had no source and silently went
        // blank. These DPs re-establish the contract on the control itself, with
        // the owning window pushing the value/command in (matching the same
        // RelativeSource AncestorType=UserControl pattern used by ResourceTitle).
        public static readonly DependencyProperty SeedProperty =
            DependencyProperty.Register(
                nameof(Seed),
                typeof(int),
                typeof(ChantResourceStorageControl),
                new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public int Seed
        {
            get => (int)GetValue(SeedProperty);
            set => SetValue(SeedProperty, value);
        }

        public static readonly DependencyProperty RandomizeSeedCommandProperty =
            DependencyProperty.Register(
                nameof(RandomizeSeedCommand),
                typeof(ICommand),
                typeof(ChantResourceStorageControl),
                new PropertyMetadata(null));

        public ICommand? RandomizeSeedCommand
        {
            get => (ICommand?)GetValue(RandomizeSeedCommandProperty);
            set => SetValue(RandomizeSeedCommandProperty, value);
        }

        public ChantResourceStorageControl()
        {
            InitializeComponent();
            Loaded += (_, __) =>
            {
                UpdateScopeSelection();
                UpdateSaveButtonLabel();
            };
        }

        private static void OnResourceTitleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ChantResourceStorageControl control)
            {
                control.UpdateSaveButtonState();
                control.RaiseEvent(new RoutedEventArgs(ResourceTitleChangedEvent));
            }
        }

        private void UpdateSaveButtonState()
        {
            bool isEnabled = AreAssetActionsAllowed && !string.IsNullOrWhiteSpace(ResourceTitle);

            if (SavePresetButton != null)
            {
                SavePresetButton.IsEnabled = isEnabled;
            }

            if (ExportMelodyAsAssetButton != null)
            {
                ExportMelodyAsAssetButton.IsEnabled = isEnabled;
            }
        }

        private static void OnAreAssetActionsAllowedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ChantResourceStorageControl control)
            {
                control.UpdateSaveButtonState();
            }
        }

        private static void OnSelectedScopeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ChantResourceStorageControl control)
            {
                control.UpdateScopeSelection();
                control.RaiseEvent(new RoutedEventArgs(ScopeChangedEvent));
            }
        }

        private void UpdateScopeSelection()
        {
            if (!IsLoaded) return;

            LocalRadioButton.IsChecked = SelectedScope == ResourceStorageScope.Local;
            SystemRadioButton.IsChecked = SelectedScope == ResourceStorageScope.System;
            BothRadioButton.IsChecked = SelectedScope == ResourceStorageScope.Both;

            UpdateSaveButtonState();
        }

        private void ScopeRadioButton_Checked(object sender, RoutedEventArgs e)
        {
            if (ReferenceEquals(sender, LocalRadioButton))
            {
                SelectedScope = ResourceStorageScope.Local;
            }
            else if (ReferenceEquals(sender, SystemRadioButton))
            {
                SelectedScope = ResourceStorageScope.System;
            }
            else if (ReferenceEquals(sender, BothRadioButton))
            {
                SelectedScope = ResourceStorageScope.Both;
            }
        }

        private void SavePresetButton_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(ResourceTitle))
            {
                RaiseEvent(new RoutedEventArgs(SaveRequestedEvent));
            }
        }

        private void ExportMelodyAsAsset_Click(object sender, RoutedEventArgs e)
        {
            RaiseEvent(new RoutedEventArgs(ExportRequestedEvent));
        }

        private void ResetClearButton_Click(object sender, RoutedEventArgs e)
        {
            RaiseEvent(new RoutedEventArgs(ResetRequestedEvent));
        }

        /// <summary>
        /// Pressing Enter inside the seed textbox commits the typed value to
        /// the Seed dependency property. The binding itself uses LostFocus as
        /// its update trigger (so per-keystroke partial values do not race
        /// the user), and Enter is treated as an equivalent commit signal.
        /// </summary>
        private void SeedTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter || sender is not TextBox tb) return;
            BindingExpression? expr = tb.GetBindingExpression(TextBox.TextProperty);
            expr?.UpdateSource();
            e.Handled = true;
        }

        /// <summary>
        /// Rejects any keystroke that would leave the seed field holding something
        /// the TwoWay Int32 binding can't commit. Letters (the reported crash) and
        /// out-of-range numbers are both blocked; an empty field or a lone "-" are
        /// allowed mid-edit so the user can clear or start a negative value.
        /// </summary>
        private void SeedTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            if (sender is TextBox tb && !IsCommittableSeedText(ProspectiveText(tb, e.Text)))
                e.Handled = true;
        }

        /// <summary>Applies the same guard as <see cref="SeedTextBox_PreviewTextInput"/> to pasted text.</summary>
        private void SeedTextBox_Pasting(object sender, DataObjectPastingEventArgs e)
        {
            if (sender is not TextBox tb || !e.DataObject.GetDataPresent(DataFormats.UnicodeText))
            {
                e.CancelCommand();
                return;
            }

            string pasted = (string)e.DataObject.GetData(DataFormats.UnicodeText);
            if (!IsCommittableSeedText(ProspectiveText(tb, pasted)))
                e.CancelCommand();
        }

        // Result of replacing the textbox's current selection with newText.
        private static string ProspectiveText(TextBox tb, string newText)
        {
            string current = tb.Text ?? string.Empty;
            return current.Remove(tb.SelectionStart, tb.SelectionLength).Insert(tb.SelectionStart, newText);
        }

        private static bool IsCommittableSeedText(string text)
            => string.IsNullOrEmpty(text) || text == "-" || int.TryParse(text, out _);

        /// <summary>
        /// Programmatically focuses the ResourceTitle text field and places the cursor at the end.
        /// </summary>
        public void FocusResourceTitle()
        {
            ResourceTitleTextBox.Focus();
            ResourceTitleTextBox.CaretIndex = ResourceTitleTextBox.Text.Length;
        }
    }
}
