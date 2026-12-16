using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Models.Resources.Rhythms;
using Zylafaun.Models.Resources.Tunings;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Serialization.Dtos;

namespace Zylafaun.Services
{
    /// <summary>
    /// Somewhere attributes live, seen by what makes attributes of assets: the system
    /// attribute library (<see cref="SystemAttributeLibrary"/>) or the open composition
    /// (<see cref="CompositionAttributes"/>). A name is an attribute's identity in
    /// either, whatever its letter case.
    /// </summary>
    public interface IAttributeStore
    {
        /// <summary>The attribute of this name, or null.</summary>
        ZyAttribute? Get(string name);

        /// <summary>Enters attributes whose names are free; returns how many went in.</summary>
        int AddAll(IReadOnlyList<ZyAttribute> attributes);

        /// <summary>Writes changes into the attribute of this name, in place. False when there is none.</summary>
        bool TryApplyChanges(string name, ZyAttribute changed);
    }

    /// <summary>The attributes of one composition, as an <see cref="IAttributeStore"/>.</summary>
    public sealed class CompositionAttributes : IAttributeStore
    {
        private readonly Composition _composition;

        public CompositionAttributes(Composition composition) =>
            _composition = composition ?? throw new ArgumentNullException(nameof(composition));

        public ZyAttribute? Get(string name) => _composition.Attributes[name];

        public int AddAll(IReadOnlyList<ZyAttribute> attributes) =>
            attributes.Count(attribute => _composition.Attributes.TryAdd(attribute));

        public bool TryApplyChanges(string name, ZyAttribute changed)
        {
            if (_composition.Attributes[name] is not { } held) return false;
            held.CopyFrom(changed);
            _composition.NoteValueChangedInPlace();
            return true;
        }
    }

    /// <summary>
    /// An asset as an attribute (D252 sixteenth amendment, his words 2026-12-13:
    /// "palettes hold attributes only, assets added to palettes are first converted into
    /// attributes. Should be possible to do that automatically"; and, to the question
    /// whether the attribute holds a copy of the asset or a link to it, "1c": a COPY).
    /// <para>
    /// THE ATTRIBUTE an asset becomes: its Name is the asset's name; its Sememe is the
    /// symbol of the asset's kind (<see cref="SymbolOf"/>); it has one atom, of the same
    /// symbol, whose value is the asset — value type "Asset", <see cref="Atom.Value"/>
    /// the asset as text, <see cref="Atom.AssetName"/> and <see cref="Atom.AssetKind"/>
    /// saying which asset it was taken from; and no time shape. Example: the rhythm
    /// Habanera becomes the attribute Habanera, Sememe Rhythm, one atom Rhythm: Habanera.
    /// </para>
    /// <para>
    /// The copy is the asset as it stood when converted. Changing or deleting the asset
    /// afterwards does not reach it; converting the asset again offers to bring the
    /// attribute up to date (<see cref="PutInto"/>).
    /// </para>
    /// <para>
    /// KINDS (D252 seventeenth amendment, his words 2026-12-15: "Meters, cadences,
    /// melodies, rhythms, counterpoint agents, motifs, rows, ID fixie, Leitmotifs,
    /// tunings, and idioms should all be available as attributes. Their sememes
    /// correspond to their asset classes"): every asset class, each with the Sememe of
    /// its class. A kind is the name of its Asset Explorer lane (<c>AssetCategory</c>),
    /// or, for the rhythmic cells and the four folders of Musica Semina, a name of its
    /// own. CADENCES has a kind and a Sememe but nothing to convert: no cadence asset is
    /// stored anywhere yet (the explorer's Cadences lane stands empty). A further kind
    /// is a line in <see cref="SymbolOf"/>, <see cref="Write"/>, <see cref="Read"/> and
    /// <see cref="TryFind"/>, and needs a symbol in <see cref="ZySymbol"/>.
    /// </para>
    /// <para>
    /// The four folders of Musica Semina (Motifs, Rows, Idée Fixe, Leitmotifs) hold
    /// melodies and tone rows alike: the kind says the FOLDER the asset was filed in,
    /// and the copy says which of the two it is (<see cref="Read"/> tells them apart).
    /// </para>
    /// </summary>
    public static class AssetAttributes
    {
        /// <summary>The kind of a meter: the name of its <c>AssetCategory</c> lane.</summary>
        public const string MeterKind = "Meters";

        /// <summary>The kind of a cadence: the name of its lane, which holds nothing yet.</summary>
        public const string CadenceKind = "Cadences";

        /// <summary>The kind of a melody that is filed in no folder of Musica Semina.</summary>
        public const string MelodyKind = "Melodies";

        /// <summary>The kind of a rhythm: the name of its <c>AssetCategory</c> lane.</summary>
        public const string RhythmKind = "Rhythms";

        /// <summary>The kind of a rhythmic cell, which has no lane of its own.</summary>
        public const string RhythmicCellKind = "RhythmicCells";

        /// <summary>The kind of a counterpoint agent: the name of its lane.</summary>
        public const string CounterpointAgentKind = "CounterpointAgents";

        /// <summary>The kind of what is filed in Musica Semina's Motifs folder.</summary>
        public const string MotifKind = "Motifs";

        /// <summary>The kind of what is filed in Musica Semina's Rows folder, where a tone row lands when nothing else is said.</summary>
        public const string RowKind = "Rows";

        /// <summary>The kind of what is filed in Musica Semina's Idée Fixe folder.</summary>
        public const string IdeeFixeKind = "IdeeFixe";

        /// <summary>The kind of what is filed in Musica Semina's Leitmotifs folder.</summary>
        public const string LeitmotifKind = "Leitmotifs";

        /// <summary>The kind of a tuning: the name of its lane.</summary>
        public const string TuningKind = "Tunings";

        /// <summary>The kind of a recorded idiom: the name of its lane.</summary>
        public const string IdiomKind = "Idioms";

        /// <summary>The symbol an asset of this kind has as an attribute; Undefined for a kind that cannot be converted.</summary>
        public static ZySymbol SymbolOf(string? kind) => kind switch
        {
            MeterKind => ZySymbol.Meter,
            CadenceKind => ZySymbol.Cadence,
            MelodyKind => ZySymbol.Melody,
            RhythmKind => ZySymbol.Rhythm,
            RhythmicCellKind => ZySymbol.RhythmicCells,
            CounterpointAgentKind => ZySymbol.CounterpointAgent,
            MotifKind => ZySymbol.Motif,
            RowKind => ZySymbol.Row,
            IdeeFixeKind => ZySymbol.IdeeFixe,
            LeitmotifKind => ZySymbol.Leitmotif,
            TuningKind => ZySymbol.Tuning,
            IdiomKind => ZySymbol.Idiom,
            _ => ZySymbol.Undefined,
        };

        /// <summary>
        /// The kind of a melody or tone row by the Musica Semina folder it is filed in
        /// ("Motifs", "Rows", "Idée Fixe", "Leitmotifs"); null for any other folder.
        /// </summary>
        public static string? KindOfFolder(string? folder) => folder switch
        {
            SententiaeMusicae.Motifs => MotifKind,
            SententiaeMusicae.Rows => RowKind,
            SententiaeMusicae.IdeeFixe => IdeeFixeKind,
            SententiaeMusicae.Leitmotifs => LeitmotifKind,
            _ => null,
        };

        /// <summary>
        /// The kind of a saved melody, by where the Asset Explorer shows it: a melody
        /// the 12 Tone Studio wrote stands in Rows unless filed elsewhere in Musica
        /// Semina; any other melody filed in a folder of Musica Semina stands there; the
        /// rest are Melodies.
        /// </summary>
        public static string KindOf(MelodyAsset melody)
        {
            ArgumentNullException.ThrowIfNull(melody);
            bool isRow = string.Equals(melody.GeneratorProvenance, MelodyAsset.GeneratorTwelveToneRow, StringComparison.Ordinal);
            string? filed = KindOfFolder(AssetFolderRegistry.Instance.GetAssetFolder(SententiaeMusicae.CategoryKey, melody.ResourceNameId));
            return filed ?? (isRow ? RowKind : MelodyKind);
        }

        /// <summary>The kind of a tone row: the Musica Semina folder it is filed in, Rows when none.</summary>
        public static string KindOf(ToneRowResource row)
        {
            ArgumentNullException.ThrowIfNull(row);
            return KindOfFolder(AssetFolderRegistry.Instance.GetAssetFolder(SententiaeMusicae.CategoryKey, row.ResourceNameId))
                   ?? RowKind;
        }

        /// <summary>
        /// The name a meter has as an attribute: its signature, and its grouping when
        /// its label names one ("4/4", "5/4 2+3"), as the Asset Explorer shows it.
        /// </summary>
        public static string NameOf(ZyMeter meter)
        {
            ArgumentNullException.ThrowIfNull(meter);
            string signature = $"{meter.Signature.Numerator}/{meter.Signature.Denominator}";
            string? label = meter.Label;
            int underscore = label?.IndexOf('_') ?? -1;
            if (underscore < 0) return signature;
            string grouping = label![(underscore + 1)..];
            return grouping is "Standard" or "Compound" or "Irregular" || grouping.Length == 0
                ? signature
                : $"{signature} {grouping.Replace("plus", "+")}";
        }

        private static readonly JsonSerializerOptions OneLine = new()
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        /// <summary>
        /// The asset as text, as an atom carries it, or null for an asset of a kind that
        /// has no such text. <see cref="Read"/> gives it back. Each is the form its own
        /// store writes, on one line.
        /// </summary>
        public static string? Write(object? asset) => asset switch
        {
            RhythmAsset rhythm => RhythmAssetRegistry.WriteOne(rhythm),
            RhythmCell cell => RhythmCellText.Write(cell),
            ZyMeter meter => MeterRegistry.WriteOne(meter),
            MelodyAsset melody => JsonSerializer.Serialize(CompositionMapper.ToDto(melody), OneLine),
            ToneRowResource row => JsonSerializer.Serialize(CompositionMapper.ToDto(row), OneLine),
            TuningAsset tuning => JsonSerializer.Serialize(TuningAssetDto.From(tuning), OneLine),
            CounterpointStyleAgentDefinition agent => JsonSerializer.Serialize(CounterpointStyleAgentDto.FromDefinition(agent), OneLine),
            IdiomAsset idiom => IdiomAssetRegistry.WriteOne(idiom),
            _ => null,
        };

        /// <summary>The asset of this kind a text says, or null when it cannot be read.</summary>
        public static object? Read(string? kind, string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            try
            {
                return kind switch
                {
                    RhythmKind => RhythmAssetRegistry.ReadOne(text),
                    RhythmicCellKind => RhythmCellText.Read(text),
                    MeterKind => MeterRegistry.ReadOne(text),
                    MelodyKind => ReadMelody(text),
                    MotifKind or RowKind or IdeeFixeKind or LeitmotifKind => ReadMelodyOrRow(text),
                    TuningKind => JsonSerializer.Deserialize<TuningAssetDto>(text, OneLine)?.ToAsset(),
                    CounterpointAgentKind => JsonSerializer.Deserialize<CounterpointStyleAgentDto>(text, OneLine) is { } dto
                                             && !string.IsNullOrWhiteSpace(dto.Name) ? dto.ToDefinition() : null,
                    IdiomKind => IdiomAssetRegistry.ReadOne(text),
                    _ => null,
                };
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException or ArgumentException)
            {
                return null;
            }
        }

        private static MelodyAsset? ReadMelody(string text) =>
            JsonSerializer.Deserialize<MelodyAssetDto>(text, OneLine) is { } dto && !string.IsNullOrWhiteSpace(dto.ResourceNameId)
                ? CompositionMapper.FromDto(dto)
                : null;

        /// <summary>A copy taken from a folder of Musica Semina: a tone row's text carries its "Row", a melody's does not.</summary>
        private static object? ReadMelodyOrRow(string text)
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("Row", out _))
                return JsonSerializer.Deserialize<ToneRowResourceDto>(text, OneLine) is { } dto ? CompositionMapper.FromDto(dto) : null;
            return ReadMelody(text);
        }

        /// <summary>
        /// The asset of this kind and name as it stands now: a rhythm in the rhythm
        /// library, a cell in the program's own, a meter by the name it has as an
        /// attribute, a melody or tone row by its name in its store, a tuning, an agent or
        /// an idiom by its name in its library.
        /// </summary>
        public static object? TryFind(string? kind, string name) => kind switch
        {
            RhythmKind => RhythmAssetRegistry.Instance.Get(name),
            RhythmicCellKind => SystemRhythmCells.ByName(name),
            MeterKind => MeterRegistry.Instance.GetAllMeters().FirstOrDefault(m => string.Equals(NameOf(m), name, StringComparison.Ordinal)),
            MelodyKind or MotifKind or IdeeFixeKind or LeitmotifKind =>
                (object?)MelodyAssetManager.Instance.Get(name) ?? ToneRowAssetManager.Instance.Get(name),
            RowKind => (object?)ToneRowAssetManager.Instance.Get(name) ?? MelodyAssetManager.Instance.Get(name),
            TuningKind => TuningAssetRegistry.Instance.Get(name),
            CounterpointAgentKind => CounterpointAgentLibrary.Instance.All
                .FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.Ordinal)),
            IdiomKind => IdiomAssetRegistry.Instance.Get(name),
            _ => null,
        };

        /// <summary>The attribute this rhythm becomes; in no library yet.</summary>
        public static ZyAttribute Make(RhythmAsset rhythm) =>
            Make(RhythmKind, rhythm.ResourceNameId, rhythm);

        /// <summary>The attribute this rhythmic cell becomes; in no library yet.</summary>
        public static ZyAttribute Make(RhythmCell cell) =>
            Make(RhythmicCellKind, cell.Name, cell);

        /// <summary>The attribute this meter becomes; in no library yet.</summary>
        public static ZyAttribute Make(ZyMeter meter) =>
            Make(MeterKind, NameOf(meter), meter);

        /// <summary>The attribute this melody becomes, its Sememe by where it is filed (<see cref="KindOf(MelodyAsset)"/>); in no library yet.</summary>
        public static ZyAttribute Make(MelodyAsset melody) =>
            Make(KindOf(melody), melody.ResourceNameId, melody);

        /// <summary>The attribute this tone row becomes, its Sememe by where it is filed (<see cref="KindOf(ToneRowResource)"/>); in no library yet.</summary>
        public static ZyAttribute Make(ToneRowResource row) =>
            Make(KindOf(row), row.ResourceNameId, row);

        /// <summary>The attribute this tuning becomes; in no library yet.</summary>
        public static ZyAttribute Make(TuningAsset tuning) =>
            Make(TuningKind, tuning.ResourceNameId, tuning);

        /// <summary>The attribute this counterpoint agent becomes; in no library yet.</summary>
        public static ZyAttribute Make(CounterpointStyleAgentDefinition agent) =>
            Make(CounterpointAgentKind, agent.Name, agent);

        /// <summary>The attribute this recorded idiom becomes; in no library yet.</summary>
        public static ZyAttribute Make(IdiomAsset idiom) =>
            Make(IdiomKind, idiom.Name, idiom);

        /// <summary>The attribute an asset of this kind becomes; in no library yet.</summary>
        internal static ZyAttribute Make(string kind, string name, object asset)
        {
            var symbol = SymbolOf(kind);
            string? text = Write(asset);
            if (symbol == ZySymbol.Undefined || text is null)
                throw new ArgumentException($"An asset of the kind \"{kind}\" cannot be made into an attribute.", nameof(kind));

            return new ZyAttribute
            {
                Name = name,
                PrimarySymbol = symbol,
                TimeShape = BasicCurveShape.None,
                Atoms =
                {
                    new Atom
                    {
                        Symbol = symbol,
                        ValueType = "Asset",
                        Value = text,
                        AssetName = name,
                        AssetKind = kind,
                    },
                },
            };
        }

        /// <summary>
        /// The atom by which an attribute stands for an asset, or null: the attribute's
        /// Sememe is the symbol of an asset kind, and exactly one of its atoms holds an
        /// asset of that kind. An attribute with another Sememe that carries a rhythm in
        /// an atom (an Ostinato, say) does not stand for the rhythm.
        /// </summary>
        public static Atom? AssetAtomOf(ZyAttribute? attribute)
        {
            if (attribute is null || attribute.PrimarySymbol == ZySymbol.Undefined) return null;
            var atoms = attribute.Atoms
                .Where(a => a.ValueType == "Asset" && SymbolOf(a.AssetKind) == attribute.PrimarySymbol)
                .Take(2)
                .ToList();
            return atoms.Count == 1 ? atoms[0] : null;
        }

        /// <summary>The asset an attribute stands for, read from the copy it holds; null when it stands for none or the copy cannot be read.</summary>
        public static object? AssetOf(ZyAttribute? attribute) =>
            AssetAtomOf(attribute) is { } atom ? Read(atom.AssetKind, atom.Value) : null;

        /// <summary>
        /// Enters attributes made of assets (<see cref="Make(RhythmAsset)"/>) into a
        /// store, and returns the names they stand under there, in the order given:
        /// <list type="bullet">
        ///   <item>the name is free: the attribute goes in;</item>
        ///   <item>an attribute of that name stands for the same asset already: that one is
        ///   used, and nothing goes in. Where the asset has changed since the attribute took
        ///   its copy, <paramref name="mayUpdate"/> is asked once, with the names of all such
        ///   attributes; a yes puts the asset as it stands now into each, whose other content
        ///   is left as it is;</item>
        ///   <item>the name belongs to an attribute that stands for something else: the next
        ///   free name is taken ("Habanera 2"), with the same three answers for it.</item>
        /// </list>
        /// </summary>
        public static IReadOnlyList<string> PutInto(
            IAttributeStore store, IReadOnlyList<ZyAttribute> made, Func<IReadOnlyList<string>, bool> mayUpdate)
        {
            ArgumentNullException.ThrowIfNull(store);
            ArgumentNullException.ThrowIfNull(made);
            ArgumentNullException.ThrowIfNull(mayUpdate);

            var names = new List<string>(made.Count);
            var fresh = new List<ZyAttribute>();
            var changed = new List<(ZyAttribute Held, string Text)>();

            foreach (var attribute in made)
            {
                var asset = AssetAtomOf(attribute)
                    ?? throw new ArgumentException($"\"{attribute.Name}\" does not stand for an asset.", nameof(made));

                for (int number = 1; ; number++)
                {
                    string name = number == 1 ? attribute.Name : $"{attribute.Name} {number}";
                    var held = store.Get(name) ?? fresh.Find(a => SameName(a.Name, name));
                    if (held is null)
                    {
                        var entered = attribute.Clone();
                        entered.Name = name;
                        fresh.Add(entered);
                        names.Add(name);
                        break;
                    }

                    if (AssetAtomOf(held) is not { } heldAsset
                        || heldAsset.AssetKind != asset.AssetKind
                        || !string.Equals(heldAsset.AssetName, asset.AssetName, StringComparison.Ordinal))
                        continue;

                    if (!SameAsset(asset.AssetKind, heldAsset.Value, asset.Value))
                        changed.Add((held, asset.Value!));
                    names.Add(held.Name);
                    break;
                }
            }

            if (fresh.Count > 0)
            {
                int entered = store.AddAll(fresh);
                TraceLogger.LogInspectorEvent("Attributes",
                    $"Made {entered} attribute(s) of assets: {string.Join(", ", fresh.Select(a => a.Name))}.");
            }

            if (changed.Count > 0 && mayUpdate(changed.Select(c => c.Held.Name).ToList()))
            {
                foreach (var (held, text) in changed)
                {
                    var updated = held.Clone();
                    AssetAtomOf(updated)!.Value = text;
                    store.TryApplyChanges(held.Name, updated);
                }
                TraceLogger.LogInspectorEvent("Attributes",
                    $"Brought {changed.Count} attribute(s) up to date with their assets: " +
                    $"{string.Join(", ", changed.Select(c => c.Held.Name))}.");
            }

            return names;
        }

        private static bool SameName(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Whether two texts of one kind say the same asset. A rhythm's date of creation
        /// is not looked at: saving a rhythm again without a change gives it a new one.
        /// </summary>
        private static bool SameAsset(string? kind, string? a, string? b)
        {
            if (string.Equals(a, b, StringComparison.Ordinal)) return true;
            if (Read(kind, a) is not { } first || Read(kind, b) is not { } second) return false;
            return string.Equals(WithoutDate(first), WithoutDate(second), StringComparison.Ordinal);
        }

        private static string? WithoutDate(object asset) => asset switch
        {
            RhythmAsset rhythm => Write(rhythm with { CreatedUtc = null }),
            TuningAsset tuning => Write(tuning with { CreatedUtc = null }),
            IdiomAsset idiom => IdiomAssetRegistry.ContentText(idiom),
            _ => Write(asset),
        };
    }
}
