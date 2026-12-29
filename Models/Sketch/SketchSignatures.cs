using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// A time signature a level of the sketch sets for itself (D487 first amendment, his
    /// words 2026-11-11: "time signature and key signature should be able to override
    /// higher-level settings within them, whatever level they were assigned at. The default
    /// for division might be 3/4, but a section could be in 4/4, and that would cover just
    /// that section and whatever subsections were in it"). Kept by its numbers and, when the
    /// meter library's meter named a grouping ("5-4_2plus3"), by that meter's label.
    /// </summary>
    public sealed class SketchTimeSignature
    {
        public int BeatsPerMeasure { get; set; } = 4;
        public int BeatUnit { get; set; } = 4;

        /// <summary>The meter library's label of the meter picked, or null; it tells
        /// 5/4 (2+3) from 5/4 (3+2). The numbers are what binds.</summary>
        public string? MeterLabel { get; set; }

        /// <summary>"3/4".</summary>
        [JsonIgnore]
        public string Numbers => $"{System.Math.Max(1, BeatsPerMeasure)}/{System.Math.Max(1, BeatUnit)}";

        public SketchTimeSignature Copy() => new()
        {
            BeatsPerMeasure = BeatsPerMeasure,
            BeatUnit = BeatUnit,
            MeterLabel = MeterLabel,
        };
    }

    /// <summary>
    /// A key signature a level of the sketch sets for itself (D487 first amendment): the
    /// tonic's note name — letter 0 = C … 6 = B and alteration — and the mode name, as a
    /// key-signature marker keeps it (D404). Since the second amendment the mode may be
    /// one of the modes as well as Major or Minor; a plagal mode is kept as its authentic
    /// name with <see cref="Plagal"/> set, as a key-signature marker keeps it beside its
    /// ambitus (D414), and shown by its full name, Hypodorian (D477 first amendment).
    /// </summary>
    public sealed class SketchKeySignature
    {
        public int TonicLetter { get; set; }
        public int TonicAlteration { get; set; }
        public string Mode { get; set; } = "Major";

        /// <summary>True for a plagal mode (Hypodorian is Dorian, plagal). Ignored for
        /// Major and Minor.</summary>
        public bool Plagal { get; set; }

        [JsonIgnore]
        public KeySignature Key => new(TonicLetter, TonicAlteration, Mode ?? "Major");

        /// <summary>The mode as the key list shows it: "Major", "Minor", "Dorian",
        /// "Hypodorian".</summary>
        [JsonIgnore]
        public string ModeName => SketchSignatures.ModeName(Mode, Plagal);

        /// <summary>"G major", "F♯ minor", "D Dorian", "G Hypodorian".</summary>
        [JsonIgnore]
        public string Name
        {
            get
            {
                string mode = ModeName;
                if (mode is "Major" or "Minor") mode = mode.ToLowerInvariant();
                return $"{Key.TonicName} {mode}";
            }
        }

        public static SketchKeySignature From(KeySignature key, bool plagal = false) => new()
        {
            TonicLetter = key.TonicLetter,
            TonicAlteration = key.TonicAlteration,
            Mode = key.Mode ?? "Major",
            Plagal = plagal,
        };

        public SketchKeySignature Copy() => new()
        {
            TonicLetter = TonicLetter,
            TonicAlteration = TonicAlteration,
            Mode = Mode,
            Plagal = Plagal,
        };
    }

    /// <summary>
    /// The tempo a level of the sketch starts at, set for itself (D487 second amendment, his
    /// words 2026-11-11: "include the initial tempo of each"): crotchets per minute.
    /// </summary>
    public sealed class SketchTempo
    {
        /// <summary>The lowest and highest tempo the drawer takes.</summary>
        public const int Slowest = 20, Fastest = 400;

        public int CrotchetsPerMinute { get; set; } = 120;

        /// <summary>"♩ = 96".</summary>
        [JsonIgnore]
        public string Name => $"♩ = {CrotchetsPerMinute}";

        public static SketchTempo Of(int crotchetsPerMinute) =>
            new() { CrotchetsPerMinute = System.Math.Clamp(crotchetsPerMinute, Slowest, Fastest) };

        public SketchTempo Copy() => new() { CrotchetsPerMinute = CrotchetsPerMinute };
    }

    /// <summary>
    /// Where a level's time or key signature comes from: its own setting, an enclosing
    /// level's, the composition's, or the starting value when nothing anywhere above sets one.
    /// <see cref="Owner"/> is the <see cref="FormTimelineMember"/> or the
    /// <see cref="FormDefinition"/> that set it, null for the starting value.
    /// </summary>
    public readonly record struct SketchSignatureSource<T>(T Value, object? Owner);

    /// <summary>
    /// Reads the time and key signatures in force at any level of the sketch (D487 first
    /// amendment). A level that sets its own governs itself and everything inside it, down
    /// to the next level inside that sets its own; a level that sets none follows the
    /// nearest enclosing level that does, then the composition, then the starting values
    /// 4/4 and C major (the values a new asset starts from, D475). A READING of the sketch:
    /// nothing here changes a setting.
    /// </summary>
    public static class SketchSignatures
    {
        /// <summary>The starting time signature when nothing sets one: 4/4.</summary>
        public static SketchTimeSignature DefaultTime => new() { BeatsPerMeasure = 4, BeatUnit = 4 };

        /// <summary>The starting key when nothing sets one: C major.</summary>
        public static SketchKeySignature DefaultKey => new() { TonicLetter = 0, TonicAlteration = 0, Mode = "Major" };

        /// <summary>
        /// The members from the top level down to <paramref name="member"/>, that member
        /// last; null when the form does not hold it.
        /// </summary>
        public static List<FormTimelineMember>? PathTo(FormDefinition form, FormTimelineMember member)
        {
            if (form == null || member == null) return null;
            var path = new List<FormTimelineMember>();
            return Walk(form.Members, member, path) ? path : null;
        }

        private static bool Walk(IReadOnlyList<FormTimelineMember> level, FormTimelineMember wanted, List<FormTimelineMember> path)
        {
            foreach (var m in level)
            {
                path.Add(m);
                if (ReferenceEquals(m, wanted)) return true;
                if (SketchTiming.ChildrenOf(m) is { Count: > 0 } held && Walk(held, wanted, path)) return true;
                path.RemoveAt(path.Count - 1);
            }
            return false;
        }

        /// <summary>
        /// The time signature in force at <paramref name="member"/> (null = the composition
        /// itself) and where it comes from.
        /// </summary>
        public static SketchSignatureSource<SketchTimeSignature> TimeAt(FormDefinition form, FormTimelineMember? member)
            => Resolve(form, member, m => m.TimeSignature, form?.TimeSignature, DefaultTime);

        /// <summary>
        /// The key signature in force at <paramref name="member"/> (null = the composition
        /// itself) and where it comes from.
        /// </summary>
        public static SketchSignatureSource<SketchKeySignature> KeyAt(FormDefinition form, FormTimelineMember? member)
            => Resolve(form, member, m => m.KeySignature, form?.KeySignature, DefaultKey);

        /// <summary>
        /// Gives <paramref name="member"/> (null = the composition itself) a key of its own. The
        /// first section's key is the whole composition's (D589 fourth amendment, his words
        /// 2026-12-26: "continue the default that a key set for the first section belongs to the
        /// whole composition"): set for the composition or for a level that begins where the piece
        /// begins, it is set for the composition, and for every level beginning there that sets a
        /// key. Set for any other level it is that level's alone; the ones after it go on in the
        /// key of the level enclosing them.
        /// </summary>
        public static void SetKey(FormDefinition form, FormTimelineMember? member, SketchKeySignature key)
        {
            if (member is not null && !BeginsThePiece(form, member))
            {
                member.KeySignature = key.Copy();
                return;
            }
            form.KeySignature = key.Copy();
            foreach (var m in FirstOfEachLevel(form))
                if (m.KeySignature is not null || ReferenceEquals(m, member)) m.KeySignature = key.Copy();
        }

        /// <summary>True for the composition (null) and for a level that begins where the piece
        /// begins: a key <see cref="SetKey"/> sets there is the whole composition's.</summary>
        public static bool BeginsThePiece(FormDefinition form, FormTimelineMember? member) =>
            member is null || FirstOfEachLevel(form).Contains(member);

        private static List<FormTimelineMember> FirstOfEachLevel(FormDefinition form)
        {
            var first = new List<FormTimelineMember>();
            for (IReadOnlyList<FormTimelineMember>? level = form.Members; level is { Count: > 0 }; level = SketchTiming.ChildrenOf(level[0]))
                first.Add(level[0]);
            return first;
        }

        /// <summary>
        /// What <paramref name="member"/> would follow if it set none of its own: the
        /// setting of the nearest enclosing level, the composition's, or the starting value.
        /// For the composition itself, the starting value.
        /// </summary>
        public static SketchSignatureSource<SketchTimeSignature> InheritedTime(FormDefinition form, FormTimelineMember? member)
            => member == null
                ? new(DefaultTime, null)
                : Resolve(form, Enclosing(form, member), m => m.TimeSignature, form?.TimeSignature, DefaultTime);

        /// <summary>The key <paramref name="member"/> would follow if it set none of its own.</summary>
        public static SketchSignatureSource<SketchKeySignature> InheritedKey(FormDefinition form, FormTimelineMember? member)
            => member == null
                ? new(DefaultKey, null)
                : Resolve(form, Enclosing(form, member), m => m.KeySignature, form?.KeySignature, DefaultKey);

        /// <summary>
        /// The initial tempo in force at <paramref name="member"/> (null = the composition
        /// itself) and where it comes from (D487 second amendment); when nothing sets one, the
        /// composition's own tempo, <paramref name="startingTempo"/>, with no owner.
        /// </summary>
        public static SketchSignatureSource<SketchTempo> TempoAt(FormDefinition form, FormTimelineMember? member, int startingTempo)
            => Resolve(form, member, m => m.InitialTempo, form?.InitialTempo, SketchTempo.Of(startingTempo));

        /// <summary>The initial tempo <paramref name="member"/> would follow if it set none of its own.</summary>
        public static SketchSignatureSource<SketchTempo> InheritedTempo(FormDefinition form, FormTimelineMember? member, int startingTempo)
            => member == null
                ? new(SketchTempo.Of(startingTempo), null)
                : Resolve(form, Enclosing(form, member), m => m.InitialTempo, form?.InitialTempo, SketchTempo.Of(startingTempo));

        /// <summary>
        /// The key list's modes, in the order offered (D487 second amendment, his words
        /// 2026-11-11: "Include the modes"): Major and Minor first, then each mode by its full
        /// name, authentic then plagal, as D477's first amendment names them. Hypoaeolian joined
        /// them when Aeolian took the letter A with its small A or P (D408 eighth amendment).
        /// <see cref="Mode"/> is the name a key-signature marker keeps; <see cref="Plagal"/>
        /// its ambitus.
        /// </summary>
        public static readonly IReadOnlyList<(string Display, string Mode, bool Plagal)> KeyModes = new[]
        {
            ("Major", "Major", false),
            ("Minor", "Minor", false),
            ("Dorian", "Dorian", false),
            ("Hypodorian", "Dorian", true),
            ("Phrygian", "Phrygian", false),
            ("Hypophrygian", "Phrygian", true),
            ("Lydian", "Lydian", false),
            ("Hypolydian", "Lydian", true),
            ("Mixolydian", "Mixolydian", false),
            ("Hypomixolydian", "Mixolydian", true),
            ("Ionian", "Ionian", false),
            ("Hypoionian", "Ionian", true),
            ("Aeolian", "Aeolian", false),
            ("Hypoaeolian", "Aeolian", true),
            ("Locrian", "Locrian", false),
            ("Hypolocrian", "Locrian", true),
        };

        /// <summary>The place in <see cref="KeyModes"/> of a stored mode; 0 (Major) for a
        /// name the list does not hold.</summary>
        public static int KeyModeIndex(string? mode, bool plagal)
        {
            bool isScale = string.Equals(mode, "Major", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(mode, "Minor", System.StringComparison.OrdinalIgnoreCase);
            for (int i = 0; i < KeyModes.Count; i++)
            {
                if (string.Equals(KeyModes[i].Mode, mode, System.StringComparison.OrdinalIgnoreCase)
                    && (isScale || KeyModes[i].Plagal == plagal))
                    return i;
            }
            return 0;
        }

        /// <summary>A stored mode's name as the key list shows it.</summary>
        public static string ModeName(string? mode, bool plagal)
        {
            foreach (var entry in KeyModes)
            {
                if (string.Equals(entry.Mode, mode, System.StringComparison.OrdinalIgnoreCase)
                    && (entry.Display is "Major" or "Minor" || entry.Plagal == plagal))
                    return entry.Display;
            }
            return string.IsNullOrWhiteSpace(mode) ? "Major" : mode;
        }

        /// <summary>The member directly holding <paramref name="member"/>; null at the top level.</summary>
        public static FormTimelineMember? Enclosing(FormDefinition form, FormTimelineMember member)
        {
            var path = PathTo(form, member);
            return path is { Count: > 1 } ? path[^2] : null;
        }

        /// <summary>The nearest setting from <paramref name="member"/> toward the root, then the
        /// composition's, then the starting value; the rule every line of the drawer follows.</summary>
        internal static SketchSignatureSource<T> Resolve<T>(
            FormDefinition? form, FormTimelineMember? member,
            System.Func<FormTimelineMember, T?> own, T? composition, T fallback) where T : class
        {
            if (form != null && member != null && PathTo(form, member) is { } path)
            {
                for (int i = path.Count - 1; i >= 0; i--)
                {
                    if (own(path[i]) is { } value) return new(value, path[i]);
                }
            }
            if (composition != null) return new(composition, form);
            return new(fallback, null);
        }
    }
}
