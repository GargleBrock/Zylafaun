using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Documents;
using Xunit;
using Zylafaun.Services.Help;
using Zylafaun.Views;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D563: a glossary entry can link to another entry ([text](glossary:slug)); every
    /// note-value entry carries a link to every other note value, and a click on such a
    /// link in the Glossary window shows the linked entry.
    /// </summary>
    public class GlossaryLinkTests
    {
        /// <summary>The twelve note values, longest first, by entry file name.</summary>
        private static readonly string[] NoteValueSlugs =
        {
            "maxima-large-octuple-whole-note",
            "longa-long-quadruple-whole-note",
            "breve-double-whole-note",
            "semibreve-whole-note",
            "minim-half-note",
            "crotchet-quarter-note",
            "quaver-eighth-note",
            "semiquaver-sixteenth-note",
            "demisemiquaver-thirty-second-note",
            "hemidemisemiquaver-sixty-fourth-note",
            "semihemidemisemiquaver-128th-note",
            "demisemihemidemisemiquaver-256th-note",
        };

        private static readonly Regex GlossaryLink = new(@"\]\(glossary:(?<slug>[^)]+)\)", RegexOptions.Compiled);

        [Fact]
        public void A_link_to_an_entry_is_read_from_its_url_and_a_web_link_is_not()
        {
            Assert.Equal("minim-half-note", GlossaryService.LinkedSlug("glossary:minim-half-note"));
            Assert.Equal("minim-half-note", GlossaryService.LinkedSlug("Glossary:minim-half-note"));
            Assert.Null(GlossaryService.LinkedSlug("glossary:"));
            Assert.Null(GlossaryService.LinkedSlug("https://example.org/glossary:x"));
            Assert.Null(GlossaryService.LinkedSlug(null));
        }

        [Fact]
        public void Every_link_between_entries_names_an_entry_that_exists()
        {
            string folder = SourceGlossaryFolder();
            var broken = new List<string>();
            foreach (string path in Directory.EnumerateFiles(folder, "*.md"))
            {
                foreach (Match m in GlossaryLink.Matches(File.ReadAllText(path)))
                {
                    string slug = m.Groups["slug"].Value;
                    if (!File.Exists(Path.Combine(folder, slug + ".md")))
                        broken.Add($"{Path.GetFileName(path)} links to '{slug}', which has no entry file");
                }
            }
            Assert.True(broken.Count == 0, string.Join("\n", broken));
        }

        [Fact]
        public void Every_note_value_entry_links_to_every_other_note_value()
        {
            string folder = SourceGlossaryFolder();
            foreach (string slug in NoteValueSlugs)
            {
                string path = Path.Combine(folder, slug + ".md");
                Assert.True(File.Exists(path), $"no glossary entry {slug}.md");
                var linked = GlossaryLink.Matches(File.ReadAllText(path))
                    .Select(m => m.Groups["slug"].Value)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                var missing = NoteValueSlugs.Where(other => other != slug && !linked.Contains(other)).ToList();
                Assert.True(missing.Count == 0, $"{slug}.md has no link to: {string.Join(", ", missing)}");
            }
        }

        [Fact]
        public void A_click_on_a_link_shows_the_linked_entry_and_clears_a_search_that_hid_it()
        {
            RunOnStaThread(() =>
            {
                EnsureApplicationResources();
                GlossaryService.Reload();
                var window = new GlossaryWindow();
                try
                {
                    // Searching "crochet" (the French word the crotchet is named from) lists
                    // the crotchet and hides the minim.
                    window.SearchBox.Text = "crochet";
                    Assert.DoesNotContain(window.TermList.Items.Cast<GlossaryEntry>(), e => e.Slug == "minim-half-note");
                    Assert.True(window.ShowEntry("crotchet-quarter-note"));
                    Assert.Equal("crochet", window.SearchBox.Text);
                    Assert.Equal("crotchet-quarter-note", ((GlossaryEntry)window.TermList.SelectedItem).Slug);

                    var page = Assert.IsType<RichTextBox>(window.ContentHost.Content);
                    var link = LinksIn(page.Document)
                        .Single(l => l.NavigateUri?.OriginalString == "glossary:minim-half-note");

                    // The click as a screen reader gives it: the same Click as the mouse's.
                    var peer = new HyperlinkAutomationPeer(link);
                    ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();

                    Assert.Equal(string.Empty, window.SearchBox.Text);
                    Assert.Equal("minim-half-note", ((GlossaryEntry)window.TermList.SelectedItem).Slug);
                    var shown = Assert.IsType<RichTextBox>(window.ContentHost.Content);
                    Assert.Contains("Minim / Half note", new TextRange(shown.Document.ContentStart, shown.Document.ContentEnd).Text);

                    // A slug with no entry changes nothing.
                    Assert.False(window.ShowEntry("no-such-entry"));
                    Assert.Equal("minim-half-note", ((GlossaryEntry)window.TermList.SelectedItem).Slug);
                }
                finally
                {
                    window.Close();
                }
            });
        }

        private static IEnumerable<Hyperlink> LinksIn(FlowDocument document)
        {
            foreach (var block in document.Blocks.OfType<Paragraph>())
                foreach (var link in block.Inlines.OfType<Hyperlink>())
                    yield return link;
        }

        private static string SourceGlossaryFolder()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Zylafaun.csproj")))
                dir = dir.Parent;
            Assert.NotNull(dir);
            return Path.Combine(dir!.FullName, "Help", "Content", GlossaryService.GlossaryFolderName);
        }

        // The one Application of the test run carries the house styles whichever window
        // test creates it: the others skip their own setup once one exists.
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
}
