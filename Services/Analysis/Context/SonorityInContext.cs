using System;
using System.Collections.Generic;
using System.Linq;
using PalestrinaAnalysis;
using SonoritySequence;
using Zylafaun.Models;
using Zylafaun.Services.Analysis.Cogency;
using Zylafaun.Services.Playback;

namespace Zylafaun.Services.Analysis.Context
{
    // ─────────────────────────────────────────────────────────────────────────
    // The sonority read IN CONTEXT (ruling D598, 2026-12-22; step 2 of
    // Design, etc\ROOT_IN_CONTEXT_PLAN.md). For Renaissance polyphony the root of
    // a moment is decided after the incidental dissonances are set aside, and the
    // analyzer, given only the pitches sounding at one moment, cannot know that a
    // note is passing. This reader answers, for a piece and a moment: the notes
    // sounding, each marked chord tone or set aside, with its kind.
    //
    // ONE GRAMMAR. What is set aside is decided by the Root Trace's own code, the
    // same calls in the same order as RootTrace.ProcessReduced makes them
    // (DissonanceAnalyzer.Analyze, Vocabulary.OrnamentTones, RootTrace.KeepFrameTones),
    // so this reader and the Harmonic Flow Analysis window cannot name a note
    // differently. Set aside, the whole note: passing tone, neighbor tone, cambiata,
    // escape tone, anticipation (C82). Kept by the Root Trace: a suspension (its
    // earlier part is its consonant preparation), and a tone that clashes only with
    // a note being set aside (C82 fourth amendment).
    //
    // THE SUSPENDED NOTE (D598 third amendment, 2026-12-23; his "Leave the suspended
    // note out until it resolves if that moves us closer to Palestrina's style", and
    // the measurement that met the condition). While its dissonance lasts a suspended
    // note is set aside HERE as well, and is a chord tone again before and after. The
    // Root Trace still keeps it, so at such a moment this reader's chord tones are one
    // note fewer than the notes the Harmonic Flow Analysis window reads its root from:
    // RootTracePitches gives the window's notes. Switch: SuspendedNoteIsLeftOut.
    //
    // WHAT IS A SECOND COPY, said plainly: the step from a composition to the
    // grammar's movement (ticks, voices, the 4/4 bar read as two half-note beats)
    // repeats HarmonicCogencyService.BuildMovement, which is private to the
    // Harmonic Flow thread's file. SonorityInContextTests holds the two together.
    //
    // No window is needed: a caller gives the composition and a time.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>What a sounding note is at a moment, as the Palestrina grammar reads it.
    /// The five kinds from PassingTone to Anticipation are set aside, and so is a Suspension
    /// while its dissonance lasts (D598 third amendment); the rest are kept.</summary>
    public enum NoteInContextKind
    {
        /// <summary>A note of the chord: consonant here, or dissonant only against a note that is set aside.</summary>
        ChordTone,
        PassingTone,
        NeighborTone,
        Cambiata,
        EscapeTone,
        Anticipation,
        /// <summary>A suspended note while its dissonance lasts. Left out of the chord until it
        /// resolves (D598 third amendment); kept by the Root Trace.</summary>
        Suspension,
        /// <summary>Dissonant here in a way the grammar does not set aside (struck by leap, entered
        /// from a rest, held while another voice moved against it). Kept in the chord.</summary>
        OtherDissonance,
    }

    /// <summary>The words a kind is shown by, in the Glossary's terms.</summary>
    public static class NoteInContextKindWords
    {
        public static string Words(this NoteInContextKind kind) => kind switch
        {
            NoteInContextKind.ChordTone => "chord tone",
            NoteInContextKind.PassingTone => "passing tone",
            NoteInContextKind.NeighborTone => "neighbor tone",
            NoteInContextKind.Cambiata => "cambiata",
            NoteInContextKind.EscapeTone => "escape tone",
            NoteInContextKind.Anticipation => "anticipation",
            NoteInContextKind.Suspension => "suspension",
            _ => "other dissonance",
        };
    }

    /// <summary>One note sounding at the moment asked about. Start and end are the whole
    /// note's, tied segments joined.</summary>
    public sealed record NoteInContext(
        int ChannelIndex, int MidiNoteNum, ulong StartChronon, ulong EndChronon,
        NoteInContextKind Kind, bool SetAside);

    /// <summary>The notes sounding at one moment, each with its kind.</summary>
    public sealed record SonorityInContext(ulong AtChronon, IReadOnlyList<NoteInContext> Notes, bool ReadInContext)
    {
        /// <summary>Every sounding pitch, lowest first, one per sounding voice.</summary>
        public IReadOnlyList<int> AllPitches => Notes.Select(n => n.MidiNoteNum).OrderBy(p => p).ToList();

        /// <summary>The pitches the root is read from: the sounding pitches without the
        /// notes set aside, lowest first.</summary>
        public IReadOnlyList<int> ChordTonePitches =>
            Notes.Where(n => !n.SetAside).Select(n => n.MidiNoteNum).OrderBy(p => p).ToList();

        /// <summary>The pitches no voice sounds as a kept note: every sounding note of the
        /// pitch is set aside. Each with the kind of its lowest-channel note, lowest pitch first.</summary>
        public IReadOnlyList<(int Pitch, NoteInContextKind Kind)> SetAsidePitches =>
            Notes.GroupBy(n => n.MidiNoteNum)
                .Where(g => g.All(n => n.SetAside))
                .Select(g => (g.Key, g.OrderBy(n => n.ChannelIndex).First().Kind))
                .OrderBy(x => x.Key).ToList();

        /// <summary>The pitches a voice holds as a suspension at this moment, set aside or not.</summary>
        public IReadOnlyList<int> SuspendedPitches =>
            Notes.Where(n => n.Kind == NoteInContextKind.Suspension).Select(n => n.MidiNoteNum).Distinct().OrderBy(p => p).ToList();

        /// <summary>The pitches the Harmonic Flow Analysis window's Root Trace reads its root
        /// from: the sounding pitches without the five incidental kinds, and (D598 sixth
        /// amendment, as shipped) without a sounding suspension; with the Root Trace's switch
        /// <c>RootTrace.SuspendedNoteIsLeftOut</c> off, a sounding suspension is among them, as
        /// before 2026-12-25. Lowest first.</summary>
        public IReadOnlyList<int> RootTracePitches =>
            Notes.Where(n => n.Kind == NoteInContextKind.Suspension
                    ? !SonoritySequence.RootTrace.SuspendedNoteIsLeftOut
                    : !n.SetAside)
                .Select(n => n.MidiNoteNum).OrderBy(p => p).ToList();
    }

    /// <summary>A whole piece read once by the grammar; ask it for any moment.</summary>
    public sealed class PieceInContext
    {
        private sealed class Voice
        {
            public required int ChannelIndex;
            public required List<(ulong Start, ulong End, int Pitch)> Notes;   // by start time
            public NoteInContextKind[] WholeNoteKind = Array.Empty<NoteInContextKind>();
            /// <summary>Per note, the stretches in ticks over which a kept dissonance lasts.</summary>
            public List<(long From, long To, NoteInContextKind Kind)>?[] KeptDissonance =
                Array.Empty<List<(long, long, NoteInContextKind)>?>();
        }

        private readonly List<Voice> _voices;

        /// <summary>D598 third amendment (2026-12-23): a suspended note is left out of the chord
        /// while its dissonance lasts. Normally true; false reads as before the amendment (the
        /// suspended note named and kept). A switch in the code, not on screen.</summary>
        public static bool SuspendedNoteIsLeftOut = true;

        /// <summary>False when the piece could not be read voice by voice; every note is then
        /// a chord tone, as the analyzer reads today.</summary>
        public bool ReadInContext { get; }

        /// <summary>Why the piece was read from the notes alone; empty when it was read in context.</summary>
        public string NotInContextReason { get; }

        /// <summary>Every note the grammar sets aside, by start time.</summary>
        public IReadOnlyList<NoteInContext> SetAsideNotes { get; }

        private PieceInContext(List<Voice> voices, bool readInContext, string reason)
        {
            _voices = voices;
            ReadInContext = readInContext;
            NotInContextReason = reason;
            var aside = new List<NoteInContext>();
            foreach (var v in voices)
                for (int i = 0; i < v.Notes.Count; i++)
                    if (IsSetAside(v.WholeNoteKind[i]))
                        aside.Add(new NoteInContext(v.ChannelIndex, v.Notes[i].Pitch, v.Notes[i].Start, v.Notes[i].End, v.WholeNoteKind[i], true));
            SetAsideNotes = aside.OrderBy(n => n.StartChronon).ThenBy(n => n.ChannelIndex).ToList();
        }

        private static bool IsSetAside(NoteInContextKind kind)
            => kind is NoteInContextKind.PassingTone or NoteInContextKind.NeighborTone or NoteInContextKind.Cambiata
                or NoteInContextKind.EscapeTone or NoteInContextKind.Anticipation;

        /// <summary>Reads the piece. <paramref name="channelIndices"/> are the voices, each
        /// holding one line; null takes every surface channel that holds a note. A channel
        /// that sounds two notes at once has no "note before" and "note after", and the whole
        /// piece is then read from the notes alone (<see cref="ReadInContext"/> false).</summary>
        public static PieceInContext Read(Composition composition, IReadOnlyList<int>? channelIndices = null)
        {
            if (composition is null) throw new ArgumentNullException(nameof(composition));
            channelIndices ??= HarmonicCogencyService.DefaultChannelIndices(composition);

            var voices = new List<Voice>();
            string reason = "";
            foreach (int ci in channelIndices)
            {
                var notes = new List<(ulong Start, ulong End, int Pitch)>();
                foreach (var n in ScheduledPlaybackService.MergeTiedSegments(ChannelNotes(composition, ci)).OrderBy(n => n.AbsoluteStartTime))
                {
                    ulong start = n.AbsoluteStartTime, end = start + (n.MetricChronons ?? 0UL);
                    if (ToTick(end) > ToTick(start)) notes.Add((start, end, n.MidiNoteNum));
                }
                // A chord event holds several tones at one time: they are read so that nothing
                // sounding is lost, and (two or more of them) make the channel no single line.
                foreach (var chord in ChannelChords(composition, ci))
                    foreach (var held in chord.Notes)
                        notes.Add((chord.AbsoluteStartTime, chord.AbsoluteStartTime + (chord.MetricChronons ?? 0UL), held.MidiNoteNum));
                notes.Sort((a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : a.Pitch.CompareTo(b.Pitch));
                if (notes.Count == 0) continue;
                for (int i = 1; i < notes.Count && reason.Length == 0; i++)
                    if (ToTick(notes[i].Start) < ToTick(notes[i - 1].End))
                        reason = $"Channel \"{NameOf(composition, ci)}\" sounds two notes at once.";
                voices.Add(new Voice
                {
                    ChannelIndex = ci, Notes = notes,
                    WholeNoteKind = new NoteInContextKind[notes.Count],
                    KeptDissonance = new List<(long, long, NoteInContextKind)>?[notes.Count],
                });
            }
            if (reason.Length > 0 || voices.Count < 2) return new PieceInContext(voices, reason.Length == 0, reason);

            // The grammar's movement: top-first registral order, the shape every corpus reader delivers.
            var order = voices.OrderByDescending(v => v.Notes.Average(n => (double)n.Pitch)).ToList();
            var parts = new List<VoicePart>();
            for (int i = 0; i < order.Count; i++)
                parts.Add(new VoicePart
                {
                    Name = NameOf(composition, order[i].ChannelIndex), Channel = order[i].ChannelIndex, Rank = i, ScoreIndex = i,
                    Notes = order[i].Notes.Select(n => new CorpusNote(order[i].ChannelIndex, n.Pitch, ToTick(n.Start), ToTick(n.End))).ToList(),
                });
            var mov = new Movement
            {
                RelPath = "composition", Mass = "", Name = "composition",
                Division = (int)NoteValue.Tpq, Voices = parts,
                // C99, as the Harmonic Flow window reads it: the 4/4 bar is two half-note beats,
                // strong on the first. The grammar's consonant fourth depends on it.
                TimeSigs = new List<TimeSigEvent> { new(0, 2, 2) },
                LastOffTick = parts.SelectMany(v => v.Notes).Max(n => n.OffTick),
            };
            mov.AssignVoicePositions();

            var dissonances = DissonanceAnalyzer.Analyze(mov);
            var setAside = Vocabulary.OrnamentTones(dissonances, new Dictionary<string, int>());
            RootTrace.KeepFrameTones(mov, setAside);

            foreach (var e in dissonances)
            {
                if (e.VoiceIndex < 0 || e.NoteIndex < 0) continue;
                var voice = order[e.VoiceIndex];
                if (setAside.Contains((e.VoiceIndex, e.NoteIndex)))
                {
                    // The kind a set-aside note is counted under is its first ornament finding,
                    // as Vocabulary.OrnamentTones counts it.
                    if (voice.WholeNoteKind[e.NoteIndex] == NoteInContextKind.ChordTone && KindOfOrnament(e.Kind) is { } ornament)
                        voice.WholeNoteKind[e.NoteIndex] = ornament;
                    continue;
                }
                if (Vocabulary.OrnamentKinds.Contains(e.Kind)) continue;   // kept as a chord tone (C82 fourth amendment)
                // The voice that strikes against a suspended note is not the dissonant one: the suspended note is.
                if (e.Kind == "agent-of-suspension") continue;
                (voice.KeptDissonance[e.NoteIndex] ??= new()).Add((e.Tick, e.Tick + e.DurTicks,
                    e.Kind == "suspension" ? NoteInContextKind.Suspension : NoteInContextKind.OtherDissonance));
            }
            return new PieceInContext(voices, true, "");
        }

        /// <summary>The notes sounding at <paramref name="chronon"/> (a note sounds from its
        /// start up to, not at, its end), in the order the channels were given.</summary>
        public SonorityInContext At(ulong chronon) => At(chronon, SuspendedNoteIsLeftOut);

        /// <summary>As <see cref="At(ulong)"/>, with the choice of D598's third amendment said
        /// by the caller: true leaves a suspended note out of the chord while its dissonance lasts.</summary>
        public SonorityInContext At(ulong chronon, bool suspendedNoteLeftOut)
        {
            var notes = new List<NoteInContext>();
            foreach (var v in _voices)
            {
                if (!ReadInContext)
                {
                    // Read from the notes alone: a channel may sound several notes at once.
                    foreach (var n in v.Notes)
                        if (n.Start <= chronon && chronon < n.End)
                            notes.Add(new NoteInContext(v.ChannelIndex, n.Pitch, n.Start, n.End, NoteInContextKind.ChordTone, false));
                    continue;
                }
                int lo = 0, hi = v.Notes.Count - 1;
                while (lo <= hi)
                {
                    int mid = (lo + hi) / 2;
                    if (v.Notes[mid].Start > chronon) hi = mid - 1; else lo = mid + 1;
                }
                if (hi < 0 || v.Notes[hi].End <= chronon) continue;
                var kind = v.WholeNoteKind[hi];
                if (kind == NoteInContextKind.ChordTone && v.KeptDissonance[hi] is { } stretches)
                {
                    // The moment in the grammar's ticks, held inside the note's own ticks.
                    long tick = Math.Clamp(ToTick(chronon), ToTick(v.Notes[hi].Start), ToTick(v.Notes[hi].End) - 1);
                    foreach (var s in stretches)
                        if (s.From <= tick && tick < s.To) { kind = s.Kind; break; }
                }
                notes.Add(new NoteInContext(v.ChannelIndex, v.Notes[hi].Pitch, v.Notes[hi].Start, v.Notes[hi].End, kind, IsSetAside(kind)));
            }
            // A kept note the grammar found dissonant is named so only where it clashes with
            // another KEPT note; clashing with nothing but a note set aside, it is a chord tone
            // (the C82 fourth amendment's reading, by the grammar's own test:
            // DissonanceAnalyzer.DissonantAt against the kept notes).
            bool ClashesWithAKeptNote(int i)
            {
                int pitch = notes[i].MidiNoteNum, lowest = pitch;
                bool clash = false;
                for (int j = 0; j < notes.Count; j++)
                {
                    if (j == i || notes[j].SetAside) continue;
                    int other = notes[j].MidiNoteNum;
                    if (other < lowest) lowest = other;
                    if (SonorityAnalyzer.Ic(other - pitch) is 1 or 2) clash = true;
                }
                return clash || (pitch > lowest && (pitch - lowest) % 12 is 5 or 6);
            }
            for (int i = 0; i < notes.Count; i++)
                if (notes[i].Kind is NoteInContextKind.Suspension or NoteInContextKind.OtherDissonance && !ClashesWithAKeptNote(i))
                    notes[i] = notes[i] with { Kind = NoteInContextKind.ChordTone };

            // D598 third amendment: the suspended note is left out until it resolves. A kept
            // note that was dissonant only against it is then a chord tone, by the same test.
            if (suspendedNoteLeftOut && notes.Any(n => n.Kind == NoteInContextKind.Suspension))
            {
                for (int i = 0; i < notes.Count; i++)
                    if (notes[i].Kind == NoteInContextKind.Suspension) notes[i] = notes[i] with { SetAside = true };
                for (int i = 0; i < notes.Count; i++)
                    if (notes[i].Kind == NoteInContextKind.OtherDissonance && !ClashesWithAKeptNote(i))
                        notes[i] = notes[i] with { Kind = NoteInContextKind.ChordTone };
            }
            return new SonorityInContext(chronon, notes, ReadInContext);
        }

        private static NoteInContextKind? KindOfOrnament(string grammarKind) => grammarKind switch
        {
            "passing" => NoteInContextKind.PassingTone,
            "neighbor" => NoteInContextKind.NeighborTone,
            "cambiata" => NoteInContextKind.Cambiata,
            "escape" => NoteInContextKind.EscapeTone,
            "anticipation" => NoteInContextKind.Anticipation,
            _ => null,
        };

        private static string NameOf(Composition composition, int channelIndex)
            => composition.ChannelMetadata.TryGetValue(channelIndex, out var meta) && meta.Name.Length > 0
                ? meta.Name : $"Channel {channelIndex}";

        private static IEnumerable<ZyNote> ChannelNotes(Composition composition, int channelIndex)
        {
            foreach (var measure in composition.Measures)
            {
                var bar = measure.GetChannelBar(channelIndex);
                if (bar is null) continue;
                foreach (var e in bar.Events)
                    if (e is ZyNote note && (note.MetricChronons ?? 0UL) > 0UL)
                        yield return note;
            }
        }

        private static IEnumerable<ZyChord> ChannelChords(Composition composition, int channelIndex)
        {
            foreach (var measure in composition.Measures)
            {
                var bar = measure.GetChannelBar(channelIndex);
                if (bar is null) continue;
                foreach (var e in bar.Events)
                    if (e is ZyChord chord && (chord.MetricChronons ?? 0UL) > 0UL)
                        yield return chord;
            }
        }

        /// <summary>Chronon to the grammar's tick (192 to the quarter note), rounded to nearest,
        /// as the Harmonic Flow window rounds it.</summary>
        private static long ToTick(ulong chronons)
            => (long)((chronons + (ulong)(HarmonicCogency.ChrononsPerTick / 2)) / (ulong)HarmonicCogency.ChrononsPerTick);
    }
}
