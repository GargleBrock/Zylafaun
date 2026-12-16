using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Zylafaun.Models
{
    /// <summary>
    /// A chord: ONE channel event holding the notes that sound together in it.
    ///
    /// <para>Named in <see cref="ChannelBar_Voice"/>'s comments since the first commit of
    /// April 2026 and never written until now (his instruction 2026-08-14, after asking
    /// whether one already existed — none ever did, on any branch).</para>
    ///
    /// <para><b>Why the notes are whole <see cref="ZyNote"/> objects</b> rather than a list
    /// of pitch numbers, in his words: the chord "stores the velocity data for each note"
    /// and it makes it "trivial to create arpeggios from them. Through a parameterized
    /// Chord to arpeggios converter." A pitch list would lose the per-note velocity, and an
    /// arpeggio converter would then have nothing to carry into the notes it writes. That
    /// converter is NOT built — this type is the thing it will read.</para>
    ///
    /// <para><b>Being one event is what lets a chord exist at all.</b> Every note placed
    /// through <see cref="NotePlacement.PlaceNote"/> clears whatever its time span overlaps
    /// on its channel, comparing time and never pitch, so three notes placed at one chronon
    /// on one channel delete each other. A chord holds its notes INSIDE a single event, so
    /// the bar holds one event and nothing is cleared. The contained notes are not placed
    /// in the bar and must not be.</para>
    ///
    /// <para><b>Timing lives on the chord, not on the notes it holds.</b> The chord's own
    /// <see cref="ChannelEvent.StartTime"/>, <see cref="ChannelEvent.AbsoluteStartTime"/>
    /// and <see cref="ChannelEvent.MetricChronons"/> say when it sounds and for how long;
    /// the notes inside carry pitch and velocity, and their own timing fields are not read.
    /// This is what makes the chord simultaneous by construction. Spreading it out in time
    /// is the arpeggio converter's job, and the notes it writes are new events in the bar.
    /// </para>
    /// </summary>
    public class ZyChord : ChannelEvent, ICloneable
    {
        /// <summary>
        /// The most notes a chord may hold — his figure, 2026-08-14: it "should be able to
        /// hold twelve ZyNotes objects which define the chord." Twelve is every pitch class
        /// once, so a chord that needed a thirteenth would be doubling one it already has.
        /// The list is grown as notes are added rather than being a fixed twelve slots with
        /// empties in it, so <see cref="Notes"/>.Count is always the number really sounding
        /// and no caller has to test for holes.
        /// </summary>
        public const int MaxNotes = 12;

        /// <inheritdoc/>
        public override ChannelEventMidi EventType => ChannelEventMidi.Chord;

        private readonly List<ZyNote> _notes = new();

        /// <summary>The notes sounding in this chord, in the order they were added.</summary>
        public IReadOnlyList<ZyNote> Notes => new ReadOnlyCollection<ZyNote>(_notes);

        /// <summary>
        /// The chord's root as a MIDI note number, or null when no root has been decided.
        ///
        /// <para>A full MIDI number rather than a pitch class because the root's OCTAVE is
        /// what tells root position from an inversion when read against the lowest sounding
        /// note, and because a root may be one the chord does not actually sound — the
        /// harmonic analyzer infers roots that are not present. Storing an index into
        /// <see cref="Notes"/> instead would have made those unrepresentable.</para>
        /// </summary>
        public int? RootMidiNoteNum
        {
            get => _rootMidiNoteNum;
            set => SetProperty(ref _rootMidiNoteNum, value);
        }
        private int? _rootMidiNoteNum;

        /// <summary>
        /// Which inversion the chord stands in: 0 root position, 1 first inversion, and so
        /// on. Null when it has not been decided.
        ///
        /// <para>Carried rather than computed because it is a reading of the chord, not a
        /// fact about it — the same set of pitches can be read different ways, and the
        /// reading is what the composer chose or the analyzer concluded.</para>
        /// </summary>
        public int? Inversion
        {
            get => _inversion;
            set => SetProperty(ref _inversion, value);
        }
        private int? _inversion;

        /// <summary>
        /// How strongly the chord asserts <see cref="RootMidiNoteNum"/> as its root, and how
        /// much harmonic tension it carries. Both are the harmonic analyzer's measures —
        /// `HarmonicAnalyzer.rootStrength` and its total tension, the same two figures the
        /// chord readout window already shows on the line under the staff (D59).
        ///
        /// <para>Null means not measured. They are CARRIED here rather than recomputed on
        /// demand so that a chord the composer wrote keeps the reading it was given; a
        /// consumer that wants a fresh measurement should analyze the notes itself rather
        /// than expect these to update.</para>
        /// </summary>
        public double? RootStrength
        {
            get => _rootStrength;
            set => SetProperty(ref _rootStrength, value);
        }
        private double? _rootStrength;

        /// <inheritdoc cref="RootStrength"/>
        public double? HarmonicTension
        {
            get => _harmonicTension;
            set => SetProperty(ref _harmonicTension, value);
        }
        private double? _harmonicTension;

        /// <summary>
        /// Ruling D386 (2026-10-20): a chord is tied exactly as a note is. Left means
        /// this chord continues the chord before it (it is not struck again); Right means
        /// it continues into the chord after it. A tied chord is stored as one segment per
        /// bar, all segments holding the same pitches, and is drawn, played and edited as
        /// one.
        ///
        /// <para>His ruling 2026-11-05: the tie is two true/false marks on the note
        /// (<see cref="ZyNote.TiedLeft"/>, <see cref="ZyNote.TiedRight"/>), and the same on
        /// a chord, "though that's the default, and individual notes of a chord may be tied
        /// over while others are not." So the chord's pair is the DEFAULT for its notes:
        /// changing a mark here writes that mark onto every note the chord holds, a note
        /// added takes the chord's pair, and each note's own pair is what sounds (playback
        /// reads the notes' marks, <see cref="SoundingNoteExpansion"/>). A mark this change
        /// leaves alone is left alone on the notes too, so a note tied or untied on its own
        /// keeps that.</para>
        ///
        /// <para>First amendment, his words the same day: "the chord may end while one of
        /// its notes continues by way of a tie." A note of the chord carrying Right while the
        /// chord does not is tied on into the plain note of its pitch beginning where the
        /// chord ends (that note carrying Left); the same the other way, a plain note tied
        /// into one note of the chord after it. Playback joins them as one sounding note,
        /// the piano roll draws no bar-line cap between them, and the notation tab draws
        /// the tie.</para>
        /// </summary>
        public TieFlags Tie
        {
            get => _tie;
            set
            {
                var now = value & TieFlags.Both;
                var changed = now ^ _tie;
                if (!SetProperty(ref _tie, now)) return;
                foreach (var note in _notes)
                {
                    if ((changed & TieFlags.Left) != 0) note.TiedLeft = (now & TieFlags.Left) != 0;
                    if ((changed & TieFlags.Right) != 0) note.TiedRight = (now & TieFlags.Right) != 0;
                }
                OnPropertyChanged(nameof(TiedLeft));
                OnPropertyChanged(nameof(TiedRight));
            }
        }
        private TieFlags _tie;

        /// <summary>The chord's tied-left mark (see <see cref="Tie"/>).</summary>
        public bool TiedLeft
        {
            get => (_tie & TieFlags.Left) != 0;
            set => Tie = value ? _tie | TieFlags.Left : _tie & ~TieFlags.Left;
        }

        /// <summary>The chord's tied-right mark (see <see cref="Tie"/>).</summary>
        public bool TiedRight
        {
            get => (_tie & TieFlags.Right) != 0;
            set => Tie = value ? _tie | TieFlags.Right : _tie & ~TieFlags.Right;
        }

        /// <summary>
        /// Puts back a chord's marks as they were saved, AFTER its notes are in and their own
        /// saved marks put back: the chord's own pair is set and the notes' pairs are left as
        /// they are. A chord saved before 2026-11-05 kept its tie on the chord alone, its
        /// notes carrying none; when no note carries a mark, the notes take the chord's pair,
        /// as they always sounded.
        /// </summary>
        public void RestoreTie(TieFlags saved)
        {
            saved &= TieFlags.Both;
            if (!_notes.Any(n => n.Tie != TieFlags.None))
                foreach (var note in _notes) note.Tie = saved;
            if (SetProperty(ref _tie, saved, nameof(Tie)))
            {
                OnPropertyChanged(nameof(TiedLeft));
                OnPropertyChanged(nameof(TiedRight));
            }
        }

        /// <summary>The lowest sounding note, or null when the chord holds none.</summary>
        public ZyNote? BassNote => _notes.Count == 0 ? null : _notes.OrderBy(n => n.MidiNoteNum).First();

        /// <summary>
        /// Whether the chord sounds its own root in the bass. False when there is no root
        /// or no note; a chord whose root does not sound is never in root position here.
        /// </summary>
        public bool IsInRootPosition =>
            RootMidiNoteNum is int root && BassNote is { } bass && bass.MidiNoteNum % 12 == root % 12;

        public ZyChord()
        {
            MetricLength = MetricLength.Quarter;
        }

        /// <summary>
        /// Adds a note to the chord. Refuses a null, a duplicate of a note already held, and
        /// anything past <see cref="MaxNotes"/>; returns whether it went in, so a caller
        /// filling a chord can tell that it was full rather than find out later that a note
        /// is missing.
        ///
        /// <para>The note's timing fields are left exactly as they are and are not read —
        /// the chord's own timing governs (see the type summary). Its pitch and velocity are
        /// what the chord uses.</para>
        /// </summary>
        public bool AddNote(ZyNote note)
        {
            if (note == null) return false;
            if (_notes.Count >= MaxNotes) return false;
            if (_notes.Any(n => ReferenceEquals(n, note))) return false;

            // The chord's marks are the default for its notes (see Tie): a note joining the
            // chord takes them, whatever it carried before — marks from another chord or
            // another bar mean nothing here. A note is tied on its own after it is in.
            note.Tie = _tie;
            _notes.Add(note);
            note.OwningChord = this;
            // A note joining a chord already placed in a composition is numbered there
            // (D448 first amendment); otherwise it is numbered with the chord when placed.
            if (OwningComposition is { } composition) note.TakeEventIdsFrom(composition);
            // D458 stage 2: a tone with no notated pitch joining a placed chord is spelled there.
            if (!note.Notated.HasPitch) Services.Editing.NotePitchSpeller.SpellWhereItStands(note);
            OnPropertyChanged(nameof(Notes));
            OnPropertyChanged(nameof(BassNote));
            OnPropertyChanged(nameof(IsInRootPosition));
            return true;
        }

        /// <summary>Removes a note from the chord; returns whether it was there to remove.</summary>
        public bool RemoveNote(ZyNote note)
        {
            if (note == null) return false;
            if (!_notes.Remove(note)) return false;
            if (ReferenceEquals(note.OwningChord, this)) note.OwningChord = null;

            OnPropertyChanged(nameof(Notes));
            OnPropertyChanged(nameof(BassNote));
            OnPropertyChanged(nameof(IsInRootPosition));
            return true;
        }

        /// <summary>Empties the chord of its notes, leaving its timing and readings alone.</summary>
        public void ClearNotes()
        {
            if (_notes.Count == 0) return;

            foreach (var note in _notes)
                if (ReferenceEquals(note.OwningChord, this)) note.OwningChord = null;
            _notes.Clear();
            OnPropertyChanged(nameof(Notes));
            OnPropertyChanged(nameof(BassNote));
            OnPropertyChanged(nameof(IsInRootPosition));
        }

        /// <summary>
        /// A deep copy: the chord's own fields, and a CLONE of every note it holds rather
        /// than the same note objects. Sharing them would let an edit to one copy's velocity
        /// reach the other, the notes being the chord's own data and not references to
        /// events living in a bar.
        /// </summary>
        public object Clone()
        {
            var copy = new ZyChord
            {
                Channel = Channel,
                StartTime = StartTime,
                AbsoluteStartTime = AbsoluteStartTime,
                MetricChronons = MetricChronons,
                PerformedChronons = PerformedChronons,
                MetricLength = MetricLength,
                RootMidiNoteNum = RootMidiNoteNum,
                Inversion = Inversion,
                RootStrength = RootStrength,
                HarmonicTension = HarmonicTension,
                Tie = Tie,
                // D141 sixth amendment (2026-12-15): who made the chord and the user's mark
                // travel with the copy. Undo and redo put copies back, and a copy that lost
                // them read "Set by user: yes" (the starting origin) after every undo.
                SourceKind = SourceKind,
                AlteredByUser = AlteredByUser,
            };

            foreach (var note in _notes)
            {
                if (note.Clone() is ZyNote clone)
                {
                    copy._notes.Add(clone);
                    clone.OwningChord = copy;
                }
            }

            return copy;
        }

        /// <summary>D458 stage 2: a chord placed in a bar spells each tone that has no notated pitch.</summary>
        protected override void OnPlaced()
        {
            foreach (var note in _notes)
                if (!note.Notated.HasPitch) Services.Editing.NotePitchSpeller.SpellWhereItStands(note);
        }

        /// <summary>The chord and each of its notes take numbers (D448 first amendment).</summary>
        internal override void TakeEventIdsFrom(Composition composition)
        {
            base.TakeEventIdsFrom(composition);
            foreach (var note in _notes) note.TakeEventIdsFrom(composition);
        }

        public override string ToString()
        {
            string pitches = string.Join(" ", _notes.OrderBy(n => n.MidiNoteNum).Select(n => n.MidiNoteNum));
            string root = RootMidiNoteNum is int r ? r.ToString() : "no root";
            string inv = Inversion is int i ? $"inv {i}" : "no inversion";
            return $"ZyChord [{pitches}] ({root}, {inv})";
        }
    }
}
