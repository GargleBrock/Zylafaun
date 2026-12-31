using System.Collections.Immutable;
using System.Text.Json;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Models.Palettes;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Resources;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Models.Resources.Pitch;
using Zylafaun.Models.Curves;
using Zylafaun.Services.Curves;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Serialization.Dtos;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Serialization;

/// <summary>
/// Maps between live Composition model objects and serialization DTOs.
/// Separates mapping logic from I/O so the same mapper can be used
/// for file save, clipboard, undo/redo snapshots, etc.
/// </summary>
public static class CompositionMapper
{
    // Legacy MelodicSegmentKind names in saved files parse through the
    // shared alias map beside the enum (MelodicSegmentKindNames) — one map,
    // used by every reader of stored kind strings.
    private static bool TryParseSegmentKind(string? raw, out MelodicSegmentKind kind)
        => MelodicSegmentKindNames.TryParse(raw, out kind);

    // ───────────────────────── ToDto (save path) ─────────────────────────

    /// <param name="storeDerivedTags">
    /// Whether the DERIVED annotations are written too (ruling D137). False — the default, and the
    /// behaviour of every build before D137 — writes only the authored ones, per ruling A22.1. The
    /// application preference that normally supplies this is
    /// <c>SharedSettings.StoreDerivedAnnotations</c>, read by <see cref="CompositionFileService"/>;
    /// it is a parameter here so a caller with no window can drive the save either way.
    /// </param>
    public static CompositionFileDto ToFileDto(
        Composition comp,
        ResourceRegistry? globalRegistry = null,
        bool storeDerivedTags = false)
    {
        // D458 stage 1: every note, chord and rest saved with its notated value where it is
        // known; a part emptied by an edit since the last save or load is filled first.
        // Stage 2: and every note not spelled by hand is spelled again by the key at its bar,
        // so a key signature changed since it was written is saved in that key's letters.
        Services.Editing.NotatedValueFill.FillAndSpellByKey(comp);

        var file = new CompositionFileDto
        {
            // 3: notated values (D458 stage 1), counted in the whole note of 2026-11-06 (version
            // 2, D458 third amendment); a build from before refuses the file rather than
            // misreading it.
            SchemaVersion = CurrentSchemaVersion,
            Composition = ToDto(comp, storeDerivedTags)
        };

        // Embed snapshots of referenced global resources
        if (globalRegistry != null)
        {
            foreach (var (kind, id, version, payload) in globalRegistry.EnumerateAll())
            {
                file.GlobalResourceSnapshots.Add(new GlobalResourceSnapshotDto
                {
                    Kind = kind.ToString(),
                    Id = id,
                    Version = version,
                    PayloadJson = JsonSerializer.Serialize(payload, payload.GetType(), SerializerOptions)
                });
            }
        }

        return file;
    }

    /// <param name="storeDerivedTags">See <see cref="ToFileDto"/> — ruling D137.</param>
    public static CompositionDto ToDto(Composition comp, bool storeDerivedTags = false)
    {
        var dto = new CompositionDto
        {
            CompositionId = comp.CompositionId,
            Title = comp.Title,
            Creator = comp.Creator,
            Tempo = comp.Tempo,
            TicksPerQuarterNote = comp.TicksPerQuarterNote,
            VelocityCeiling = comp.VelocityCeiling,
            SoundfontOutputEnabled = comp.SoundfontOutputEnabled,
            MidiOutputEnabled = comp.MidiOutputEnabled,
            // Written only when on, so a piece that never used the plugin keeps its file as it was.
            PluginOutputEnabled = comp.PluginOutputEnabled ? true : null,
            VibratoEnabled = comp.VibratoEnabled ? null : false,
            GeneratorProvenance = comp.GeneratorProvenance,
            RhythmApproach = RhythmApproachNames.ToStored(comp.RhythmApproach),
            CreatedAt = comp.CreatedAt,
            ModifiedAt = comp.ModifiedAt,
            Definition = comp.Definition != null ? ToDto(comp.Definition) : null,
            AttributeDefinitions = [.. comp.Attributes.Select(ToDto)],
            // The composition's local palettes (D252). Written only when it has
            // any, so a composition with none adds nothing to the file.
            Palettes = comp.Palettes.Count > 0 ? [.. comp.Palettes.Select(ToDto)] : null,
            // The sketch rides whole (ruling A19): FormDefinition is its own
            // stable JSON contract, written only when the form holds anything:
            // a member, or (D484) an asset or a channel on the undivided
            // composition, which holds no member.
            SketchForm = comp.SketchForm.HoldsAnything ? comp.SketchForm : null,
            // The sketch's local palette (D469), in the attribute's own file form,
            // drawn curve and all. Written only when it holds any.
            SketchPalette = comp.SketchPalette.Count > 0 ? [.. comp.SketchPalette.Select(ToDto)] : null,
        };

        // The composition's idiom set (D160/D161): one record per assigned ID,
        // written whole — name (the identifier), base idiom, style, weight and the
        // ID's own attributes. Free IDs are absent; a set with nothing assigned
        // writes no block at all, so such a file is indistinguishable from an older
        // one and loads by the same legacy rule.
        var assignedIdioms = comp.Idioms.Assigned.ToList();
        if (assignedIdioms.Count > 0)
        {
            dto.IdiomSet = new List<IdiomIdRecordDto>(assignedIdioms.Count);
            foreach (var record in assignedIdioms)
                dto.IdiomSet.Add(new IdiomIdRecordDto
                {
                    Id = record.Id,
                    Name = record.Name,
                    StyleName = record.StyleName,
                    Idiom = ToDto(record.Idiom!),
                    Weight = record.Weight,
                    CreatedAt = record.CreatedAt,
                    Attributes = [.. record.Attributes.Select(ToDto)],
                    OriginLocked = record.OriginLocked,
                    SequenceLocked = record.SequenceLocked,
                    AttributesCount = record.AttributesCount,
                    SequenceText = record.SequenceText,
                    OriginText = record.OriginText,
                });
        }

        // The channel resource pool (D165/D168): written ALWAYS, even empty. Its
        // presence is what marks a file as post-dating staves-as-resources — a
        // file without it is an old one, whose stored surface channels fail to
        // load (his rule).
        dto.ChannelResources = new ChannelResourcePoolDto
        {
            NextId = comp.ChannelResources.NextId,
            Resources = [.. comp.ChannelResources.Resources.Select(r => new ChannelResourceDto
            {
                Id = r.Id,
                Name = r.Name,
                ClefType = r.ClefType.ToString(),
                LowestPitch = r.LowestPitch,
                HighestPitch = r.HighestPitch,
                OctaveOffset = r.OctaveOffset,
                SemitoneOffset = r.SemitoneOffset,
                MidiChannel = r.MidiChannel,
                MidiProgram = r.MidiProgram,
                DisplayColor = r.DisplayColor,
                ColorChosen = r.ColorChosen,
            })],
        };

        // The frozen embedded source (D124.2): copied row for row — order IS
        // the provenance-index contract.
        if (comp.CantusSource is { Count: > 0 } sourceTones)
        {
            dto.CantusSource = new List<CantusSourceToneDto>(sourceTones.Count);
            foreach (var tone in sourceTones)
                dto.CantusSource.Add(new CantusSourceToneDto
                {
                    Start = tone.StartChronons,
                    Duration = tone.DurationChronons,
                    Pitch = tone.Pitch,
                    Tie = tone.Tie != TieFlags.None ? tone.Tie.ToString() : null,
                });
        }

        // The frozen theme table (D141): copied row for row — order IS the
        // theme-ID contract a member note's figure index points into.
        if (comp.ThemeTable is { Count: > 0 } themeRows)
        {
            dto.ThemeTable = new List<ThemeTableEntryDto>(themeRows.Count);
            foreach (var row in themeRows)
                dto.ThemeTable.Add(new ThemeTableEntryDto
                {
                    Name = row.Name,
                    Kind = row.Kind,
                    Phrase = row.Phrase,
                    Contour = row.DegreeContour.ToList(),
                    Durations = row.CanonicalDurations.ToList(),
                    FirstGiven = row.FirstGivenIndex,
                });
        }

        // The embedded tuning (D135): the Scala files' text copied into the
        // composition, not a pointer to the library entry it came from.
        if (comp.Tuning is { } tuning)
            dto.Tuning = TuningAssetDto.From(tuning);

        // Marks
        foreach (var mark in comp.Marks)
            dto.Marks.Add(new CompositionMarkDto { AbsoluteTicks = mark.AbsoluteTicks, Label = mark.Label });

        // Meters
        foreach (var kvp in comp.Meters)
            dto.Meters.Add(ToDto(kvp.Value));

        // Channel metadata
        foreach (var kvp in comp.ChannelMetadata.OrderBy(k => k.Key))
            dto.Channels.Add(ToDto(kvp.Value));

        // Channel sets
        foreach (var cs in comp.ChannelSets)
            dto.ChannelSets.Add(ToDto(cs));

        // Measures
        foreach (var m in comp.Measures)
            dto.Measures.Add(ToDto(m, storeDerivedTags));

        // Deep structure tree
        dto.RootSheaf = ToDto((DeepStructureNode)comp.RootSheaf);

        // Key manager domain counters
        dto.KeyManagerCounters = [.. comp.KeyManager.GetCounterSnapshot()];

        // Local resources
        dto.LocalResources = [];
        foreach (var (kind, id, version, payload) in comp.Resources.EnumerateAll())
        {
            var lr = new LocalResourceDto
            {
                Kind = kind.ToString(),
                Id = id,
                Version = version
            };

            switch (payload)
            {
                case MelodyAsset ma:
                    lr.MelodyAsset = ToDto(ma);
                    break;
                case IdiomResource ar:
                    lr.IdiomResource = ToDto(ar);
                    break;
                case ToneRowResource tr:
                    lr.ToneRow = ToDto(tr);
                    break;
            }

            dto.LocalResources.Add(lr);
        }

        // Surface spans
        dto.SurfaceSpans = [];
        foreach (var desc in comp.SurfaceSpanStore.EnumerateAll())
            dto.SurfaceSpans.Add(ToDto(desc));

        // Rhythm tuning (PseudoMetric only)
        if (comp.RhythmApproach is RhythmApproach.PseudoMetric)
            dto.RhythmTuning = ToDto(PseudoMetricRhythmAllocator.Parameters);

        // D448 first amendment: read last, after every event has been written (writing
        // an event placed but not yet numbered numbers it).
        dto.NextEventId = comp.NextEventId;

        return dto;
    }

    public static CompositionInitDataDto ToDto(CompositionInitData init) => new()
    {
        Title = init.Title,
        Creator = init.Creator,
        InitialTempo = init.InitialTempo,
        BeatsPerBar = init.BeatsPerBar,
        BeatUnit = init.BeatUnit,
        MeasureCount = init.MeasureCount,
        Ppq = init.Ppq,
        KeyNote = init.KeyNote,
        KeyMode = init.KeyMode,
        AutoFill = init.AutoFill,
        SurfaceChannelCount = init.SurfaceChannelCount,
        StrictMeasureCount = init.StrictMeasureCount,
        MeterSpecified = init.MeterSpecified
    };

    /// <summary>
    /// The whole attribute, so a save keeps its atoms and fixed properties rather than
    /// only its name. The symbol and the time shape are written by enum NAME and the
    /// categories by their indices — none depends on a number that could shift
    /// (ruling A17: the atom holds the enum VALUE; the name belongs to the file).
    /// </summary>
    public static ZyAttributeDto ToDto(ZyAttribute attribute) => new()
    {
        Name = attribute.Name,
        PrimarySymbol = attribute.PrimarySymbol == ZySymbol.Undefined ? null : attribute.PrimarySymbol.ToString(),
        // The attribute's own value (D533 second amendment).
        ValueType = attribute.ValueType,
        Value = attribute.Value,
        AssetName = attribute.AssetName,
        AssetKind = attribute.AssetKind,
        Atoms = [.. attribute.Atoms.Select(a => new AtomDto
        {
            Symbol = a.SymbolName,
            ValueType = a.ValueType,
            Value = a.Value,
            AssetName = a.AssetName,
            AssetKind = a.AssetKind,
            // The atom's own time shape (D456 first amendment); nothing for None.
            TimeShape = a.TimeShape == BasicCurveShape.None ? null : a.TimeShape.ToString(),
            TimeCurve = CurveToDto(a.TimeCurve),
        })],
        TimeShape = attribute.TimeShape?.ToString(),
        TimeCurve = CurveToDto(attribute.TimeCurve),
        AttributeType = attribute.AttributeType.ToString(),
    };

    /// <summary>A drawn curve's saved form; null for none.</summary>
    private static List<TimeCurvePointDto>? CurveToDto(TimeCurve? curve) =>
        curve == null ? null :
        [.. curve.Points.Select(p => new TimeCurvePointDto
        {
            X = p.X,
            Y = p.Y,
            CurvedToNext = p.CurvedToNext,
        })];

    /// <summary>
    /// A drawn curve read back, or null with a report when it cannot be read as one
    /// (fewer than two anchors, places out of order) — the shape is then drawn again
    /// when the attribute is applied, rather than the file refused.
    /// </summary>
    private static TimeCurve? CurveFromDto(List<TimeCurvePointDto>? points, string attributeName)
    {
        if (points is not { Count: > 0 }) return null;
        var curve = new TimeCurve
        {
            Points = [.. points.Select(p => new TimeCurvePoint { X = p.X, Y = p.Y, CurvedToNext = p.CurvedToNext })],
        };
        if (curve.IsValid) return curve;
        Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("Attributes",
            $"Attribute '{attributeName}' carried a drawn time shape that could not be read; it was dropped.");
        return null;
    }

    /// <summary>
    /// Reads an attribute's type written by enum NAME (2026-10-22). Null or
    /// empty is Undefined without remark; a name the enum no longer holds — the
    /// type list is not complete and will be revised — resolves to
    /// Undefined and is reported, rather than refusing the whole file.
    /// </summary>
    public static AttributeType ParseAttributeType(string? name)
    {
        if (string.IsNullOrEmpty(name)) return AttributeType.Undefined;
        if (Enum.TryParse<AttributeType>(name, out var type)) return type;

        Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("Attributes",
            $"Saved attribute names type '{name}', which is not in the current " +
            "attribute type list; it was read as Undefined.");
        return AttributeType.Undefined;
    }

    /// <summary>
    /// Reads a symbol written by enum NAME (ruling A17). A name the vocabulary no
    /// longer holds — the ZySymbol list is under revision by hand — resolves to
    /// Undefined and is reported, rather than refusing to open the whole
    /// composition over one atom.
    /// </summary>
    public static ZySymbol ParseSymbol(string? name)
    {
        if (Enum.TryParse<ZySymbol>(name, out var symbol)) return symbol;

        Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("Attributes",
            $"Saved atom names symbol '{name}', which is not in the current " +
            "vocabulary; it was read as Undefined.");
        return ZySymbol.Undefined;
    }

    public static ZyAttribute FromDto(ZyAttributeDto dto)
    {
        var attribute = new ZyAttribute
        {
            Name = dto.Name,
            PrimarySymbol = string.IsNullOrEmpty(dto.PrimarySymbol) ? ZySymbol.Undefined : ParseSymbol(dto.PrimarySymbol),
            ValueType = dto.ValueType,
            Value = dto.Value,
            AssetName = dto.AssetName,
            AssetKind = dto.AssetKind,
            Atoms = [.. dto.Atoms.Select(a =>
            {
                var atom = new Atom
                {
                    Symbol = ParseSymbol(a.Symbol),
                    ValueType = a.ValueType,
                    Value = a.Value,
                    AssetName = a.AssetName,
                    AssetKind = a.AssetKind,
                    // An atom's own time shape (D456 first amendment): absent or unknown is None.
                    TimeShape = Enum.TryParse<BasicCurveShape>(a.TimeShape, out var atomShape) ? atomShape : BasicCurveShape.None,
                    TimeCurve = CurveFromDto(a.TimeCurve, dto.Name),
                };
                if (atom.TimeCurve != null) atom.TimeShape = BasicCurveShape.Curve;
                return atom;
            })],
            TimeShape = Enum.TryParse<BasicCurveShape>(dto.TimeShape, out var shape) ? shape : null,
            AttributeType = ParseAttributeType(dto.AttributeType),
        };

        // A drawn time shape (D450). One that cannot be read as a curve is dropped and
        // reported, leaving the shape to be drawn again when the attribute is applied.
        attribute.TimeCurve = CurveFromDto(dto.TimeCurve, attribute.Name);

        // A drawn curve is a Curve time shape (D456), whatever name the file gave it:
        // a sketch saved before D456 wrote no shape beside a drawn curve.
        if (attribute.TimeCurve != null) attribute.TimeShape = BasicCurveShape.Curve;

        return attribute;
    }

    /// <summary>
    /// One local palette, whole (ruling D252). The scope of the palette itself is
    /// not written: a palette in the composition file is a local palette by being
    /// there. Each button's own scope IS written, because a local palette may hold
    /// attributes of the system attribute library as well as the composition's own.
    /// </summary>
    public static PaletteDefinitionDto ToDto(PaletteDefinition palette) => new()
    {
        Name = palette.Name,
        ButtonHeight = palette.ButtonHeight,
        IsUserExtensible = palette.IsUserExtensible,
        Buttons = [.. palette.Buttons.Select(b => new PaletteReferenceDto
        {
            Scope = b.Scope.ToString(),
            TargetId = b.TargetId,
        })],
    };

    /// <summary>
    /// Reads a local palette back. A scope name the enum no longer holds falls back to
    /// Local rather than refusing to open the composition over one button.
    /// </summary>
    public static PaletteDefinition FromDto(PaletteDefinitionDto dto) => new()
    {
        Name = dto.Name,
        Scope = PaletteScope.Local,
        ButtonHeight = dto.ButtonHeight > 0 ? dto.ButtonHeight : PaletteDefinition.DefaultButtonHeight,
        IsUserExtensible = dto.IsUserExtensible,
        Buttons = [.. dto.Buttons.Select(b => new PaletteReference
        {
            Scope = Enum.TryParse<PaletteScope>(b.Scope, out var scope) ? scope : PaletteScope.Local,
            TargetId = b.TargetId,
        })],
    };

    public static MeterDto ToDto(ZyMeter meter) => new()
    {
        Id = meter.Id,
        Label = meter.Label,
        Numerator = meter.Signature.Numerator,
        Denominator = meter.Signature.Denominator,
        AccentsBySubdivision = new Dictionary<int, double[]>(meter.BeatMap.AccentsBySubdivision)
    };

    public static ChannelMetadataDto ToDto(ChannelMetadata ch) => new()
    {
        ChannelIndex = ch.ChannelIndex,
        Name = ch.Name,
        ChannelKind = ch.ChannelKind.ToString(),
        HierarchyLevel = ch.HierarchyLevel,
        ScoreOrder = ch.ScoreOrder,
        IsMuted = ch.IsMuted,
        IsSolo = ch.IsSolo,
        Volume = ch.Volume,
        Pan = ch.Pan,
        AffectedSurfaceChannels = [.. ch.AffectedSurfaceChannels],
        SourceDeepChannels = [.. ch.SourceDeepChannels],
        Parameters = ch.Parameters.ToDictionary(k => k.Key, k => (object?)k.Value),
        Instrument = ch.Instrument is VoiceInstrument instrument
            ? new VoiceInstrumentDto { Name = instrument.Name, KeyLetter = instrument.KeyLetter, KeyAlteration = instrument.KeyAlteration }
            : null,
        StaffType = ch.StaffType.Name,
        // Nothing is written for a channel with no choice of its own: it has the setting of
        // its MIDI number on the computer the piece is open on (D281 fifteenth amendment).
        AftertouchMessage = ch.Aftertouch == null ? null : ChannelAftertouch.SavedNameOf(ch.Aftertouch.Message),
        HighestModWheelValue = ch.Aftertouch?.HighestModWheelValue,
        Expression = ch.Expression == ChannelMetadata.FullExpression ? null : ch.Expression,
        ModWheelCurve = ch.ModWheelCurve == null ? null : CurveSerializer.ToDto(ch.ModWheelCurve)
    };

    public static ChannelSetDto ToDto(ChannelSet cs) => new()
    {
        Id = cs.Id,
        Name = cs.Name,
        ChannelIndices = [.. cs.ChannelIndices],
        CreatedAt = cs.CreatedAt,
        UpdatedAt = cs.UpdatedAt,
        IsSystemDefault = cs.IsSystemDefault
    };

    /// <param name="storeDerivedTags">See <see cref="ToFileDto"/> — ruling D137.</param>
    public static MeasureDto ToDto(Measure m, bool storeDerivedTags = false)
    {
        var dto = new MeasureDto
        {
            MeasureId = m.MeasureId,
            MeasureNumber = m.MeasureNumber,
            StartTime = m.StartTime,
            Duration = m.Duration,
            MeterId = m.MeterId,
            SketchLeafId = m.SketchLeafId
        };

        foreach (var bar in m.ChannelBars)
        {
            if (bar != null)
                dto.ChannelBars.Add(ToDto(bar, storeDerivedTags));
        }

        return dto;
    }

    /// <param name="storeDerivedTags">See <see cref="ToFileDto"/> — ruling D137.</param>
    public static ChannelBarDto ToDto(ChannelBar bar, bool storeDerivedTags = false)
    {
        var dto = new ChannelBarDto
        {
            BarId = bar.BarId,
            ChannelIndex = bar.ChannelIndex,
            MeasureNumber = bar.MeasureNumber,
            IsMuted = bar.IsMuted,
            IsSolo = bar.IsSolo
        };

        foreach (var ev in bar.Events)
        {
            // Derived ChronLines (root lines, tension tags, derived responsorial spans) are
            // regenerated from their sources at projection. Ruling A22.1 keeps them out of the
            // file; ruling D137 lets the user store them anyway, so that a file opened without
            // running its projection still shows the tags it was saved with. Skipping them when
            // the switch is off also stops them leaking out under the DTO's default "ZyNote"
            // type discriminator and returning as phantom notes.
            if (!storeDerivedTags && ev is ChronLine { Origin: ChronOrigin.Derived }) continue;
            // D551: a section start is made again from the sketch and the bars' leaves, both of
            // which the file holds, so it is never written, whatever the D137 switch says.
            if (ev is ZySectionStart) continue;
            dto.Events.Add(ToDto(ev));
        }

        return dto;
    }

    public static ChannelEventDto ToDto(ChannelEvent ev)
    {
        var dto = new ChannelEventDto
        {
            EventId = ev.EventId is var id && id != ChannelEvent.NoEventId ? id : null,
            StartTime = ev.StartTime,
            MetricChronons = ev.MetricChronons,
            PerformedChronons = ev.PerformedChronons,
            AbsoluteStartTime = ev.AbsoluteStartTime,
            MeasureNumber = ev.MeasureNumber,
            Channel = ev.Channel,
            SourceKind = ev.SourceKind.ToString(),
            // D141: the altered-by-user half of basic provenance; written
            // only when set, so unaltered events' rows are unchanged.
            AlteredByUser = ev.AlteredByUser ? true : null,
            AccentLevel = ev.AccentLevel
        };

        if (ev is ZyNote note)
        {
            dto.Type = "ZyNote";
            dto.MidiPitch = note.MidiNoteNum;
            dto.Velocity = note.Velocity;
            dto.OffVelocity = note.OffVelocity;
            dto.SemiologicalOffset = note.SemiologicalOffset;
            dto.SetVelocity = note.SetVelocity;
            dto.Accidental = note.Accidental.ToString();
            dto.IsSpellingManual = note.IsSpellingManual;
            if (note.FunctionFlags != NoteFunctionFlags.None)
                dto.FunctionFlags = (ulong)note.FunctionFlags;
            if (!note.Role.IsUntagged)
                dto.NoteRole = note.Role.Packed;
            if (note.Provenance.HasSource)
            {
                dto.RoleSourceIndex = note.Provenance.SourceIndex;
                dto.RoleSourceRelation = (byte)note.Provenance.Relation;
            }
            // C50: the full annotation record, written as stored — the record
            // never changes on save (third amendment: write-once at emission).
            if (note.Annotation is { } annotation)
            {
                dto.NoteAnnotation = new NoteAnnotationDto
                {
                    GeneratedPitch = annotation.GeneratedPitch,
                    GeneratedStartChronons = annotation.GeneratedStartChronons,
                    GeneratedLengthChronons = annotation.GeneratedLengthChronons,
                    Binding = (byte)annotation.Binding,
                    ShapeDrawn = annotation.ShapeDrawn,
                    WrittenAgainstGiven = annotation.WrittenAgainstGiven,
                    TensionAtAdmission = annotation.TensionAtAdmission,
                    TensionCeiling = annotation.TensionCeiling,
                    Cadence = annotation.Cadence,
                    Phrase = annotation.Phrase,
                    AboveFinal = annotation.AboveFinal,
                    AboveLowestVoice = annotation.AboveLowestVoice,
                    Charges = annotation.Charges.Count == 0
                        ? null
                        : annotation.Charges
                            .Select(c => new NoteChargeDto { RuleId = c.RuleId, Penalty = c.Penalty, AgainstHeldTone = c.AgainstHeldTone })
                            .ToList(),
                };
            }
            // C90: the generic analysis annotation, written as the plain strings
            // the display shows.
            if (note.AnalysisAnnotation is { } analysis)
            {
                dto.AnalysisAnnotation = new AnalysisAnnotationDto
                {
                    Provenance = analysis.Provenance,
                    Lines = analysis.Lines.Count == 0
                        ? null
                        : analysis.Lines
                            .Select(l => new AnalysisLineDto { Label = l.Label, Value = l.Value })
                            .ToList(),
                };
            }
            WriteProgenitorLink(dto, note.ProgenitorLink);
            var tie = note.Tie;
            if (tie != TieFlags.None)
                dto.TieFlags = tie.ToString();
            if (note.AftertouchAnchors.Count > 0)
            {
                dto.AftertouchAnchors = note.AftertouchAnchors
                    .Select(a => new AftertouchAnchorDto { Offset = a.OffsetChronons, Value = a.Value })
                    .ToList();
                dto.AftertouchSegmentKinds = note.GetAftertouchSegmentKinds()
                    .Select(k => k.ToString())
                    .ToList();
            }
        }
        else if (ev is ZyChord chord)
        {
            // ISS-160: without this branch a chord fell through to the DTO's default
            // "ZyNote" discriminator and came back as one pitchless phantom note. The
            // tones are written as nested standard note rows — through this very method,
            // so a tone stores exactly the way every note does (his direction
            // 2026-08-15) — inside the chord's row, never as siblings in the bar list.
            dto.Type = "ZyChord";
            dto.ChordNotes = chord.Notes.Select(ToDto).ToList();
            dto.ChordRootMidiNoteNum = chord.RootMidiNoteNum;
            dto.ChordInversion = chord.Inversion;
            dto.ChordRootStrength = chord.RootStrength;
            dto.HarmonicTension = chord.HarmonicTension;
            // D386: a chord's tie is written in the same field a note's is.
            dto.TieFlags = chord.Tie != TieFlags.None ? chord.Tie.ToString() : null;
        }
        else if (ev is ZyAMNote amNote)
        {
            dto.Type = "ZyAMNote";
            dto.MidiPitch = amNote.MidiNoteNum;
            dto.Velocity = amNote.Velocity;
            dto.OffVelocity = amNote.OffVelocity;
            dto.SetVelocity = amNote.SetVelocity;
            if (!amNote.Role.IsUntagged)
                dto.NoteRole = amNote.Role.Packed;
            // ISS-282: written in the fields a ZyNote's are, and only when there is something to write.
            if (amNote.AftertouchAnchors.Count > 0)
            {
                dto.AftertouchAnchors = amNote.AftertouchAnchors
                    .Select(a => new AftertouchAnchorDto { Offset = a.OffsetChronons, Value = a.Value })
                    .ToList();
                dto.AftertouchSegmentKinds = amNote.AftertouchSegmentKinds.Select(k => k.ToString()).ToList();
            }
            if (amNote.HandSpelling.HasPitch)
            {
                dto.IsSpellingManual = true;
                dto.Notated = amNote.HandSpelling.Raw;
            }
            WriteProgenitorLink(dto, amNote.ProgenitorLink);
        }
        else if (ev is ZyAMRest)
        {
            dto.Type = "ZyAMRest";
        }
        else if (ev is ZyRest)
        {
            dto.Type = "ZyRest";
        }
        // An artifact is a real stored event, not a gap: a channel has no empty spaces
        // (D107, D265), so the artifacts holding a bar's unwritten time have to survive
        // a save. Without these two branches they left under the DTO's default "ZyNote"
        // discriminator and came back as phantom notes at middle C.
        else if (ev is ZyAMArtifact amArtifact)
        {
            dto.Type = "ZyAMArtifact";
            dto.ArtifactLabel = amArtifact.Label;
        }
        else if (ev is ZyArtifact)
        {
            dto.Type = "ZyArtifact";
        }
        else if (ev is ZyTimeSignature timeSig)
        {
            dto.Type = "ZyTimeSignature";
            dto.TimeSigBeats = timeSig.Signature.BeatsPerMeasure;
            dto.TimeSigBeatUnit = timeSig.Signature.BeatUnit;
        }
        else if (ev is ZyKeySignature keySig)
        {
            dto.Type = "ZyKeySignature";
            dto.SignatureIdiom = keySig.Signature.Idiom.ToString();
            if (keySig.Key is KeySignature key)
            {
                dto.KeyTonicPitchClass = key.TonicPitchClass;
                dto.KeyTonicLetter = key.TonicLetter;
                dto.KeyTonicAlteration = key.TonicAlteration;
                dto.KeyMode = key.Mode;
            }
            dto.KeyAmbitus = keySig.Signature is LetteredModeSignature mode ? mode.Ambitus.ToString() : null;
            // D475 second amendment: written only when sharps, so a file holds nothing new
            // for a key that spells as every key did before.
            dto.KeyChromaticSpelling = ChromaticSpellingToDto(keySig.ChromaticSpelling);
        }
        else if (ev is ZyTempoChange tempo)
        {
            dto.Type = "ZyTempoChange";
            dto.TempoBpm = tempo.Bpm;
        }
        else if (ev is ZyClef clef)
        {
            dto.Type = "ZyClef";
            dto.ClefType = clef.Clef.ToString();
        }
        else if (ev is ZyStyleChange styleChange)
        {
            dto.Type = "ZyStyleChange";
            dto.StyleId = styleChange.StyleId;
        }
        else if (ev is ZyRootLine rootLine)
        {
            // Derived by construction: only reachable here when the D137 switch is on.
            dto.Type = "ZyRootLine";
            dto.RootLineSyncChronons = rootLine.SyncIntervalChronons;
        }
        else if (ev is ZyHarmonicTension tension)
        {
            // Derived by construction: only reachable here when the D137 switch is on.
            dto.Type = "ZyHarmonicTension";
            dto.HarmonicTension = tension.Tension;
        }
        else if (ev is SpanMarker span)
        {
            dto.SpanId = span.SpanId;
            dto.SpanBoundary = span.Boundary.ToString();
            switch (span)
            {
                case ZyTuplet tuplet:
                    dto.Type = "ZyTuplet";
                    dto.TupletActualCount = tuplet.ActualCount;
                    dto.TupletNormalCount = tuplet.NormalCount;
                    break;
                case ZySlur:
                    dto.Type = "ZySlur";
                    break;
                case ZyHairpin hairpin:
                    dto.Type = "ZyHairpin";
                    dto.HairpinDirection = hairpin.Direction.ToString();
                    break;
                case ZyOttava ottava:
                    dto.Type = "ZyOttava";
                    dto.OttavaOctaves = ottava.Octaves;
                    break;
                case ZyPedal:
                    dto.Type = "ZyPedal";
                    break;
                case ZyResponsorialSection responsorial:
                    dto.Type = "ZyResponsorialSection";
                    dto.ResponsorialGroup = responsorial.Group.ToString();
                    dto.ResponsorialSourceLabel = responsorial.SourceUnitLabel;
                    break;
                default:
                    // An authored span kind with no mapping yet: mark it so it can never
                    // masquerade as a note (the DTO's Type default is "ZyNote").
                    dto.Type = "UnknownMarker";
                    break;
            }
        }
        else if (ev is ChronLine)
        {
            // A point-marker kind with no mapping yet — same guard as above. Refused out
            // loud (ruling D137): an unmappable tag is never dropped in silence.
            dto.Type = "UnknownMarker";
            TraceLogger.LogInspectorEvent(
                "Annotation",
                $"Marker kind {ev.GetType().Name} @ {ev.AbsoluteStartTime} has no saved form and was not stored.");
        }

        // Every ChronLine's own state, whatever kind it is (ruling D137): where it stands in
        // the division hierarchy, whether it was authored or derived, and its tag set. Origin
        // is written only for a derived line — an absent value reads as authored, which is
        // what every file written before D137 means.
        if (ev is ChronLine chronLine)
        {
            dto.MarkerLevel = chronLine.Level.ToString();
            if (chronLine.Origin == ChronOrigin.Derived)
                dto.MarkerOrigin = nameof(ChronOrigin.Derived);
            dto.Tags = DataTagRegistry.ToDto(
                chronLine.Tags,
                $"{ev.GetType().Name} @ {ev.AbsoluteStartTime}");
        }

        // D458 stage 1: the notated value's four bytes as one number (schema version 3),
        // written when any part of it is known — as the note role is written packed.
        if (ev is ZyNote or ZyRest or ZyChord && ev.Notated.Raw != 0)
            dto.Notated = ev.Notated.Raw;

        return dto;
    }

    /// <summary>
    /// D458 stage 1: puts back the notated value a version-3 file saved for a note, chord or
    /// rest, after every setter that empties a part has run. A notated pitch is the note's
    /// pitch, so the key number is worked out from it; a notated length that disagrees with
    /// the saved length in chronons is dropped (in stage 1 every writer still writes the
    /// chronon length, so a disagreement can come only from a file edited by hand) and is
    /// filled again from the written value.
    /// </summary>
    private static void RestoreNotated(ChannelEvent ev, ChannelEventDto dto)
    {
        if (dto.Notated is not uint raw) return;
        var value = NotatedValue.FromRaw(raw);

        if (ev is ZyNote note && value.KeyNumber is int key && key != note.MidiNoteNum)
        {
            if (key is >= 0 and <= 127)
            {
                TraceLogger.LogInspectorEvent("Serialization",
                    $"Note @ {dto.AbsoluteStartTime} ch{dto.Channel}: saved key number {note.MidiNoteNum} " +
                    $"differs from its notated pitch {value}; the notated pitch is taken.");
                note.MidiNoteNum = key;
            }
            else value = value.WithoutPitch();
        }
        if (ev is not ZyNote) value = value.WithoutPitch();

        if (value.HasLength && value.Tuplet == 0 && value.PlainChronons != ev.MetricChronons)
        {
            TraceLogger.LogInspectorEvent("Serialization",
                $"{ev.GetType().Name} @ {dto.AbsoluteStartTime} ch{dto.Channel}: notated length {value} " +
                $"differs from its saved length of {ev.MetricChronons} chronons; the notated length is dropped.");
            value = value.WithoutLength();
        }

        ev.Notated = value;
    }

    public static DeepStructureNodeDto ToDto(DeepStructureNode node)
    {
        var dto = new DeepStructureNodeDto
        {
            Id = node.Id,
            Name = node.Name,
            Offset = node.Offset,
            Length = node.Length,
            DepthFromRoot = node.DepthFromRoot,
            DistanceToSurface = node.DistanceToSurface,
            IsSurface = node.IsSurface,
            Role = node.Role,
            BranchIndex = node.BranchIndex,
            IsUserAuthored = node.IsUserAuthored,
            IsSheaf = node is Sheaf,
            IsProjector = node is Projector,
            IsSchematicProcessor = node is SchematicProcessor,
            PlanSections = node.PlanSections,
            PhraseRecord = node.PhraseRecord,
            PieceMode = node.PieceMode,
            Generator = node.Generator,
            VoicePreferences = node.VoicePreferences,
            VoicesInTheOrderComposed = node.VoicesInTheOrderComposed,
            Voices = node.Voices,
            VoiceRangeAndPlace = node.VoiceRangeAndPlace
        };

        if (node is Sheaf sheaf)
        {
            foreach (var a in sheaf.ToList())
                dto.AbstractionIds.Add(a.Id);
        }
        else if (node is ChantWordProjector cwd)
        {
            dto.ProjectorKind = nameof(ChantWordProjector);
            dto.ProjectorHint = cwd.Hint.ToString();
            dto.ProjectorTargetDegreeCount = cwd.TargetDegreeCount;
            if (cwd.Output is not null)
                dto.ChantSchematic = ToDto(cwd.Output);
        }
        else if (node is SchematicProcessor sp)
        {
            dto.TargetChannel = sp.TargetChannel;
            dto.ProcessorRhythmApproach = RhythmApproachNames.ToStored(sp.RhythmApproach);
            dto.ProcessorResourceNameId = sp.ResourceNameId;
        }

        foreach (var child in node.Children)
            dto.Children.Add(ToDto(child));

        return dto;
    }

    public static ChantSchematicDto ToDto(ChantSchematic schematic) => new()
    {
        Degrees = [.. schematic.Degrees],
        AccentWeights = schematic.AccentWeights.IsDefaultOrEmpty ? null : [.. schematic.AccentWeights],
        NoteFlags = schematic.NoteFlags.IsDefaultOrEmpty ? null : [.. schematic.NoteFlags.Select(f => (ushort)f)],
        SemitoneAdjustments = schematic.SemitoneAdjustments.IsDefaultOrEmpty ? null : [.. schematic.SemitoneAdjustments],
        RepercussionCounts = schematic.RepercussionCounts.IsDefaultOrEmpty ? null : [.. schematic.RepercussionCounts],
        Mode = schematic.Mode,
        FinalisMidi = schematic.FinalisMidi,
        Texture = schematic.Texture.ToString(),
        SegmentKind = schematic.SegmentKind.ToString(),
        CentoReference = schematic.CentoReference,
        EstimatedChronons = schematic.EstimatedChronons,
        SchematicId = schematic.SchematicId,
        SourceWordId = schematic.SourceWordId,
        PhraseComponent = schematic.PhraseComponent.ToString(),
        Provenance = schematic.Provenance.ToString()
    };

    private static void WriteProgenitorLink(ChannelEventDto dto, ProgenitorLink? progenitorLink)
    {
        if (progenitorLink is not { } p)
            return;

        dto.ProvenanceSchematicId = p.SchematicId;
        dto.ProvenanceSourceWordId = p.SourceWordId;
        dto.ProvenanceEntryIndex = p.EntryIndex;
        dto.ProvenanceSegmentKind = p.SegmentKind.ToString();
        dto.ProvenancePhraseComponent = p.PhraseComponent.ToString();
        dto.ProvenanceSourceTag = p.SourceTag;
        dto.ProvenanceDegree = p.Degree;
        dto.ProvenanceMode = p.Mode == 0 ? null : p.Mode;
        dto.ProvenanceRecitedDegree = p.RecitedDegree;
    }

    public static MelodyAssetDto ToDto(MelodyAsset asset)
    {
        var dto = new MelodyAssetDto
        {
            ResourceNameId = asset.ResourceNameId,
            ChannelKey = asset.ChannelKey,
            BarKind = asset.BarKind.ToString(),
            RhythmApproach = RhythmApproachNames.ToStored(asset.RhythmApproach),
            Mode = asset.Mode,
            FinalisMidi = asset.FinalisMidi,
            DefaultTempoBpm = asset.DefaultTempoBpm,
            TimeSignatureNumerator = asset.TimeSignature?.Numerator,
            TimeSignatureDenominator = asset.TimeSignature?.Denominator,
            KeyTonicLetter = asset.KeySignature?.TonicLetter,
            KeyTonicAlteration = asset.KeySignature?.TonicAlteration,
            KeyMode = asset.KeySignature?.Mode,
            KeyChromaticSpelling = ChromaticSpellingToDto(asset.ChromaticSpelling),
            TotalChronons = asset.TotalChronons,
            GeneratedUtc = asset.GeneratedUtc,
            GeneratorProvenance = asset.GeneratorProvenance,
            Recipe = asset.Recipe,
            ByzantineRecipe = asset.ByzantineRecipe,
            Tuning = asset.Tuning is { } assetTuning ? TuningAssetDto.From(assetTuning) : null
        };

        if (!asset.Bars.IsDefaultOrEmpty)
        {
            foreach (var bar in asset.Bars)
                dto.Bars.Add(ToDto(bar));
        }

        if (!asset.FunctionCurves.IsDefaultOrEmpty)
        {
            foreach (var fc in asset.FunctionCurves)
            {
                if (fc?.Curve == null || string.IsNullOrWhiteSpace(fc.CurveName)) continue;
                dto.FunctionCurves.Add(new NamedFunctionCurveDto
                {
                    Name = fc.CurveName,
                    Curve = CurveSerializer.ToDto(fc.Curve)
                });
            }
        }

        dto.VelocityEnvelope = asset.VelocityEnvelope;
        // D520 fifth amendment: written only when set.
        dto.VelocityRangeScale = asset.VelocityRangeScale != 0.0 ? asset.VelocityRangeScale : null;

        if (!asset.HoleSpans.IsDefaultOrEmpty)
        {
            foreach (var span in asset.HoleSpans)
                dto.HoleSpans.Add(new ChrononSpanDto { Start = span.Start, Duration = span.Duration });
        }

        if (!asset.ResponsorialSections.IsDefaultOrEmpty)
        {
            foreach (var span in asset.ResponsorialSections)
            {
                dto.ResponsorialSections.Add(new ResponsorialSectionSpanDto
                {
                    Start = span.StartChronon,
                    Duration = span.DurationChronons,
                    Group = span.Group.ToString(),
                    Label = span.Label
                });
            }
        }

        if (!asset.RowMarkers.IsDefaultOrEmpty)
        {
            foreach (var marker in asset.RowMarkers)
            {
                dto.RowMarkers.Add(new RowMarkerDto
                {
                    Kind = marker.Kind.ToString(),
                    FirstPosition = marker.FirstColumn,
                    LastPosition = marker.LastColumn,
                    TextId = marker.TextId
                });
            }
        }

        return dto;
    }

    public static IdiomResourceDto ToDto(IdiomResource resource) => new()
    {
        Weight = resource.Weight,
        CreationTime = resource.CreationTime,
        Idiom = ToDto(resource.Idiom)
    };

    public static IdiomDto ToDto(Idiom idiom) => new()
    {
        PitchClassSet = [.. idiom.PitchClassSet],
        OriginKind = idiom.Origin.Kind.ToString(),
        OriginDescription = idiom.Origin.Description,
        SystemKind = idiom.SystemKind.ToString()
    };

    public static SurfaceSpanDescriptorDto ToDto(SurfaceSpanDescriptor desc) => new()
    {
        Id = desc.Id,
        ChannelIndex = desc.ChannelIndex,
        TimeStart = desc.Time.Start,
        TimeEnd = desc.Time.End,
        Precedence = desc.Precedence,
        ResourceRefs = desc.ResourceRefs.Select(ToDto).ToList(),
        LocalParams = desc.LocalParams.Count > 0
            ? desc.LocalParams.ToDictionary(k => k.Key, k => k.Value)
            : null
    };

    public static ResourceRefDto ToDto(ResourceRef rr) => new()
    {
        Id = rr.Id,
        Kind = rr.Kind.ToString(),
        Version = rr.Version,
        FollowLatest = rr.FollowLatest,
        Label = rr.Label
    };

    // ───────────────────────── FromDto (load path) ─────────────────────────

    public static Composition FromFileDto(CompositionFileDto file)
    {
        // Version 1 counts in the former whole note and is rescaled as it is read; version 2
        // in today's (D458 third amendment); version 3 adds the notated values (D458 stage 1).
        if (file.SchemaVersion == ChrononScaleMigration.FormerCompositionSchemaVersion)
            ChrononScaleMigration.Rescale(file);
        else if (file.SchemaVersion != ChrononScaleMigration.CompositionSchemaVersion
                 && file.SchemaVersion != CurrentSchemaVersion)
            throw new InvalidOperationException(
                $"Unsupported schema version {file.SchemaVersion}. Expected 1, 2 or {CurrentSchemaVersion}.");

        var composition = FromDto(file.Composition);

        // D458 stage 1: an older file's notes are notated as they are read — from their exact
        // written values and the letters the notation draws them with; a version-3 file's
        // values were read with its events, and anything the load itself changed is filled.
        Services.Editing.NotatedValueFill.FillMissing(composition);
        return composition;
    }

    /// <summary>
    /// The composition file's schema version written by this build: 3 since the notated values
    /// (D458 stage 1). 1 and 2 are still read (<see cref="ChrononScaleMigration"/>).
    /// </summary>
    public const int CurrentSchemaVersion = 3;

    public static Composition FromDto(CompositionDto dto)
    {
        // Create a minimal composition (0 surface channels, 1 measure) then overwrite everything.
        var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 1);

        // The composition's next event number, before any event is read, so an event
        // placed during the load without a number takes one past the saved ones.
        if (dto.NextEventId is ulong nextEventId)
            comp.RestoreNextEventId(nextEventId);

        comp.CompositionId = dto.CompositionId;
        comp.Title = dto.Title;
        comp.Creator = dto.Creator;
        comp.Tempo = dto.Tempo;
        comp.TicksPerQuarterNote = dto.TicksPerQuarterNote;
        // A file written before the ceiling existed carries 0; that is not a
        // meaningful ceiling, so it reads as the default rather than silencing
        // every curve in an old composition.
        comp.VelocityCeiling = dto.VelocityCeiling > 0
            ? dto.VelocityCeiling
            : Zylafaun.Services.Playback.AftertouchLevels.DefaultVelocityCeiling;
        // Absent keys — every file written before D281 — take the defaults:
        // soundfont on, MIDI off, the pre-D281 behavior.
        comp.SoundfontOutputEnabled = dto.SoundfontOutputEnabled ?? true;
        comp.MidiOutputEnabled = dto.MidiOutputEnabled ?? false;
        comp.PluginOutputEnabled = dto.PluginOutputEnabled ?? false;
        comp.VibratoEnabled = dto.VibratoEnabled ?? true;
        comp.GeneratorProvenance = NormalizeGeneratorProvenance(dto.GeneratorProvenance);

        if (Zylafaun.Services.Generators.GregorianChant.Structure.RhythmApproachNames.TryParseStored(dto.RhythmApproach, out var ra))
            comp.RhythmApproach = ra;

        // Restore meters first (measures reference them by ID)
        foreach (var meterDto in dto.Meters)
        {
            var meter = FromDto(meterDto);
            comp.RegisterMeter(meter);
        }

        // Restore definition snapshot
        if (dto.Definition != null)
            comp.RestoreDefinition(FromDto(dto.Definition));

        // Attributes. Files written since 2026-07-15 carry the whole attribute in
        // AttributeDefinitions; older ones carry bare names in Attributes, and each of
        // those is read back as an attribute of that name holding that one bare atom
        // (its time shape is simply unknown — nothing recorded one).
        comp.Attributes.Clear();
        if (dto.AttributeDefinitions.Count > 0)
        {
            foreach (var a in dto.AttributeDefinitions)
                comp.Attributes.TryAdd(FromDto(a));
        }
        else
        {
            foreach (var name in dto.Attributes)
            {
                if (string.IsNullOrWhiteSpace(name)) continue;
                comp.Attributes.TryAdd(new ZyAttribute
                {
                    Name = name,
                    Atoms = [new Atom { Symbol = ParseSymbol(name) }],
                });
            }
        }

        // Local palettes (D252). Absent from every file written before palettes
        // existed, which leaves the list empty and is correct.
        comp.Palettes.Clear();
        if (dto.Palettes != null)
        {
            foreach (var p in dto.Palettes)
                comp.Palettes.Add(FromDto(p));
        }

        // The idiom set (D160/D161). Reads straight from the DTO — not from the
        // restored resource store — so it has no ordering dependence on anything
        // else in this method.
        RestoreIdiomSet(comp, dto);

        // Sketch (ruling A19). Files written before 2026-07-19 carry none — the
        // composition keeps its empty starting form.
        if (dto.SketchForm != null)
        {
            comp.SketchForm = dto.SketchForm;
            // A file written before divisions had a length claim of their own
            // (ruling D55) leaves it unset; settle it here, at the read, to
            // what the old rule gave it, so the sketch opens as it was saved.
            comp.SketchForm.PinUnsetDivisionWeights();
        }

        // The sketch's local palette (D469). Files written before 2026-11-08 carry
        // none: the palette starts empty.
        comp.SketchPalette.Clear();
        if (dto.SketchPalette != null)
        {
            foreach (var a in dto.SketchPalette)
                comp.SketchPalette.Add(FromDto(a));
        }

        // The frozen embedded source (D124.2); absent in files written before
        // Stage C, which read back with no source layer. Row order preserved
        // exactly — the notes' RoleSourceIndex values point by position.
        comp.CantusSource = dto.CantusSource is { Count: > 0 } sourceRows
            ? sourceRows.Select(r => new CantusSourceTone(
                r.Start, r.Duration, r.Pitch,
                !string.IsNullOrEmpty(r.Tie) && Enum.TryParse<TieFlags>(r.Tie, out var sourceTie)
                    ? sourceTie
                    : TieFlags.None)).ToList()
            : null;

        // The frozen theme table (D141); absent in files written before it
        // existed, which read back with no thematic layer. Row order preserved
        // exactly — member notes' figure indices point by position.
        comp.ThemeTable = dto.ThemeTable is { Count: > 0 } themeRows
            ? themeRows.Select(r => new ThemeTableEntry(
                r.Name ?? string.Empty, r.Kind, r.Phrase,
                r.Contour ?? new List<int>(),
                r.Durations ?? new List<long>(),
                r.FirstGiven)).ToList()
            : null;

        // The embedded tuning (D135); absent in every file written before
        // 2026-08-10, which read back with no tuning and sound as standard equal
        // temperament — exactly as they did before the field existed.
        comp.Tuning = dto.Tuning?.ToAsset();

        // Marks
        comp.Marks.Clear();
        foreach (var m in dto.Marks)
            comp.Marks.Add(new CompositionMark(m.AbsoluteTicks, m.Label));

        // The channel resource pool (D165/D168). A file carrying none was written
        // before staves became resources: its stored SURFACE channels fail to
        // load, by his rule ("fail to load them. Will just make new ones") —
        // deep-structure and annotation channels still restore, and the events on
        // the skipped channels drop with them, the measure restore already
        // skipping any bar whose channel is unknown.
        comp.ChannelResources.Clear();
        bool preResourceFile = dto.ChannelResources is null;
        if (dto.ChannelResources is { } poolDto)
        {
            foreach (var r in poolDto.Resources)
            {
                comp.ChannelResources.Restore(new ChannelResource
                {
                    Id = r.Id,
                    Name = r.Name,
                    ClefType = Enum.TryParse<Models.Theory.ClefType>(r.ClefType, out var clef)
                        ? clef : Models.Theory.ClefType.TrebleG,
                    LowestPitch = r.LowestPitch,
                    HighestPitch = r.HighestPitch,
                    OctaveOffset = r.OctaveOffset,
                    SemitoneOffset = r.SemitoneOffset,
                    MidiChannel = r.MidiChannel,
                    MidiProgram = r.MidiProgram,
                    DisplayColor = r.DisplayColor,
                    ColorChosen = r.ColorChosen,
                });
            }
            comp.ChannelResources.NextId = Math.Max(poolDto.NextId, comp.ChannelResources.NextId);
        }

        // Channels: clear defaults, rebuild from DTO (surface ones only from
        // files that carry the pool — see above).
        comp.RestoreChannels(dto.Channels
            .Where(c => !preResourceFile || c.ChannelKind is "DeepStructure" or "Annotation")
            .Select(FromDto)
            .ToList());

        // Restore key manager domain counters (persisted since schema v1 + key manager)
        comp.RestoreKeyManager(dto.KeyManagerCounters);

        // Channel sets
        var sets = new System.Collections.ObjectModel.ObservableCollection<ChannelSet>();
        foreach (var csDto in dto.ChannelSets)
            sets.Add(FromDto(csDto));
        comp.ChannelSets = sets;

        // Measures: clear default measures, rebuild from DTO
        comp.RestoreMeasures(dto.Measures.Select(m => FromDto(m, comp)).ToList());

        // Deep structure tree
        if (dto.RootSheaf != null)
            comp.RestoreRootSheaf(FromDto(dto.RootSheaf));

        // Local resources
        if (dto.LocalResources is { Count: > 0 })
        {
            foreach (var lr in dto.LocalResources)
            {
                Enum.TryParse<ResourceKind>(lr.Kind, out var kind);
                object? payload = null;

                if (lr.MelodyAsset is not null)
                {
                    payload = FromDto(lr.MelodyAsset);

                    // A tone row saved in the legacy melody format converts to
                    // the row object ON LOAD (his order 2026-08-05); the next
                    // save writes it in the row format. A malformed one stays
                    // the melody it is.
                    if (payload is MelodyAsset legacyMelody
                        && string.Equals(legacyMelody.GeneratorProvenance,
                            MelodyAsset.GeneratorTwelveToneRow, StringComparison.Ordinal)
                        && ToneRowResource.FromLegacyMelody(legacyMelody) is { } convertedRow)
                    {
                        payload = convertedRow;
                    }
                }
                else if (lr.IdiomResource is not null)
                    payload = FromDto(lr.IdiomResource);
                else if (lr.ToneRow is not null)
                    payload = FromDto(lr.ToneRow);

                if (payload != null)
                    comp.Resources.Register(kind, lr.Id, lr.Version, payload);
            }
        }

        // Surface spans
        if (dto.SurfaceSpans is { Count: > 0 })
        {
            foreach (var spanDto in dto.SurfaceSpans)
                comp.SurfaceSpanStore.Upsert(FromDto(spanDto));
        }

        // Rhythm tuning (PseudoMetric only)
        if (dto.RhythmTuning is not null &&
            comp.RhythmApproach is RhythmApproach.PseudoMetric)
        {
            PseudoMetricRhythmAllocator.Parameters = FromDto(dto.RhythmTuning);
        }

        // D448 first amendment: a file saved before the numbers were sequential carries
        // no next number, and its IDs were not given out by this composition — every
        // event is numbered afresh from 0.
        if (dto.NextEventId is null)
            comp.RenumberAllEvents();

        return comp;
    }

    public static CompositionInitData FromDto(CompositionInitDataDto dto) => new(
        Title: dto.Title,
        Creator: dto.Creator,
        InitialTempo: dto.InitialTempo,
        BeatsPerBar: dto.BeatsPerBar,
        BeatUnit: dto.BeatUnit,
        MeasureCount: dto.MeasureCount,
        Ppq: dto.Ppq,
        KeyNote: dto.KeyNote,
        KeyMode: dto.KeyMode,
        AutoFill: dto.AutoFill,
        SurfaceChannelCount: dto.SurfaceChannelCount,
        StrictMeasureCount: dto.StrictMeasureCount,
        MeterSpecified: dto.MeterSpecified);

    public static ZyMeter FromDto(MeterDto dto)
    {
        var sig = new TimeSignature(dto.Numerator, dto.Denominator);
        var beatMap = new BeatMap(sig);
        foreach (var kvp in dto.AccentsBySubdivision)
            beatMap.SetAccents(kvp.Key, kvp.Value);
        return new ZyMeter(sig, beatMap, dto.Id, dto.Label);
    }

    public static ChannelMetadataRestore FromDto(ChannelMetadataDto dto) => new(
        dto.ChannelIndex, dto.Name, dto.ChannelKind, dto.HierarchyLevel, dto.ScoreOrder,
        dto.IsMuted, dto.IsSolo, dto.Volume, dto.Pan,
        dto.AffectedSurfaceChannels, dto.SourceDeepChannels,
        dto.Parameters.ToDictionary(k => k.Key, k => PlainParameter(k.Key, k.Value)),
        dto.Instrument is VoiceInstrumentDto instrument
            ? new VoiceInstrument(instrument.Name, instrument.KeyLetter, instrument.KeyAlteration)
            : null,
        Models.Theory.StaffType.FromName(dto.StaffType),
        ChannelAftertouch.FromSaved(dto.AftertouchMessage, dto.HighestModWheelValue),
        dto.Expression,
        dto.ModWheelCurve == null ? null : CurveSerializer.FromDto(dto.ModWheelCurve));

    /// <summary>
    /// A channel parameter as the kind of value it was before the save (D552 second
    /// amendment). The parameters are written as untyped values, and the file's text gives
    /// each one back as a <see cref="JsonElement"/>; the readers ask "is int", "is string",
    /// "is ClefType", so until this every such question answered no once a piece had been
    /// saved and opened: the clef a channel was set up in was not read, a staff made from the
    /// channel list was not known as made, a tempo channel was not known as one. A whole
    /// number comes back as an int, another number as a double, text as a string, a clef
    /// under "ClefType" as the <see cref="Models.Theory.ClefType"/> it names. Anything else
    /// (a list, an object) stays as read.
    /// </summary>
    internal static object PlainParameter(string key, object? value)
    {
        if (value is not JsonElement json) return value ?? new object();
        switch (json.ValueKind)
        {
            case JsonValueKind.String:
                string text = json.GetString() ?? string.Empty;
                if (key == "ClefType" && Enum.TryParse<Models.Theory.ClefType>(text, out var clef)) return clef;
                return text;
            case JsonValueKind.Number:
                if (json.TryGetInt32(out int whole)) return whole;
                if (json.TryGetInt64(out long large)) return large;
                return json.GetDouble();
            case JsonValueKind.True: return true;
            case JsonValueKind.False: return false;
            default: return json;
        }
    }

    public static ChannelSet FromDto(ChannelSetDto dto) => new(dto.Name, dto.ChannelIndices)
    {
        Id = dto.Id,
        CreatedAt = dto.CreatedAt,
        UpdatedAt = dto.UpdatedAt,
        IsSystemDefault = dto.IsSystemDefault
    };

    public static Measure FromDto(MeasureDto dto, Composition comp)
    {
        // Create measure with correct channel count
        var meter = new ZyMeter(new TimeSignature(4, 4), id: dto.MeterId);
        if (!string.IsNullOrEmpty(dto.MeterId) && comp.TryGetMeter(dto.MeterId, out var registeredMeter))
            meter = registeredMeter;

        var measure = new Measure(dto.MeasureNumber, comp.ChannelCount, meter, comp)
        {
            MeasureId = dto.MeasureId,
            StartTime = dto.StartTime,
            Duration = dto.Duration,
            MeterId = dto.MeterId,
            SketchLeafId = dto.SketchLeafId
        };

        // Restore events into channel bars. The Measure constructor leaves the bar
        // array slots empty, so every persisted bar must be created here from the
        // composition's channel metadata (restored before measures) — without this,
        // every saved event was silently dropped on load.
        foreach (var barDto in dto.ChannelBars)
        {
            var bar = measure.GetChannelBar(barDto.ChannelIndex);
            if (bar == null && comp.ChannelMetadata.TryGetValue(barDto.ChannelIndex, out var barMeta))
                bar = measure.InitializeChannelBar(barDto.ChannelIndex, barMeta);
            if (bar == null) continue;

            bar.IsMuted = barDto.IsMuted;
            bar.IsSolo = barDto.IsSolo;

            foreach (var evDto in barDto.Events)
            {
                var ev = FromDto(evDto);
                if (ev != null)
                    bar.AddEvent(ev, comp);
            }
        }

        return measure;
    }

    public static ChannelEvent? FromDto(ChannelEventDto dto)
    {
        Enum.TryParse<EventSourceKind>(dto.SourceKind, out var sourceKind);

        if (dto.Type == "ZyNote")
        {
            Enum.TryParse<Accidental>(dto.Accidental, out var accidental);
            var note = new ZyNote
            {
                EventId = dto.EventId ?? ChannelEvent.NoEventId,
                StartTime = dto.StartTime,
                MetricChronons = dto.MetricChronons,
                PerformedChronons = dto.PerformedChronons,
                AbsoluteStartTime = dto.AbsoluteStartTime,
                MeasureNumber = dto.MeasureNumber,
                Channel = dto.Channel,
                SourceKind = sourceKind,
                AlteredByUser = dto.AlteredByUser ?? false,
                MidiNoteNum = dto.MidiPitch ?? 60,
                Velocity = dto.Velocity ?? 80,
                OffVelocity = dto.OffVelocity ?? 0,
                Accidental = accidental,
                IsSpellingManual = dto.IsSpellingManual ?? false,
                SemiologicalOffset = dto.SemiologicalOffset,
                SetVelocity = dto.SetVelocity,
                FunctionFlags = (NoteFunctionFlags)(dto.FunctionFlags ?? 0UL),
                Role = dto.NoteRole is ulong packedRole
                    ? NoteRoleRecord.FromPacked(packedRole)
                    : NoteRoleRecord.Untagged,
                Provenance = dto is { RoleSourceIndex: int srcIndex, RoleSourceRelation: byte srcRelation }
                    ? new NoteProvenance(srcIndex, (SourceRelationKind)srcRelation)
                    : NoteProvenance.None,
                // C50: the full annotation record restores as stored; a file
                // without the row (pre-C50, hand-drawn, capture off) reads null.
                Annotation = dto.NoteAnnotation is { } annDto
                    ? new NoteAnnotationRecord(
                        annDto.GeneratedPitch,
                        annDto.GeneratedStartChronons,
                        annDto.GeneratedLengthChronons,
                        (NoteBindingKind)annDto.Binding,
                        annDto.ShapeDrawn,
                        annDto.WrittenAgainstGiven,
                        annDto.TensionAtAdmission,
                        annDto.TensionCeiling,
                        annDto.Charges is { Count: > 0 }
                            ? annDto.Charges
                                .Select(c => new NoteChargeEntry(c.RuleId, c.Penalty, c.AgainstHeldTone))
                                .ToList()
                            : new List<NoteChargeEntry>(),
                        annDto.Cadence,
                        annDto.Phrase,
                        annDto.AboveFinal,
                        annDto.AboveLowestVoice)
                    : null,
                // C90: the generic analysis annotation restores as stored; a
                // file without the row reads null.
                AnalysisAnnotation = dto.AnalysisAnnotation is { } analysisDto
                    ? new AnalysisAnnotation(
                        analysisDto.Provenance ?? "",
                        analysisDto.Lines is { Count: > 0 }
                            ? analysisDto.Lines
                                .Select(l => new AnalysisLine(l.Label ?? "", l.Value ?? ""))
                                .ToList()
                            : new List<AnalysisLine>())
                    : null
            };

            if (!string.IsNullOrEmpty(dto.TieFlags)
                && Enum.TryParse<TieFlags>(dto.TieFlags, out var tie)
                && tie != TieFlags.None)
                note.Tie = tie;

            if (dto.AftertouchAnchors is { Count: > 0 })
            {
                note.RestoreAftertouch(
                    dto.AftertouchAnchors
                        .Select(a => new NoteAftertouchAnchor(a.Offset, Math.Clamp(a.Value, 0, 127)))
                        .OrderBy(a => a.OffsetChronons),
                    dto.AftertouchSegmentKinds?.Select(k =>
                        Enum.TryParse<AftertouchSegmentKind>(k, out var kind) ? kind : AftertouchSegmentKind.Linear)
                    ?? Enumerable.Empty<AftertouchSegmentKind>());
            }

            note.ProgenitorLink = ReadProgenitorLink(dto);

            RestoreNotated(note, dto);
            return note;
        }

        if (dto.Type == "ZyChord")
        {
            // ISS-160: the chord's own row restores like any event; its tones restore
            // through this very method from the nested rows, so a tone reads exactly the
            // way every note does. AddNote re-imposes the chord's own limits (the
            // twelve-note cap, no duplicates) rather than trusting the file.
            var chord = new ZyChord
            {
                EventId = dto.EventId ?? ChannelEvent.NoEventId,
                StartTime = dto.StartTime,
                MetricChronons = dto.MetricChronons,
                PerformedChronons = dto.PerformedChronons,
                AbsoluteStartTime = dto.AbsoluteStartTime,
                MeasureNumber = dto.MeasureNumber,
                Channel = dto.Channel,
                SourceKind = sourceKind,
                AlteredByUser = dto.AlteredByUser ?? false,
                RootMidiNoteNum = dto.ChordRootMidiNoteNum,
                Inversion = dto.ChordInversion,
                RootStrength = dto.ChordRootStrength,
                HarmonicTension = dto.HarmonicTension,
            };

            if (dto.ChordNotes != null)
            {
                foreach (var toneDto in dto.ChordNotes)
                {
                    if (FromDto(toneDto) is not ZyNote tone) continue;
                    var toneTie = tone.Tie;   // AddNote gives a joining note the chord's pair
                    if (chord.AddNote(tone))
                        tone.Tie = toneTie;
                    else
                        TraceLogger.LogInspectorEvent(
                            "Serialization",
                            $"Chord @ {dto.AbsoluteStartTime} ch{dto.Channel}: stored tone " +
                            $"{toneDto.MidiPitch} was refused on load (over {ZyChord.MaxNotes} or a duplicate).");
                }
            }

            // D386, and his ruling 2026-11-05: the chord's pair after its notes', so each
            // note keeps the marks it was saved with (a chord saved before then gives its
            // pair to its notes, which carried none).
            chord.RestoreTie(!string.IsNullOrEmpty(dto.TieFlags) && Enum.TryParse<TieFlags>(dto.TieFlags, out var chordTie)
                ? chordTie : TieFlags.None);

            RestoreNotated(chord, dto);
            return chord;
        }

        if (dto.Type == "ZyAMNote")
        {
            var note = new ZyAMNote(
                startTime: dto.StartTime,
                duration: dto.MetricChronons ?? 1UL,
                pitch: dto.MidiPitch ?? 60,
                velocity: dto.Velocity ?? 100,
                offVelocity: dto.OffVelocity ?? 64,
                channel: dto.Channel)
            {
                EventId = dto.EventId ?? ChannelEvent.NoEventId,
                AbsoluteStartTime = dto.AbsoluteStartTime,
                MeasureNumber = dto.MeasureNumber,
                SourceKind = sourceKind,
                AlteredByUser = dto.AlteredByUser ?? false,
                PerformedChronons = dto.PerformedChronons,
                SetVelocity = dto.SetVelocity,
                Role = dto.NoteRole is ulong packedAmRole
                    ? NoteRoleRecord.FromPacked(packedAmRole)
                    : NoteRoleRecord.Untagged
            };

            if (dto.AftertouchAnchors is { Count: > 0 })
            {
                note.AftertouchAnchors = dto.AftertouchAnchors
                    .Select(a => new NoteAftertouchAnchor(a.Offset, Math.Clamp(a.Value, 0, 127)))
                    .OrderBy(a => a.OffsetChronons)
                    .ToArray();
                note.AftertouchSegmentKinds = dto.AftertouchSegmentKinds?.Select(k =>
                    Enum.TryParse<AftertouchSegmentKind>(k, out var kind) ? kind : AftertouchSegmentKind.Linear).ToArray() ?? [];
            }
            if (dto is { IsSpellingManual: true, Notated: uint spelled }
                && NotatedValue.FromRaw(spelled).WithoutLength() is { HasPitch: true } hand && hand.KeyNumber == note.MidiNoteNum)
                note.HandSpelling = hand;

            note.ProgenitorLink = ReadProgenitorLink(dto);
            return note;
        }

        if (dto.Type == "ZyAMRest")
        {
            return new ZyAMRest(
                startTime: dto.StartTime,
                duration: dto.MetricChronons ?? 1UL,
                channel: dto.Channel)
            {
                EventId = dto.EventId ?? ChannelEvent.NoEventId,
                AbsoluteStartTime = dto.AbsoluteStartTime,
                MeasureNumber = dto.MeasureNumber,
                SourceKind = sourceKind,
                AlteredByUser = dto.AlteredByUser ?? false,
                PerformedChronons = dto.PerformedChronons
            };
        }

        if (dto.Type == "ZyRest")
        {
            var rest = new ZyRest
            {
                EventId = dto.EventId ?? ChannelEvent.NoEventId,
                StartTime = dto.StartTime,
                MetricChronons = dto.MetricChronons,
                PerformedChronons = dto.PerformedChronons,
                AbsoluteStartTime = dto.AbsoluteStartTime,
                MeasureNumber = dto.MeasureNumber,
                Channel = dto.Channel,
                SourceKind = sourceKind,
                AlteredByUser = dto.AlteredByUser ?? false
            };
            RestoreNotated(rest, dto);
            return rest;
        }

        if (dto.Type == "ZyAMArtifact")
        {
            return new ZyAMArtifact(
                label: dto.ArtifactLabel ?? string.Empty,
                startTime: dto.StartTime,
                duration: dto.MetricChronons ?? 1UL,
                channel: dto.Channel)
            {
                // An artifact carries no number (D448 third amendment); one saved with a
                // number before then is read without it.
                AbsoluteStartTime = dto.AbsoluteStartTime,
                MeasureNumber = dto.MeasureNumber,
                SourceKind = sourceKind,
                AlteredByUser = dto.AlteredByUser ?? false,
                PerformedChronons = dto.PerformedChronons
            };
        }

        if (dto.Type == "ZyArtifact")
        {
            return new ZyArtifact(
                startTime: dto.StartTime,
                duration: dto.MetricChronons ?? 1UL,
                channel: dto.Channel)
            {
                // No number (D448 third amendment).
                PerformedChronons = dto.PerformedChronons,
                AbsoluteStartTime = dto.AbsoluteStartTime,
                MeasureNumber = dto.MeasureNumber,
                AlteredByUser = dto.AlteredByUser ?? false
            };
        }

        // ------------------------------------------------------------------ markers
        // A file written before ruling D137 holds authored markers only, and names no
        // origin — so an absent MarkerOrigin reads as Authored, which also corrects the
        // kinds whose constructors default to Derived (the responsorial section). A file
        // written with the D137 switch on names "Derived" on each derived tag, and those
        // are restored as derived: the next projection clears and regenerates them.
        ChronLine? marker = dto.Type switch
        {
            "ZyTimeSignature" => new ZyTimeSignature(
                new TimeSignature(dto.TimeSigBeats ?? 4, dto.TimeSigBeatUnit ?? 4)),
            "ZyKeySignature" => new ZyKeySignature(KeySignatureFromDto(dto))
            {
                // D475 second amendment: absent (every file before it) = flats.
                ChromaticSpelling = ChromaticSpellingFromDto(dto.KeyChromaticSpelling)
            },
            "ZyTempoChange" => new ZyTempoChange(dto.TempoBpm ?? 120.0),
            "ZyClef" => new ZyClef(
                Enum.TryParse<Models.Theory.ClefType>(dto.ClefType, out var clefType)
                    ? clefType : Models.Theory.ClefType.TrebleG),
            "ZyStyleChange" => new ZyStyleChange(dto.StyleId ?? 0),
            "ZyTuplet" => new ZyTuplet
            {
                ActualCount = dto.TupletActualCount ?? 3,
                NormalCount = dto.TupletNormalCount ?? 2
            },
            "ZySlur" => new ZySlur(),
            "ZyHairpin" => new ZyHairpin
            {
                Direction = Enum.TryParse<HairpinDirection>(dto.HairpinDirection, out var dir)
                    ? dir : HairpinDirection.Crescendo
            },
            "ZyOttava" => new ZyOttava { Octaves = dto.OttavaOctaves ?? 1 },
            "ZyPedal" => new ZyPedal(),
            "ZyResponsorialSection" => new ZyResponsorialSection
            {
                Group = Enum.TryParse<PerformingGroup>(dto.ResponsorialGroup, out var group)
                    ? group : PerformingGroup.Choir,
                SourceUnitLabel = dto.ResponsorialSourceLabel ?? string.Empty
            },
            "ZyRootLine" => new ZyRootLine
            {
                SyncIntervalChronons = dto.RootLineSyncChronons ?? 0UL
            },
            "ZyHarmonicTension" => new ZyHarmonicTension
            {
                Tension = dto.HarmonicTension ?? 0.0
            },
            _ => null
        };

        if (marker != null)
        {
            marker.EventId = dto.EventId ?? ChannelEvent.NoEventId;
            marker.StartTime = dto.StartTime;
            marker.AbsoluteStartTime = dto.AbsoluteStartTime;
            marker.MeasureNumber = dto.MeasureNumber;
            marker.Channel = dto.Channel;
            marker.SourceKind = sourceKind;
            marker.AlteredByUser = dto.AlteredByUser ?? false;
            marker.Origin = string.Equals(dto.MarkerOrigin, nameof(ChronOrigin.Derived), StringComparison.Ordinal)
                ? ChronOrigin.Derived
                : ChronOrigin.Authored;
            if (Enum.TryParse<ChronLevel>(dto.MarkerLevel, out var level))
                marker.Level = level;
            DataTagRegistry.Restore(
                marker.Tags,
                dto.Tags,
                $"{marker.GetType().Name} @ {dto.AbsoluteStartTime}");
            if (marker is SpanMarker span)
            {
                if (!string.IsNullOrEmpty(dto.SpanId)) span.SpanId = dto.SpanId;
                if (Enum.TryParse<SpanBoundary>(dto.SpanBoundary, out var boundary))
                    span.Boundary = boundary;
            }
            return marker;
        }

        if (string.Equals(dto.Type, "UnknownMarker", StringComparison.Ordinal))
        {
            TraceLogger.LogInspectorEvent(
                "Annotation",
                $"A stored marker @ {dto.AbsoluteStartTime} has no readable kind and was not restored.");
        }

        return null;
    }

    /// <summary>
    /// A key-signature marker's idiom signature (D414). The atonal marker by its idiom; every
    /// other kind by its mode, as <see cref="IdiomSignature.FromKey"/> names it, so a file saved
    /// before D414 reads the same way: Major and Minor as tonal keys, the four chant modes as
    /// chant (authentic when the file holds neither, twelfth amendment), Aeolian and Ionian the
    /// same way as Glarean's (D408 eighth amendment), any other mode as a mode of no idiom. The tonic's name when the file holds it (D404); a file saved before
    /// holds the pitch class only, which is named as it always was (black keys flat).
    /// </summary>
    /// <summary>A key's chromatic spelling as a file holds it (D475 second amendment): "Sharps",
    /// or nothing for flats, the spelling of every file before it.</summary>
    private static string? ChromaticSpellingToDto(ChromaticSpelling spelling)
        => spelling == ChromaticSpelling.Sharps ? nameof(ChromaticSpelling.Sharps) : null;

    /// <summary>A key's chromatic spelling read back; anything but "Sharps" is flats.</summary>
    private static ChromaticSpelling ChromaticSpellingFromDto(string? stored)
        => stored == nameof(ChromaticSpelling.Sharps) ? ChromaticSpelling.Sharps : ChromaticSpelling.Flats;

    private static IdiomSignature KeySignatureFromDto(ChannelEventDto dto)
    {
        if (dto.SignatureIdiom == nameof(Models.Theory.SignatureIdiom.Atonal))
            return new AtonalSignature();
        var key = dto.KeyTonicLetter is int letter
            ? new KeySignature(letter, dto.KeyTonicAlteration ?? 0, dto.KeyMode ?? "Major")
            : new KeySignature(dto.KeyTonicPitchClass ?? 0, dto.KeyMode ?? "Major");
        var ambitus = Enum.TryParse<ModeAmbitus>(dto.KeyAmbitus, out var parsed) ? parsed : ModeAmbitus.Authentic;
        return IdiomSignature.FromKey(key, ambitus);
    }

    public static DeepStructureNode FromDto(DeepStructureNodeDto dto)
    {
        DeepStructureNode node;
        if (dto.IsSheaf)
        {
            node = new Sheaf
            {
                Id = dto.Id,
                Name = dto.Name,
                Offset = dto.Offset,
                Length = dto.Length,
                DepthFromRoot = dto.DepthFromRoot,
                DistanceToSurface = dto.DistanceToSurface,
                IsSurface = dto.IsSurface,
                Role = dto.Role,
                BranchIndex = dto.BranchIndex,
                IsUserAuthored = dto.IsUserAuthored
            };
        }
        else if (dto.IsProjector && dto.ProjectorKind == nameof(ChantWordProjector))
        {
            var cwd = new ChantWordProjector
            {
                Id = dto.Id,
                Name = dto.Name,
                Offset = dto.Offset,
                Length = dto.Length,
                DepthFromRoot = dto.DepthFromRoot,
                DistanceToSurface = dto.DistanceToSurface,
                IsSurface = dto.IsSurface,
                Role = dto.Role,
                BranchIndex = dto.BranchIndex,
                IsUserAuthored = dto.IsUserAuthored
            };

            if (dto.ChantSchematic is not null)
            {
                var schematic = FromDto(dto.ChantSchematic);
                cwd.SegmentKind = schematic.SegmentKind;
                cwd.Texture = schematic.Texture;
                cwd.Mode = schematic.Mode;
                cwd.FinalisMidi = schematic.FinalisMidi;
                cwd.CentoReference = schematic.CentoReference;
            }

            if (Enum.TryParse<RealizationHint>(dto.ProjectorHint, out var hint))
                cwd.Hint = hint;
            cwd.TargetDegreeCount = dto.ProjectorTargetDegreeCount ?? 0;

            node = cwd;
        }
        else if (dto.IsSchematicProcessor)
        {
            node = new SchematicProcessor
            {
                Id = dto.Id,
                Name = dto.Name,
                Offset = dto.Offset,
                Length = dto.Length,
                DepthFromRoot = dto.DepthFromRoot,
                DistanceToSurface = dto.DistanceToSurface,
                IsSurface = dto.IsSurface,
                Role = dto.Role,
                BranchIndex = dto.BranchIndex,
                IsUserAuthored = dto.IsUserAuthored,
                TargetChannel = dto.TargetChannel ?? 0,
                ResourceNameId = dto.ProcessorResourceNameId,
                RhythmApproach = RhythmApproachNames.TryParseStored(dto.ProcessorRhythmApproach, out var spRa)
                    ? spRa : RhythmApproach.PseudoMetric
            };
        }
        else
        {
            node = new DeepStructureNode
            {
                Id = dto.Id,
                Name = dto.Name,
                Offset = dto.Offset,
                Length = dto.Length,
                DepthFromRoot = dto.DepthFromRoot,
                DistanceToSurface = dto.DistanceToSurface,
                IsSurface = dto.IsSurface,
                Role = dto.Role,
                BranchIndex = dto.BranchIndex,
                IsUserAuthored = dto.IsUserAuthored
            };
        }

        node.PlanSections = dto.PlanSections;
        node.PhraseRecord = dto.PhraseRecord;
        node.PieceMode = dto.PieceMode;
        node.Generator = dto.Generator;
        node.VoicePreferences = dto.VoicePreferences;
        node.VoicesInTheOrderComposed = dto.VoicesInTheOrderComposed;
        node.Voices = dto.Voices;
        node.VoiceRangeAndPlace = dto.VoiceRangeAndPlace;

        foreach (var childDto in dto.Children)
        {
            var child = FromDto(childDto);
            node.AddChild(child);
        }

        return node;
    }

    public static ChantSchematic FromDto(ChantSchematicDto dto)
    {
        Enum.TryParse<TextureState>(dto.Texture, out var texture);
        TryParseSegmentKind(dto.SegmentKind, out var segmentKind);

        return new ChantSchematic
        {
            Degrees = [.. dto.Degrees],
            AccentWeights = dto.AccentWeights is { Count: > 0 } ? [.. dto.AccentWeights] : [],
            NoteFlags = dto.NoteFlags is { Count: > 0 } ? [.. dto.NoteFlags.Select(f => (ChantNoteFlags)f)] : [],
            SemitoneAdjustments = dto.SemitoneAdjustments is { Count: > 0 } ? [.. dto.SemitoneAdjustments] : [],
            RepercussionCounts = dto.RepercussionCounts is { Count: > 0 } ? [.. dto.RepercussionCounts] : [],
            Mode = dto.Mode,
            FinalisMidi = dto.FinalisMidi,
            Texture = texture,
            SegmentKind = segmentKind,
            CentoReference = dto.CentoReference,
            EstimatedChronons = dto.EstimatedChronons,
            SchematicId = dto.SchematicId ?? Guid.NewGuid(),
            SourceWordId = dto.SourceWordId,
            PhraseComponent = Enum.TryParse<PhraseComponentKind>(dto.PhraseComponent, out var phraseComponent)
                ? phraseComponent
                : PhraseComponentKind.Intonation,
            Provenance = Enum.TryParse<WordProvenance>(dto.Provenance, out var provenance)
                ? provenance
                : WordProvenance.Generated
        };
    }

    private static ProgenitorLink? ReadProgenitorLink(ChannelEventDto dto)
    {
        if (dto.ProvenanceSchematicId is not { } schematicId
            || string.IsNullOrEmpty(dto.ProvenanceSourceWordId)
            || dto.ProvenanceEntryIndex is not { } entryIndex)
        {
            return null;
        }

        TryParseSegmentKind(dto.ProvenanceSegmentKind, out var segmentKind);
        if (!Enum.TryParse<PhraseComponentKind>(dto.ProvenancePhraseComponent, out var phraseComponent))
            phraseComponent = PhraseComponentKind.Intonation;

        return new ProgenitorLink(
            schematicId,
            dto.ProvenanceSourceWordId,
            entryIndex,
            segmentKind,
            phraseComponent,
            SourceTag: dto.ProvenanceSourceTag,
            Degree: dto.ProvenanceDegree,
            Mode: dto.ProvenanceMode ?? 0,
            RecitedDegree: dto.ProvenanceRecitedDegree);
    }

    public static MelodyAsset FromDto(MelodyAssetDto dto)
    {
        Enum.TryParse<SurfaceBarKind>(dto.BarKind, out var barKind);
        RhythmApproachNames.TryParseStored(dto.RhythmApproach, out var rhythmApproach);

        var bars = ImmutableArray.CreateBuilder<ChannelBar>(dto.Bars.Count);
        var eventsByBar = dto.Bars.Select(b => b.Events.Select(FromDto).OfType<ChannelEvent>().ToList()).ToList();
        if (barKind == SurfaceBarKind.Ametric && eventsByBar.Any(events => !events.TrueForAll(Services.Editing.AmetricAssetBars.IsAmetricKind)))
        {
            // ISS-282: until 2026-12-31 the piano roll saved an a-metric asset with the kinds of
            // events it shows, which an a-metric bar refuses. The bars are made from them as Save
            // makes them now, so the asset opens again. A chord among them throws: the asset is
            // then left in its file as it is and named to the user (MelodyAssetManager).
            ulong width = dto is { TimeSignatureNumerator: int beats, TimeSignatureDenominator: int unit }
                ? SchematicSurfaceEmitter.BarWidthForSignature(beats, unit)
                : ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            var asSaved = new List<(ulong Start, ChannelBar Bar)>();
            for (int i = 0; i < eventsByBar.Count; i++)
            {
                var bar = new ChannelBar_Voice(0, i + 1);
                foreach (var ev in eventsByBar[i])
                    bar.AddEventDirect(ev);
                asSaved.Add(((ulong)i * width, bar));
            }
            bars.AddRange(Services.Editing.AmetricAssetBars.Of(asSaved, width));
        }
        else
        {
            for (int i = 0; i < dto.Bars.Count; i++)
            {
                var barDto = dto.Bars[i];
                ChannelBar bar = barKind == SurfaceBarKind.Ametric
                    ? new ChannelBar_AMetricVoice(barDto.ChannelIndex, barDto.MeasureNumber)
                    : new ChannelBar_Voice(barDto.ChannelIndex, barDto.MeasureNumber);

                bar.BarId = barDto.BarId;
                bar.IsMuted = barDto.IsMuted;
                bar.IsSolo = barDto.IsSolo;

                foreach (var ev in eventsByBar[i])
                    bar.AddEvent(ev);

                bars.Add(bar);
            }
        }

        var fnCurves = ImmutableArray.CreateBuilder<MelodyFunctionCurve>(dto.FunctionCurves?.Count ?? 0);
        if (dto.FunctionCurves != null)
        {
            foreach (var nc in dto.FunctionCurves)
            {
                if (nc?.Curve == null || string.IsNullOrWhiteSpace(nc.Name)) continue;
                try { fnCurves.Add(new MelodyFunctionCurve(nc.Name, CurveSerializer.FromDto(nc.Curve))); }
                catch { /* skip a malformed curve rather than fail the whole asset */ }
            }
        }

        var holeSpans = ImmutableArray<Zylafaun.Models.ChrononSpan>.Empty;
        if (dto.HoleSpans is { Count: > 0 })
        {
            var hsBuilder = ImmutableArray.CreateBuilder<Zylafaun.Models.ChrononSpan>(dto.HoleSpans.Count);
            foreach (var hs in dto.HoleSpans)
            {
                if (hs == null || hs.Duration == 0) continue;
                hsBuilder.Add(new Zylafaun.Models.ChrononSpan(hs.Start, hs.Duration));
            }
            holeSpans = hsBuilder.ToImmutable();
        }

        var responsorialSections = ImmutableArray<Zylafaun.Models.ResponsorialSectionSpan>.Empty;
        if (dto.ResponsorialSections is { Count: > 0 })
        {
            var rsBuilder = ImmutableArray.CreateBuilder<Zylafaun.Models.ResponsorialSectionSpan>(dto.ResponsorialSections.Count);
            foreach (var rs in dto.ResponsorialSections)
            {
                if (rs == null || rs.Duration == 0) continue;
                // Pre-rename aliases (assets saved 2026-07-19 before the D14 vocabulary).
                var groupName = rs.Group switch
                {
                    "RegularChoir" => "Choir",
                    "SoloChoir" => "SoloistChoir",
                    _ => rs.Group
                };
                if (!Enum.TryParse<Zylafaun.Models.PerformingGroup>(groupName, out var group)) continue;
                rsBuilder.Add(new Zylafaun.Models.ResponsorialSectionSpan(rs.Start, rs.Duration, group, rs.Label ?? string.Empty));
            }
            responsorialSections = rsBuilder.ToImmutable();
        }

        // Row markers of a tone row (ruling D42). Positions are order indices
        // into the row; anything outside the saved row is dropped as corrupt.
        var rowMarkers = ImmutableArray<Zylafaun.Models.RowMarker>.Empty;
        if (dto.RowMarkers is { Count: > 0 })
        {
            var rmBuilder = ImmutableArray.CreateBuilder<Zylafaun.Models.RowMarker>(dto.RowMarkers.Count);
            foreach (var rm in dto.RowMarkers)
            {
                if (rm == null) continue;
                if (!Enum.TryParse<Zylafaun.Models.RowMarkerKind>(rm.Kind, out var kind)) continue;
                if (rm.FirstPosition < 0 || rm.LastPosition < rm.FirstPosition) continue;
                rmBuilder.Add(new Zylafaun.Models.RowMarker(
                    kind, rm.FirstPosition, rm.LastPosition, rm.TextId ?? string.Empty));
            }
            rowMarkers = rmBuilder.ToImmutable();
        }

        return new MelodyAsset
        {
            Bars = bars.ToImmutable(),
            BarKind = barKind,
            RhythmApproach = rhythmApproach,
            ChannelKey = dto.ChannelKey,
            ResourceNameId = dto.ResourceNameId,
            Mode = dto.Mode,
            FinalisMidi = dto.FinalisMidi,
            DefaultTempoBpm = dto.DefaultTempoBpm,
            TimeSignature = dto.TimeSignatureNumerator is int tsNum && dto.TimeSignatureDenominator is int tsDen
                ? new Models.TimeSignature(tsNum, tsDen)
                : null,
            KeySignature = dto.KeyTonicLetter is int keyLetter
                ? new KeySignature(keyLetter, dto.KeyTonicAlteration ?? 0, dto.KeyMode ?? "Major")
                : null,
            ChromaticSpelling = ChromaticSpellingFromDto(dto.KeyChromaticSpelling),
            TotalChronons = dto.TotalChronons,
            GeneratedUtc = dto.GeneratedUtc,
            GeneratorProvenance = NormalizeGeneratorProvenance(dto.GeneratorProvenance),
            Recipe = dto.Recipe,
            ByzantineRecipe = dto.ByzantineRecipe,
            Tuning = dto.Tuning?.ToAsset(),
            FunctionCurves = fnCurves.ToImmutable(),
            VelocityEnvelope = dto.VelocityEnvelope,
            VelocityRangeScale = dto.VelocityRangeScale is double rangeScale && !double.IsNaN(rangeScale)
                ? Math.Clamp(rangeScale, -1.0, 1.0)
                : 0.0,
            HoleSpans = holeSpans,
            ResponsorialSections = responsorialSections,
            RowMarkers = rowMarkers
        };
    }

    public static IdiomResource FromDto(IdiomResourceDto dto)
    {
        var idiom = FromDto(dto.Idiom);
        // Back-compat: legacy files stored Weight as an integer 1–10. Map those onto the new 0.0–1.0 range.
        double weight = dto.Weight > 1.0 ? dto.Weight / 10.0 : dto.Weight;
        weight = Math.Clamp(weight, 0.0, 1.0);
        return new IdiomResource(idiom, weight)
        {
            CreationTime = dto.CreationTime
        };
    }

    /// <summary>
    /// Legacy save aliases: generator provenance was stored as "ModalChant" before the
    /// 2026-07-14 abstraction correction renamed it to "Gregorian" (the generator is
    /// the Gregorian STYLE of the Diatonic Modal idiom), and as "TwelveToneSerial"
    /// before the 2026-07-27 rename of the 12-tone Row Studio. Applied on every load
    /// path (composition files and melody assets) so old files keep their identity.
    /// </summary>
    private static string? NormalizeGeneratorProvenance(string? provenance) =>
        string.Equals(provenance, "ModalChant", StringComparison.Ordinal)
            ? Models.Composition.GeneratorGregorian
        : string.Equals(provenance, "TwelveToneSerial", StringComparison.Ordinal)
            ? Models.Resources.Melodies.MelodyAsset.GeneratorTwelveToneRow
            : provenance;

    public static Idiom FromDto(IdiomDto dto)
    {
        Enum.TryParse<IdiomOriginKind>(dto.OriginKind, out var originKind);
        // Legacy save alias: the Syntax member DiatonicModalTempered was named
        // ChantModalityTempered before the 2026-07-14 abstraction correction, and
        // SystemKind round-trips by name.
        var syntax = string.Equals(dto.SystemKind, "ChantModalityTempered", StringComparison.Ordinal)
            ? Syntax.DiatonicModalTempered
            : (Enum.TryParse<Syntax>(dto.SystemKind, out var parsed) ? parsed : default);
        var origin = new IdiomOrigin(originKind, dto.OriginDescription);
        return new Idiom([.. dto.PitchClassSet], origin, syntax);
    }

    /// <summary>
    /// Restores the composition's idiom set (D160/D161) from its file.
    /// <para>
    /// A file written since 2026-08-12 carries the set whole in
    /// <see cref="CompositionDto.IdiomSet"/>: each record lands back on its own ID,
    /// its attributes with it, and the orders are recomputed from the weights
    /// rather than trusted from the file.
    /// </para>
    /// <para>
    /// A file written BEFORE then (IdiomSet null or empty) carries one idiom as a
    /// Foundation IdiomResource among its local resources. That idiom becomes
    /// <b>ID α</b>, with the resource's weight and creation time. Its NAME — now
    /// required and distinct (D161) — was never recorded, so α takes the base
    /// idiom's display name ("Diatonic Modal" for the common case); its style,
    /// likewise unrecorded, is left empty, which the Style lane treats as
    /// nothing-picked. A legacy file with no idiom resource at all restores an
    /// empty set.
    /// </para>
    /// </summary>
    private static void RestoreIdiomSet(Composition comp, CompositionDto dto)
    {
        comp.Idioms.Clear();

        if (dto.IdiomSet is { Count: > 0 })
        {
            foreach (var r in dto.IdiomSet)
            {
                if (r.Id is < 0 or >= CompositionIdiomSet.Capacity) continue;

                var record = comp.Idioms[r.Id];
                record.Name = r.Name;
                record.StyleName = r.StyleName;
                record.Idiom = FromDto(r.Idiom);
                record.Weight = r.Weight;
                record.CreatedAt = r.CreatedAt;
                record.OriginLocked = r.OriginLocked;
                record.SequenceLocked = r.SequenceLocked;
                record.AttributesCount = r.AttributesCount;
                record.SequenceText = r.SequenceText;
                record.OriginText = r.OriginText;
                foreach (var a in r.Attributes)
                    record.Attributes.Add(FromDto(a));
            }

            comp.Idioms.RecalculateOrders();
            return;
        }

        // Legacy: the single Foundation idiom, straight from the DTO's resource
        // list so this method depends on no other restore step's ordering.
        var legacy = dto.LocalResources?
            .FirstOrDefault(lr => lr.IdiomResource is not null);
        if (legacy?.IdiomResource is { } legacyDto)
        {
            var resource = FromDto(legacyDto);   // normalizes legacy 1–10 weights
            var alpha = comp.Idioms[0];
            alpha.Idiom = resource.Idiom;
            alpha.Name = LegacyIdiomDisplayName(resource.Idiom.SystemKind);
            alpha.Weight = resource.Weight;
            alpha.CreatedAt = legacyDto.CreationTime;
            comp.Idioms.RecalculateOrders();
        }
    }

    /// <summary>
    /// The readable base-idiom name a LEGACY file's idiom takes as its record name
    /// on load — such files predate the Name field. The two named cases are the two
    /// base idioms the picker offers; anything else falls back to the enum name.
    /// </summary>
    private static string LegacyIdiomDisplayName(Syntax syntax) => syntax switch
    {
        Syntax.DiatonicModalTempered => "Diatonic Modal",
        Syntax.ToneRow => "12-Tone Row",
        _ => syntax.ToString()
    };

    public static ToneRowResourceDto ToDto(ToneRowResource row)
    {
        var dto = new ToneRowResourceDto
        {
            Row = [.. row.Row],
            Octaves = row.Octaves.IsDefaultOrEmpty ? null : [.. row.Octaves],
            ResourceNameId = row.ResourceNameId.Length > 0 ? row.ResourceNameId : null,
            GeneratedUtc = row.GeneratedUtc,
        };

        if (!row.Markers.IsDefaultOrEmpty)
        {
            dto.Markers = [];
            foreach (var marker in row.Markers)
            {
                dto.Markers.Add(new RowMarkerDto
                {
                    Kind = marker.Kind.ToString(),
                    FirstPosition = marker.FirstColumn,
                    LastPosition = marker.LastColumn,
                    TextId = marker.TextId
                });
            }
        }

        if (row.Recipe is { } recipe)
        {
            dto.Recipe = new ToneRowRecipeDto
            {
                Seed = recipe.Seed,
                LockedPositions = [.. recipe.LockedPositions],
                RangeSteps = recipe.RangeSteps,
                PreferInterval = recipe.PreferInterval,
                PreferBinding = recipe.PreferBinding,
            };
        }

        return dto;
    }

    public static ToneRowResource FromDto(ToneRowResourceDto dto)
    {
        var markers = ImmutableArray<Zylafaun.Models.RowMarker>.Empty;
        if (dto.Markers is { Count: > 0 })
        {
            var builder = ImmutableArray.CreateBuilder<Zylafaun.Models.RowMarker>(dto.Markers.Count);
            foreach (var rm in dto.Markers)
            {
                if (!Enum.TryParse<Zylafaun.Models.RowMarkerKind>(rm.Kind, out var kind)) continue;
                builder.Add(new Zylafaun.Models.RowMarker(kind, rm.FirstPosition, rm.LastPosition, rm.TextId));
            }
            markers = builder.ToImmutable();
        }

        return ToneRowResource.Create(dto.Row) with
        {
            Octaves = dto.Octaves is { Count: > 0 } ? [.. dto.Octaves] : ImmutableArray<int>.Empty,
            Markers = markers,
            ResourceNameId = dto.ResourceNameId ?? string.Empty,
            GeneratedUtc = dto.GeneratedUtc,
            Recipe = dto.Recipe is { } r
                ? new ToneRowRecipe
                {
                    Seed = r.Seed,
                    LockedPositions = [.. r.LockedPositions],
                    RangeSteps = r.RangeSteps,
                    PreferInterval = r.PreferInterval,
                    PreferBinding = r.PreferBinding,
                }
                : null,
        };
    }

    public static SurfaceSpanDescriptor FromDto(SurfaceSpanDescriptorDto dto)
    {
        var refs = dto.ResourceRefs.Select(FromDto).ToList();
        var span = new Span(dto.TimeStart, dto.TimeEnd);
        return new SurfaceSpanDescriptor(
            id: dto.Id,
            channelIndex: dto.ChannelIndex,
            time: span,
            resourceRefs: refs,
            localParams: dto.LocalParams,
            precedence: dto.Precedence);
    }

    public static ResourceRef FromDto(ResourceRefDto dto)
    {
        Enum.TryParse<ResourceKind>(dto.Kind, out var kind);
        return new ResourceRef(dto.Id, kind, dto.Version, dto.FollowLatest, dto.Label);
    }

    // ───────────────────────── Rhythm tuning ─────────────────────────

    public static RhythmTuningDto ToDto(RhythmRealizationParameters p) => new()
    {
        ParameterizationBlend = p.ParameterizationBlend,
        ShortToNormalRatio = p.ShortToNormalRatio,
        LongToNormalRatio = p.LongToNormalRatio,
        PseudoMetric = p.PseudoMetric,
        ClusterWindowSize = p.ClusterWindowSize,
        ClusterDensityThreshold = p.ClusterDensityThreshold,
        ClusterThinningStrength = p.ClusterThinningStrength,
        ClusterRedistributionStrength = p.ClusterRedistributionStrength,
        EnableMeteredGradient = p.EnableMeteredGradient,
        GradientRealization = p.GradientRealization,
        FreeMetricGranularity = p.FreeMetricGranularity,
        UsageWeightPrimum = p.UsageWeightPrimum,
        UsageWeightDuplex = p.UsageWeightDuplex,
        UsageWeightQuadruplex = p.UsageWeightQuadruplex,
        UsageWeightOctuplum = p.UsageWeightOctuplum,
        UsageWeightSedecuplum = p.UsageWeightSedecuplum,
        MinSixteenthSpacing = p.MinSixteenthSpacing
    };

    public static RhythmRealizationParameters FromDto(RhythmTuningDto dto) =>
        RhythmRealizationParameters.PlaygroundDefault with
        {
            ParameterizationBlend = dto.ParameterizationBlend,
            ShortToNormalRatio = dto.ShortToNormalRatio,
            LongToNormalRatio = dto.LongToNormalRatio,
            PseudoMetric = dto.PseudoMetric,
            ClusterWindowSize = dto.ClusterWindowSize,
            ClusterDensityThreshold = dto.ClusterDensityThreshold,
            ClusterThinningStrength = dto.ClusterThinningStrength,
            ClusterRedistributionStrength = dto.ClusterRedistributionStrength,
            EnableMeteredGradient = dto.EnableMeteredGradient,
            GradientRealization = dto.GradientRealization,
            FreeMetricGranularity = dto.FreeMetricGranularity,
            UsageWeightPrimum = dto.UsageWeightPrimum,
            UsageWeightDuplex = dto.UsageWeightDuplex,
            UsageWeightQuadruplex = dto.UsageWeightQuadruplex,
            UsageWeightOctuplum = dto.UsageWeightOctuplum,
            UsageWeightSedecuplum = dto.UsageWeightSedecuplum,
            MinSixteenthSpacing = dto.MinSixteenthSpacing
        };

    // ───────────────────────── Shared options ─────────────────────────

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false
    };
}

/// <summary>
/// Intermediate record for restoring ChannelMetadata from DTO.
/// Used because ChannelMetadata constructors don't cover all field combinations.
/// </summary>
public sealed record ChannelMetadataRestore(
    int ChannelIndex, string Name, string ChannelKind, int HierarchyLevel, int? ScoreOrder,
    bool IsMuted, bool IsSolo, int Volume, int Pan,
    List<int> AffectedSurfaceChannels, List<int> SourceDeepChannels,
    Dictionary<string, object> Parameters,
    VoiceInstrument? Instrument = null,
    Models.Theory.StaffType? StaffType = null,
    ChannelAftertouch? Aftertouch = null,
    int? Expression = null,
    PiecewiseCurve? ModWheelCurve = null);
