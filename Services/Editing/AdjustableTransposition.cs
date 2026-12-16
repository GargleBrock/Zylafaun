using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>What one step of a transposition is (D577).</summary>
    public enum TranspositionUnit
    {
        /// <summary>One step is one degree of the scale in force where the note stands.</summary>
        ScaleDegrees,

        /// <summary>One step is one semitone.</summary>
        Semitones,
    }

    /// <summary>
    /// What governs pitch at one place: the resolved pitch context (D142), the seven-step scale
    /// degrees are counted in there (null when no key or mode is declared), and whether a key
    /// signature is in force, which decides how a note moved by semitones is spelled (D539
    /// first amendment).
    /// </summary>
    public sealed record TranspositionPlace(PitchContext Context, PitchContext? Scale, bool KeySignatureInForce);

    /// <summary>
    /// A transposition whose number can be changed again and again (D577, his order 2026-12-12:
    /// the strip of numbers over the keyboard; "it transposes the selected notes. If no notes
    /// are selected, it transposes all notes"). Every number is counted from the pitches the
    /// notes had when the transposition was begun, never from where the last number left them,
    /// so going from 0 to 5 by way of 3 gives what going straight to 5 gives, and going back to
    /// 0 gives every note its own pitch, spelling and ties again.
    ///
    /// <para>THE ARITHMETIC is the ruled one. Semitones: every note by the same number, spelled
    /// as the arrow keys spell it (the key in force; with none, sharp on the way up and flat on
    /// the way down). Scale degrees: every note by the same number of degrees of the scale where
    /// it stands (<see cref="NoteTransposition.TransposeDiatonic"/>), a note outside the scale
    /// keeping its distance from the degree below it, and in a church mode the step with two
    /// forms (B flat and B natural) and the tritones decided as in a group drag
    /// (<see cref="NoteTransposition.PlanPitchAssignments"/>, D142), which may respell a
    /// neighbour that was not itself moved. Seven degrees are an octave exactly. A chord's
    /// tones each move by the number, as the copy box moves them (D384).</para>
    ///
    /// <para>No key or mode declared at any one of the notes: there are no degrees to count, and
    /// the whole transposition goes by semitones (<see cref="Unit"/> then says so; D384 sixth
    /// amendment has the copy box do the same).</para>
    ///
    /// <para>A tied chain is one sounding note and moves whole when any of it is moved. A note
    /// tied to ONE tone of a chord is untied where the two no longer sound one pitch, as under
    /// the arrow keys, and tied again when they do.</para>
    ///
    /// <para>No window is needed (D78): the measures, the notes, the unit and the reading of the
    /// pitch context are all handed in.</para>
    /// </summary>
    public sealed class AdjustableTransposition
    {
        /// <summary>The lowest and highest keys of the piano, past which no note is moved.</summary>
        public const int LowestKey = 21, HighestKey = 108;

        // One note object as it stood at 0.
        private sealed class Standing
        {
            public required ChannelEvent Event;
            public int Pitch;
            public Accidental Accidental;
            public bool IsSpellingManual;
            public bool AlteredByUser;
            public NotatedValue Notated;
        }

        // What moves as one sound: a note with the notes tied to it, or one tone of a chord
        // with the same tone of the chords tied to that chord.
        private sealed class Sound
        {
            public required Standing Head;
            public List<Standing> Followers = new();
            public required TranspositionPlace Place;
            public bool Moves;
            public int Pitch => Head.Pitch;
        }

        private sealed class ChordRoot
        {
            public required ZyChord Chord;
            public int Root;
            public required TranspositionPlace Place;
        }

        // The notes of one channel read as one line, for the inflection plan: a stretch of it
        // under one pitch context, with the rests and chords that part its notes.
        private sealed class Stretch
        {
            public required TranspositionPlace Place;
            public List<ChannelEvent> Sequence = new();
            public List<Sound> Moving = new();
        }

        // Two notes tied to each other that do not move as one sound.
        private sealed record Link(ZyNote Earlier, ZyNote Later);

        private readonly List<Sound> _sounds = new();
        private readonly List<Sound> _tones = new();
        private readonly List<ChordRoot> _roots = new();
        private readonly List<Stretch> _stretches = new();
        private readonly List<Link> _links = new();
        private readonly Dictionary<ChannelEvent, Sound> _soundOfHead = new(ReferenceEqualityComparer.Instance);
        private readonly HashSet<Sound> _respelledNeighbours = new();
        private readonly HashSet<ChannelBar> _bars = new(ReferenceEqualityComparer.Instance);
        private readonly HashSet<int> _channels = new();

        private AdjustableTransposition(TranspositionUnit unit) => Unit = unit;

        /// <summary>What one step is: the unit asked for, or semitones where a note has no scale.</summary>
        public TranspositionUnit Unit { get; private set; }

        /// <summary>The number the notes stand at now; 0 when begun.</summary>
        public int Value { get; private set; }

        /// <summary>The lowest number: one further would take a note below the piano's lowest key.</summary>
        public int Minimum { get; private set; }

        /// <summary>The highest number: one further would take a note above the piano's highest key.</summary>
        public int Maximum { get; private set; }

        /// <summary>How many sounding notes move (a tied chain counts as one, a chord as its tones).</summary>
        public int NoteCount { get; private set; }

        /// <summary>The channels any note changed here stands on: what an undo step has to record.</summary>
        public IReadOnlyCollection<int> Channels => _channels;

        /// <summary>The bars holding the notes of those channels: what is told when a change is finished.</summary>
        public IReadOnlyCollection<ChannelBar> Bars => _bars;

        /// <summary>
        /// Begins a transposition at 0, or returns null when there is no note to move.
        /// </summary>
        /// <param name="measures">The piece's or the asset's measures, in order.</param>
        /// <param name="selected">
        /// The events selected: notes, chords, and a tone of a chord selected alone; anything
        /// else in it is passed over. Null, or holding no note: every note is moved.
        /// </param>
        /// <param name="unit">Scale degrees or semitones.</param>
        /// <param name="placeAt">What governs pitch on a channel at a time.</param>
        /// <param name="takesChannel">
        /// False for a channel whose notes are not pitches (percussion); such a channel is left
        /// alone. Null: every channel is taken.
        /// </param>
        public static AdjustableTransposition? Begin(
            IReadOnlyList<Measure> measures,
            IEnumerable<ChannelEvent>? selected,
            TranspositionUnit unit,
            Func<int, ulong, TranspositionPlace> placeAt,
            Func<int, bool>? takesChannel = null)
        {
            if (measures == null) throw new ArgumentNullException(nameof(measures));
            if (placeAt == null) throw new ArgumentNullException(nameof(placeAt));

            var chosen = new HashSet<ChannelEvent>(
                (selected ?? Enumerable.Empty<ChannelEvent>()).Where(IsPitched), ReferenceEqualityComparer.Instance);
            bool all = chosen.Count == 0;

            var transposition = new AdjustableTransposition(unit);
            transposition._begunOn.UnionWith(chosen);
            int channelCount = measures.Count == 0 ? 0 : measures.Max(m => m.ChannelCount);
            for (int channel = 0; channel < channelCount; channel++)
            {
                if (takesChannel != null && !takesChannel(channel)) continue;
                transposition.ReadChannel(measures, channel, all ? null : chosen, placeAt);
            }
            transposition.NoteCount = transposition.Moving().Count();
            if (transposition.NoteCount == 0) return null;

            if (unit == TranspositionUnit.ScaleDegrees
                && transposition.Moving().Any(s => s.Place.Scale == null))
                transposition.Unit = TranspositionUnit.Semitones;
            transposition.FindLimits();
            return transposition;
        }

        /// <summary>True for an event this class moves: a note, a note without meter, a chord.</summary>
        public static bool IsPitched(ChannelEvent e) => e is ZyNote or ZyAMNote or ZyChord;

        /// <summary>
        /// Reads what governs pitch at a place of a composition: the same chain a drag reads
        /// (<see cref="PitchContextResolver.Resolve"/>); a declaration that cannot be read counts
        /// as none.
        /// </summary>
        public static TranspositionPlace PlaceIn(Composition composition, int channel, ulong at)
        {
            var context = PitchContextResolver.Resolve(composition, channel, at, out _)
                          ?? PitchContextResolver.NeutralChromatic();
            return new TranspositionPlace(context,
                PitchContextResolver.DegreeScale(composition, channel, at, context),
                PitchLetterKeys.KeySignatureInForce(composition, null, channel, at));
        }

        /// <summary>
        /// The same for an asset being edited: the key signature written in its bars, else the
        /// mode the asset itself declares (<paramref name="assetContext"/>).
        /// </summary>
        public static TranspositionPlace PlaceInAsset(
            IReadOnlyList<Measure> measures, PitchContext assetContext, int channel, ulong at)
        {
            KeySignature? key = null;
            bool written = false;
            foreach (var measure in measures)
            {
                if (measure.StartTime > at) break;
                if (measure.GetChannelBar(channel) is not { } bar) continue;
                foreach (var marker in bar.Events.OfType<ZyKeySignature>())
                    if (marker.Origin == ChronOrigin.Authored && marker.AbsoluteStartTime <= at)
                    {
                        key = marker.Key;
                        written = true;
                    }
            }
            if (!written)
                return new TranspositionPlace(assetContext,
                    assetContext.CumulativeSemitones.Length == 7 ? assetContext : null, false);

            if (key is not { } declared
                || !PitchContextResolver.TryFromKeySignature(declared, out var context) || context == null)
                return new TranspositionPlace(PitchContextResolver.NeutralChromatic(), null, true);
            return new TranspositionPlace(context,
                context.CumulativeSemitones.Length == 7 ? context : PitchContextResolver.ScaleOfKey(declared), true);
        }

        /// <summary>
        /// True while <paramref name="selected"/> names the same notes this transposition was
        /// begun on, so that its number still speaks of them. Pass null or an empty selection
        /// for "every note".
        /// </summary>
        public bool WasBegunOn(IEnumerable<ChannelEvent>? selected)
        {
            var chosen = new HashSet<ChannelEvent>(
                (selected ?? Enumerable.Empty<ChannelEvent>()).Where(IsPitched), ReferenceEqualityComparer.Instance);
            return chosen.SetEquals(_begunOn);
        }

        private readonly HashSet<ChannelEvent> _begunOn = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        /// Moves the notes to <paramref name="value"/> steps from where they stood at 0, the
        /// number held within <see cref="Minimum"/> and <see cref="Maximum"/>. Returns true when
        /// anything moved. The bars are not told: <see cref="AnnounceChange"/> does that once
        /// the user has settled on a number.
        /// </summary>
        public bool SetValue(int value)
        {
            value = Math.Clamp(value, Minimum, Maximum);
            if (value == Value) return false;

            // The neighbours the last number respelled first: the plan below reads them.
            foreach (var neighbour in _respelledNeighbours) PutBack(neighbour);
            _respelledNeighbours.Clear();

            if (value == 0)
                foreach (var sound in Moving()) PutBack(sound);
            else if (ExactShift(value) is int shift)
                foreach (var sound in Moving()) MoveExactly(sound, shift);
            else
                MoveByDegrees(value);

            foreach (var root in _roots)
                root.Chord.RootMidiNoteNum = value == 0 ? root.Root : Math.Clamp(Moved(root.Root, value, root.Place), 0, 127);

            foreach (var (earlier, later) in _links)
            {
                bool together = earlier.MidiNoteNum == later.MidiNoteNum;
                earlier.TiedRight = together;
                later.TiedLeft = together;
            }
            Value = value;
            return true;
        }

        /// <summary>Tells every bar the notes stand in that they changed, so the Notation and the rest redraw.</summary>
        public void AnnounceChange()
        {
            foreach (var bar in _bars) bar.AnnounceEventChangedInPlace();
        }

        // ── Reading a channel ────────────────────────────────────────────────

        private void ReadChannel(IReadOnlyList<Measure> measures, int channel,
            HashSet<ChannelEvent>? chosen, Func<int, ulong, TranspositionPlace> placeAt)
        {
            var events = new List<ChannelEvent>();
            var bars = new List<ChannelBar>();
            foreach (var measure in measures)
            {
                if (measure.GetChannelBar(channel) is not { } bar) continue;
                bool holds = false;
                foreach (var e in bar.Events)
                {
                    if (e is not (ZyNote or ZyAMNote or ZyChord or ZyRest or ZyArtifact or ZyAMRest or ZyAMArtifact)) continue;
                    events.Add(e);
                    holds |= IsPitched(e);
                }
                if (holds) bars.Add(bar);
            }
            if (bars.Count == 0) return;
            if (chosen != null && !events.Any(e => IsChosen(e, chosen))) return;

            _channels.Add(channel);
            foreach (var bar in bars) _bars.Add(bar);
            events = events.OrderBy(e => e.AbsoluteStartTime).ToList();

            // Read once for each time a note starts at.
            var places = new Dictionary<ulong, TranspositionPlace>();
            TranspositionPlace Place(ChannelEvent e)
            {
                if (!places.TryGetValue(e.AbsoluteStartTime, out var place))
                    places[e.AbsoluteStartTime] = place = placeAt(channel, e.AbsoluteStartTime);
                return place;
            }

            // Plain notes, a tied chain as one sound: a note tied left goes on from the note of
            // its pitch that is tied right and ends where it begins.
            var tiedOn = new Dictionary<(ulong End, int Pitch), Sound>();
            foreach (var e in events)
            {
                if (e is not (ZyNote or ZyAMNote)) continue;
                var note = e as ZyNote;
                Sound? sound = null;
                if (note is { TiedLeft: true }
                    && tiedOn.Remove((note.AbsoluteStartTime, note.MidiNoteNum), out sound))
                    sound.Followers.Add(StandingOf(note));
                else
                {
                    sound = new Sound { Head = StandingOf(e), Place = Place(e) };
                    _sounds.Add(sound);
                    _soundOfHead[e] = sound;
                }
                sound.Moves |= chosen == null || chosen.Contains(e);
                if (note is { TiedRight: true, MetricChronons: > 0 })
                    tiedOn[(note.AbsoluteStartTime + note.MetricChronons.Value, note.MidiNoteNum)] = sound;
            }

            ReadChords(events.OfType<ZyChord>(), chosen, Place);
            ReadStretches(events);
            FindLinks(events);
        }

        private static bool IsChosen(ChannelEvent e, HashSet<ChannelEvent> chosen)
            => chosen.Contains(e) || (e is ZyChord chord && chord.Notes.Any(chosen.Contains));

        // Chords, the segments of a tied chord as one: each tone with the same tone of the
        // segments after it.
        private void ReadChords(IEnumerable<ZyChord> chords, HashSet<ChannelEvent>? chosen, Func<ChannelEvent, TranspositionPlace> place)
        {
            var chains = new List<List<ZyChord>>();
            var tiedOn = new Dictionary<ulong, List<ZyChord>>();
            foreach (var chord in chords)
            {
                List<ZyChord>? chain = null;
                if (!chord.TiedLeft || !tiedOn.Remove(chord.AbsoluteStartTime, out chain))
                    chains.Add(chain = new List<ZyChord>());
                chain.Add(chord);
                if (chord is { TiedRight: true, MetricChronons: > 0 })
                    tiedOn[chord.AbsoluteStartTime + chord.MetricChronons.Value] = chain;
            }

            foreach (var chain in chains)
            {
                var at = place(chain[0]);
                bool whole = chosen == null || chain.Any(chosen.Contains);
                var byPitch = new Dictionary<int, Sound>();
                foreach (var chord in chain)
                    foreach (var tone in chord.Notes)
                    {
                        if (!byPitch.TryGetValue(tone.MidiNoteNum, out var sound))
                        {
                            byPitch[tone.MidiNoteNum] = sound = new Sound { Head = StandingOf(tone), Place = at };
                            _tones.Add(sound);
                        }
                        else sound.Followers.Add(StandingOf(tone));
                        sound.Moves |= whole || chosen!.Contains(tone);
                    }
                if (whole)
                    foreach (var chord in chain)
                        if (chord.RootMidiNoteNum is int root)
                            _roots.Add(new ChordRoot { Chord = chord, Root = root, Place = at });
            }
        }

        // The channel's line cut where the pitch context changes, one entry for each sounding note.
        private void ReadStretches(List<ChannelEvent> events)
        {
            Stretch? stretch = null;
            foreach (var e in events)
            {
                if (_soundOfHead.TryGetValue(e, out var sound))
                {
                    if (stretch == null || !SameScale(stretch.Place.Scale, sound.Place.Scale))
                        _stretches.Add(stretch = new Stretch { Place = sound.Place });
                    stretch.Sequence.Add(e);
                    if (sound.Moves) stretch.Moving.Add(sound);
                }
                else if (e is not ZyNote) stretch?.Sequence.Add(e);   // a tied-over note is no new sound
            }
        }

        private static bool SameScale(PitchContext? a, PitchContext? b)
        {
            if (a == null || b == null) return a == b;
            return a.AnchorPitchClass == b.AnchorPitchClass
                   && a.MutableDegreeIndex == b.MutableDegreeIndex
                   && a.HasContractSemantics == b.HasContractSemantics
                   && a.ScaleIntervals.SequenceEqual(b.ScaleIntervals);
        }

        // The ties that join two sounds: a note with one tone of a chord, or a tone of one chord
        // with a tone of the next (D445).
        private void FindLinks(List<ChannelEvent> events)
        {
            var soundOf = new Dictionary<ZyNote, Sound>(ReferenceEqualityComparer.Instance);
            foreach (var sound in _sounds.Concat(_tones))
            {
                if (sound.Head.Event is ZyNote head) soundOf[head] = sound;
                foreach (var follower in sound.Followers)
                    if (follower.Event is ZyNote tied) soundOf[tied] = sound;
            }

            var tiedLeft = new Dictionary<(ulong Start, int Pitch), ZyNote>();
            foreach (var (note, start, _) in NotesWithTimes(events))
                if (note.TiedLeft) tiedLeft[(start, note.MidiNoteNum)] = note;
            foreach (var (note, _, end) in NotesWithTimes(events))
                if (note.TiedRight && tiedLeft.TryGetValue((end, note.MidiNoteNum), out var later)
                    && !ReferenceEquals(note, later) && !ReferenceEquals(soundOf[note], soundOf[later]))
                    _links.Add(new Link(note, later));
        }

        private static IEnumerable<(ZyNote Note, ulong Start, ulong End)> NotesWithTimes(List<ChannelEvent> events)
        {
            foreach (var e in events)
            {
                ulong end = e.AbsoluteStartTime + (e.MetricChronons ?? 0);
                if (e is ZyNote note) yield return (note, e.AbsoluteStartTime, end);
                else if (e is ZyChord chord)
                    foreach (var tone in chord.Notes) yield return (tone, e.AbsoluteStartTime, end);
            }
        }

        private static Standing StandingOf(ChannelEvent e) => e is ZyNote note
            ? new Standing
            {
                Event = note,
                Pitch = note.MidiNoteNum,
                Accidental = note.Accidental,
                IsSpellingManual = note.IsSpellingManual,
                AlteredByUser = note.AlteredByUser,
                Notated = note.Notated,
            }
            : new Standing { Event = e, Pitch = ((ZyAMNote)e).MidiNoteNum, AlteredByUser = e.AlteredByUser };

        // ── Limits ───────────────────────────────────────────────────────────

        private IEnumerable<Sound> Moving() => _sounds.Concat(_tones).Where(s => s.Moves);

        // The furthest numbers at which every moved note still has a key of the piano under it. A
        // piece that already goes past the piano's ends may stand as far out as it does now.
        private void FindLimits()
        {
            var notes = new List<(int Pitch, TranspositionPlace Place)>();
            foreach (var byPitch in Moving().GroupBy(s => s.Pitch))
                foreach (var place in DistinctScales(byPitch.Select(s => s.Place)))
                    notes.Add((byPitch.Key, place));
            int low = Math.Min(LowestKey, notes.Min(n => n.Pitch));
            int high = Math.Max(HighestKey, notes.Max(n => n.Pitch));
            while (Maximum < 127 && notes.All(n => Moved(n.Pitch, Maximum + 1, n.Place) <= high)) Maximum++;
            while (Minimum > -127 && notes.All(n => Moved(n.Pitch, Minimum - 1, n.Place) >= low)) Minimum--;
        }

        private static List<TranspositionPlace> DistinctScales(IEnumerable<TranspositionPlace> places)
        {
            var distinct = new List<TranspositionPlace>();
            foreach (var place in places)
                if (!distinct.Any(d => ReferenceEquals(d, place) || SameScale(d.Scale, place.Scale))) distinct.Add(place);
            return distinct;
        }

        // ── Moving ───────────────────────────────────────────────────────────

        // The semitones every note moves by, where that is one number: semitones, or whole octaves
        // of degrees. Null for any other number of degrees.
        private int? ExactShift(int value)
            => Unit == TranspositionUnit.Semitones ? value
                : value % 7 == 0 ? value / 7 * 12
                : null;

        private int Moved(int pitch, int value, TranspositionPlace place)
            => pitch + (ExactShift(value) ?? NoteTransposition.TransposeDiatonic(pitch, value, place.Scale!) - pitch);

        private void MoveByDegrees(int value)
        {
            foreach (var stretch in _stretches)
            {
                if (stretch.Moving.Count == 0) continue;
                var targets = new Dictionary<ChannelEvent, int>();
                foreach (var sound in stretch.Moving)
                    targets[sound.Head.Event] = Moved(sound.Pitch, value, sound.Place);

                // The plan answers with every note whose pitch is to change from what it is now,
                // a neighbour that was not moved among them.
                var planned = NoteTransposition.PlanPitchAssignments(stretch.Place.Scale!, stretch.Sequence, targets);
                foreach (var (e, pitch) in planned)
                {
                    var sound = _soundOfHead[e];
                    Write(sound, pitch, DegreeSpelling(sound));
                    if (!sound.Moves) _respelledNeighbours.Add(sound);
                }
            }
            foreach (var tone in _tones)
                if (tone.Moves) Write(tone, Moved(tone.Pitch, value, tone.Place), DegreeSpelling(tone));
        }

        // A note outside the scale stays the sharp or the flat it was written as; any other is
        // left to the key or mode.
        private static Accidental? DegreeSpelling(Sound sound)
        {
            if (sound.Place.Scale is not { } scale) return null;
            if (NoteTransposition.Locate(sound.Pitch, scale).ChromaticOffset == 0) return null;
            return sound.Head.Notated is { HasPitch: true, AccidentalSemitones: < 0 } ? Accidental.Flat : Accidental.Sharp;
        }

        private void MoveExactly(Sound sound, int shift)
        {
            if (shift % 12 == 0)
            {
                // Whole octaves: the same letters and signs, hand spellings among them.
                foreach (var standing in sound.Followers.Prepend(sound.Head)) WriteStanding(standing, shift, moved: true);
                return;
            }
            Write(sound, sound.Pitch + shift,
                PitchLetterKeys.DirectionSpelling(sound.Place.KeySignatureInForce, shift));
        }

        private static void Write(Sound sound, int pitch, Accidental? spelling)
        {
            foreach (var standing in sound.Followers.Prepend(sound.Head))
            {
                if (standing.Event is ZyAMNote unmetered)
                    unmetered.MidiNoteNum = Math.Clamp(pitch, 0, 127);
                else if (standing.Event is ZyNote note)
                {
                    note.MidiNoteNum = pitch;
                    if (spelling is { } preferred) note.Accidental = preferred;
                    else NoteTransposition.ApplySpelling(note, sound.Place.Context);
                }
                // D141: the user's hand moved this note. A neighbour respelled by the plan is
                // the system's change, and keeps the mark it had.
                if (sound.Moves) standing.Event.AlteredByUser = true;
            }
        }

        private static void PutBack(Sound sound)
        {
            foreach (var standing in sound.Followers.Prepend(sound.Head)) WriteStanding(standing, 0, moved: false);
        }

        private static void WriteStanding(Standing standing, int octaveShift, bool moved)
        {
            int pitch = Math.Clamp(standing.Pitch + octaveShift, 0, 127);
            if (standing.Event is ZyAMNote unmetered) unmetered.MidiNoteNum = pitch;
            else if (standing.Event is ZyNote note)
            {
                note.Accidental = standing.Accidental;
                note.MidiNoteNum = pitch;
                int octave = standing.Notated.HasPitch ? standing.Notated.Octave + octaveShift / 12 : 0;
                if (standing.Notated.HasPitch && pitch == standing.Pitch + octaveShift
                    && octave >= NotatedValue.LowestOctave && octave <= NotatedValue.HighestOctave)
                {
                    note.Notated = note.Notated.WithPitch(standing.Notated.Letter, standing.Notated.AccidentalSemitones, octave);
                    note.IsSpellingManual = standing.IsSpellingManual;
                }
            }
            standing.Event.AlteredByUser = moved || standing.AlteredByUser;
        }
    }
}
