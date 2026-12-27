using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Resources;
using System.Text.RegularExpressions;
using Xunit;
using Zylafaun.Services.Infrastructure;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling D602 (2026-12-27): the program makes no network connection and opens no network
/// port. SECURITY.md, at the top of the repository, says so to everyone who reads it, and
/// these tests keep it true. They read the compiled program, not its source, so a connection
/// cannot come in by way of a package or a file nobody looked at. When one of them fails, do
/// not add to its list to make it pass: the promise would be broken, and that is the
/// author's decision, with SECURITY.md changed to match.
/// </summary>
public sealed class WorksOfflineTests
{
    /// <summary>
    /// The libraries beside the program that are able to use the network. SharpVectors fetches
    /// a picture or a style sheet an SVG drawing links to; the program gives it only its own
    /// drawings, and <see cref="No_drawing_in_the_program_links_to_anything_outside_it"/>
    /// checks those.
    /// </summary>
    private static readonly string[] LibrariesAbleToUseTheNetwork =
    {
        "SharpVectors.Core", "SharpVectors.Css", "SharpVectors.Model", "SharpVectors.Rendering.Wpf",
    };

    /// <summary>Windows' own libraries for network connections.</summary>
    private static readonly string[] WindowsNetworkLibraries =
    {
        "ws2_32", "wsock32", "mswsock", "wininet", "winhttp", "urlmon", "webservices", "dnsapi", "httpapi", "websocket",
    };

    [Fact]
    public void The_program_itself_uses_nothing_that_connects_to_a_network()
        => Assert.Empty(NetworkUses(typeof(SingleCopyGuard).Assembly.Location));

    [Fact]
    public void Only_the_known_libraries_beside_the_program_are_able_to_use_the_network()
    {
        // Equal, not a subset: that the four are found shows that the search finds what it looks for.
        var able = ProgramAndItsLibraries()
            .Where(file => NetworkUses(file).Count > 0)
            .Select(Path.GetFileNameWithoutExtension)
            .OrderBy(name => name, StringComparer.Ordinal);
        Assert.Equal(LibrariesAbleToUseTheNetwork, able);
    }

    /// <summary>
    /// FluidSynth holds a small network server. Nothing here may start it, nor run its
    /// command-line tool, which can.
    /// </summary>
    [Fact]
    public void Nothing_starts_the_network_server_inside_FluidSynth()
    {
        string program = typeof(SingleCopyGuard).Assembly.Location;
        Assert.DoesNotContain(Texts(program), text => text.Contains("fluidsynth.exe", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(NativeCalls(program), call => call.Contains("fluid_server", StringComparison.Ordinal));
        Assert.False(File.Exists(Path.Combine(FluidSynthFolder, "fluidsynth.exe")));
    }

    [Fact]
    public void No_drawing_in_the_program_links_to_anything_outside_it()
    {
        int drawings = 0;
        foreach (var (name, text) in Drawings())
        {
            drawings++;
            Assert.False(LinksOutside(text), $"{name} links to something outside the program; SharpVectors would fetch it.");
        }
        Assert.True(drawings > 0, "no drawing was found in the program, so nothing was checked");
    }

    [Theory]
    [InlineData("<image xlink:href=\"https://example.org/a.png\"/>", true)]
    [InlineData("<image href='//example.org/a.png'/>", true)]
    [InlineData("<image xlink:href=\"file:///c:/a.png\"/>", true)]
    [InlineData("<?xml-stylesheet type='text/css' href='a.css'?><svg/>", true)]
    [InlineData("<style>@import 'a.css';</style>", true)]
    [InlineData("<rect style=\"fill:url(http://example.org/a#b)\"/>", true)]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><use xlink:href=\"#stem\"/><rect fill=\"url(#shade)\"/></svg>", false)]
    [InlineData("<image xlink:href=\"data:image/png;base64,AAAA\"/>", false)]
    public void A_link_to_something_outside_a_drawing_is_recognized(string drawing, bool linksOutside)
        => Assert.Equal(linksOutside, LinksOutside(drawing));

    /// <summary>
    /// Version 2.6.4 is the first without the faults its authors published up to 2026-12-13,
    /// several of them set off by a specially made SoundFont. An older file must not come back.
    /// </summary>
    [Fact]
    public void The_FluidSynth_beside_the_program_is_no_older_than_2_6_4()
    {
        var info = FileVersionInfo.GetVersionInfo(Path.Combine(FluidSynthFolder, "libfluidsynth-3.dll"));
        var version = Version.Parse(info.ProductVersion!);
        Assert.True(version >= new Version(2, 6, 4), $"FluidSynth {version} is beside the program.");
    }

    // ── reading the compiled files ──────────────────────────────────────────────

    private static string FluidSynthFolder => Path.Combine(AppContext.BaseDirectory, "lib", "FluidSynth");

    /// <summary>
    /// The program and every library beside it that it uses, directly or through another. The
    /// test tools stand in the same folder and are not among them.
    /// </summary>
    private static IReadOnlyCollection<string> ProgramAndItsLibraries()
    {
        string start = typeof(SingleCopyGuard).Assembly.Location;
        string folder = Path.GetDirectoryName(start)!;
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { start };
        var toRead = new Queue<string>(found);
        while (toRead.Count > 0)
        {
            foreach (string name in Read(toRead.Dequeue(), ReferencedAssemblies))
            {
                string file = Path.Combine(folder, name + ".dll");
                if (File.Exists(file) && found.Add(file)) toRead.Enqueue(file);
            }
        }
        return found;
    }

    /// <summary>What a compiled file uses that connects to a network, by name.</summary>
    private static List<string> NetworkUses(string file)
    {
        var uses = new List<string>();
        uses.AddRange(Read(file, ReferencedAssemblies)
            .Where(name => name.StartsWith("System.Net", StringComparison.Ordinal)
                || name.StartsWith("System.ServiceModel", StringComparison.Ordinal)
                || name.Contains("WebView", StringComparison.Ordinal)));
        uses.AddRange(Read(file, md => md.TypeReferences
                .Select(handle => md.GetTypeReference(handle))
                .Select(type => md.GetString(type.Namespace) + "." + md.GetString(type.Name))
                .ToList())
            .Where(name => name.StartsWith("System.Net.", StringComparison.Ordinal)
                || name == "System.Windows.Controls.WebBrowser"));
        // A type asked for by its name at run time is in no list of references.
        uses.AddRange(Texts(file).Where(text => text.StartsWith("System.Net.", StringComparison.Ordinal)));
        uses.AddRange(NativeCalls(file).Where(call => WindowsNetworkLibraries.Contains(
            Path.GetFileNameWithoutExtension(call.Split('!')[0]), StringComparer.OrdinalIgnoreCase)));
        return uses;
    }

    private static List<string> ReferencedAssemblies(MetadataReader md)
        => md.AssemblyReferences.Select(handle => md.GetString(md.GetAssemblyReference(handle).Name)).ToList();

    /// <summary>The calls into native libraries, each as library!function.</summary>
    private static List<string> NativeCalls(string file) => Read(file, md => md.MethodDefinitions
        .Select(handle => md.GetMethodDefinition(handle).GetImport())
        .Where(import => !import.Module.IsNil)
        .Select(import => md.GetString(md.GetModuleReference(import.Module).Name) + "!" + md.GetString(import.Name))
        .ToList());

    /// <summary>Every text written in the code of a compiled file.</summary>
    private static List<string> Texts(string file) => Read(file, md =>
    {
        var texts = new List<string>();
        for (var handle = MetadataTokens.UserStringHandle(1); !handle.IsNil; handle = md.GetNextHandle(handle))
            texts.Add(md.GetUserString(handle));
        return texts;
    });

    private static List<string> Read(string file, Func<MetadataReader, List<string>> what)
    {
        using var stream = File.OpenRead(file);
        using var compiled = new PEReader(stream);
        return compiled.HasMetadata ? what(compiled.GetMetadataReader()) : new List<string>();
    }

    /// <summary>The SVG drawings built into the program.</summary>
    private static IEnumerable<(string Name, string Text)> Drawings()
    {
        var program = typeof(SingleCopyGuard).Assembly;
        using var stream = program.GetManifestResourceStream(program.GetName().Name + ".g.resources")!;
        using var resources = new ResourceReader(stream);
        foreach (DictionaryEntry entry in resources)
        {
            if (entry.Key is not string name || !name.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)) continue;
            using var reader = new StreamReader((Stream)entry.Value!);
            yield return (name, reader.ReadToEnd());
        }
    }

    /// <summary>
    /// Whether a drawing links to anything but a part of itself (#name) or data written in it.
    /// The w3.org addresses that name the SVG format are not links, and nothing fetches them.
    /// </summary>
    private static bool LinksOutside(string drawing)
        => Regex.IsMatch(drawing, @"\b(href|src)\s*=\s*[""']\s*(?!#|data:)[^""'\s]", RegexOptions.IgnoreCase)
            || Regex.IsMatch(drawing, @"\burl\(\s*[""']?\s*(?!#|data:|[""'\s])", RegexOptions.IgnoreCase)
            || Regex.IsMatch(drawing, @"@import|<\?xml-stylesheet", RegexOptions.IgnoreCase);
}
