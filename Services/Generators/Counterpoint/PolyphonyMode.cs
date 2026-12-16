using System;
using Zylafaun.Models;

namespace Zylafaun.Services.Generators.Counterpoint
{
    /// <summary>
    /// The modes the counterpoint agent writes in (ruling C170, 2026-12-04, his "1." to
    /// "Aeolian and Ionian, each authentic and plagal, as modes of the polyphony style only"):
    /// the four modes of the chant idiom and, beside them, Aeolian and Ionian, which Palestrina
    /// writes. The chant idiom keeps its own four (<see cref="ChantMode"/>, D414 fourteenth
    /// amendment); this type is the polyphony style's alone. The first four members stand in
    /// the chant type's order, so a chant mode is the polyphony mode of the same number.
    /// </summary>
    public enum PolyphonyMode
    {
        Dorian,
        Phrygian,
        Lydian,
        Mixolydian,
        Aeolian,
        Ionian,
    }

    /// <summary>
    /// A mode asked of the counterpoint agent: its final by note name, one of the six modes,
    /// authentic or plagal. It draws nothing on a staff and is no marker; the marker that
    /// shows it on a staff is <see cref="AsMarker"/>, and the chant idiom's marker,
    /// <see cref="ChantModeSignature"/>, is read as this where the agent is handed a chant's mode.
    /// </summary>
    public sealed record PolyphonyModeSignature(int TonicLetter, int TonicAlteration, PolyphonyMode Mode, ModeAmbitus Ambitus)
    {
        /// <summary>The final and the mode as a key: the collection the notes are read and spelled in.</summary>
        public KeySignature Key => new(TonicLetter, TonicAlteration, Mode.ToString());

        /// <summary>The mode's name as the mode symbols spell it (D477 first amendment): the
        /// authentic mode by its bare name, its plagal mode under the Hypo- prefix.</summary>
        public string Name => NameOf(Mode, Ambitus);

        /// <summary>The final, the mode and its form, as a chant mode is named in a lane:
        /// "A Aeolian (authentic)", "A Hypoaeolian (plagal)".</summary>
        public string LaneName => Ambitus == ModeAmbitus.Plagal
            ? $"{Key.TonicName} {Name} (plagal)"
            : $"{Key.TonicName} {Mode} (authentic)";

        /// <summary>The mode's number in the count of twelve: Dorian 1 and Hypodorian 2 to
        /// Mixolydian 7 and Hypomixolydian 8 (the eight church modes), then Glarean's
        /// Aeolian 9 and Hypoaeolian 10, Ionian 11 and Hypoionian 12.</summary>
        public int Number => NumberOf(Mode, Ambitus);

        public static string NameOf(PolyphonyMode mode, ModeAmbitus ambitus)
            => ambitus == ModeAmbitus.Plagal ? "Hypo" + mode.ToString().ToLowerInvariant() : mode.ToString();

        public static int NumberOf(PolyphonyMode mode, ModeAmbitus ambitus)
            => 2 * (int)mode + 1 + (ambitus == ModeAmbitus.Plagal ? 1 : 0);

        /// <summary>The mode and its form a number of the twelve stands for; null for any
        /// other number.</summary>
        public static (PolyphonyMode Mode, ModeAmbitus Ambitus)? OfNumber(int? number)
            => number is int n and >= 1 and <= 12
                ? ((PolyphonyMode)((n - 1) / 2), n % 2 == 0 ? ModeAmbitus.Plagal : ModeAmbitus.Authentic)
                : null;

        /// <summary>The degree of the major scale the mode's final stands on, counted from 0:
        /// Ionian the first (0), Dorian the second, Phrygian the third, Lydian the fourth,
        /// Mixolydian the fifth, Aeolian the sixth (5).</summary>
        public static int MajorScaleDegreeOf(PolyphonyMode mode) => mode switch
        {
            PolyphonyMode.Dorian => 1,
            PolyphonyMode.Phrygian => 2,
            PolyphonyMode.Lydian => 3,
            PolyphonyMode.Mixolydian => 4,
            PolyphonyMode.Aeolian => 5,
            PolyphonyMode.Ionian => 0,
            _ => 1,
        };

        /// <summary>The mode's untransposed final as a pitch class: D, E, F, G, A, C.</summary>
        public static int UntransposedFinalOf(PolyphonyMode mode) => mode switch
        {
            PolyphonyMode.Dorian => 2,
            PolyphonyMode.Phrygian => 4,
            PolyphonyMode.Lydian => 5,
            PolyphonyMode.Mixolydian => 7,
            PolyphonyMode.Aeolian => 9,
            PolyphonyMode.Ionian => 0,
            _ => 2,
        };

        /// <summary>The polyphony mode of the same name as a chant mode.</summary>
        public static PolyphonyMode Of(ChantMode mode) => (PolyphonyMode)(int)mode;

        /// <summary>This mode as a key-signature marker holds it, drawn on the staff as its
        /// letter: the chant idiom's signature for that idiom's four modes, Glarean's for
        /// Aeolian and Ionian (D408 eighth amendment).</summary>
        public LetteredModeSignature AsMarker() => Mode switch
        {
            PolyphonyMode.Aeolian => new GlareanModeSignature(TonicLetter, TonicAlteration, GlareanMode.Aeolian, Ambitus),
            PolyphonyMode.Ionian => new GlareanModeSignature(TonicLetter, TonicAlteration, GlareanMode.Ionian, Ambitus),
            _ => new ChantModeSignature(TonicLetter, TonicAlteration, (ChantMode)(int)Mode, Ambitus),
        };

        /// <summary>A chant's mode, handed to the agent.</summary>
        public static implicit operator PolyphonyModeSignature?(ChantModeSignature? chant)
            => chant is null ? null : new PolyphonyModeSignature(chant.TonicLetter, chant.TonicAlteration, Of(chant.Mode), chant.Ambitus);
    }
}
