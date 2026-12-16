using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Models;
using Zylafaun.Models.Resources;
using Zylafaun.Services.Serialization.Dtos;

namespace Zylafaun.Services.Serialization;

/// <summary>
/// File-level I/O for Zylafaun compositions (.zycomp files).
/// Uses System.Text.Json with indented formatting for human-readability.
/// </summary>
public static class CompositionFileService
{
    public const string FileExtension = ".zycomp";
    public const string FileFilter = "Zylafaun Composition (*.zycomp)|*.zycomp|All Files (*.*)|*.*";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        // ORDER MATTERS: the first converter that handles a type wins, so
        // ZySymbolJsonConverter and AttributeTypeJsonConverter must stand
        // BEFORE the general enum converter — that one refuses a name the revised
        // enum no longer holds, where these read it as Undefined and report it
        // (ruling A17; the attribute type, 2026-10-22).
        Converters =
        {
            new ZySymbolJsonConverter(),
            new AttributeTypeJsonConverter(),
            new JsonStringEnumConverter(),
            // The sketch (part of the composition, ruling A19) carries whole
            // attributes: this upgrades the pre-A18 shape where a bare atom stood
            // in an attribute's place.
            new ZyAttributeJsonConverter(),
        }
    };

    /// <summary>
    /// Saves a composition to a .zycomp file.
    /// Embeds snapshots of referenced global resources for portability.
    /// </summary>
    /// <param name="storeDerivedAnnotations">
    /// Whether the derived annotations are written too (ruling D137). Null — the default — reads
    /// the application preference <c>SharedSettings.StoreDerivedAnnotations</c>, which is what the
    /// Inspector's switch sets. Pass a value to drive the save explicitly without touching the
    /// user's preference, which is how a caller with no window saves either way.
    /// </param>
    /// <param name="windowLayout">
    /// The main window's layout to keep in the file (Windows ▸ Save Layout With Composition,
    /// D482 fourth amendment); null writes none.
    /// </param>
    public static void Save(
        Composition composition,
        string filePath,
        ResourceRegistry? globalRegistry = null,
        bool? storeDerivedAnnotations = null,
        string? windowLayout = null,
        // Ruling D503: whether the generative tree goes into the file. Null reads the
        // application preference SharedSettings.StoreGenerativeTree (on by default); a
        // value decides this one save without touching the preference.
        bool? storeGenerativeTree = null)
    {
        if (composition == null) throw new ArgumentNullException(nameof(composition));
        if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("filePath is required", nameof(filePath));

        var storeDerived = storeDerivedAnnotations
            ?? new Settings.SharedSettingsStore().Load().StoreDerivedAnnotations;

        var fileDto = CompositionMapper.ToFileDto(composition, globalRegistry, storeDerived);
        fileDto.WindowLayout = windowLayout;
        if (composition.GenerativeTree is { } tree
            && (storeGenerativeTree ?? new Settings.SharedSettingsStore().Load().StoreGenerativeTree))
            fileDto.GenerativeTree = CompositionMapper.ToDto(tree);

        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(fileDto, Options);
        File.WriteAllText(filePath, json);
    }

    /// <summary>
    /// Loads a composition from a .zycomp file.
    /// Returns the reconstructed Composition and the file envelope (for global resource reconciliation).
    /// </summary>
    public static (Composition Composition, CompositionFileDto FileDto) Load(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("filePath is required", nameof(filePath));
        if (!File.Exists(filePath)) throw new FileNotFoundException("Composition file not found.", filePath);

        var json = File.ReadAllText(filePath);
        var fileDto = JsonSerializer.Deserialize<CompositionFileDto>(json, Options)
            ?? throw new InvalidOperationException("Failed to deserialize composition file.");

        var composition = CompositionMapper.FromFileDto(fileDto);
        // D503: the generative tree the file holds goes back on the composition.
        composition.GenerativeTree = fileDto.GenerativeTree is { } storedTree ? CompositionMapper.FromDto(storedTree) : null;

        // The mapper builds the composition through its ordinary mutators, every
        // one of which stamps it modified, so a freshly loaded composition would
        // otherwise arrive already flagged as unsaved. What was just read from
        // the file matches the file by definition (his order 2026-08-30).
        composition.MarkSaved();

        return (composition, fileDto);
    }
}
