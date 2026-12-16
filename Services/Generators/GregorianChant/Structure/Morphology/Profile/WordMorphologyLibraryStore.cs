using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;

/// <summary>The outcome of reading one library version: the library, or why it could not be used.</summary>
public sealed record WordMorphologyLibraryRead(int Version, WordMorphologyLibrary? Library, string? Problem);

/// <summary>
/// The shipped library versions (D294 eighty-eighth amendment): one file per version,
/// <c>word-morphology-library-v{N}.json</c> under <c>Resources\WordMorphology</c> beside the
/// app. Every version ever shipped is kept, so a recipe naming its version regenerates
/// exactly. A version is read only if its FINGERPRINT holds — the rows recomputed against
/// the fingerprint stored with them; a mismatch is reported to the Inspector log and the
/// version is not used, so a damaged or edited file never regenerates a piece silently.
/// </summary>
public static class WordMorphologyLibraryStore
{
    public const string FilePrefix = "word-morphology-library-v";
    public const string FileExtension = ".json";

    private static readonly Regex VersionInName = new(@"^word-morphology-library-v(\d+)\.json$", RegexOptions.Compiled);
    private static readonly ConcurrentDictionary<(string Folder, int Version), WordMorphologyLibraryRead> Cache = new();

    /// <summary>The folder the app ships the library files in.</summary>
    public static string DefaultFolder => Path.Combine(AppContext.BaseDirectory, "Resources", "WordMorphology");

    public static string FileNameOf(int version) => FilePrefix + version.ToString(CultureInfo.InvariantCulture) + FileExtension;

    /// <summary>The versions present in <paramref name="folder"/>, oldest first.</summary>
    public static IReadOnlyList<int> KeptVersions(string? folder = null)
    {
        string dir = folder ?? DefaultFolder;
        if (!Directory.Exists(dir)) return [];
        return [.. Directory.EnumerateFiles(dir, FilePrefix + "*" + FileExtension)
            .Select(p => VersionInName.Match(Path.GetFileName(p)))
            .Where(m => m.Success)
            .Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture))
            .Order()];
    }

    /// <summary>The newest kept version, which a NEW piece uses; null when none is shipped.</summary>
    public static int? NewestVersion(string? folder = null)
    {
        var kept = KeptVersions(folder);
        return kept.Count == 0 ? null : kept[^1];
    }

    /// <summary>Reads one version, checking its file name, its stored version and its fingerprint.</summary>
    public static WordMorphologyLibraryRead Read(int version, string? folder = null)
    {
        string dir = folder ?? DefaultFolder;
        return Cache.GetOrAdd((dir, version), key => ReadUncached(key.Folder, key.Version));
    }

    private static WordMorphologyLibraryRead ReadUncached(string folder, int version)
    {
        string path = Path.Combine(folder, FileNameOf(version));
        WordMorphologyLibraryRead Fail(string problem)
        {
            TraceLogger.LogInspectorEvent("WordMorphology", $"library version {version} not used: {problem}");
            return new WordMorphologyLibraryRead(version, null, problem);
        }

        if (!File.Exists(path)) return Fail($"the file {FileNameOf(version)} is not in {folder}");
        WordMorphologyLibrary? library;
        try
        {
            library = WordMorphologyLibraryBuilder.Deserialize(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or IOException or NotSupportedException)
        {
            return Fail($"the file could not be read ({ex.Message})");
        }
        if (library is null) return Fail("the file is empty");
        if (library.Version != version) return Fail($"the file holds version {library.Version}");
        string fingerprint = WordMorphologyLibraryBuilder.FingerprintOf(library.Rows);
        if (!string.Equals(fingerprint, library.Fingerprint, StringComparison.Ordinal))
            return Fail("its tables do not match the fingerprint stored with them (the file was changed after it was made)");
        // D294 ninety-seventh amendment: the register tables carry a fingerprint of their own.
        if (!library.Register.IsDefaultOrEmpty
            && !string.Equals(WordMorphologyLibraryBuilder.RegisterFingerprintOf(library.Register), library.RegisterFingerprint, StringComparison.Ordinal))
            return Fail("its register tables do not match the fingerprint stored with them (the file was changed after it was made)");
        // D462 fourth amendment: and so do the syllable tables (version 14 on).
        if (library.Syllables is not null
            && !string.Equals(WordMorphologyLibraryBuilder.SyllablesFingerprintOf(library.Syllables), library.SyllablesFingerprint, StringComparison.Ordinal))
            return Fail("its syllable tables do not match the fingerprint stored with them (the file was changed after it was made)");
        if (library.Register.IsDefault) library = library with { Register = [] };
        return new WordMorphologyLibraryRead(version, library, null);
    }

    /// <summary>Forgets what has been read (tests that write library files).</summary>
    public static void ClearCache() => Cache.Clear();
}
