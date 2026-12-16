using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Palettes;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Services.Palettes
{
    /// <summary>
    /// One entry that could become a palette button: its row text, the attribute the
    /// button would stand for, and the reference to that attribute when it exists
    /// already. <paramref name="Reference"/> is null for an ASSET: its attribute is the
    /// one it would become (<see cref="AssetAttributes"/>), which is stored in no library
    /// until the entry is put on a palette.
    /// </summary>
    public sealed record PaletteCandidate(string Display, ZyAttribute Attribute, PaletteReference? Reference = null);

    /// <summary>
    /// One TYPE of palette candidate — the unit the creation studio's type drop list
    /// segments by (his order 2026-08-28: "We will ultimately have many hundreds of
    /// assets and attributes for palette candidates, so a single list will not do").
    /// A type carries its key, the name shown in the drop list, and the way to
    /// enumerate what it holds.
    /// </summary>
    public sealed class PaletteCandidateType
    {
        /// <summary>The key the type is found under (<see cref="PaletteCandidateCatalog.ByKey"/>).</summary>
        public required string Key { get; init; }

        /// <summary>The name shown in the studio's type drop list.</summary>
        public required string DisplayName { get; init; }

        /// <summary>
        /// What this type holds, given the open composition (null when none is open —
        /// a type that lives in a composition then holds nothing).
        /// </summary>
        public required Func<Composition?, IReadOnlyList<PaletteCandidate>> Enumerate { get; init; }

        public override string ToString() => DisplayName;
    }

    /// <summary>
    /// What can be put on a palette, by type. The creation studio shows one type at a
    /// time, chosen from its drop list.
    /// <para>
    /// A palette holds attributes only (D252 sixteenth amendment). Library Attribute
    /// lists the attributes there are, and with them every asset of every asset class,
    /// as the attribute it is (D252 eighteenth amendment): its Sememe is its class
    /// (Meter, Melody, Rhythm ...), and it is stored in a library when it is put on a
    /// palette. Rhythmic Cell and Rhythm list those assets alone.
    /// </para>
    /// <para>
    /// Adding an asset class is adding its kind to <see cref="AssetAttributes"/> and its
    /// assets to <see cref="Assets"/>. Its buttons show the attribute's name unless
    /// <c>PaletteButtonVisuals</c> has a drawing for the kind.
    /// </para>
    /// </summary>
    public static class PaletteCandidateCatalog
    {
        /// <summary>
        /// The rhythmic cells (<see cref="SystemRhythmCells"/>). Cells are compiled and
        /// ship with the program; they are not an AssetCategory member and have no store
        /// of their own (ISS-181 holds the authoring question).
        /// </summary>
        public const string RhythmicCellsKey = AssetAttributes.RhythmicCellKind;

        /// <summary>The asset category name the Rhythms lane's assets carry.</summary>
        public const string RhythmAssetsKey = AssetAttributes.RhythmKind;

        /// <summary>The key an attribute type is listed under in the drop list.</summary>
        public const string AttributesKey = "Attribute";

        /// <summary>
        /// The types, in the order the drop list shows them: Library Attribute first
        /// (his order 2026-08-28, D258; the studio puts its New Attribute entry right
        /// under it and opens on it, D258 twelfth amendment), then Rhythmic Cell and
        /// Rhythm, as before 2026-12-15. The other asset classes have no entry of their
        /// own: their assets stand in Library Attribute (D252 eighteenth amendment).
        /// </summary>
        public static IReadOnlyList<PaletteCandidateType> Types { get; } = new List<PaletteCandidateType>
        {
            new()
            {
                Key = AttributesKey,
                DisplayName = "Library Attribute",
                Enumerate = Library,
            },
            new()
            {
                Key = RhythmicCellsKey,
                DisplayName = "Rhythmic Cell",
                Enumerate = _ => SystemRhythmCells.All
                    .OrderBy(cell => cell.Name, StringComparer.Ordinal)
                    .Select(cell => new PaletteCandidate(
                        $"{cell.Name} — {cell.DescribeLengths()}",
                        AssetAttributes.Make(cell)))
                    .ToList(),
            },
            new()
            {
                Key = RhythmAssetsKey,
                DisplayName = "Rhythm",
                Enumerate = _ => Rhythms().ToList(),
            },
        };

        /// <summary>
        /// The library of attributes, as the studio lists it under Library Attribute, in
        /// the order of every attribute list (D538): by the attribute's own symbol and
        /// that symbol's group, then by name.
        /// <list type="bullet">
        ///   <item>the system attribute library's attributes (the interim flat list of
        ///   D260 — the real library is ISS-107's question), each a System reference;</item>
        ///   <item>the open composition's own attributes, each a Local reference;</item>
        ///   <item>every asset of every class, as the attribute it would become, with no
        ///   reference (D252 eighteenth amendment): it is stored where the System / Local
        ///   button points when it is put on a palette. An asset the system attribute
        ///   library holds an attribute of already is not listed again: that attribute
        ///   stands for it.</item>
        /// </list>
        /// The palette's own scope rule polices which of them it may hold.
        /// </summary>
        public static IReadOnlyList<PaletteCandidate> Library(Composition? composition)
        {
            var systemAttributes = SystemAttributeLibrary.Instance.GetAll();
            var system = systemAttributes
                .Select(a => new PaletteCandidate(a.DisplayName, a,
                    new PaletteReference { Scope = PaletteScope.System, TargetId = a.Name }));

            var local = composition is null
                ? Enumerable.Empty<PaletteCandidate>()
                : composition.Attributes.Select(a => new PaletteCandidate(a.DisplayName, a,
                    new PaletteReference { Scope = PaletteScope.Local, TargetId = a.Name }));

            var heldAlready = systemAttributes
                .Select(AssetAttributes.AssetAtomOf)
                .Where(atom => atom is not null)
                .Select(atom => (atom!.AssetKind, atom.AssetName))
                .ToHashSet();
            var assets = AssetsInTheLibrary()
                .Where(a => !heldAlready.Contains((AssetAttributes.AssetAtomOf(a.Attribute)?.AssetKind,
                                                   AssetAttributes.AssetAtomOf(a.Attribute)?.AssetName)))
                .Select(a => a with { Display = a.Attribute.DisplayName });

            // OrderBy is stable: a System attribute, a Local one and an asset of one name
            // keep that order, as the three lists are joined.
            return system.Concat(local).Concat(assets)
                .OrderBy(c => c.Attribute, AttributeClassification.ListOrder)
                .ToList();
        }

        /// <summary>
        /// Every asset of every class, each as the attribute it would become, with no
        /// reference: meters, melodies, rhythms, rhythmic cells, counterpoint agents,
        /// motifs, rows, idées fixes, leitmotifs, tunings and idioms (his list of
        /// 2026-12-15; D252 seventeenth amendment). Cadences has none: no cadence asset
        /// is stored yet.
        /// </summary>
        public static IEnumerable<PaletteCandidate> Assets()
        {
            // The meters the Asset Explorer lists: those with an accent map.
            var meters = MeterRegistry.Instance.GetAllMeters()
                .Where(m => m.BeatMap.AccentsBySubdivision.Count > 0)
                .OrderBy(m => m.Signature.Numerator)
                .ThenBy(m => m.Signature.Denominator)
                .ThenBy(m => m.Label ?? string.Empty, StringComparer.Ordinal)
                .Select(m => new PaletteCandidate(AssetAttributes.NameOf(m), AssetAttributes.Make(m)));

            var cells = SystemRhythmCells.All
                .OrderBy(cell => cell.Name, StringComparer.Ordinal)
                .Select(cell => new PaletteCandidate(cell.Name, AssetAttributes.Make(cell)));

            var agents = Generators.Counterpoint.CounterpointAgentLibrary.Instance.All
                .Where(a => !string.IsNullOrWhiteSpace(a.Name))
                .OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
                .Select(a => new PaletteCandidate(a.Name, AssetAttributes.Make(a)));

            var tunings = TuningAssetRegistry.Instance.GetAll()
                .OrderBy(t => t.ResourceNameId, StringComparer.CurrentCultureIgnoreCase)
                .Select(t => new PaletteCandidate(t.ResourceNameId, AssetAttributes.Make(t)));

            var idioms = IdiomAssetRegistry.Instance.GetAll()
                .OrderBy(i => i.Name, StringComparer.Ordinal)
                .Select(i => new PaletteCandidate(i.Name, AssetAttributes.Make(i)));

            return meters
                .Concat(MusicaSemina())
                .Concat(Rhythms())
                .Concat(cells)
                .Concat(agents)
                .Concat(tunings)
                .Concat(idioms);
        }

        /// <summary>The rhythms of the Rhythms store, by name.</summary>
        private static IEnumerable<PaletteCandidate> Rhythms() =>
            RhythmAssetRegistry.Instance.GetAll()
                .OrderBy(r => r.ResourceNameId, StringComparer.Ordinal)
                .Select(r => new PaletteCandidate(r.ResourceNameId, AssetAttributes.Make(r)));

        /// <summary>
        /// The melodies and tone rows of Musica Semina, each under its kind
        /// (<see cref="AssetAttributes.KindOf(Models.Resources.Melodies.MelodyAsset)"/>):
        /// a melody filed in no folder is a Melody, one filed in Motifs, Rows, Idée Fixe
        /// or Leitmotifs takes that folder's kind, and a tone row filed nowhere is a Row.
        /// </summary>
        private static IEnumerable<PaletteCandidate> MusicaSemina()
        {
            var melodies = MelodyAssetManager.Instance.GetAll()
                .Select(m => new PaletteCandidate(m.ResourceNameId, AssetAttributes.Make(m)));
            var rows = ToneRowAssetManager.Instance.GetAll()
                .Select(r => new PaletteCandidate(r.ResourceNameId, AssetAttributes.Make(r)));
            return melodies.Concat(rows);
        }

        /// <summary>
        /// The assets Library Attribute lists: the user's own (<see cref="Assets"/>), a
        /// test's stand-in while one is in use, and none while the system attribute
        /// library is a test's stand-in and no assets were given with it.
        /// </summary>
        private static IEnumerable<PaletteCandidate> AssetsInTheLibrary()
        {
            var standIn = _assetStandIn;
            if (standIn is not null) return standIn;
            return SystemAttributeLibrary.Instance.IsStandIn ? Enumerable.Empty<PaletteCandidate>() : Assets();
        }

        private static IReadOnlyList<PaletteCandidate>? _assetStandIn;

        /// <summary>
        /// For the tests: these attributes, made of assets, stand in Library Attribute for
        /// the user's own assets until the returned object is disposed.
        /// </summary>
        internal static IDisposable UseAssetStandIn(params ZyAttribute[] assets)
        {
            var own = _assetStandIn;
            _assetStandIn = assets.Select(a => new PaletteCandidate(a.DisplayName, a)).ToList();
            return new AssetStandIn(own);
        }

        private sealed class AssetStandIn : IDisposable
        {
            private readonly IReadOnlyList<PaletteCandidate>? _own;
            public AssetStandIn(IReadOnlyList<PaletteCandidate>? own) => _own = own;
            public void Dispose() => _assetStandIn = _own;
        }

        /// <summary>The type standing under this key, or null.</summary>
        public static PaletteCandidateType? ByKey(string key) =>
            Types.FirstOrDefault(t => string.Equals(t.Key, key, StringComparison.Ordinal));
    }
}
