using System;
using System.Collections.Generic;
using System.Linq;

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
/// </summary>
public sealed class HelpCardPart
{
    private HelpCardPart(string words, Func<string, string>? save)
    {
        Words = words ?? string.Empty;
        Save = save;
    }

    /// <summary>The part's words, as the card shows them.</summary>
    public string Words { get; }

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

    /// <summary>The whole card's text: its parts, an empty line between one and the next.</summary>
    public static string Text(IEnumerable<HelpCardPart> parts) =>
        string.Join("\n\n", parts.Select(p => p.Words).Where(w => w.Trim().Length > 0));
}
