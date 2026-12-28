using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Zylafaun.Views.Help;

/// <summary>
/// Writes an edited help card back into the XAML file that authors it
/// (his order 2026-08-23: the cards are to be editable while the app runs). The
/// tip's words live as the attached properties <c>help:HelpCard.Title</c>
/// and <c>help:HelpCard.Text</c> on a control in a XAML file under the
/// project, so the edit persists by rewriting those two attribute values in that
/// file — the same way the help window's "Edit this page" writes a topic's markdown
/// back into <c>Help\Content</c>. The source file is the store of the edit. A running
/// program holds the words it was built with, so until the next build the edits made
/// since the last one are also kept in a small file beside the program
/// (<see cref="EditedSinceTheBuild"/>), and the cards show the edited words.
///
/// The project folder is found by walking up from the exe's directory to the
/// folder holding <c>Zylafaun.csproj</c>; a deployed build has none, and then no
/// edit control is offered. The tip to rewrite is found by its CURRENT words: every
/// XAML file under the project is searched for an <c>HelpCard.Text</c>
/// attribute whose decoded value equals the card's text. Two controls can carry the same
/// card, as a row's name and the list beside it do; the edit is written onto every one that
/// has the same title and text, so they stay alike (D595 second amendment, 2026-12-27). No
/// match is reported and nothing is written.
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
    /// Rewrites every XAML authoring of the card whose title is <paramref name="oldTitle"/> and
    /// whose text is <paramref name="oldText"/> to carry <paramref name="newTitle"/> and
    /// <paramref name="newText"/>. Returns the project-relative names of the files written, or
    /// throws with a plain message saying why nothing was written (no source folder, no
    /// authoring found).
    /// </summary>
    public static string WriteBack(string oldTitle, string oldText, string newTitle, string newText)
    {
        string root = SourceRoot ?? throw new InvalidOperationException(
            "The project's source folder was not found above the running exe, so the edit cannot be written into the XAML.");

        oldText = Normalize(oldText);
        newText = Normalize(newText);
        oldTitle = Normalize(oldTitle);
        newTitle = Normalize(newTitle);

        var hits = new List<Authoring>();
        foreach (string file in EnumerateXamlFiles(root))
        {
            string content;
            try { content = File.ReadAllText(file); }
            catch { continue; }
            if (!content.Contains("HelpCard.Text", StringComparison.Ordinal)) continue;

            foreach (Match m in TextAttribute.Matches(content))
                if (Decode(m.Groups["value"].Value) == oldText)
                    hits.Add(AuthoringAt(root, file, content, m));
        }

        // The same words under another title are another card's. A card whose title the code has
        // changed since it was authored is known by its text alone, when no other card has it.
        var same = hits.Where(h => h.Title == oldTitle).ToList();
        if (same.Count == 0 && hits.Count == 1) same = hits;
        if (same.Count == 0)
            throw new InvalidOperationException(
                "No XAML file under the project holds a card with exactly this title and text, so the edit shows in this run only and is not written anywhere.");

        // Every file's new text is made before the first file is written.
        var written = new List<(string Path, string Text)>();
        foreach (var file in same.GroupBy(h => h.File))
        {
            string text = file.First().Content;
            foreach (var card in file.OrderByDescending(h => h.TagStart))   // the last first: the places before it stay true
                text = string.Concat(text.AsSpan(0, card.TagStart),
                    TagWith(card, newTitle == oldTitle ? null : newTitle, newText), text.AsSpan(card.TagEnd));
            written.Add((file.Key, text));
        }
        foreach (var (path, text) in written) File.WriteAllText(path, text, new UTF8Encoding(HasUtf8Bom(path)));
        RememberUntilTheBuild(oldTitle, oldText, newTitle, newText);
        return string.Join(", ", written.Select(w => Path.GetRelativePath(root, w.Path)));
    }

    /// <summary>One control's card in a XAML file: the start tag it is written in, and its title.</summary>
    private sealed record Authoring(string File, string Content, int TagStart, int TagEnd, int TextInTag, int TextLength, string Prefix, string Title);

    private static Authoring AuthoringAt(string root, string file, string content, Match textAttr)
    {
        // The start tag the Text attribute sits in: attribute values hold no raw '<'
        // or '>', so the nearest ones bound the tag.
        int tagStart = content.LastIndexOf('<', textAttr.Index);
        int tagEnd = content.IndexOf('>', textAttr.Index + textAttr.Length);
        if (tagStart < 0 || tagEnd < 0)
            throw new InvalidOperationException("The tip's start tag could not be bounded in " + Path.GetRelativePath(root, file) + "; nothing was written.");
        Match title = TitleAttribute.Match(content, tagStart, tagEnd + 1 - tagStart);
        return new Authoring(file, content, tagStart, tagEnd + 1, textAttr.Index - tagStart, textAttr.Length,
            textAttr.Groups["prefix"].Value, title.Success ? Decode(title.Groups["value"].Value) : string.Empty);
    }

    /// <summary>The card's start tag with the new words: the Text attribute's value, and the
    /// Title attribute on the same tag rewritten, added or removed as the edit asks; a null
    /// title was not edited, and stays as it is written.</summary>
    private static string TagWith(Authoring card, string? newTitle, string newText)
    {
        string tag = card.Content.Substring(card.TagStart, card.TagEnd - card.TagStart);
        string newTextAttr = $"{card.Prefix}:HelpCard.Text=\"{Encode(newText)}\"";
        tag = tag.Substring(0, card.TextInTag) + newTextAttr + tag.Substring(card.TextInTag + card.TextLength);
        if (newTitle == null) return tag;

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
                  + $"{card.Prefix}:HelpCard.Title=\"{Encode(newTitle)}\"\n{indent}"
                  + tag.Substring(insertAt);
        }
        return tag;
    }

    // ── The edits made since the program was built ──

    /// <summary>A card's words as the program was built with them, and as they stand in the
    /// project now.</summary>
    private sealed record EditedCard(string BuiltTitle, string BuiltText, string Title, string Text);

    private static readonly object EditsGate = new();
    private static string? _editsPath;
    private static List<EditedCard> _edits = new();

    /// <summary>The file beside the program that holds them; a test's stand under its own root.</summary>
    private static string EditsPath =>
        Path.Combine(SourceRootOverride ?? AppDomain.CurrentDomain.BaseDirectory, "help-cards-edited-since-the-build.json");

    /// <summary>
    /// The words that stand in the project now for a card the program was built with other
    /// words for; null when the card has not been edited since the build. It answers for every
    /// control with that card, for a window opened again, and for the next run of the program
    /// when it has not been built in between: a build puts the edited words into the program
    /// itself, and the edits made before it no longer count.
    /// </summary>
    public static (string Title, string Text)? EditedSinceTheBuild(string title, string text)
    {
        title = Normalize(title);
        text = Normalize(text);
        lock (EditsGate)
            return EditsSinceTheBuild().Find(e => e.BuiltTitle == title && e.BuiltText == text) is { } edit
                ? (edit.Title, edit.Text) : null;
    }

    private static List<EditedCard> EditsSinceTheBuild()
    {
        string path = EditsPath;
        if (path == _editsPath) return _edits;
        _editsPath = path;
        _edits = new();
        try
        {
            if (File.Exists(path) && File.GetLastWriteTimeUtc(path) > File.GetLastWriteTimeUtc(typeof(HelpCardSource).Assembly.Location))
                _edits = JsonSerializer.Deserialize<List<EditedCard>>(File.ReadAllText(path)) ?? new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        return _edits;
    }

    private static void RememberUntilTheBuild(string oldTitle, string oldText, string newTitle, string newText)
    {
        lock (EditsGate)
        {
            var edits = EditsSinceTheBuild();
            // A card edited a second time is still known by the words it was built with.
            var earlier = edits.FindAll(e => e.Title == oldTitle && e.Text == oldText);
            edits.RemoveAll(earlier.Contains);
            if (earlier.Count == 0) earlier.Add(new EditedCard(oldTitle, oldText, oldTitle, oldText));
            edits.AddRange(earlier.Select(e => e with { Title = newTitle, Text = newText })
                .Where(e => e.BuiltTitle != newTitle || e.BuiltText != newText));   // edited back: no edit
            try { File.WriteAllText(EditsPath, JsonSerializer.Serialize(edits, new JsonSerializerOptions { WriteIndented = true })); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }   // the project holds the edit; this run still shows it
        }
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
