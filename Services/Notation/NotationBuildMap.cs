using System;
using System.Collections.Generic;
using Zylafaun.Models;
using AtBeat = AlphaTab.Model.Beat;
using AtNote = AlphaTab.Model.Note;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// The identity record produced by one <see cref="CompositionToAlphaTab.Build"/> run:
    /// which <see cref="ZyNote"/> produced which alphaTab <c>Note</c>, in both directions,
    /// plus the time conversions between chronons and alphaTab's timeline.
    ///
    /// <para>A map is valid ONLY for the Score built alongside it. A rebuild replaces the
    /// whole map, and nothing may cache alphaTab model references across rebuilds — the
    /// alphaTab notes it names belong to the previous Score after that (plan limitation
    /// L4, <c>Design, etc\ALPHATAB_DEEP_INTEGRATION_PLAN.md</c>).</para>
    /// </summary>
    public sealed class NotationBuildMap
    {
        /// <summary>alphaTab's fixed MIDI resolution: one quarter note = 960 ticks.</summary>
        public const double AlphaTabTicksPerQuarter = 960.0;

        private readonly Dictionary<AtNote, ZyNote> _sourceOf = new();
        private readonly Dictionary<ZyNote, List<AtNote>> _notesFor = new();
        private static readonly IReadOnlyList<AtNote> Empty = Array.Empty<AtNote>();

        // Per-bar time anchors for this build: the bar's chronon span (measured from the
        // FIRST rendered measure) and its alphaTab tick span. A measure's chronon duration
        // is a free field on the model and is NOT guaranteed to equal its written time
        // signature's length, so a flat chronons-times-constant conversion drifts by the
        // difference of every bar already passed — his 2026-09-08 cursor-sync report.
        // These anchors pin each bar exactly; within a bar the position interpolates.
        private readonly List<double> _barChrononStart = new();
        private readonly List<double> _barChrononDuration = new();
        private readonly List<double> _barTickStart = new();
        private readonly List<double> _barTickDuration = new();

        /// <summary>The source ZyNote of every rendered alphaTab note (1:1).</summary>
        public IReadOnlyDictionary<AtNote, ZyNote> SourceOf => _sourceOf;

        /// <summary>
        /// The alphaTab notes a ZyNote produced. Usually one; empty when the note was not
        /// rendered (wrong channel, no metric duration).
        /// </summary>
        public IReadOnlyList<AtNote> NotesFor(ZyNote source)
            => _notesFor.TryGetValue(source, out var list) ? list : Empty;

        /// <summary>Number of rendered notes registered.</summary>
        public int Count => _sourceOf.Count;

        internal void Register(AtNote rendered, ZyNote source)
        {
            _sourceOf[rendered] = source;
            if (!_notesFor.TryGetValue(source, out var list))
                _notesFor[source] = list = new List<AtNote>(1);
            list.Add(rendered);
        }

        // D561: a chord is drawn as its tones, and those are clones that stand in no bar
        // (SoundingNoteExpansion); the chord each drawn tone belongs to, and back, so a click or
        // a box on a tone selects the chord, as a click on any of its noteheads does in the roll.
        private readonly Dictionary<AtNote, ZyChord> _chordOf = new();
        private readonly Dictionary<ZyChord, List<AtNote>> _notesForChord = new(ReferenceEqualityComparer.Instance);

        internal void RegisterChordTone(AtNote rendered, ZyChord chord)
        {
            _chordOf[rendered] = chord;
            if (!_notesForChord.TryGetValue(chord, out var list))
                _notesForChord[chord] = list = new List<AtNote>(3);
            list.Add(rendered);
        }

        /// <summary>
        /// D561: the event a drawn note stands for in the piano roll's selection — its note, or
        /// for a tone of a chord the chord — or null when the note is not of this build.
        /// </summary>
        public ChannelEvent? SelectableEventOf(AtNote rendered)
            => _chordOf.TryGetValue(rendered, out var chord) ? chord
             : _sourceOf.TryGetValue(rendered, out var note) ? note
             : null;

        /// <summary>
        /// D561: the notes drawn for an event of the selection — a note's, or every tone of a
        /// chord; empty for a rest, an artifact, or an event not drawn in this build.
        /// </summary>
        public IReadOnlyList<AtNote> NotesForEvent(ChannelEvent source) => source switch
        {
            ZyChord chord => _notesForChord.TryGetValue(chord, out var tones) ? tones : Empty,
            ZyNote note => NotesFor(note),
            _ => Empty,
        };

        // The rest beats, for the Row Studio's staff, where a rest or an artifact is selected
        // by a click (D390 twenty-second amendment, 2026-11-03): which event each rest beat
        // was drawn for, and back.
        private readonly Dictionary<AtBeat, ChannelEvent> _restSourceOf = new();
        private readonly Dictionary<ChannelEvent, List<AtBeat>> _restBeatsFor = new();
        private static readonly IReadOnlyList<AtBeat> NoBeats = Array.Empty<AtBeat>();

        /// <summary>The source rest or artifact of every rest beat drawn for one.</summary>
        public IReadOnlyDictionary<AtBeat, ChannelEvent> RestSourceOf => _restSourceOf;

        /// <summary>The rest beats a rest or an artifact was drawn as; empty when it was not drawn.</summary>
        public IReadOnlyList<AtBeat> RestBeatsFor(ChannelEvent source)
            => _restBeatsFor.TryGetValue(source, out var list) ? list : NoBeats;

        internal void RegisterRest(AtBeat rendered, ChannelEvent source)
        {
            _restSourceOf[rendered] = source;
            if (!_restBeatsFor.TryGetValue(source, out var list))
                _restBeatsFor[source] = list = new List<AtBeat>(1);
            list.Add(rendered);
        }

        /// <summary>Records one rendered bar's time anchors, in render order. Chronon
        /// positions count from the first rendered measure (a page render's bar 0 is
        /// chronon 0 here); tick positions are alphaTab's playback timeline.</summary>
        internal void RegisterBar(double chrononStart, double chrononDuration, double tickStart, double tickDuration)
        {
            _barChrononStart.Add(chrononStart);
            _barChrononDuration.Add(Math.Max(1.0, chrononDuration));
            _barTickStart.Add(tickStart);
            _barTickDuration.Add(Math.Max(0.0, tickDuration));
        }

        /// <summary>Chronon position → alphaTab MIDI ticks (exact ratio; both sides count notated time).</summary>
        public static double AlphaTabTicksFromChronons(double chronons)
            => chronons * (AlphaTabTicksPerQuarter / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE);

        /// <summary>
        /// Chronon position → milliseconds on the score's own timeline, for driving the
        /// alphaTab cursor by position push. Uses the SCORE's flat tempo — deliberately not
        /// the app's live tempo curve: the push is derived from the tick position, so the
        /// cursor lands on the sounding beat whatever tempo the audio actually took
        /// (plan M1c/L6).
        /// </summary>
        public static double MillisecondsFromChronons(double chronons, double scoreTempoBpm)
            => AlphaTabTicksFromChronons(chronons) / AlphaTabTicksPerQuarter
               * (60000.0 / Math.Max(1.0, scoreTempoBpm));

        /// <summary>
        /// Chronon position (from the first rendered measure) → milliseconds on this
        /// build's score timeline, bar-accurately: the position's bar is found in the
        /// recorded anchors, its tick read from the bar's own tick span, and only the
        /// within-bar remainder interpolates. Falls back to the flat conversion when the
        /// build registered no bars.
        /// </summary>
        public double MillisecondsAtChronon(double chrononsFromRenderStart, double scoreTempoBpm)
        {
            int n = _barChrononStart.Count;
            if (n == 0) return MillisecondsFromChronons(chrononsFromRenderStart, scoreTempoBpm);

            // Last bar whose chronon start is at or before the position.
            int lo = 0, hi = n - 1, bar = 0;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (_barChrononStart[mid] <= chrononsFromRenderStart) { bar = mid; lo = mid + 1; }
                else hi = mid - 1;
            }

            double frac = (chrononsFromRenderStart - _barChrononStart[bar]) / _barChrononDuration[bar];
            frac = Math.Clamp(frac, 0.0, 1.0);
            double tick = _barTickStart[bar] + frac * _barTickDuration[bar];
            return tick / AlphaTabTicksPerQuarter * (60000.0 / Math.Max(1.0, scoreTempoBpm));
        }

        /// <summary>
        /// Chronon position (from the first rendered measure) → the rendered bar holding it,
        /// the alphaTab tick within that bar (interpolated across the bar's chronon span, so
        /// a bar whose chronon length differs from its written signature still reads
        /// right), and the bar's tick length. False when the build registered no bars.
        /// </summary>
        public bool TryLocateChronon(double chrononsFromRenderStart, out int barIndex, out double tickInBar, out double barTickDuration)
        {
            int n = _barChrononStart.Count;
            barIndex = 0; tickInBar = 0; barTickDuration = 0;
            if (n == 0) return false;
            int lo = 0, hi = n - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (_barChrononStart[mid] <= chrononsFromRenderStart) { barIndex = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            double frac = (chrononsFromRenderStart - _barChrononStart[barIndex]) / _barChrononDuration[barIndex];
            frac = Math.Clamp(frac, 0.0, 1.0);
            barTickDuration = _barTickDuration[barIndex];
            tickInBar = frac * barTickDuration;
            return true;
        }

        /// <summary>
        /// The inverse of <see cref="TryLocateChronon"/> (D419 third amendment, the cursor
        /// dragged in the Notation): a rendered bar and an alphaTab tick within it → the
        /// chronon position from the first rendered measure, interpolated across the bar's
        /// chronon span. The tick is held to the bar. False for a bar the build did not register.
        /// </summary>
        public bool TryChrononAt(int barIndex, double tickInBar, out double chrononsFromRenderStart)
        {
            chrononsFromRenderStart = 0;
            if (barIndex < 0 || barIndex >= _barChrononStart.Count) return false;
            double barTicks = _barTickDuration[barIndex];
            double frac = barTicks <= 0 ? 0.0 : Math.Clamp(tickInBar / barTicks, 0.0, 1.0);
            chrononsFromRenderStart = _barChrononStart[barIndex] + frac * _barChrononDuration[barIndex];
            return true;
        }

        /// <summary>A rendered bar's length in alphaTab ticks; 0 for a bar the build did not register.</summary>
        public double BarTickLength(int barIndex)
            => barIndex >= 0 && barIndex < _barTickDuration.Count ? _barTickDuration[barIndex] : 0.0;

        /// <summary>Number of bars registered by the build.</summary>
        public int BarCount => _barChrononStart.Count;

        /// <summary>End of the last recorded bar in milliseconds on this build's score
        /// timeline (the external-media duration answer). 0 when no bars are recorded.</summary>
        public double TotalMilliseconds(double scoreTempoBpm)
        {
            int n = _barTickStart.Count;
            if (n == 0) return 0.0;
            double endTick = _barTickStart[n - 1] + _barTickDuration[n - 1];
            return endTick / AlphaTabTicksPerQuarter * (60000.0 / Math.Max(1.0, scoreTempoBpm));
        }
    }
}
