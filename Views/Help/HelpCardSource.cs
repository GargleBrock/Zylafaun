using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Zylafaun.Views.Help;

/// <summary>
/// Writes an edited help card back into the XAML file that authors it
/// (his order 2026-08-23: the cards are to be editable while the app runs). The
/// tip's words live as the attached properties <c>help:HelpCard.Title</c>
/// and <c>help:HelpCard.Text</c> on a control in a XAML file under the
/// project, so the edit persists by rewriting those two attribute values in that
/// file — the same way the help window's "Edit this page" writes a topic's markdown
/// back into <c>Help\Content</c>. There is no separate store of edits: the source
/// file IS the store, and the running app shows the edit at once because the
/// attached properties on the live control are set to the new words as well.
///
/// The project folder is found by walking up from the exe's directory to the
/// folder holding <c>Zylafaun.csproj</c>; a deployed build has none, and then no
/// edit control is offered. The tip to rewrite is found by its CURRENT text: every
/// XAML file under the project is searched for an <c>HelpCard.Text</c>
/// attribute whose decoded value equals the card's text. Exactly one match is
/// rewritten; none, or more than one (the same words authored on two controls),
/// is reported and nothing is written.
/// </summary>
public static class HelpCardSource
{
    private static string? _sourceRoot;
    private static bool _sourceRootSearched;

    /// <summary>True when the project's source folder was found, so edits can be written back.</summary>
    public static bool IsAvailable => SourceRoot != null;

    /// <summary>
    /// A folder to use as the project root instead of searching for one — for tests
    /// and harnesses, which point it at a copy rather than at the real source.
    /// </summary>
    public static string? SourceRootOverride { get; set; }

    /// <summary>
    /// The folder holding <c>Zylafaun.csproj</c>, found once by walking up from the exe's
    /// directory; null in a deployed build.
    /// </summary>
    public static string? SourceRoot
    {
        get
        {
            if (SourceRootOverride != null) return SourceRootOverride;
            if (_sourceRootSearched) return _sourceRoot;
            _sourceRootSearched = true;
            try
            {
                var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "Zylafaun.csproj")))
                    {
                        _sourceRoot = dir.FullName;
                        break;
                    }
                    dir = dir.Parent;
                }
            }
            catch
            {
                _sourceRoot = null;
            }
            return _sourceRoot;
        }
    }

    /// <summary>
    /// Rewrites the one XAML authoring of the tip whose text is <paramref name="oldText"/>
    /// to carry <paramref name="newTitle"/> and <paramref name="newText"/>. Returns the
    /// project-relative path of the file written, or throws with a plain message saying
    /// why nothing was written (no source folder, no authoring found, more than one).
    /// </summary>
    public static string WriteBack(string oldTitle, string oldText, string newTitle, string newText)
    {
        string? root = SourceRoot;
        if (root == null)
            throw new InvalidOperationException(
                "The project's source folder was not found above the running exe, so the edit cannot be written into the XAML.");

        oldText = Normalize(oldText);
        newText = Normalize(newText);
        oldTitle = Normalize(oldTitle);
        newTitle = Normalize(newTitle);

        var hits = new List<(string File, Match TextAttr, string Content)>();
        foreach (string file in EnumerateXamlFiles(root))
        {
            string content;
            try { content = File.ReadAllText(file); }
            catch { continue; }
            if (!content.Contains("HelpCard.Text", StringComparison.Ordinal)) continue;

            foreach (Match m in TextAttribute.Matches(content))
            {
                if (Decode(m.Groups["value"].Value) == oldText)
                    hits.Add((file, m, content));
            }
        }

        if (hits.Count == 0)
            throw new InvalidOperationException(
                "No XAML file under the project authors a tip with exactly this text, so the edit shows in this run only and is not written anywhere.");
        if (hits.Count > 1)
        {
            var files = new StringBuilder();
            foreach (var h in hits) files.Append('\n').Append(Path.GetRelativePath(root, h.File));
            throw new InvalidOperationException(
                "The same tip text is authored in more than one place, so the edit cannot be placed; it shows in this run only. The authorings:" + files);
        }

        var (path, textAttr, text) = hits[0];
        string prefix = textAttr.Groups["prefix"].Value;

        // The start tag the Text attribute sits in: attribute values hold no raw '<'
        // or '>', so the nearest ones bound the tag.
        int tagStart = text.LastIndexOf('<', textAttr.Index);
        int tagEnd = text.IndexOf('>', textAttr.Index + textAttr.Length);
        if (tagStart < 0 || tagEnd < 0)
            throw new InvalidOperationException("The tip's start tag could not be bounded in " + Path.GetRelativePath(root, path) + "; nothing was written.");

        var sb = new StringBuilder(text.Length + 256);

        // Rewrite the tag: Text attribute value first, then the Title attribute on the
        // same tag (rewritten, added, or removed as the edit asks).
        string tag = text.Substring(tagStart, tagEnd - tagStart + 1);
        int textInTag = textAttr.Index - tagStart;
        string newTextAttr = $"{prefix}:HelpCard.Text=\"{Encode(newText)}\"";
        tag = tag.Substring(0, textInTag) + newTextAttr + tag.Substring(textInTag + textAttr.Length);

        Match title = TitleAttribute.Match(tag);
        if (title.Success)
        {
            string replacement = newTitle.Length == 0
                ? string.Empty
                : $"{title.Groups["prefix"].Value}:HelpCard.Title=\"{Encode(newTitle)}\"";
            tag = tag.Substring(0, title.Index) + replacement + tag.Substring(title.Index + title.Length);
            if (newTitle.Length == 0)
                tag = Regex.Replace(tag, @"[ \t]*\r?\n[ \t]*\r?\n", "\n"); // the blank line a removed attribute leaves
        }
        else if (newTitle.Length > 0)
        {
            // Put the title just before the Text attribute, on its own line aligned with it.
            int insertAt = tag.IndexOf(newTextAttr, StringComparison.Ordinal);
            string indent = LeadingIndentBefore(tag, insertAt);
            tag = tag.Substring(0, insertAt)
                  + $"{prefix}:HelpCard.Title=\"{Encode(newTitle)}\"\n{indent}"
                  + tag.Substring(insertAt);
        }

        sb.Append(text, 0, tagStart).Append(tag).Append(text, tagEnd + 1, text.Length - tagEnd - 1);

        bool hadBom = HasUtf8Bom(path);
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(hadBom));
        return Path.GetRelativePath(root, path);
    }

    // ── Finding ──

    private static readonly Regex TextAttribute = new(
        @"(?<prefix>[A-Za-z_][\w.]*):HelpCard\.Text\s*=\s*""(?<value>[^""]*)""",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex TitleAttribute = new(
        @"(?<prefix>[A-Za-z_][\w.]*):HelpCard\.Title\s*=\s*""(?<value>[^""]*)""",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static IEnumerable<string> EnumerateXamlFiles(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            string dir = pending.Pop();
            string name = Path.GetFileName(dir);
            if (name is "bin" or "obj" or ".git" or ".vs" or "node_modules") continue;

            string[] files;
            try { files = Directory.GetFiles(dir, "*.xaml"); } catch { continue; }
            foreach (string f in files) yield return f;

            string[] subs;
            try { subs = Directory.GetDirectories(dir); } catch { continue; }
            foreach (string s in subs) pending.Push(s);
        }
    }

    private static string LeadingIndentBefore(string tag, int index)
    {
        int lineStart = tag.LastIndexOf('\n', Math.Max(0, index - 1));
        if (lineStart < 0) return " ";
        int i = lineStart + 1;
        var indent = new StringBuilder();
        while (i < index && (tag[i] == ' ' || tag[i] == '\t')) indent.Append(tag[i++]);
        return indent.Length > 0 ? indent.ToString() : " ";
    }

    private static bool HasUtf8Bom(string path)
    {
        try
        {
            using var fs = File.OpenRead(path);
            return fs.Length >= 3 && fs.ReadByte() == 0xEF && fs.ReadByte() == 0xBB && fs.ReadByte() == 0xBF;
        }
        catch { return false; }
    }

    // ── Encoding between the attribute's raw form and the words the card shows ──

    /// <summary>Line endings as the card holds them: bare LF.</summary>
    private static string Normalize(string s) => (s ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');

    /// <summary>
    /// Encodes words for a XAML attribute value the house way: <c>&amp;</c>,
    /// <c>&quot;</c>, <c>&lt;</c>, <c>&gt;</c>, and each line break as <c>&#10;</c>.
    /// </summary>
    public static string Encode(string s)
    {
        var sb = new StringBuilder(s.Length + 16);
        foreach (char c in Normalize(s))
        {
            switch (c)
            {
                case '&': sb.Append("&amp;"); break;
                case '"': sb.Append("&quot;"); break;
                case '<': sb.Append("&lt;"); break;
                case '>': sb.Append("&gt;"); break;
                case '\n': sb.Append("&#10;"); break;
                default: sb.Append(c); break;
            }
        }
        return sb.ToString();
    }

    /// <summary>Decodes a raw XAML attribute value to the words the card shows.</summary>
    public static string Decode(string raw)
    {
        if (raw.IndexOf('&') < 0) return raw;
        var sb = new StringBuilder(raw.Length);
        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            if (c != '&') { sb.Append(c); continue; }
            int semi = raw.IndexOf(';', i + 1);
            if (semi < 0 || semi - i > 10) { sb.Append(c); continue; }
            string entity = raw.Substring(i + 1, semi - i - 1);
            string? decoded = entity switch
            {
                "amp" => "&",
                "quot" => "\"",
                "lt" => "<",
                "gt" => ">",
                "apos" => "'",
                _ when entity.StartsWith("#x", StringComparison.OrdinalIgnoreCase)
                       && int.TryParse(entity.AsSpan(2), System.Globalization.NumberStyles.HexNumber, null, out int hex)
                    => char.ConvertFromUtf32(hex),
                _ when entity.StartsWith('#')
                       && int.TryParse(entity.AsSpan(1), out int dec)
                    => char.ConvertFromUtf32(dec),
                _ => null
            };
            if (decoded == null) { sb.Append(c); continue; }
            sb.Append(decoded);
            i = semi;
        }
        return Normalize(sb.ToString());
    }
}
