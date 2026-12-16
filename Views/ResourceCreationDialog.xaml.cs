using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using Zylafaun.Models;
using Zylafaun.Models.Resources;

namespace Zylafaun.Views
{
    /// <summary>
    /// Dialog for creating musical resources (motifs, progressions, cadences) from selected notes.
    /// </summary>
    public partial class ResourceCreationDialog : Window, INotifyPropertyChanged
    {
        private readonly List<ZyNote> _selectedNotes;
        private readonly Composition _composition;
        private string _resourceName = string.Empty;
        private string _description = string.Empty;
        private ResourceTypeInfo? _selectedResourceType;
        private ChannelInfo? _selectedChannel;

        public ResourceCreationDialog(List<ZyNote> selectedNotes, Composition composition)
        {
            _selectedNotes = selectedNotes ?? throw new ArgumentNullException(nameof(selectedNotes));
            _composition = composition ?? throw new ArgumentNullException(nameof(composition));

            InitializeComponent();
            DataContext = this;

            InitializeResourceTypes();
            InitializeChannels();
            UpdatePreview();
        }

        #region Properties

        public ObservableCollection<ResourceTypeInfo> AvailableResourceTypes { get; } = new();
        public ObservableCollection<ChannelInfo> AvailableChannels { get; } = new();

        public string ResourceName
        {
            get => _resourceName;
            set => SetProperty(ref _resourceName, value);
        }

        public string Description
        {
            get => _description;
            set => SetProperty(ref _description, value);
        }

        public ResourceTypeInfo? SelectedResourceType
        {
            get => _selectedResourceType;
            set
            {
                if (SetProperty(ref _selectedResourceType, value))
                {
                    UpdatePreview();
                }
            }
        }

        public ChannelInfo? SelectedChannel
        {
            get => _selectedChannel;
            set => SetProperty(ref _selectedChannel, value);
        }

        private string _previewText = string.Empty;
        public string PreviewText
        {
            get => _previewText;
            set => SetProperty(ref _previewText, value);
        }

        /// <summary>
        /// The created resource reference (populated after successful creation).
        /// </summary>
        public ResourceRef? CreatedResource { get; private set; }

        /// <summary>
        /// The target channel index for the resource.
        /// </summary>
        public int TargetChannelIndex { get; private set; }

        /// <summary>
        /// Description text for the resource.
        /// </summary>
        public string? ResourceDescription { get; private set; }

        #endregion

        #region Initialization

        private void InitializeResourceTypes()
        {
            AvailableResourceTypes.Add(new ResourceTypeInfo(ResourceKind.Motif, "Motif", "Melodic pattern"));
            AvailableResourceTypes.Add(new ResourceTypeInfo(ResourceKind.Progression, "Progression", "Harmonic chord sequence"));
            AvailableResourceTypes.Add(new ResourceTypeInfo(ResourceKind.Cadence, "Cadence", "End-of-phrase harmonic formula"));

            SelectedResourceType = AvailableResourceTypes.FirstOrDefault();
            ResourceName = $"New {SelectedResourceType?.DisplayName ?? "Resource"}";
        }

        private void InitializeChannels()
        {
            if (_composition == null) return;

            foreach (var meta in _composition.ChannelMetadata.Values.OrderBy(c => c.ChannelIndex))
            {
                string displayName = $"Ch {meta.ChannelIndex}";
                if (!string.IsNullOrEmpty(meta.Name))
                    displayName += $" - {meta.Name}";
                if (meta.HierarchyLevel >= 0)
                    displayName += $" (L{meta.HierarchyLevel})";

                AvailableChannels.Add(new ChannelInfo(meta.ChannelIndex, displayName));
            }

            // Default to foundation channel (0)
            SelectedChannel = AvailableChannels.FirstOrDefault(c => c.ChannelIndex == 0)
                           ?? AvailableChannels.FirstOrDefault();
        }

        private void UpdatePreview()
        {
            if (_selectedNotes.Count == 0)
            {
                PreviewText = "No notes selected.";
                return;
            }

            ulong minStart = _selectedNotes.Min(n => n.AbsoluteStartTime);
            ulong maxEnd = _selectedNotes.Max(n => n.AbsoluteStartTime + (n.MetricChronons ?? 0UL));
            ulong durationChronons = maxEnd > minStart ? (maxEnd - minStart) : 0UL;

            int noteCount = _selectedNotes.Count;
            int uniquePitches = _selectedNotes.Select(n => n.MidiNoteNum).Distinct().Count();
            int channelCount = _selectedNotes.Select(n => n.Channel).Distinct().Count();

            string durationDesc = ChrononTime.DescribeDuration(durationChronons);

            PreviewText = $"{noteCount} note(s) selected\n" +
                         $"{uniquePitches} unique pitch(es)\n" +
                         $"{channelCount} channel(s)\n" +
                         $"Duration: {durationDesc}\n\n" +
                         $"Type: {SelectedResourceType?.DisplayName ?? "Not selected"}";
        }

        #endregion

        #region Event Handlers

        private void Create_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(ResourceName))
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("Please enter a resource name.", "Validation Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                NameTextBox.Focus();
                return;
            }

            if (SelectedResourceType == null)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("Please select a resource type.", "Validation Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (SelectedChannel == null)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("Please select a target channel.", "Validation Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                // Store metadata
                TargetChannelIndex = SelectedChannel.ChannelIndex;
                ResourceDescription = Description?.Trim();

                // Create the resource reference
                CreatedResource = new ResourceRef(
                    id: Guid.NewGuid().ToString(),
                    kind: SelectedResourceType.Kind,
                    version: 1,
                    followLatest: true,
                    label: ResourceName.Trim()
                );

                // TODO: Store the actual note data with the resource
                // This would involve serializing _selectedNotes into a format
                // that can be stored and later instantiated in the ResourceRegistry

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Error creating resource: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        #endregion

        #region INotifyPropertyChanged

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
                return false;

            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        #endregion
    }

    /// <summary>
    /// Helper class for resource type selection.
    /// </summary>
    public class ResourceTypeInfo
    {
        public ResourceKind Kind { get; }
        public string DisplayName { get; }
        public string Description { get; }

        public ResourceTypeInfo(ResourceKind kind, string displayName, string description)
        {
            Kind = kind;
            DisplayName = displayName;
            Description = description;
        }
    }

    /// <summary>
    /// Helper class for channel selection.
    /// </summary>
    public class ChannelInfo
    {
        public int ChannelIndex { get; }
        public string DisplayName { get; }

        public ChannelInfo(int channelIndex, string displayName)
        {
            ChannelIndex = channelIndex;
            DisplayName = displayName;
        }
    }
}
