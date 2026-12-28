using System;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Views.Controls.ContrapuntalStyleSelector;

namespace Zylafaun.Tests;

/// <summary>
/// The texture palette's frame renderer (ISS-088): every user-supplied SVG frame in
/// Resources/OrganumSelectorFrames must parse to a drawable image — a silent null
/// here is exactly the "palette shows labels but no pictures" defect.
/// </summary>
public class OrganumFrameSvgParserTests
{
    private static string FramesDirectory()
    {
        // Walk up from the test bin directory to the repo root.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            string candidate = Path.Combine(dir.FullName, "Resources", "OrganumSelectorFrames");
            if (Directory.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Resources/OrganumSelectorFrames not found above test bin directory.");
    }

    [Fact]
    public void EveryCatalogEntry_HasAFileOnDisk()
    {
        string dir = FramesDirectory();
        foreach (var entry in OrganumTextureCatalog.Entries)
        {
            Assert.True(File.Exists(Path.Combine(dir, entry.FileName)),
                $"Catalog entry '{entry.Key}' names a missing file: {entry.FileName}");
        }
    }

    [Fact]
    public void EveryFrameSvg_ParsesToADrawing()
    {
        string dir = FramesDirectory();
        foreach (string file in Directory.GetFiles(dir, "*.svg"))
        {
            var image = OrganumFrameSvgParser.Parse(File.ReadAllText(file));
            Assert.True(image != null, $"Frame failed to parse: {Path.GetFileName(file)}");
            Assert.True(image!.Width > 0 && image.Height > 0,
                $"Frame parsed to an empty drawing: {Path.GetFileName(file)}");
        }
    }

    [Fact]
    public void EveryTextureHasAHelpCard()
        => Assert.All(OrganumTextureCatalog.Entries, e => Assert.False(string.IsNullOrWhiteSpace(OrganumTextureCatalog.CardWords(e).Words), e.Key));

    [Fact]
    public void CatalogCoversExactlyTheTenTextures()
    {
        Assert.Equal(10, OrganumTextureCatalog.Entries.Count);
        Assert.Equal(10, OrganumTextureCatalog.Entries.Select(e => e.Key).Distinct().Count());
    }
}
