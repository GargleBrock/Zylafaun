using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Zylafaun.Views.Controls.ContrapuntalStyleSelector;

/// <summary>
/// The ten contrapuntal texture units (ISS-088), each backed by a user-supplied
/// SVG frame in Resources/OrganumSelectorFrames. A texture is a voice
/// configuration, orthogonal to idiom; bare CF is not a texture (it is the
/// supplied given). Ordered simple-to-elaborate for palette display.
/// </summary>
public static class OrganumTextureCatalog
{
    /// <summary>
    /// One texture unit. <see cref="DefaultAbove"/>/<see cref="DefaultBelow"/> are
    /// the free-voice counts the texture NATURALLY implies. <see cref="VariableVoices"/>
    /// marks the textures whose counts the USER may vary — for the rest the counts
    /// are FIXED BY THE TEXTURE and the parameter dialog shows no count controls.
    /// <see cref="HasDrone"/> marks the drone textures, whose dialog asks the one
    /// question a drone leaves open: how far it runs (it always starts with, or
    /// before, the music). All defaults respect the ISS-089 budget (above + below
    /// ≤ 4). <see cref="Help"/> is the help card of the texture's picture. NOTE: the above-&-below frame DRAWS three voices per side, which
    /// exceeds that budget; it seeds at the 2/2 maximum split pending a ruling.
    /// </summary>
    public sealed record Entry(string Key, string DisplayName, string FileName,
        int DefaultAbove = 1, int DefaultBelow = 0,
        bool VariableVoices = false, bool HasDrone = false, string Help = "");

    public static readonly IReadOnlyList<Entry> Entries =
    [
        new("cf-drone",              "C.F. with drone",                      "CF with Drone .svg",                       DefaultAbove: 0, DefaultBelow: 1, HasDrone: true, Help: "The [cantus firmus](glossary:cantus-firmus-cantus-firmus-c-f-cauda) over a held note, the mode's final."),
        new("cf-intermittent-drone", "C.F. with intermittent drone",         "CF with intermittent drone..svg",          DefaultAbove: 0, DefaultBelow: 1, HasDrone: true, Help: "The [cantus firmus](glossary:cantus-firmus-cantus-firmus-c-f-cauda) over a held note, the mode's final, that stops and begins again."),
        new("organum-a",             "Organum A",                            "Organum A.svg",                            DefaultAbove: 1, DefaultBelow: 0, Help: "The [cantus firmus](glossary:cantus-firmus-cantus-firmus-c-f-cauda) with one generated voice above it."),
        new("organum-a-drone",       "Organum A with drone",                 "Organum A with Interleaved drone. .svg",   DefaultAbove: 1, DefaultBelow: 1, HasDrone: true, Help: "The [cantus firmus](glossary:cantus-firmus-cantus-firmus-c-f-cauda) with one generated voice above it and a held note, the mode's final, below."),
        new("organum-b",             "Organum B",                            "Organum B .svg",                           DefaultAbove: 1, DefaultBelow: 0, Help: "The [cantus firmus](glossary:cantus-firmus-cantus-firmus-c-f-cauda) with one generated voice above it."),
        new("organum-b-drone",       "Organum B with drone",                 "Organum B Interleaved with drone .svg",    DefaultAbove: 1, DefaultBelow: 1, HasDrone: true, Help: "The [cantus firmus](glossary:cantus-firmus-cantus-firmus-c-f-cauda) with one generated voice above it and a held note, the mode's final, below."),
        new("cf-upper-free",         "C.F. with upper free voices",          "C.F. with upper free voices .svg",         DefaultAbove: 2, DefaultBelow: 0, VariableVoices: true, Help: "The [cantus firmus](glossary:cantus-firmus-cantus-firmus-c-f-cauda) with generated voices above it. The number of voices can be changed, up to four."),
        new("cf-lower-free",         "C.F. with lower free voices",          "CF with lower free voices..svg",           DefaultAbove: 0, DefaultBelow: 2, VariableVoices: true, Help: "The [cantus firmus](glossary:cantus-firmus-cantus-firmus-c-f-cauda) with generated voices below it. The number of voices can be changed, up to four."),
        new("cf-free-above-below",   "C.F. with free voices above & below",  "CF with free voices above and below .svg", DefaultAbove: 2, DefaultBelow: 2, VariableVoices: true, Help: "The [cantus firmus](glossary:cantus-firmus-cantus-firmus-c-f-cauda) with generated voices above and below it. The number on each side can be changed."),
        new("free-voices",           "Free voices",                          "Free voices .svg",                         DefaultAbove: 2, DefaultBelow: 0, VariableVoices: true, Help: "Generated voices. The number of voices can be changed."),
    ];

    /// <summary>The entry for a texture key, or null when unknown.</summary>
    public static Entry? ByKey(string key) =>
        Entries.FirstOrDefault(e => string.Equals(e.Key, key, StringComparison.Ordinal));

    /// <summary>Renders the entry's SVG frame; null if the resource can't be loaded.</summary>
    public static ImageSource? LoadImage(Entry entry)
    {
        try
        {
            string encoded = Uri.EscapeDataString(entry.FileName);
            var uri = new Uri($"pack://application:,,,/Resources/OrganumSelectorFrames/{encoded}",
                UriKind.Absolute);
            using var stream = Application.GetResourceStream(uri)?.Stream;
            if (stream == null) return null;
            using var reader = new StreamReader(stream);
            return OrganumFrameSvgParser.Parse(reader.ReadToEnd());
        }
        catch
        {
            return null;
        }
    }
}
