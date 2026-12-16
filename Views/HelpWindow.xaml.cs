using System;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Navigation;
using Zylafaun.Services.Help;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Dialogs;
using Zylafaun.Views.Help;

namespace Zylafaun.Views
{
    /// <summary>
    /// Generic help window: hosts markdown content rendered by <see cref="HelpMarkdownRenderer"/>.
    /// Content is supplied per topic by <see cref="HelpService"/>; this window holds no topic-specific
    /// markup of its own. Built as a <see cref="DialogLiteWindow"/> so it shares the app's dialog chrome.
    ///
    /// On a development machine (the running exe can locate the project's Help\Content source folder),
    /// the window also offers an "Edit this page" button: the topic's markdown becomes an editable
    /// text box, and Save writes it back to the source file in the project (and to the copy beside
    /// the exe, so every later "?" shows the corrected text without a rebuild). Only the topic page
    /// is editable — the control list appended to a drawer's page is assembled live from the XAML.
    /// </summary>
    public partial class HelpWindow : DialogLiteWindow
    {
        private string? _topicKey;              // file name (no extension) under Help\Content; null for raw pages
        private string _topicMarkdown = string.Empty;
        private string _appendixMarkdown = string.Empty;   // drawer control list; not editable
        private string? _contentRoot;           // Help\Content beside the exe (images resolve here)
        private string? _sourceContentRoot;     // the project's Help\Content; null when not found
        private string _editStartText = string.Empty;
        private bool _editing;

        public HelpWindow()
        {
            InitializeComponent();
            // A Glossary word in the page ([text](glossary:slug), drawn in the link colour)
            // opens its entry in the Glossary (his order 2026-12-05). The renderer leaves
            // such a link's click to the window; a web link opens in the browser as before.
            AddHandler(Hyperlink.RequestNavigateEvent, new RequestNavigateEventHandler(GlossaryLink_RequestNavigate));
        }

        private void GlossaryLink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            string? slug = GlossaryService.LinkedSlug(e.Uri?.OriginalString);
            if (slug == null) return;   // a web link: the page's own handler opened it
            e.Handled = true;
            GlossaryWindow.ShowLinkedEntry(slug, this);
        }

        /// <summary>Render already-assembled <paramref name="markdown"/> with no known topic file
        /// (no editing offered). <paramref name="baseDirectory"/> resolves relative image paths.</summary>
        public void LoadContent(string markdown, string? baseDirectory)
        {
            ContentHost.Content = HelpMarkdownRenderer.Render(markdown, baseDirectory);
        }

        /// <summary>
        /// Show a topic page: <paramref name="topicMarkdown"/> followed by
        /// <paramref name="appendixMarkdown"/> (a drawer's live control list; empty for plain topics).
        /// When <paramref name="sourceContentRoot"/> is non-null the "Edit this page" button appears
        /// and Save writes <c>&lt;topicKey&gt;.md</c> there and to <paramref name="contentRoot"/>.
        /// </summary>
        public void LoadTopic(string topicKey, string topicMarkdown, string appendixMarkdown,
                              string contentRoot, string? sourceContentRoot)
        {
            _topicKey = topicKey;
            _topicMarkdown = topicMarkdown;
            _appendixMarkdown = appendixMarkdown ?? string.Empty;
            _contentRoot = contentRoot;
            _sourceContentRoot = sourceContentRoot;
            RenderView();

            if (!string.IsNullOrEmpty(topicKey) && sourceContentRoot != null)
            {
                EditBar.Visibility = Visibility.Visible;
                EditTargetText.Text = $"Page file: Help\\Content\\{topicKey}.md";
            }
        }

        private void RenderView()
        {
            string markdown = _appendixMarkdown.Length > 0
                ? _topicMarkdown + "\n\n" + _appendixMarkdown
                : _topicMarkdown;
            ContentHost.Content = HelpMarkdownRenderer.Render(markdown, _contentRoot);
        }

        private string SourceTopicPath => Path.Combine(_sourceContentRoot!, _topicKey + ".md");

        private void EditButton_Click(object sender, RoutedEventArgs e)
        {
            // Edit the true source text (the project file), not the assembled display page —
            // a missing topic starts from an empty box, not from the apology placeholder.
            string text = string.Empty;
            try
            {
                if (File.Exists(SourceTopicPath)) text = File.ReadAllText(SourceTopicPath);
            }
            catch (Exception ex)
            {
                CopyableErrorDialog.Show(this, "Could not read the help source file", ex);
                return;
            }
            _editStartText = text;
            EditBox.Text = text;
            SetEditing(true);
            EditBox.Focus();
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            string text = EditBox.Text;
            string fileName = _topicKey + ".md";
            try
            {
                File.WriteAllText(SourceTopicPath, text);
            }
            catch (Exception ex)
            {
                // Stay in edit mode — the typed text is still in the box, nothing is lost.
                CopyableErrorDialog.Show(this, "Could not save the help file", ex);
                return;
            }

            // Also refresh the copy beside the exe so every later "?" shows the new text
            // immediately, without a rebuild. Failure here is harmless (the next build copies it).
            try
            {
                if (_contentRoot != null) File.WriteAllText(Path.Combine(_contentRoot, fileName), text);
            }
            catch { }

            TraceLogger.LogInspectorEvent("Help", $"Saved edits to Help\\Content\\{fileName} ({text.Length} characters)");
            _topicMarkdown = text;
            SetEditing(false);
            RenderView();
        }

        /// <summary>
        /// Inserts a hidden note at the cursor: <c>&lt;!-- FOR-CLAUDE:  --&gt;</c>, with the cursor
        /// placed inside so the user can type straight away. The renderer strips such comments,
        /// so a note never appears on the page; a later Claude session digests each note, corrects
        /// the page text, and deletes the note (help-audit.ps1 reports pages holding notes).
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
                    "You changed the help text but have not saved. Discard the changes?",
                    "Unsaved help edits", this, "Discard changes", "Keep editing"))
            {
                return;
            }
            SetEditing(false);
        }

        private void SetEditing(bool editing)
        {
            _editing = editing;
            ViewScroller.Visibility = editing ? Visibility.Collapsed : Visibility.Visible;
            EditBox.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
            EditButton.Visibility = editing ? Visibility.Collapsed : Visibility.Visible;
            InsertNoteButton.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
            SaveButton.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
            CancelEditButton.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
            DialogTitle = editing ? $"Help — editing {_topicKey}.md" : "Help";
        }

        /// <summary>Closing the window (corner X, Esc) while unsaved edits exist asks first.</summary>
        protected override void OnClosing(CancelEventArgs e)
        {
            if (_editing && EditBox.Text != _editStartText &&
                !MessageBoxLite.ShowConfirmOverride(
                    "You changed the help text but have not saved. Close and discard the changes?",
                    "Unsaved help edits", this, "Discard changes", "Keep editing"))
            {
                e.Cancel = true;
                return;
            }
            base.OnClosing(e);
        }

        /// <summary>
        /// The chrome "?" on a help window states what it is: this window is itself a help dialog,
        /// and the distributed "?" buttons each give an overview of a dialog's function, while other
        /// "?" buttons inside a dialog explain individual parts in more detail.
        /// </summary>
        protected override void OnHelpRequested()
        {
            MessageBoxLite.Show(
                "This is a help dialog.\n\n" +
                "The “?” buttons distributed across the dialogs each give an overview of " +
                "that dialog’s function. Other “?” buttons inside a dialog " +
                "explain individual parts in more detail.\n\n" +
                "A word in teal opens its entry in the Glossary when clicked, " +
                "in the one Glossary window, beside this page if none is open.\n\n" +
                "You can select any of the page's text with the mouse and copy it: " +
                "right-click the selection and choose Copy. The page cannot be typed " +
                "into or pasted over here — changing it is done only through " +
                "“Edit this page”.\n\n" +
                "While the program is under development, an “Edit this page” button appears " +
                "at the bottom. It lets you correct or extend the page's text; Save writes the " +
                "text back to the page's file in the project. In edit mode, “Insert note to " +
                "Claude” places a hidden note at the cursor — write what is wrong in your own " +
                "words; the note never shows on the page, and Claude later reads it, corrects " +
                "the page, and removes the note. The control list at the bottom of " +
                "a drop-down bar's page is built live from the program itself and is not part " +
                "of the editable text.",
                "Help",
                this,
                mode: MessageBoxLiteMode.Informational);
        }
    }
}
