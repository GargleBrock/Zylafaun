using System.Collections.Immutable;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Generators.GregorianChant.Modal;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// Which transposition and spelling regime governs a note (ruling D142).
    /// Chromatic: a drag moves every note by the same semitone count, spelled by the
    /// governing key's side. Modal: a drag moves every note by the same number of
    /// scale degrees, staying inside the mode, with the mutable step (B♭/B♮)
    /// decided by the chant contract's rules.
    /// </summary>
    public enum PitchRegime
    {
        Chromatic,
        Modal
    }

    /// <summary>
    /// The pitch context governing a note at a time on a channel — the resolved
    /// answer to "what key or mode is in force here" (ruling D142 and amendments).
    /// Produced by <see cref="PitchContextResolver"/>; consumed by
    /// <see cref="NoteTransposition"/>.
    /// </summary>
    public sealed record PitchContext
    {
        public required PitchRegime Regime { get; init; }

        /// <summary>
        /// Chromatic regime only: true when accidentals spell as sharps (the
        /// governing key's collection sits on the sharp side of the circle of
        /// fifths), false for flat names — the house default.
        /// </summary>
        public bool SpellSharpSide { get; init; }

        /// <summary>
        /// Modal regime: the pitch class (0–11) the scale is anchored on. For a
        /// rooted mode this is the final; for an unrooted pitch-class set it is
        /// the set's lowest member, an arbitrary but fixed rotation anchor —
        /// degree arithmetic is rotation-independent.
        /// </summary>
        public int AnchorPitchClass { get; init; }

        /// <summary>
        /// Modal regime: the seven semitone gaps between consecutive scale
        /// degrees, starting at <see cref="AnchorPitchClass"/>. For contract
        /// modes these are the chant rows — B♭ NATIVE in Protus, Tritus and
        /// Tetrardus.
        /// </summary>
        public ImmutableArray<int> ScaleIntervals { get; init; } = ImmutableArray<int>.Empty;

        /// <summary>
        /// Modal regime: the scale-degree index (0–6) of the mutable step — the
        /// one degree with two forms (B♭/B♮). Null when the governing mode has
        /// none (Deuterus, Aeolian) or none could be identified.
        /// </summary>
        public int? MutableDegreeIndex { get; init; }

        /// <summary>
        /// Modal regime: true when the context names a chant mode (1–9), so the
        /// contract semantics apply — the mutable step defaults to its native
        /// form and is raised only in the upper-neighbor and cadential figures.
        /// False for an unrooted set, where only the tritone repair rule runs
        /// (D142 second amendment).
        /// </summary>
        public bool HasContractSemantics { get; init; }

        /// <summary>Semitones from the anchor to each degree 0..6, cumulative.</summary>
        public ImmutableArray<int> CumulativeSemitones
        {
            get
            {
                if (ScaleIntervals.Length != 7) return ImmutableArray<int>.Empty;
                var cum = new int[7];
                int s = 0;
                for (int i = 0; i < 7; i++) { cum[i] = s; s += ScaleIntervals[i]; }
                return ImmutableArray.Create(cum);
            }
        }
    }

    /// <summary>
    /// Resolves the <see cref="PitchContext"/> for a note from the composition's
    /// explicit declarations, in the ruled precedence (D142 first and second
    /// amendments): a key-signature marker on the note's own channel, then one on
    /// the master channel, then the channel's melody resource (mode + finalis,
    /// stamped at chant registration), then the idiom the Sketch gives that voice
    /// at that place (D599). Nothing is
    /// ever parsed from prose; a station that cannot answer passes to the next.
    /// </summary>
    public static class PitchContextResolver
    {
        /// <summary>
        /// The full chain, for a note on a composition channel. Returns null in
        /// exactly two situations: no composition, or BROKEN EXPLICIT DATA — a
        /// marker naming an unknown mode, or a melody resource carrying an
        /// invalid one — in which case <paramref name="brokenDataReason"/> says
        /// what is broken and the caller refuses the gesture with a message box
        /// (D142 second amendment: broken declarations are surfaced, never
        /// guessed around). An ABSENT declaration is not broken: the chain moves
        /// to its next station.
        /// </summary>
        public static PitchContext? Resolve(
            Composition? composition, int channel, ulong absChronon, out string? brokenDataReason)
        {
            brokenDataReason = null;
            if (composition == null) return null;

            var marker = composition.ChannelKeySignatureAt(channel, absChronon)
                         ?? composition.RootKeySignatureAt(absChronon);
            if (marker != null)
            {
                // D414 eleventh amendment: the atonal marker declares no collection.
                if (marker.Key is not KeySignature declared)
                    return NeutralChromatic();
                if (TryFromKeySignature(declared, out var fromMarker))
                    return fromMarker;
                brokenDataReason =
                    $"The key-signature marker in force here names an unknown mode '{declared.Mode}'.";
                return null;
            }

            var melody = composition.FindMelodyResourceForChannel(channel);
            if (melody != null && melody.Mode.HasValue)
            {
                if (TryFromMelodyAsset(melody, out var fromMelody))
                    return fromMelody;
                brokenDataReason =
                    $"The channel's melody resource '{melody.ResourceNameId}' carries an invalid mode ({melody.Mode}).";
                return null;
            }

            // The idiom standing there for this voice, as the Sketch assigns it (D599).
            return FromIdiom(ScoreStyles.InForce(composition, channel, absChronon)?.Idiom
                             ?? composition.GetGlobalIdiom());
        }

        /// <summary>
        /// Asset mode: the loaded melody asset carries its mode and finalis
        /// directly. A hand-drawn asset declares no mode and takes the neutral
        /// chromatic context; a chant-generated asset whose declared mode is
        /// invalid is broken explicit data and returns null with the reason.
        /// </summary>
        public static PitchContext? ResolveForAsset(MelodyAsset? asset, out string? brokenDataReason)
        {
            brokenDataReason = null;
            if (asset == null) return NeutralChromatic();
            if (TryFromMelodyAsset(asset, out var ctx))
                return ctx;
            if (asset.Mode.HasValue)
            {
                brokenDataReason =
                    $"The melody asset '{asset.ResourceNameId}' carries an invalid mode ({asset.Mode}).";
                return null;
            }
            return NeutralChromatic();
        }

        /// <summary>
        /// The seven-step scale that scale degrees are counted in at a place, for the copy
        /// box's Degrees setting (D384 sixth amendment, 2026-11-14), or null when none is
        /// declared there and only semitones can be kept. A context that already carries a
        /// seven-step scale (a church mode, a diatonic set) is that scale. Under a major or
        /// minor key — whose context is chromatic and carries no scale (D142) — it is the
        /// key's own seven notes, the natural minor for every minor form, with no mutable
        /// step. No key, the atonal marker, or a scale without seven steps: null.
        /// </summary>
        public static PitchContext? DegreeScale(
            Composition? composition, int channel, ulong absChronon, PitchContext resolved)
        {
            if (resolved.CumulativeSemitones.Length == 7) return resolved;
            if (composition == null) return null;
            var marker = composition.ChannelKeySignatureAt(channel, absChronon)
                         ?? composition.RootKeySignatureAt(absChronon);
            return marker?.Key is KeySignature key ? ScaleOfKey(key) : null;
        }

        /// <summary>
        /// The seven notes of a major or minor key as a scale, the natural minor for every minor
        /// form, with no mutable step; null for any other mode name (a church mode carries its
        /// scale in its own context).
        /// </summary>
        public static PitchContext? ScaleOfKey(KeySignature key)
        {
            if (!Enum.TryParse<ModeName>(key.Mode, ignoreCase: false, out var mode)) return null;
            ModeName scale;
            switch (mode)
            {
                case ModeName.Ionian:
                case ModeName.Major:
                    scale = ModeName.Major; break;
                case ModeName.Minor:
                case ModeName.HarmonicMinor:
                case ModeName.MelodicMinorAsc:
                    scale = ModeName.Minor; break;
                default:
                    return null;
            }
            int tonicPc = ((key.TonicPitchClass % 12) + 12) % 12;
            var set = FromDiatonicSet(DiatonicPcsFrom(tonicPc, KeyTheory.GetSteps(scale)));
            return set == null ? null : set with { MutableDegreeIndex = null };
        }

        /// <summary>The house default: chromatic movement, flat names.</summary>
        public static PitchContext NeutralChromatic() =>
            new() { Regime = PitchRegime.Chromatic, SpellSharpSide = false };

        // ── Stations ─────────────────────────────────────────────────────────

        /// <summary>
        /// A key-signature marker names a tonic and a mode. The church modes
        /// other than Ionian map onto chant contracts (his ruling, D142 second
        /// amendment: a church-mode marker takes the contract semantics, B♭
        /// native where the contract says so). Major/Minor/Ionian and the minor
        /// variants are keys: chromatic regime, spelled by the collection's side.
        /// Scales with no diatonic collection are chromatic with flat names.
        /// A mode name that does not parse fails the station (returns false) —
        /// broken explicit data is surfaced by the caller, never guessed at.
        /// </summary>
        public static bool TryFromKeySignature(KeySignature key, out PitchContext? context)
        {
            context = null;
            if (!Enum.TryParse<ModeName>(key.Mode, ignoreCase: false, out var mode))
                return false;

            int tonicPc = ((key.TonicPitchClass % 12) + 12) % 12;
            switch (mode)
            {
                case ModeName.Dorian:
                    context = FromContractMode(1, tonicPc); return true;
                case ModeName.Phrygian:
                    context = FromContractMode(3, tonicPc); return true;
                case ModeName.Lydian:
                    context = FromContractMode(5, tonicPc); return true;
                case ModeName.Mixolydian:
                    context = FromContractMode(7, tonicPc); return true;
                case ModeName.Aeolian:
                    context = FromContractMode(9, tonicPc); return true;

                case ModeName.Locrian:
                    // No chant contract exists for Locrian. Modal movement on its
                    // own diatonic rotation, repair rule only.
                    context = FromDiatonicSet(DiatonicPcsFrom(tonicPc, KeyTheory.GetSteps(ModeName.Locrian)));
                    return context != null;

                case ModeName.Ionian:
                case ModeName.Major:
                case ModeName.Minor:
                    context = TonalContext(tonicPc, mode); return true;

                case ModeName.HarmonicMinor:
                case ModeName.MelodicMinorAsc:
                    // Spelled by the natural-minor collection's side.
                    context = TonalContext(tonicPc, ModeName.Minor); return true;

                default:
                    // Pentatonics, whole-tone, octatonics, chromatic, tone row:
                    // no diatonic collection — chromatic movement, flat names.
                    context = NeutralChromatic(); return true;
            }
        }

        /// <summary>
        /// A melody resource (or a loaded melody asset) carries Mode 1–9 and the
        /// absolute finalis, stamped at chant registration. Null mode or finalis
        /// (a hand-drawn asset) fails the station without being broken; an
        /// out-of-range declared mode is broken explicit data, distinguished by
        /// the caller via <see cref="MelodyAsset.Mode"/>.HasValue.
        /// </summary>
        public static bool TryFromMelodyAsset(MelodyAsset melody, out PitchContext? context)
        {
            context = null;
            if (melody.Mode is not int mode || melody.FinalisMidi is not int finalis) return false;
            if (!ModalContract.IsValidMode(mode)) return false;
            context = FromContractMode(mode, ((finalis % 12) + 12) % 12);
            return true;
        }

        /// <summary>
        /// The composition's idiom decides only the regime kind. Diatonic Modal
        /// with a seven-member diatonic set: modal, unrooted — repair rule only
        /// (D142 second amendment). Free Chromaticism: chromatic, SHARP names
        /// (his ruling 2026-08-29). Anything else: chromatic, flat names.
        /// </summary>
        public static PitchContext FromIdiom(Idiom? idiom)
        {
            if (idiom?.SystemKind == Syntax.DiatonicModalTempered)
            {
                var ctx = FromDiatonicSet(idiom.PitchClassSet);
                if (ctx != null) return ctx;
            }

            // Free Chromaticism spells its black keys as SHARPS (his ruling
            // 2026-08-29), matching the Motivic Row Studio's staves, which spell
            // sharps unconditionally in their own renderers. The house default
            // below stays FLAT-side: only this idiom takes the sharp spelling,
            // so every composition on any other idiom keeps the exact spelling
            // it has today.
            if (idiom?.SystemKind == Syntax.Chromaticism)
                return new PitchContext { Regime = PitchRegime.Chromatic, SpellSharpSide = true };

            return NeutralChromatic();
        }

        // ── Construction helpers ─────────────────────────────────────────────

        /// <summary>Builds the rooted contract context for a chant mode 1–9.</summary>
        public static PitchContext FromContractMode(int mode, int finalPc)
        {
            var contract = ModalContract.Get(mode);
            return new PitchContext
            {
                Regime = PitchRegime.Modal,
                AnchorPitchClass = finalPc,
                ScaleIntervals = contract.ScaleIntervals,
                MutableDegreeIndex = contract.MutableStepMod7,
                HasContractSemantics = true
            };
        }

        /// <summary>
        /// Builds the unrooted modal context from a bare pitch-class set: anchored
        /// on the set's lowest member, mutable step identified as the literal B
        /// (pitch class 11, or 10 when 11 is absent) where it is a member of the
        /// set's unique tritone pair. Returns null when the set is not a
        /// seven-member set with distinct members — the caller then treats the
        /// material as chromatic (stated limitation).
        /// </summary>
        public static PitchContext? FromDiatonicSet(ImmutableArray<int> pcs)
        {
            if (pcs.IsDefaultOrEmpty || pcs.Length != 7) return null;
            var sorted = pcs.Sort();
            for (int i = 1; i < 7; i++)
                if (sorted[i] == sorted[i - 1]) return null;

            var intervals = new int[7];
            for (int i = 0; i < 7; i++)
            {
                int next = i == 6 ? sorted[0] + 12 : sorted[i + 1];
                intervals[i] = next - sorted[i];
                if (intervals[i] <= 0) return null;
            }

            // The mutable step: the literal B — pitch class 11, else 10 — when it
            // is a member of a tritone pair inside the set.
            int? mutableIdx = null;
            foreach (int bPc in stackalloc int[] { 11, 10 })
            {
                int idx = sorted.IndexOf(bPc);
                if (idx < 0) continue;
                for (int j = 0; j < 7; j++)
                {
                    int gap = Math.Abs(sorted[j] - bPc);
                    if (gap == 6 || gap == 12 - 6)
                    {
                        mutableIdx = idx;
                        break;
                    }
                }
                if (mutableIdx.HasValue) break;
            }

            return new PitchContext
            {
                Regime = PitchRegime.Modal,
                AnchorPitchClass = sorted[0],
                ScaleIntervals = ImmutableArray.Create(intervals),
                MutableDegreeIndex = mutableIdx,
                HasContractSemantics = false
            };
        }

        /// <summary>
        /// The chromatic (key-governed) context for a tonal key: the spelling side
        /// comes from the key's collection position on the circle of fifths —
        /// sharp names in sharp-side keys, flat names in flat-side keys and at
        /// the six-accidental boundary (the house flat default).
        /// </summary>
        public static PitchContext TonalContext(int tonicPc, ModeName mode)
        {
            int offset = mode switch
            {
                ModeName.Minor => 9,
                _ => 0 // Ionian / Major
            };
            int collectionPc = ((tonicPc - offset) % 12 + 12) % 12;
            // s = number of sharps when 1..5; 12-s flats when 7..11; 0 = neutral;
            // 6 = the F#/Gb boundary, taken flat.
            int s = collectionPc * 7 % 12;
            bool sharpSide = s >= 1 && s <= 5;
            return new PitchContext { Regime = PitchRegime.Chromatic, SpellSharpSide = sharpSide };
        }

        private static ImmutableArray<int> DiatonicPcsFrom(int tonicPc, ReadOnlySpan<int> steps)
        {
            var pcs = new int[7];
            int pc = tonicPc;
            for (int i = 0; i < 7; i++)
            {
                pcs[i] = pc % 12;
                if (i < steps.Length) pc += steps[i];
            }
            return ImmutableArray.Create(pcs);
        }
    }
}
