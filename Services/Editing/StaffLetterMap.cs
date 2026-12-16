using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Models.Theory;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// The seven staff letters and the alteration each one carries under a diatonic
    /// collection — a key signature as a table (ruling D397, 2026-10-23). It answers the
    /// three questions the engraved staff needs: which LETTER a pitch is written on (and so
    /// which line or space), which PITCH a letter carries, and therefore which pitch stands
    /// one staff position above or below a note. A staff position is a letter; the
    /// collection says what the letter sounds as.
    ///
    /// <para>The collection comes from the key-signature marker in force (a major or minor
    /// key as its scale; a church-mode marker as the chant contract of D142 gives it), else
    /// from the governing <see cref="PitchContext"/> (a melody resource's mode, the idiom),
    /// else C major — which is also the key the engraving is drawn in while it draws no key
    /// signature. Any collection that is a rotation of the major scale has exactly one
    /// letter assignment with consecutive letters on consecutive degrees; that assignment
    /// is the key signature's sharps or flats (six accidentals taken as flats, as
    /// <see cref="PitchContextResolver.TonalContext"/> does). A collection that is not such
    /// a rotation (pentatonic, whole-tone, chromatic) falls back to C major.</para>
    ///
    /// <para>Reading a pitch's letter: a pitch IN the collection is written on the letter
    /// that carries it (C♯ in D major is C, whatever the note's own spelling field says,
    /// since generated notes carry the field's default). The natural of an altered letter
    /// (F♮ under a sharp F, B♮ under a flat B) is that letter. Any other pitch is a
    /// chromatic neighbour and the note's own spelling decides: <see cref="Accidental.Sharp"/>
    /// means the letter below, raised; anything else the letter above, lowered — flat
    /// names being the model's default (<see cref="ZyNote.GetNoteName"/>).</para>
    /// </summary>
    public sealed class StaffLetterMap
    {
        /// <summary>Semitones of each letter's natural above C: C D E F G A B.</summary>
        private static readonly int[] Natural = { 0, 2, 4, 5, 7, 9, 11 };

        /// <summary>The order sharps enter a key signature — F C G D A E B — as letter indices.</summary>
        private static readonly int[] SharpOrder = { 3, 0, 4, 1, 5, 2, 6 };

        /// <summary>The order flats enter — B E A D G C F.</summary>
        private static readonly int[] FlatOrder = { 6, 2, 5, 1, 4, 0, 3 };

        private static readonly string[] LetterNames = { "C", "D", "E", "F", "G", "A", "B" };

        private readonly int[] _alteration;

        private StaffLetterMap(int signature, bool isMinor)
        {
            Signature = signature;
            IsMinor = isMinor;
            _alteration = new int[7];
            for (int i = 0; i < Math.Abs(signature) && i < 7; i++)
                _alteration[signature > 0 ? SharpOrder[i] : FlatOrder[i]] = signature > 0 ? 1 : -1;
        }

        /// <summary>No sharps or flats: the staff as the engraving draws it with no key signature.</summary>
        public static readonly StaffLetterMap CMajor = new(0, false);

        /// <summary>Sharps (positive) or flats (negative) in the key signature this map stands for.</summary>
        public int Signature { get; }

        /// <summary>
        /// True when the key the signature stands for is a minor key — the same sharps or
        /// flats, read from the relative minor (C minor and E♭ major share three flats). The
        /// letters are the same either way; the engraving draws the same glyph and only names
        /// the key by it (alphaTab's KeySignatureType).
        /// </summary>
        public bool IsMinor { get; }

        /// <summary>
        /// D408: the mode's letter and subscript the staff draws in place of this
        /// map's sharps and flats; null for a signature that draws its sharps and flats, or
        /// nothing. The letters a pitch is written on are this map's either way; only the
        /// drawing differs.
        /// </summary>
        public Notation.ChantModeMark? ModeMark { get; private init; }

        /// <summary>
        /// For a map with a <see cref="ModeMark"/>: the sharps (positive) or flats (negative)
        /// of the mode's own scale on its final, none for a mode on its own final (D Dorian 0,
        /// G Dorian one flat) — what the Notation shows in the letter's place while the left
        /// button is held on it (D408 tenth amendment). It is not <see cref="Signature"/>,
        /// which for a chant mode counts the contract's native B♭ too (D142): under the letter
        /// a note on that degree shows its own flat, as it does under a signature without it.
        /// </summary>
        public int? ModeSignature { get; private init; }

        /// <summary>The alteration the collection gives a letter (0 = C … 6 = B): +1 sharp, −1 flat, 0 natural.</summary>
        public int AlterationOf(int letter) => _alteration[letter];

        /// <summary>The map of a key signature with <paramref name="sharps"/> sharps; negative counts are flats.</summary>
        public static StaffLetterMap FromSignature(int sharps, bool isMinor = false)
            => sharps == 0 && !isMinor ? CMajor : new StaffLetterMap(Math.Clamp(sharps, -7, 7), isMinor);

        /// <summary>
        /// The map for a collection of seven pitch classes that is a rotation of the major
        /// scale; null when it is not one.
        /// </summary>
        public static StaffLetterMap? FromCollection(IEnumerable<int> pitchClasses)
        {
            var set = new HashSet<int>(pitchClasses.Select(Mod12));
            if (set.Count != 7) return null;
            for (int tonic = 0; tonic < 12; tonic++)
            {
                if (!Natural.All(n => set.Contains(Mod12(tonic + n)))) continue;
                int s = tonic * 7 % 12;                   // sharps when 1..5; 12 − s flats when 6..11
                return FromSignature(s == 0 ? 0 : s <= 5 ? s : s - 12);
            }
            return null;
        }

        /// <summary>The map for a governing pitch context: its seven-degree scale when it has one, else C major.</summary>
        public static StaffLetterMap For(PitchContext? context)
        {
            if (context == null) return CMajor;
            var cum = context.CumulativeSemitones;
            if (cum.Length != 7) return CMajor;
            return FromCollection(cum.Select(c => c + context.AnchorPitchClass)) ?? CMajor;
        }

        /// <summary>
        /// The map for a key-signature marker: a church mode as the contract of D142 gives it
        /// (<see cref="PitchContextResolver.TryFromKeySignature"/>); a major or minor key as its
        /// scale, the minor variants by the natural-minor collection, as the resolver spells
        /// them; anything without a diatonic collection as C major.
        /// </summary>
        public static StaffLetterMap ForKey(KeySignature key)
        {
            bool parsed = Enum.TryParse<ModeName>(key.Mode, ignoreCase: false, out var mode);
            bool isMinor = parsed && mode is ModeName.Minor or ModeName.Aeolian or ModeName.HarmonicMinor or ModeName.MelodicMinorAsc;
            var map = ForKeyCollection(key, parsed, mode);
            int signature = SpelledAsTheTonicIsNamed(map.Signature, key);
            return (isMinor && !map.IsMinor) || signature != map.Signature
                ? FromSignature(signature, isMinor || map.IsMinor)
                : map;
        }

        /// <summary>
        /// The map for an idiom signature (D414): the letters of the key it implies, and what
        /// it draws — its key's sharps and flats, a mode's letter (<see cref="ModeMark"/>),
        /// or, for the atonal marker, nothing on a staff of naturals. The signature draws itself
        /// on a surface that records the drawing into the map.
        /// </summary>
        public static StaffLetterMap ForSignature(IdiomSignature signature)
            => SignatureMaps.GetOrAdd(signature, static s =>
            {
                var surface = new LetterMapSurface();
                s.Draw(surface);
                return surface.Map;
            });

        /// <summary>
        /// Each signature's map, made once (D458 stage 2, 2026-11-11). A signature is an
        /// immutable value and a map never changes once made, so one map serves every reading;
        /// every note's spelling reads one, and making it afresh cost about 1 KB of garbage a
        /// note. The distinct signatures are a few dozen at most.
        /// </summary>
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<IdiomSignature, StaffLetterMap> SignatureMaps = new();

        // The surface an idiom signature draws itself on when the staff letters are made.
        private sealed class LetterMapSurface : ISignatureSurface
        {
            public StaffLetterMap Map { get; private set; } = CMajor;

            public void DrawKeyAccidentals(KeySignature key) => Map = ForKey(key);

            public void DrawModeLetter(LetteredModeSignature mode)
            {
                var map = ForKey(mode.Key);
                Map = new StaffLetterMap(map.Signature, map.IsMinor)
                {
                    ModeMark = Notation.ChantModeLetter.For(mode),
                    ModeSignature = Notation.KeySignatureSpelling.Fifths(mode.Key),
                };
            }
        }

        /// <summary>
        /// D404: the collection gives a key's sharps or flats only up to the enharmonic
        /// choice (six sharps or six flats; seven sharps or five flats). The tonic's own
        /// name settles it: of the counts twelve apart that stay within seven, the one
        /// nearest the count the name implies (its fifths as a major tonic, moved by the
        /// mode's distance from major) — F♯ major six sharps, G♭ major six flats, C♯ major
        /// seven sharps, C♭ major seven flats. A tie keeps the collection's count.
        /// </summary>
        private static int SpelledAsTheTonicIsNamed(int collectionSignature, KeySignature key)
        {
            int implied = key.TonicFifths + Notation.KeySignatureSpelling.ModeOffset(key.Mode);
            int best = collectionSignature;
            foreach (int candidate in new[] { collectionSignature - 12, collectionSignature + 12 })
            {
                if (candidate < -7 || candidate > 7) continue;
                if (Math.Abs(candidate - implied) < Math.Abs(best - implied)) best = candidate;
            }
            return best;
        }

        private static StaffLetterMap ForKeyCollection(KeySignature key, bool parsed, ModeName mode)
        {
            if (PitchContextResolver.TryFromKeySignature(key, out var ctx) && ctx != null && ctx.CumulativeSemitones.Length == 7)
                return For(ctx);
            if (!parsed) return CMajor;
            if (mode is ModeName.HarmonicMinor or ModeName.MelodicMinorAsc) mode = ModeName.Minor;
            if (KeyTheory.GetToneCount(mode) != 7) return CMajor;
            var steps = KeyTheory.GetSteps(mode);
            var pcs = new List<int>(7);
            int pc = key.TonicPitchClass;
            for (int i = 0; i < 7; i++)
            {
                pcs.Add(pc);
                if (i < steps.Length) pc += steps[i];
            }
            return FromCollection(pcs) ?? CMajor;
        }

        /// <summary>
        /// The map in force for a note of a composition: the key-signature marker on its
        /// channel, else on the master channel, else the governing context's mode (a melody
        /// resource, the idiom), else C major.
        /// </summary>
        public static StaffLetterMap Resolve(Composition? composition, int channel, ulong absChronon)
        {
            if (composition == null) return CMajor;
            var marker = composition.ChannelKeySignatureAt(channel, absChronon)
                         ?? composition.RootKeySignatureAt(absChronon);
            if (marker != null) return ForMarker(marker);
            return For(PitchContextResolver.Resolve(composition, channel, absChronon, out _));
        }

        /// <summary>Asset mode: the loaded melody asset's mode, else C major; sharps for a pitch
        /// outside it when the asset was saved preferring them (D475 second amendment).</summary>
        public static StaffLetterMap ResolveForAsset(MelodyAsset? asset)
        {
            var map = For(PitchContextResolver.ResolveForAsset(asset, out _));
            return asset?.ChromaticSpelling == ChromaticSpelling.Sharps ? map.PreferringSharps() : map;
        }

        /// <summary>
        /// True when a pitch outside the key, on a note naming no spelling of its own, is written
        /// sharp rather than flat (D475 second amendment, the key marker's
        /// <see cref="ZyKeySignature.ChromaticSpelling"/>).
        /// </summary>
        public bool PrefersSharps { get; private init; }

        /// <summary>The map for a key-signature marker: its signature's letters, with the
        /// marker's chromatic spelling (D475 second amendment).</summary>
        public static StaffLetterMap ForMarker(ZyKeySignature marker)
        {
            var map = ForSignature(marker.Signature);
            return marker.ChromaticSpelling == ChromaticSpelling.Sharps ? map.PreferringSharps() : map;
        }

        /// <summary>This map, writing a pitch outside it sharp; one copy per map, made once.</summary>
        public StaffLetterMap PreferringSharps()
        {
            if (PrefersSharps) return this;
            return _sharpsCopy ??= new StaffLetterMap(Signature, IsMinor) { ModeMark = ModeMark, ModeSignature = ModeSignature, PrefersSharps = true };
        }

        private StaffLetterMap? _sharpsCopy;

        /// <summary>
        /// Asset mode with the workspace in hand (D475): the key-signature marker in force on
        /// the asset's channel at the instant — the key asked when the asset was begun stands
        /// at its start — else the loaded melody asset's mode, else C major. Before D475 the
        /// workspace's own marker was never read, so the Notation drew every asset in C.
        /// </summary>
        public static StaffLetterMap ResolveForAsset(IEnumerable<Measure> measures, int channel, ulong absChronon, MelodyAsset? asset)
            => MarkerOnAsset(measures, channel, absChronon) is { } marker ? ForMarker(marker) : ResolveForAsset(asset);

        /// <summary>The key-signature marker in force on an asset's channel at the instant, or null.</summary>
        public static ZyKeySignature? MarkerOnAsset(IEnumerable<Measure> measures, int channel, ulong absChronon)
        {
            ZyKeySignature? latest = null;
            foreach (var measure in measures)
            {
                if (measure.StartTime > absChronon) break;
                var bar = measure.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var ev in bar.Events)
                {
                    if (ev is not ZyKeySignature k || k.Origin != ChronOrigin.Authored) continue;
                    if (k.AbsoluteStartTime > absChronon) continue;
                    if (latest == null || k.AbsoluteStartTime >= latest.AbsoluteStartTime) latest = k;
                }
            }
            return latest;
        }

        /// <summary>
        /// Where a pitch is written: its letter (0 = C … 6 = B), its octave (C4 is 60) and
        /// its accidental against the letter's natural (+1 sharp, −1 flat, 0 natural).
        /// </summary>
        public (int Letter, int Octave, int Offset) Place(int midi, Accidental spelling)
        {
            int pc = Mod12(midi);

            // In the collection: the letter that carries the pitch.
            for (int l = 0; l < 7; l++)
                if (Mod12(Natural[l] + _alteration[l]) == pc) return Finish(midi, l, _alteration[l]);

            // The natural of an altered letter: F♮ under a sharp F, B♮ under a flat B.
            for (int l = 0; l < 7; l++)
                if (_alteration[l] != 0 && Natural[l] == pc) return Finish(midi, l, 0);

            // A chromatic neighbour: the note's own spelling decides; a note naming none (natural)
            // takes the key's chromatic spelling, flats unless the marker says sharps (D475
            // second amendment).
            bool sharp = spelling is Accidental.Sharp or Accidental.DoubleSharp
                         || (PrefersSharps && spelling == Accidental.Natural);
            for (int l = 0; l < 7; l++)
            {
                int carried = Natural[l] + _alteration[l];
                if (sharp && Mod12(carried + 1) == pc) return Finish(midi, l, _alteration[l] + 1);
                if (!sharp && Mod12(carried - 1) == pc) return Finish(midi, l, _alteration[l] - 1);
            }

            // Not reached with single alterations; the nearest natural at or below.
            int below = 0;
            for (int l = 6; l >= 0; l--)
                if (Natural[l] <= pc) { below = l; break; }
            return Finish(midi, below, pc - Natural[below]);
        }

        private static (int, int, int) Finish(int midi, int letter, int offset)
        {
            int natural = midi - offset;                  // the letter's natural, as a MIDI number
            int octave = FloorDiv(natural, 12) - 1;
            return (letter, octave, offset);
        }

        /// <summary>
        /// The pitch <paramref name="steps"/> staff positions above (positive) or below the
        /// note: the destination letter's own pitch in the collection — the key's or the
        /// mode's inflection, the note's own accidental not carried along. Clamped to 0..127.
        /// </summary>
        public int Step(int midi, Accidental spelling, int steps)
        {
            var (letter, octave, _) = Place(midi, spelling);
            int absolute = octave * 7 + letter + steps;
            int newLetter = ((absolute % 7) + 7) % 7;
            int newOctave = (absolute - newLetter) / 7;
            return Math.Clamp(12 * (newOctave + 1) + Natural[newLetter] + _alteration[newLetter], 0, 127);
        }

        /// <summary>The name a pitch is written as under this map: "F♯4", "B♭3", "E4".</summary>
        public string NameOf(int midi, Accidental spelling)
        {
            var (letter, octave, offset) = Place(midi, spelling);
            string accidental = offset switch { 2 => "𝄪", 1 => "♯", -1 => "♭", -2 => "𝄫", _ => "" };
            return $"{LetterNames[letter]}{accidental}{octave}";
        }

        private static int Mod12(int v) => ((v % 12) + 12) % 12;

        private static int FloorDiv(int a, int b) => (int)Math.Floor(a / (double)b);
    }
}
