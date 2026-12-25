using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using Zylafaun.Models;
using Zylafaun.Services.Analysis.Context;
using Zylafaun.Services.Analysis.Harmony;
using Zylafaun.Views.Controls;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>
    /// The chord the piano-roll cursor is crossing, on a grand staff. The piano roll's chord
    /// toggle opens this window; while it is open, every move of the cursor line (dragged by
    /// hand, or moved by playback) re-reads the notes the cursor crosses, sends them to the
    /// harmonic analyzer, and shows the result: the sounding notes as black noteheads, the
    /// root-position arrangement as the teal noteheads in the second column, the interval or
    /// chord name above the staff, and the analyzer's total tension and selected-root
    /// strength on the line under it (ruling D59, 2026-07-31: intervals are displayed and
    /// named too, and tension and root strength show for every interval and chord).
    ///
    /// <para><b>The two columns (user rulings D91, 2026-08-02, and D100, 2026-08-04):</b>
    /// the black column shows the notes EXACTLY as they stand in the composition â every
    /// sounding note at its own octave, nothing folded or dropped; the staff grows
    /// ledger-line room (and the window grows with it) to reach however high or low the
    /// music goes. The second column shows the interval or chord in ROOT POSITION for
    /// every analysis, holding ONLY tones that sound (the analyzer's interpolated stack
    /// members never appear â D100 extended D91's interval rule to every cardinality),
    /// one notehead per pitch class, the root registered at or below the lowest sounding
    /// note, and each notehead in the color of the channel holding its pitch class (the
    /// piano roll's own channel colors). The octave interval keeps its deliberate
    /// root-plus-octave two-head display.</para>
    ///
    /// <para><b>The root is marked in the sounding column too (ruling D250, 2026-08-27,
    /// first amendment same day):</b> the LOWEST sounding notehead of the root's pitch
    /// class draws in its holding channel's color inside the black border â the same look
    /// the root carries in the root-position column â so the root can be read off the
    /// actual voicing directly. Every other sounding head stays solid black, a root
    /// doubled in a higher octave included.</para>
    ///
    /// <para><b>Which notes count:</b> every sounding note on a definite-pitch surface
    /// channel, metric or ametric (ISS-196: the chant channels are ametric), whose time
    /// span contains the cursor's chronon â every <c>ZyNote</c>, plus every
    /// tone of a <c>ZyChord</c> standing there (ISS-159: the chord holds its notes inside one
    /// event, so an <c>OfType&lt;ZyNote&gt;</c> read saw an empty slice on a chord). The whole
    /// vertical slice, across all voices, which is what the cursor line crosses on screen.
    /// Indefinite-pitch (percussion) channels are left out, having no pitch to analyze.</para>
    ///
    /// <para><b>The analysis key (user ruling 2026-07-30, D58):</b> when an authored
    /// key-signature marker on the master (Foundation) channel is in force at the cursor's
    /// position, the chord is analyzed and spelled in that key, and its signature is drawn on
    /// the staff. When none is, the analysis is the key-free best guess: the notes are spelled
    /// by the flat-default rule (black keys as flats â the hover label's convention), EXCEPT
    /// a note stamped <c>Accidental.Sharp</c>/<c>DoubleSharp</c> in the composition, which
    /// spells sharp â the same stamp the piano-roll staff reads, so the two displays agree
    /// (his report 2026-09-07: a stamped F# was showing here as Gb). No signature is drawn,
    /// and the analyzer runs in its chromatic case (ruling D26) with enharmonic-thirds
    /// respelling forced, so the chord name and root position follow the interval content
    /// rather than any key.</para>
    ///
    /// <para><b>Window behavior (user ruling 2026-07-30):</b> one pixel of border, a medium
    /// light gray plate, dragged from any point on it, and closed by double-clicking it â
    /// which also turns the piano roll's chord button off. It reopens where he last dragged
    /// it, on this run and the next (D250 second amendment, 2026-10-28).</para>
    /// </summary>
    public partial class CursorChordWindow : Window
    {
        // The slice and key last displayed, so a cursor move that changes neither costs
        // nothing (the cursor publishes a new chronon on every mouse-move of the drag).
        // The slice carries each pitch's HOLDING CHANNEL too (D100): the root-position
        // column colors its tones by channel, so a change of holder redraws even when
        // the pitches themselves stand. It also carries the pitch's stamped-sharp flag,
        // so a spelling stamp alone redraws the key-free display.
        private (int Pitch, int Channel, bool SharpStamped)[] _shownSlice
            = Array.Empty<(int, int, bool)>();
        private Zylafaun.Models.KeySignature? _shownKeySignature;
        // ISS-240: the next sonority, by part, so a tonal reading of the tritone redraws
        // when what follows changes even though the slice itself stands.
        private (int Pitch, int Channel)[] _shownNext = Array.Empty<(int, int)>();
        private bool _hasShownAnything;

        public CursorChordWindow()
        {
            InitializeComponent();
            SourceInitialized += (_, _) => Zylafaun.Views.BorderlessWindowCorners.KeepSquareWithoutBorder(this);
            Plate.SizeChanged += (_, _) => { if (_holdsSize) HoldGreatestSize(); };
            _cursorRests.Tick += (_, _) => FitChordAgain();
            Closed += (_, _) => _cursorRests.Stop();
        }

        #region The size while the cursor moves

        // D250 third amendment (2026-12-23). A window that changes size makes the thread that
        // draws the program wait until the graphics side has the new size: measured, one whole
        // frame (about 16.6 ms) each time, and the piano roll scrolls on that same thread. Since
        // the readings in context were added (D598 second and fourth amendments) the window
        // changed size at most chord changes. So while the cursor moves the window only grows,
        // and keeps the greatest size the piece has needed; when the cursor has rested for a
        // second it fits the chord shown again.

        /// <summary>Normally true; false fits the window to every chord as it is shown, as
        /// before D250's third amendment. A switch in the code, not on screen.</summary>
        public static bool HoldsSizeWhileTheCursorMoves = true;

        // Calls nearer together than this are a moving cursor (a frame of playback, a drag);
        // a click on one note is a single call, and the window fits its chord at once.
        private const long MovingCallsMs = 150;
        private readonly System.Windows.Threading.DispatcherTimer _cursorRests =
            new() { Interval = System.TimeSpan.FromMilliseconds(200) };
        private const long RestedMs = 1000;
        private long _lastCursorCallMs = long.MinValue / 2;
        private bool _holdsSize;
        private double _greatestWidth, _greatestHeight;
        private WeakReference<Zylafaun.Models.Composition>? _greatestSizeOf;

        /// <summary>Told of every call for the chord at the cursor, before anything is drawn.</summary>
        private void CursorAsked(Zylafaun.Models.Composition? composition)
        {
            if (!HoldsSizeWhileTheCursorMoves) return;
            if (composition != null
                && !(_greatestSizeOf != null && _greatestSizeOf.TryGetTarget(out var last) && ReferenceEquals(last, composition)))
            {
                _greatestSizeOf = new WeakReference<Zylafaun.Models.Composition>(composition);
                LetGoOfSize();
                _greatestWidth = _greatestHeight = 0;
                _lastCursorCallMs = long.MinValue / 2;   // the first call of a piece is not a move
            }

            long now = Environment.TickCount64;
            bool moving = now - _lastCursorCallMs < MovingCallsMs;
            _lastCursorCallMs = now;
            if (!moving || _holdsSize) return;
            _holdsSize = true;
            HoldGreatestSize();
            _cursorRests.Start();
        }

        private void HoldGreatestSize()
        {
            _greatestWidth = Math.Max(_greatestWidth, Plate.ActualWidth);
            _greatestHeight = Math.Max(_greatestHeight, Plate.ActualHeight);
            Plate.MinWidth = _greatestWidth;
            Plate.MinHeight = _greatestHeight;
        }

        private void FitChordAgain()
        {
            // The timer runs on while the cursor moves; it acts once the cursor has rested.
            if (Environment.TickCount64 - _lastCursorCallMs >= RestedMs) LetGoOfSize();
        }

        private void LetGoOfSize()
        {
            _cursorRests.Stop();
            _holdsSize = false;
            Plate.MinWidth = 0;
            Plate.MinHeight = 0;
        }

        #endregion

        // The window is an ordinary one, not a see-through ("layered") one (2026-12-08). It
        // was see-through with nothing in it to see through, and a see-through window is
        // copied back from the graphics card each time it changes: with this window open, the
        // piano roll's playback frames stalled for about 46 ms each time the chord changed
        // (the Inspector's FRAMES lines). Windows 11 would round an ordinary window's corners
        // and draw its own edge round it; BorderlessWindowCorners, called from the
        // constructor's SourceInitialized, turns both off, so it looks as before.

        #region Window behavior â drag from anywhere, double-click to close

        /// <summary>
        /// True when the window was closed by the user's double-click; false when it was
        /// closed any other way â above all by the owner window taking its owned windows
        /// down at application exit. The piano roll reads this in its Closed handler
        /// (D250, 2026-08-27): only a user close is written to the persisted toggle
        /// state, so a window the exit closed reopens on the next launch.
        /// </summary>
        public bool ClosedByUser { get; private set; }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);

            // The second click of a double-click closes the window; a single click begins a
            // drag. Tested in this order because DragMove blocks until the button is released.
            if (e.ClickCount == 2)
            {
                ClosedByUser = true;
                Close();
                return;
            }

            double left = Left, top = Top;
            try { DragMove(); }
            catch (InvalidOperationException) { }
            if (Left != left || Top != top) DraggedByUser?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Raised when the user has dragged the window to a new place, and never when code
        /// moves it (the Edit Chord placement beside a chord, D381). The piano roll writes
        /// the place to the settings file so the window reopens there (D250 second
        /// amendment, 2026-10-28).
        /// </summary>
        public event EventHandler? DraggedByUser;

        /// <summary>
        /// True when the window's top-left corner at this place leaves at least 80 units of
        /// it inside the desktop, enough to see it and drag it back. A place stored while
        /// a second monitor was connected fails this once that monitor is gone.
        /// </summary>
        internal static bool IsReachableOnScreen(double left, double top, Rect desktop)
        {
            const double margin = 80;
            return left >= desktop.Left - margin && left <= desktop.Right - margin
                && top >= desktop.Top && top <= desktop.Bottom - margin;
        }

        internal static bool IsReachableOnScreen(double left, double top)
            => IsReachableOnScreen(left, top, new Rect(
                SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight));

        #endregion

        #region The chord under the cursor

        /// <summary>
        /// Read the notes <paramref name="composition"/> is sounding at <paramref name="cursorChronon"/>,
        /// find the key in force there, analyze, and show the result. Safe to call on every
        /// cursor move and on marker changes: an unchanged chord under an unchanged key
        /// redraws nothing.
        /// </summary>
        public void ShowChordAt(Zylafaun.Models.Composition? composition, ulong cursorChronon)
        {
            CursorAsked(composition);
            var notes = _notes;
            GatherPitchedNotes(composition, notes);
            var slice = SoundingSlice(notes, cursorChronon);
            var parts = PartSlice(notes, cursorChronon);
            var next = NextPartSlice(notes, cursorChronon, parts);
            Zylafaun.Models.KeySignature? signature = Services.Editing.KeyInForce.OfAllStaves(composition, cursorChronon);

            // D598 and its second amendment: under a key marker with a church mode the chord
            // is read IN CONTEXT. The incidental dissonances (passing tone, neighbor tone,
            // cambiata, escape tone, anticipation), and a suspended note until it resolves
            // (third amendment), are set aside before the root and the name are read.
            // Under any other marker, or none, the notes are read alone as before.
            // D598 fifth amendment: where the piece has a style, the style standing at the
            // cursor decides, not the key marker (ReadsInContextAt).
            Services.Analysis.Context.SonorityInContext? inContext = null;
            string notInContext = string.Empty;
            if (slice.Length >= 2 && ReadsInContextAt(composition, slice.Select(x => x.Channel), cursorChronon, signature?.Mode))
            {
                var piece = PieceInContextOf(composition!, notes);
                if (piece.ReadInContext) inContext = piece.At(cursorChronon);
                else notInContext = piece.NotInContextReason;
            }
            var contextKinds = inContext is null
                ? Array.Empty<(int, int, Services.Analysis.Context.NoteInContextKind)>()
                : inContext.Notes.Select(n => (n.MidiNoteNum, n.ChannelIndex, n.Kind)).ToArray();

            if (_hasShownAnything && slice.SequenceEqual(_shownSlice) && signature == _shownKeySignature
                && next.SequenceEqual(_shownNext) && contextKinds.SequenceEqual(_shownContextKinds)
                && notInContext == _shownNotInContext)
                return;

            bool keyChanged = !_hasShownAnything || signature != _shownKeySignature;
            _shownSlice = slice;
            _shownNext = next;
            _shownKeySignature = signature;
            _shownContextKinds = contextKinds;
            _shownNotInContext = notInContext;
            _hasShownAnything = true;

            if (keyChanged)
            {
                Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "CursorChord",
                    signature.HasValue
                        ? $"Key in force at the cursor: {KeySignatureMarkerDialog.DisplayText(signature.Value)}."
                        : "No key marker in force â key-free best guess (flat-default spelling, stamped sharps honored, chromatic analysis).");
            }

            if (inContext is not null)
            {
                // The notes set aside stay on the staff, gray, and take no part in the root
                // or the name; their kinds are said in words. D598 third amendment: a
                // suspended note is one of them until it resolves. (A suspended pitch that
                // is not gray, because the switch is off or another voice sounds the same
                // pitch as a chord tone, is still named.)
                var setAside = inContext.SetAsidePitches;
                var gray = new HashSet<int>(setAside.Select(x => x.Pitch));
                var words = setAside.Select(x => (x.Pitch, x.Kind.Words()))
                    .Concat(inContext.SuspendedPitches.Where(p => !gray.Contains(p))
                        .Select(p => (p, Services.Analysis.Context.NoteInContextKind.Suspension.Words())))
                    .ToList();
                // D598 fourth amendment: where a note is set aside, the reading from the notes
                // alone stands beside the reading in context.
                Display(slice, signature, TritoneResolutionResult.NoTritone,
                    analysisSlice: gray.Count > 0 ? slice.Where(x => !gray.Contains(x.Pitch)).ToArray() : null,
                    grayPitches: gray, pitchWords: words,
                    notesAloneBeside: ShowsBothReadings && gray.Count > 0);
                return;
            }

            // D370 first amendment: a modal key reads non-tonal — no look-ahead.
            Display(slice, signature, HarmonicAnalyzer.ReadsTonally(signature?.Mode)
                ? TritoneResolution.Classify(parts, next)
                : TritoneResolutionResult.NoTritone,
                contextNote: notInContext.Length > 0 ? "Notes alone: " + notInContext : string.Empty);
        }

        /// <summary>
        /// D598 fifth amendment (2026-12-25, his words: "Idiom/style is carried in the sketch
        /// window, which structure built there is embedded in the tree, as an integral part of
        /// the tree"): whether the chord at a time is read in context is decided by the style
        /// the sounding staves stand in there (D599: assigned in the Sketch, standing in the
        /// score). Every sounding staff in a style of the Diatonic Modal idiom: in context. Any
        /// of them in a style of another idiom: the notes alone. Where no sounding staff names
        /// a style (an imported piece; a piece older than the styles; a piece that holds only
        /// the name of a collection of styles, which is no style: D599 second amendment, the
        /// check pieces of December 2026 among them), the key marker decides as before: a
        /// church mode in context, anything else the notes alone.
        /// </summary>
        internal static bool ReadsInContextAt(Zylafaun.Models.Composition? composition, IEnumerable<int> channels,
            ulong at, string? keyMode)
        {
            if (composition is not null && Zylafaun.Models.Sketch.SketchStyles.Starting(composition.Idioms) is not null)
            {
                bool any = false;
                foreach (int channel in channels.Distinct())
                {
                    if (Services.Editing.ScoreStyles.InForce(composition, channel, at) is not { Idiom: { } idiom } record
                        || Controls.IdiomSpecControl.StyleOf(record) is null)
                        continue;
                    if (idiom.SystemKind != Zylafaun.Models.Pitch.Syntax.DiatonicModalTempered) return false;
                    any = true;
                }
                if (any) return true;
            }
            return HarmonicAnalyzer.IsModal(keyMode);
        }

        /// <summary>D598 fourth amendment (2026-12-23, his "Both readings side by side"): where
        /// a note is set aside, the window shows the reading in context and the reading from the
        /// notes alone beside each other. Normally true; false shows the reading in context only,
        /// as before the amendment. A switch in the code, not on screen.</summary>
        public static bool ShowsBothReadings = true;

        // The piece as the grammar read it, kept until the notes change. The cursor asks on
        // every move and on every frame of playback; the grammar reads the whole piece.
        private Services.Analysis.Context.PieceInContext? _pieceInContext;
        private Zylafaun.Models.Composition? _pieceInContextOf;
        private long _pieceInContextNotes;
        private (int, int, Services.Analysis.Context.NoteInContextKind)[] _shownContextKinds
            = Array.Empty<(int, int, Services.Analysis.Context.NoteInContextKind)>();
        private string _shownNotInContext = string.Empty;

        private Services.Analysis.Context.PieceInContext PieceInContextOf(
            Zylafaun.Models.Composition composition, List<PitchedNote> notes)
        {
            long stamp = notes.Count;
            foreach (var n in notes)
                stamp = unchecked(stamp * 1000003 + n.Pitch + 131 * n.Channel + (long)n.Start * 31 + (long)n.End * 17);
            if (_pieceInContext is not null && ReferenceEquals(_pieceInContextOf, composition) && stamp == _pieceInContextNotes)
                return _pieceInContext;

            var clock = System.Diagnostics.Stopwatch.StartNew();
            var channels = notes.Select(n => n.Channel).Distinct().OrderBy(c => c).ToList();
            _pieceInContext = Services.Analysis.Context.PieceInContext.Read(composition, channels);
            _pieceInContextOf = composition;
            _pieceInContextNotes = stamp;
            Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                "CursorChord",
                _pieceInContext.ReadInContext
                    ? $"Read in context: {notes.Count} notes, {_pieceInContext.SetAsideNotes.Count} set aside, {clock.ElapsedMilliseconds} ms."
                    : $"Read from the notes alone: {_pieceInContext.NotInContextReason}");
            return _pieceInContext;
        }

        /// <summary>
        /// D381 with its second amendment: shows the chord in Edit Chord mode rather than
        /// the slice at the cursor. The staff's sounding column draws the chord's notes as
        /// usual and every other note sounding at the chord's start in GRAY. The analysis
        /// (name, root-position column, values) reads the chord's own notes, or with
        /// <paramref name="analyzeAllNotes"/> every note sounding there. The next
        /// <see cref="ShowChordAt"/> redraws the cursor's chord in full.
        /// </summary>
        public void ShowChord(
            Zylafaun.Models.ZyChord chord, Zylafaun.Models.Composition? composition,
            Zylafaun.Models.KeySignature? signature, bool analyzeAllNotes)
        {
            LetGoOfSize();   // the window is placed beside the chord by its own size (D381)
            var chordSlice = chord.Notes
                .GroupBy(n => n.MidiNoteNum)
                .Select(g => (Pitch: g.Key, Channel: chord.Channel,
                    SharpStamped: g.Any(n => n.Accidental is Zylafaun.Models.Accidental.Sharp
                        or Zylafaun.Models.Accidental.DoubleSharp)))
                .OrderBy(x => x.Pitch)
                .ToArray();

            var chordPitches = new HashSet<int>(chordSlice.Select(x => x.Pitch));
            GatherPitchedNotes(composition, _notes);
            var others = SoundingSlice(_notes, chord.AbsoluteStartTime)
                .Where(x => !chordPitches.Contains(x.Pitch))
                .ToArray();

            var all = chordSlice.Concat(others).OrderBy(x => x.Pitch).ToArray();
            var gray = new HashSet<int>(others.Select(x => x.Pitch));

            _hasShownAnything = false;   // the cursor's next push redraws in full
            Display(all, signature, TritoneResolutionResult.NoTritone,
                analysisSlice: analyzeAllNotes ? all : chordSlice, grayPitches: gray);
        }

        /// <summary>One sounding note of a definite-pitch metric surface channel, with its
        /// time span.</summary>
        internal readonly record struct PitchedNote(int Pitch, int Channel, ulong Start, ulong End, bool SharpStamped);

        /// <summary>
        /// The list <see cref="GatherPitchedNotes"/> fills, kept from call to call. During
        /// playback the window is asked on every frame; a new list of every note in the
        /// piece each time (about 8,000 notes in his Beethoven) was large enough to be put
        /// in the large-object part of memory, and the trace of 2026-12-08 counted
        /// 172 full collections in four minutes started by those lists alone.
        /// </summary>
        private readonly List<PitchedNote> _notes = new();

        /// <summary>
        /// Every note on a definite-pitch metric surface channel, read once per cursor move.
        /// ISS-159 (the readout's face of it, his report 2026-08-15): SoundingNotes, not
        /// OfType&lt;ZyNote&gt; â a committed chord is one event holding its notes inside it,
        /// so the cursor standing on one read an empty slice and the window showed nothing.
        /// A chord's tones are read with the chord's own channel and time span, which is
        /// exactly what the containment tests read.
        /// </summary>
        /// <remarks>
        /// Reads a chord's tones in place rather than through
        /// <see cref="Zylafaun.Models.SoundingNoteExpansion.SoundingNotes(Zylafaun.Models.ZyChord?)"/>:
        /// the same pitch and accidental from each held note, the same channel, start and
        /// length from the chord, without making a copy of every chord tone on every frame.
        /// Fills <paramref name="result"/> after clearing it.
        /// </remarks>
        internal static void GatherPitchedNotes(Zylafaun.Models.Composition? composition, List<PitchedNote> result)
        {
            result.Clear();
            if (composition == null) return;

            // ISS-196: the ametric (chant) pitch channels count as well — the window read
            // metric channels only, so over chant it found no notes and stood blank.
            var pitchedChannels = new HashSet<int>();
            foreach (var entry in composition.ChannelMetadata)
                if (entry.Value?.ChannelKind is Zylafaun.Models.ChannelKind.MetricPitchSurface
                        or Zylafaun.Models.ChannelKind.AmetricPitchSurface)
                    pitchedChannels.Add(entry.Key);
            if (pitchedChannels.Count == 0) return;

            try
            {
                foreach (var measure in composition.Measures)
                {
                    for (int b = 0; b < measure.ChannelCount; b++)
                    {
                        var events = measure.GetChannelBar(b)?.Events;
                        if (events == null) continue;
                        for (int i = 0; i < events.Count; i++)
                        {
                            switch (events[i])
                            {
                                case Zylafaun.Models.ZyNote n:
                                    AddPitchedNote(result, pitchedChannels, n.MidiNoteNum, n.Channel,
                                        n.AbsoluteStartTime, n.MetricChronons, n.Accidental);
                                    break;
                                case Zylafaun.Models.ZyChord chord:
                                    if (!pitchedChannels.Contains(chord.Channel)) break;
                                    ulong chordStart = chord.AbsoluteStartTime;
                                    foreach (var held in chord.Notes)
                                        AddPitchedNote(result, pitchedChannels, held.MidiNoteNum, chord.Channel,
                                            chordStart, chord.MetricChronons, held.Accidental);
                                    break;
                            }
                        }
                    }
                }
            }
            catch
            {
                result.Clear();
            }
        }

        private static void AddPitchedNote(
            List<PitchedNote> result, HashSet<int> pitchedChannels, int pitch, int channel,
            ulong start, ulong? metricChronons, Zylafaun.Models.Accidental accidental)
        {
            if (!pitchedChannels.Contains(channel)
                || !metricChronons.HasValue || metricChronons.Value <= 0)
                return;
            result.Add(new PitchedNote(pitch, channel, start, start + metricChronons.Value,
                accidental is Zylafaun.Models.Accidental.Sharp
                    or Zylafaun.Models.Accidental.DoubleSharp));
        }

        /// <summary>
        /// Every distinct MIDI pitch sounding at <paramref name="t"/> â the vertical slice the
        /// cursor line crosses â each with the CHANNEL holding it (a pitch two channels sound
        /// in unison reports the lower channel index) and whether any holder stamps it with a
        /// sharp spelling (the key-free display honors the stamp; his report 2026-09-07).
        /// </summary>
        private static (int Pitch, int Channel, bool SharpStamped)[] SoundingSlice(
            List<PitchedNote> notes, ulong t)
        {
            return notes
                .Where(n => n.Start <= t && t < n.End)
                .GroupBy(n => n.Pitch)
                .Select(g => (Pitch: g.Key, Channel: g.Min(n => n.Channel),
                    SharpStamped: g.Any(n => n.SharpStamped)))
                .OrderBy(x => x.Pitch)
                .ToArray();
        }

        /// <summary>ISS-240: the slice at <paramref name="t"/> by PART â every distinct
        /// (pitch, channel) pair, so a pitch two parts double appears once per part, as the
        /// tritone-resolution reading needs to follow each part.</summary>
        private static (int Pitch, int Channel)[] PartSlice(List<PitchedNote> notes, ulong t)
        {
            return notes
                .Where(n => n.Start <= t && t < n.End)
                .Select(n => (n.Pitch, n.Channel))
                .Distinct()
                .OrderBy(x => x.Pitch).ThenBy(x => x.Channel)
                .ToArray();
        }

        /// <summary>ISS-240: the NEXT sonority after <paramref name="t"/> â the slice at the
        /// first later moment where the set of sounding (pitch, part) pairs differs from
        /// <paramref name="current"/>. Sustained notes carry over into it. Empty when the
        /// music ends without a change.</summary>
        internal static (int Pitch, int Channel)[] NextPartSlice(
            List<PitchedNote> notes, ulong t, (int Pitch, int Channel)[] current)
        {
            // The moments after t where a note starts or ends, visited in time order by
            // finding the earliest one past the last visited: usually the first differs,
            // so this is one or two passes over the notes. (A sorted set of every later
            // moment in the piece was built here on every frame of playback.)
            ulong after = t;
            while (true)
            {
                bool found = false;
                ulong m = ulong.MaxValue;
                foreach (var n in notes)
                {
                    if (n.Start > after && n.Start <= m) { m = n.Start; found = true; }
                    if (n.End > after && n.End <= m) { m = n.End; found = true; }
                }
                if (!found) return Array.Empty<(int, int)>();
                var slice = PartSlice(notes, m);
                if (!slice.SequenceEqual(current)) return slice;
                after = m;
            }
        }

        /// <summary>Draw the given slice on the staff â spelled by the key when one governs,
        /// by the flat-default rule (stamped sharps honored) when none does â and, when it
        /// makes a chord, name it.</summary>
        private void Display(
            (int Pitch, int Channel, bool SharpStamped)[] slice,
            Zylafaun.Models.KeySignature? signature,
            TritoneResolutionResult resolution,
            (int Pitch, int Channel, bool SharpStamped)[]? analysisSlice = null,
            ISet<int>? grayPitches = null,
            IReadOnlyList<(int Pitch, string Words)>? pitchWords = null,
            string contextNote = "",
            bool notesAloneBeside = false)
        {
            // D381 second amendment: the staff draws `slice`; the analysis reads
            // `analysisSlice` (the same notes unless a chord edit says otherwise), and
            // the pitches in `grayPitches` are drawn gray and never marked as the root.
            analysisSlice ??= slice;
            int[] displayPitches = slice.Select(x => x.Pitch).ToArray();
            int[] pitches = analysisSlice.Select(x => x.Pitch).ToArray();
            var sharpStamped = new HashSet<int>(
                slice.Where(x => x.SharpStamped).Select(x => x.Pitch));
            // D100: each pitch class maps to the channel of its LOWEST holder,
            // and the root-position column colors its noteheads with the piano
            // roll's own channel colors.
            var pcChannel = new Dictionary<int, int>();
            foreach (var (p, ch, _) in analysisSlice)
            {
                int pc = ((p % 12) + 12) % 12;
                if (!pcChannel.ContainsKey(pc)) pcChannel[pc] = ch;
            }
            System.Windows.Media.Color? ColorOfPc(int pc)
                => pcChannel.TryGetValue(pc, out int ch)
                    ? Controls.NoteChannelColors.FillColor(ch)
                    : null;
            KeyDiatonic? key = null;
            try
            {
                HarmonicAnalysisService.EnsureInitialized();
                // D404 second amendment: built from the marker's stored note name, so an
                // F♯ major piece shows six sharps here, not G♭ major's six flats.
                if (signature.HasValue)
                    key = HarmonicAnalysisService.CreateKeyFromSignature(signature.Value);
            }
            catch
            {
                key = null;
            }

            ChordStaff.KeySignature = HarmonicAnalysisToGrandStaff.BuildKeySignature(key);

            // The sounding notes: key spelling when a key governs; otherwise flat-default
            // with each note's own stamped sharp honored (the same stamp the staff reads).
            var spelled = key != null
                ? HarmonicAnalysisToGrandStaff.BuildSpelledChord(displayPitches, key)
                : HarmonicAnalysisToGrandStaff.BuildFlatSpelledChord(
                    displayPitches, sharpStamped.Contains);

            // The analysis. Ruling D59 (2026-07-31): every interval and chord is analyzed
            // and shown â the interval or chord name above the staff, the total tension
            // and the selected root's strength under it. Ruling D91 (2026-08-02, amending
            // D24's display rule): the root-position column shows for EVERY interval and
            // chord â an interval's column holds only its two sounding pitch classes (the
            // stack's interpolated members are left out), the octave shows its root with
            // the octave above. Two or more different pitches qualify â the analyzer
            // refuses a single note or a unison.
            ChordNameText.Text = string.Empty;
            AnalysisValuesText.Text = string.Empty;
            List<Controls.GrandStaffChordControl.SpelledChordNote>? rootPosition = null;
            if (pitches.Length >= 2)
            {
                try
                {
                    SpellingContext spelling = key != null
                        ? SpellingContext.FromKey(key)
                        : HarmonicAnalysisToGrandStaff.FlatChromaticSpelling(
                            pitches, sharpStamped.Contains);
                    var analyzer = HarmonicAnalysisService.Analyze(pitches, spelling);
                    // ISS-240: in tonal mode a resolved diminished chord roots on its
                    // leading tone — applied before the name and root position are read.
                    analyzer.ApplyTonalResolution(resolution);
                    // His order 2026-12-22: the chord's name and its inversion's name.
                    string inversion = HarmonicAnalysisReadouts.InversionName(analyzer);
                    ChordNameText.Text = (analyzer.ChordName ?? string.Empty)
                        + (inversion.Length > 0 ? ", " + inversion : string.Empty);
                    // D100 (2026-08-04): only SOUNDING tones, one head per pitch
                    // class, the root registered at or below the lowest sounding
                    // note, each head in its holding channel's color.
                    rootPosition = HarmonicAnalysisToGrandStaff
                        .BuildSoundingRootPositionChord(analyzer, pitches, ColorOfPc);
                    AnalysisValuesText.Text = AnalysisValuesLine(analyzer);
                }
                catch (Exception ex)
                {
                    Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                        "CursorChord",
                        $"Analysis failed for [{string.Join(" ", pitches)}]: {ex.Message}");
                }
            }
            else if (pitches.Length == 1)
            {
                // ISS-196: a single note (or a unison) is named by its spelling and
                // octave where a chord's name stands — "Bb3", the chord name's own
                // b and # — with no root-position column and no values line.
                var candidates = spelled != null && spelled.Any(n => n.MidiPitch == pitches[0])
                    ? spelled
                    : HarmonicAnalysisToGrandStaff.BuildFlatSpelledChord(pitches, sharpStamped.Contains);
                foreach (var n in candidates)
                    if (n.MidiPitch == pitches[0]) { ChordNameText.Text = SingleNoteName(n); break; }
            }

            // D250 (2026-08-27), first amendment same day: the sounding column MARKS
            // THE ROOT â the LOWEST sounding note whose pitch class is the analysis
            // root's (the root-position column's bottom head names that class). That
            // one head draws in the color of the channel holding it, inside the black
            // border: the same look the root carries in the root-position column.
            // Every other sounding head keeps the column's solid black â a root
            // doubled in a higher octave is NOT marked ("only color the lowest
            // root"). With no analysis (one pitch, a unison, or a failure) nothing
            // is marked.
            if (spelled != null && rootPosition != null && rootPosition.Count > 0)
            {
                int rootPc = ((rootPosition[0].MidiPitch % 12) + 12) % 12;
                var channelOfPitch = new Dictionary<int, int>();
                foreach (var (p, ch, _) in slice) channelOfPitch[p] = ch;
                int lowestRootIdx = -1;
                var analyzed = new HashSet<int>(pitches);
                for (int i = 0; i < spelled.Count; i++)
                {
                    if (!analyzed.Contains(spelled[i].MidiPitch)) continue;   // D381: only an analyzed note is the root
                    if (((spelled[i].MidiPitch % 12) + 12) % 12 != rootPc) continue;
                    if (lowestRootIdx < 0 || spelled[i].MidiPitch < spelled[lowestRootIdx].MidiPitch)
                        lowestRootIdx = i;
                }
                if (lowestRootIdx >= 0
                    && channelOfPitch.TryGetValue(spelled[lowestRootIdx].MidiPitch, out int rootChannel))
                    spelled[lowestRootIdx] = spelled[lowestRootIdx] with
                    {
                        NoteColor = Controls.NoteChannelColors.FillColor(rootChannel)
                    };
            }

            // D381 second amendment: the other channels' notes beside an edited chord are
            // drawn gray; the root mark, when the analysis put the root on one, stays.
            if (spelled != null && grayPitches != null && grayPitches.Count > 0)
            {
                for (int i = 0; i < spelled.Count; i++)
                {
                    if (!grayPitches.Contains(spelled[i].MidiPitch) || spelled[i].NoteColor != null) continue;
                    spelled[i] = spelled[i] with { NoteColor = System.Windows.Media.Colors.Gray };
                }
            }

            // D598 second amendment: the kinds read in context, in words under the values line
            // ("D5 passing tone"), or why the piece was read from the notes alone. The line
            // takes no room while it is empty.
            string contextLine = contextNote;
            if (pitchWords != null && pitchWords.Count > 0)
            {
                var named = spelled ?? HarmonicAnalysisToGrandStaff.BuildFlatSpelledChord(displayPitches, sharpStamped.Contains);
                var said = new List<string>();
                foreach (var (pitch, words) in pitchWords)
                    foreach (var n in named)
                        if (n.MidiPitch == pitch) { said.Add(SingleNoteName(n) + " " + words); break; }
                contextLine = string.Join("    ", said);
            }
            ContextText.Text = contextLine;
            ContextText.Visibility = contextLine.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

            // D598 fourth amendment: both readings side by side. On the left the reading in
            // context (the one the name line, the staff and the values line show); on the right
            // the reading of every sounding note, the gray ones counted. Each with its root's
            // note name, because the staff marks the root of the reading in context only.
            var alone = notesAloneBeside
                ? ReadingOfTheNotesAlone(displayPitches, key, sharpStamped.Contains)
                : (Name: string.Empty, Root: string.Empty);
            bool both = alone.Name.Length > 0;
            BothReadingsGrid.Visibility = both ? Visibility.Visible : Visibility.Collapsed;
            InContextNameText.Text = both ? ChordNameText.Text : string.Empty;
            InContextRootText.Text = both && rootPosition is { Count: > 0 } ? "Root " + NoteLetterName(rootPosition[0]) : string.Empty;
            NotesAloneNameText.Text = alone.Name;
            NotesAloneRootText.Text = alone.Root.Length > 0 ? "Root " + alone.Root : string.Empty;

            if (spelled != null && spelled.Count > 0)
            {
                ChordStaff.ChordPitches = null;
                ChordStaff.SpelledChord = spelled;
            }
            else
            {
                ChordStaff.SpelledChord = null;
                ChordStaff.ChordPitches = displayPitches.Length > 0 ? displayPitches : null;
            }
            ChordStaff.RootPositionChord = rootPosition;
        }

        /// <summary>ISS-196: a lone note's name — letter, accidental (b, #, % double flat,
        /// * double sharp, as the chord names and the studio's readouts write them) and the
        /// LETTER's octave, so C♭4 (sounding B3) reads "Cb4".</summary>
        internal static string SingleNoteName(Controls.GrandStaffChordControl.SpelledChordNote n)
        {
            int offset = n.Accidental switch
            {
                Controls.GrandStaffChordControl.SpelledAccidental.Flat => -1,
                Controls.GrandStaffChordControl.SpelledAccidental.Sharp => 1,
                Controls.GrandStaffChordControl.SpelledAccidental.DoubleFlat => -2,
                Controls.GrandStaffChordControl.SpelledAccidental.DoubleSharp => 2,
                _ => 0,
            };
            return NoteLetterName(n) + ((n.MidiPitch - offset) / 12 - 1);
        }

        /// <summary>A note's name without its octave: letter and accidental ("F", "Bb", "C#"),
        /// in the same characters as <see cref="SingleNoteName"/>. A root is named so.</summary>
        internal static string NoteLetterName(Controls.GrandStaffChordControl.SpelledChordNote n)
        {
            string accidental = n.Accidental switch
            {
                Controls.GrandStaffChordControl.SpelledAccidental.Flat => "b",
                Controls.GrandStaffChordControl.SpelledAccidental.Sharp => "#",
                Controls.GrandStaffChordControl.SpelledAccidental.DoubleFlat => "%",
                Controls.GrandStaffChordControl.SpelledAccidental.DoubleSharp => "*",
                _ => "",
            };
            return "CDEFGAB"[Math.Clamp(n.LetterStep, 0, 6)] + accidental;
        }

        /// <summary>D598 fourth amendment: the reading of the given pitches by themselves, no
        /// note set aside: the chord's name with its inversion, and the root's note name. Both
        /// empty where the analyzer gives nothing (one pitch, a unison).</summary>
        internal static (string Name, string Root) ReadingOfTheNotesAlone(
            int[] pitches, KeyDiatonic? key, Func<int, bool>? sharpStamped = null)
        {
            try
            {
                if (pitches.Distinct().Count() < 2) return (string.Empty, string.Empty);
                HarmonicAnalysisService.EnsureInitialized();
                SpellingContext spelling = key != null
                    ? SpellingContext.FromKey(key)
                    : HarmonicAnalysisToGrandStaff.FlatChromaticSpelling(pitches, sharpStamped);
                var analyzer = HarmonicAnalysisService.Analyze(pitches, spelling);
                string inversion = HarmonicAnalysisReadouts.InversionName(analyzer);
                string name = (analyzer.ChordName ?? string.Empty) + (inversion.Length > 0 ? ", " + inversion : string.Empty);
                var column = HarmonicAnalysisToGrandStaff.BuildSoundingRootPositionChord(analyzer, pitches, null);
                return (name, column is { Count: > 0 } ? NoteLetterName(column[0]) : string.Empty);
            }
            catch { return (string.Empty, string.Empty); }
        }

        /// <summary>
        /// The values line under the staff: the analyzer's total tension (Turbulence +
        /// Resonance, ruling D24) and the strength of the root it selected â the SELECTED
        /// root's row (D164, 2026-08-13; it read the arbitrated naming row before, which
        /// under D101's method preference need not be the selected root's). The octave is
        /// the one case with no root strength â its stacked-thirds machinery never runs
        /// (root = the lower tone by rule) â so it shows tension alone.
        /// </summary>
        private static string AnalysisValuesLine(HarmonicAnalyzer an)
        {
            string line = $"Tension {an.TotalTension:F2}";
            if (an.SelectedRootRowIdx >= 0 && an.RectifiedChordMetaData != null)
                line += $"    Root strength {an.RectifiedChordMetaData[an.SelectedRootRowIdx].rootStrength:F2}";
            // ISS-240: how the tritone moves into the next sonority, in tonal mode only.
            if (HarmonicAnalyzer.SelectedHindemithContext == HindemithContext.Tonal)
            {
                string? tritone = an.Resolution.Kind switch
                {
                    TritoneResolutionKind.Full => "Tritone resolves",
                    TritoneResolutionKind.PartialTransferred => "Tritone resolves partly (other parts)",
                    TritoneResolutionKind.PartialContrary => "Tritone resolves partly (contrary to a consonance)",
                    TritoneResolutionKind.Unresolved => "Tritone unresolved",
                    _ => null,
                };
                if (tritone != null) line += $"    {tritone}";
            }
            return line;
        }

        #endregion
    }
}
