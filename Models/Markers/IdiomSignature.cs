using System;
using Zylafaun.Models.Theory;

namespace Zylafaun.Models
{
    /// <summary>
    /// What a key-signature marker holds (D414 and its amendments, 2026-10-27 to 2026-10-29):
    /// an IDIOM SIGNATURE, the base of every system of giving contextual information about the
    /// notes that follow. Each idiom's signature is a kind of its own, with its own fields
    /// (first amendment). What every kind does (the first amendment's contract, the session's
    /// reading of his "etc."): it draws itself (<see cref="Draw"/>), it gives its name as the
    /// marker lane shows it (<see cref="LaneName"/>), it tells the notes that follow what it
    /// implies for them (<see cref="ImpliedKey"/>), and it names its idiom and its staff type
    /// (second amendment); it is saved and read by the composition file's mapper. The room it
    /// needs at a line's start is measured by the surface that draws it.
    ///
    /// <para>The kinds built (eighth amendment: only three idioms for now, the rest provided
    /// for): <see cref="TonalKeySignature"/>, <see cref="ChantModeSignature"/>,
    /// <see cref="AtonalSignature"/>; <see cref="GlareanModeSignature"/> for Aeolian and Ionian, modes
    /// of polyphony only (D408 eighth amendment); and <see cref="UnassignedModeSignature"/> for the
    /// modes that belong to none of these until the mode-definition facility exists (ISS-248,
    /// twenty-fourth amendment).</para>
    /// </summary>
    public abstract record IdiomSignature
    {
        /// <summary>The idiom the signature belongs to.</summary>
        public abstract SignatureIdiom Idiom { get; }

        /// <summary>The staff its notes are drawn on (second amendment): the five-line staff
        /// for every kind built.</summary>
        public virtual StaffType StaffType => FiveLineStaff.Instance;

        /// <summary>The signature as the marker lane names it: "E♭ Major", "D Hypodorian (plagal)", "Atonal".</summary>
        public abstract string LaneName { get; }

        /// <summary>
        /// The key the notes that follow are read and spelled in — the pitch collection and its
        /// default spelling; null for a signature that implies none (atonal: every note shows
        /// its own accidental, tenth amendment).
        /// </summary>
        public abstract KeySignature? ImpliedKey { get; }

        /// <summary>Draws the signature on a surface (the first amendment's "knows how to draw itself").</summary>
        public abstract void Draw(ISignatureSurface surface);

        /// <summary>The four chant modes (D414 fourteenth amendment: the eight original
        /// Gregorian modes, each authentic or plagal).</summary>
        public static bool IsChantMode(string? mode) => Enum.TryParse<ChantMode>(mode, ignoreCase: false, out _);

        /// <summary>The modes drawn as a letter, each authentic or plagal: the four chant modes,
        /// and Aeolian and Ionian (D408 eighth amendment).</summary>
        public static bool IsLetteredMode(string? mode)
            => IsChantMode(mode) || Enum.TryParse<GlareanMode>(mode, ignoreCase: false, out _);

        /// <summary>Tonality's modes: Major and Minor (twelfth amendment), Minor with its
        /// ascending, descending and harmonic forms (session's reading).</summary>
        public static bool IsTonalMode(string? mode) =>
            mode is "Major" or "Minor" or "MinorAscending" or "MinorDescending" or "HarmonicMinor";

        /// <summary>
        /// The signature a key names: a tonal key for Major and Minor; a chant mode for Dorian,
        /// Phrygian, Lydian and Mixolydian, authentic unless told otherwise (twelfth amendment:
        /// a church mode saved without either opens as authentic); one of Glarean's for Aeolian and
        /// Ionian, authentic unless told otherwise (D408 eighth amendment); an unassigned mode for
        /// any other (Locrian, Phrygian dominant).
        /// </summary>
        public static IdiomSignature FromKey(KeySignature key, ModeAmbitus ambitus = ModeAmbitus.Authentic)
        {
            if (IsTonalMode(key.Mode)) return new TonalKeySignature(key);
            if (Enum.TryParse<ChantMode>(key.Mode, ignoreCase: false, out var mode))
                return new ChantModeSignature(key.TonicLetter, key.TonicAlteration, mode, ambitus);
            if (Enum.TryParse<GlareanMode>(key.Mode, ignoreCase: false, out var glarean))
                return new GlareanModeSignature(key.TonicLetter, key.TonicAlteration, glarean, ambitus);
            return new UnassignedModeSignature(key);
        }
    }

    /// <summary>
    /// What a signature draws on (D414 first amendment: a drawing surface of our own rather
    /// than WPF's, so a caller with no window can still make, read and save signatures, D78).
    /// The Notation tab's surface turns these into the engraving.
    /// </summary>
    public interface ISignatureSurface
    {
        /// <summary>The sharps and flats of the key's collection.</summary>
        void DrawKeyAccidentals(KeySignature key);

        /// <summary>A mode's letter with its subscript A or P (D408), in the key signature's
        /// place after the staff's own clef sign (D408 sixth amendment).</summary>
        void DrawModeLetter(LetteredModeSignature mode);
    }

    /// <summary>The four modes of the Gregorian chant idiom (D414 fourteenth amendment).</summary>
    public enum ChantMode
    {
        Dorian,
        Phrygian,
        Lydian,
        Mixolydian
    }

    /// <summary>
    /// The two modes Glarean added in 1547, which Palestrina writes and Gregorian chant does not
    /// have (D414 thirteenth and fourteenth amendments; ruling C170).
    /// </summary>
    public enum GlareanMode
    {
        Aeolian,
        Ionian
    }

    /// <summary>
    /// A mode as authentic or plagal (D408). Always one of the two (D414 twelfth
    /// amendment); a marker saved without either opens as authentic.
    /// </summary>
    public enum ModeAmbitus
    {
        Authentic,
        Plagal
    }

    /// <summary>Tonality's signature: a major or minor key, drawn as its sharps and flats.</summary>
    public sealed record TonalKeySignature(KeySignature Key) : IdiomSignature
    {
        public override SignatureIdiom Idiom => SignatureIdiom.Tonality;
        public override string LaneName => $"{Key.TonicName} {Key.Mode}";
        public override KeySignature? ImpliedKey => Key;
        public override void Draw(ISignatureSurface surface) => surface.DrawKeyAccidentals(Key);
    }

    /// <summary>
    /// A mode drawn as a letter in the key signature's place (D408 and its amendments): a final
    /// by its note name, the mode, and authentic or plagal. Every staff that stands in one shows
    /// the letter, whatever sounds with it, and in a modal piece all staves share the same one
    /// (D408 seventh amendment). Two kinds: <see cref="ChantModeSignature"/>, the chant idiom's
    /// four modes, and <see cref="GlareanModeSignature"/>, Aeolian and Ionian, for polyphony only
    /// (D408 eighth amendment).
    /// </summary>
    public abstract record LetteredModeSignature(int TonicLetter, int TonicAlteration, ModeAmbitus Ambitus) : IdiomSignature
    {
        /// <summary>The mode's base name, the same for authentic and plagal ("Dorian", "Aeolian").</summary>
        public abstract string BaseName { get; }

        /// <summary>The final and the mode as a key: the collection the notes are read and spelled in.</summary>
        public KeySignature Key => new(TonicLetter, TonicAlteration, BaseName);

        /// <summary>The mode's full name: the plagal form takes "Hypo" (Hypodorian, Hypoaeolian).</summary>
        public string FullName => Ambitus == ModeAmbitus.Plagal ? "Hypo" + BaseName.ToLowerInvariant() : BaseName;

        public override string LaneName =>
            $"{Key.TonicName} {FullName} ({(Ambitus == ModeAmbitus.Plagal ? "plagal" : "authentic")})";

        public override KeySignature? ImpliedKey => Key;

        public override void Draw(ISignatureSurface surface) => surface.DrawModeLetter(this);
    }

    /// <summary>
    /// The Gregorian chant idiom's signature: a final by its note name, one of the four modes,
    /// and authentic or plagal.
    /// </summary>
    public sealed record ChantModeSignature(int TonicLetter, int TonicAlteration, ChantMode Mode, ModeAmbitus Ambitus)
        : LetteredModeSignature(TonicLetter, TonicAlteration, Ambitus)
    {
        public override SignatureIdiom Idiom => SignatureIdiom.Chant;
        public override string BaseName => Mode.ToString();
    }

    /// <summary>
    /// An Aeolian or Ionian signature, authentic or plagal, drawn as the letter A or I (D408
    /// eighth amendment, his "yes, give them the letters A and I", 2026-12-11). For polyphony
    /// only: the chant idiom keeps its eight Gregorian modes (D414 fourteenth amendment), so
    /// this belongs to none of the three idioms, as D414 twenty-fourth amendment left the two.
    /// </summary>
    public sealed record GlareanModeSignature(int TonicLetter, int TonicAlteration, GlareanMode Mode, ModeAmbitus Ambitus)
        : LetteredModeSignature(TonicLetter, TonicAlteration, Ambitus)
    {
        public override SignatureIdiom Idiom => SignatureIdiom.None;
        public override string BaseName => Mode.ToString();
    }

    /// <summary>
    /// The atonal idiom's signature (D414 eleventh amendment): a marker of its own that draws
    /// nothing on the staff and is named "Atonal" in the marker lane. It implies no key; the
    /// notes under it show their own accidentals by the ordinary bar-line rule (tenth amendment).
    /// </summary>
    public sealed record AtonalSignature : IdiomSignature
    {
        public override SignatureIdiom Idiom => SignatureIdiom.Atonal;
        public override string LaneName => "Atonal";
        public override KeySignature? ImpliedKey => null;
        public override void Draw(ISignatureSurface surface) { }
    }

    /// <summary>
    /// A mode that belongs to none of the three idioms until the mode-definition facility
    /// exists (ISS-248; D414 thirteenth, fourteenth and twenty-fourth amendments): Locrian and
    /// the Phrygian dominant mode (session's reading); Aeolian and Ionian left it for
    /// <see cref="GlareanModeSignature"/> (D408 eighth amendment). Kept in the marker
    /// window and drawn as its scale's sharps and flats; it takes tonality's clef family.
    /// </summary>
    public sealed record UnassignedModeSignature(KeySignature Key) : IdiomSignature
    {
        public override SignatureIdiom Idiom => SignatureIdiom.None;
        public override string LaneName => $"{Key.TonicName} {Key.Mode}";
        public override KeySignature? ImpliedKey => Key;
        public override void Draw(ISignatureSurface surface) => surface.DrawKeyAccidentals(Key);
    }
}
