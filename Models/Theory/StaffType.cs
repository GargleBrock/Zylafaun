using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models.Theory
{
    /// <summary>
    /// The idioms a signature belongs to (D414 eighth amendment): for now Gregorian chant,
    /// atonal and tonality, all on the five-line staff; <see cref="None"/> for a signature
    /// that belongs to none of them (D414 twenty-fourth amendment: Aeolian, Ionian and
    /// Locrian until the mode-definition facility, ISS-248). Not the composition's
    /// <see cref="Pitch.Idiom"/>, which is its pitch-organization triple.
    /// </summary>
    public enum SignatureIdiom
    {
        Tonality,
        Chant,
        Atonal,
        None
    }

    /// <summary>
    /// A kind of staff (D414 second amendment: each idiom signature names its staff type, and
    /// each staff type knows how to draw itself). A channel holds one staff type for its
    /// whole length (sixth amendment) and accepts every idiom that uses it (eighth
    /// amendment). Each staff type lists the clefs it accepts (third amendment), and for each
    /// idiom on it the family of clefs that idiom shows (fifth and ninth amendments). Only
    /// the five-line staff exists so far; on the Notation tab its drawing is alphaTab's
    /// (second amendment, session's choice).
    /// </summary>
    public abstract class StaffType
    {
        /// <summary>The name the staff type is saved under.</summary>
        public abstract string Name { get; }

        /// <summary>How many lines the staff has.</summary>
        public abstract int LineCount { get; }

        /// <summary>Every clef a channel of this staff type may hold.</summary>
        public abstract IReadOnlyList<ClefType> Clefs { get; }

        /// <summary>The clefs an idiom on this staff shows, its clef family.</summary>
        public abstract IReadOnlyList<ClefType> ClefsOf(SignatureIdiom idiom);

        /// <summary>True when a channel of this staff type may hold the clef.</summary>
        public bool Accepts(ClefType clef) => Clefs.Contains(clef);

        /// <summary>The staff type saved under a name; the five-line staff for a file saved
        /// before staff types (D414), or a name this build does not know.</summary>
        public static StaffType FromName(string? name) => FiveLineStaff.Instance;

        public override string ToString() => Name;
    }

    /// <summary>
    /// The Western five-line staff: tonality, atonal and Gregorian chant all use it (D414
    /// eighth amendment). Its clefs are every <see cref="ClefType"/>. The chant idiom shows
    /// six of them, as G or F with +8 or −8 beside its mode letter (D408 second amendment);
    /// tonality and atonal share the family of treble, bass, the C clefs and their octave
    /// forms (ninth amendment); the percussion clefs belong to no idiom.
    /// </summary>
    public sealed class FiveLineStaff : StaffType
    {
        public static readonly FiveLineStaff Instance = new();

        private static readonly ClefType[] AllClefs = Enum.GetValues<ClefType>();

        private static readonly ClefType[] ChantFamily =
        {
            ClefType.TrebleG, ClefType.TrebleG_OctaveUp, ClefType.TrebleG_OctaveDown,
            ClefType.BassF, ClefType.BassF_OctaveUp, ClefType.BassF_OctaveDown
        };

        private static readonly ClefType[] TonalFamily =
            AllClefs.Where(c => c is not (ClefType.Percussion or ClefType.PercussionWithDrumMap)).ToArray();

        private FiveLineStaff() { }

        public override string Name => "FiveLine";

        public override int LineCount => 5;

        public override IReadOnlyList<ClefType> Clefs => AllClefs;

        public override IReadOnlyList<ClefType> ClefsOf(SignatureIdiom idiom) => idiom switch
        {
            SignatureIdiom.Chant => ChantFamily,
            SignatureIdiom.Tonality or SignatureIdiom.Atonal => TonalFamily,
            _ => AllClefs
        };
    }
}
