using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Services.Help;
using Zylafaun.Views;
using Zylafaun.Views.Help;

namespace Zylafaun.Tests;

/// <summary>
/// D567 first amendment (his order 2026-12-15: "add Glossary links to the help cards and cadence
/// box"): [words](glossary:file-name) in a help card is a link to that Glossary entry.
/// </summary>
public class HelpCardGlossaryLinkTests
{
    private const string Text = "**Kind**\n  A [suspension](glossary:suspension) and a **bold** word, then a [held note](glossary:suspension).\n"
        + "A [word](glossary:no-such-entry) with no entry; an unpaired ** stays.";

    [Fact]
    public void A_card_links_an_entry_once_and_draws_the_rest_as_words()
        => TestApplication.RunOnApplicationThread(() =>
        {
            var card = new HelpCardWindow("Card", Text, "", "");
            var blocks = ((StackPanel)card.FindName("BodyPanel")).Children.OfType<TextBlock>().ToList();
            var link = Assert.Single(blocks.SelectMany(b => b.Inlines.OfType<Hyperlink>()));
            Assert.Equal("suspension", link.Tag);
            // D567 third amendment: blue, with no line under it.
            Assert.Same(InformationCard.LinkBrush, link.Foreground);
            Assert.True(link.TextDecorations == null || link.TextDecorations.Count == 0, "no line under a Glossary word");
            Assert.Equal("A suspension and a bold word, then a held note.", Words(blocks[1]));
            Assert.Equal("A word with no entry; an unpaired ** stays.", Words(blocks[2]));
            Assert.Contains(blocks[1].Inlines.OfType<Run>(), r => r.Text == "bold" && r.FontWeight == FontWeights.Bold);

            link.RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent, link));
            var glossary = GlossaryWindow.Current;
            Assert.NotNull(glossary);
            Assert.Equal("suspension", ((GlossaryEntry)glossary!.TermList.SelectedItem).Slug);
            glossary.Close();
            card.Close();
        });

    [Fact]
    public void The_words_alone_are_what_a_card_is_remembered_by()
        => Assert.Equal("A suspension, a 4-3.", GlossaryLinkedText.WithoutLinks("A [suspension](glossary:suspension), a 4-3."));

    /// <summary>Reads the program's own files: every Glossary link written in a window, a card or
    /// the code that builds one.</summary>
    [Fact]
    public void Every_Glossary_link_in_the_program_names_an_entry_that_exists()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "Zylafaun.csproj"))) root = root.Parent;
        Assert.NotNull(root);
        var links = new List<(string File, string Slug)>();
        foreach (string file in Directory.EnumerateFiles(Path.Combine(root!.FullName, "Views"), "*.*", SearchOption.AllDirectories)
                     .Where(f => f.EndsWith(".xaml", StringComparison.Ordinal) || f.EndsWith(".cs", StringComparison.Ordinal)))
            links.AddRange(Regex.Matches(File.ReadAllText(file), @"\]\(glossary:(?<slug>[a-z0-9][a-z0-9-]*)\)")
                .Select(m => (Path.GetFileName(file), m.Groups["slug"].Value)));
        Assert.True(links.Count > 50, $"{links.Count} links found");
        var broken = links.Where(l => l.Slug is not ("file-name" or "slug")   // the form itself, written in comments
            && !File.Exists(Path.Combine(root.FullName, "Help", "Content", "Glossary", l.Slug + ".md"))).Distinct().ToList();
        Assert.True(broken.Count == 0, string.Join("\n", broken));
    }

    /// <summary>Draws a card to a picture: HELP_CARD_PICTURE.</summary>
    [Fact]
    public void Writes_a_picture_of_a_card()
    {
        string picture = Environment.GetEnvironmentVariable("HELP_CARD_PICTURE") ?? "";
        if (picture.Length == 0) return;
        TestApplication.RunOnApplicationThread(() =>
        {
            var card = new HelpCardWindow("Plan cadences", "Acts on the [cadence](glossary:cadence-cadential-cadence-pattern-cadential-turn) planner. "
                + "Checked, each [phrase](glossary:phrase) close is planned as a unit (the closing roles, the raised approach tone, the [suspension](glossary:suspension)).\n\n"
                + "**Dissonance treatment**\n  A [suspension](glossary:suspension): the tone is held over from the previous consonance.", "", "");
            var body = (FrameworkElement)card.Content;
            card.Content = null;
            body.Measure(new Size(440, 1000));
            body.Arrange(new Rect(body.DesiredSize));
            body.UpdateLayout();
            var bmp = new RenderTargetBitmap((int)(body.ActualWidth * 2.25 + 60), (int)(body.ActualHeight * 2.25 + 60), 216, 216, PixelFormats.Pbgra32);
            bmp.Render(body);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using var o = File.Create(picture);
            png.Save(o);
            card.Close();
        });
    }

    private static string Words(TextBlock line) => string.Concat(line.Inlines.Select(i => i switch
    {
        Run run => run.Text,
        Hyperlink link => ((Run)link.Inlines.FirstInline).Text,
        _ => "",
    }));
}
