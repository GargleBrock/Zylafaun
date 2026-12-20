using System;
using System.IO;
using Zylafaun.Services.Styles;

namespace Zylafaun.Views.Help;

/// <summary>
/// The parts of a help card whose words are written in the help page of the Style Library's
/// values (<see cref="StyleValueMeanings.FileName"/>): the cards of the Style Library
/// window, and those of the rules in the Studio's refinement drawer. An edit made on a card
/// goes into that page under the same key, so every card that reads the key says the new
/// words, and the help window's page with them.
/// </summary>
public static class StyleValueCardWords
{
    /// <summary>The card part that shows that meaning and writes an edit of it back.</summary>
    public static HelpCardPart Part(StyleValueMeaning meaning) =>
        HelpCardPart.Written(meaning.Text, words => Save(meaning.Key, words));

    /// <summary>
    /// Writes the words into the project's page, and into the copy beside the program so
    /// that the cards of this run show them without a build.
    /// </summary>
    private static string Save(string key, string words)
    {
        string root = HelpCardSource.SourceRoot ?? throw new InvalidOperationException(
            "The project's source folder was not found above the running program, so the edit cannot be written.");
        string page = Path.Combine("Help", "Content", StyleValueMeanings.FileName);
        StyleValueMeanings.Write(Path.Combine(root, page), key, words);
        StyleValueMeanings.Write(StyleValueMeanings.FilePath, key, words);
        return page;
    }
}
