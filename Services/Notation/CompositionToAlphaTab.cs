using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using AtAccidentalMode = AlphaTab.Model.NoteAccidentalMode;
using AtKeySignature = AlphaTab.Model.KeySignature;
using AtKeySignatureType = AlphaTab.Model.KeySignatureType;
using AtScore = AlphaTab.Model.Score;
using AtTrack = AlphaTab.Model.Track;
using AtBar = AlphaTab.Model.Bar;
using AtVoice = AlphaTab.Model.Voice;
using AtBeat = AlphaTab.Model.Beat;
using AtBeatStyle = AlphaTab.Model.BeatStyle;
using AtBeatSubElement = AlphaTab.Model.BeatSubElement;
using AtNote = AlphaTab.Model.Note;
using AtMasterBar = AlphaTab.Model.MasterBar;
using AtDuration = AlphaTab.Model.Duration;
using AtClef = AlphaTab.Model.Clef;
using AtOttavia = AlphaTab.Model.Ottavia;
using AtBarStyle = AlphaTab.Model.BarStyle;
using AtBarSubElement = AlphaTab.Model.BarSubElement;
using AtColor = AlphaTab.Model.Color;
using AtBarLineStyle = AlphaTab.Model.BarLineStyle;
using ClefType = Zylafaun.Models.Theory.ClefType;
using FiveLineStaff = Zylafaun.Models.Theory.FiveLineStaff;
using AtSettings = AlphaTab.Settings;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// Converts a metric Zylafaun measure sequence (from a <see cref="Composition"/> or an
    /// <see cref="InputWorkspace"/>) into an alphaTab <c>Score</c> for standard-notation display.
    ///
    /// <para><b>Metric material only.</b> The boundary is metric vs a-metric, NOT chant vs composed:
    /// pseudo-metric chant renders fine here; a-metric content (ZyAMNote/ZyAMRest, free rhythm)
    /// is quantized to the nearest notatable value by the duration mapping and will not render
    /// faithfully — that content belongs on the piano roll.</para>
    ///
    /// <para>Mapping notes (verified against alphaTab 1.8.3 source):
    /// pitch <c>realValue = Octave*12 + Tone</c> IS the MIDI number, so Octave=MIDI/12, Tone=MIDI%12;
    /// duration is a near-identity map because <see cref="MetricLength.BaseNote"/> uses the same
    /// 1/2/4/8… convention as alphaTab's <c>Duration</c> enum. Accidentals are left to alphaTab —
    /// which spells every black key as a sharp while no key signature is drawn — UNLESS the
    /// caller supplies the staff letters (D397, 2026-10-23): then each note is forced onto the
    /// letter the key or mode in force writes it on (<see cref="StaffLetterMap"/>), so a B♭ is a
    /// B with a flat and a stepped note lands on the position the step meant.</para>
    /// </summary>
    public static class CompositionToAlphaTab
    {
        // Before the first score is built, so before the engine lays any out (D399 seventh amendment).
        static CompositionToAlphaTab() => EngravedKeyChanges.Install();

        /// <summary>
        /// Builds an alphaTab Score from an ordered measure list. Each channel in
        /// <paramref name="channelIndices"/> becomes one Track/staff; each measure becomes one
        /// global MasterBar plus one Bar per track. Simultaneous notes on a channel are grouped
        /// into a single chord Beat.
        /// </summary>
        /// <param name="measures">Ordered measures (Composition.Measures or InputWorkspace.Measures).</param>
        /// <param name="channelIndices">Channels to render as tracks, in score order. Empty ⇒ channel 0.</param>
        /// <param name="title">Score title (may be empty).</param>
        /// <param name="nameOf">Optional channel-index ⇒ track-name resolver.</param>
        /// <param name="map">Optional identity record: filled with ZyNote ⇄ rendered-note pairs
        /// for this build (cursor drive, coloring, click selection). Valid only for the
        /// returned Score — see <see cref="NotationBuildMap"/>.</param>
        /// <param name="lettersForBar">Optional: the staff letters in force for a channel at a
        /// measure (D397 and its first amendment) — the composition's own key-signature marker,
        /// never MIDI. Given, each staff bar takes that key signature (alphaTab draws it at the
        /// start of a line and wherever it changes, and drops the accidentals it covers) and
        /// every note's accidental is forced to the letter the map writes it on; null leaves
        /// the bars in C and the spelling to alphaTab (the Row Studio's staff keeps the engine's
        /// spelling until that thread says otherwise).</param>
        /// <param name="clefForBar">Optional: the clef in force for a channel at a measure
        /// (D408 second amendment) — its clef marker, else the clef its metadata names; null
        /// where neither says, and then treble or bass is chosen by the notes' register, as
        /// when no resolver is given.</param>
        /// <param name="artifactColor">Optional: the color an ARTIFACT's rest shapes are drawn
        /// in (D390 twentieth amendment, 2026-11-03: "Can we indicate the artifacts in the
        /// notation by setting them purple in color?") — an artifact being a
        /// <see cref="ZyArtifact"/> or a rest marked as one (<see cref="StreamPush.IsArtifact"/>).
        /// Null, the default, draws them black like rests; only the Row Studio's staff passes
        /// one so far.</param>
        /// <param name="keyChangesInBar">Optional: where a channel's key changes inside a measure
        /// (D399 seventh amendment) — drawn before the first note or rest starting there or
        /// after it, whose accidentals and those after it follow the new key. Null, or an engine
        /// that could not be extended (<see cref="EngravedKeyChanges.IsInstalled"/>): the change
        /// shows from the next bar.</param>
        public static AtScore Build(
            IReadOnlyList<Measure> measures,
            IReadOnlyList<int> channelIndices,
            string title = "",
            Func<int, string>? nameOf = null,
            NotationBuildMap? map = null,
            Func<int, Measure, StaffLetterMap>? lettersForBar = null,
            Measure? courtesyFrom = null,
            Func<int, Measure, ClefType?>? clefForBar = null,
            AtColor? artifactColor = null,
            Func<int, Measure, IReadOnlyList<KeyChangeInMeasure>>? keyChangesInBar = null)
        {
            if (measures == null) throw new ArgumentNullException(nameof(measures));
            if (channelIndices == null || channelIndices.Count == 0)
                channelIndices = new[] { 0 };

            var score = new AtScore { Title = title ?? string.Empty };

            // One global MasterBar per measure (carries the time signature, shared across tracks).
            foreach (var m in measures)
            {
                var sig = MeterLookup.SharedTime(m);
                score.AddMasterBar(new AtMasterBar
                {
                    TimeSignatureNumerator = Math.Max(1, sig.BeatsPerMeasure),
                    TimeSignatureDenominator = Math.Max(1, sig.BeatUnit)
                });
            }

            // alphaTab needs at least one bar to render anything.
            if (measures.Count == 0)
                score.AddMasterBar(new AtMasterBar { TimeSignatureNumerator = 4, TimeSignatureDenominator = 4 });

            // D400: the courtesy bar. When the measure after this run brings a new time or
            // key signature, one more bar closes the run carrying that measure's signatures
            // and nothing else — no notes, no rest, no closing bar line — so a page ending
            // there shows the change before the page turn, as a score does at a system's end.
            // alphaTab draws a time signature only where it changes, a key signature at a
            // line's start and where it changes, so the bar shows exactly what is new.
            bool courtesy = courtesyFrom != null && measures.Count > 0;
            if (courtesy)
            {
                var sig = MeterLookup.SharedTime(courtesyFrom);
                score.AddMasterBar(new AtMasterBar
                {
                    TimeSignatureNumerator = Math.Max(1, sig.BeatsPerMeasure),
                    TimeSignatureDenominator = Math.Max(1, sig.BeatUnit)
                });
            }

            int barCount = Math.Max(1, measures.Count);

            foreach (var ch in channelIndices)
            {
                var track = new AtTrack { Name = nameOf?.Invoke(ch) ?? $"Voice {ch}" };
                // alphaTab writes a staff's name cut at ten letters ("Second Ten"); names as long as the
                // longest of VoiceStaffNames, "Second Soprano", stand whole beside their staff (C209).
                if (track.Name.Length is > 10 and <= 14) track.ShortName = track.Name;
                track.EnsureStaveCount(1);
                var staff = track.Staves[0];
                var registerClef = ChooseClef(measures, ch) == AtClef.F4 ? ClefType.BassF : ClefType.TrebleG;

                // Tie-origin candidates from the previous beat, carried across bar lines within this voice.
                var prevBeatNotes = new List<(AtNote note, int midi)>();

                // D397 first amendment: each bar's key signature is the composition's own
                // marker in force on this channel at the bar — the letters the caller
                // resolves — never anything read from MIDI. Resolved for every bar first (the
                // courtesy bar last) because a chant mode's letter (D408) is drawn over a
                // placeholder signature chosen across the whole run of bars it governs.
                int slots = barCount + (courtesy ? 1 : 0);
                var lettersAt = new StaffLetterMap?[slots];
                if (lettersForBar != null)
                {
                    for (int mi = 0; mi < barCount && mi < measures.Count; mi++)
                        lettersAt[mi] = lettersForBar(ch, measures[mi]);
                    if (courtesy) lettersAt[barCount] = lettersForBar(ch, courtesyFrom!);
                }
                // Each bar's clef is the one in force there (a clef alphaTab cannot draw, or
                // none named, takes the register's treble or bass). D408 sixth amendment
                // (2026-11-22): a chant mode's letter stands in the key signature's place and
                // leaves the clef alone — the clef sign is drawn as it is, and the notes are
                // placed for it (before, the letter carried the clef as a superscript in the
                // clef sign's place, and every clef under it was read as a treble clef).
                var clefAt = new ClefType[slots];
                for (int slot = 0; slot < slots; slot++)
                {
                    var slotMeasure = slot < measures.Count ? measures[slot] : courtesy && slot == barCount ? courtesyFrom : null;
                    var named = slotMeasure != null ? clefForBar?.Invoke(ch, slotMeasure) : null;
                    clefAt[slot] = named is ClefType c && EngravedClef(c) != null ? c : registerClef;
                }

                var drawnKeys = DrawnKeySignatures(lettersAt, slot =>
                    slot < measures.Count ? EventsOf(measures[slot], ch).OfType<ZyNote>() : Enumerable.Empty<ZyNote>());

                var shownAlready = new List<int>();
                for (int mi = 0; mi < barCount; mi++)
                {
                    var bar = NewBar(clefAt[mi]);
                    staff.AddBar(bar);
                    var voice = new AtVoice();
                    bar.AddVoice(voice);

                    var measure = mi < measures.Count ? measures[mi] : null;

                    // A change of key between bars is drawn where it happens; a minor key is
                    // named as such. A chant mode's bar carries its placeholder.
                    var staffLetters = measure != null ? lettersAt[mi] : null;
                    var chantMark = ApplyKeySignature(bar, staffLetters, drawnKeys[mi]);

                    // D408: on a chant bar no sharps or flats are drawn (the letter stands in
                    // their place), so every altered note carries its own accidental, once per
                    // bar and staff position, restated after another — the rule a staff with no
                    // signature follows. The placeholder's own sharps or flats must not hide or
                    // add any: a note needing no sign is forced to none, its letter natural.
                    var drawnInBar = chantMark != null ? new Dictionary<(int Letter, int Octave), int>() : null;
                    int beatIndex = 0;

                    // D399 seventh amendment: the keys that begin inside the measure, and the signature
                    // last drawn on the staff.
                    var keyChanges = measure != null && staffLetters != null && EngravedKeyChanges.IsInstalled
                        ? keyChangesInBar?.Invoke(ch, measure) ?? Array.Empty<KeyChangeInMeasure>()
                        : Array.Empty<KeyChangeInMeasure>();
                    int nextChange = 0;
                    bool changedInBar = false;

                    // D386: a chord is notated as its tones, each carrying its own tie marks
                    // (SoundingNotes; the chord's are their default, D445), so a tied chord is
                    // drawn tied like a tied note, and one note of a chord tied on into a
                    // plain note, or a plain note into one note of a chord, is drawn tied too.
                    // Before 2026-10-20 chords were left out of the notation altogether.
                    // D561: each drawn chord tone remembers its chord, for the selection.
                    var chordOfTone = map != null ? new Dictionary<ZyNote, ZyChord>(ReferenceEqualityComparer.Instance) : null;
                    var events = measure != null ? EventsOf(measure, ch, chordOfTone) : new List<ChannelEvent>();

                    if (events.All(e => e is ZyArtifact))
                    {
                        // Empty bar ⇒ a full-bar rest so the staves stay aligned and readable.
                        var wholeBar = new AtBeat { Duration = AtDuration.Whole };
                        if (artifactColor != null && events.Count > 0) ColorRest(wholeBar, artifactColor);
                        voice.AddBeat(wholeBar);
                        prevBeatNotes.Clear();
                        continue;
                    }

                    // Group simultaneous events (same onset) into one beat: a chord for notes,
                    // a single rest beat when the onset carries only rests.
                    foreach (var group in events.GroupBy(e => e.StartTime).OrderBy(g => g.Key))
                    {
                        // A key that begins at or before this note or rest, and after the one before
                        // it, is drawn before this one and governs from here.
                        var before = staffLetters;
                        while (nextChange < keyChanges.Count && keyChanges[nextChange].Offset <= group.Key)
                            staffLetters = keyChanges[nextChange++].Letters;
                        EngravedKeyChanges.Change? change = null;
                        if (!ReferenceEquals(before, staffLetters) && before != null && staffLetters != null
                            && (before.Signature != staffLetters.Signature || !Equals(before.ModeMark, staffLetters.ModeMark)))
                        {
                            var mark = staffLetters.ModeMark;
                            change = new EngravedKeyChanges.Change(mark, mark != null ? 0 : staffLetters.Signature,
                                mark == null && staffLetters.Signature == 0 && before.ModeMark == null ? before.Signature : 0,
                                staffLetters.ModeSignature ?? staffLetters.Signature, keyChanges[nextChange - 1].Offset);
                            changedInBar = true;
                            drawnInBar = mark != null ? new Dictionary<(int Letter, int Octave), int>() : null;
                        }

                        var notesInBeat = group.OfType<ZyNote>().ToList();
                        if (notesInBeat.Count == 0)
                        {
                            // A rest, or an artifact written as rests (RestValuesOf).
                            bool artifact = artifactColor != null && group.All(IsArtifactEvent);
                            foreach (var value in RestValuesOf(group.First()))
                            {
                                var rest = new AtBeat(); // no notes attached
                                ApplyDuration(rest, value);
                                if (artifact) ColorRest(rest, artifactColor!);
                                map?.RegisterRest(rest, group.First());
                                voice.AddBeat(rest);
                                if (change != null) EngravedKeyChanges.Register(bar, rest, change);
                                change = null;   // before the first of a rest's signs only
                                beatIndex++;
                            }
                            prevBeatNotes.Clear();
                            continue;
                        }

                        var beat = new AtBeat();
                        ApplyDuration(beat, MetricOf(group.First()));

                        var newPrev = new List<(AtNote note, int midi)>();
                        foreach (var zn in notesInBeat)
                        {
                            int midi = Math.Clamp(zn.MidiNoteNum, 0, 127);
                            var note = new AtNote { Octave = midi / 12, Tone = midi % 12 };

                            // D397: the head stands on the letter the key or mode writes the
                            // pitch on. A raised or lowered letter forces that accidental; the
                            // natural of an altered letter forces a natural (drawn where the
                            // bar's key signature alters the letter); an unaltered letter needs
                            // no forcing.
                            var tie = zn.Tie;
                            if (staffLetters != null && drawnInBar != null)
                            {
                                var (letter, octave, offset) = WrittenPitch(zn, midi, staffLetters);
                                note.AccidentalMode = ChantAccidentalMode(drawnInBar, letter, octave, offset,
                                    tiedIntoBar: (tie & TieFlags.Left) != 0 && beatIndex == 0);
                            }
                            else if (staffLetters != null)
                            {
                                var (letter, _, offset) = WrittenPitch(zn, midi, staffLetters);
                                note.AccidentalMode = offset switch
                                {
                                    >= 2 => AtAccidentalMode.ForceDoubleSharp,   // D555: a hand-written double sharp
                                    1 => AtAccidentalMode.ForceSharp,
                                    -1 => AtAccidentalMode.ForceFlat,
                                    <= -2 => AtAccidentalMode.ForceDoubleFlat,
                                    _ => staffLetters.AlterationOf(letter) != 0
                                        ? AtAccidentalMode.ForceNatural
                                        : AtAccidentalMode.Default
                                };
                            }

                            // TieFlags.Left ⇒ this note continues (is the destination of) a tie from
                            // the previous beat. Link to the same-pitch note there, if present.
                            if ((tie & TieFlags.Left) != 0)
                            {
                                var origin = prevBeatNotes.FirstOrDefault(p => p.midi == midi);
                                if (origin.note != null)
                                {
                                    note.IsTieDestination = true;
                                    note.TieOrigin = origin.note;
                                    origin.note.TieDestination = note;
                                }
                            }

                            beat.AddNote(note);
                            map?.Register(note, zn);
                            if (chordOfTone != null && chordOfTone.TryGetValue(zn, out var ownerChord))
                                map?.RegisterChordTone(note, ownerChord);
                            newPrev.Add((note, midi));
                        }

                        voice.AddBeat(beat);
                        if (change != null) EngravedKeyChanges.Register(bar, beat, change);
                        beatIndex++;
                        prevBeatNotes = newPrev;
                    }

                    // The next bar's signature was drawn inside this one: its bar line draws none.
                    if (changedInBar && mi + 1 < slots && lettersAt[mi + 1] is { } following
                        && following.Signature == staffLetters!.Signature && Equals(following.ModeMark, staffLetters.ModeMark))
                        shownAlready.Add(mi + 1);
                }

                if (courtesy)
                {
                    var courtesyBar = NewBar(clefAt[barCount]);
                    courtesyBar.BarLineRight = AtBarLineStyle.None;
                    ApplyKeySignature(courtesyBar, lettersAt[barCount], drawnKeys[barCount]);
                    staff.AddBar(courtesyBar);
                    var courtesyVoice = new AtVoice();
                    courtesyBar.AddVoice(courtesyVoice);
                    courtesyVoice.AddBeat(new AtBeat { IsEmpty = true, Duration = AtDuration.Quarter });
                }

                foreach (int slot in shownAlready)
                    if (slot < staff.Bars.Count) EngravedKeyChanges.RegisterShownAlready(staff.Bars[slot]);

                // A bar in C right after a chant bar: alphaTab would cancel the placeholder
                // with naturals, which mean nothing after a letter; they are left out.
                for (int slot = 1; slot < slots && slot < staff.Bars.Count; slot++)
                    if (drawnKeys[slot - 1].Mark != null && drawnKeys[slot].Mark == null
                        && lettersAt[slot] != null && drawnKeys[slot].Signature == 0)
                        EngravedModeLetters.RegisterCancellation(staff.Bars[slot]);

                score.AddTrack(track);
            }

            // Required for a hand-built score: computes beaming, bar timing, display state.
            score.Finish(new AtSettings());

            // Bar time anchors for the cursor drive: each bar's chronon span (from the
            // first rendered measure) against its alphaTab tick span. The tick spans are
            // chained from the masterbars' own durations — the playback timeline alphaTab
            // reads positions against — because a measure's chronon duration is not
            // guaranteed to equal its written signature's length.
            if (map != null)
            {
                double chronon = 0;
                double tick = 0;
                for (int i = 0; i < measures.Count && i < score.MasterBars.Count; i++)
                {
                    double tickDur = score.MasterBars[i].CalculateDuration();
                    map.RegisterBar(chronon, measures[i].Duration, tick, tickDur);
                    chronon += measures[i].Duration;
                    tick += tickDur;
                }
            }
            return score;
        }

        /// <summary>
        /// True when <paramref name="next"/> brings a time or key signature that differs from
        /// <paramref name="last"/>'s on any of the channels — the case in which a page ending
        /// at <paramref name="last"/> carries a courtesy bar (D400). Keys are compared by
        /// their sharps or flats, the thing drawn; a key read the same way in another mode
        /// (C major to A minor) draws nothing new and asks for no courtesy.
        /// </summary>
        public static bool NeedsCourtesy(
            Measure last, Measure next, IReadOnlyList<int> channelIndices,
            Func<int, Measure, StaffLetterMap>? lettersForBar,
            Func<int, Measure, IReadOnlyList<KeyChangeInMeasure>>? keyChangesInBar = null)
        {
            if (last == null || next == null) return false;
            var a = MeterLookup.SharedTime(last);
            var b = MeterLookup.SharedTime(next);
            if (a.BeatsPerMeasure != b.BeatsPerMeasure || a.BeatUnit != b.BeatUnit) return true;
            if (lettersForBar == null || channelIndices == null) return false;
            foreach (int ch in channelIndices)
            {
                var before = lettersForBar(ch, last);
                // A key that began inside the last measure, with a note or rest after it to stand
                // before, was drawn there (D399 seventh amendment).
                if (keyChangesInBar != null && EngravedKeyChanges.IsInstalled && EventsOf(last, ch) is { Count: > 0 } events)
                    before = KeyChangesInMeasure.At(events[^1].StartTime, before, keyChangesInBar(ch, last));
                var after = lettersForBar(ch, next);
                if ((before?.Signature ?? 0) != (after?.Signature ?? 0)) return true;
                if (!Equals(before?.ModeMark, after?.ModeMark)) return true;   // D408: a new chant letter
            }
            return false;
        }

        /// <summary>
        /// The key signature handed to alphaTab for one staff bar, and the chant mode's mark
        /// drawn over it (D408) when the bar's key is a lettered chant mode.
        /// </summary>
        internal readonly record struct DrawnKey(int Signature, ChantModeMark? Mark);

        // Sharps enter a signature F C G D A E B, flats B E A D G C F (letters 0 = C … 6 = B).
        private static readonly int[] SharpOrder = { 3, 0, 4, 1, 5, 2, 6 };
        private static readonly int[] FlatOrder = { 6, 2, 5, 1, 4, 0, 3 };

        /// <summary>What one accidental of a placeholder signature adds to its width, in staff
        /// spaces: a sharp's glyph (Bravura, about one space) and the signature's gap.</summary>
        private const double PlaceholderAccidentalStaffSpaces = 1.1;

        /// <summary>
        /// The key signature alphaTab draws on each bar of one staff (slot = bar, the courtesy
        /// bar last). A bar whose key draws sharps and flats takes them. A run of bars under
        /// one chant mode (D408) takes a PLACEHOLDER — sharps or flats enough to give the
        /// letter its room, which alphaTab then reserves at every line start and change, and
        /// which <see cref="EngravedModeLetters"/> replaces by the letter after layout. The
        /// placeholder must (1) alter no letter the run's notes alter the same way, or alphaTab
        /// would hide that note's sign; (2) differ from the signature of the bar before the run
        /// and the bar after it, or alphaTab would draw no change there. Sharps are tried
        /// before flats (chant alters B to B♭ far more often than anything else), then one
        /// accidental more. A run no placeholder fits draws its key's own sharps and flats.
        /// </summary>
        internal static DrawnKey[] DrawnKeySignatures(
            IReadOnlyList<StaffLetterMap?> lettersAt, Func<int, IEnumerable<ZyNote>> notesAt)
        {
            int n = lettersAt.Count;
            var drawn = new DrawnKey[n];
            for (int i = 0; i < n; i++)
                drawn[i] = new DrawnKey(lettersAt[i]?.Signature ?? 0, null);

            // The mark each bar draws: the key's letter and its A or P.
            ChantModeMark? MarkAt(int slot) => lettersAt[slot]?.ModeMark;

            for (int i = 0; i < n; )
            {
                var mark = MarkAt(i);
                if (mark == null) { i++; continue; }
                int j = i;
                while (j + 1 < n && Equals(MarkAt(j + 1), mark)) j++;

                // The letters the run's notes raise (+1) and lower (−1).
                var raised = new HashSet<int>();
                var lowered = new HashSet<int>();
                for (int s = i; s <= j; s++)
                    foreach (var zn in notesAt(s))
                    {
                        var (letter, _, offset) = WrittenPitch(zn, Math.Clamp(zn.MidiNoteNum, 0, 127), lettersAt[s]!);
                        if (offset == 1) raised.Add(letter);
                        else if (offset == -1) lowered.Add(letter);
                    }

                int before = i > 0 ? drawn[i - 1].Signature : 0;
                int? after = j + 1 < n && MarkAt(j + 1) == null && lettersAt[j + 1] != null
                    ? drawn[j + 1].Signature
                    : null;
                int needed = (int)Math.Ceiling(ChantModeLetter.PlaceholderWidthStaffSpaces(mark) / PlaceholderAccidentalStaffSpaces);
                needed = Math.Clamp(needed, 1, 7);

                int? chosen = null;
                for (int count = needed; count <= 7 && chosen == null; count++)
                    foreach (int sign in new[] { 1, -1 })
                    {
                        int value = sign * count;
                        if (value == before || value == after) continue;
                        var order = sign > 0 ? SharpOrder : FlatOrder;
                        var altered = sign > 0 ? raised : lowered;
                        bool clash = false;
                        for (int k = 0; k < count && !clash; k++) clash = altered.Contains(order[k]);
                        if (clash) continue;
                        chosen = value;
                        break;
                    }

                if (chosen is int placeholder)
                    for (int s = i; s <= j; s++) drawn[s] = new DrawnKey(placeholder, mark);
                i = j + 1;
            }
            return drawn;
        }

        /// <summary>Sets a staff bar's key signature from its letters and the signature drawn
        /// for it; registers a chant bar's mark. Returns the mark, or null.</summary>
        private static ChantModeMark? ApplyKeySignature(AtBar bar, StaffLetterMap? letters, DrawnKey drawn)
        {
            if (letters == null) return null;
            bar.KeySignature = (AtKeySignature)Math.Clamp(drawn.Signature, -7, 7);
            bar.KeySignatureType = drawn.Mark == null && letters.IsMinor ? AtKeySignatureType.Minor : AtKeySignatureType.Major;
            // The mode's own signature goes with the mark: it is what the letter gives way to
            // while the left button is held on it (D408 tenth amendment).
            if (drawn.Mark != null) EngravedModeLetters.Register(bar, drawn.Mark, letters.ModeSignature ?? letters.Signature);
            return drawn.Mark;
        }

        /// <summary>
        /// The letter (0 = C … 6 = B), octave and accidental a note is drawn with: the ones
        /// the note holds when it was written by hand and still sounds as written
        /// (<see cref="NotePitchSpeller.KeepsHandSpelling"/> — the keypad's accidental keys,
        /// D555: a double sharp on B stays B double sharp, not C sharp); otherwise the key in
        /// force spells its pitch, its own spelling preference deciding a pitch outside the
        /// key (D397).
        /// </summary>
        internal static (int Letter, int Octave, int Offset) WrittenPitch(ZyNote zn, int midi, StaffLetterMap letters)
            => NotePitchSpeller.KeepsHandSpelling(zn) && zn.Notated.KeyNumber == midi
                ? (zn.Notated.Letter, zn.Notated.Octave, zn.Notated.AccidentalSemitones)
                : letters.Place(midi, zn.Accidental);

        /// <summary>
        /// A note's accidental on a chant bar (D408), which draws no sharps or flats: a sign
        /// wherever the note's letter is altered and the bar has not already drawn that
        /// alteration at that staff position, a natural where it drew another, nothing
        /// otherwise — forced so that the placeholder signature beneath the letter changes
        /// nothing. A note tied in at the bar's start draws no sign and records none, as
        /// alphaTab itself does.
        /// </summary>
        internal static AtAccidentalMode ChantAccidentalMode(
            Dictionary<(int Letter, int Octave), int> drawnInBar, int letter, int octave, int offset, bool tiedIntoBar)
        {
            bool sign = false;
            if (!tiedIntoBar)
            {
                sign = drawnInBar.TryGetValue((letter, octave), out int last) ? last != offset : offset != 0;
                if (sign) drawnInBar[(letter, octave)] = offset;
            }
            return offset switch
            {
                >= 2 => AtAccidentalMode.ForceDoubleSharp,
                1 => AtAccidentalMode.ForceSharp,
                -1 => AtAccidentalMode.ForceFlat,
                <= -2 => AtAccidentalMode.ForceDoubleFlat,
                _ => sign ? AtAccidentalMode.ForceNatural : AtAccidentalMode.ForceNone
            };
        }

        /// <summary>A channel's notes, rests and artifacts in a measure, a chord as its tones,
        /// in time order. A bar holding nothing but artifacts is drawn as an empty bar. Each
        /// chord tone handed back is recorded with its chord in <paramref name="chordOfTone"/>
        /// when one is given (D561).</summary>
        private static List<ChannelEvent> EventsOf(Measure measure, int ch, Dictionary<ZyNote, ZyChord>? chordOfTone = null)
            => measure.GetChannelBar(ch)?.Events
                .SelectMany(e => e is ZyChord c ? TonesOf(c, chordOfTone) : new[] { e })
                .Where(e => e is ZyNote || e is ZyRest || e is ZyArtifact)
                .OrderBy(e => e.StartTime)
                .ToList() ?? new List<ChannelEvent>();

        private static IEnumerable<ChannelEvent> TonesOf(ZyChord chord, Dictionary<ZyNote, ZyChord>? chordOfTone)
        {
            foreach (var tone in chord.SoundingNotes())
            {
                if (chordOfTone != null) chordOfTone[tone] = chord;
                yield return tone;
            }
        }

        /// <summary>
        /// The rest values a beat with no notes is written as. A rest: its own value. An
        /// artifact — time in the bar no note or rest has been given yet, such as the span a
        /// shortened note gives up (D107) — is written as rests of its length (his report
        /// 2026-10-30: "When I shorten a note in a bar, the removed space in the notation
        /// window is not replaced with a rest"; until then artifacts were left out and the bar
        /// fell short): one rest when one value holds the length exactly, else the fewest
        /// plain, dotted or double-dotted values, longest first.
        /// </summary>
        // An artifact: the composition's own artifact event, or a rest the row staff's stream
        // marks as one (D390 nineteenth amendment).
        private static bool IsArtifactEvent(ChannelEvent e) => e is ZyArtifact || StreamPush.IsArtifact(e);

        // The rest shapes of the beat in the color; alphaTab reads it from the beat's style
        // while painting.
        private static void ColorRest(AtBeat beat, AtColor color)
        {
            var style = beat.Style ?? new AtBeatStyle();
            style.Colors.Set(AtBeatSubElement.StandardNotationRests, color);
            beat.Style = style;
        }

        private static IReadOnlyList<MetricLength> RestValuesOf(ChannelEvent e)
        {
            if (e is ZyArtifact && e.MetricChronons is ulong c && c > 0)
            {
                var single = ChrononTime.ToMetricLength(c);
                if (single.GetDurationInChronons() == c) return new[] { single };
                if (ChrononTime.DecomposeIntoTiedNotes(c) is { Count: > 0 } values) return values;
                return new[] { single };
            }
            return new[] { MetricOf(e) };
        }

        /// <summary>Authored notation value when present, else the authoritative chronon length, else a quarter.</summary>
        private static MetricLength MetricOf(ChannelEvent e)
        {
            MetricLength? metric = e switch
            {
                ZyNote zn => zn.WrittenValue,
                ZyRest zr => zr.WrittenValue,
                _ => null
            };
            if (metric != null) return metric;
            if (e.MetricChronons is ulong c && c > 0) return ChrononTime.ToMetricLength(c);
            return MetricLength.Quarter;
        }

        private static void ApplyDuration(AtBeat beat, MetricLength ml)
        {
            beat.Duration = MapBase(ml.BaseNote);
            beat.Dots = Math.Clamp(ml.Dots, 0, 3);
            if (ml.TupletDivisor > 1)
            {
                beat.TupletNumerator = ml.TupletDivisor;
                beat.TupletDenominator = ml.TupletNotes;
            }
        }

        // MetricLength.BaseNote shares alphaTab's Duration enum convention; switch guards odd values.
        private static AtDuration MapBase(int baseNote) => baseNote switch
        {
            1 => AtDuration.Whole,
            2 => AtDuration.Half,
            4 => AtDuration.Quarter,
            8 => AtDuration.Eighth,
            16 => AtDuration.Sixteenth,
            32 => AtDuration.ThirtySecond,
            64 => AtDuration.SixtyFourth,
            128 => AtDuration.OneHundredTwentyEighth,
            256 => AtDuration.TwoHundredFiftySixth,
            _ => AtDuration.Quarter
        };

        /// <summary>
        /// A staff bar in its clef. Since D408 sixth amendment (2026-11-22) the clef sign is
        /// always drawn: a chant mode's letter stands in the key signature's place, never in
        /// the clef's (from the second amendment until then the letter carried the clef as a
        /// superscript and the clef sign was drawn transparent under it).
        /// </summary>
        private static AtBar NewBar(ClefType clef)
        {
            var (atClef, ottava) = EngravedClef(clef) ?? (AtClef.G2, AtOttavia.Regular);
            return new AtBar { Clef = atClef, ClefOttava = ottava };
        }

        /// <summary>
        /// The clef alphaTab draws for one of ours, with its octave sign; null for a clef it
        /// cannot draw as itself and that is left to the register. alphaTab draws the G clef
        /// on the second line, the C clef on the third and fourth, the F clef on the fourth;
        /// the soprano C clef is drawn as treble and the baritone F clef as bass, the notes
        /// placed for the clef drawn. The percussion clefs are left to the register, as the
        /// Notation tab has always drawn those channels.
        /// </summary>
        internal static (AtClef Clef, AtOttavia Ottava)? EngravedClef(ClefType clef) => clef switch
        {
            ClefType.TrebleG or ClefType.SopranoC => (AtClef.G2, AtOttavia.Regular),
            ClefType.TrebleG_OctaveUp => (AtClef.G2, AtOttavia._8va),
            ClefType.TrebleG_DoubleOctaveUp => (AtClef.G2, AtOttavia._15ma),
            ClefType.TrebleG_OctaveDown => (AtClef.G2, AtOttavia._8vb),
            ClefType.TrebleG_DoubleOctaveDown => (AtClef.G2, AtOttavia._15mb),
            ClefType.AltoC => (AtClef.C3, AtOttavia.Regular),
            ClefType.TenorC => (AtClef.C4, AtOttavia.Regular),
            ClefType.BassF or ClefType.BaritoneF => (AtClef.F4, AtOttavia.Regular),
            ClefType.BassF_OctaveUp => (AtClef.F4, AtOttavia._8va),
            ClefType.BassF_OctaveDown => (AtClef.F4, AtOttavia._8vb),
            _ => null
        };

        // Treble by default; bass when the channel's average register sits below A3.
        private static AtClef ChooseClef(IReadOnlyList<Measure> measures, int ch)
        {
            long sum = 0;
            int n = 0;
            foreach (var m in measures)
            {
                var cb = m.GetChannelBar(ch);
                if (cb == null) continue;
                foreach (var e in cb.Events)
                    if (e is ZyNote zn) { sum += zn.MidiNoteNum; n++; }
            }
            if (n == 0) return AtClef.G2;
            return (double)sum / n < 57 ? AtClef.F4 : AtClef.G2;
        }
    }
}
