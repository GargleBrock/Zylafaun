using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Navigation;
using Zylafaun.Services.Help;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Dialogs;
using Zylafaun.Views.Help;

namespace Zylafaun.Views
{
    /// <summary>
    /// The Glossary (Help > Glossary, ruling D102): a searchable reference of the musical
    /// terms and foreign words used across the program. The entries are per-term markdown
    /// files under Help/Content/Glossary, loaded and searched by
    /// <see cref="GlossaryService"/>; the search box filters the term list live, and the
    /// selected term's entry renders at the right through <see cref="HelpMarkdownRenderer"/>.
    ///
    /// On a development machine (the running exe can locate the project's
    /// Help\Content\Glossary source folder) the window offers the same editing the help
    /// window offers a topic page: the selected entry's markdown becomes an editable text
    /// box, Save writes it back to the source file (and to the copy beside the exe), and
    /// "Insert note to Claude" leaves a hidden FOR-CLAUDE note for a later session.
    /// </summary>
    public partial class GlossaryWindow : DialogLiteWindow
    {
        private readonly string? _sourceGlossaryRoot;   // project Help\Content\Glossary; null when deployed
        private string _editStartText = string.Empty;
        private bool _editing;

        public GlossaryWindow()
        {
            InitializeComponent();
            _sourceGlossaryRoot = GlossaryService.FindSourceGlossaryRoot();
            if (_sourceGlossaryRoot != null) EditBar.Visibility = Visibility.Visible;
            // D563: a link from one entry to another rises from the page to here.
            AddHandler(Hyperlink.RequestNavigateEvent, new RequestNavigateEventHandler(EntryLink_RequestNavigate));
            RefreshList(preferredSlug: null);

            _current = this;
            Closed += (_, _) => { if (ReferenceEquals(_current, this)) _current = null; };
        }

        // ── One Glossary window at a time (D563 first amendment, 2026-12-05) ──

        // Per thread: the app has one UI thread; tests open windows on threads of their own.
        [ThreadStatic] private static GlossaryWindow? _current;

        /// <summary>The Glossary window now open, or null.</summary>
        public static GlossaryWindow? Current => _current;

        /// <summary>
        /// Help ▸ Glossary: brings the open Glossary forward, or opens one over
        /// <paramref name="owner"/>.
        /// </summary>
        public static GlossaryWindow Open(Window? owner)
        {
            if (_current is { } open)
            {
                BringForward(open);
                return open;
            }
            var window = new GlossaryWindow();
            if (owner != null) window.Owner = owner;
            window.Show();
            return window;
        }

        /// <summary>
        /// A click on a Glossary word in a help page (his order 2026-12-05: "first
        /// appearance only, build it"): the entry is shown in the open Glossary, brought
        /// forward where it stands; with none open, a new one opens beside
        /// <paramref name="beside"/> (the help page), at its right where it fits, else at
        /// its left, else against the screen's edge on the roomier side.
        /// </summary>
        public static GlossaryWindow ShowLinkedEntry(string slug, Window beside)
            => ShowLinkedEntry(slug, beside, new Rect(beside.Left, beside.Top,
                beside.ActualWidth > 0 ? beside.ActualWidth : beside.Width,
                beside.ActualHeight > 0 ? beside.ActualHeight : beside.Height));

        /// <summary>The same beside <paramref name="besideRect"/>, a place on the monitor
        /// <paramref name="beside"/> stands on (a cadence box's text, which is no window).</summary>
        public static GlossaryWindow ShowLinkedEntry(string slug, Window beside, Rect besideRect)
        {
            if (_current is { } open)
            {
                open.ShowEntry(slug);
                BringForward(open);
                return open;
            }

            var window = new GlossaryWindow();
            // Owned by the main window, not the help page: closing the page leaves the
            // Glossary standing.
            if (Application.Current?.MainWindow is { } main && !ReferenceEquals(main, beside)
                && !ReferenceEquals(main, window) && main.IsLoaded)
                window.Owner = main;
            window.ShowEntry(slug);

            var area = MonitorWorkArea.For(beside);
            if (area.Width > 0 && area.Height > 0 && !besideRect.IsEmpty
                && !double.IsNaN(besideRect.Width) && !double.IsNaN(besideRect.Height))
            {
                var place = PlaceBeside(besideRect, new Size(window.Width, window.Height), area, gap: 8);
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Left = place.Left;
                window.Top = place.Top;
            }
            window.Show();
            return window;
        }

        /// <summary>
        /// Where a window of <paramref name="size"/> stands beside <paramref name="beside"/>
        /// inside <paramref name="area"/> (all in DIPs): at its right, <paramref name="gap"/>
        /// away, where it fits; else at its left; else against the area's edge on the side
        /// with more room, covering as little of <paramref name="beside"/> as it must. Its
        /// top is level with <paramref name="beside"/>'s, kept inside the area.
        /// </summary>
        internal static Rect PlaceBeside(Rect beside, Size size, Rect area, double gap)
        {
            double rightRoom = area.Right - beside.Right - gap;
            double leftRoom = beside.Left - gap - area.Left;

            double left;
            if (rightRoom >= size.Width) left = beside.Right + gap;
            else if (leftRoom >= size.Width) left = beside.Left - gap - size.Width;
            else left = rightRoom >= leftRoom ? area.Right - size.Width : area.Left;
            left = Math.Max(area.Left, left);

            double top = Math.Max(area.Top, Math.Min(beside.Top, area.Bottom - size.Height));
            return new Rect(left, top, size.Width, size.Height);
        }

        private static void BringForward(Window window)
        {
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            if (window.IsVisible) window.Activate();
        }

        private void EntryLink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            string? slug = GlossaryService.LinkedSlug(e.Uri?.OriginalString);
            if (slug == null) return;   // a web link: the page's own handler opened it
            e.Handled = true;
            ShowEntry(slug);
        }

        /// <summary>
        /// Selects the entry with this slug and shows it, as a click on it in the term list
        /// does (D563, a link from another entry). When the search text hides the entry, the
        /// search box is emptied first so the whole list shows. False, with nothing changed,
        /// when no entry has the slug or an entry is being edited.
        /// </summary>
        public bool ShowEntry(string slug)
        {
            if (_editing || GlossaryService.FindBySlug(slug) == null) return false;
            bool listed = GlossaryService.Search(SearchBox.Text)
                .Any(entry => string.Equals(entry.Slug, slug, StringComparison.OrdinalIgnoreCase));
            if (!listed) SearchBox.Text = string.Empty;
            RefreshList(slug);
            return true;
        }

        private GlossaryEntry? SelectedEntry => TermList.SelectedItem as GlossaryEntry;

        private string? SourceEntryPath =>
            _sourceGlossaryRoot == null || SelectedEntry == null
                ? null
                : Path.Combine(_sourceGlossaryRoot, SelectedEntry.Slug + ".md");

        /// <summary>
        /// Refills the term list from the current search text. The previously selected
        /// entry stays selected when it survives the filter; otherwise the first listed
        /// term is selected (an empty result shows an empty list and a blank pane).
        /// </summary>
        private void RefreshList(string? preferredSlug)
        {
            var results = GlossaryService.Search(SearchBox.Text);
            TermList.ItemsSource = results;

            if (results.Count == 0)
            {
                ContentHost.Content = null;
                EditTargetText.Text = string.Empty;
                return;
            }

            int index = 0;
            if (preferredSlug != null)
            {
                for (int i = 0; i < results.Count; i++)
                {
                    if (string.Equals(results[i].Slug, preferredSlug, StringComparison.OrdinalIgnoreCase))
                    {
                        index = i;
                        break;
                    }
                }
            }
            TermList.SelectedIndex = index;
            TermList.ScrollIntoView(TermList.SelectedItem);
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            RefreshList(SelectedEntry?.Slug);
        }

        private void TermList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var entry = SelectedEntry;
            if (entry == null) return;
            ContentHost.Content = HelpMarkdownRenderer.Render(entry.FullText, GlossaryService.ContentRoot);
            ViewScroller.ScrollToTop();
            EditTargetText.Text = $"Entry file: Help\\Content\\Glossary\\{entry.Slug}.md";
        }

        private void EditButton_Click(object sender, RoutedEventArgs e)
        {
            string? path = SourceEntryPath;
            if (path == null) return;

            // Edit the true source text (the project file), not the cached copy.
            string text = string.Empty;
            try
            {
                if (File.Exists(path)) text = File.ReadAllText(path);
            }
            catch (Exception ex)
            {
                CopyableErrorDialog.Show(this, "Could not read the glossary entry file", ex);
                return;
            }
            _editStartText = text;
            EditBox.Text = text;
            SetEditing(true);
            EditBox.Focus();
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            var entry = SelectedEntry;
            string? path = SourceEntryPath;
            if (entry == null || path == null) return;

            string text = EditBox.Text;
            try
            {
                File.WriteAllText(path, text);
            }
            catch (Exception ex)
            {
                // Stay in edit mode — the typed text is still in the box, nothing is lost.
                CopyableErrorDialog.Show(this, "Could not save the glossary entry file", ex);
                return;
            }

            // Also refresh the copy beside the exe so the window (and any later search)
            // shows the new text immediately, without a rebuild. Failure here is harmless
            // (the next build copies it).
            try
            {
                File.WriteAllText(Path.Combine(GlossaryService.ContentRoot, entry.Slug + ".md"), text);
            }
            catch { }

            TraceLogger.LogInspectorEvent("Glossary",
                $"Saved edits to Help\\Content\\Glossary\\{entry.Slug}.md ({text.Length} characters)");

            GlossaryService.Reload();
            SetEditing(false);
            RefreshList(entry.Slug);
        }

        /// <summary>
        /// Inserts a hidden note at the cursor: <c>&lt;!-- FOR-CLAUDE:  --&gt;</c>, with the
        /// cursor placed inside so the user can type straight away. The renderer strips such
        /// comments, so a note never appears on the page; a later Claude session digests each
        /// note, corrects the entry, and deletes the note (help-audit.ps1 reports entries
        /// holding notes).
        /// </summary>
        private void InsertNoteButton_Click(object sender, RoutedEventArgs e)
        {
            const string opening = "<!-- FOR-CLAUDE: ";
            const string closing = " -->";
            int caret = EditBox.CaretIndex;
            EditBox.Text = EditBox.Text.Insert(caret, opening + closing);
            EditBox.CaretIndex = caret + opening.Length;
            EditBox.Focus();
        }

        private void CancelEditButton_Click(object sender, RoutedEventArgs e)
        {
            if (EditBox.Text != _editStartText &&
                !MessageBoxLite.ShowConfirmOverride(
                    "You changed the entry text but have not saved. Discard the changes?",
                    "Unsaved glossary edits", this, "Discard changes", "Keep editing"))
            {
                return;
            }
            SetEditing(false);
        }

        /// <summary>
        /// Entering edit mode swaps the rendered pane for the edit box and freezes the
        /// search box and the term list, so the entry being edited cannot change under
        /// the editor; leaving edit mode restores them.
        /// </summary>
        private void SetEditing(bool editing)
        {
            _editing = editing;
            ViewScroller.Visibility = editing ? Visibility.Collapsed : Visibility.Visible;
            EditBox.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
            EditButton.Visibility = editing ? Visibility.Collapsed : Visibility.Visible;
            InsertNoteButton.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
            SaveButton.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
            CancelEditButton.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
            SearchBox.IsEnabled = !editing;
            TermList.IsEnabled = !editing;
            DialogTitle = editing && SelectedEntry != null
                ? $"Glossary — editing {SelectedEntry.Slug}.md"
                : "Glossary";
        }

        /// <summary>Closing the window (corner X, Esc) while unsaved edits exist asks first.</summary>
        protected override void OnClosing(CancelEventArgs e)
        {
            if (_editing && EditBox.Text != _editStartText &&
                !MessageBoxLite.ShowConfirmOverride(
                    "You changed the entry text but have not saved. Close and discard the changes?",
                    "Unsaved glossary edits", this, "Discard changes", "Keep editing"))
            {
                e.Cancel = true;
                return;
            }
            base.OnClosing(e);
        }

        /// <summary>The chrome "?" states what this window is and how its parts work together.</summary>
        protected override void OnHelpRequested()
        {
            MessageBoxLite.Show(
                "This is the Glossary: a reference of the musical terms and foreign words " +
                "used across the program.\n\n" +
                "The Search box filters the term list as you type, matching the typed text " +
                "against each term's name and the full text of its entry, ignoring case. " +
                "Clicking a term in the list shows its entry at the right: the term's kind " +
                "and origin, its definition, where the program uses it, related terms, and " +
                "the reference works the definition is drawn from.\n\n" +
                "A term drawn in teal inside an entry is a link to another entry: clicking " +
                "it shows that entry, and empties the Search box if the box hid it.\n\n" +
                "You can select any of the entry's text with the mouse and copy it: " +
                "right-click the selection and choose Copy.\n\n" +
                "While the program is under development, an “Edit this entry” button appears " +
                "at the bottom. It lets you correct or extend the shown entry's text; Save " +
                "writes the text back to the entry's file in the project. In edit mode, " +
                "“Insert note to Claude” places a hidden note at the cursor — write what is " +
                "wrong in your own words; the note never shows on the page, and Claude later " +
                "reads it, corrects the entry, and removes the note.",
                "Glossary",
                this,
                mode: MessageBoxLiteMode.Informational);
        }
    }
}
