using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace PalestrinaAnalysis;

// The corpus model, with nothing in it that knows what file format the notes were read from.
// MIDI reading lives in Midi.cs; the source registry that chooses a reader lives in
// CorpusSources.cs. Split out of Midi.cs on 2026-08-15 so a second reader can be added, and
// removed again, without touching the analyzers.

/// <summary>Where a note's accidental came from. This describes PROVENANCE only, and is
/// meaningful solely on a note that has a spelling at all — a note with no spelling carries
/// <c>Spelling == null</c> and no <see cref="AccidentalSource"/> of any kind.
///
/// The distinction that matters here: knowing an accidental is present is not the same as
/// knowing who put it there. An encoding can spell every note exactly and still say nothing
/// about which accidentals stood in the print and which an editor supplied. The
/// Miller/Aarden kern corpus is precisely that case — it spells fully and marks no ficta, so
/// its altered notes are <see cref="Unknown"/>, never <see cref="Written"/>.</summary>
public enum AccidentalSource
{
    /// <summary>An accidental is present and the source does not say where it came from.
    /// NOT the same as "no accidental" — the note is altered, the provenance is unstated.</summary>
    Unknown = 0,
    /// <summary>No accidental on this note. Knowable from any fully spelled encoding.</summary>
    None,
    /// <summary>An accidental the source states was written in the original itself. Only an
    /// encoding that distinguishes original from editorial may produce this.</summary>
    Written,
    /// <summary>An accidental the source states was supplied by an editor — musica ficta.
    /// Requires an encoding that marks ficta; no reader in this tool produces it today.</summary>
    Editorial,
}

/// <summary>How a note was written, as distinct from what pitch it sounds. Letter is 0 = C
/// through 6 = B; Octave is scientific, so middle C is letter 0 octave 4; Alteration is in
/// semitones, -2 through +2. Null on any note read from a format that cannot say.</summary>
public sealed record NoteSpelling(int Letter, int Octave, int Alteration, AccidentalSource Source)
{
    static readonly int[] LetterSemitone = { 0, 2, 4, 5, 7, 9, 11 };   // C D E F G A B
    static readonly char[] LetterName = { 'C', 'D', 'E', 'F', 'G', 'A', 'B' };

    /// <summary>The MIDI pitch number this spelling sounds. Compared against the note's own
    /// Pitch by the readers, so a spelling that contradicts its note is caught at load.</summary>
    public int SoundingPitch => (Octave + 1) * 12 + LetterSemitone[Letter] + Alteration;

    /// <summary>Diatonic step number, C0 = 0, ascending by letter. Lets two spellings be
    /// compared as intervals of a second, third and so on regardless of alteration — which is
    /// the whole reason for keeping spelling.</summary>
    public int DiatonicStep => Octave * 7 + Letter;

    public string Name =>
        $"{LetterName[Letter]}{Alteration switch { -2 => "bb", -1 => "b", 0 => "", 1 => "#", 2 => "x", _ => "?" }}{Octave}";

    public override string ToString() => Name;
}

/// <summary>One sounded note. Channel is 1-based; a reader for a format with no channels
/// assigns it from voice order. Ticks are absolute from the start of the movement. Spelling
/// is null when the source format cannot express it.</summary>
public sealed record CorpusNote(
    int Channel,
    int Pitch,
    long OnTick,
    long OffTick,
    NoteSpelling? Spelling = null)
{
    public long Dur => OffTick - OnTick;

    /// <summary>True when this note's accidental was supplied by an editor rather than written
    /// in the source. Always false for a corpus read from MIDI, which cannot say — so any
    /// analysis that branches on this must also handle <see cref="Spelling"/> being null, and
    /// report how many notes it could not classify.</summary>
    public bool IsEditorialAccidental => Spelling?.Source == AccidentalSource.Editorial;
}

public sealed record TimeSigEvent(long Tick, int Num, int Den);

/// <summary>A run of notes in one voice with no internal rest at or above the phrase-gap threshold.</summary>
public sealed class Phrase
{
    public int StartIndex, EndIndex;          // inclusive indices into the voice's note list
    public long StartTick, LastOnsetTick, EndTick;
    public int NoteCount => EndIndex - StartIndex + 1;

    /// <summary>Normalized position of an onset within the phrase: 0 = first onset, 1 = last onset.</summary>
    public double PositionOf(long onsetTick) =>
        LastOnsetTick == StartTick ? 0.5 : (onsetTick - StartTick) / (double)(LastOnsetTick - StartTick);
}

/// <summary>Note values in ticks, at the corpus's 192 ticks per quarter.
///
/// EVERY threshold in either analyzer is stated as one of these and converted here, once.
/// ISS-164 is why: thresholds had been written as bare tick literals chosen when the corpus was
/// a 4/4 transcription with the quarter carrying the minim's function. When the corpus moved to
/// original mensural values the same tick count became half the musical value it was, silently,
/// and one measurement died of it. A bare tick literal in analyzer code is a defect; name the
/// note value instead.
///
/// The names are the mensural ones because the corpus is notated in them: the MINIM is the
/// tactus and the suspension unit, the SEMIMINIM is what the transcription called a quarter.</summary>
public static class NoteValue
{
    public const long Tpq = 192;              // ticks per quarter, constant across the corpus
    public const long Fusa = Tpq / 2;         //   96 — the quaver
    public const long Semiminim = Tpq;        //  192 — the crotchet
    public const long Minim = 2 * Tpq;        //  384 — the tactus, the suspension unit
    public const long Semibreve = 4 * Tpq;    //  768
    public const long Breve = 8 * Tpq;        // 1536 — one bar of 4/2
    public const long Long = 16 * Tpq;        // 3072 — two bars

    /// <summary>The same tick count read in the OLD 4/4 transcription's units. Use it only to
    /// state what a pre-2026-08-16 threshold used to mean, never to set a new one.</summary>
    public static long AsTranscribed(long originalValueTicks) => originalValueTicks / 2;
}

public sealed class VoicePart
{
    public required string Name;
    public required int Channel;
    public required int Rank;                 // registral rank from the corpus channel scheme, 0 = top
    public required List<CorpusNote> Notes;   // sorted by onset, strictly monophonic
    public List<Phrase> Phrases = new();

    /// <summary>Voice position WITHIN ITS OWN MOVEMENT — "outer-top", "internal" or
    /// "outer-bottom" — assigned by <see cref="Movement.AssignVoicePositions"/> from registral
    /// order, not from <see cref="Rank"/>.
    ///
    /// This is the grouping every per-voice report must use, and Rank is not (ISS-162). Rank
    /// comes from the old MIDI corpus's fixed channel scheme, so in a four-voice MIDI movement
    /// the lowest voice is rank 3 and only 53 of 1,319 movements carry a rank-6 voice at all: a
    /// bucket named for a rank describes a rank, never a voice function. Position is defined for
    /// every movement whatever its voice count. A one-voice movement is "outer-top".</summary>
    public string Position = "";

    /// <summary>The voice's place in the WRITTEN voice list, 0 = the top staff of the score,
    /// dense over the movement's sounding voices. Stamped by each READER from what its format
    /// states — kern from spine order (this corpus writes its lowest voice in the leftmost
    /// spine, verified on every file by the crossing battery's order check), MIDI from the
    /// fixed channel scheme — so no analysis derives it, and none can derive it differently
    /// (the ISS-162 lesson).
    ///
    /// Distinct from <see cref="Rank"/>, which orders voices by MEAN SOUNDING PITCH. The two
    /// disagree exactly where voices interleave, and voice CROSSING is precisely the
    /// disagreement between written order and sounding order at an instant — so the crossing
    /// battery (C55) keys on this and never on Rank. -1 only if a reader failed to stamp it.</summary>
    public int ScoreIndex = -1;

    public CorpusNote? NoteAt(long tick)
    {
        int i = IndexOfNoteAt(tick);
        return i < 0 ? null : Notes[i];
    }

    /// <summary>Index of the note sounding at tick (OnTick &lt;= tick &lt; OffTick), or -1.</summary>
    public int IndexOfNoteAt(long tick)
    {
        int lo = 0, hi = Notes.Count - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (Notes[mid].OnTick > tick) hi = mid - 1;
            else lo = mid + 1;
        }
        // hi = last note with OnTick <= tick
        if (hi >= 0 && Notes[hi].OffTick > tick) return hi;
        return -1;
    }

    public Phrase? PhraseContaining(long tick)
    {
        foreach (var ph in Phrases)
            if (tick >= ph.StartTick && tick <= ph.EndTick) return ph;
        return null;
    }

    public Phrase? PhraseOfNoteIndex(int idx)
    {
        foreach (var ph in Phrases)
            if (idx >= ph.StartIndex && idx <= ph.EndIndex) return ph;
        return null;
    }

    public void BuildPhrases(long gapThreshold)
    {
        Phrases.Clear();
        if (Notes.Count == 0) return;
        int start = 0;
        for (int i = 1; i <= Notes.Count; i++)
        {
            bool split = i == Notes.Count || (Notes[i].OnTick - Notes[i - 1].OffTick) >= gapThreshold;
            if (split)
            {
                Phrases.Add(new Phrase
                {
                    StartIndex = start,
                    EndIndex = i - 1,
                    StartTick = Notes[start].OnTick,
                    LastOnsetTick = Notes[i - 1].OnTick,
                    EndTick = Notes[i - 1].OffTick,
                });
                start = i;
            }
        }
    }
}

public sealed class Movement
{
    public required string RelPath;
    public required string Mass;
    public required string Name;
    public required int Division;
    public required List<VoicePart> Voices;   // sorted by Rank
    public required List<TimeSigEvent> TimeSigs;
    public long LastOffTick;
    public int FinalPc = -1;                  // pitch class of the concluding sonority's foundation

    /// <summary>Flats in the movement's key signature as the SOURCE states it: 0 for cantus
    /// durus (`*k[]`), 1 for cantus mollis (`*k[b-]`). Null when the source states none at all,
    /// which is every MIDI movement. Stored, not derived — it is a fact the encoding carries.
    ///
    /// Every one of the 1,318 kern movements declares one, and all spines within a movement
    /// agree; the corpus uses only these two systems.</summary>
    public int? KeySignatureFlats;

    /// <summary>C91 (2026-09-06): the in-app harmonic-cogency measuring service declares mode
    /// and final as explicit arguments (his ruling), including transposed finals the derived
    /// mapping below cannot express — Dorian on A is Dorian, whatever signature would spell it.
    /// Set ONLY by that service's adapter; every corpus reader leaves it null and the derived
    /// mapping stands untouched.</summary>
    public string? ModeOverride;

    /// <summary>The mode, DERIVED from <see cref="FinalPc"/> and <see cref="KeySignatureFlats"/>
    /// — never stored, because the final is not known until the concluding sonority is measured
    /// and because the mapping is an interpretation the reader may want to change. "unclassified"
    /// when the pair is not one the practice uses, "unknown" when the source states no signature.
    ///
    /// FINAL ALONE IS NOT MODE, and reporting by final is what this replaces: G with no flat is
    /// Mixolydian and G with one flat is Dorian transposed, so a bucket keyed on the final pooled
    /// 300 movements of one mode with 202 of another — two modes from opposite triad-quality
    /// families averaged together (ISS-166 / heuristics §6.2).
    ///
    /// Cantus mollis transposes the system down a fifth, so the systematic reading of one flat is
    /// G=Dorian, A=Phrygian, B♭=Lydian, C=Mixolydian, D=Aeolian. **F with one flat is the ruled
    /// exception**: the user ruled 2026-08-16 that it is mode 5/6 as actually practiced — Lydian
    /// with the customary B♭ — and NOT Ionian transposed to F. That ruling moves 164 movements,
    /// which is the difference between Lydian being the corpus's emptiest bucket and its
    /// fourth-largest.</summary>
    public string Mode
    {
        get
        {
            if (ModeOverride is not null) return ModeOverride;
            if (KeySignatureFlats is not int flats) return "unknown";
            if (FinalPc < 0) return "unclassified";
            return (flats, FinalPc) switch
            {
                (0, 2) => "Dorian",
                (0, 4) => "Phrygian",
                (0, 5) => "Lydian",
                (0, 7) => "Mixolydian",
                (0, 9) => "Aeolian",
                (0, 0) => "Ionian",
                (1, 7) => "Dorian",
                (1, 9) => "Phrygian",
                (1, 10) => "Lydian",
                (1, 0) => "Mixolydian",
                (1, 2) => "Aeolian",
                (1, 5) => "Lydian",      // the ruled exception — see above
                _ => "unclassified",
            };
        }
    }

    /// <summary>The two triad-quality families the modes fall into, measured rather than
    /// assumed: Lydian 72.7% / Mixolydian 70.8% / Ionian 69.7% major against Dorian 51.4% /
    /// Phrygian 50.9% / Aeolian 48.7%. The 18-point gap between the families is five times the
    /// largest standard error; the 2-3 point differences INSIDE a family are smaller than the
    /// error at every bucket size this corpus can offer, so the family is the finest distinction
    /// the corpus supports on triad quality.</summary>
    public string ModeFamily => Mode switch
    {
        "Lydian" or "Mixolydian" or "Ionian" => "major-leaning",
        "Dorian" or "Phrygian" or "Aeolian" => "minor-leaning",
        _ => Mode,
    };

    /// <summary>The movement's own title as the source states it — kern's !!!OTL. Distinct
    /// from <see cref="Name"/>, which is the file stem and is unique; many movements share a
    /// title ("First Section" appears 268 times). Used to match works across sources.</summary>
    public string Title = "";

    /// <summary>Which registered corpus source this movement was read from — the Name of a
    /// <see cref="CorpusProvenance"/>. Empty only if a reader failed to stamp it. Carried on
    /// every movement so a merged corpus can be re-split by source after the fact, and so no
    /// published number is silently pooled across two editorial practices.</summary>
    public string Source = "";

    /// <summary>True when at least one note in this movement carries spelling. False for
    /// anything read from MIDI. Analyses that need spelling test this and skip, rather than
    /// treating an absent accidental as a written natural.</summary>
    public bool HasSpelling => Voices.Any(v => v.Notes.Any(n => n.Spelling is not null));

    /// <summary>Stamps <see cref="VoicePart.Position"/> on every voice from registral order.
    /// Called once by the loader, so no report has to derive it and none can derive it
    /// differently (ISS-162). <see cref="Voices"/> is sorted top-first by every reader, so the
    /// first entry is the top voice and the last the bottom whatever the voice count and
    /// whatever rank numbers the source scheme happened to assign.
    ///
    /// The three names match `internal-voice-line-battery.ps1`, which had the grouping right
    /// before the analyzer did, so its published §3.4 rows and the analyzer's now agree by
    /// construction rather than by coincidence.</summary>
    public void AssignVoicePositions()
    {
        for (int i = 0; i < Voices.Count; i++)
            Voices[i].Position = i == 0 ? "outer-top"
                : i == Voices.Count - 1 ? "outer-bottom"
                : "internal";
    }

    /// <summary>Position of the voice carrying this rank, or "" if no voice does.</summary>
    public string PositionOfRank(int rank) =>
        Voices.FirstOrDefault(v => v.Rank == rank)?.Position ?? "";

    /// <summary>1-based measure number and 1-based quarter-note beat within it.</summary>
    public (int Measure, double Beat) Locate(long tick)
    {
        // segments: default 4/4 from 0 unless a time signature is given there
        var sigs = new List<TimeSigEvent>();
        if (TimeSigs.Count == 0 || TimeSigs[0].Tick > 0) sigs.Add(new TimeSigEvent(0, 4, 4));
        sigs.AddRange(TimeSigs);

        int measure = 1;
        for (int i = 0; i < sigs.Count; i++)
        {
            long segStart = sigs[i].Tick;
            long segEnd = i + 1 < sigs.Count ? sigs[i + 1].Tick : long.MaxValue;
            double barLen = sigs[i].Num * (Division * 4.0 / sigs[i].Den);
            if (tick < segEnd)
            {
                long into = tick - segStart;
                int bars = (int)(into / barLen);
                double beat = (into - bars * barLen) / Division + 1.0;
                return (measure + bars, beat);
            }
            measure += (int)Math.Round((segEnd - segStart) / barLen);
        }
        return (measure, 1);
    }

    /// <summary>The time signature governing a tick. 4/4 when the movement declares none.</summary>
    public TimeSigEvent SigAt(long tick)
    {
        TimeSigEvent cur = new(0, 4, 4);
        foreach (var s in TimeSigs)
        {
            if (s.Tick > tick) break;
            cur = s;
        }
        return cur;
    }

    /// <summary>Quarters per notated beat — the tactus unit. 1 in 4/4, 2 in 4/2.</summary>
    public double TactusQuarters(long tick) => 4.0 / SigAt(tick).Den;

    /// <summary>Metric strength of a tick, honouring the movement's own time signature.
    ///
    /// This must not be hard-coded to a 4/4 grid. The MIDI corpus was transcribed into 4/4 with
    /// the quarter carrying the minim's function, and "strong = beats 1 and 3" was correct for
    /// it. The kern corpus is in original values — 4/2, eight quarter-beats to the bar, strong
    /// minims on beats 1 and 5 — where that rule would call beat 5 an off-beat and so misfile
    /// the second strong minim of every bar, which carries 37% of all cadential arrivals.
    ///
    /// The rule: positions falling on a notated beat are tactus positions; in a duple bar every
    /// other one is strong, in a triple bar only the first. Anything between beats is off. For
    /// 4/4 this reproduces the old behaviour exactly (beats 1 and 3 strong, 2 and 4 weak), which
    /// is what makes the change safe for the MIDI movement.</summary>
    public string BeatStrengthAt(long tick)
    {
        var sig = SigAt(tick);
        double unit = 4.0 / sig.Den;
        double idx = (Locate(tick).Beat - 1.0) / unit;
        int i = (int)Math.Round(idx);
        if (Math.Abs(idx - i) > 1e-9 || i < 0) return "off-quarter";
        if (i == 0) return "strong-quarter";
        return sig.Num % 2 == 0 && i % 2 == 0 ? "strong-quarter" : "weak-quarter";
    }

    /// <summary>A syncope at the tactus level: the note begins on a WEAK tactus position and is
    /// long enough to sound across the strong one that follows. Expressed in tactus units rather
    /// than in quarters, so it means the same thing in 4/2 as it did in the 4/4 transcription
    /// (there: onset on beat 2 or 4, duration at least a half note).</summary>
    public bool IsTactusSyncope(long tick, long dur)
    {
        if (BeatStrengthAt(tick) != "weak-quarter") return false;
        long unitTicks = (long)Math.Round(TactusQuarters(tick) * 192);
        return dur >= 2 * unitTicks;
    }

    /// <summary>The lowest sounding voice at a tick, or null when all rest.</summary>
    public (VoicePart Voice, CorpusNote Note)? LowestAt(long tick)
    {
        VoicePart? bv = null; CorpusNote? bn = null;
        foreach (var v in Voices)
        {
            var n = v.NoteAt(tick);
            if (n != null && (bn == null || n.Pitch < bn.Pitch)) { bv = v; bn = n; }
        }
        return bn == null ? null : (bv!, bn);
    }

    public bool AnyVoiceSoundingIn(long from, long to)
    {
        foreach (var v in Voices)
            foreach (var n in v.Notes)
            {
                if (n.OnTick >= to) break;
                if (n.OffTick > from) return true;
            }
        return false;
    }
}
