using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Zylafaun.Views.Help;

/// <summary>
/// One part of a help card that the code puts together (his order 2026-12-19: every help
/// card is to be editable). Either the part's words are WRITTEN somewhere, in a help page,
/// and <see cref="Save"/> writes an edit of them back there; or the program MAKES them from
/// what the window shows (a value in force, a count), and they cannot be edited.
///
/// A control is given its parts with <see cref="HelpCard.SetParts"/>. The card shows them
/// one under the other; its editor shows a text box for each written part, in the card's
/// order, with the made parts standing between them as they stand on the card.
///
/// Written words can hold the name of a value the window shows, in braces, where the value is
/// to stand: "before the first bar of {section}". <see cref="With"/> gives the values; the
/// card shows the value, and the editor the name in its braces.
/// </summary>
public sealed record HelpCardPart
{
    private HelpCardPart(string words, Func<string, string>? save)
    {
        Words = words ?? string.Empty;
        Save = save;
    }

    /// <summary>The part's words, as they are written.</summary>
    public string Words { get; }

    /// <summary>The values that stand where the words name them in braces, by those names.</summary>
    public IReadOnlyDictionary<string, string> Values { get; private init; } = new Dictionary<string, string>();

    /// <summary>This part with the values its words name.</summary>
    public HelpCardPart With(params (string Name, string Value)[] values) =>
        this with { Values = values.ToDictionary(v => v.Name, v => v.Value, StringComparer.Ordinal) };

    private static readonly Regex NameInBraces = new(@"\{(?<name>[^{}\n]+)\}", RegexOptions.CultureInvariant);

    /// <summary>The words with each named value in its place. A name no value is given for
    /// stays as it is written.</summary>
    private string Filled => Values.Count == 0 ? Words
        : NameInBraces.Replace(Words, m => Values.TryGetValue(m.Groups["name"].Value, out string? value) ? value : m.Value);

    /// <summary>
    /// The name of the entry the words explain, shown in bold above them (D292); null when
    /// the part has none. It is what the window shows, so it is not edited.
    /// </summary>
    public string? Heading { get; private init; }

    private bool _isEntry, _opensSection;

    /// <summary>What stands between this part and the one above it on the card.</summary>
    private string _after = "\n\n";

    /// <summary>This part as the next sentence of the paragraph the part above ends.</summary>
    public HelpCardPart InTheSameParagraph() => this with { _after = " " };

    /// <summary>This part on the line under the part above, with no empty line between.</summary>
    public HelpCardPart OnTheNextLine() => this with { _after = "\n" };

    /// <summary>
    /// This part as an entry of a card that explains what its window shows, one entry after
    /// another (D292): the entry's name in bold and the words indented under it, close to the
    /// entry above. An entry that opens a section has an empty line above it. With no
    /// heading the words stand under the heading of the part above.
    /// </summary>
    public HelpCardPart AsEntry(string? heading, bool opensSection = false) =>
        this with { Heading = heading, _isEntry = true, _opensSection = opensSection };

    /// <summary>The part as the card shows it: an entry's heading, and its words indented.</summary>
    public string Shown => !_isEntry ? Filled
        : (Heading is null ? string.Empty : $"**{Heading}**\n")
          + string.Join('\n', Filled.Split('\n').Select(l => l.Trim().Length == 0 ? string.Empty : "  " + l.TrimStart()));

    /// <summary>
    /// Writes new words for the part and returns the project-relative name of the file
    /// written; throws with a plain message when they could not be written. Null for a
    /// part the program makes.
    /// </summary>
    public Func<string, string>? Save { get; }

    /// <summary>A part whose words are written in a file, and what writes an edit of them.</summary>
    public static HelpCardPart Written(string words, Func<string, string> save) =>
        new(words, save ?? throw new ArgumentNullException(nameof(save)));

    /// <summary>A part the program makes from what the window shows.</summary>
    public static HelpCardPart Made(string words) => new(words, null);

    /// <summary>The whole card's text: its parts, an empty line between one and the next, but
    /// none between the entries of one section or before a part that stands closer.</summary>
    public static string Text(IEnumerable<HelpCardPart> parts)
    {
        var text = new StringBuilder();
        HelpCardPart? above = null;
        foreach (HelpCardPart part in parts.Where(p => p.Words.Trim().Length > 0))
        {
            if (above != null) text.Append(part._isEntry && above._isEntry && !part._opensSection ? "\n" : part._after);
            text.Append(part.Shown);
            above = part;
        }
        return text.ToString();
    }
}
