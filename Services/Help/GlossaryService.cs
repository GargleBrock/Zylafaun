using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Zylafaun.Services.Help
{
    /// <summary>
    /// One glossary entry: a markdown file under Help/Content/Glossary. The file name
    /// (without extension) is the slug; the file's first "# " line is the term shown in
    /// the glossary window's list; the whole file text is what searching matches against.
    /// </summary>
    public sealed class GlossaryEntry
    {
        public GlossaryEntry(string slug, string term, string fullText)
        {
            Slug = slug;
            Term = term;
            FullText = fullText;
        }

        /// <summary>File name without extension, e.g. "ambitus-ambitusclass".</summary>
        public string Slug { get; }

        /// <summary>The heading from the entry's "# " title line, e.g. "Ambitus / AmbitusClass".</summary>
        public string Term { get; }

        /// <summary>The entry file's whole markdown text (searched, and rendered by the window).</summary>
        public string FullText { get; }
    }

    /// <summary>
    /// Loads and searches the glossary: the folder of per-term markdown files under
    /// Help/Content/Glossary (D102). Takes no window — a caller with no UI can list,
    /// search, and read entries (D78); the Glossary window is one caller.
    /// </summary>
    public static class GlossaryService
    {
        /// <summary>Folder under Help/Content holding the per-term entry files.</summary>
        public const string GlossaryFolderName = "Glossary";

        /// <summary>The deployed glossary folder, beside the exe.</summary>
        public static string ContentRoot =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Help", "Content", GlossaryFolderName);

        private static List<GlossaryEntry>? _entries;

        /// <summary>
        /// Every glossary entry, sorted by term, loaded once and cached. Call
        /// <see cref="Reload"/> after an entry file changes on disk.
        /// </summary>
        public static IReadOnlyList<GlossaryEntry> AllEntries => _entries ??= LoadEntries();

        /// <summary>Drops the cache; the next read reloads every entry file.</summary>
        public static void Reload() => _entries = null;

        /// <summary>
        /// The entries matching <paramref name="query"/>: case-insensitive substring match,
        /// entries whose TERM contains the text first (alphabetical within the group), then
        /// entries whose body text contains it (alphabetical). An empty or whitespace query
        /// returns every entry.
        /// </summary>
        public static IReadOnlyList<GlossaryEntry> Search(string? query)
        {
            if (string.IsNullOrWhiteSpace(query)) return AllEntries;
            string needle = query.Trim();

            var byTerm = new List<GlossaryEntry>();
            var byBody = new List<GlossaryEntry>();
            foreach (var entry in AllEntries)
            {
                if (entry.Term.Contains(needle, StringComparison.OrdinalIgnoreCase))
                    byTerm.Add(entry);
                else if (entry.FullText.Contains(needle, StringComparison.OrdinalIgnoreCase))
                    byBody.Add(entry);
            }
            byTerm.AddRange(byBody);
            return byTerm;
        }

        /// <summary>The entry with this slug, or null when no such file was loaded.</summary>
        public static GlossaryEntry? FindBySlug(string slug) =>
            AllEntries.FirstOrDefault(e => string.Equals(e.Slug, slug, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// The start of a link from one entry to another (D563): an entry writes
        /// <c>[Crotchet](glossary:crotchet-quarter-note)</c>, the part after the colon being the
        /// linked entry's file name without ".md". Clicked in the Glossary window, such a link
        /// selects that entry; it never goes to the web browser.
        /// </summary>
        public const string LinkScheme = "glossary:";

        /// <summary>
        /// The slug a link to another entry names (<see cref="LinkScheme"/>), or null when
        /// <paramref name="url"/> is not such a link (a web address, an empty slug).
        /// </summary>
        public static string? LinkedSlug(string? url)
        {
            if (url == null || !url.StartsWith(LinkScheme, StringComparison.OrdinalIgnoreCase)) return null;
            string slug = url.Substring(LinkScheme.Length).Trim();
            return slug.Length == 0 ? null : slug;
        }

        /// <summary>
        /// The project's Help\Content\Glossary source folder, found by walking up from the
        /// exe's directory to the folder holding Zylafaun.csproj — the same walk the help
        /// service makes for topic pages. Null in a deployed build; then the glossary window
        /// offers no editing.
        /// </summary>
        public static string? FindSourceGlossaryRoot()
        {
            try
            {
                var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "Zylafaun.csproj")))
                    {
                        string candidate = Path.Combine(dir.FullName, "Help", "Content", GlossaryFolderName);
                        return Directory.Exists(candidate) ? candidate : null;
                    }
                    dir = dir.Parent;
                }
            }
            catch
            {
                // fall through to null — no editing offered
            }
            return null;
        }

        private static List<GlossaryEntry> LoadEntries()
        {
            var entries = new List<GlossaryEntry>();
            string root = ContentRoot;
            if (!Directory.Exists(root)) return entries;

            foreach (string path in Directory.EnumerateFiles(root, "*.md"))
            {
                string text;
                try { text = File.ReadAllText(path); }
                catch { continue; }   // an unreadable file is skipped, not fatal

                string slug = Path.GetFileNameWithoutExtension(path);
                entries.Add(new GlossaryEntry(slug, ExtractTerm(text, slug), text));
            }

            entries.Sort((a, b) => string.Compare(a.Term, b.Term, StringComparison.OrdinalIgnoreCase));
            return entries;
        }

        /// <summary>The first "# " heading line's text; the slug when the file has none.</summary>
        private static string ExtractTerm(string markdown, string fallback)
        {
            foreach (string raw in markdown.Split('\n'))
            {
                string line = raw.TrimEnd('\r').Trim();
                if (line.StartsWith("# ", StringComparison.Ordinal))
                    return line.Substring(2).Trim();
            }
            return fallback;
        }
    }
}
