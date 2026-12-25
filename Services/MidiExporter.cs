using System.Numerics;
using NAudio.Midi;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;

namespace Zylafaun.Services;

/// <summary>
/// Exports note events to a Standard MIDI File of TYPE 1 (D402, his order 2026-10-25:
/// "change the export to one track per voice now"): a first track holding the piece's
/// name, its tempo, its time signatures and its key signatures, then ONE TRACK PER
/// VOICE holding that voice's name, the key signatures standing on that voice alone,
/// and its notes. Chronon-domain absolute times are converted to MIDI ticks at 480 PPQ.
/// </summary>
public static class MidiExporter
{
    private const int MidiPpq = 480;

    /// <summary>
    /// Describes a single note to export. <see cref="Channel"/> is the composition
    /// channel the note belongs to: it chooses the note's track, and it is also the
    /// MIDI channel the note is written on, counted from one and held within 1 to 16.
    /// </summary>
    public readonly record struct ExportNote(
        int MidiPitch,
        int Velocity,
        int Channel,
        ulong AbsoluteStartChronons,
        ulong DurationChronons)
    {
        /// <summary>
        /// The note's aftertouch anchors, or null/empty when it carries no curve.
        /// Present ones are written as polyphonic key pressure events (D136), or as mod
        /// wheel movements when the note's voice is set so (D281 tenth amendment).
        /// </summary>
        public IReadOnlyList<NoteAftertouchAnchor>? AftertouchAnchors { get; init; }

        /// <summary>The interpolation kind of each sub-segment of that curve.</summary>
        public IReadOnlyList<AftertouchSegmentKind>? AftertouchSegmentKinds { get; init; }
    }

    /// <summary>
    /// A key signature as MIDI writes it, standing from an absolute chronon: the count of
    /// sharps (positive) or flats (negative), and major or minor.
    /// </summary>
    public readonly record struct ExportKey(ulong AbsoluteChronons, int SharpsOrFlats, bool IsMinor);

    /// <summary>A time signature standing from an absolute chronon.</summary>
    public readonly record struct ExportMeter(ulong AbsoluteChronons, int Numerator, int Denominator);

    /// <summary>
    /// One voice's track: the composition channel whose notes it holds, the name written
    /// as the track's name, and the key signatures standing on that voice alone.
    /// </summary>
    public sealed record ExportVoice(int Channel, string Name, IReadOnlyList<ExportKey> Keys)
    {
        /// <summary>The MIDI message the voice's aftertouch is written as (D281 tenth amendment).</summary>
        public ChannelAftertouch Aftertouch { get; init; } = ChannelAftertouch.Default;

        /// <summary>The voice's Expression, controller 11, 1 to 127 (D281 thirteenth amendment).</summary>
        public int Expression { get; init; } = ChannelMetadata.FullExpression;

        /// <summary>
        /// The voice's mod wheel lane as the changes of its value from the start of the piece,
        /// or null when the voice has none (D281 fourteenth amendment). Written as mod wheel
        /// movements in place of the notes' own levels. The mod wheel position of the voice's
        /// MIDI number is one change, at the start (sixteenth amendment).
        /// </summary>
        public IReadOnlyList<ExportControllerChange>? ModWheelLane { get; init; }
    }

    /// <summary>A controller's value from an absolute chronon on.</summary>
    public readonly record struct ExportControllerChange(ulong AbsoluteChronons, int Value);

    /// <summary>
    /// What the file carries besides the notes: the piece's title, the time signatures
    /// and key signatures of the whole piece (written in the first track), and the
    /// voices in the order their tracks are written. A channel holding notes that no
    /// voice here names still gets a track, after the named ones, called "Channel N".
    /// </summary>
    public sealed record ExportLayout(
        string Title,
        IReadOnlyList<ExportMeter> Meters,
        IReadOnlyList<ExportKey> PieceKeys,
        IReadOnlyList<ExportVoice> Voices)
    {
        /// <summary>No title, no signatures, no named voices.</summary>
        public static readonly ExportLayout Empty =
            new(string.Empty, Array.Empty<ExportMeter>(), Array.Empty<ExportKey>(), Array.Empty<ExportVoice>());
    }

    /// <summary>
    /// How often a curve is sampled into pressure or mod wheel events, in chronons. An
    /// event is written only where the byte actually changes, so this is an upper
    /// bound on resolution rather than a count of events: a flat stretch of curve
    /// writes nothing at all.
    /// </summary>
    private const ulong CurveSampleChronons = ChrononTime.CHRONONS_PER_QUARTER_NOTE / 32;

    /// <summary>
    /// Writes a Standard MIDI File containing the supplied notes at the given tempo,
    /// with each note's aftertouch curve, laid out by <paramref name="layout"/> (see
    /// <see cref="Build"/>); without a layout the file has one track per channel and no
    /// title, signatures or voice names. Returns the number of voice tracks written;
    /// nothing is written when there are no notes.
    /// </summary>
    public static int Export(string filePath, IReadOnlyList<ExportNote> notes, int tempoBpm,
        ExportLayout? layout = null)
    {
        if (notes.Count == 0) return 0;
        var collection = Build(notes, tempoBpm, layout);
        MidiFile.Export(filePath, collection);
        return collection.Tracks - 1;
    }

    /// <summary>
    /// The file's events, type 1. Track 0 holds the title (as its track name), the tempo,
    /// a time signature wherever the meter changes and the piece's key signatures. Then
    /// one track per channel that holds notes — in the layout's voice order, the rest by
    /// channel number — each holding its voice's name, that voice's own key signatures
    /// and its notes. Every track ends one tick after the last note of the file.
    ///
    /// <para>Every note has its own velocity, and an aftertouch curve is written at the
    /// levels drawn, as a synthesizer outside the program is sent it in playback (D136
    /// second amendment). The composition's velocity ceiling belongs to the soundfont
    /// engine and has no part here.</para>
    /// </summary>
    public static MidiEventCollection Build(IReadOnlyList<ExportNote> notes, int tempoBpm,
        ExportLayout? layout = null)
    {
        layout ??= ExportLayout.Empty;

        var collection = new MidiEventCollection(1, MidiPpq);
        long lastTick = notes.Count == 0
            ? 0
            : notes.Max(n => ChrononToTick(n.AbsoluteStartChronons + n.DurationChronons));

        // ── Track 0: the piece's name, tempo, time signatures and key signatures.
        collection.AddTrack();
        if (!string.IsNullOrWhiteSpace(layout.Title))
            collection.AddEvent(new TextEvent(layout.Title.Trim(), MetaEventType.SequenceTrackName, 0), 0);
        int microsecondsPerBeat = (int)(60_000_000.0 / Math.Max(1, tempoBpm));
        collection.AddEvent(new TempoEvent(microsecondsPerBeat, 0), 0);
        foreach (var meter in layout.Meters)
            if (TimeSignatureEventAt(meter) is { } timeSignature)
                collection.AddEvent(timeSignature, 0);
        foreach (var key in layout.PieceKeys)
            collection.AddEvent(KeySignatureEventAt(key), 0);

        // ── One track per voice. NAudio puts an event added to a track past the first
        // exactly where it is told, so each voice's notes stay in its own track.
        var notesByChannel = notes
            .GroupBy(n => n.Channel)
            .ToDictionary(g => g.Key, g => g.OrderBy(n => n.AbsoluteStartChronons).ToList());
        var channelOrder = layout.Voices
            .Select(v => v.Channel)
            .Where(notesByChannel.ContainsKey)
            .Distinct()
            .ToList();
        channelOrder.AddRange(notesByChannel.Keys.Where(c => !channelOrder.Contains(c)).OrderBy(c => c));

        int track = 0;
        foreach (int channel in channelOrder)
        {
            track++;
            collection.AddTrack();
            var voice = layout.Voices.FirstOrDefault(v => v.Channel == channel);
            string name = string.IsNullOrWhiteSpace(voice?.Name) ? $"Channel {channel}" : voice!.Name.Trim();
            collection.AddEvent(new TextEvent(name, MetaEventType.SequenceTrackName, 0), track);
            if (voice != null)
                foreach (var key in voice.Keys)
                    collection.AddEvent(KeySignatureEventAt(key), track);

            var message = voice?.Aftertouch.Message ?? AftertouchMessage.KeyPressure;

            // The voice's Expression stands at the start of its track, before any note. It is
            // written only when it is below full, so a voice left at full writes nothing
            // (D281 thirteenth amendment). A voice whose levels go out as Expression states it
            // at each note instead (fourteenth amendment).
            if (voice != null && message != AftertouchMessage.Expression && voice.Expression < ChannelMetadata.FullExpression)
                collection.AddEvent(
                    new ControlChangeEvent(0, Math.Clamp(channel, 1, 16), MidiController.Expression, voice.Expression),
                    track);

            // Before the notes, so that at one tick the controller moves first and the note
            // begins at its level: events of the same tick keep the order they are added in.
            // A voice's mod wheel lane moves its wheel in place of its notes (D281 fourteenth
            // amendment); nothing of it is written after the track's last note ends.
            bool laneMovesTheWheel = voice?.ModWheelLane is { Count: > 0 };
            if (laneMovesTheWheel)
                foreach (var change in voice!.ModWheelLane!)
                {
                    long tick = ChrononToTick(change.AbsoluteChronons);
                    if (tick > lastTick) break;
                    collection.AddEvent(
                        new ControlChangeEvent(tick, Math.Clamp(channel, 1, 16), MidiController.Modulation, Math.Clamp(change.Value, 0, 127)),
                        track);
                }
            if (message == AftertouchMessage.ModWheel && !laneMovesTheWheel)
                WriteChannelLevels(collection, track, notesByChannel[channel], MidiController.Modulation,
                    voice!.Aftertouch.ModWheelValueOf);
            else if (message == AftertouchMessage.Expression)
                WriteChannelLevels(collection, track, notesByChannel[channel], MidiController.Expression,
                    level => ChannelAftertouch.InProportion(level, voice!.Expression));
            var pressedKeys = new HashSet<int>();
            foreach (var note in notesByChannel[channel])
                WriteNote(collection, track, note, writeCurve: message == AftertouchMessage.KeyPressure, pressedKeys);
        }

        for (int t = 0; t < collection.Tracks; t++)
            collection.AddEvent(new MetaEvent(MetaEventType.EndTrack, 0, lastTick + 1), t);

        collection.PrepareForExport();
        return collection;
    }

    /// <summary>
    /// The layout of a composition (D78: the view hands over the composition, the
    /// service reads it): its title; the meter of the first measure and of every measure
    /// where it changes; the authored key-signature markers on the master channel as the
    /// piece's keys; and each voice channel's name and its own authored key markers, in
    /// the roll's score order, with the message its aftertouch is written as, which is the one
    /// playback sends it as: the voice's own, or that of its MIDI number in
    /// <paramref name="instrumentSettings"/> (D281 fifteenth amendment); a voice with no mod
    /// wheel lane begins with its number's mod wheel position (sixteenth). Each key is
    /// written with the sharps or flats the Notation
    /// tab draws for it (StaffLetterMap), so a church mode is written as a major key with
    /// its collection's signature (D Dorian, with the mode's native B-flat: one flat).
    /// </summary>
    public static ExportLayout LayoutFrom(
        Composition composition, Zylafaun.Services.Midi.MidiInstrumentSettings? instrumentSettings = null)
    {
        if (composition == null) throw new ArgumentNullException(nameof(composition));
        instrumentSettings ??= new Zylafaun.Services.Midi.MidiInstrumentSettings();
        var soundingChannels = Zylafaun.Services.Midi.StaffMidiNumbers.SoundingChannels(composition);
        var measures = composition.Measures;
        var master = composition.GetFoundationChannel();
        var pieceKeys = master == null ? new List<ExportKey>() : KeysOn(measures, master.ChannelIndex);
        composition.FitModWheelCurvesToMeasures();
        var voices = composition.ChannelMetadata.Values
            .Where(c => c.IsSurface)
            .OrderBy(c => c.ScoreOrder ?? c.ChannelIndex)
            .ThenBy(c => c.ChannelIndex)
            .Select(c =>
            {
                int sounding = soundingChannels.TryGetValue(c.ChannelIndex, out int channel) ? channel : -1;
                var aftertouch = instrumentSettings.AftertouchInForce(c, sounding);
                IReadOnlyList<ExportControllerChange>? wheel = null;
                if (c.ModWheelCurve != null)
                    wheel = Zylafaun.Services.Midi.ModWheelCurveSampler.Changes(composition, c.ModWheelCurve, composition.TotalDuration)
                        .Select(change => new ExportControllerChange(change.AtChronons, change.Value))
                        .ToList();
                else if (instrumentSettings.ModWheelPositionInForce(sounding, aftertouch) is { } position)
                    wheel = new[] { new ExportControllerChange(0, position) };
                return new ExportVoice(c.ChannelIndex, c.Name ?? string.Empty, KeysOn(measures, c.ChannelIndex))
                {
                    Aftertouch = aftertouch,
                    Expression = c.Expression,
                    ModWheelLane = wheel
                };
            })
            .ToList();
        return new ExportLayout(composition.Title ?? string.Empty, MetersOf(measures), pieceKeys, voices);
    }

    /// <summary>
    /// The layout of measures alone, as an asset workspace has them: the meters, and no
    /// title, keys or voice names.
    /// </summary>
    public static ExportLayout LayoutFrom(IEnumerable<Measure> measures)
        => ExportLayout.Empty with { Meters = MetersOf(measures) };

    private static List<ExportMeter> MetersOf(IEnumerable<Measure> measures)
    {
        var meters = new List<ExportMeter>();
        TimeSignature? previous = null;
        foreach (var measure in measures.OrderBy(m => m.StartTime))
        {
            var signature = BarSignatures.TimeOf(measure);
            if (previous != signature)
                meters.Add(new ExportMeter(measure.StartTime, signature.Numerator, signature.Denominator));
            previous = signature;
        }
        return meters;
    }

    private static List<ExportKey> KeysOn(IEnumerable<Measure> measures, int channelIndex)
    {
        var keys = new List<ExportKey>();
        foreach (var measure in measures)
        {
            var bar = measure.GetChannelBar(channelIndex);
            if (bar == null) continue;
            foreach (var ev in bar.Events)
            {
                if (ev is not ZyKeySignature marker || marker.Origin != ChronOrigin.Authored) continue;
                // The signature's own sharps and flats; a chant mode's collection; none under
                // the atonal marker (D414), which the file can only say as C major.
                var letters = StaffLetterMap.ForMarker(marker);
                keys.Add(new ExportKey(marker.AbsoluteStartTime, letters.Signature, letters.IsMinor));
            }
        }
        return keys.OrderBy(k => k.AbsoluteChronons).ToList();
    }

    /// <summary>
    /// A time signature event, or null when the denominator is not a power of two from 1
    /// to 64 (MIDI writes the denominator as that power). One metronome click per
    /// denominator note: 24 MIDI clocks make a quarter note.
    /// </summary>
    private static TimeSignatureEvent? TimeSignatureEventAt(ExportMeter meter)
    {
        if (meter.Numerator < 1 || meter.Denominator < 1) return null;
        int power = BitOperations.Log2((uint)meter.Denominator);
        if ((1 << power) != meter.Denominator || power > 6) return null;
        int clocksPerClick = Math.Max(1, 96 / meter.Denominator);
        return new TimeSignatureEvent(ChrononToTick(meter.AbsoluteChronons), Math.Min(255, meter.Numerator), power,
            clocksPerClick, 8);
    }

    private static KeySignatureEvent KeySignatureEventAt(ExportKey key)
        => new(Math.Clamp(key.SharpsOrFlats, -7, 7), key.IsMinor ? 1 : 0, ChrononToTick(key.AbsoluteChronons));

    private static bool HasCurve(ExportNote note)
        => note.AftertouchAnchors is { Count: > 0 } && note.DurationChronons > 0;

    private static int LevelAt(ExportNote note, ulong offsetChronons)
        => Playback.AftertouchLevels.LevelAt(
            note.AftertouchAnchors,
            note.AftertouchSegmentKinds,
            note.Velocity,
            note.DurationChronons,
            offsetChronons);

    /// <summary>
    /// One note at its own velocity, its curve as key pressure when it carries one and
    /// <paramref name="writeCurve"/> is set, and its note-off, into one track.
    /// <paramref name="pressedKeys"/> holds the keys of this track a curve has left
    /// pressed: a note without a curve lets its key go first, as playback does.
    /// </summary>
    private static void WriteNote(
        MidiEventCollection collection, int track, ExportNote note, bool writeCurve, HashSet<int> pressedKeys)
    {
        long startTick = ChrononToTick(note.AbsoluteStartChronons);
        long endTick = ChrononToTick(note.AbsoluteStartChronons + note.DurationChronons);
        int duration = (int)Math.Max(1, endTick - startTick);
        int channel = Math.Clamp(note.Channel, 1, 16);

        writeCurve = writeCurve && HasCurve(note);

        if (!writeCurve && pressedKeys.Remove(note.MidiPitch))
            collection.AddEvent(
                new NoteEvent(startTick, channel, MidiCommandCode.KeyAfterTouch, note.MidiPitch, 0),
                track);

        collection.AddEvent(new NoteOnEvent(startTick, channel, note.MidiPitch, note.Velocity, duration), track);

        if (writeCurve)
        {
            WriteCurve(collection, track, note, channel, endTick);
            pressedKeys.Add(note.MidiPitch);
        }

        collection.AddEvent(
            new NoteEvent(startTick + duration, channel, MidiCommandCode.NoteOff, note.MidiPitch, 0),
            track);
    }

    /// <summary>
    /// Writes one note's aftertouch curve as polyphonic key pressure events, each holding
    /// the level drawn, 0 to 127 (D136 second amendment).
    ///
    /// <para>The curve is sampled every <see cref="CurveSampleChronons"/> and an event
    /// is emitted only where the pressure byte changes, so a flat curve costs nothing
    /// and a moving one writes one event for each change. The opening value is always
    /// written, at the note-on's own tick.</para>
    /// </summary>
    private static void WriteCurve(
        MidiEventCollection collection,
        int track,
        ExportNote note,
        int channel,
        long endTick)
    {
        int last = -1;
        for (ulong offset = 0; offset <= note.DurationChronons; offset += CurveSampleChronons)
        {
            int pressure = LevelAt(note, offset);
            if (pressure == last) continue;
            last = pressure;

            long tick = ChrononToTick(note.AbsoluteStartChronons + offset);
            if (tick > endTick) break;

            collection.AddEvent(
                new NoteEvent(tick, channel, MidiCommandCode.KeyAfterTouch, note.MidiPitch, pressure),
                track);
        }
    }

    /// <summary>
    /// Writes a voice's levels as movements of one controller of the whole channel, the mod
    /// wheel (controller 1, D281 tenth amendment) or Expression (controller 11, fourteenth
    /// amendment), by the rule playback follows: the controller stands at the level of the
    /// note struck last among those sounding, the highest of a chord; a note with no curve
    /// stands at its velocity; and the controller stays where it is while nothing sounds.
    /// <paramref name="valueOf"/> turns a level into the value written. An event is written
    /// only where the value changes.
    /// </summary>
    private static void WriteChannelLevels(
        MidiEventCollection collection, int track, IReadOnlyList<ExportNote> notes,
        MidiController controller, Func<int, int> valueOf)
    {
        var inOrder = notes
            .Where(n => n.DurationChronons > 0)
            .OrderBy(n => n.AbsoluteStartChronons)
            .ThenBy(n => n.MidiPitch)
            .ToList();
        var changes = inOrder
            .SelectMany(n => new[] { n.AbsoluteStartChronons, n.AbsoluteStartChronons + n.DurationChronons })
            .Distinct()
            .OrderBy(t => t)
            .ToList();

        var sounding = new List<ExportNote>();   // in the order struck
        int next = 0;
        int last = -1;
        for (int i = 0; i + 1 < changes.Count; i++)
        {
            ulong from = changes[i];
            ulong until = changes[i + 1];
            sounding.RemoveAll(n => n.AbsoluteStartChronons + n.DurationChronons <= from);
            while (next < inOrder.Count && inOrder[next].AbsoluteStartChronons <= from)
                sounding.Add(inOrder[next++]);
            if (sounding.Count == 0) continue;

            var note = sounding[^1];
            ulong step = HasCurve(note) ? CurveSampleChronons : until - from;
            for (ulong at = from; at < until; at += step)
            {
                int value = valueOf(LevelAt(note, at - note.AbsoluteStartChronons));
                if (value == last) continue;
                last = value;
                collection.AddEvent(
                    new ControlChangeEvent(ChrononToTick(at), Math.Clamp(note.Channel, 1, 16), controller, value),
                    track);
            }
        }
    }

    /// <summary>
    /// Converts an absolute chronon time to a MIDI tick at 480 PPQ, in whole numbers
    /// through 128 bits (D391: a chronon count never passes through a double, and a
    /// chronon product never through 64 bits).
    /// </summary>
    private static long ChrononToTick(ulong chronons)
        => (long)((UInt128)chronons * (ulong)MidiPpq / ChrononTime.CHRONONS_PER_QUARTER_NOTE);
}
