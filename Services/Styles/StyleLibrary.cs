using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Services.Styles
{
    // ─────────────────────────────────────────────────────────────────────────
    // THE STYLE LIBRARY (ruling C155 and its amendments, 2026-11-24).
    //
    // His model: "A set of style parameters can only belong to one kind of
    // idiom, but an idiom can have or be used by many styles. So style data
    // must live in a style library, each style keyed by the kind of idiom it
    // requires", and the key is the idiom plus monophony or polyphony (of four
    // kinds: monophonic, polyphonic, homophonic, chordal).
    //
    // "The values are not locked. The ones that are shipped are the default
    // values, so we need a 'Restore Defaults'." So the library holds, for each
    // style, the values the program ships (they stay in the code: the settings
    // presets, the profile blocks, a writing technique's settings) and beside
    // them ONLY THE VALUES HE CHANGED, kept in one file on this computer. Every
    // value he has not changed is read from the shipped values, so a style
    // fitted again to its corpus reaches every value he left alone. Restore
    // Defaults removes his changes of one style.
    //
    // The composing code reads a style through StyleSettingsPresets.For and a
    // writing technique's settings through their own For; both ask this library
    // for the values in force. With no change of his the shipped object itself
    // is returned, so a copy that holds no changes composes exactly as before.
    //
    // A process reads his file only after LoadFrom is called (the program does
    // so at its start). The test run never calls it: tests and probes compose
    // on the shipped values.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>The second part of a style's key: how many lines the style writes
    /// and how they stand to one another. His four kinds (2026-11-24).</summary>
    public enum StyleVoiceKind
    {
        /// <summary>One line: chant.</summary>
        Monophony,
        /// <summary>Several independent voices.</summary>
        Polyphony,
        /// <summary>A leading voice with accompaniment.</summary>
        Homophony,
        /// <summary>All the voices moving together in one rhythm.</summary>
        Chordal,
    }

    /// <summary>
    /// One line of the library's index. A style stands under its idiom and its
    /// kind. <paramref name="HeldBy"/> names the entry a style is reached through
    /// (Palestrina through Late Renaissance polyphony; D546: such a style is a
    /// style in its own right). <paramref name="HoldsStyles"/> marks an entry that
    /// only holds other styles and has no settings of its own.
    /// <paramref name="HasSettings"/> is false for such an entry and for a style
    /// that has none yet (Byrd). <paramref name="SameSettingsAs"/> names
    /// the style whose one set of settings this entry reads (Roman school reads
    /// Palestrina's). <paramref name="StartsFrom"/> names the style whose values
    /// this one's began as copies of (Lassus from Palestrina's; C155 tenth
    /// amendment): a value still the same as shipped in both follows that style,
    /// his change of it there included, until it is given a value of its own.
    /// <paramref name="ReadForVoices"/> is the number of voices for which this style is read in
    /// the place of the one it started from (Palestrina, five voices; ruling C209 first
    /// amendment). Such a style is picked nowhere: a piece in the style it started from reads it
    /// when it has that many voices. Null for every other style.
    /// </summary>
    public sealed record StyleLibraryEntry(
        string Name, string Idiom, StyleVoiceKind Kind,
        string? HeldBy = null, bool HoldsStyles = false, bool HasSettings = true,
        string? School = null, string? SameSettingsAs = null, string? StartsFrom = null,
        int? ReadForVoices = null);

    /// <summary>One value of a style as the library holds it: the value shipped
    /// with the program and the value in force (his, where he changed it). For a
    /// value that follows another style (<see cref="StyleLibraryEntry.StartsFrom"/>)
    /// the first of the two is the value in force in that style.</summary>
    public sealed record StyleLibraryValue(
        string Path, StyleValueKind Kind, object Shipped, object Current, IReadOnlyList<string>? Choices)
    {
        /// <summary>True where he changed the value.</summary>
        public bool Changed => !Equals(Shipped, Current);
    }

    /// <summary>What <see cref="StyleLibrary.Changed"/> tells: for a shipped
    /// preset, the preset that was in force before the change.</summary>
    public sealed class StyleLibraryChangedEventArgs : EventArgs
    {
        public StyleLibraryChangedEventArgs(Func<StyleSettingsPreset, StyleSettingsPreset> presetBefore) =>
            PresetBefore = presetBefore;

        /// <summary>The preset in force before the change, for a shipped preset.</summary>
        public Func<StyleSettingsPreset, StyleSettingsPreset> PresetBefore { get; }
    }

    /// <summary>The style library: the index of the styles defined, each style's
    /// values, his changes and the file that keeps them.</summary>
    public sealed class StyleLibrary
    {
        /// <summary>The library every part of the program reads. It holds the
        /// shipped values only until <see cref="LoadFrom"/> is called.</summary>
        public static StyleLibrary Current { get; } = new();

        public const string DiatonicModality = "Diatonic Modality";
        public const string Palestrina = StyleSettingsPresets.Palestrina;
        public const string PalestrinaFiveVoices = StyleSettingsPresets.PalestrinaFiveVoices;
        public const string PalestrinaSixVoices = StyleSettingsPresets.PalestrinaSixVoices;
        public const string Byrd = "Byrd";
        public const string Lassus = StyleSettingsPresets.Lassus;
        public const string Gesualdo = StyleSettingsPresets.Gesualdo;

        /// <summary>The first name of the path of a value that belongs to the
        /// writing technique ByLengthPitchTogether (C154), and the name that
        /// stands for all its modes together.</summary>
        public const string TechniquePrefix = "ByLengthPitchTogether";
        public const string AllModes = "AllModes";

        private const string MethodPath = nameof(StyleSettingsPreset.DissonanceMethodId);
        private const string TablePath = nameof(StyleSettingsPreset.IntervalTableId);
        private const string RefusedPath = nameof(StyleSettingsPreset.RefusedDevices);

        /// <summary>The file that keeps his changes, at its usual place.</summary>
        public static string DefaultFilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zylafaun", "StyleLibrary", "StyleLibrary.json");

        // The user's own figures (ruling C204 twenty-second amendment, 2026-12-30): one list for every
        // style (EnteredFigureLibrary), and in each style two weights for each figure, 0 as shipped.
        // The program ships no figure, so the rows of these two tables follow the list: they stand
        // after the shipped values, one for each figure, by its name.
        private const string EnteredPrefix = TechniquePrefix + "/" + AllModes + "/";
        internal const string OrnamentWeightPath = EnteredPrefix + nameof(ByLengthPitchTogetherWritingSettings.EnteredOrnamentWeights) + "/";
        internal const string VoiceToVoiceWeightPath = EnteredPrefix + nameof(ByLengthPitchTogetherWritingSettings.EnteredVoiceToVoiceWeights) + "/";

        private readonly EnteredFigureLibrary _figures;

        public StyleLibrary() : this(EnteredFigureLibrary.Current) { }

        /// <summary>A library beside another list of figures, for the tests.</summary>
        internal StyleLibrary(EnteredFigureLibrary figures)
        {
            _figures = figures;
            _figures.Changed += (_, change) => FollowTheFigures(change);
        }

        /// <summary>The list of the user's own figures whose weights this library holds.</summary>
        public EnteredFigureLibrary Figures => _figures;

        private static bool IsFigureWeight(string path) =>
            path.StartsWith(OrnamentWeightPath, StringComparison.Ordinal) || path.StartsWith(VoiceToVoiceWeightPath, StringComparison.Ordinal);

        /// <summary>A value of the user's own figures: a weight of one, or how many are written.</summary>
        internal static bool IsOfEnteredFigures(string path) => IsFigureWeight(path)
            || path == EnteredPrefix + nameof(ByLengthPitchTogetherWritingSettings.EnteredOrnamentsPerHundredCrotchets)
            || path == EnteredPrefix + nameof(ByLengthPitchTogetherWritingSettings.EnteredVoiceToVoicePassagesPerHundredCrotchets);

        /// <summary>The weights of the figures of the list, all 0: the user raises them. A figure too long for an ornament has no weight as one.</summary>
        private IEnumerable<StyleValue> FigureWeights() =>
            _figures.InForce.Where(f => f.CanBeAnOrnament).Select(f => new StyleValue(OrnamentWeightPath + f.Name, StyleValueKind.Number, 0.0))
                .Concat(_figures.InForce.Select(f => new StyleValue(VoiceToVoiceWeightPath + f.Name, StyleValueKind.Number, 0.0)));

        /// <summary>The list has changed: a renamed figure keeps its weights in every style, a deleted one's are taken out, and one that has become
        /// too long for an ornament loses its weight as one.</summary>
        private void FollowTheFigures(EnteredFiguresChangedEventArgs change)
        {
            Snapshot before;
            lock (_gate)
            {
                before = _snapshot;
                if (change.NameBefore is { } name)
                {
                    string? Now(string path)
                    {
                        if (path == VoiceToVoiceWeightPath + name) return change.Now is { } now ? VoiceToVoiceWeightPath + now.Name : null;
                        if (path == OrnamentWeightPath + name) return change.Now is { CanBeAnOrnament: true } now ? OrnamentWeightPath + now.Name : null;
                        return path;
                    }
                    var changes = new Dictionary<string, IReadOnlyDictionary<string, object>>(StringComparer.Ordinal);
                    foreach (var (style, held) in _snapshot.Changes)
                    {
                        var kept = held.Where(c => Now(c.Key) is not null).ToDictionary(c => Now(c.Key)!, c => c.Value, StringComparer.Ordinal);
                        if (kept.Count > 0) changes[style] = kept;
                    }
                    _snapshot = new Snapshot { Changes = changes };
                    Save();
                }
            }
            RaiseChanged(before);
        }

        /// <summary>The technique's settings with one value of a path changed. A figure's weight is put into its table, which the program ships empty.</summary>
        private static object WithValue(object settings, string path, object value)
        {
            string rest = SplitTechniquePath(path).Remainder;
            if (!IsFigureWeight(path)) return StyleValueTree.With(settings, rest, value);
            var held = (ByLengthPitchTogetherWritingSettings)settings;
            string name = rest[(rest.IndexOf(StyleValueTree.Separator) + 1)..];
            Dictionary<string, double> With(IReadOnlyDictionary<string, double> weights) => new(weights, StringComparer.Ordinal) { [name] = (double)value };
            return path.StartsWith(OrnamentWeightPath, StringComparison.Ordinal)
                ? held with { EnteredOrnamentWeights = With(held.EnteredOrnamentWeights) }
                : held with { EnteredVoiceToVoiceWeights = With(held.EnteredVoiceToVoiceWeights) };
        }

        private sealed class Snapshot
        {
            public IReadOnlyDictionary<string, IReadOnlyDictionary<string, object>> Changes { get; init; }
                = new Dictionary<string, IReadOnlyDictionary<string, object>>(StringComparer.Ordinal);
            public ConcurrentDictionary<StyleSettingsPreset, StyleSettingsPreset> Presets { get; }
                = new(ReferenceEqualityComparer.Instance);
            public ConcurrentDictionary<(string Style, string Mode), ByLengthPitchTogetherWritingSettings> Technique { get; }
                = new();
        }

        private readonly object _gate = new();
        private volatile Snapshot _snapshot = new();

        // D583 seventh amendment (2026-12-25, his "Stored values should be used"): the values a
        // generated piece holds, in force for whatever is composed inside a scope opened by
        // ComposeWithStoredValues, in the place of the library's own. It follows the work to
        // the threads the composing code starts, and is seen by no other work.
        private readonly System.Threading.AsyncLocal<Snapshot?> _asStored = new();

        /// <summary>The values in force for the composing code: those of a piece's stored
        /// generator inside such a scope, otherwise the library's.</summary>
        private Snapshot InForce => _asStored.Value ?? _snapshot;

        /// <summary>True while values stored with a piece stand in force in the place of the library's.</summary>
        public bool ComposingWithStoredValues => _asStored.Value is not null;

        /// <summary>A value as the text a generated piece keeps it by, and
        /// <see cref="ComposeWithStoredValues"/> reads it from.</summary>
        public static string TextOf(object? value) => value switch
        {
            double number => number.ToString("R", CultureInfo.InvariantCulture),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty,
        };

        /// <summary>
        /// Every value of that style as it stands in force, by its path: the library's, or
        /// inside a scope of stored values those. Kept with a generated piece (D583 seventh
        /// amendment), so that the style can be put in force again as it was.
        /// </summary>
        public IReadOnlyList<(string Path, object Value)> ValuesInForce(string? styleName)
        {
            string? owner = SettingsOwnerOf(styleName);
            if (owner is null) return Array.Empty<(string, object)>();
            var changes = ChangesInForce(InForce, owner);
            // Of the user's own figures the piece names those it was composed with, not the whole list.
            return ShippedValues(owner).Select(v => (v.Path, Value: changes.TryGetValue(v.Path, out var his) ? his : v.Value))
                .Where(v => !IsFigureWeight(v.Path) || v.Value is > 0.0).ToList();
        }

        /// <summary>The user's own figures that style gives a weight above 0, as an ornament or taken up from voice to voice.</summary>
        public IReadOnlyList<Generators.Counterpoint.Figures.EnteredFigure> FiguresUsedBy(string? styleName)
        {
            var named = ValuesInForce(styleName).Select(v => v.Path).Where(IsFigureWeight).Select(p => p[(p.LastIndexOf(StyleValueTree.Separator) + 1)..])
                .ToHashSet(StringComparer.Ordinal);
            return _figures.InForce.Where(f => named.Contains(f.Name)).ToList();
        }

        /// <summary>
        /// D583 seventh amendment: puts the values a generated piece holds for its style in
        /// force for what is composed until the scope is disposed, in the place of the
        /// library's values of the day; the library and its file are not changed, and work
        /// outside the scope reads the library as before. <paramref name="stored"/> names
        /// values by the Style Library's paths, each as <see cref="TextOf"/> wrote it. A value
        /// the piece does not name stands as the program ships it. <paramref name="notRead"/>
        /// counts the stored values this program cannot put in force (a name it no longer
        /// holds, a value it refuses); they are passed over.
        /// </summary>
        public IDisposable ComposeWithStoredValues(string? styleName, IEnumerable<KeyValuePair<string, string>> stored, out int notRead)
        {
            notRead = 0;
            var before = _asStored.Value;
            string? owner = SettingsOwnerOf(styleName);
            var own = new Dictionary<string, object>(StringComparer.Ordinal);
            if (owner is not null)
            {
                var shipped = ShippedValues(owner).ToDictionary(v => v.Path, v => v.Value, StringComparer.Ordinal);
                foreach (var (path, text) in stored)
                {
                    if (!shipped.TryGetValue(path, out var ships)) { notRead++; continue; }
                    if (TextOf(ships) == text) continue;
                    lock (_gate)
                    {
                        if (Read(owner, path, text, out object read, out _) is null) own[path] = read;
                        else notRead++;
                    }
                }
            }
            var changes = new Dictionary<string, IReadOnlyDictionary<string, object>>(StringComparer.Ordinal);
            if (owner is not null && own.Count > 0) changes[owner] = own;
            _asStored.Value = new Snapshot { Changes = changes };
            return new StoredValuesScope(this, before);
        }

        private sealed class StoredValuesScope : IDisposable
        {
            private readonly StyleLibrary _library;
            private readonly Snapshot? _before;
            private bool _done;
            public StoredValuesScope(StyleLibrary library, Snapshot? before) { _library = library; _before = before; }
            public void Dispose()
            {
                if (_done) return;
                _done = true;
                _library._asStored.Value = _before;
            }
        }
        private readonly Dictionary<string, IReadOnlyList<StyleValue>> _shipped = new(StringComparer.Ordinal);
        private IReadOnlyList<StyleLibraryEntry>? _index;
        private string? _filePath;
        private bool _mayWrite;
        private List<JsonObject> _unread = new();

        /// <summary>Raised after his changes of any style have changed. The
        /// argument gives the preset that was in force before, so that a window
        /// holding a style's values can tell which of them it had from the style.</summary>
        public event EventHandler<StyleLibraryChangedEventArgs>? Changed;

        private void RaiseChanged(Snapshot before) =>
            Changed?.Invoke(this, new StyleLibraryChangedEventArgs(shipped => EffectiveIn(before, shipped)));

        // ── The index ────────────────────────────────────────────────────────────

        /// <summary>The styles defined, in the order of their periods, each under
        /// its idiom and kind; a style reached through another follows it.</summary>
        public IReadOnlyList<StyleLibraryEntry> Index
        {
            get
            {
                lock (_gate) return _index ??= BuildIndex();
            }
        }

        private static IReadOnlyList<StyleLibraryEntry> BuildIndex()
        {
            var entries = new List<StyleLibraryEntry>();
            foreach (string label in StyleSettingsPresets.PresetLabels)
            {
                if (label == StyleSettingsPresets.RomanSchool)
                {
                    // The collection Late Renaissance polyphony (D546; D599 second and third
                    // amendments): a name to find its styles by, with no settings of its own.
                    // Each style in it stands for itself. Lassus has settings of his own, begun
                    // as copies of Palestrina's and fitted to him in part (C155 tenth
                    // amendment). Byrd has none yet.
                    const string collection = StyleSettingsPresets.LateRenaissancePolyphony;
                    entries.Add(new(collection, DiatonicModality, StyleVoiceKind.Polyphony, HoldsStyles: true, HasSettings: false));
                    entries.Add(new(Palestrina, DiatonicModality, StyleVoiceKind.Polyphony, HeldBy: collection, School: "Roman school"));
                    // His pieces for five and for six voices (ruling C209 first amendment): read
                    // by the number of voices, so held by no entry of the lists styles are
                    // picked from. A value not fitted to them is the one in force in Palestrina.
                    entries.Add(new(PalestrinaFiveVoices, DiatonicModality, StyleVoiceKind.Polyphony, StartsFrom: Palestrina, ReadForVoices: 5));
                    entries.Add(new(PalestrinaSixVoices, DiatonicModality, StyleVoiceKind.Polyphony, StartsFrom: Palestrina, ReadForVoices: 6));
                    entries.Add(new(Byrd, DiatonicModality, StyleVoiceKind.Polyphony, HeldBy: collection, HasSettings: false, School: "English school"));
                    entries.Add(new(Lassus, DiatonicModality, StyleVoiceKind.Polyphony, HeldBy: collection, School: "Franco-Flemish school", StartsFrom: Palestrina));
                    // Gesualdo (ruling C204, 2026-12-24): settings of his own, begun as
                    // copies of Lassus's, the nearer of the two by measurement.
                    entries.Add(new(Gesualdo, DiatonicModality, StyleVoiceKind.Polyphony, HeldBy: collection, School: "Neapolitan school", StartsFrom: Lassus));

                    // One set of settings, two entries (the one-source rule of the presets).
                    entries.Add(new(label, DiatonicModality, StyleVoiceKind.Polyphony, SameSettingsAs: Palestrina));
                }
                else
                {
                    entries.Add(new(label, DiatonicModality, StyleVoiceKind.Polyphony));
                }
            }
            return entries;
        }

        /// <summary>The entry of that name; null when the library holds none.</summary>
        public StyleLibraryEntry? Entry(string? styleName) =>
            styleName is null ? null : Index.FirstOrDefault(e => e.Name == styleName);

        /// <summary>
        /// The style whose settings the entry of that name reads: itself; for an
        /// entry that reads another's settings, that style (Roman school reads
        /// Palestrina's). Null for a name the library does not hold, for a style that
        /// has no settings yet, and for the name of a collection of styles, which is no
        /// style (D599 third amendment).
        /// </summary>
        public string? SettingsOwnerOf(string? styleName)
        {
            var entry = Entry(styleName);
            if (entry is null) return null;
            if (entry.SameSettingsAs is not null) return entry.SameSettingsAs;
            return entry.HasSettings ? entry.Name : null;
        }

        /// <summary>
        /// The style whose values a piece of <paramref name="voices"/> voices in that style reads
        /// (ruling C209 first amendment): "Palestrina, five voices" for a piece of five voices in
        /// the style Palestrina or in Roman school, which reads Palestrina's values. The name
        /// itself where the library has no style for that number of voices.
        /// </summary>
        public string? NameForVoices(string? styleName, int voices)
        {
            string? owner = SettingsOwnerOf(styleName);
            return owner is null ? styleName
                : Index.FirstOrDefault(e => e.ReadForVoices == voices && e.StartsFrom == owner)?.Name ?? styleName;
        }

        private static StyleSettingsPreset ShippedPresetOf(string owner) =>
            StyleSettingsPresets.ShippedFor(owner)
            ?? throw new InvalidOperationException($"No settings are shipped for the style \"{owner}\".");

        // ── A style's values ─────────────────────────────────────────────────────

        /// <summary>Members of the data that are not a style's values: the style's
        /// own name, and two fields of the last close that a composer sets while it
        /// writes.</summary>
        private static bool NotAStyleValue(PropertyInfo property) =>
            (property.DeclaringType == typeof(StyleSettingsPreset) && property.Name == nameof(StyleSettingsPreset.StyleLabel))
            || (property.DeclaringType == typeof(Generators.Counterpoint.Cadences.LastBassWays)
                && property.Name is nameof(Generators.Counterpoint.Cadences.LastBassWays.WayOrder)
                    or nameof(Generators.Counterpoint.Cadences.LastBassWays.ThirdKept));

        /// <summary>
        /// The preset with the tables it leaves unstated written out. A cadence
        /// profile that names no last-bass ways and no last-close procedures reads
        /// Palestrina's (StyleProfiles.cs: "Null = his figure for the mode");
        /// written out, they are the same values, and they can be seen and changed.
        /// </summary>
        private static StyleSettingsPreset Filled(StyleSettingsPreset preset)
        {
            if (preset.CadenceProfile is not { } cadence) return preset;
            return preset with
            {
                CadenceProfile = cadence with
                {
                    LastBassWaysDorian = cadence.LastBassWaysDorian ?? PalestrinaLastBassWays.Dorian,
                    LastBassWaysPhrygian = cadence.LastBassWaysPhrygian ?? PalestrinaLastBassWays.Phrygian,
                    LastBassWaysLydian = cadence.LastBassWaysLydian ?? PalestrinaLastBassWays.Lydian,
                    LastBassWaysMixolydian = cadence.LastBassWaysMixolydian ?? PalestrinaLastBassWays.Mixolydian,
                    LastBassWaysAeolian = cadence.LastBassWaysAeolian ?? PalestrinaLastBassWays.Aeolian,
                    LastBassWaysIonian = cadence.LastBassWaysIonian ?? PalestrinaLastBassWays.Ionian,
                    LastCloseProcedures = cadence.LastCloseProcedures ?? PalestrinaLastCloseProcedures.ByMode,
                },
            };
        }

        /// <summary>Every value of the style as shipped, and the weights of the user's own figures at 0.</summary>
        private IReadOnlyList<StyleValue> ShippedValues(string owner)
        {
            var shipped = ShippedByTheProgram(owner);
            return _figures.InForce.Count == 0 || !ByLengthPitchTogetherWritingSettings.HasATableOf(owner) ? shipped : shipped.Concat(FigureWeights()).ToList();
        }

        private IReadOnlyList<StyleValue> ShippedByTheProgram(string owner)
        {
            lock (_gate)
            {
                if (_shipped.TryGetValue(owner, out var known)) return known;
                var values = StyleValueTree.Flatten(Filled(ShippedPresetOf(owner)), "", NotAStyleValue)
                    .Select(WithItsChoices).ToList();
                // The writing technique's settings were fitted to Palestrina and
                // are his style's; every style written by that technique reads
                // them, but those that have a table of their own.
                if (ByLengthPitchTogetherWritingSettings.HasATableOf(owner)) values.AddRange(ShippedTechniqueValues(owner));
                return _shipped[owner] = values;
            }
        }

        private static StyleValue WithItsChoices(StyleValue value) => value.Path switch
        {
            MethodPath => value with { Kind = StyleValueKind.Choice, Choices = DissonanceMethods.All.Select(m => m.MethodId).ToList() },
            TablePath => value with { Kind = StyleValueKind.Choice, Choices = IntervalTables.All.Select(t => t.Id).ToList() },
            _ => value,
        };

        /// <summary>The technique's values in the table of <paramref name="owner"/>: one
        /// value for all modes where the fitted modes agree, and a value a mode where
        /// they differ.</summary>
        private static IEnumerable<StyleValue> ShippedTechniqueValues(string owner)
        {
            var modes = ByLengthPitchTogetherWritingSettings.FittedModes;
            var byMode = modes.ToDictionary(
                m => m,
                m => StyleValueTree.Flatten(ByLengthPitchTogetherWritingSettings.ShippedFor(m, owner)).ToDictionary(v => v.Path, StringComparer.Ordinal),
                StringComparer.Ordinal);
            foreach (var value in StyleValueTree.Flatten(ByLengthPitchTogetherWritingSettings.ShippedFor(modes[0], owner)))
            {
                bool alike = modes.All(m => byMode[m].TryGetValue(value.Path, out var other) && Equals(other.Value, value.Value));
                if (alike)
                {
                    yield return value with { Path = TechniquePath(AllModes, value.Path) };
                    continue;
                }
                foreach (string mode in modes)
                    if (byMode[mode].TryGetValue(value.Path, out var own))
                        yield return own with { Path = TechniquePath(mode, value.Path) };
            }
        }

        private static string TechniquePath(string mode, string path) =>
            TechniquePrefix + StyleValueTree.Separator + mode + StyleValueTree.Separator + path;

        private static bool IsTechniquePath(string path) =>
            path.StartsWith(TechniquePrefix + StyleValueTree.Separator, StringComparison.Ordinal);

        private static readonly IReadOnlyDictionary<string, object> NoChanges =
            new Dictionary<string, object>(StringComparer.Ordinal);

        /// <summary>His changes of the style that <paramref name="owner"/> started from,
        /// at the values <paramref name="owner"/> still holds as that style ships them
        /// (C155 tenth amendment). Empty for a style that started from no other.</summary>
        private IReadOnlyDictionary<string, object> FollowedBy(Snapshot snapshot, string owner)
        {
            if (snapshot.Changes.Count == 0 || Entry(owner)?.StartsFrom is not { } from) return NoChanges;
            // The changes in force there, those it follows itself included (C204: Gesualdo
            // starts from Lassus, who starts from Palestrina).
            var theirChanges = ChangesInForce(snapshot, from);
            if (theirChanges.Count == 0) return NoChanges;
            var own = ShippedValues(owner).ToDictionary(v => v.Path, v => v.Value, StringComparer.Ordinal);
            var theirs = ShippedValues(from).ToDictionary(v => v.Path, v => v.Value, StringComparer.Ordinal);
            // The user's own figures: each style has its own weights for them (C204 twenty-second amendment); the
            // values for another number of voices are the same style's and follow it.
            bool ofItsOwn = Entry(owner)!.ReadForVoices is null;
            return theirChanges
                .Where(c => !(ofItsOwn && IsOfEnteredFigures(c.Key)))
                .Where(c => own.TryGetValue(c.Key, out var mine) && theirs.TryGetValue(c.Key, out var their) && Equals(mine, their))
                .ToDictionary(c => c.Key, c => c.Value, StringComparer.Ordinal);
        }

        /// <summary>Every change in force in the style <paramref name="owner"/>: those it
        /// follows, and over them his changes of the style itself.</summary>
        private IReadOnlyDictionary<string, object> ChangesInForce(Snapshot snapshot, string owner)
        {
            var followed = FollowedBy(snapshot, owner);
            if (!snapshot.Changes.TryGetValue(owner, out var own)) return followed;
            if (followed.Count == 0) return own;
            var all = followed.ToDictionary(c => c.Key, c => c.Value, StringComparer.Ordinal);
            foreach (var (path, value) in own) all[path] = value;
            return all;
        }

        /// <summary>
        /// Every value of the style of that name, each with the value shipped and
        /// the value in force. Empty for a name the library does not hold and for a
        /// style that has no settings yet.
        /// </summary>
        public IReadOnlyList<StyleLibraryValue> ValuesOf(string? styleName)
        {
            string? owner = SettingsOwnerOf(styleName);
            if (owner is null) return Array.Empty<StyleLibraryValue>();
            var snapshot = _snapshot;
            snapshot.Changes.TryGetValue(owner, out var changes);
            var followed = FollowedBy(snapshot, owner);
            return ShippedValues(owner)
                .Select(v =>
                {
                    object start = followed.TryGetValue(v.Path, out var theirs) ? theirs : v.Value;
                    return new StyleLibraryValue(v.Path, v.Kind, start,
                        changes is not null && changes.TryGetValue(v.Path, out var his) ? his : start, v.Choices);
                })
                .ToList();
        }

        /// <summary>
        /// The values of that style that stand, as the next piece is composed, changed from
        /// those the program ships: his changes of the style itself and those it follows from
        /// the style it began as a copy of; each by its path, in the order of the paths. Kept
        /// with a generated piece (D583 sixth amendment).
        /// </summary>
        public IReadOnlyList<(string Path, object Value)> ValuesChangedFromShipped(string? styleName)
        {
            string? owner = SettingsOwnerOf(styleName);
            if (owner is null) return Array.Empty<(string, object)>();
            return ChangesInForce(InForce, owner).OrderBy(c => c.Key, StringComparer.Ordinal)
                .Select(c => (c.Key, c.Value)).ToList();
        }

        /// <summary>How many values that style holds in all.</summary>
        public int ValueCount(string? styleName) =>
            SettingsOwnerOf(styleName) is { } owner ? ShippedValues(owner).Count : 0;

        /// <summary>How many values of that style he has changed.</summary>
        public int ChangedCount(string? styleName)
        {
            string? owner = SettingsOwnerOf(styleName);
            return owner is not null && _snapshot.Changes.TryGetValue(owner, out var changes) ? changes.Count : 0;
        }

        // ── Changing a value, restoring the defaults ─────────────────────────────

        /// <summary>
        /// Changes one value of a style, keeps the change in the file, and puts it
        /// in force for the next piece composed. A value changed back to the
        /// shipped value is no longer a change. Returns null when done; otherwise
        /// the reason the value was refused, in plain words, and nothing is changed.
        /// </summary>
        public string? Change(string? styleName, string path, object value)
        {
            string? owner = SettingsOwnerOf(styleName);
            if (owner is null) return $"The style \"{styleName}\" has no settings in the library.";
            Snapshot before;
            lock (_gate)
            {
                string? refusal = Read(owner, path, value, out object read, out object shipped);
                if (refusal is not null) return refusal;
                before = _snapshot;

                var changes = _snapshot.Changes.ToDictionary(c => c.Key, c => c.Value, StringComparer.Ordinal);
                var own = changes.TryGetValue(owner, out var held)
                    ? held.ToDictionary(c => c.Key, c => c.Value, StringComparer.Ordinal)
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                object start = FollowedBy(_snapshot, owner).TryGetValue(path, out var followed) ? followed : shipped;
                if (Equals(read, start)) own.Remove(path);
                else own[path] = read;
                if (own.Count == 0) changes.Remove(owner);
                else changes[owner] = own;
                _snapshot = new Snapshot { Changes = changes };
                Save();
            }
            RaiseChanged(before);
            return null;
        }

        /// <summary>The value read as the kind the style holds at that path, and
        /// tried on the style's data; the reason in plain words when it cannot be.</summary>
        private string? Read(string owner, string path, object value, out object read, out object shipped)
        {
            read = value;
            shipped = value;
            var known = ShippedValues(owner).FirstOrDefault(v => v.Path == path);
            if (known is null) return $"The style \"{owner}\" holds no value named \"{path}\".";
            shipped = known.Value;
            try
            {
                read = StyleValueTree.ReadAs(value, known.Value.GetType(), path);
                if (known.Kind == StyleValueKind.Choice && known.Choices is { } choices
                    && !choices.Contains((string)read, StringComparer.Ordinal))
                    return $"\"{read}\" is not one of: {string.Join(", ", choices)}.";
                if (path == RefusedPath)
                {
                    var names = ((string)read).Split(',').Select(n => n.Trim()).Where(n => n.Length > 0)
                        .Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal).ToList();
                    var unknown = names.Where(n => !KnownRuleNames.Contains(n)).ToList();
                    if (unknown.Count > 0) return $"No rule is named: {string.Join(", ", unknown)}.";
                    read = string.Join(", ", names);
                }
                // Tried on the data itself, so that a value kept is a value that can be put in force.
                if (IsTechniquePath(path))
                {
                    string mode = SplitTechniquePath(path).Mode;
                    if (IsFigureWeight(path) && read is < 0.0) return "A weight cannot be below 0.";
                    WithValue(ByLengthPitchTogetherWritingSettings.ShippedFor(
                        mode == AllModes ? ByLengthPitchTogetherWritingSettings.FittedModes[0] : mode, owner), path, read);
                }
                else
                {
                    StyleValueTree.With(Filled(ShippedPresetOf(owner)), path, read);
                }
                return null;
            }
            catch (ArgumentException ex)
            {
                return ex.Message;
            }
        }

        private static readonly Lazy<HashSet<string>> _knownRuleNames = new(() =>
            new HashSet<string>(
                typeof(ModalRuleKeys).GetFields(BindingFlags.Public | BindingFlags.Static)
                    .Where(f => f.IsLiteral && f.FieldType == typeof(string))
                    .Select(f => (string)f.GetRawConstantValue()!),
                StringComparer.Ordinal));

        private static HashSet<string> KnownRuleNames => _knownRuleNames.Value;

        private static (string Mode, string Remainder) SplitTechniquePath(string path)
        {
            string afterPrefix = path.Substring(TechniquePrefix.Length + 1);
            int at = afterPrefix.IndexOf(StyleValueTree.Separator);
            return (afterPrefix.Substring(0, at), afterPrefix.Substring(at + 1));
        }

        /// <summary>
        /// Removes every change of his in that style, so that the shipped values
        /// are in force again, and takes them out of the file. Returns how many
        /// values were restored. The caller asks him first (D212 fifth amendment).
        /// </summary>
        public int RestoreDefaults(string? styleName) => Restore(styleName, _ => true);

        /// <summary>
        /// The same for some of the style's values only, named by their paths (ruling C204
        /// twenty-first amendment): his changes of the others stay. Returns how many values were restored.
        /// The caller asks him first.
        /// </summary>
        public int RestoreDefaults(string? styleName, IEnumerable<string> paths) =>
            Restore(styleName, new HashSet<string>(paths, StringComparer.Ordinal).Contains);

        private int Restore(string? styleName, Func<string, bool> takesTheShippedValue)
        {
            string? owner = SettingsOwnerOf(styleName);
            if (owner is null) return 0;
            int restored;
            Snapshot before;
            lock (_gate)
            {
                if (!_snapshot.Changes.TryGetValue(owner, out var held)) return 0;
                var kept = held.Where(c => !takesTheShippedValue(c.Key)).ToDictionary(c => c.Key, c => c.Value, StringComparer.Ordinal);
                restored = held.Count - kept.Count;
                if (restored == 0) return 0;
                before = _snapshot;
                var changes = _snapshot.Changes.ToDictionary(c => c.Key, c => c.Value, StringComparer.Ordinal);
                if (kept.Count == 0) changes.Remove(owner);
                else changes[owner] = kept;
                _snapshot = new Snapshot { Changes = changes };
                Save();
            }
            RaiseChanged(before);
            return restored;
        }

        // ── The values in force, for the composing code ──────────────────────────

        /// <summary>
        /// The preset in force for a shipped preset: the shipped preset itself
        /// where he changed nothing of its style; otherwise a copy that holds his
        /// values. Read by <see cref="StyleSettingsPresets.For"/>.
        /// </summary>
        public StyleSettingsPreset Effective(StyleSettingsPreset shipped) => EffectiveIn(InForce, shipped);

        private StyleSettingsPreset EffectiveIn(Snapshot snapshot, StyleSettingsPreset shipped)
        {
            if (snapshot.Changes.Count == 0) return shipped;
            return snapshot.Presets.GetOrAdd(shipped, preset =>
            {
                string owner = preset.StyleLabel == StyleSettingsPresets.RomanSchool ? Palestrina : preset.StyleLabel;
                var own = ChangesInForce(snapshot, owner)
                    .Where(c => !IsTechniquePath(c.Key)).OrderBy(c => c.Key, StringComparer.Ordinal).ToList();
                if (own.Count == 0) return preset;
                object data = Filled(preset);
                foreach (var (path, value) in own) data = StyleValueTree.With(data, path, value);
                return (StyleSettingsPreset)data;
            });
        }

        /// <summary>
        /// The settings of the writing technique ByLengthPitchTogether in force for
        /// a mode: the shipped settings themselves where he changed none of them;
        /// otherwise a copy that holds his values, those for all modes and those
        /// for this mode. Read by <see cref="ByLengthPitchTogetherWritingSettings.For"/>.
        /// <paramref name="owner"/> is the style whose table <paramref name="shipped"/>
        /// stands in.
        /// </summary>
        public ByLengthPitchTogetherWritingSettings Effective(
            string modeName, ByLengthPitchTogetherWritingSettings shipped, string owner = Palestrina)
        {
            var snapshot = InForce;
            if (snapshot.Changes.Count == 0) return shipped;
            return snapshot.Technique.GetOrAdd((owner, modeName), key =>
            {
                object data = shipped;
                bool any = false;
                foreach (var (path, value) in ChangesInForce(snapshot, key.Style).OrderBy(c => c.Key, StringComparer.Ordinal))
                {
                    if (!IsTechniquePath(path)) continue;
                    string named = SplitTechniquePath(path).Mode;
                    if (named != AllModes && named != key.Mode) continue;
                    data = WithValue(data, path, value);
                    any = true;
                }
                return any ? (ByLengthPitchTogetherWritingSettings)data : shipped;
            });
        }

        // ── The file ─────────────────────────────────────────────────────────────

        /// <summary>How many values the file holds that this copy could not read: a
        /// style, a value's name or a value this copy does not know. They are left
        /// in the file as they are.</summary>
        public int UnreadCount { get; private set; }

        /// <summary>The file his changes are kept in; null while none is read.</summary>
        public string? FilePath => _filePath;

        /// <summary>False where this copy reads the file and never writes it (a
        /// test copy, D417): a change made there is in force until that copy closes.</summary>
        public bool KeepsChanges => _filePath is not null && _mayWrite;

        /// <summary>
        /// Reads his changes from the file and keeps later changes there. A file
        /// that is not there is no changes. A value the file holds that this copy
        /// cannot read (a style, a name or a value it does not know) is counted in
        /// <see cref="UnreadCount"/>, is not put in force, and stays in the file.
        /// A file that is there and cannot be read at all (it is not whole, or the
        /// disk refuses) is left exactly as it is: nothing of it is put in force,
        /// this copy never writes it, and <see cref="FileNotRead"/> says why.
        /// </summary>
        public void LoadFrom(string filePath, bool mayWrite = true)
        {
            Snapshot before;
            lock (_gate)
            {
                before = _snapshot;
                _filePath = filePath;
                _mayWrite = mayWrite;
                _unread = new List<JsonObject>();
                UnreadCount = 0;
                FileNotRead = null;
                var changes = new Dictionary<string, IReadOnlyDictionary<string, object>>(StringComparer.Ordinal);
                try
                {
                    if (File.Exists(filePath) && JsonNode.Parse(File.ReadAllText(filePath)) is JsonObject root
                        && root["Styles"] is JsonArray styles)
                    {
                        foreach (var node in styles)
                        {
                            if (node is not JsonObject style) continue;
                            ReadStyle(style, changes);
                        }
                    }
                }
                catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
                {
                    changes.Clear();
                    _unread = new List<JsonObject>();
                    UnreadCount = 0;
                    _mayWrite = false;
                    FileNotRead = ex.Message;
                }
                _snapshot = new Snapshot { Changes = changes };
            }
            RaiseChanged(before);
        }

        /// <summary>Why the file could not be read at all; null when it was read, or
        /// was not there. While it is set this copy does not write the file.</summary>
        public string? FileNotRead { get; private set; }

        private void ReadStyle(JsonObject style, Dictionary<string, IReadOnlyDictionary<string, object>> changes)
        {
            string? name = (string?)style["Style"];
            var saved = style["ChangedValues"] as JsonObject;
            var entry = Entry(name);
            bool known = entry is not null && entry.HasSettings && entry.SameSettingsAs is null
                && (string?)style["Idiom"] == entry.Idiom && (string?)style["Kind"] == entry.Kind.ToString()
                && saved is not null;
            var own = new Dictionary<string, object>(StringComparer.Ordinal);
            var unread = new JsonObject();
            foreach (var (path, node) in saved ?? new JsonObject())
            {
                object? value = node is JsonValue v ? PlainValue(v) : null;
                if (known && value is not null && Read(name!, path, value, out object read, out object shipped) is null)
                {
                    // A value of his in a style that follows another is kept even where it is
                    // the shipped one: there it can differ from the value that is followed.
                    if (!Equals(read, shipped) || entry!.StartsFrom is not null) own[path] = read;
                    continue;
                }
                unread[path] = node?.DeepClone();
            }
            if (own.Count > 0) changes[name!] = own;
            if (unread.Count > 0 || saved is null)
            {
                UnreadCount += Math.Max(unread.Count, 1);
                var kept = (JsonObject)style.DeepClone();
                kept["ChangedValues"] = unread;
                _unread.Add(kept);
            }
        }

        private static object? PlainValue(JsonValue value)
        {
            if (value.TryGetValue(out bool yesNo)) return yesNo;
            if (value.TryGetValue(out long whole)) return whole;
            if (value.TryGetValue(out double number)) return number;
            if (value.TryGetValue(out string? text)) return text;
            return null;
        }

        /// <summary>Writes his changes, and whatever the file held that this copy
        /// could not read, beside the file and then in its place, so that a failure
        /// leaves the file as it was.</summary>
        private void Save()
        {
            if (_filePath is null || !_mayWrite) return;
            var styles = new JsonArray();
            foreach (var entry in Index)
            {
                if (!_snapshot.Changes.TryGetValue(entry.Name, out var changes) || entry.SameSettingsAs is not null) continue;
                var values = new JsonObject();
                foreach (var (path, value) in changes.OrderBy(c => c.Key, StringComparer.Ordinal))
                    values[path] = value switch
                    {
                        bool yesNo => JsonValue.Create(yesNo),
                        long whole => JsonValue.Create(whole),
                        double number => JsonValue.Create(number),
                        _ => JsonValue.Create(Convert.ToString(value, CultureInfo.InvariantCulture)),
                    };
                styles.Add(new JsonObject
                {
                    ["Idiom"] = entry.Idiom,
                    ["Kind"] = entry.Kind.ToString(),
                    ["Style"] = entry.Name,
                    ["ChangedValues"] = values,
                });
            }
            foreach (var unread in _unread) styles.Add(unread.DeepClone());
            var root = new JsonObject { ["Version"] = 1, ["Styles"] = styles };

            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            string beside = _filePath + ".writing";
            File.WriteAllText(beside, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            File.Move(beside, _filePath, overwrite: true);
        }
    }
}
