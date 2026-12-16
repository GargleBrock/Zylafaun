using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Curves;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Serialization.Dtos;

namespace Zylafaun.Services.Serialization
{
    /// <summary>
    /// Ruling D458 third amendment (2026-11-06): a whole note became 123,361,433,395,200
    /// chronons, from 1,961,990,553,600. Every saved count of chronons written before then
    /// is rescaled here when it is read (<see cref="ChrononTime.RescaleFromWholeNote1961990553600"/>,
    /// exact for every count the program wrote).
    ///
    /// How a file says which whole note it counts in: the composition file by its schema
    /// version (1 the former whole note, 2 today's — a build from before the change refuses
    /// version 2 outright rather than misreading it); every other store holding chronons
    /// by its FILE NAME — today's file carries <see cref="CurrentScaleSuffix"/>, and the
    /// former file, when today's does not exist yet, is read, rescaled, and saved under
    /// today's name, the former file left untouched for builds that still count in the
    /// former whole note. The inventory of saved chronon fields (2026-11-06) is what this
    /// class covers: the composition file (measures, events and their chord tones,
    /// aftertouch offsets and annotations, the deep-structure tree, local melody assets,
    /// surface spans, the cantus source, the theme table, marks); the melody asset store;
    /// the last composition; the asset-testing records; the counterpoint agent library;
    /// the chant rest-length default in the settings. JSON copies kept only as text inside
    /// other records (a resource snapshot's payload, an asset copied into an attribute) are
    /// never read back as typed data and are left as they are.
    /// </summary>
    public static class ChrononScaleMigration
    {
        /// <summary>The composition file's schema version for today's whole note. Files are
        /// written as version 3 since D458 stage 1 (<see cref="CompositionMapper.CurrentSchemaVersion"/>),
        /// which counts in the same whole note and adds the notated values.</summary>
        public const int CompositionSchemaVersion = 2;

        /// <summary>The composition file's schema version for the former whole note.</summary>
        public const int FormerCompositionSchemaVersion = 1;

        /// <summary>What a store's file name carries, before its extension, when the file
        /// counts in today's whole note.</summary>
        public const string CurrentScaleSuffix = ".chronons-2026-11-06";

        /// <summary>A store's file path for today's whole note, made from its former path:
        /// "GlobalMelodyAssets.json" becomes "GlobalMelodyAssets.chronons-2026-11-06.json".</summary>
        public static string CurrentScalePath(string formerPath)
        {
            string directory = Path.GetDirectoryName(formerPath) ?? "";
            string name = Path.GetFileNameWithoutExtension(formerPath);
            string extension = Path.GetExtension(formerPath);
            return Path.Combine(directory, name + CurrentScaleSuffix + extension);
        }

        /// <summary>
        /// Which file a store reads: today's file when it exists; otherwise the former one,
        /// with <paramref name="needsRescale"/> true; null when neither exists.
        /// </summary>
        public static string? PathToRead(string formerPath, out bool needsRescale)
        {
            string current = CurrentScalePath(formerPath);
            needsRescale = false;
            if (File.Exists(current)) return current;
            if (File.Exists(formerPath)) { needsRescale = true; return formerPath; }
            return null;
        }

        private static ulong R(ulong former) => ChrononTime.RescaleFromWholeNote1961990553600(former);
        private static ulong? R(ulong? former) => former is ulong v ? R(v) : null;
        private static long R(long former) => former <= 0 ? former : (long)R((ulong)former);

        // ─────────────────────────── the composition file ───────────────────────────

        /// <summary>Rescales a composition file read at the former whole note, in place,
        /// and marks it as today's.</summary>
        public static void Rescale(CompositionFileDto file)
        {
            if (file.Composition is { } composition) Rescale(composition);
            file.SchemaVersion = CompositionSchemaVersion;
        }

        public static void Rescale(CompositionDto c)
        {
            foreach (var mark in c.Marks) mark.AbsoluteTicks = R(mark.AbsoluteTicks);
            foreach (var measure in c.Measures) Rescale(measure);
            if (c.RootSheaf is { } root) Rescale(root);
            if (c.LocalResources is { } locals)
                foreach (var local in locals)
                    if (local.MelodyAsset is { } asset) Rescale(asset);
            if (c.SurfaceSpans is { } spans)
                foreach (var span in spans)
                {
                    span.TimeStart = R(span.TimeStart);
                    span.TimeEnd = R(span.TimeEnd);
                }
            if (c.CantusSource is { } cantus)
                foreach (var tone in cantus)
                {
                    tone.Start = R(tone.Start);
                    tone.Duration = R(tone.Duration);
                }
            if (c.ThemeTable is { } table)
                foreach (var entry in table)
                    for (int i = 0; i < entry.Durations.Count; i++)
                        entry.Durations[i] = R(entry.Durations[i]);
        }

        public static void Rescale(MeasureDto m)
        {
            m.StartTime = R(m.StartTime);
            m.Duration = R(m.Duration);
            foreach (var bar in m.ChannelBars) Rescale(bar);
        }

        public static void Rescale(ChannelBarDto bar)
        {
            foreach (var e in bar.Events) Rescale(e);
        }

        public static void Rescale(ChannelEventDto e)
        {
            e.StartTime = R(e.StartTime);
            e.MetricChronons = R(e.MetricChronons);
            e.PerformedChronons = R(e.PerformedChronons);
            e.AbsoluteStartTime = R(e.AbsoluteStartTime);
            e.RootLineSyncChronons = R(e.RootLineSyncChronons);
            if (e.AftertouchAnchors is { } anchors)
                foreach (var anchor in anchors) anchor.Offset = R(anchor.Offset);
            if (e.NoteAnnotation is { } annotation)
            {
                annotation.GeneratedStartChronons = R(annotation.GeneratedStartChronons);
                annotation.GeneratedLengthChronons = R(annotation.GeneratedLengthChronons);
            }
            if (e.ChordNotes is { } tones)
                foreach (var tone in tones) Rescale(tone);
        }

        public static void Rescale(DeepStructureNodeDto node)
        {
            node.Offset = R(node.Offset);
            node.Length = R(node.Length);
            if (node.ChantSchematic is { } schematic) Rescale(schematic);
            foreach (var child in node.Children) Rescale(child);
        }

        public static void Rescale(ChantSchematicDto schematic)
            => schematic.EstimatedChronons = R(schematic.EstimatedChronons);

        // ─────────────────────────── melody assets ───────────────────────────

        public static void Rescale(MelodyAssetDto asset)
        {
            asset.TotalChronons = R(asset.TotalChronons);
            foreach (var bar in asset.Bars) Rescale(bar);
            if (asset.Recipe is { } recipe) Rescale(recipe);
            if (asset.VelocityEnvelope is { } envelope) Rescale(envelope);
            foreach (var hole in asset.HoleSpans)
            {
                hole.Start = R(hole.Start);
                hole.Duration = R(hole.Duration);
            }
            foreach (var section in asset.ResponsorialSections)
            {
                section.Start = R(section.Start);
                section.Duration = R(section.Duration);
            }
        }

        public static void Rescale(ChantGenerationRecipe recipe)
        {
            if (recipe.RepercussionArticulation is { } repercussion)
                recipe.RepercussionArticulation = repercussion with
                {
                    FinalSoundingExtensionChronons = R(repercussion.FinalSoundingExtensionChronons)
                };
            if (recipe.Suite is { } suite) Rescale(suite);
        }

        private static void Rescale(ChantTimelineNodeSnapshot node)
        {
            if (node is ChantSuiteNodeSnapshot suite && suite.RestLengths is { } rests)
                suite.RestLengths = Rescale(rests);
            if (node.RestLengthOverrides is { } overrides)
                node.RestLengthOverrides = overrides with
                {
                    ChantUnit = R(overrides.ChantUnit),
                    PhraseFinalCadence = R(overrides.PhraseFinalCadence),
                    PhraseMedialCadence = R(overrides.PhraseMedialCadence),
                    PhraseSubordinate = R(overrides.PhraseSubordinate),
                };
            if (node.LastSchematic is { } schematic) Rescale(schematic);
            foreach (var child in node.Children) Rescale(child);
        }

        // The breath mark (D468) is not rescaled: a file in the former scale was written before
        // it had a value of its own (its old "PhraseSubordinate" key is not read), so it reads
        // at today's starting value, already in the current scale.
        public static RestLengthControls Rescale(RestLengthControls rests) => new(
            R(rests.ChantUnit), R(rests.PhraseFinalCadence),
            R(rests.PhraseMedialCadence), RestLengthControls.Default.PhraseSubordinate);

        private static void Rescale(VelocityEnvelopeSnapshot envelope)
        {
            for (int i = 0; i < envelope.Velocities.Count; i++)
            {
                var v = envelope.Velocities[i];
                envelope.Velocities[i] = v with { Chronon = R(v.Chronon) };
            }
            for (int i = 0; i < envelope.Aftertouch.Count; i++)
            {
                var a = envelope.Aftertouch[i];
                envelope.Aftertouch[i] = a with { OwnerChronon = R(a.OwnerChronon), Chronon = R(a.Chronon) };
            }
            for (int i = 0; i < envelope.SegmentKinds.Count; i++)
            {
                var s = envelope.SegmentKinds[i];
                envelope.SegmentKinds[i] = s with { OwnerChronon = R(s.OwnerChronon) };
            }
        }

        // ─────────────────────────── the counterpoint stores ───────────────────────────

        public static LastCompositionSnapshot Rescale(LastCompositionSnapshot snapshot) => snapshot with
        {
            Voices = snapshot.Voices
                .Select(v => v with
                {
                    Events = v.Events.Select(e => e with { Start = R(e.Start), Length = R(e.Length) }).ToList()
                })
                .ToList()
        };

        /// <summary>Rescales the three drone lengths of each texture unit, in place.</summary>
        public static void Rescale(List<TextureUnitEntryDto>? textureSection)
        {
            if (textureSection is null) return;
            for (int i = 0; i < textureSection.Count; i++)
            {
                var unit = textureSection[i];
                textureSection[i] = unit with
                {
                    DroneHeadStartChronons = R(unit.DroneHeadStartChronons),
                    DroneInternalRestChronons = R(unit.DroneInternalRestChronons),
                    DroneReintroChronons = R(unit.DroneReintroChronons),
                };
            }
        }

        public static AssetTestRecord Rescale(AssetTestRecord record)
        {
            Rescale(record.Agent?.TextureSection);
            Rescale(record.StudioState?.TextureSection);
            return record with { Composition = Rescale(record.Composition) };
        }
    }
}
