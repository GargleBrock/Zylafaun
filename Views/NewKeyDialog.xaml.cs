using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using Zylafaun.Models.Theory;

namespace Zylafaun.Views
{
 public partial class NewKeyDialog : Window
 {
 public ObservableCollection<string> ModeNames { get; } = new ObservableCollection<string>(Enum.GetNames(typeof(ModeName)));
 public ObservableCollection<string> NoteNames { get; } = new ObservableCollection<string>(new[]
 {
 // Chromatic with ASCII accidentals and custom double symbols
 "C","C#","C*","Db","D","D#","D*","Eb","E","F","F#","F*","Gb","G","G#","G*","Ab","A","A#","A*","Bb","B"
 });

 private string _selectedNote = "C";
 public string SelectedNote { get => _selectedNote; set { _selectedNote = value; } }
 private string _selectedMode = nameof(ModeName.Major);
 public string SelectedMode { get => _selectedMode; set { _selectedMode = value; } }
 public string? ResultKeyName { get; private set; }

 public NewKeyDialog()
 {
 InitializeComponent();
 DataContext = this;
 }

 private void OK_Click(object sender, RoutedEventArgs e)
 {
 if (string.IsNullOrWhiteSpace(SelectedNote))
 { ErrorText.Text = "Select a note"; ErrorText.Visibility = Visibility.Visible; return; }
 if (string.IsNullOrWhiteSpace(SelectedMode))
 { ErrorText.Text = "Select a mode"; ErrorText.Visibility = Visibility.Visible; return; }
 ResultKeyName = $"{SelectedNote} {SelectedMode}";
 DialogResult = true;
 Close();
 }
 }
}
