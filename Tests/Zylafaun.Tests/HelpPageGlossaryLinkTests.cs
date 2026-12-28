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
using System.Windows.Threading;
using Xunit;
using Zylafaun.Services.Help;
using Zylafaun.Views;
using Zylafaun.Views.Controls.ContrapuntalStyleSelector;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D563 first amendment (his note of 2026-12-04, "Can we create hot links in these help
    /// files to the appropriate glossary entry", and his answer of 2026-12-05, "first
    /// appearance only, build it"): a help page links a Glossary term the first time it
    /// appears ([text](glossary:slug)); a click on it shows the entry in the one Glossary
    /// window, which opens beside the help page when none is open.
    /// </summary>
    public class HelpPageGlossaryLinkTests
    {
        private static readonly Regex GlossaryLink = new(@"\]\(glossary:(?<slug>[^)]+)\)", RegexOptions.Compiled);

        [Fact]
        public void Every_Glossary_link_in_a_help_page_names_an_entry_that_exists()
        {
            string content = SourceContentFolder();
            string glossary = Path.Combine(content, GlossaryService.GlossaryFolderName);
            var broken = new List<string>();
            foreach (string path in Directory.EnumerateFiles(content, "*.md"))
            {
                foreach (Match m in GlossaryLink.Matches(File.ReadAllText(path)))
                {
                    string slug = m.Groups["slug"].Value;
                    if (!File.Exists(Path.Combine(glossary, slug + ".md")))
                        broken.Add($"{Path.GetFileName(path)} links to '{slug}', which has no entry file");
                }
            }
            Assert.True(broken.Count == 0, string.Join("\n", broken));
        }

        /// <summary>The pages behind the Annotations tab's card and the textures' cards are left out:
        /// each of their entries is shown on a card without most of the others, and a card links an
        /// entry once.</summary>
        [Fact]
        public void A_help_page_links_each_Glossary_entry_once_only()
        {
            var twice = new List<string>();
            foreach (string path in Directory.EnumerateFiles(SourceContentFolder(), "*.md")
                         .Where(p => Path.GetFileName(p) is not (EventPropertiesDialog.CardPage or OrganumTextureCatalog.CardPage)))
            {
                twice.AddRange(GlossaryLink.Matches(File.ReadAllText(path))
                    .Select(m => m.Groups["slug"].Value.ToLowerInvariant())
                    .GroupBy(slug => slug)
                    .Where(g => g.Count() > 1)
                    .Select(g => $"{Path.GetFileName(path)} links '{g.Key}' {g.Count()} times"));
            }
            Assert.True(twice.Count == 0, string.Join("\n", twice));
        }

        [Fact]
        public void The_idiom_help_page_links_its_Glossary_terms()
        {
            string text = File.ReadAllText(Path.Combine(SourceContentFolder(), "composition-idiom-attributes.md"));
            var linked = GlossaryLink.Matches(text).Select(m => m.Groups["slug"].Value).ToHashSet();
            Assert.Contains("idiom-idiom-context-idiom-resource-idiomorigin", linked);
            Assert.Contains("style-period-school", linked);
            Assert.Contains("atom-attribute-zyattribute", linked);
        }

        [Fact]
        public void The_Glossary_opens_at_the_right_of_the_page_where_it_fits_else_at_its_left_else_on_the_roomier_side()
        {
            var area = new Rect(0, 0, 2000, 1000);
            var size = new Size(900, 600);

            // Room at the right.
            var right = GlossaryWindow.PlaceBeside(new Rect(100, 200, 800, 600), size, area, gap: 8);
            Assert.Equal(908, right.Left);
            Assert.Equal(200, right.Top);

            // No room at the right, room at the left.
            var left = GlossaryWindow.PlaceBeside(new Rect(1000, 200, 800, 600), size, area, gap: 8);
            Assert.Equal(92, left.Left);

            // Room on neither side: against the edge of the roomier side (here the right,
            // 492 against 392).
            var neither = GlossaryWindow.PlaceBeside(new Rect(400, 100, 1100, 600), size, area, gap: 8);
            Assert.Equal(1100, neither.Left);

            // The same with the left roomier: against the left edge.
            var neitherLeft = GlossaryWindow.PlaceBeside(new Rect(500, 100, 1100, 600), size, area, gap: 8);
            Assert.Equal(0, neitherLeft.Left);

            // The top stays inside the area.
            var low = GlossaryWindow.PlaceBeside(new Rect(100, 700, 800, 200), size, area, gap: 8);
            Assert.Equal(400, low.Top);
        }

        [Fact]
        public void A_click_on_a_Glossary_word_in_a_help_page_shows_the_entry_in_the_open_Glossary()
        {
            RunOnStaThread(() =>
            {
                EnsureApplicationResources();
                GlossaryService.Reload();

                // Neither window is shown: a shown DialogLite is pulled onto a monitor, and the
                // test must not put a window over his work. The click needs no showing.
                var glossary = new GlossaryWindow();
                var help = new HelpWindow();
                try
                {
                    Assert.Same(glossary, GlossaryWindow.Current);

                    help.LoadContent(
                        "Pick a [style](glossary:style-period-school) and a [mode](glossary:modal-mode-modality-church-mode).",
                        baseDirectory: null);
                    Pump();

                    Click(LinkIn(help, "glossary:style-period-school"));
                    Assert.Same(glossary, GlossaryWindow.Current);
                    Assert.Equal("style-period-school", ((GlossaryEntry)glossary.TermList.SelectedItem).Slug);

                    // A second word: the same window, the other entry.
                    Click(LinkIn(help, "glossary:modal-mode-modality-church-mode"));
                    Assert.Same(glossary, GlossaryWindow.Current);
                    Assert.Equal("modal-mode-modality-church-mode", ((GlossaryEntry)glossary.TermList.SelectedItem).Slug);

                    // Help ▸ Glossary brings the open one forward rather than making a second.
                    Assert.Same(glossary, GlossaryWindow.Open(owner: null));
                }
                finally
                {
                    help.Close();
                    glossary.Close();
                }
            });
        }

        private static Hyperlink LinkIn(HelpWindow help, string uri)
        {
            var page = Assert.IsType<RichTextBox>(help.ContentHost.Content);
            return page.Document.Blocks.OfType<Paragraph>()
                .SelectMany(p => p.Inlines.OfType<Hyperlink>())
                .Single(l => l.NavigateUri?.OriginalString == uri);
        }

        // The click as a screen reader gives it: the same Click as the mouse's.
        private static void Click(Hyperlink link)
        {
            var peer = new HyperlinkAutomationPeer(link);
            ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
            Pump();
        }

        private static string SourceContentFolder()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Zylafaun.csproj")))
                dir = dir.Parent;
            Assert.NotNull(dir);
            return Path.Combine(dir!.FullName, "Help", "Content");
        }

        private static void Pump(int rounds = 6)
        {
            for (int i = 0; i < rounds; i++)
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
            }
        }

        private static void EnsureApplicationResources()
        {
            var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox", "MenuStyles" })
            {
                var source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute);
                if (app.Resources.MergedDictionaries.Any(d => d.Source == source)) continue;
                try { app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = source }); } catch { }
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
