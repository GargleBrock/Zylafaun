namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// The type an attribute belongs to — ONE per attribute (his ruling 2026-10-22,
    /// D394, which replaced the 64 unnamed membership slots; named AttributeCategory
    /// until his order of 2026-10-23 renamed it AttributeType). The set is fixed at
    /// compile time; it is not edited while the program runs.
    /// <para>
    /// The members after <see cref="Undefined"/> are the asset types he kept from the
    /// full list on 2026-10-23. Types that are not asset types are still to be named
    /// by him and are appended when he does. Save files write a type by its NAME, so
    /// inserting or reordering members never repoints a saved attribute; a name the
    /// enum no longer holds reads back as Undefined.
    /// </para>
    /// </summary>
    public enum AttributeType
    {
        /// <summary>No type given.</summary>
        Undefined = 0,

        Meters,
        Cadences,
        Melodies,
        Rhythms,
        CounterpointAgents,
        Tunings,
        RhythmicCells,

        // The four sub-folders of Musica Semina; the folder itself is not a type.
        Motifs,
        Rows,

        /// <summary>Idée Fixe — the identifier cannot carry the accent.</summary>
        IdeeFixe,

        Leitmotifs,

        /// <summary>
        /// The first type that is not an asset type, appended at his order of
        /// 2026-11-04 ("Add Idiomatic", D442): an attribute belonging to an idiom.
        /// </summary>
        Idiomatic,

        /// <summary>
        /// MIDI, appended at his order of 2026-11-06 (D459): its values are MIDI's, whole
        /// numbers from 0 to 127, entered as int64 or int64Range only
        /// (<see cref="AttributeValueRules"/>).
        /// </summary>
        Midi,
    }
}
