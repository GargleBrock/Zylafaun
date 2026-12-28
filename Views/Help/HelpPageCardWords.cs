using System;
using System.Collections.Concurrent;
using System.IO;
using System.Windows;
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
    /// <summary>
    /// Gives a control its help card: the title, and the words written under
    /// <paramref name="key"/> in the help page <paramref name="fileName"/>, with the values of
    /// what the window shows where the words name them in braces.
    /// </summary>
    public static void GiveCard(DependencyObject control, string title, string fileName, string key,
        params (string Name, string Value)[] values)
    {
        HelpCard.SetTitle(control, title);
        HelpCard.SetParts(control, () => new[] { Part(fileName, key).With(values) });
    }

    /// <summary>The card part holding the words written under <paramref name="key"/> in the
    /// help page <paramref name="fileName"/>, and what writes an edit of them back.</summary>
    public static HelpCardPart Part(string fileName, string key)
    {
        string words = PageOf(BesideTheProgram(fileName)).Entries.TryGetValue(key, out var entry)
            ? entry.Text : string.Empty;
        return HelpCardPart.Written(words, edited => Save(fileName, key, edited));
    }

    private static readonly ConcurrentDictionary<string, (DateTime Written, StyleValueMeanings Words)> PagesRead = new();

    /// <summary>The page's words, read again only when the page has been written since it was
    /// last read: a card can hold thirty parts, and one is put together at every event the
    /// Event Data window is turned to.</summary>
    private static StyleValueMeanings PageOf(string path)
    {
        DateTime written = File.GetLastWriteTimeUtc(path);
        if (PagesRead.TryGetValue(path, out var page) && page.Written == written) return page.Words;
        var words = StyleValueMeanings.Load(path);
        if (words.Entries.Count > 0) PagesRead[path] = (written, words);   // a page that could not be read is tried again
        return words;
    }

    /// <summary>The folder a test has the pages read from and written into, in place of the
    /// one beside the program; it holds on the test's own thread only.</summary>
    [ThreadStatic] internal static string? PagesFolderInTests;

    private static string BesideTheProgram(string fileName) =>
        Path.Combine(PagesFolderInTests ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Help", "Content"), fileName);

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
