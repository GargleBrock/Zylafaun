using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace PalestrinaAnalysis;

// MIDI reading only. The corpus model these produce lives in CorpusModel.cs, and the registry
// that chooses between this reader and any other lives in CorpusSources.cs.

public sealed class RawTrack
{
    public string Name = "";
    public List<CorpusNote> Notes = new();
}

public sealed class ParsedMidi
{
    public int Format;
    public int Division;
    public List<RawTrack> Tracks = new();
    public List<TimeSigEvent> TimeSigs = new();
    public int StrayOffs;

    public static ParsedMidi Parse(string path)
    {
        byte[] d = File.ReadAllBytes(path);
        if (d.Length < 14 || d[0] != 'M' || d[1] != 'T' || d[2] != 'h' || d[3] != 'd')
            throw new InvalidDataException("no MThd");
        int hlen = U32(d, 4);
        var pm = new ParsedMidi { Format = U16(d, 8), Division = U16(d, 12) };
        int ntrks = U16(d, 10);
        int p = 8 + hlen;

        for (int t = 0; t < ntrks && p + 8 <= d.Length; t++)
        {
            string cid = Encoding.ASCII.GetString(d, p, 4);
            int clen = U32(d, p + 4);
            p += 8;
            int end = p + clen;
            if (cid != "MTrk") { p = end; continue; }

            var track = new RawTrack();
            long tick = 0;
            int running = -1;
            // open notes keyed by (channel, pitch) -> onset tick
            var open = new Dictionary<(int ch, int pitch), long>();

            while (p < end)
            {
                tick += VarLen(d, ref p);
                int status = d[p];
                if ((status & 0x80) != 0) p++;
                else status = running;

                if (status == 0xFF)
                {
                    int meta = d[p]; p++;
                    int mlen = VarLen(d, ref p);
                    if (meta == 0x03 && track.Name.Length == 0 && mlen > 0)
                        track.Name = Encoding.ASCII.GetString(d, p, mlen).Trim();
                    else if (meta == 0x58 && mlen >= 2)
                        pm.TimeSigs.Add(new TimeSigEvent(tick, d[p], 1 << d[p + 1]));
                    p += mlen;
                }
                else if (status == 0xF0 || status == 0xF7)
                {
                    int slen = VarLen(d, ref p);
                    p += slen;
                }
                else
                {
                    running = status;
                    int hi = status & 0xF0;
                    int ch = (status & 0x0F) + 1;
                    switch (hi)
                    {
                        case 0x90:
                        {
                            int pitch = d[p], vel = d[p + 1]; p += 2;
                            var key = (ch, pitch);
                            if (vel > 0)
                            {
                                if (open.TryGetValue(key, out long prevOn))
                                    track.Notes.Add(new CorpusNote(ch, pitch, prevOn, tick));
                                open[key] = tick;
                            }
                            else
                            {
                                if (open.TryGetValue(key, out long on))
                                {
                                    track.Notes.Add(new CorpusNote(ch, pitch, on, tick));
                                    open.Remove(key);
                                }
                                else pm.StrayOffs++;
                            }
                            break;
                        }
                        case 0x80:
                        {
                            int pitch = d[p]; p += 2;
                            var key = (ch, pitch);
                            if (open.TryGetValue(key, out long on))
                            {
                                track.Notes.Add(new CorpusNote(ch, pitch, on, tick));
                                open.Remove(key);
                            }
                            else pm.StrayOffs++;
                            break;
                        }
                        case 0xC0: case 0xD0: p += 1; break;
                        default: p += 2; break;
                    }
                }
            }
            p = end;
            // close anything left open at end of track
            foreach (var kv in open)
                track.Notes.Add(new CorpusNote(kv.Key.ch, kv.Key.pitch, kv.Value, tick));
            track.Notes.Sort((a, b) => a.OnTick.CompareTo(b.OnTick));
            pm.Tracks.Add(track);
        }
        pm.TimeSigs.Sort((a, b) => a.Tick.CompareTo(b.Tick));
        return pm;
    }

    static int U32(byte[] d, int o) => (d[o] << 24) | (d[o + 1] << 16) | (d[o + 2] << 8) | d[o + 3];
    static int U16(byte[] d, int o) => (d[o] << 8) | d[o + 1];
    static int VarLen(byte[] d, ref int p)
    {
        int v = 0; byte b;
        do { b = d[p++]; v = (v << 7) | (b & 0x7F); } while ((b & 0x80) != 0);
        return v;
    }
}

/// <summary>Reads the Learn Choral Music curated MIDI corpus — the 37 files the download
/// script fetches. MIDI records a pitch number and nothing about how that pitch was written,
/// so every note this reader produces has a null <see cref="CorpusNote.Spelling"/>.
///
/// THE TRANSCRIPTION IS NORMALIZED ON READ (2026-10-24, ISS-161, his decision "pool on those
/// terms"). Two conventions of this source were measured against the kern encodings of the five
/// Masses both sources hold (Tools\PalestrinaCorpus\SourceComparison, Results\SOURCE_COMPARISON.md):
///
///  1. It is a 4/4 transcription with the QUARTER carrying the original MINIM's function — half
///     the original values the kern corpus and every NoteValue threshold are stated in. The
///     kern/MIDI ratio of sounding time was 1.96–2.06 on all five Masses. Every tick is doubled
///     and every time signature's denominator halved (4/4 → 4/2, 3/4 → 3/2), so a MIDI movement
///     enters the corpus in original values like everything else. Before this, the one MIDI
///     movement in the merged corpus was measured with every threshold at twice its musical value.
///  2. It cuts 2.8% of its notes a 32nd (its own frame) short, leaving gaps between consecutive
///     notes of a voice that the kern corpus writes nowhere (kern: 0.00% of note pairs gapped
///     below a minim; MIDI: 4.1%). Those gaps moved time-weighted sonority shares by about 1.5
///     points and the minim share of notes by 3; closing every gap shorter than a semiminim
///     restored the minim share exactly and halved the sonority differences. So every such gap
///     is closed on read by extending the earlier note to the next onset. A gap of a semiminim or
///     more is left as the rest it is.
///
/// Neither step adds or removes a note, so the corpus's note, voice and movement counts are
/// unchanged by them. What they do NOT normalize: the source's written-out repeats (2.5% more
/// notes than kern on the same Masses), its performing-key transpositions (Papae Marcelli +2,
/// Sicut lilium +3 semitones), its editorial accidentals, and the short gaps of a semiminim to
/// a minim between different pitches that leave its phrase count 19% above kern's.</summary>
public sealed class MidiCorpusReader : ICorpusReader
{
    /// <summary>Original-value ticks per transcribed tick: the transcription's quarter is the
    /// original minim. Measured, not assumed — see the class summary.</summary>
    public const int OriginalValuesPerTranscribedQuarter = 2;

    /// <summary>A gap between consecutive notes of a voice shorter than this is a cut-short note,
    /// not a rest, and is closed on read. Stated as a note value in ORIGINAL values (ISS-164).</summary>
    public const long HealGapBelow = NoteValue.Semiminim;

    public CorpusProvenance Provenance { get; } = new(
        Name: "learnchoralmusic-midi",
        Description: "score-derived MIDI transcriptions, 37 curated movements; a halved 4/4 transcription, read in original values (ticks ×2) with gaps shorter than a semiminim closed (ISS-161, 2026-10-24)",
        FilePattern: "*.mid",
        SourceUrl: "https://www.learnchoralmusic.co.uk/",
        LicenceStatus: "terms not verified; measured but never redistributed",
        Redistributable: false);

    // Corpus channel scheme -> registral rank (0 = top). Ch 11 is the Missa Nasce second soprano.
    static readonly Dictionary<int, int> RankByChannel = new()
    { [1] = 0, [2] = 1, [11] = 1, [3] = 2, [4] = 3, [5] = 4, [6] = 5, [7] = 6, [8] = 7 };

    public Movement Read(string path, string root)
    {
        var pm = ParsedMidi.Parse(path);
        string rel = Path.GetRelativePath(root, path);
        const int Scale = OriginalValuesPerTranscribedQuarter;
        var voices = new List<VoicePart>();
        foreach (var tr in pm.Tracks)
        {
            if (tr.Notes.Count == 0) continue;
            int ch = tr.Notes[0].Channel;
            var notes = tr.Notes;
            // 1. Into original values: the transcribed quarter was the minim.
            for (int i = 0; i < notes.Count; i++)
                notes[i] = notes[i] with { OnTick = notes[i].OnTick * Scale, OffTick = notes[i].OffTick * Scale };
            // 2. Close the cut-short notes' gaps. The list is sorted by onset and strictly
            //    monophonic (the analyzer verifies 0 overlaps), so the next note's onset is the
            //    earliest the current one could have been meant to end.
            for (int i = 0; i + 1 < notes.Count; i++)
            {
                long gap = notes[i + 1].OnTick - notes[i].OffTick;
                if (gap > 0 && gap < HealGapBelow)
                    notes[i] = notes[i] with { OffTick = notes[i + 1].OnTick };
            }
            voices.Add(new VoicePart
            {
                Name = tr.Name.Length > 0 ? tr.Name : $"ch{ch}",
                Channel = ch,
                Rank = RankByChannel.TryGetValue(ch, out int r) ? r : 99,
                Notes = notes,
            });
        }
        voices.Sort((a, b) => a.Rank.CompareTo(b.Rank));
        // Written score order. The MIDI corpus's channel scheme IS the score order (channel 1
        // the top staff downward), so rank order and written order coincide here by
        // construction; the crossing battery's per-movement order check covers this reader too.
        for (int i = 0; i < voices.Count; i++) voices[i].ScoreIndex = i;

        // The time signatures, in original values: the transcription's 4/4 is the original 4/2.
        // A file declaring none was an implicit 4/4 of transcribed quarters, which is 4/2 here;
        // it is declared so that Movement.Locate does not fall back to a 4/4 of original
        // quarters, half a bar.
        var timeSigs = (pm.TimeSigs.Count == 0 ? new List<TimeSigEvent> { new(0, 4, 4) } : pm.TimeSigs)
            .Select(t => t.Den % Scale == 0
                ? new TimeSigEvent(t.Tick * Scale, t.Num, t.Den / Scale)
                : new TimeSigEvent(t.Tick * Scale, t.Num * Scale, t.Den))
            .ToList();

        return new Movement
        {
            RelPath = rel,
            // The immediately containing folder, not the whole relative path: the corpus root
            // may sit above several source folders, and the work is the nearest one.
            Mass = Path.GetFileName(Path.GetDirectoryName(rel)!.Replace('\\', '/')),
            Name = Path.GetFileNameWithoutExtension(rel),
            Division = pm.Division,       // ticks per quarter of the original-values frame, 192
            Voices = voices,
            TimeSigs = timeSigs,
            LastOffTick = voices.SelectMany(v => v.Notes).Max(n => n.OffTick),
        };
    }
}
