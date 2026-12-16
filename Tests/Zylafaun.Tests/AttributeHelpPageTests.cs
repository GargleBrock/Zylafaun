using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Xunit;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Help;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His note at the head of Help/Content/attribute-creation.md, carried out 2026-12-06:
    /// "We do not want descriptions of the dialog or it's workings we step by step
    /// insturctions on how to use the dialog. Rely on the help card and the glossary for
    /// all else. The glossary should have the explanation of attributes, for example. Refer
    /// the user to the glossary for attributes". The page is steps; what each control does
    /// is on that control's own help card (or its tooltip of twelve words or fewer); what
    /// an attribute is made of is in the Glossary entry the page links.
    /// </summary>
    public class AttributeHelpPageTests
    {
        private static readonly Regex GlossaryLink = new(@"\]\(glossary:(?<slug>[^)]+)\)", RegexOptions.Compiled);

        [Fact]
        public void The_attribute_help_page_gives_steps_and_points_to_the_Glossary()
        {
            string text = File.ReadAllText(Path.Combine(SourceContentFolder(), "attribute-creation.md"));

            Assert.DoesNotContain("FOR-CLAUDE", text);
            foreach (string task in new[]
                     {
                         "## To open this bar", "## To create an attribute", "## To add an atom",
                         "## To change an atom in the list", "## To remove or reorder atoms",
                         "## To change an attribute that already exists", "## If the attribute is not added",
                         "## To start over, or to leave without adding",
                     })
                Assert.Contains(task, text);

            // Each task that is a sequence starts at a step numbered 1 in bold.
            Assert.True(Regex.Matches(text, @"(?m)^\*\*1\.\*\* ").Count >= 5,
                "the page's tasks are to be numbered steps, each starting at a bold 1.");

            var linked = GlossaryLink.Matches(text).Select(m => m.Groups["slug"].Value).ToHashSet();
            Assert.Contains("atom-attribute-zyattribute", linked);
            Assert.Contains("idiom-idiom-context-idiom-resource-idiomorigin", linked);
        }

        [Fact]
        public void The_Glossary_entry_for_attributes_names_what_an_attribute_is_made_of()
        {
            string text = File.ReadAllText(
                Path.Combine(SourceContentFolder(), "Glossary", "atom-attribute-zyattribute.md"));

            // The attribute's own value (D533 second amendment) is the sixth part.
            foreach (string part in new[] { "**Name**", "**symbol**", "**value**", "**atoms**", "**Type**", "**time shape**", "**atom**" })
                Assert.Contains(part, text);
            // An attribute may have no atom at all (D533 first amendment): the entry no
            // longer says "one or more".
            Assert.DoesNotContain("one or more atoms", text);
            Assert.Contains("system attribute library", text);
        }

        [Fact]
        public void Every_control_of_the_attribute_editor_that_is_pressed_or_typed_in_has_a_help_card_or_a_short_tooltip()
        {
            RunOnStaThread(() =>
            {
                // A host names the place a new attribute goes; the submit button's tooltip
                // is written from that name.
                var control = new AttributeDefinitionControl { DestinationName = "Composition" };

                var bare = new List<string>();
                var longTips = new List<string>();
                foreach (FrameworkElement element in InputControlsOf(control))
                {
                    bool card = !string.IsNullOrWhiteSpace(HelpCard.GetText(element));
                    string tip = element.ToolTip as string ?? "";
                    if (!card && tip.Length == 0) bare.Add(NameOf(element));
                    // A tooltip of more than twelve words is to be a help card (his order
                    // 2026-08-06).
                    if (!card && WordCount(tip) > 12) longTips.Add($"{NameOf(element)} ({WordCount(tip)} words)");
                }

                Assert.True(bare.Count == 0, "no help card and no tooltip on: " + string.Join(", ", bare));
                Assert.True(longTips.Count == 0, "a tooltip of more than twelve words on: " + string.Join(", ", longTips));
            });
        }

        /// <summary>Every button, tick box, list, drop list and text box of the control.</summary>
        private static IEnumerable<FrameworkElement> InputControlsOf(DependencyObject root)
        {
            foreach (object child in LogicalTreeHelper.GetChildren(root))
            {
                if (child is not DependencyObject node) continue;
                if (node is FrameworkElement element && node is ButtonBase or Selector or TextBoxBase)
                    yield return element;
                foreach (FrameworkElement deeper in InputControlsOf(node))
                    yield return deeper;
            }
        }

        private static string NameOf(FrameworkElement element) =>
            element.Name.Length > 0 ? element.Name : element.GetType().Name;

        private static int WordCount(string text) =>
            text.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;

        private static string SourceContentFolder()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Zylafaun.csproj")))
                dir = dir.Parent;
            Assert.NotNull(dir);
            return Path.Combine(dir!.FullName, "Help", "Content");
        }

        private static void EnsureApplicationResources()
        {
            var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite" })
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
                try { EnsureApplicationResources(); body(); }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}
