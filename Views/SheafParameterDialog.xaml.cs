using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using Zylafaun.Models;

namespace Zylafaun.Views
{
    /// <summary>
    /// Generic parameter dialog for sheaves that don't have a dedicated viewer.
    /// Displays and allows editing of sheaf properties and abstraction parameters.
    /// </summary>
    public partial class SheafParameterDialog : Window, INotifyPropertyChanged
    {
        private readonly Sheaf _sheaf;
        private string _sheafName;
        private string _sheafRole;
        private ObservableCollection<SheafParameter> _parameters;

        public SheafParameterDialog(Sheaf sheaf)
        {
            _sheaf = sheaf ?? throw new ArgumentNullException(nameof(sheaf));
            _sheafName = sheaf.Name ?? "(unnamed)";
            _sheafRole = sheaf.Role ?? "(no role)";
            _parameters = new ObservableCollection<SheafParameter>();

            InitializeComponent();
            DataContext = this;

            LoadParameters();
        }

        public string SheafName
        {
            get => _sheafName;
            set => SetProperty(ref _sheafName, value);
        }

        public string SheafRole
        {
            get => _sheafRole;
            set => SetProperty(ref _sheafRole, value);
        }

        public ObservableCollection<SheafParameter> Parameters
        {
            get => _parameters;
            set => SetProperty(ref _parameters, value);
        }

        private void LoadParameters()
        {
            // Add basic sheaf properties
            _parameters.Add(new SheafParameter 
            { 
                Name = "Name", 
                Value = _sheaf.Name ?? string.Empty,
                IsEditable = true
            });

            _parameters.Add(new SheafParameter 
            { 
                Name = "Role", 
                Value = _sheaf.Role ?? string.Empty,
                IsEditable = true
            });

            _parameters.Add(new SheafParameter 
            { 
                Name = "Offset", 
                Value = _sheaf.Offset.ToString(),
                IsEditable = false // Temporal properties are read-only for now
            });

            _parameters.Add(new SheafParameter 
            { 
                Name = "Length", 
                Value = _sheaf.Length.ToString(),
                IsEditable = false
            });

            _parameters.Add(new SheafParameter 
            { 
                Name = "Depth From Root", 
                Value = _sheaf.DepthFromRoot.ToString(),
                IsEditable = false
            });

            _parameters.Add(new SheafParameter 
            { 
                Name = "Distance To Surface", 
                Value = _sheaf.DistanceToSurface.ToString(),
                IsEditable = false
            });

            _parameters.Add(new SheafParameter 
            { 
                Name = "Branch Index", 
                Value = _sheaf.BranchIndex.ToString(),
                IsEditable = false
            });

            _parameters.Add(new SheafParameter 
            { 
                Name = "Abstraction Count", 
                Value = _sheaf.Count.ToString(),
                IsEditable = false
            });

            // Add abstraction information
            if (_sheaf.Count > 0)
            {
                _parameters.Add(new SheafParameter 
                { 
                    Name = "--- Abstractions ---", 
                    Value = string.Empty,
                    IsEditable = false
                });

                foreach (var abstraction in _sheaf)
                {
                    _parameters.Add(new SheafParameter 
                    { 
                        Name = $"  {abstraction.Id}", 
                        Value = $"{abstraction.Dimension} / {abstraction.TreeId}",
                        IsEditable = false
                    });
                }
            }
        }

        private void OK_Click(object sender, RoutedEventArgs e)
        {
            // Apply changes to editable parameters
            var nameParam = _parameters.FirstOrDefault(p => p.Name == "Name");
            if (nameParam != null && nameParam.IsEditable)
            {
                _sheaf.Name = nameParam.Value;
            }

            var roleParam = _parameters.FirstOrDefault(p => p.Name == "Role");
            if (roleParam != null && roleParam.IsEditable)
            {
                _sheaf.Role = roleParam.Value;
            }

            DialogResult = true;
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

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
    /// Represents a single parameter in the sheaf parameter dialog.
    /// </summary>
    public class SheafParameter : INotifyPropertyChanged
    {
        private string _name = string.Empty;
        private string _value = string.Empty;
        private bool _isEditable;

        public string Name
        {
            get => _name;
            set
            {
                if (_name != value)
                {
                    _name = value;
                    OnPropertyChanged();
                }
            }
        }

        public string Value
        {
            get => _value;
            set
            {
                if (_value != value)
                {
                    _value = value;
                    OnPropertyChanged();
                }
            }
        }

        public bool IsEditable
        {
            get => _isEditable;
            set
            {
                if (_isEditable != value)
                {
                    _isEditable = value;
                    OnPropertyChanged();
                }
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
