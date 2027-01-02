using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C223 (2026-12-31, his words: "It is very bad to have parameters in one style change
/// those in another. Simply should not happen or be allowed."). Two ways in which it could
/// happen, both refused here: a change the user makes in the Style Library, and a change of the
/// program's own figures, where one style's are written in the code as a copy of another's.
/// </summary>
public sealed class NoStyleChangesAnotherTests
{
    private static readonly StyleLibrary Shipped = new();

    /// <summary>Every style that has values of its own. Roman school reads Palestrina's: one set under two names.</summary>
    public static IEnumerable<object[]> StylesWithValues() =>
        Shipped.Index.Where(e => e.HasSettings && !e.HoldsStyles && e.SameSettingsAs is null).Select(e => new object[] { e.Name });

    [Theory]
    [MemberData(nameof(StylesWithValues))]
    public void EveryValueOfOneStyleChanged_ChangesNoValueOfAnother(string style)
    {
        string file = Path.Combine(Path.GetTempPath(), "zy-no-style-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var entry = Shipped.Entry(style)!;
            var values = new JsonObject();
            foreach (var value in Shipped.ValuesOf(style))
                if (Another(value) is { } other) values[value.Path] = other;
            File.WriteAllText(file, new JsonObject
            {
                ["Version"] = 1,
                ["Styles"] = new JsonArray(new JsonObject
                {
                    ["Idiom"] = entry.Idiom, ["Kind"] = entry.Kind.ToString(), ["Style"] = style, ["ChangedValues"] = values,
                }),
            }.ToJsonString());

            var library = new StyleLibrary();
            library.LoadFrom(file, mayWrite: false);
            Assert.Null(library.FileNotRead);
            Assert.True(library.ChangedCount(style) * 10 >= Shipped.ValueCount(style) * 9,
                $"only {library.ChangedCount(style)} of the {Shipped.ValueCount(style)} values of {style} took another value");

            foreach (string other in StylesWithValues().Select(s => (string)s[0]).Where(s => s != style))
            {
                Assert.Equal(0, library.ChangedCount(other));
                Assert.DoesNotContain(library.ValuesOf(other), v => v.Changed);
                Assert.Empty(library.ValuesChangedFromShipped(other));
                Assert.Equal(Shipped.ValuesInForce(other), library.ValuesInForce(other));
                var preset = StyleSettingsPresets.ShippedFor(other)!;
                Assert.Same(preset, library.Effective(preset));
                if (!ByLengthPitchTogetherWritingSettings.HasATableOf(other)) continue;
                foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
                {
                    var settings = ByLengthPitchTogetherWritingSettings.ShippedFor(mode, other);
                    Assert.Same(settings, library.Effective(mode, settings, other));
                }
            }
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static JsonNode? Another(StyleLibraryValue value) => value.Shipped switch
    {
        bool yesNo => JsonValue.Create(!yesNo),
        long whole => JsonValue.Create(whole + 1),
        int whole => JsonValue.Create(whole + 1),
        double number => JsonValue.Create(number >= 1 ? number + 1 : number / 2 + 0.01),
        _ => value.Choices?.FirstOrDefault(c => c != (string)value.Shipped) is { } choice ? JsonValue.Create(choice) : null,
    };

    /// <summary>The door the composing code uses: a style that has no figures of its own for the
    /// writing technique By length pitch together reads Palestrina's as shipped, never as he changed them there.</summary>
    [Fact]
    public void AChangeOfPalestrinasWritingTechnique_ReachesNoOtherStylesPieces()
    {
        const string rocking = "ByLengthPitchTogether/AllModes/RockingPrice";
        static ByLengthPitchTogetherWritingSettings Of(string? style) =>
            ByLengthPitchTogetherWritingSettings.For(PolyphonyMode.Dorian, ModeAmbitus.Authentic, style);
        try
        {
            Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Palestrina, rocking, 450));
            Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Lassus, "ByLengthPitchTogether/AllModes/Tempo", 77));
            foreach (string? palestrinas in new[] { null, StyleLibrary.Palestrina, StyleSettingsPresets.RomanSchool })
                Assert.Equal((450, 132), ((int)Of(palestrinas).RockingPrice, (int)Of(palestrinas).Tempo));
            foreach (string other in new[] { StyleSettingsPresets.Josquin, StyleLibrary.Lassus, StyleLibrary.Gesualdo })
                Assert.Equal(600, (int)Of(other).RockingPrice);
            // Ruling C224: Palestrina is one style for every number of voices, so a value of his that holds one
            // figure is changed for his passages of five and of six voices too.
            foreach (int voices in new[] { 5, 6 })
                Assert.Equal(450, (int)ByLengthPitchTogetherWritingSettings.For(PolyphonyMode.Dorian, ModeAmbitus.Authentic, StyleLibrary.Palestrina, voices).RockingPrice);
            Assert.Equal((77, 90), ((int)Of(StyleLibrary.Lassus).Tempo, (int)Of(StyleLibrary.Gesualdo).Tempo));
        }
        finally
        {
            StyleLibrary.Current.RestoreDefaults(StyleLibrary.Palestrina);
            StyleLibrary.Current.RestoreDefaults(StyleLibrary.Lassus);
        }
    }

    // ── The figures the program ships ─────────────────────────────────────────────

    private static string FolderOfTheLists([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "ShippedStyleValues");

    /// <summary>
    /// Every value each style ships stands written in a list of its own, ShippedStyleValues\name.txt. In
    /// the code some styles' figures are written as another's with exceptions, so that a figure changed in
    /// one would change the other unseen: this test then fails and names them. The cure is to write the
    /// former figure into the style that was not meant. Only the lists of the styles that ARE meant to
    /// change are written again: WRITE_SHIPPED_STYLE_VALUES="Gesualdo" (several: a semicolon between).
    /// </summary>
    [Theory]
    [MemberData(nameof(StylesWithValues))]
    public void TheValuesAStyleShips_AreThoseWrittenInItsOwnList(string style)
    {
        string file = Path.Combine(FolderOfTheLists(), Regex.Replace(style.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-') + ".txt");
        var now = Lines(style);
        if ((Environment.GetEnvironmentVariable("WRITE_SHIPPED_STYLE_VALUES") ?? "").Split(';').Contains(style))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllLines(file, now);
        }
        Assert.True(File.Exists(file), $"The style {style} has no list of the values it ships: {file}");
        var written = File.ReadAllLines(file);
        var differing = now.Except(written, StringComparer.Ordinal).Select(l => "now:     " + l)
            .Concat(written.Except(now, StringComparer.Ordinal).Select(l => "written: " + l)).ToList();
        Assert.True(differing.Count == 0, $"The style {style} ships other values than its list says. If {style} was not meant to change, "
            + "write its former figures into its own code; a figure of one style must not change another's (ruling C223).\n"
            + string.Join("\n", differing.OrderBy(l => l[9..], StringComparer.Ordinal).Take(40)));
    }

    /// <summary>One line for the values that stand together: their path, then name=value for each.</summary>
    private static List<string> Lines(string style)
    {
        var lines = new List<string>();
        string? parent = null;
        foreach (var value in Shipped.ValuesOf(style))
        {
            int at = value.Path.LastIndexOf(StyleValueTree.Separator);
            string stem = at < 0 ? "" : value.Path[..at], entry = value.Path[(at + 1)..] + "=" + StyleLibrary.TextOf(value.Shipped);
            if (stem.Length > 0 && stem == parent) lines[^1] += " | " + entry;
            else lines.Add((stem.Length > 0 ? stem + ": " : "") + entry);
            parent = stem;
        }
        return lines;
    }
}
