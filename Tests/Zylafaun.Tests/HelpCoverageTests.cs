using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Enforces the drop-down help rule: every DropdownBar declared in XAML carries a
    /// "?" help button (structurally — the button is part of the control and cannot be
    /// turned off), so every bar MUST declare a HelpTopic, and the topic's markdown file
    /// must exist under Help/Content. A missing topic is a build-red failure here, not a
    /// silent "no help written yet" page at runtime.
    /// </summary>
    public class HelpCoverageTests
    {
        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Zylafaun.csproj")))
                dir = dir.Parent;
            Assert.NotNull(dir);
            return dir!.FullName;
        }

        private static IEnumerable<(string File, XElement Bar)> AllDropdownBars(string root)
        {
            foreach (string path in Directory.EnumerateFiles(Path.Combine(root, "Views"), "*.xaml", SearchOption.AllDirectories))
            {
                XDocument doc;
                try { doc = XDocument.Load(path); }
                catch { continue; } // a non-XML .xaml (none expected) is not this test's concern

                // The control's own definition file has a root of x:Class DropdownBar but no
                // DropdownBar *elements*; instances elsewhere appear as <prefix:DropdownBar>.
                foreach (var element in doc.Descendants().Where(e => e.Name.LocalName == "DropdownBar"))
                    yield return (path, element);
            }
        }

        [Fact]
        public void EveryDropdownBarDeclaresAHelpTopic()
        {
            string root = RepoRoot();
            var offenders = new List<string>();

            foreach (var (file, bar) in AllDropdownBars(root))
            {
                string? topic = bar.Attribute("HelpTopic")?.Value;
                if (string.IsNullOrWhiteSpace(topic))
                    offenders.Add($"{Path.GetRelativePath(root, file)}: DropdownBar '{bar.Attribute("Title")?.Value ?? bar.Attribute("Name")?.Value ?? "?"}' has no HelpTopic");
            }

            Assert.True(offenders.Count == 0,
                "Every DropdownBar must declare a HelpTopic:\n" + string.Join("\n", offenders));
        }

        [Fact]
        public void EveryDeclaredHelpTopicHasAContentFile()
        {
            string root = RepoRoot();
            string contentDir = Path.Combine(root, "Help", "Content");
            var offenders = new List<string>();

            foreach (var (file, bar) in AllDropdownBars(root))
            {
                string? topic = bar.Attribute("HelpTopic")?.Value;
                if (string.IsNullOrWhiteSpace(topic)) continue; // the other test reports this
                if (!File.Exists(Path.Combine(contentDir, topic + ".md")))
                    offenders.Add($"{Path.GetRelativePath(root, file)}: topic '{topic}' has no Help/Content/{topic}.md");
            }

            Assert.True(offenders.Count == 0,
                "Every HelpTopic needs its markdown file:\n" + string.Join("\n", offenders));
        }
    }
}
