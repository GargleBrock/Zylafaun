using Zylafaun.Models;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Where a chant's breath marks fall (D462, his words 2026-11-07: "should a timed breath that
/// falls within a word or two of a cadence move onto the cadence itself? Yes. And they must fall
/// only after a note that is long compared to its two or three immediate predecessors. And we're
/// not using a timer ... It's actually breath time. It doesn't matter how many whole notes or
/// short notes. It's the time span which will have to be estimated").
/// <list type="bullet">
///   <item>A breath mark is a rest taken out of the end of the note it follows (his ruling
///         2026-08-13), the piece's time not moving; its length is the Phrase Subordinate row of
///         the Rest Lengths drawer (D468), a sixteenth at start.</item>
///   <item>Time is BREATH TIME: the seconds sung since the last rest or breath, at the
///         estimated tempo <see cref="EstimatedQuartersPerMinute"/>.</item>
///   <item>A breath is DUE when the sung time reaches the target. It falls only after a LONG
///         NOTE (<see cref="IsLongNote"/>): a note that can give up the breath and keep a dotted
///         eighth (a quarter or more for a sixteenth's breath), longer than each of the two notes
///         before it. Among the long notes
///         due before the ceiling the first at a join between words is taken, else the first
///         inside a word (a long melisma breathes inside the word, as a quarter bar does in the
///         chant books); with none before the ceiling, the first long note after it.</item>
///   <item>A cadence takes the breath. When the rest that ends the stretch comes no later than
///         the ceiling after the last breath, no mark is placed: the rest breathes. (Reckoned
///         in time, not words: the words of a semi-ornate chant run about eight seconds each,
///         so nearly every breath lies within two words of the next rest, and a word of a
///         melisma can run a minute.) Otherwise, where the breath would fall within
///         <see cref="WordsToCadence"/> words of a long note carrying a cadence mark, it moves
///         onto that note (no later than the ceiling, and no sooner after the last breath than
///         the cadence minimum).</item>
///   <item>A breath never falls on a stretch's last note: a rest or the end follows it.</item>
/// </list>
/// </summary>
internal static class BreathPlacement
{
    /// <summary>
    /// The tempo the breath time is reckoned at, in quarters a minute: the crotchet reference in
    /// force (<see cref="ChantTempo"/>, D479), the tempo the Diatonic Modal Monophony Studio writes
    /// on every chant melody it makes. It was a fixed 72 a minute before D479.
    /// </summary>
    public static double EstimatedQuartersPerMinute => ChantTempo.QuartersPerMinute;

    /// <summary>How near a cadence, in words, a breath moves onto it ("a word or two").</summary>
    public const int WordsToCadence = 2;

    /// <summary>Counters for probes: breaths placed, and how.</summary>
    [ThreadStatic] public static int BreathsPlaced, BreathsOnCadence, BreathsLeftToRest,
        BreathsInsideWord, BreathsPastCeiling, BreathsDueWithoutLongNote;

    /// <summary>Counter for probes: the breathing places made inside long phrases (D462 second
    /// amendment, <c>MetricSurfaceEmissionStrategy</c>).</summary>
    [ThreadStatic] public static int BreathingPlacesMade;

    /// <summary>Counter for probes: the breathing places made inside long words, at a syllable's
    /// end (D462 third amendment (4), <c>MetricSurfaceEmissionStrategy</c>).</summary>
    [ThreadStatic] public static int BreathingPlacesInsideWords;

    /// <summary>
    /// D462 second amendment (2026-12-07, his "1, build it."): whether the end of a word inside a
    /// phrase is a BREATHING PLACE — the word's last note held a written minim, a rest of the
    /// Phrase Subordinate length after it. With the rhythm page's switch on: the word is an
    /// ordinary word, <paramref name="notesSinceARealPause"/> (the notes in a row up to and with
    /// its last, since the last rest or note written a minim or longer) has reached
    /// <see cref="Structure.RhythmRealizationParameters.BreathingPlaceAfterNotes"/>, the word
    /// after it is not the phrase's last word (no pause stands right before the cadence word),
    /// and at least <see cref="Structure.RhythmRealizationParameters.BreathingPlaceNotesToPhraseEnd"/>
    /// notes remain before the phrase's end (nearer, the phrase's own cadence pauses soon enough).
    /// </summary>
    public static bool IsBreathingPlace(bool ordinaryWord, bool thePhrasesLastWordIsNext, int notesSinceARealPause,
        int notesToThePhrasesEnd, Structure.RhythmRealizationParameters rhythm)
        => rhythm.BreathingPlaces && rhythm.BreathingPlaceAfterNotes > 0 && ordinaryWord && !thePhrasesLastWordIsNext
           && notesSinceARealPause >= rhythm.BreathingPlaceAfterNotes
           && notesToThePhrasesEnd >= rhythm.BreathingPlaceNotesToPhraseEnd;

    /// <summary>A length in seconds at the estimated tempo.</summary>
    public static double Seconds(ulong chronons)
        => chronons / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE * 60.0 / EstimatedQuartersPerMinute;

    /// <summary>A time in seconds as a length in chronons at the estimated tempo.</summary>
    public static ulong Chronons(double seconds)
        => seconds <= 0 || !double.IsFinite(seconds)
            ? 0
            : (ulong)(seconds * EstimatedQuartersPerMinute / 60.0 * ChrononTime.CHRONONS_PER_QUARTER_NOTE);

    /// <summary>
    /// True when the note at <paramref name="index"/> is LONG against the notes before it: long
    /// enough to give up <paramref name="breathLength"/> and keep a dotted eighth (a quarter or
    /// more for a sixteenth's breath — the shortening stays slight, his word), and longer than
    /// each of the two notes before it within its stretch (no rest between).
    /// </summary>
    public static bool IsLongNote(IReadOnlyList<TimedPitchEntry> entries, int index, int stretchStart,
        ulong breathLength = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE)
    {
        var note = entries[index];
        ulong least = breathLength + ChrononTime.CHRONONS_PER_EIGHTH_NOTE + ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;
        if (note.IsRest || note.ChrononDuration < least)
            return false;
        if (index - 2 < stretchStart)
            return false;
        var a = entries[index - 1];
        var b = entries[index - 2];
        if (a.IsRest || b.IsRest)
            return false;
        return note.ChrononDuration > a.ChrononDuration && note.ChrononDuration > b.ChrononDuration;
    }

    /// <summary>
    /// The entries with their breath marks placed. <paramref name="wordOf"/> gives each entry's
    /// word (any value for a rest), <paramref name="cadenceMark"/> whether a note carries a
    /// cadence mark. A target of 0 places none. Each mark is <paramref name="breathLength"/>
    /// long (the Phrase Subordinate row, D468), at least a sixteenth.
    /// </summary>
    public static List<TimedPitchEntry> Place(IReadOnlyList<TimedPitchEntry> entries, IReadOnlyList<int> wordOf,
        IReadOnlyList<bool> cadenceMark, double targetSeconds, double maxSeconds, double minCadenceSeconds,
        ulong breathLength = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE)
    {
        breathLength = Math.Max(breathLength, ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE);
        ArgumentNullException.ThrowIfNull(entries);
        int n = entries.Count;
        var breathAfter = new bool[n];
        if (targetSeconds > 0 && wordOf.Count == n && cadenceMark.Count == n)
        {
            double ceiling = maxSeconds > 0 ? Math.Max(maxSeconds, targetSeconds) : double.PositiveInfinity;
            int s = 0;
            while (s < n)
            {
                if (entries[s].IsRest)
                {
                    s++;
                    continue;
                }
                int end = s;
                while (end + 1 < n && !entries[end + 1].IsRest)
                    end++;
                PlaceInStretch(entries, wordOf, cadenceMark, s, end, targetSeconds, ceiling, minCadenceSeconds, breathLength, breathAfter);
                s = end + 1;
            }
        }

        var placed = new List<TimedPitchEntry>(n + 8);
        for (int i = 0; i < n; i++)
        {
            var e = entries[i];
            if (!breathAfter[i])
            {
                placed.Add(e);
                continue;
            }
            placed.Add(e with { ChrononDuration = e.ChrononDuration - breathLength });
            placed.Add(new TimedPitchEntry(
                MidiPitch: TimedPitchEntry.RestPitch,
                ChrononStart: e.ChrononStart + e.ChrononDuration - breathLength,
                ChrononDuration: breathLength,
                AccentWeight: 0.0,
                TargetChannel: e.TargetChannel)
            {
                // The breath belongs to the word of the note it follows (ISS-076).
                ProgenitorLink = ProgenitorLink.ForTrailingRest(e.ProgenitorLink)
            });
        }
        return placed;
    }

    private static void PlaceInStretch(IReadOnlyList<TimedPitchEntry> e, IReadOnlyList<int> wordOf,
        IReadOnlyList<bool> cadenceMark, int first, int last, double target, double ceiling, double minCadence,
        ulong breathLength, bool[] breathAfter)
    {
        // The time sung by the end of each note, from the stretch's start.
        var at = new double[last - first + 1];
        double t = 0.0;
        for (int i = first; i <= last; i++)
        {
            t += Seconds(e[i].ChrononDuration);
            at[i - first] = t;
        }
        double T(int i) => at[i - first];
        bool Long(int i) => IsLongNote(e, i, first, breathLength);
        bool Join(int i) => i < last && wordOf[i] != wordOf[i + 1];

        double since = 0.0; // the time at the last breath
        int from = first;
        while (true)
        {
            // The rest that ends the stretch comes within breath time: it breathes.
            if (T(last) - since <= ceiling)
            {
                if (T(last) - since >= target)
                    BreathsLeftToRest++;
                return;
            }

            // The first note at whose end the breath is due.
            int due = -1;
            for (int i = from; i < last; i++)
                if (T(i) - since >= target) { due = i; break; }
            if (due < 0)
                return;

            // Where it would fall: the first long note before the ceiling at a word join, else
            // the first before the ceiling inside a word, else the first long note after it.
            int atJoin = -1, inWord = -1, late = -1;
            for (int i = due; i < last; i++)
            {
                if (!Long(i)) continue;
                if (T(i) - since <= ceiling)
                {
                    if (Join(i)) { atJoin = i; break; }
                    if (inWord < 0) inWord = i;
                }
                else
                {
                    if (inWord < 0) late = i;
                    break;
                }
            }
            int w = atJoin >= 0 ? atJoin : inWord >= 0 ? inWord : late;
            if (w < 0)
            {
                BreathsDueWithoutLongNote++;
                return;
            }

            // Onto the nearest long note carrying a cadence mark within reach.
            int cad = -1;
            for (int c = from; c < last; c++)
            {
                if (!cadenceMark[c] || !Long(c)) continue;
                if (Math.Abs(wordOf[c] - wordOf[w]) > WordsToCadence) continue;
                if (T(c) - since < minCadence) continue;
                if (c > w && T(c) - since > ceiling) continue;
                if (cad < 0 || Math.Abs(wordOf[c] - wordOf[w]) < Math.Abs(wordOf[cad] - wordOf[w]))
                    cad = c;
            }
            if (cad >= 0)
            {
                BreathsOnCadence++;
                w = cad;
            }
            else if (late == w)
            {
                BreathsPastCeiling++;
            }

            breathAfter[w] = true;
            BreathsPlaced++;
            if (!Join(w))
                BreathsInsideWord++;
            since = T(w);
            from = w + 1;
        }
    }
}
