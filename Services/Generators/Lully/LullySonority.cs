namespace Zylafaun.Services.Generators.Lully;

/// <summary>
/// What sounds together on a beat, as the notes above the bass (ruling D608 eighth amendment, "it's a major thirteenth in
/// root position. I don't believe that's right"): each by its letter, 1 to 7, and by how far it lies from the major
/// scale's note, "b3 5 b7". Octaves, and how often a note is doubled, are left out.
/// </summary>
public static class LullySonority
{
    private static readonly int[] Major = { 0, 2, 4, 5, 7, 9, 11 };
    private static readonly string[] Signs = { "bb", "b", "", "#", "##" };

    /// <summary>One note above the bass as one bit; none for the bass's own note.</summary>
    public static ulong Bit(LullyPitch bass, LullyPitch note)
    {
        int letter = (((note.Step - bass.Step) % 7) + 7) % 7;
        int off = ((((note.Midi - bass.Midi - Major[letter]) % 12) + 18) % 12) - 6;
        return letter == 0 && off == 0 ? 0 : 1UL << ((letter * 5) + Math.Clamp(off, -2, 2) + 2);
    }

    public static string Name(ulong sonority) => string.Join(" ",
        Enumerable.Range(0, 35).Where(i => (sonority >> i & 1) != 0).Select(i => Signs[i % 5] + ((i / 5) + 1)));

    public static ulong Read(string name)
    {
        ulong sonority = 0;
        foreach (string note in name.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            sonority |= 1UL << (((note[^1] - '1') * 5) + Array.IndexOf(Signs, note[..^1]));
        return sonority;
    }
}
