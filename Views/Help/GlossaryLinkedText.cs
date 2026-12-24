using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using Zylafaun.Services.Help;

namespace Zylafaun.Views.Help;

/// <summary>
/// One line of text with its markings drawn (D567 first amendment, his order 2026-12-15: "add
/// Glossary links to the help cards and cadence box"): <c>**words**</c> bold, and
/// <c>[words](glossary:file-name)</c>, written as in a help page, coloured (no line under it: D567 second and third amendments) and opening that
/// entry in the one Glossary window. An entry is linked at its first appearance only, and a link
/// to an entry that does not exist is drawn as plain words.
/// </summary>
internal static class GlossaryLinkedText
{
    private static readonly Regex Marking = new(
        @"\*\*(?<bold>.*?)\*\*|\[(?<words>[^\]]+)\]\(glossary:(?<slug>[^)\s]+)\)", RegexOptions.Compiled);

    private static readonly Regex Link = new(@"\[(?<words>[^\]]+)\]\(glossary:[^)\s]+\)", RegexOptions.Compiled);

    /// <summary>The text with every Glossary link reduced to its words.</summary>
    public static string WithoutLinks(string text) => Link.Replace(text ?? string.Empty, "${words}");

    /// <summary>Adds the line to <paramref name="inlines"/>. <paramref name="linked"/> holds the
    /// entries already linked in the same card or box; a click calls <paramref name="open"/> with
    /// the entry's file name. The link is told by its colour alone.</summary>
    public static void Append(InlineCollection inlines, string line, ISet<string> linked, Brush linkBrush, Action<string> open)
    {
        int pos = 0;
        foreach (Match m in Marking.Matches(line))
        {
            if (m.Index > pos) inlines.Add(new Run(line[pos..m.Index]));
            pos = m.Index + m.Length;
            if (m.Groups["bold"].Success)
            {
                inlines.Add(new Run(m.Groups["bold"].Value) { FontWeight = FontWeights.Bold });
                continue;
            }
            string words = m.Groups["words"].Value, slug = m.Groups["slug"].Value;
            if (GlossaryService.FindBySlug(slug) == null || !linked.Add(slug.ToLowerInvariant()))
            {
                inlines.Add(new Run(words));
                continue;
            }
            var link = new Hyperlink(new Run(words)) { Foreground = linkBrush, Tag = slug };
            link.TextDecorations = null;
            link.Click += (_, e) => { open(slug); e.Handled = true; };
            inlines.Add(link);
        }
        if (pos < line.Length) inlines.Add(new Run(line[pos..]));
    }
}
