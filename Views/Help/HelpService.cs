using System;
using System.IO;
using System.Windows;

namespace Zylafaun.Views.Help
{
    /// <summary>
    /// Single entry point for showing help. Call <see cref="Show"/> with a topic key (the file name,
    /// without extension, of a markdown file under Help/Content). Replaces the old pattern of
    /// constructing a <see cref="HelpWindow"/> directly with a hard-coded enum topic.
    /// A <see cref="Controls.DropdownBar"/>'s "?" goes through <see cref="ShowForDrawer"/>, which
    /// appends the drawer's live control list (<see cref="DrawerHelpBuilder"/>) to the topic page.
    ///
    /// On a development machine the window offers in-place editing of the topic file: the service
    /// locates the project's Help\Content source folder by walking up from the exe's directory to
    /// the folder holding Zylafaun.csproj. In a deployed build that walk finds nothing and the
    /// edit button never appears.
    /// </summary>
    public static class HelpService
    {
        /// <summary>Folder (under the app base directory) holding the per-topic markdown content.</summary>
        public const string ContentFolderName = "Help";

        private static string ContentRoot =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ContentFolderName, "Content");

        private static string? _sourceContentRoot;
        private static bool _sourceContentRootSearched;

        /// <summary>
        /// Show the help window for <paramref name="topicKey"/>. If no content file exists for the key,
        /// a friendly "no help written yet" page is shown instead of failing.
        /// </summary>
        /// <param name="topicKey">File name (no extension) under Help/Content, e.g. "navigator".</param>
        /// <param name="owner">Owning window, used for centring and modality.</param>
        /// <param name="modal">When true, opens with ShowDialog; otherwise non-modal Show.</param>
        public static HelpWindow Show(string topicKey, Window? owner = null, bool modal = false)
        {
            var window = CreateTopicWindow(topicKey, appendixMarkdown: string.Empty, owner);
            if (modal) window.ShowDialog();
            else window.Show();
            return window;
        }

        /// <summary>
        /// Show the help page for a <see cref="Controls.DropdownBar"/>: the bar's topic content,
        /// followed by the control explanations assembled live from the drawer's element tree.
        /// A bar with no <see cref="Controls.DropdownBar.HelpTopic"/> gets a loud placeholder page
        /// (the coverage test fails on such a bar; this is the runtime backstop).
        /// </summary>
        public static HelpWindow ShowForDrawer(Controls.DropdownBar bar, Window? owner = null)
        {
            string controls = DrawerHelpBuilder.BuildControlsSection(bar.DrawerContent);

            if (string.IsNullOrEmpty(bar.HelpTopic))
            {
                string markdown =
                    $"# {bar.Title}\n\nNo help topic is assigned to this bar yet. Every drop-down bar" +
                    " must declare a HelpTopic naming a markdown file under Help/Content.";
                if (controls.Length > 0)
                    markdown = markdown + "\n\n" + controls;
                return ShowMarkdown(markdown, owner);
            }

            var window = CreateTopicWindow(bar.HelpTopic, controls, owner);
            window.Show();
            return window;
        }

        /// <summary>
        /// Show a topic page followed by the control explanations assembled live
        /// from an arbitrary element tree — the drawer treatment for a "?" that
        /// lives outside a <see cref="Controls.DropdownBar"/> (e.g. the piano
        /// roll's Search Replay strip).
        /// </summary>
        public static HelpWindow ShowForElement(string topicKey, object? elementTreeRoot, Window? owner = null)
        {
            string controls = DrawerHelpBuilder.BuildControlsSection(elementTreeRoot);
            var window = CreateTopicWindow(topicKey, controls, owner);
            window.Show();
            return window;
        }

        /// <summary>Show already-assembled markdown (no topic file, so no editing).
        /// Image paths resolve against Help/Content.</summary>
        public static HelpWindow ShowMarkdown(string markdown, Window? owner = null, bool modal = false)
        {
            var window = new HelpWindow();
            if (owner != null) window.Owner = owner;
            window.LoadContent(markdown, ContentRoot);
            if (modal) window.ShowDialog();
            else window.Show();
            return window;
        }

        private static HelpWindow CreateTopicWindow(string topicKey, string appendixMarkdown, Window? owner)
        {
            var window = new HelpWindow();
            if (owner != null) window.Owner = owner;
            window.LoadTopic(topicKey, LoadTopicMarkdown(topicKey), appendixMarkdown,
                ContentRoot, FindSourceContentRoot());
            return window;
        }

        /// <summary>The topic file's markdown, or the "no help written yet" page when the
        /// file is missing or unreadable — a ? button never opens a blank window.</summary>
        public static string LoadTopicMarkdown(string topicKey)
        {
            string path = Path.Combine(ContentRoot, topicKey + ".md");
            if (!File.Exists(path)) return MissingTopicMarkdown(topicKey);
            try { return File.ReadAllText(path); }
            catch { return MissingTopicMarkdown(topicKey); }
        }

        private static string MissingTopicMarkdown(string topicKey) =>
            $"# Help\n\nApologies, no help written yet for {topicKey}.";

        /// <summary>
        /// The project's Help\Content folder, found by walking up from the exe's directory to the
        /// folder containing Zylafaun.csproj. Null when not found (a deployed build) — then the
        /// help window offers no editing. Searched once and cached for the app's lifetime.
        /// </summary>
        private static string? FindSourceContentRoot()
        {
            if (_sourceContentRootSearched) return _sourceContentRoot;
            _sourceContentRootSearched = true;
            try
            {
                var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "Zylafaun.csproj")))
                    {
                        string candidate = Path.Combine(dir.FullName, ContentFolderName, "Content");
                        if (Directory.Exists(candidate)) _sourceContentRoot = candidate;
                        break;
                    }
                    dir = dir.Parent;
                }
            }
            catch
            {
                _sourceContentRoot = null;
            }
            return _sourceContentRoot;
        }
    }
}
