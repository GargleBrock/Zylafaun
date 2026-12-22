using System;
using System.IO;
using Zylafaun.Services.Styles;

namespace Zylafaun.Views.Help;

/// <summary>
/// The part of a help card whose words are written in a help page under a name (his order
/// 2026-12-19: every help card is to be editable). The page takes the form of the Style
/// Library's values page: a heading, the name alone on the line under it in backticks, then
/// the words; it is read and written by that page's reader (<see cref="StyleValueMeanings"/>),
/// which knows nothing of styles in that form. An edit made on the card goes into the page
/// in the project and into the copy beside the program.
/// </summary>
public static class HelpPageCardWords
{
    /// <summary>The card part holding the words written under <paramref name="key"/> in the
    /// help page <paramref name="fileName"/>, and what writes an edit of them back.</summary>
    public static HelpCardPart Part(string fileName, string key)
    {
        string words = StyleValueMeanings.Load(BesideTheProgram(fileName)).Entries.TryGetValue(key, out var entry)
            ? entry.Text : string.Empty;
        return HelpCardPart.Written(words, edited => Save(fileName, key, edited));
    }

    private static string BesideTheProgram(string fileName) =>
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Help", "Content", fileName);

    /// <summary>Writes the words into the project's page, and into the copy beside the
    /// program so that the cards of this run show them without a build.</summary>
    private static string Save(string fileName, string key, string words)
    {
        string root = HelpCardSource.SourceRoot ?? throw new InvalidOperationException(
            "The project's source folder was not found above the running program, so the edit cannot be written.");
        string page = Path.Combine("Help", "Content", fileName);
        StyleValueMeanings.Write(Path.Combine(root, page), key, words);
        StyleValueMeanings.Write(BesideTheProgram(fileName), key, words);
        return page;
    }
}
