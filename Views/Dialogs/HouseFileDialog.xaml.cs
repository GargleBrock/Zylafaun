using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Services.FileDialogs;

namespace Zylafaun.Views.Dialogs;

public enum HouseFileDialogKind
{
    /// <summary>Names a file that exists, to be opened.</summary>
    Open,
    /// <summary>Names a file to be written, asking first when one of that name exists.</summary>
    Save,
}

/// <summary>
/// The house file dialog (D504, his order 2026-11-14): one window, in the program's own look,
/// in place of the Windows Open and Save As boxes. A caller sets <see cref="Filter"/>,
/// <see cref="DefaultExt"/>, <see cref="FileName"/> and the window's Title as it did on the
/// Windows box, calls <see cref="ShowDialog(Window)"/>, and on true reads
/// <see cref="FileName"/>, the full path chosen.
/// <para>
/// What is listed, and what a typed name stands for, is <see cref="FolderListing"/>'s; the
/// folders remembered are <see cref="RecentFoldersStore"/>'s. The Enter key accepts nothing
/// here: only the Open or Save button, or a double click on a file, does.
/// </para>
/// </summary>
public partial class HouseFileDialog : DialogLiteWindow
{
    /// <summary>A row of the left-hand list: a folder to go to, or a heading over a group of them.</summary>
    internal sealed class FolderPlaceRow
    {
        public string Label { get; init; } = string.Empty;
        public string? FolderPath { get; init; }
        public bool IsHeading => FolderPath == null;
        public Geometry? Icon { get; init; }
        public Visibility IconVisibility => IsHeading ? Visibility.Collapsed : Visibility.Visible;
        public Brush TextBrush => IsHeading ? HeadingBrush : Brushes.White;
        public string? ToolTipText => FolderPath;
    }

    /// <summary>A row of the file list.</summary>
    internal sealed class FileRow
    {
        public FileRow(FolderEntry entry) => Entry = entry;
        public FolderEntry Entry { get; }
        public string Name => Entry.Name;
        public string ModifiedText => Entry.ModifiedText;
        public string SizeText => Entry.SizeText;
        public Geometry Icon => Entry.IsFolder ? FolderIcon : FileIcon;
        public Brush IconBrush => Entry.IsFolder ? FolderBrush : FileBrush;
    }

    // The row pictures, drawn as outlines in a 14 by 14 box: a folder with its tab, a page
    // with its turned corner, a drive with its light, a clock face.
    private static readonly Geometry FolderIcon = Outline("M 0.5,2.5 L 5.5,2.5 L 7,4.5 L 13.5,4.5 L 13.5,11.5 L 0.5,11.5 Z");
    private static readonly Geometry FileIcon = Outline("M 2.5,0.5 L 8.5,0.5 L 11.5,3.5 L 11.5,13.5 L 2.5,13.5 Z M 8.5,0.5 L 8.5,3.5 L 11.5,3.5");
    private static readonly Geometry DriveIcon = Outline("M 0.5,4.5 L 13.5,4.5 L 13.5,9.5 L 0.5,9.5 Z M 10,7 L 11.5,7");
    private static readonly Geometry RecentIcon = Outline("M 7,1 A 6,6 0 1 1 6.99,1 Z M 7,4 L 7,7.5 L 9.5,9");

    private static Geometry Outline(string data)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        return geometry;
    }

    private static readonly Brush HeadingBrush = Frozen(Color.FromRgb(0x99, 0x99, 0x99));
    private static readonly Brush FolderBrush = Frozen(Color.FromRgb(0x02, 0xD1, 0xD4));
    private static readonly Brush FileBrush = Frozen(Color.FromRgb(0xCC, 0xCC, 0xCC));

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    // Kept while the program runs: the order of the file list and the window's size.
    private static FolderSortColumn _sortColumn = FolderSortColumn.Name;
    private static bool _sortDescending;
    private static Size? _lastSize;

    private bool _prepared;
    private bool _settingPlaceSelection;
    private IReadOnlyList<FileTypeChoice> _types = Array.Empty<FileTypeChoice>();

    public HouseFileDialogKind Kind { get; }

    /// <summary>The file types offered, written as the Windows box takes them:
    /// "Label|pattern;pattern|Label|pattern". The first is chosen when the window opens.</summary>
    public string Filter { get; set; } = string.Empty;

    /// <summary>The extension a saved name with none takes when the chosen type names none;
    /// with or without its dot.</summary>
    public string DefaultExt { get; set; } = string.Empty;

    /// <summary>Before the window opens: the name the File name box starts with (a full path
    /// also sets the folder shown). After it closes with true: the full path chosen.</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>The folder to open on. Empty takes the folder a file of this kind was last
    /// opened from or saved to, then the most recent folder, then Documents.</summary>
    public string InitialDirectory { get; set; } = string.Empty;

    /// <summary>The folder shown now.</summary>
    public string CurrentFolder { get; private set; } = string.Empty;

    /// <summary>Where the folders used are kept. The app's store; a test gives its own.</summary>
    internal RecentFoldersStore FolderMemory { get; set; } = RecentFoldersStore.Instance;

    /// <summary>The files of File ▸ Open Recent (D426), most recent first: their folders
    /// follow the remembered ones in the Recent folders list, and are where the window opens
    /// while nothing is remembered yet. A test gives its own.</summary>
    internal Func<IReadOnlyList<string>> RecentFiles { get; set; } = () => Services.RecentFilesStore.Instance.Load();

    /// <summary>The Recent folders list: the remembered folders, then the folders of the
    /// recent files, each once, <see cref="RecentFoldersStore.Capacity"/> at most.</summary>
    private List<string> RecentFolders()
    {
        var folders = new List<string>(FolderMemory.Load());
        IReadOnlyList<string> files;
        try { files = RecentFiles(); }
        catch { files = Array.Empty<string>(); }
        foreach (var file in files)
        {
            string? folder;
            try { folder = Path.GetDirectoryName(file); }
            catch { continue; }
            if (!string.IsNullOrEmpty(folder) && !folders.Any(f => SameFolder(f, folder)))
                folders.Add(folder);
        }
        return folders.Take(RecentFoldersStore.Capacity).ToList();
    }

    /// <summary>False keeps a chosen folder out of <see cref="FolderMemory"/>: a test copy
    /// (D417) leaves his folders as they are, as it leaves File ▸ Open Recent.</summary>
    internal bool RemembersFolders { get; set; } = !App.IsTestCopy;

    /// <summary>Says why a name or a folder was refused. A message box by default; a test
    /// replaces it to read the refusal with no modal window.</summary>
    internal Action<string> ShowRefusal { get; set; }

    /// <summary>Asks whether the file at the path given, which exists, is to be replaced by
    /// a save. A message box by default; a test replaces it.</summary>
    internal Func<string, bool> ConfirmReplace { get; set; }

    public HouseFileDialog(HouseFileDialogKind kind)
    {
        Kind = kind;
        InitializeComponent();
        FileTypeList.SelectionChanged += (_, _) => { if (_prepared) RefreshFileList(); };
        ShowRefusal = refusal => MessageBoxLite.Show(refusal, DialogTitle, this);
        ConfirmReplace = path => MessageBoxLite.ShowConfirmOverride(
            $"A file named \"{Path.GetFileName(path)}\" is already in\n{Path.GetDirectoryName(path)}\n\n"
            + "Replace it? What that file holds now is lost.",
            DialogTitle, this, "Replace", "Cancel", MessageBoxLiteMode.DeletionWarning);
    }

    /// <summary>Shows the window over <paramref name="owner"/> and returns true when a file
    /// was chosen; <see cref="FileName"/> then holds its full path.</summary>
    public bool? ShowDialog(Window? owner)
    {
        if (owner != null && new System.Windows.Interop.WindowInteropHelper(owner).Handle != IntPtr.Zero)
            Owner = owner;
        else
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Prepare();
        return ShowDialog();
    }

    /// <summary>
    /// Fills the window from the caller's properties: the title, the file types, the button's
    /// word, the starting folder and name. Run by <see cref="ShowDialog(Window)"/>; a test
    /// runs it alone and drives the window with no screen.
    /// </summary>
    internal void Prepare()
    {
        if (_prepared) return;

        if (string.IsNullOrEmpty(DialogTitle))
            DialogTitle = !string.IsNullOrEmpty(Title) ? Title : Kind == HouseFileDialogKind.Open ? "Open" : "Save As";
        if (_lastSize is { } size)
        {
            Width = size.Width;
            Height = size.Height;
        }

        _types = FileTypeChoice.ParseFilter(Filter);
        FileTypeList.ItemsSource = _types;
        FileTypeList.SelectedIndex = 0;

        bool open = Kind == HouseFileDialogKind.Open;
        string word = open ? "Open" : "Save";
        AcceptButton.Content = word;
        Help.HelpCard.SetTitle(AcceptButton, word);
        Help.HelpCard.SetText(AcceptButton, open
            ? "Chooses the file named in the File name box, in the row above this button, in the folder named in the Folder box at the top, as the file to open, and closes this window.\n\n"
              + "A name must be entered there and a file of that name must be in that folder, or a message says so and this window stays open.\n\n"
              + "With the File name box empty and a folder highlighted in the list, the click shows that folder instead."
            : "Chooses the name in the File name box, in the row above this button, in the folder named in the Folder box at the top, as the file to write, and closes this window. A name with no extension takes the extension of the kind chosen in the file type list.\n\n"
              + "A name must be entered there, or a message says so and this window stays open.\n\n"
              + "When a file of that name is already in that folder, a box asks first whether to replace it. Cancel there leaves that file as it is and this window open.");
        Help.HelpCard.SetText(FileNameBox, (open
            ? "The name of the file to open, in the folder named in the Folder box at the top."
            : "The name of the file to write, in the folder named in the Folder box at the top.")
            + " A click on a file in the list above puts that file's name here. A full path may be entered instead of a name.\n\n"
            + $"The Enter key does nothing here: click {word}, at the bottom right.");

        string start = string.Empty;
        string name = FileName ?? string.Empty;
        try
        {
            if (Path.IsPathRooted(name) && Directory.Exists(Path.GetDirectoryName(name)))
            {
                start = Path.GetDirectoryName(name)!;
                name = Path.GetFileName(name);
            }
        }
        catch { }
        // A title offered as a file name may hold characters no file name can.
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        FileNameBox.Text = name;

        if (start.Length == 0)
        {
            var candidates = new List<string?> { InitialDirectory, FolderMemory.LastFolderFor(MemoryKind) };
            candidates.AddRange(RecentFolders());
            candidates.Add(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            candidates.Add(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            start = candidates.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c) && Directory.Exists(c)) ?? Path.GetTempPath();
        }

        FillPlaces();
        _prepared = true;
        ShowSortOnHeadings();
        if (!NavigateTo(start, reportFailure: false))
            NavigateTo(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), reportFailure: false);
    }

    /// <summary>The kind of file this window is asked for, as the folders are remembered
    /// under: the default extension, else the first type's first extension.</summary>
    private string? MemoryKind
        => FolderListing.NormalizedExtension(DefaultExt) ?? _types.SelectMany(t => t.Extensions).FirstOrDefault();

    private FileTypeChoice? ChosenType => FileTypeList.SelectedItem as FileTypeChoice ?? _types.FirstOrDefault();

    private void FillPlaces()
    {
        var places = FolderListing.Places(RecentFolders());
        var rows = new List<FolderPlaceRow>();
        void Group(string heading, FolderPlaceKind kind, Geometry icon)
        {
            var members = places.Where(p => p.Kind == kind).ToList();
            if (members.Count == 0) return;
            rows.Add(new FolderPlaceRow { Label = heading });
            rows.AddRange(members.Select(p => new FolderPlaceRow { Label = p.Label, FolderPath = p.FolderPath, Icon = icon }));
        }
        Group("Recent folders", FolderPlaceKind.Recent, RecentIcon);
        Group("Places", FolderPlaceKind.Standard, FolderIcon);
        Group("Drives", FolderPlaceKind.Drive, DriveIcon);
        PlacesList.ItemsSource = rows;
    }

    /// <summary>
    /// Shows <paramref name="folder"/>. A folder that does not exist or cannot be read is
    /// refused — said through <see cref="ShowRefusal"/> unless <paramref name="reportFailure"/>
    /// is false — and the list stays as it was.
    /// </summary>
    internal bool NavigateTo(string folder, bool reportFailure = true)
    {
        string full;
        try { full = Path.GetFullPath(folder); }
        catch { full = folder; }

        if (!Directory.Exists(full))
        {
            if (reportFailure) ShowRefusal($"There is no folder\n{folder}");
            return false;
        }
        var entries = FolderListing.List(full, ChosenType, _sortColumn, _sortDescending, out string? error);
        if (error != null)
        {
            if (reportFailure) ShowRefusal($"The folder\n{full}\ncannot be read: {error}");
            return false;
        }

        CurrentFolder = full;
        FolderBox.Text = full;
        FileList.ItemsSource = entries.Select(e => new FileRow(e)).ToList();
        UpButton.IsEnabled = FolderListing.ParentOf(full) != null;

        // The left-hand row of this very folder is highlighted, and no other.
        _settingPlaceSelection = true;
        try
        {
            PlacesList.SelectedItem = (PlacesList.ItemsSource as IEnumerable<FolderPlaceRow>)?
                .FirstOrDefault(r => !r.IsHeading && SameFolder(r.FolderPath!, full));
        }
        finally { _settingPlaceSelection = false; }
        return true;
    }

    private static bool SameFolder(string a, string b)
        => string.Equals(a.TrimEnd('\\', '/'), b.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

    private void RefreshFileList()
    {
        if (CurrentFolder.Length > 0) NavigateTo(CurrentFolder, reportFailure: false);
    }

    /// <summary>The rows of the file list, folders first, for a test.</summary>
    internal IReadOnlyList<FolderEntry> Entries
        => (FileList.ItemsSource as IEnumerable<FileRow>)?.Select(r => r.Entry).ToList() ?? new List<FolderEntry>();

    /// <summary>The File name box's text, for a caller filling it with no keyboard.</summary>
    internal string NameText
    {
        get => FileNameBox.Text;
        set => FileNameBox.Text = value;
    }

    /// <summary>The file type list's pick, for a test choosing with no mouse.</summary>
    internal int TypeIndex
    {
        get => FileTypeList.SelectedIndex;
        set => FileTypeList.SelectedIndex = value;
    }

    /// <summary>Highlights the row of that name in the file list, as a click on it does.</summary>
    internal bool HighlightEntry(string name)
    {
        var row = (FileList.ItemsSource as IEnumerable<FileRow>)?
            .FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        FileList.SelectedItem = row;
        return row != null;
    }

    /// <summary>
    /// What the Open or Save button does. True when a file was chosen: <see cref="FileName"/>
    /// holds its full path, its folder is remembered, and the dialog result is set. False
    /// when the window is to stay open: the name was refused, a folder was gone to, or a
    /// replacement was declined.
    /// </summary>
    internal bool TryAccept()
    {
        if (string.IsNullOrWhiteSpace(FileNameBox.Text) && FileList.SelectedItem is FileRow { Entry.IsFolder: true } folderRow)
        {
            NavigateTo(folderRow.Entry.FullPath);
            return false;
        }

        bool save = Kind == HouseFileDialogKind.Save;
        var kind = FolderListing.ResolveTypedName(CurrentFolder, FileNameBox.Text, save, ChosenType, DefaultExt,
            out string path, out string? refusal);
        switch (kind)
        {
            case FolderListing.TypedNameKind.Refused:
                ShowRefusal(refusal ?? "That name cannot be used.");
                return false;
            case FolderListing.TypedNameKind.Folder:
                if (NavigateTo(path)) FileNameBox.Text = string.Empty;
                return false;
        }

        string? folder = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
        {
            ShowRefusal($"There is no folder\n{folder}");
            return false;
        }
        if (!save && !File.Exists(path))
        {
            ShowRefusal($"No file named \"{Path.GetFileName(path)}\" is in\n{folder}");
            return false;
        }
        if (save && File.Exists(path) && !ConfirmReplace(path))
            return false;

        FileName = path;
        if (RemembersFolders) FolderMemory.Note(folder, MemoryKind);
        TrySetDialogResult(true);
        return true;
    }

    /// <summary>Closes the window as its Cancel button does; no file is chosen.</summary>
    public void CloseAsCancelled() => Cancel();

    protected override void OnClosed(EventArgs e)
    {
        if (ActualWidth > 0 && ActualHeight > 0) _lastSize = new Size(ActualWidth, ActualHeight);
        base.OnClosed(e);
    }

    /// <summary>The chrome "?" opens this window's help page.</summary>
    protected override void OnHelpRequested() => Help.HelpService.Show("file-dialog", this);

    // ── The controls ────────────────────────────────────────────────────────────

    private void AcceptButton_Click(object sender, RoutedEventArgs e)
    {
        if (TryAccept()) Close();
    }

    private void UpButton_Click(object sender, RoutedEventArgs e)
    {
        if (FolderListing.ParentOf(CurrentFolder) is { } parent) NavigateTo(parent);
    }

    private void GoButton_Click(object sender, RoutedEventArgs e)
    {
        string typed = FolderBox.Text.Trim().Trim('"');
        if (typed.Length == 0 || !NavigateTo(typed))
            FolderBox.Text = CurrentFolder;
    }

    /// <summary>Enter does nothing in the Folder box or the File name box: only a button goes on.</summary>
    private void TextBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter || e.Key == Key.Return) e.Handled = true;
    }

    private void PlacesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_settingPlaceSelection) return;
        if (PlacesList.SelectedItem is FolderPlaceRow { IsHeading: false } row)
            NavigateTo(row.FolderPath!);
    }

    private void FileList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (FileList.SelectedItem is FileRow { Entry.IsFolder: false } row)
            FileNameBox.Text = row.Name;
    }

    private FileRow? RowUnder(object? source)
        => source is DependencyObject element
           && ItemsControl.ContainerFromElement(FileList, element) is ListBoxItem item
            ? item.DataContext as FileRow
            : null;

    private void FileList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || RowUnder(e.OriginalSource) is not { } row) return;
        e.Handled = true;
        if (row.Entry.IsFolder)
        {
            NavigateTo(row.Entry.FullPath);
            return;
        }
        FileNameBox.Text = row.Name;
        if (TryAccept()) Close();
    }

    private void ColumnHeading_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string tag || !Enum.TryParse(tag, out FolderSortColumn column)) return;
        if (column == _sortColumn)
        {
            _sortDescending = !_sortDescending;
        }
        else
        {
            _sortColumn = column;
            // A date or a size starts with the newest or the largest at the top.
            _sortDescending = column != FolderSortColumn.Name;
        }
        ShowSortOnHeadings();
        RefreshFileList();
    }

    private void ShowSortOnHeadings()
    {
        string mark = _sortDescending ? "  ▼" : "  ▲";
        NameHeading.Content = "Name" + (_sortColumn == FolderSortColumn.Name ? mark : string.Empty);
        ModifiedHeading.Content = "Date modified" + (_sortColumn == FolderSortColumn.Modified ? mark : string.Empty);
        SizeHeading.Content = "Size" + (_sortColumn == FolderSortColumn.Size ? mark : string.Empty);
    }

    // ── A file dragged out of the list ──────────────────────────────────────────
    // His way of opening a file is to drag it out of the Open box onto the piano roll
    // (2026-10-14, D355); the roll's drop closes this window through the main window.

    private Point _pressPoint;
    private FileRow? _pressedFileRow;

    private void FileList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _pressPoint = e.GetPosition(FileList);
        _pressedFileRow = RowUnder(e.OriginalSource) is { Entry.IsFolder: false } row ? row : null;
    }

    private void FileList_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_pressedFileRow == null) return;
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            _pressedFileRow = null;
            return;
        }
        Point now = e.GetPosition(FileList);
        if (Math.Abs(now.X - _pressPoint.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(now.Y - _pressPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        var row = _pressedFileRow;
        _pressedFileRow = null;
        var data = new DataObject(DataFormats.FileDrop, new[] { row.Entry.FullPath });
        try { DragDrop.DoDragDrop(FileList, data, DragDropEffects.Copy); }
        catch { }
    }

    // Corner grip drag → resize the window (a borderless DialogLite has no OS resize edges).
    private void ResizeGrip_DragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
    {
        Width = Math.Max(MinWidth, Width + e.HorizontalChange);
        Height = Math.Max(MinHeight, Height + e.VerticalChange);
    }
}
