using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using Xunit;
using Zylafaun.Services.FileDialogs;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// D504: the house file dialog, which stands in place of the Windows Open and Save As boxes —
/// what it lists, what a typed name stands for, the folders it remembers, and the window
/// driven with no screen.
/// </summary>
public class HouseFileDialogTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ZylafaunFileDialog_" + Guid.NewGuid().ToString("N"));
    private readonly string _pieces;
    private readonly string _storeFolder;

    public HouseFileDialogTests()
    {
        _pieces = Path.Combine(_root, "Pieces");
        _storeFolder = Path.Combine(_root, "Store");
        Directory.CreateDirectory(Path.Combine(_pieces, "Sketches"));
        Directory.CreateDirectory(Path.Combine(_pieces, "Archive 2"));
        Directory.CreateDirectory(Path.Combine(_pieces, "Archive 10"));
        File.WriteAllText(Path.Combine(_pieces, "motet.zycomp"), "{}");
        File.WriteAllText(Path.Combine(_pieces, "Kyrie.zycomp"), new string('x', 3000));
        File.WriteAllText(Path.Combine(_pieces, "kyrie.mid"), "MThd");
        File.WriteAllText(Path.Combine(_pieces, "notes.txt"), "text");
        File.WriteAllText(Path.Combine(_pieces, "hidden.zycomp"), "{}");
        File.SetAttributes(Path.Combine(_pieces, "hidden.zycomp"), FileAttributes.Hidden);
        File.SetLastWriteTime(Path.Combine(_pieces, "motet.zycomp"), new DateTime(2026, 11, 1, 9, 0, 0));
        File.SetLastWriteTime(Path.Combine(_pieces, "Kyrie.zycomp"), new DateTime(2026, 11, 10, 9, 0, 0));
    }

    public void Dispose()
    {
        try
        {
            File.SetAttributes(Path.Combine(_pieces, "hidden.zycomp"), FileAttributes.Normal);
            Directory.Delete(_root, recursive: true);
        }
        catch { }
    }

    private const string CompositionFilter =
        "Compositions and MIDI files (*.zycomp;*.mid)|*.zycomp;*.mid|Zylafaun Composition (*.zycomp)|*.zycomp|All Files (*.*)|*.*";

    // ── The filter ──────────────────────────────────────────────────────────────

    [Fact]
    public void A_filter_is_read_as_the_Windows_box_reads_it()
    {
        var types = FileTypeChoice.ParseFilter(CompositionFilter);

        Assert.Equal(3, types.Count);
        Assert.Equal("Compositions and MIDI files (*.zycomp;*.mid)", types[0].Label);
        Assert.Equal(new[] { ".zycomp", ".mid" }, types[0].Extensions);
        Assert.True(types[0].Matches("Kyrie.MID"));
        Assert.False(types[0].Matches("notes.txt"));
        Assert.True(types[2].ListsEveryFile);
        Assert.True(types[2].Matches("no extension"));
    }

    [Fact]
    public void An_empty_filter_lists_every_file()
        => Assert.True(Assert.Single(FileTypeChoice.ParseFilter("")).ListsEveryFile);

    // ── The listing ─────────────────────────────────────────────────────────────

    [Fact]
    public void A_folder_lists_its_folders_first_then_the_files_of_the_type_and_nothing_hidden()
    {
        var type = FileTypeChoice.ParseFilter(CompositionFilter)[1];

        var names = FolderListing.List(_pieces, type, FolderSortColumn.Name, false, out var error).Select(e => e.Name).ToList();

        Assert.Null(error);
        // Folder names in number order (2 before 10), then the files, case ignored.
        Assert.Equal(new[] { "Archive 2", "Archive 10", "Sketches", "Kyrie.zycomp", "motet.zycomp" }, names);
    }

    [Fact]
    public void Files_are_ordered_by_date_or_size_with_the_folders_kept_above()
    {
        var type = FileTypeChoice.ParseFilter(CompositionFilter)[1];

        var newestFirst = FolderListing.List(_pieces, type, FolderSortColumn.Modified, true, out _);
        Assert.True(newestFirst.Take(3).All(e => e.IsFolder));
        Assert.Equal(new[] { "Kyrie.zycomp", "motet.zycomp" }, newestFirst.Skip(3).Select(e => e.Name));

        var smallestFirst = FolderListing.List(_pieces, type, FolderSortColumn.Size, false, out _);
        Assert.Equal(new[] { "Archive 2", "Archive 10", "Sketches" }, smallestFirst.Take(3).Select(e => e.Name));
        Assert.Equal(new[] { "motet.zycomp", "Kyrie.zycomp" }, smallestFirst.Skip(3).Select(e => e.Name));
    }

    [Fact]
    public void A_folder_that_is_not_there_gives_an_empty_list_and_says_why()
    {
        var entries = FolderListing.List(Path.Combine(_root, "Nowhere"), null, FolderSortColumn.Name, false, out var error);

        Assert.Empty(entries);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void The_parent_of_a_folder_is_the_folder_holding_it_and_a_drive_has_none()
    {
        Assert.Equal(_root, FolderListing.ParentOf(_pieces));
        Assert.Null(FolderListing.ParentOf(Path.GetPathRoot(_root)!));
    }

    [Fact]
    public void Sizes_read_in_the_largest_unit_that_fits()
    {
        Assert.Equal("812 bytes", FolderListing.SizeText(812));
        Assert.Equal("3.4 KB", FolderListing.SizeText(3500));
        Assert.Equal("12.0 MB", FolderListing.SizeText(12 * 1024 * 1024));
    }

    // ── A typed name ────────────────────────────────────────────────────────────

    [Fact]
    public void A_saved_name_with_no_extension_takes_the_chosen_types_extension()
    {
        var types = FileTypeChoice.ParseFilter(CompositionFilter);

        var kind = FolderListing.ResolveTypedName(_pieces, "Op. 5 No. 2", forSave: true, types[1], ".zycomp", out var path, out _);
        Assert.Equal(FolderListing.TypedNameKind.File, kind);
        Assert.Equal(Path.Combine(_pieces, "Op. 5 No. 2.zycomp"), path);

        // Already carrying it, the name is left alone, whatever its case.
        FolderListing.ResolveTypedName(_pieces, "Gloria.ZYCOMP", true, types[1], ".zycomp", out path, out _);
        Assert.Equal(Path.Combine(_pieces, "Gloria.ZYCOMP"), path);

        // Under All Files a name with an extension of its own keeps it; one with none takes the default.
        FolderListing.ResolveTypedName(_pieces, "Gloria.txt", true, types[2], "zycomp", out path, out _);
        Assert.Equal(Path.Combine(_pieces, "Gloria.txt"), path);
        FolderListing.ResolveTypedName(_pieces, "Gloria", true, types[2], "zycomp", out path, out _);
        Assert.Equal(Path.Combine(_pieces, "Gloria.zycomp"), path);
    }

    [Fact]
    public void An_opened_name_with_no_extension_finds_the_file_that_has_one()
    {
        var types = FileTypeChoice.ParseFilter(CompositionFilter);

        FolderListing.ResolveTypedName(_pieces, "motet", forSave: false, types[0], ".zycomp", out var path, out _);

        Assert.Equal(Path.Combine(_pieces, "motet.zycomp"), path);
    }

    [Fact]
    public void A_typed_folder_is_a_folder_to_go_to_and_a_full_path_is_taken_whole()
    {
        Assert.Equal(FolderListing.TypedNameKind.Folder,
            FolderListing.ResolveTypedName(_pieces, "Sketches", false, null, null, out var path, out _));
        Assert.Equal(Path.Combine(_pieces, "Sketches"), path);

        Assert.Equal(FolderListing.TypedNameKind.Folder,
            FolderListing.ResolveTypedName(_pieces, "..", false, null, null, out path, out _));
        Assert.Equal(_root, path);

        string elsewhere = Path.Combine(_root, "Other", "piece.mid");
        Assert.Equal(FolderListing.TypedNameKind.File,
            FolderListing.ResolveTypedName(_pieces, elsewhere, true, null, null, out path, out _));
        Assert.Equal(elsewhere, path);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("what?.zycomp")]
    [InlineData("*.mid")]
    public void A_blank_name_or_one_no_file_can_carry_is_refused(string typed)
    {
        var kind = FolderListing.ResolveTypedName(_pieces, typed, true, null, ".zycomp", out _, out var refusal);

        Assert.Equal(FolderListing.TypedNameKind.Refused, kind);
        Assert.False(string.IsNullOrEmpty(refusal));
    }

    // ── The folders remembered ──────────────────────────────────────────────────

    [Fact]
    public void The_folder_used_last_stands_first_each_once_and_each_kind_keeps_its_own()
    {
        var store = new RecentFoldersStore(_storeFolder);
        Assert.Empty(store.Load());
        Assert.Null(store.LastFolderFor(".zycomp"));

        store.Note(_pieces, ".zycomp");
        store.Note(_root, ".mid");
        store.Note(_pieces.ToUpperInvariant(), ".ZYCOMP");

        var reread = new RecentFoldersStore(_storeFolder);
        Assert.Equal(new[] { _pieces.ToUpperInvariant(), _root }, reread.Load());
        Assert.Equal(_pieces.ToUpperInvariant(), reread.LastFolderFor(".zycomp"));
        Assert.Equal(_root, reread.LastFolderFor(".mid"));
        Assert.Null(reread.LastFolderFor(".sf2"));
    }

    [Fact]
    public void The_list_keeps_the_eight_most_recent_folders()
    {
        var store = new RecentFoldersStore(_storeFolder);
        for (int i = 1; i <= 10; i++) store.Note(Path.Combine(_root, "F" + i), null);

        var listed = store.Load();
        Assert.Equal(RecentFoldersStore.Capacity, listed.Count);
        Assert.Equal(Path.Combine(_root, "F10"), listed[0]);
        Assert.Equal(Path.Combine(_root, "F3"), listed[^1]);
    }

    [Fact]
    public void The_left_hand_list_holds_the_recent_folders_that_exist_then_places_then_drives()
    {
        var places = FolderListing.Places(new[] { _pieces, Path.Combine(_root, "Gone") });

        Assert.Equal(_pieces, Assert.Single(places, p => p.Kind == FolderPlaceKind.Recent).FolderPath);
        Assert.Equal("Pieces", places[0].Label);
        Assert.Contains(places, p => p.Kind == FolderPlaceKind.Drive
            && string.Equals(p.FolderPath, Path.GetPathRoot(_root), StringComparison.OrdinalIgnoreCase));
        // Recent first, drives last.
        var kinds = places.Select(p => p.Kind).ToList();
        Assert.Equal(kinds.OrderBy(k => (int)k), kinds);
    }

    // ── The window, with no screen ──────────────────────────────────────────────

    private HouseFileDialog NewDialog(HouseFileDialogKind kind, List<string> refusals, string fileName = "")
    {
        var dialog = new HouseFileDialog(kind)
        {
            Filter = CompositionFilter,
            DefaultExt = ".zycomp",
            FileName = fileName,
            InitialDirectory = _pieces,
            Title = kind == HouseFileDialogKind.Open ? "Open Composition" : "Save Composition As",
            FolderMemory = new RecentFoldersStore(_storeFolder),
            RemembersFolders = true,
            RecentFiles = () => Array.Empty<string>(),
        };
        dialog.ShowRefusal = refusals.Add;
        dialog.Prepare();
        return dialog;
    }

    [Fact]
    public void The_open_window_lists_the_folder_and_opens_the_file_clicked()
    {
        RunOnStaThread(() =>
        {
            EnsureApplicationResources();
            var refusals = new List<string>();
            var dialog = NewDialog(HouseFileDialogKind.Open, refusals);
            try
            {
                Assert.Equal("Open Composition", dialog.DialogTitle);
                Assert.Equal("Open", dialog.AcceptButton.Content);
                Assert.Equal(_pieces, dialog.CurrentFolder);
                Assert.Equal(_pieces, dialog.FolderBox.Text);
                Assert.Equal(new[] { "Archive 2", "Archive 10", "Sketches", "kyrie.mid", "Kyrie.zycomp", "motet.zycomp" },
                    dialog.Entries.Select(e => e.Name));

                // Nothing named: refused, the window stays.
                Assert.False(dialog.TryAccept());
                Assert.Single(refusals);

                // A click on a file names it; Open takes it and remembers the folder.
                Assert.True(dialog.HighlightEntry("motet.zycomp"));
                Assert.Equal("motet.zycomp", dialog.NameText);
                Assert.True(dialog.TryAccept());
                Assert.Equal(Path.Combine(_pieces, "motet.zycomp"), dialog.FileName);
                Assert.Equal(_pieces, new RecentFoldersStore(_storeFolder).LastFolderFor(".zycomp"));
                Assert.Equal(new[] { _pieces }, new RecentFoldersStore(_storeFolder).Load());
            }
            finally { dialog.Close(); }
        });
    }

    [Fact]
    public void The_open_window_refuses_a_file_that_is_not_there_and_goes_into_a_folder_named()
    {
        RunOnStaThread(() =>
        {
            EnsureApplicationResources();
            var refusals = new List<string>();
            var dialog = NewDialog(HouseFileDialogKind.Open, refusals);
            try
            {
                dialog.NameText = "nothing-of-this-name";
                Assert.False(dialog.TryAccept());
                Assert.Contains("nothing-of-this-name", Assert.Single(refusals));

                // A folder highlighted with the name box empty: Open shows that folder.
                dialog.NameText = string.Empty;
                Assert.True(dialog.HighlightEntry("Sketches"));
                Assert.Equal(string.Empty, dialog.NameText);
                Assert.False(dialog.TryAccept());
                Assert.Equal(Path.Combine(_pieces, "Sketches"), dialog.CurrentFolder);
                Assert.Empty(dialog.Entries);

                // A folder typed as the name: the same.
                dialog.NameText = "..";
                Assert.False(dialog.TryAccept());
                Assert.Equal(_pieces, dialog.CurrentFolder);
                Assert.Equal(string.Empty, dialog.NameText);

                // A folder that is not there leaves the list where it was.
                Assert.False(dialog.NavigateTo(Path.Combine(_root, "Nowhere")));
                Assert.Equal(_pieces, dialog.CurrentFolder);
                Assert.Equal(2, refusals.Count);
            }
            finally { dialog.Close(); }
        });
    }

    [Fact]
    public void The_file_type_list_decides_which_files_are_listed()
    {
        RunOnStaThread(() =>
        {
            EnsureApplicationResources();
            var dialog = NewDialog(HouseFileDialogKind.Open, new List<string>());
            try
            {
                dialog.TypeIndex = 1;
                Assert.Equal(new[] { "Kyrie.zycomp", "motet.zycomp" }, dialog.Entries.Where(e => !e.IsFolder).Select(e => e.Name));

                dialog.TypeIndex = 2;
                Assert.Equal(new[] { "kyrie.mid", "Kyrie.zycomp", "motet.zycomp", "notes.txt" },
                    dialog.Entries.Where(e => !e.IsFolder).Select(e => e.Name));
            }
            finally { dialog.Close(); }
        });
    }

    [Fact]
    public void The_save_window_adds_the_extension_and_asks_before_replacing_a_file()
    {
        RunOnStaThread(() =>
        {
            EnsureApplicationResources();
            var refusals = new List<string>();
            // A title with characters no file name can hold is offered with them replaced.
            var dialog = NewDialog(HouseFileDialogKind.Save, refusals, fileName: "Mass: Kyrie?");
            try
            {
                Assert.Equal("Save", dialog.AcceptButton.Content);
                Assert.Equal("Mass_ Kyrie_", dialog.NameText);

                var asked = new List<string>();
                bool replace = false;
                dialog.ConfirmReplace = path => { asked.Add(path); return replace; };

                // A file of the name is there: asked, declined, the window stays.
                dialog.NameText = "motet";
                Assert.False(dialog.TryAccept());
                Assert.Equal(Path.Combine(_pieces, "motet.zycomp"), Assert.Single(asked));

                // Agreed: taken.
                replace = true;
                Assert.True(dialog.TryAccept());
                Assert.Equal(Path.Combine(_pieces, "motet.zycomp"), dialog.FileName);
                Assert.Equal(2, asked.Count);
                Assert.Empty(refusals);
                // The dialog chooses the name; it writes nothing.
                Assert.Equal("{}", File.ReadAllText(Path.Combine(_pieces, "motet.zycomp")));
            }
            finally { dialog.Close(); }
        });
    }

    [Fact]
    public void The_save_window_takes_a_new_name_without_asking_and_refuses_a_folder_that_is_not_there()
    {
        RunOnStaThread(() =>
        {
            EnsureApplicationResources();
            var refusals = new List<string>();
            var dialog = NewDialog(HouseFileDialogKind.Save, refusals);
            try
            {
                dialog.ConfirmReplace = _ => throw new InvalidOperationException("asked about a file that is not there");

                dialog.NameText = Path.Combine(_root, "Nowhere", "Gloria");
                Assert.False(dialog.TryAccept());
                Assert.Single(refusals);

                dialog.NameText = "Gloria";
                Assert.True(dialog.TryAccept());
                Assert.Equal(Path.Combine(_pieces, "Gloria.zycomp"), dialog.FileName);
            }
            finally { dialog.Close(); }
        });
    }

    [Fact]
    public void The_window_opens_where_a_file_of_its_kind_was_last_used_and_a_test_copy_remembers_nothing()
    {
        RunOnStaThread(() =>
        {
            EnsureApplicationResources();
            var store = new RecentFoldersStore(_storeFolder);
            store.Note(Path.Combine(_pieces, "Sketches"), ".zycomp");
            store.Note(_root, ".mid");

            var dialog = new HouseFileDialog(HouseFileDialogKind.Open)
            {
                Filter = CompositionFilter, DefaultExt = "zycomp", FolderMemory = store, RemembersFolders = false,
            };
            dialog.ShowRefusal = _ => { };
            dialog.Prepare();
            try
            {
                Assert.Equal(Path.Combine(_pieces, "Sketches"), dialog.CurrentFolder);

                dialog.NavigateTo(_pieces);
                dialog.NameText = "motet";
                Assert.True(dialog.TryAccept());
                Assert.Equal(Path.Combine(_pieces, "Sketches"), store.LastFolderFor(".zycomp"));
            }
            finally { dialog.Close(); }
        });
    }

    /// <summary>
    /// The window's content laid out off screen at the size it first opens to: every button
    /// lies inside it and the file list draws its rows. Set ZZ_FILE_DIALOG_PNG to a folder to
    /// have a picture written there. The content is moved into a plain window to be shown: a
    /// house window is pulled onto the screen (D293), over his work.
    /// </summary>
    [Theory]
    [InlineData(HouseFileDialogKind.Open)]
    [InlineData(HouseFileDialogKind.Save)]
    public void No_control_of_the_window_is_cut_off(HouseFileDialogKind kind)
    {
        RunOnStaThread(() =>
        {
            EnsureApplicationResources();
            var store = new RecentFoldersStore(_storeFolder);
            store.Note(Path.Combine(_pieces, "Sketches"), ".mid");
            store.Note(_pieces, ".zycomp");
            var dialog = NewDialog(kind, new List<string>(), fileName: kind == HouseFileDialogKind.Save ? "Gloria" : "");
            var content = (FrameworkElement)dialog.Content;
            dialog.Content = null;
            const double width = 804, height = 480;
            var holder = new System.Windows.Controls.Border
            {
                Background = System.Windows.Media.Brushes.Black, Padding = new Thickness(8), Child = content,
                Width = width, Height = height,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            };
            var window = new Window
            {
                Left = -4000, Top = -4000, Width = width + 40, Height = height + 60,
                ShowActivated = false, ShowInTaskbar = false, Content = holder,
            };
            window.Show();
            try
            {
                Pump();
                dialog.HighlightEntry("motet.zycomp");
                Pump();
                holder.UpdateLayout();

                var cut = new List<string>();
                foreach (var button in DescendantsOf<System.Windows.Controls.Primitives.ButtonBase>(content))
                {
                    if (!button.IsVisible || AncestorOf<System.Windows.Controls.Primitives.ScrollBar>(button) != null) continue;
                    var r = button.TransformToAncestor(holder).TransformBounds(new Rect(button.RenderSize));
                    if (r.Left < -0.5 || r.Right > width + 0.5 || r.Top < -0.5 || r.Bottom > height + 0.5)
                        cut.Add($"'{(button as System.Windows.Controls.ContentControl)?.Content}' at {r}");
                }
                Assert.True(cut.Count == 0, "cut off: " + string.Join("; ", cut));
                Assert.Equal(dialog.Entries.Count, DescendantsOf<System.Windows.Controls.ListBoxItem>(dialog.FileList).Count());

                if (Environment.GetEnvironmentVariable("ZZ_FILE_DIALOG_PNG") is { Length: > 0 } folder)
                {
                    var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(
                        (int)(width * 2), (int)(height * 2), 192, 192, System.Windows.Media.PixelFormats.Pbgra32);
                    bmp.Render(holder);
                    var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
                    using var file = File.Create(Path.Combine(folder, $"file-dialog-{kind}.png"));
                    png.Save(file);
                }
            }
            finally
            {
                window.Close();
                dialog.Close();
            }
        });
    }

    private static IEnumerable<T> DescendantsOf<T>(DependencyObject root) where T : DependencyObject
    {
        int n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < n; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is T hit) yield return hit;
            foreach (var d in DescendantsOf<T>(child)) yield return d;
        }
    }

    private static T? AncestorOf<T>(DependencyObject start) where T : DependencyObject
    {
        for (var cur = System.Windows.Media.VisualTreeHelper.GetParent(start); cur != null; cur = System.Windows.Media.VisualTreeHelper.GetParent(cur))
            if (cur is T hit) return hit;
        return null;
    }

    private static void Pump()
    {
        for (int i = 0; i < 6; i++)
        {
            var frame = new System.Windows.Threading.DispatcherFrame();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            System.Windows.Threading.Dispatcher.PushFrame(frame);
        }
    }

    [Fact]
    public void With_nothing_remembered_the_window_opens_on_the_folder_of_the_most_recent_file()
    {
        RunOnStaThread(() =>
        {
            EnsureApplicationResources();
            var dialog = new HouseFileDialog(HouseFileDialogKind.Open)
            {
                Filter = CompositionFilter, DefaultExt = ".zycomp",
                FolderMemory = new RecentFoldersStore(_storeFolder), RemembersFolders = false,
                RecentFiles = () => new[]
                {
                    Path.Combine(_root, "Gone", "lost.zycomp"),
                    Path.Combine(_pieces, "Sketches", "a.zycomp"),
                    Path.Combine(_pieces, "motet.zycomp"),
                    Path.Combine(_pieces, "Kyrie.zycomp"),
                },
            };
            dialog.ShowRefusal = _ => { };
            dialog.Prepare();
            try
            {
                // The first recent file's folder is gone; the next one's is taken.
                Assert.Equal(Path.Combine(_pieces, "Sketches"), dialog.CurrentFolder);
                // Each folder that exists once under Recent folders, in the files' order.
                var recent = dialog.PlacesList.Items.Cast<HouseFileDialog.FolderPlaceRow>()
                    .Skip(1).TakeWhile(r => !r.IsHeading).Select(r => r.FolderPath).ToList();
                Assert.Equal(new[] { Path.Combine(_pieces, "Sketches"), _pieces }, recent);
            }
            finally { dialog.Close(); }
        });
    }

    [Fact]
    public void The_help_page_exists_and_no_Windows_file_box_is_left_in_the_places_converted()
    {
        string root = RepoRoot();
        Assert.True(File.Exists(Path.Combine(root, "Help", "Content", "file-dialog.md")));
        foreach (var file in new[] { Path.Combine("Views", "MainWindow.xaml.cs"), Path.Combine("Views", "Dialogs", "MidiExportDialog.xaml.cs") })
        {
            string text = File.ReadAllText(Path.Combine(root, file));
            Assert.DoesNotContain("OpenFileDialog", text);
            Assert.DoesNotContain("SaveFileDialog", text);
        }
    }

    private static void EnsureApplicationResources()
    {
        if (Application.Current != null) return;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
        {
            app.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
            });
        }
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Zylafaun.csproj")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static void RunOnStaThread(ThreadStart body)
    {
        Exception? error = null;
        var t = new Thread(() =>
        {
            try { body(); }
            catch (Exception ex) { error = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }
}
