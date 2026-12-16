using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace PalestrinaAnalysis;

// Humdrum kern reading. One of the readers registered in CorpusSources.cs, and the only file
// besides that registration that this corpus needs — deleting both removes it entirely.
//
// WHAT THIS CORPUS IS. The Palestrina Masses encoded by John Miller and converted to Humdrum
// by Bret Aarden, distributed inside music21 as music21/corpus/palestrina: 1,318 movements
// across 101 Masses. Every file states that a licensing agreement must accompany it and cites
// an address that no longer resolves; the agreement was recovered from the Internet Archive
// on 2026-10-20 (non-commercial individual use, no redistribution — see ISS-161). It is
// measured here and never redistributed.
//
// WHAT THE ENCODING DOES AND DOES NOT CARRY, measured across all 1,318 files rather than
// assumed:
//   - Only **kern spines. No **text, **dynam or other exclusive interpretations.
//   - No spine splits or joins (*^, *v) anywhere, which is why this reader can walk each
//     spine independently instead of tracking a spine map.
//   - No chords: no data token in the corpus contains a space.
//   - Durations used: 0 (breve), 1, 1., 2, 2., 3, 3., 4, 4., 6, 8. All land on whole ticks
//     at 192 per quarter, so nothing here rounds.
//   - Meters: 4/2, 3/2, 2/2.
//   - Voice counts 3 to 8.
//   - NO EDITORIAL ACCIDENTAL MARKING OF ANY KIND. Not one 'i', 'X', 'x' or 'y' signifier in
//     any data token, and no !!!RDF record defining one. The corpus spells every note but
//     says nothing about which accidentals stood in the print and which an editor supplied.
//     So every altered note this reader produces carries AccidentalSource.Unknown, and
//     AccidentalSource.Written is never emitted. Reading Unknown as "not ficta" would be an
//     assertion the data does not support.

/// <summary>Reads the Miller/Aarden Humdrum kern Palestrina Masses.</summary>
public sealed class KernCorpusReader : ICorpusReader
{
    public const int TicksPerQuarter = 192;         // matches the MIDI corpus, and Positional.Tpq

    public CorpusProvenance Provenance { get; } = new(
        Name: "miller-aarden-kern",
        Description: "Humdrum kern encodings of the Masses; spelled, but marking no editorial ficta",
        FilePattern: "*.krn",
        SourceUrl: "https://github.com/cuthbertLab/music21/tree/master/music21/corpus/palestrina",
        LicenceStatus: "Miller licensing agreement, recovered 2026-10-20 (ISS-161): non-commercial individual use, no redistribution; measured, never redistributed",
        Redistributable: false);

    // c d e f g a b -> semitone above C, and -> letter index 0..6 used by NoteSpelling.
    static readonly Dictionary<char, int> LetterSemitone = new()
    { ['c'] = 0, ['d'] = 2, ['e'] = 4, ['f'] = 5, ['g'] = 7, ['a'] = 9, ['b'] = 11 };
    static readonly Dictionary<char, int> LetterIndex = new()
    { ['c'] = 0, ['d'] = 1, ['e'] = 2, ['f'] = 3, ['g'] = 4, ['a'] = 5, ['b'] = 6 };

    public Movement Read(string path, string root)
    {
        string[] lines = File.ReadAllLines(path);
        var refRecords = new Dictionary<string, string>();
        int headerIndex = -1;
        int spineCount = 0;

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line.StartsWith("!!!"))
            {
                int colon = line.IndexOf(':');
                if (colon > 3)
                {
                    string key = line[3..colon].Trim();
                    if (!refRecords.ContainsKey(key)) refRecords[key] = line[(colon + 1)..].Trim();
                }
            }
            else if (headerIndex < 0 && line.StartsWith("**"))
            {
                headerIndex = i;
                var fields = line.Split('\t');
                spineCount = fields.Length;
                foreach (var f in fields)
                    if (f != "**kern")
                        throw new InvalidDataException(
                            $"{Path.GetFileName(path)}: spine '{f}' is not **kern. This reader " +
                            "handles kern-only files, which is what the whole corpus was measured to be.");
            }
        }
        if (headerIndex < 0 || spineCount == 0)
            throw new InvalidDataException($"{Path.GetFileName(path)}: no **kern header line.");

        // Voice labels: the local-comment row (!Bassus, !Cantus, ...) if the file has one,
        // otherwise the *I instrument code. Both are per-spine and appear just under the header.
        string[] labels = new string[spineCount];
        for (int i = headerIndex + 1; i < lines.Length && lines[i].StartsWith('!') && !lines[i].StartsWith("!!"); i++)
        {
            var f = lines[i].Split('\t');
            for (int s = 0; s < spineCount && s < f.Length; s++)
                if (labels[s] is null && f[s].Length > 1) labels[s] = f[s][1..].Trim();
        }
        for (int i = headerIndex + 1; i < lines.Length && !IsData(lines[i]); i++)
        {
            if (!lines[i].StartsWith('*')) continue;
            var f = lines[i].Split('\t');
            for (int s = 0; s < spineCount && s < f.Length; s++)
                if (labels[s] is null && f[s].StartsWith("*I") && f[s].Length > 2) labels[s] = f[s][2..].Trim();
        }

        // The key signature, which is what separates mode from final (CorpusModel.Movement.Mode).
        // Read from the first `*k[...]` token in any spine, and CHECKED against every other spine
        // rather than assumed: the corpus was measured to have all spines agreeing in all 1,318
        // files, and a throw here is how that stops being an assumption.
        int? keyFlats = null;
        for (int i = headerIndex + 1; i < lines.Length && !IsData(lines[i]); i++)
        {
            if (!lines[i].StartsWith('*')) continue;
            foreach (var tok in lines[i].Split('\t'))
            {
                if (!tok.StartsWith("*k[") || !tok.EndsWith(']')) continue;
                string inner = tok[3..^1];
                int flats = inner.Count(c => c == '-');
                int sharps = inner.Count(c => c == '#');
                if (sharps > 0)
                    throw new InvalidDataException(
                        $"{Path.GetFileName(path)} line {i + 1}: key signature '{tok}' carries sharps. " +
                        "The Palestrina corpus was measured to use only cantus durus and cantus mollis; " +
                        "Movement.Mode's mapping does not cover sharp systems.");
                if (keyFlats is int prior && prior != flats)
                    throw new InvalidDataException(
                        $"{Path.GetFileName(path)} line {i + 1}: spines disagree about the key signature " +
                        $"({prior} flats then {flats}). Movement.Mode assumes one signature per movement.");
                keyFlats = flats;
            }
        }

        var timeSigs = new List<TimeSigEvent>();
        var spineNotes = new List<List<CorpusNote>>();

        for (int s = 0; s < spineCount; s++)
            spineNotes.Add(ReadSpine(lines, headerIndex, s, spineCount, path, s == 0 ? timeSigs : null));

        // Registral rank from mean sounding pitch, highest first. Ranking on the music rather
        // than on spine order or instrument label means a file that orders its spines unusually
        // is still ranked correctly, and no assumption about the encoding has to hold.
        var ordered = Enumerable.Range(0, spineCount)
            .Where(s => spineNotes[s].Count > 0)
            .OrderByDescending(s => spineNotes[s].Average(n => (double)n.Pitch))
            .ThenByDescending(s => s)
            .ToList();

        // Written score order, 0 = top staff. Kern puts the LOWEST voice in the LEFTMOST
        // spine (spine 0 = Bassus in every file of this corpus), so the written top-to-bottom
        // order is the spine order reversed, made dense over the sounding spines. This is the
        // reference frame the crossing battery (C55) measures against; the battery checks it
        // against mean-pitch order on every movement and reports the agreement rather than
        // assuming it.
        var soundingSpines = Enumerable.Range(0, spineCount).Where(s => spineNotes[s].Count > 0)
            .OrderByDescending(s => s).ToList();
        var scoreIndexBySpine = new Dictionary<int, int>();
        for (int i = 0; i < soundingSpines.Count; i++) scoreIndexBySpine[soundingSpines[i]] = i;

        var voices = new List<VoicePart>();
        for (int r = 0; r < ordered.Count; r++)
        {
            int s = ordered[r];
            voices.Add(new VoicePart
            {
                Name = string.IsNullOrWhiteSpace(labels[s]) ? $"spine{s + 1}" : labels[s],
                Channel = r + 1,
                Rank = r,
                Notes = spineNotes[s],
                ScoreIndex = scoreIndexBySpine[s],
            });
        }
        if (voices.Count == 0)
            throw new InvalidDataException($"{Path.GetFileName(path)}: no sounding notes in any spine.");

        string rel = Path.GetRelativePath(root, path);
        string mass = refRecords.TryGetValue("OPR", out var opr) ? opr : "(no OPR)";
        string title = refRecords.TryGetValue("OTL", out var otl) ? otl : "";

        return new Movement
        {
            RelPath = rel,
            Mass = mass,
            Name = Path.GetFileNameWithoutExtension(rel),
            Title = title,
            Division = TicksPerQuarter,
            KeySignatureFlats = keyFlats,
            Voices = voices,
            TimeSigs = timeSigs,
            LastOffTick = voices.SelectMany(v => v.Notes).Max(n => n.OffTick),
        };
    }

    static bool IsData(string line) =>
        line.Length > 0 && line[0] != '!' && line[0] != '*' && line[0] != '=';

    /// <summary>Walk one spine top to bottom, accumulating its own tick position. Null tokens
    /// are skipped because they mean the spine's current note is still sounding; barlines and
    /// interpretations carry no duration. Because the corpus has no spine splits, a spine's
    /// column index never moves, and its durations sum independently of every other spine.</summary>
    static List<CorpusNote> ReadSpine(
        string[] lines, int headerIndex, int spine, int spineCount, string path, List<TimeSigEvent>? timeSigs)
    {
        var notes = new List<CorpusNote>();
        long tick = 0;

        // An open tie: the note is emitted only when its final segment closes.
        bool tieOpen = false;
        long tieStart = 0;
        int tiePitch = 0;
        NoteSpelling? tieSpelling = null;

        for (int i = headerIndex + 1; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line.Length == 0 || line.StartsWith('!')) continue;

            var fields = line.Split('\t');
            if (fields.Length < spineCount) continue;
            string tok = fields[spine];

            if (line[0] == '*')
            {
                if (timeSigs is not null && tok.StartsWith("*M") && tok.Length > 2 && char.IsDigit(tok[2]))
                {
                    var parts = tok[2..].Split('/');
                    if (parts.Length == 2 && int.TryParse(parts[0], out int num) && int.TryParse(parts[1], out int den))
                        timeSigs.Add(new TimeSigEvent(tick, num, den));
                }
                continue;
            }
            if (line[0] == '=') continue;
            if (tok == "." || tok.Length == 0) continue;

            long dur = ParseDuration(tok, path, i + 1);

            if (tok.Contains('r'))                       // a rest: advance, emit nothing
            {
                if (tieOpen)
                    throw new InvalidDataException(
                        $"{Path.GetFileName(path)} line {i + 1}: a rest arrived inside an open tie.");
                tick += dur;
                continue;
            }

            var spelling = ParsePitch(tok, path, i + 1);
            int pitch = spelling.SoundingPitch;

            bool opens = tok.Contains('[');
            bool continues = tok.Contains('_');
            bool closes = tok.Contains(']');

            if (opens)
            {
                if (tieOpen)
                    throw new InvalidDataException(
                        $"{Path.GetFileName(path)} line {i + 1}: a tie opened while one was already open.");
                tieOpen = true; tieStart = tick; tiePitch = pitch; tieSpelling = spelling;
            }
            else if (continues || closes)
            {
                if (!tieOpen)
                    throw new InvalidDataException(
                        $"{Path.GetFileName(path)} line {i + 1}: tie continuation or close with no tie open.");
                if (pitch != tiePitch)
                    throw new InvalidDataException(
                        $"{Path.GetFileName(path)} line {i + 1}: tie joins {tiePitch} to {pitch}.");
            }
            else
            {
                notes.Add(new CorpusNote(spine + 1, pitch, tick, tick + dur, spelling));
            }

            tick += dur;

            if (closes && tieOpen)
            {
                notes.Add(new CorpusNote(spine + 1, tiePitch, tieStart, tick, tieSpelling));
                tieOpen = false; tieSpelling = null;
            }
        }

        if (tieOpen)
            throw new InvalidDataException($"{Path.GetFileName(path)}: spine {spine + 1} ends with an unclosed tie.");

        notes.Sort((a, b) => a.OnTick.CompareTo(b.OnTick));
        return notes;
    }

    /// <summary>The recip duration at the front of a token, in ticks. recip n is a note of
    /// 4/n quarters; 0 is the breve and 00 the longa. Each dot adds half of the preceding
    /// increment. Computed as an exact integer — every duration this corpus uses divides
    /// cleanly at 192 ticks per quarter.</summary>
    static long ParseDuration(string tok, string path, int lineNo)
    {
        int i = 0;
        while (i < tok.Length && !char.IsDigit(tok[i])) i++;
        int start = i;
        while (i < tok.Length && char.IsDigit(tok[i])) i++;
        if (i == start)
            throw new InvalidDataException($"{Path.GetFileName(path)} line {lineNo}: token '{tok}' has no duration.");
        string recip = tok[start..i];

        int dots = 0;
        for (int j = i; j < tok.Length && tok[j] == '.'; j++) dots++;

        long baseTicks;
        if (recip.All(c => c == '0'))
            baseTicks = 4L * TicksPerQuarter * (1L << recip.Length);     // 0 = breve, 00 = longa
        else
        {
            int n = int.Parse(recip);
            long numerator = 4L * TicksPerQuarter;
            if (numerator % n != 0)
                throw new InvalidDataException(
                    $"{Path.GetFileName(path)} line {lineNo}: duration {recip} does not divide {TicksPerQuarter} ticks per quarter.");
            baseTicks = numerator / n;
        }

        // base * (2^(dots+1) - 1) / 2^dots
        long scaled = baseTicks * ((1L << (dots + 1)) - 1);
        if (scaled % (1L << dots) != 0)
            throw new InvalidDataException(
                $"{Path.GetFileName(path)} line {lineNo}: dotted duration '{tok}' does not land on a whole tick.");
        return scaled >> dots;
    }

    /// <summary>The pitch of a token, as a spelling. Lowercase letters are middle octave and
    /// above (c = C4), uppercase below (C = C3, CC = C2); the letter repeats to move by the
    /// octave. '#' raises, '-' lowers. Every accidental gets AccidentalSource.Unknown, because
    /// this corpus marks no accidental as editorial or as original — see the note at the top
    /// of this file.</summary>
    static NoteSpelling ParsePitch(string tok, string path, int lineNo)
    {
        char letter = '\0';
        int count = 0;
        bool upper = false;
        foreach (char c in tok)
        {
            char lower = char.ToLowerInvariant(c);
            if (!LetterSemitone.ContainsKey(lower)) continue;
            if (letter == '\0') { letter = lower; upper = char.IsUpper(c); count = 1; }
            else if (lower == letter && char.IsUpper(c) == upper) count++;
            else break;
        }
        if (letter == '\0')
            throw new InvalidDataException($"{Path.GetFileName(path)} line {lineNo}: token '{tok}' has no pitch letter.");

        int alteration = tok.Count(c => c == '#') - tok.Count(c => c == '-');
        if (alteration < -2 || alteration > 2)
            throw new InvalidDataException($"{Path.GetFileName(path)} line {lineNo}: token '{tok}' alters by {alteration}.");

        int octave = upper ? 4 - count : 3 + count;
        var source = alteration == 0 ? AccidentalSource.None : AccidentalSource.Unknown;
        return new NoteSpelling(LetterIndex[letter], octave, alteration, source);
    }
}
