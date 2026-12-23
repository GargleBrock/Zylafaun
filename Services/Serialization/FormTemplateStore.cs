using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Serialization;

/// <summary>
/// The form templates the user has saved from a sketch timeline, kept in one
/// JSON file per machine, beside the other app-wide libraries (counterpoint
/// agents, channel sets, meter maps).
/// <para>
/// These sit alongside <see cref="FormTemplateLibrary"/>'s stock forms rather
/// than replacing them: the stock forms are written in code and cannot be
/// changed or removed from here, and a saved template may not take a stock
/// form's name. Saving a template is a copy — the timeline it was taken from
/// goes on being edited without touching the template, and loading a template
/// drops a fresh copy into the timeline.
/// </para>
/// <para>
/// This is NOT the composition's own sketch, which is part of the composition
/// and saved with it (ruling A19). A template is a reusable library entry, so
/// it belongs to the machine, not to one composition.
/// </para>
/// </summary>
public sealed class FormTemplateStore
{
    /// <summary>Storage schema version written by this build.</summary>
    public const int CurrentVersion = 1;

    private static readonly string DefaultStorageDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Zylafaun",
        "FormTemplates");

    private const string FileName = "SketchFormTemplates.json";

    // A template holds sections with their attribute lanes, so it needs the very
    // converters the composition file needs: the symbol by enum name, the
    // category membership the interface cannot construct unaided, and the
    // pre-A18 upgrade. ORDER MATTERS - see CompositionFileService.
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters =
        {
            new ZySymbolJsonConverter(),
            new AttributeTypeJsonConverter(),
            new JsonStringEnumConverter(),
            new ZyAttributeJsonConverter(),
        },
    };

    private static readonly object InstanceLock = new();
    private static FormTemplateStore? _instance;

    /// <summary>The app-wide store at the default storage location.</summary>
    public static FormTemplateStore Instance
    {
        get
        {
            lock (InstanceLock)
                return _instance ??= new FormTemplateStore(DefaultStorageDirectory);
        }
    }

    private readonly string _directory;
    private List<FormDefinition>? _templates;

    public FormTemplateStore(string storageDirectory) => _directory = storageDirectory;

    private string FilePath => Path.Combine(_directory, FileName);

    /// <summary>
    /// The saved templates, in the order they were saved. A file that cannot be
    /// read leaves the store empty and says so in the Inspector rather than
    /// throwing: an unreadable template library must not stop the sketch working.
    /// </summary>
    public IReadOnlyList<FormDefinition> Templates
    {
        get
        {
            if (_templates != null) return _templates;

            _templates = new List<FormDefinition>();
            try
            {
                if (File.Exists(FilePath))
                {
                    var file = JsonSerializer.Deserialize<StoredTemplates>(
                        File.ReadAllText(FilePath), SerializerOptions);
                    if (file?.Templates != null) _templates.AddRange(file.Templates);
                }
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Sketch",
                    $"Saved form templates could not be read ({ex.Message}); none are offered.");
            }
            return _templates;
        }
    }

    /// <summary>The saved templates' names, in saved order.</summary>
    public IReadOnlyList<string> Names => Templates.Select(t => t.Name).ToList();

    /// <summary>
    /// True when a saved template already carries this name (the comparison the
    /// save path asks before it overwrites anything).
    /// </summary>
    public bool Holds(string name) =>
        Templates.Any(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// A fresh copy of the named saved template, or null when no saved template
    /// carries that name. The copy is deep, so editing what was loaded into the
    /// timeline never reaches the stored template.
    /// </summary>
    public FormDefinition? Create(string name)
    {
        var stored = Templates.FirstOrDefault(
            t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
        if (stored == null) return null;

        var copy = DeepCopy(stored);
        // A form saved before divisions had a length claim of their own
        // (ruling D55) leaves it unset; settle it as it comes out of the
        // library, so the form drops into the timeline as it was saved.
        copy?.PinUnsetDivisionWeights();
        return copy;
    }

    /// <summary>
    /// Stores a deep copy of the given form under its own name, replacing a
    /// saved template of the same name. Returns false, having stored nothing, if
    /// the file could not be written — the Inspector says why.
    /// </summary>
    public bool Save(FormDefinition form)
    {
        if (form == null) throw new ArgumentNullException(nameof(form));

        var templates = (List<FormDefinition>)Templates;
        int existing = templates.FindIndex(
            t => string.Equals(t.Name, form.Name, StringComparison.OrdinalIgnoreCase));

        var copy = DeepCopy(form);
        // A style ID names another style in another composition (D599).
        SketchStyles.TakeOff(copy.Members);
        if (existing >= 0) templates[existing] = copy;
        else templates.Add(copy);

        if (Write()) return true;

        // Put the list back as it stood, so what is offered matches what is on disk.
        if (existing >= 0) templates[existing] = form;
        else templates.RemoveAt(templates.Count - 1);
        return false;
    }

    /// <summary>Removes a saved template. False when none carried that name.</summary>
    public bool Delete(string name)
    {
        var templates = (List<FormDefinition>)Templates;
        int index = templates.FindIndex(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
        if (index < 0) return false;

        templates.RemoveAt(index);
        return Write();
    }

    private bool Write()
    {
        try
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(
                new StoredTemplates { Version = CurrentVersion, Templates = (List<FormDefinition>)Templates },
                SerializerOptions));
            return true;
        }
        catch (Exception ex)
        {
            TraceLogger.LogInspectorEvent("Sketch",
                $"Form templates could not be saved to {FilePath}: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Copy-not-link, done through the store's own serializer so every part of a
    /// form — divisions, sections, attribute lanes, placed attributes and their
    /// atoms — is copied without this class knowing the shape of any of them.
    /// </summary>
    private static FormDefinition DeepCopy(FormDefinition form) =>
        JsonSerializer.Deserialize<FormDefinition>(
            JsonSerializer.Serialize(form, SerializerOptions), SerializerOptions)
        ?? new FormDefinition { Name = form.Name, Description = form.Description };

    private sealed class StoredTemplates
    {
        public int Version { get; set; } = CurrentVersion;
        public List<FormDefinition> Templates { get; set; } = new();
    }
}
