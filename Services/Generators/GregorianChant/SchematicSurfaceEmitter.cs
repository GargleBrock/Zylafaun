using System.Collections.Immutable;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Converts <see cref="SchematicProcessorOutput"/> into concrete surface events
/// suitable for placement in composition channel bars.
///
/// Two emission modes based on <see cref="RhythmApproach"/>:
///   - <see cref="RhythmApproach.PseudoMetric"/>:
///     metric bars with <see cref="ZyNote"/> events in a <see cref="ChannelBar_Voice"/>.
///   - <see cref="RhythmApproach.Solesmes"/> / <see cref="RhythmApproach.Semiological"/>:
///     a-metric bars with <see cref="ZyAMNote"/> events in a <see cref="ChannelBar_AMetricVoice"/>.
///     (Solesmes keeps its near-equalist durations but lives in a free-meter channel.)
///
/// Per copilot-instructions: generators do NOT write output directly to composition
/// surface channels.  This emitter produces a <see cref="SurfaceEmission"/> bundle
/// that the caller (blackboard or local asset list) places into the composition.
/// </summary>
public static class SchematicSurfaceEmitter
{
    private static readonly DiatonicInterval RelativeMaximaInterveningDropInterval = DiatonicInterval.Third;

    // ════════════════════════════════════════════════════════════════
    // Active bar width (time signature → bar grid)
    // ════════════════════════════════════════════════════════════════
    //
    // The chant bar grid defaults to one whole note (4/4). The Diatonic Modal Monophony Studio's
    // time-signature picker feeds ALL chant rhythms by overriding this for the
    // duration of one generation run via WithBarWidth(...). Thread-static so a
    // background generation thread's override never leaks into another; the
    // override is always set and cleared around the (synchronous) emission call.

    [ThreadStatic] private static ulong _barWidthOverride;

    /// <summary>
    /// The bar width (in chronons) the emitters slice/guide on. Equals the active
    /// override when one is in effect, else one whole note.
    /// </summary>
    internal static ulong ActiveBarWidthChronons =>
        _barWidthOverride != 0 ? _barWidthOverride : ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    /// <summary>
    /// Bar width in chronons for a time signature: <c>numerator × (whole note ÷ denominator)</c>.
    /// E.g. 4/4 → one whole note, 3/4 → three quarters, 6/8 → six eighths. The whole
    /// note divides evenly by every musical denominator, so this is exact. Falls back
    /// to one whole note for a non-positive signature.
    /// </summary>
    public static ulong BarWidthForSignature(int numerator, int denominator)
    {
        if (numerator <= 0 || denominator <= 0)
            return ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        return (ulong)numerator * (ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)denominator);
    }

    /// <summary>
    /// Sets <see cref="ActiveBarWidthChronons"/> for the calling thread until the
    /// returned token is disposed. Wrap the emission call:
    /// <c>using (SchematicSurfaceEmitter.WithBarWidth(w)) { ...emit... }</c>.
    /// </summary>
    public static IDisposable WithBarWidth(ulong barWidthChronons, ulong beatChronons = 0)
    {
        ulong prior = _barWidthOverride;
        ulong priorBeat = _beatOverride;
        _barWidthOverride = barWidthChronons;
        _beatOverride = beatChronons;
        return new BarWidthScope(prior, priorBeat);
    }

    private sealed class BarWidthScope(ulong prior, ulong priorBeat) : IDisposable
    {
        public void Dispose() { _barWidthOverride = prior; _beatOverride = priorBeat; }
    }

    [ThreadStatic] private static ulong _beatOverride;

    /// <summary>
    /// The beat (in chronons) the bar is counted in (D441: Free Metric's rests end on beat
    /// lines). The active override when one is in effect; otherwise a quarter when the bar
    /// is a whole number of quarters, else an eighth.
    /// </summary>
    internal static ulong ActiveBeatChronons
    {
        get
        {
            if (_beatOverride != 0) return _beatOverride;
            ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            return ActiveBarWidthChronons % quarter == 0 ? quarter : ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        }
    }

    /// <summary>
    /// The beat of a time signature (D441): one <paramref name="denominator"/> note — a
    /// quarter in 4/4 and 3/4, an eighth in 5/8 — except the compound meters 6/8, 9/8 and
    /// 12/8 (and their like: a numerator divisible by three above three over 8 or 16),
    /// whose beat is three of the denominator's notes, a dotted quarter in 6/8.
    /// </summary>
    public static ulong BeatForSignature(int numerator, int denominator)
    {
        if (numerator <= 0 || denominator <= 0)
            return ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong unit = ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)denominator;
        bool compound = denominator >= 8 && numerator > 3 && numerator % 3 == 0;
        return compound ? 3 * unit : unit;
    }

    /// <summary>
    /// If <paramref name="chronons"/> is a free-metric extension value — a base note
    /// (eighth or quarter) lengthened by a small tail (16th, 32nd or 64th) — decomposes it into
    /// its two component durations: the struck <paramref name="baseDur"/> and the
    /// sustaining <paramref name="extDur"/> tail. These are emitted as two distinct notes
    /// TIED together (the tie suppresses the tail's re-attack), never as a single
    /// notationally-illegal glyph or a note overhanging a barline. Returns false for an
    /// ordinary, singly-notatable duration.
    /// Internal: PieceAssembler applies the same decomposition when it mints the
    /// composition's notes from the counterpoint engine's tie-less VoiceEvents.
    /// </summary>
    internal static bool TrySplitExtensionValue(ulong chronons, out ulong baseDur, out ulong extDur)
    {
        ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong s16 = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;
        ulong s32 = ChrononTime.CHRONONS_PER_32ND_NOTE;
        ulong s64 = ChrononTime.CHRONONS_PER_64TH_NOTE;

        // Base first (the attack), extension second (the tied, silent-attack tail).
        // D441: Free Metric at granularity 64 lengthens by a 64th as well.
        if (chronons == eighth + s64) { baseDur = eighth; extDur = s64; return true; }
        if (chronons == quarter + s64) { baseDur = quarter; extDur = s64; return true; }
        if (chronons == eighth + s32) { baseDur = eighth; extDur = s32; return true; }
        if (chronons == eighth + s16) { baseDur = eighth; extDur = s16; return true; }
        if (chronons == quarter + s32) { baseDur = quarter; extDur = s32; return true; }
        if (chronons == quarter + s16) { baseDur = quarter; extDur = s16; return true; }

        baseDur = 0;
        extDur = 0;
        return false;
    }

    /// <summary>
    /// Emit surface events from a <see cref="SchematicProcessorOutput"/> using the
    /// specified <see cref="RhythmApproach"/>.
    /// </summary>
    /// <param name="output">Processed timed pitch entries from <see cref="SchematicProcessor"/>.</param>
    /// <param name="approach">Determines metric vs. a-metric emission.</param>
    /// <param name="channelIndex">Target surface channel index.</param>
    /// <param name="measureNumber">Measure number for the generated bar (1-based).</param>
    /// <returns>A <see cref="SurfaceEmission"/> bundle, or null if <paramref name="output"/> is null/empty.</returns>
    public static SurfaceEmission? Emit(
        SchematicProcessorOutput? output,
        RhythmApproach approach,
        int channelIndex,
        int measureNumber = 1)
    {
        if (output is null || output.Entries.IsDefaultOrEmpty)
            return null;

        return approach is RhythmApproach.PseudoMetric
            ? EmitMetric(output, channelIndex, measureNumber, approach)
            : EmitAmetric(output, channelIndex, measureNumber, approach);
    }

    /// <summary>
    /// Produces metric <see cref="ZyNote"/> events in a <see cref="ChannelBar_Voice"/>,
    /// with <see cref="ZyRest"/> events filling any chronon gaps between notes
    /// and a trailing <see cref="ZyArtifact"/> if notes don't span the full
    /// <see cref="SchematicProcessorOutput.TotalChronons"/>.
    /// Used for <see cref="RhythmApproach.PseudoMetric"/> chant.
    /// </summary>
    internal static SurfaceEmission EmitMetric(
        SchematicProcessorOutput output,
        int channelIndex,
        int measureNumber,
        RhythmApproach approach)
    {
        var bar = new ChannelBar_Voice(channelIndex, measureNumber);
        var events = ImmutableArray.CreateBuilder<ChannelEvent>();

        ulong cursor = 0;
        foreach (var entry in output.Entries)
        {
            // Gap before this note → rest
            if (entry.ChrononStart > cursor)
            {
                ulong gapLen = entry.ChrononStart - cursor;
                var rest = new ZyRest(cursor, gapLen, channelIndex, EventSourceKind.Generated);
                    bar.AddEventDirect(rest);
                    events.Add(rest);
            }

            int velocity = AccentToVelocity(entry.AccentWeight);

            // A free-metric extension value is, notationally, two distinct notes: a
            // struck base tied to a sustaining tail. Emit that tied pair (base opens the
            // tie, extension closes it) so the tail never re-attacks — two events in the
            // stream, one event to the ear. A single compound glyph would be illegal.
            // The upward ProgenitorLink is preserved on both halves; rests and artifacts
            // intentionally remain unstamped — they are timeline filler.
            if (TrySplitExtensionValue(entry.ChrononDuration, out ulong baseDur, out ulong extDur))
            {
                var baseNote = new ZyNote(
                    startTime: (long)entry.ChrononStart,
                    duration: (long)baseDur,
                    pitch: entry.MidiPitch,
                    velocity: velocity,
                    channel: channelIndex,
                    sourceKind: EventSourceKind.Generated);
                baseNote.IsExtensionValue = true;
                baseNote.ProgenitorLink = entry.ProgenitorLink;
                baseNote.Role = entry.Role;
                ApplyTie(baseNote, TieFlags.Right);
                bar.AddEventDirect(baseNote);
                events.Add(baseNote);

                var extNote = new ZyNote(
                    startTime: (long)(entry.ChrononStart + baseDur),
                    duration: (long)extDur,
                    pitch: entry.MidiPitch,
                    velocity: velocity,
                    channel: channelIndex,
                    sourceKind: EventSourceKind.Generated);
                extNote.IsExtensionValue = true;
                extNote.ProgenitorLink = entry.ProgenitorLink;
                extNote.Role = entry.Role;
                ApplyTie(extNote, TieFlags.Left);
                bar.AddEventDirect(extNote);
                events.Add(extNote);
            }
            else
            {
                var note = new ZyNote(
                    startTime: (long)entry.ChrononStart,
                    duration: (long)entry.ChrononDuration,
                    pitch: entry.MidiPitch,
                    velocity: velocity,
                    channel: channelIndex,
                    sourceKind: EventSourceKind.Generated);
                note.ProgenitorLink = entry.ProgenitorLink;
                note.Role = entry.Role;
                bar.AddEventDirect(note);
                events.Add(note);
            }

            ulong noteEnd = entry.ChrononStart + entry.ChrononDuration;
            if (noteEnd > cursor)
                cursor = noteEnd;
        }

        // Trailing gap → artifact (undefined region)
        if (cursor < output.TotalChronons)
        {
            ulong trailLen = output.TotalChronons - cursor;
            var artifact = new ZyArtifact(cursor, trailLen, channelIndex);
            bar.AddEventDirect(artifact);
            events.Add(artifact);
        }

        var relativeLocalMaxima = TrackRelativeLocalMaxima(output);

        return new SurfaceEmission
        {
            Bars = ImmutableArray.Create<ChannelBar>(bar),
            Events = events.ToImmutable(),
            BarKind = SurfaceBarKind.Metric,
            RhythmApproach = approach,
            ResourceNameId = output.ResourceNameId,
            TotalChronons = output.TotalChronons,
            ChannelIndex = channelIndex,
            RelativeLocalMaxima = relativeLocalMaxima
        };
    }

    /// <summary>
    /// Produces a-metric <see cref="ZyAMNote"/> events in a <see cref="ChannelBar_AMetricVoice"/>.
    /// Used for <see cref="RhythmApproach.Semiological"/> and
    /// <see cref="RhythmApproach.Solesmes"/> chant (the per-word path; the unit-wide
    /// Solesmes path goes through <see cref="EmitAmetricUniformBars"/>).
    /// </summary>
    internal static SurfaceEmission EmitAmetric(
        SchematicProcessorOutput output,
        int channelIndex,
        int measureNumber,
        RhythmApproach approach)
    {
        var bar = new ChannelBar_AMetricVoice(channelIndex, measureNumber);
        var events = ImmutableArray.CreateBuilder<ChannelEvent>(output.Entries.Length);

        foreach (var entry in output.Entries)
        {
            int velocity = AccentToVelocity(entry.AccentWeight);
            var note = new ZyAMNote(
                startTime: entry.ChrononStart,
                duration: entry.ChrononDuration,
                pitch: entry.MidiPitch,
                velocity: velocity,
                channel: channelIndex);
            note.ProgenitorLink = entry.ProgenitorLink;
            note.Role = entry.Role;

            bar.AddEvent(note);
            events.Add(note);
        }

        var relativeLocalMaxima = TrackRelativeLocalMaxima(output);

        return new SurfaceEmission
        {
            Bars = ImmutableArray.Create<ChannelBar>(bar),
            Events = events.ToImmutable(),
            BarKind = SurfaceBarKind.Ametric,
            RhythmApproach = approach,
            ResourceNameId = output.ResourceNameId,
            TotalChronons = output.TotalChronons,
            ChannelIndex = channelIndex,
            RelativeLocalMaxima = relativeLocalMaxima
        };
    }

    private static ImmutableArray<RelativeLocalMaximum> TrackRelativeLocalMaxima(SchematicProcessorOutput output)
    {
        if (output.Entries.Length < 3)
            return ImmutableArray<RelativeLocalMaximum>.Empty;

        var accepted = ImmutableArray.CreateBuilder<RelativeLocalMaximum>();
        RelativeLocalMaximum? lastAccepted = null;

        for (int i = 1; i < output.Entries.Length - 1; i++)
        {
            var prev = output.Entries[i - 1];
            var current = output.Entries[i];
            var next = output.Entries[i + 1];

            if (!(current.MidiPitch > prev.MidiPitch && current.MidiPitch > next.MidiPitch))
                continue;

            var candidate = new RelativeLocalMaximum(i, current.MidiPitch, current.ChrononStart);
            if (lastAccepted is null)
            {
                accepted.Add(candidate);
                lastAccepted = candidate;
                continue;
            }

            if (HasRequiredInterveningDrop(output, output.Mode, output.FinalisMidi, lastAccepted.Value.EntryIndex, i))
            {
                accepted.Add(candidate);
                lastAccepted = candidate;
            }
        }

        return accepted.ToImmutable();
    }

    private static bool HasRequiredInterveningDrop(
        SchematicProcessorOutput output,
        int mode,
        int finalisMidi,
        int leftMaximumIndex,
        int rightMaximumIndex)
    {
        if (!TryGetDiatonicDegree(output.Entries[leftMaximumIndex].MidiPitch, mode, finalisMidi, out int leftDegree)
            || !TryGetDiatonicDegree(output.Entries[rightMaximumIndex].MidiPitch, mode, finalisMidi, out int rightDegree))
        {
            return false;
        }

        int lowerMaximumDegree = Math.Min(leftDegree, rightDegree);
        int requiredDropDegree = lowerMaximumDegree - (int)RelativeMaximaInterveningDropInterval;

        for (int i = leftMaximumIndex + 1; i < rightMaximumIndex; i++)
        {
            if (!TryGetDiatonicDegree(output.Entries[i].MidiPitch, mode, finalisMidi, out int degree))
                continue;

            if (degree <= requiredDropDegree)
                return true;
        }

        return false;
    }

    private static bool TryGetDiatonicDegree(int midiPitch, int mode, int finalisMidi, out int degree)
    {
        int semitoneOffset = midiPitch - finalisMidi;
        var contract = ModalContract.Get(mode);

        for (int d = -64; d <= 64; d++)
        {
            if (contract.DegreeToSemitone(d) == semitoneOffset)
            {
                degree = d;
                return true;
            }
        }

        degree = 0;
        return false;
    }

    /// <summary>
    /// Pass 1: Converts <see cref="TimedPitchEntry"/> items into a flat list of
    /// <see cref="ChannelEvent"/>s (notes and rests) using absolute chronon positions.
    ///
    /// <para>Entries with <see cref="TimedPitchEntry.IsRest"/> produce <see cref="ZyRest"/>;
    /// all others produce <see cref="ZyNote"/>.  The generator is responsible for
    /// filling the entire timeline — consecutive entries must be contiguous
    /// (no gaps, no overlaps).  Violations trigger a
    /// <see cref="System.Diagnostics.Debug.Assert"/> failure during development.</para>
    /// </summary>
    /// <param name="entries">Ordered timed entries from the generator (notes and rests).</param>
    /// <param name="channelIndex">Target surface channel index.</param>
    /// <returns>Flat list of <see cref="ChannelEvent"/> with absolute start times.</returns>
    private static List<ChannelEvent> EmitFlatEvents(
        ImmutableArray<TimedPitchEntry> entries,
        int channelIndex)
    {
        var events = new List<ChannelEvent>(entries.Length);

        for (int i = 0; i < entries.Length; i++)
        {
            var entry = entries[i];

            // Validate: contiguous with predecessor (no gap, no overlap).
            if (i > 0)
            {
                var prev = entries[i - 1];
                ulong prevEnd = prev.ChrononStart + prev.ChrononDuration;
                System.Diagnostics.Debug.Assert(
                    entry.ChrononStart == prevEnd,
                    $"EmitFlatEvents: entry {i} starts at {entry.ChrononStart} but previous entry ends at {prevEnd} "
                    + (entry.ChrononStart > prevEnd ? "(GAP)" : "(OVERLAP)"));
            }

            if (entry.IsRest)
            {
                var rest = new ZyRest(entry.ChrononStart, entry.ChrononDuration, channelIndex, EventSourceKind.Generated);
                rest.AbsoluteStartTime = entry.ChrononStart;
                // A breath/cadence rest stamped by the emission strategy belongs to
                // the word it follows; carry that link so the rest is part of the
                // word's node. Unstamped rests (true gaps) stay null.
                rest.ProgenitorLink = entry.ProgenitorLink;
                events.Add(rest);
            }
            else
            {
                int velocity = AccentToVelocity(entry.AccentWeight);

                // A free-metric extension value is, notationally, two distinct notes: a
                // struck base tied to a sustaining tail. Emit that tied pair (base opens
                // the tie, extension closes it) so the tail never re-attacks — two events
                // in the stream, one event to the ear. Pass 2 (PartitionIntoBars) then
                // splits each half at any barline it crosses, composing the barline tie
                // with this value tie. A single overhanging glyph would be illegal.
                if (TrySplitExtensionValue(entry.ChrononDuration, out ulong baseDur, out ulong extDur))
                {
                    var baseNote = new ZyNote(
                        startTime: (long)entry.ChrononStart,
                        duration: (long)baseDur,
                        pitch: entry.MidiPitch,
                        velocity: velocity,
                        channel: channelIndex,
                        sourceKind: EventSourceKind.Generated);
                    baseNote.AbsoluteStartTime = entry.ChrononStart;
                    baseNote.ProgenitorLink = entry.ProgenitorLink;
                    baseNote.Role = entry.Role;
                    baseNote.IsExtensionValue = true;
                    ApplyTie(baseNote, TieFlags.Right);
                    events.Add(baseNote);

                    ulong extStart = entry.ChrononStart + baseDur;
                    var extNote = new ZyNote(
                        startTime: (long)extStart,
                        duration: (long)extDur,
                        pitch: entry.MidiPitch,
                        velocity: velocity,
                        channel: channelIndex,
                        sourceKind: EventSourceKind.Generated);
                    extNote.AbsoluteStartTime = extStart;
                    extNote.ProgenitorLink = entry.ProgenitorLink;
                    extNote.Role = entry.Role;
                    extNote.IsExtensionValue = true;
                    ApplyTie(extNote, TieFlags.Left);
                    events.Add(extNote);
                }
                else
                {
                    var note = new ZyNote(
                        startTime: (long)entry.ChrononStart,
                        duration: (long)entry.ChrononDuration,
                        pitch: entry.MidiPitch,
                        velocity: velocity,
                        channel: channelIndex,
                        sourceKind: EventSourceKind.Generated);
                    note.AbsoluteStartTime = entry.ChrononStart;
                    note.ProgenitorLink = entry.ProgenitorLink;
                    note.Role = entry.Role;
                    events.Add(note);
                }
            }
        }

        return events;
    }

    /// <summary>
    /// Pass 2: Partitions a flat list of <see cref="ChannelEvent"/>s (notes and rests,
    /// with absolute times) into pre-created uniform-width <see cref="ChannelBar_Voice"/> bars.
    ///
    /// <para>Events that fit entirely within one bar are placed directly (with bar-local
    /// start times).  Events that cross a bar boundary are split into one segment per bar.
    /// Notes produce <see cref="ZyNote"/> segments; rests produce <see cref="ZyRest"/> segments.</para>
    /// </summary>
    /// <param name="flatEvents">Flat events with absolute chronon positi000000000000000000ons (from <see cref="EmitFlatEvents"/>).</param>
    /// <param name="bars">Pre-allocated bar array (one per uniform slice).</param>
    /// <param name="barWidth">Width of each bar in chronons.</param>
    /// <param name="channelIndex">Target surface channel index.</param>
    /// <param name="allEvents">Builder to accumulate all placed/split events in order.</param>
    internal static void PartitionIntoBars(
        List<ChannelEvent> flatEvents,
        ChannelBar_Voice[] bars,
        ulong barWidth,
        int channelIndex,
        ImmutableArray<ChannelEvent>.Builder allEvents)
    {
        int barCount = bars.Length;

        foreach (var evt in flatEvents)
        {
            ulong evtStart = evt.AbsoluteStartTime;
            ulong evtDuration = evt.MetricChronons ?? 1UL;
            ulong evtEnd = evtStart + evtDuration;
            bool isNote = evt is ZyNote;

            // A note may already carry a tie from Pass 1 — an extension value is emitted
            // as a struck base tied to its sustaining tail. Keep those outer tie bits and
            // COMPOSE them with any barline-split tie below, so the tie chain survives
            // partitioning (mask off tuplet bits, which partitioning never touches).
            TieFlags incomingTie = isNote
                ? (((ZyNote)evt).Tie) & TieFlags.Both
                : TieFlags.None;

            int startBar = (int)(evtStart / barWidth);
            int endBar = (int)((evtEnd > 0 ? evtEnd - 1 : 0) / barWidth);
            if (startBar >= barCount) startBar = barCount - 1;
            if (endBar >= barCount) endBar = barCount - 1;

            if (startBar == endBar)
            {
                // Event fits entirely within one bar. Adjust to bar-local time.
                ulong barOrigin = (ulong)startBar * barWidth;
                ulong localStart = evtStart - barOrigin;

                ChannelEvent placed;
                if (isNote)
                {
                    var srcNote = (ZyNote)evt;
                    var placedNote = new ZyNote(
                        startTime: localStart,
                        duration: evtDuration,
                        pitch: srcNote.MidiNoteNum,
                        velocity: srcNote.Velocity,
                        channel: channelIndex,
                        sourceKind: EventSourceKind.Generated);
                    // Carry the upward link from the flat (pre-bar-partition)
                    // event back to its originating schematic entry. Without
                    // this copy the piano-roll → Navigator-tree highlight
                    // toggle has nothing to resolve against.
                    placedNote.ProgenitorLink = srcNote.ProgenitorLink;
                    placedNote.Role = srcNote.Role;
                    // Carry the extension-value marker and any Pass-1 tie through the
                    // copy. The note fits in one bar, so the tie is unchanged — this is
                    // the common case where a struck base and its tied tail both land in
                    // the same bar, or a barline falls exactly at the base|tail split.
                    placedNote.IsExtensionValue = srcNote.IsExtensionValue;
                    if (incomingTie != TieFlags.None)
                        ApplyTie(placedNote, incomingTie);
                    placed = placedNote;
                }
                else
                {
                    placed = new ZyRest(localStart, evtDuration, channelIndex, EventSourceKind.Generated);
                    // Preserve a stamped breath/cadence rest's link through partitioning.
                    placed.ProgenitorLink = evt.ProgenitorLink;
                }
                placed.AbsoluteStartTime = evtStart;
                bars[startBar].AddEventDirect(placed);
                allEvents.Add(placed);
            }
            else
            {
                // Event crosses one or more bar boundaries — split into one
                // segment per bar, tied. Any Pass-1 tie on the whole note (an
                // extension-value half) is composed onto the outer segments below.
                for (int seg = startBar; seg <= endBar; seg++)
                {
                    ulong segBarOrigin = (ulong)seg * barWidth;
                    ulong segStart, segDuration;

                    if (seg == startBar)
                    {
                        segStart = evtStart - segBarOrigin;
                        segDuration = barWidth - segStart;
                    }
                    else if (seg == endBar)
                    {
                        segStart = 0;
                        segDuration = evtEnd - segBarOrigin;
                    }
                    else
                    {
                        segStart = 0;
                        segDuration = barWidth;
                    }

                    if (segDuration == 0) continue;

                    ChannelEvent segEvt;
                    if (isNote)
                    {
                        var srcNote = (ZyNote)evt;
                        var segNote = new ZyNote(
                            startTime: segStart,
                            duration: segDuration,
                            pitch: srcNote.MidiNoteNum,
                            velocity: srcNote.Velocity,
                            channel: channelIndex,
                            sourceKind: EventSourceKind.Generated);
                        // Every tie segment of a split note belongs to the
                        // same source schematic entry / source word, so each
                        // segment carries the original progenitor link. This lets
                        // the user click any tied piece in the piano roll
                        // and still hit the originating WordNode.
                        segNote.ProgenitorLink = srcNote.ProgenitorLink;
                        segNote.Role = srcNote.Role;
                        segNote.IsExtensionValue = srcNote.IsExtensionValue;

                        // Barline-position tie for this segment (opens toward the next
                        // bar, closes from the previous, or both for a middle segment)...
                        TieFlags tie;
                        if (seg == startBar)
                            tie = TieFlags.Right;
                        else if (seg == endBar)
                            tie = TieFlags.Left;
                        else
                            tie = TieFlags.Both;
                        // ...composed with the note's own outer ties from Pass 1: the
                        // first segment inherits the incoming Left tie, the last segment
                        // the incoming Right tie, so an extension-value half that also
                        // straddles a barline stays fully tied on both ends.
                        if (seg == startBar) tie |= incomingTie & TieFlags.Left;
                        if (seg == endBar) tie |= incomingTie & TieFlags.Right;
                        ApplyTie(segNote, tie);

                        segEvt = segNote;
                    }
                    else
                    {
                        segEvt = new ZyRest(segStart, segDuration, channelIndex, EventSourceKind.Generated);
                        // Each split segment of a stamped rest keeps the word link.
                        segEvt.ProgenitorLink = evt.ProgenitorLink;
                    }
                    segEvt.AbsoluteStartTime = segBarOrigin + segStart;
                    bars[seg].AddEventDirect(segEvt);
                    allEvents.Add(segEvt);
                }
            }
        }
    }

    /// <summary>
    /// Emits a continuous stream of <see cref="TimedPitchEntry"/> values into uniform-width
    /// <see cref="ChannelBar_Voice"/> bars (one whole note = <see cref="ChrononTime.CHRONONS_PER_WHOLE_NOTE"/>
    /// each).
    ///
    /// <para>Three sequential passes:</para>
    /// <list type="number">
    ///   <item><description>Emit flat events: notes and rests from entries (contiguity validated).</description></item>
    ///   <item><description>Partition into uniform-width bars, splitting events at bar boundaries.</description></item>
    ///   <item><description>Append a trailing artifact if the melody doesn't fill the last bar.</description></item>
    /// </list>
    ///
    /// <para>The generator must fill the entire timeline with note and rest entries
    /// (using <see cref="TimedPitchEntry.RestPitch"/> for rests).  Gaps and overlaps
    /// between entries are treated as generator bugs and flagged via assertion.</para>
    /// </summary>
    /// <param name="entries">
    /// Contiguous stream of timed entries (notes and rests) with absolute chronon
    /// positions.  Must be ordered by <see cref="TimedPitchEntry.ChrononStart"/>
    /// with no gaps or overlaps.  Rest entries use <see cref="TimedPitchEntry.RestPitch"/>.
    /// </param>
    /// <param name="totalChronons">Total chronon span of the melody.</param>
    /// <param name="channelIndex">Target surface channel index.</param>
    /// <param name="resourceNameId">Asset name ID, or null.</param>
    /// <param name="mode">Modal mode number for relative-local-maxima tracking.</param>
    /// <param name="finalisMidi">MIDI note number of the finalis.</param>
    /// <returns>A <see cref="SurfaceEmission"/> with uniform-width bars, or null if <paramref name="entries"/> is empty.</returns>
    /// <summary>
    /// A-metric counterpart to <see cref="EmitMetricUniformBars"/>.  Converts a
    /// contiguous <see cref="TimedPitchEntry"/> stream (notes <b>and</b> rests, as
    /// assembled by <see cref="MetricSurfaceEmissionStrategy"/>'s breath/cadence/
    /// mora-vocis/finalis passes) into <see cref="ChannelBar_AMetricVoice"/> bars
    /// filled with <see cref="ZyAMNote"/>/<see cref="ZyAMRest"/> events, plus a
    /// trailing <see cref="ZyAMArtifact"/> for any uncovered tail.
    ///
    /// <para>Unlike the metric path, a-metric events are <b>not sliced</b> at the
    /// whole-note bar boundaries — the bars are uniform-width purely so the
    /// downstream measure grid (the user's 4/4 visual guides) lines up; each event
    /// keeps its full duration and is filed in the bar it <i>starts</i> in.  The
    /// entry stream is contiguous and non-overlapping, so an event that overruns its
    /// starting bar never collides with the next one (which begins exactly where it
    /// ends, in a later bar).</para>
    ///
    /// <para>Used for <see cref="RhythmApproach.Solesmes"/>: the near-equalist
    /// durations from <see cref="Structure.SolesmesRhythmAllocator"/> are preserved,
    /// but the result lives in a free-meter (a-metric) channel.</para>
    /// </summary>
    internal static SurfaceEmission? EmitAmetricUniformBars(
        ImmutableArray<TimedPitchEntry> entries,
        ulong totalChronons,
        int channelIndex,
        string? resourceNameId,
        int mode,
        int finalisMidi,
        RhythmApproach approach)
    {
        if (entries.IsDefaultOrEmpty || totalChronons == 0)
            return null;

        ulong barWidth = ActiveBarWidthChronons;
        int barCount = (int)((totalChronons + barWidth - 1) / barWidth); // ceiling division
        if (barCount < 1) barCount = 1;

        var bars = new ChannelBar_AMetricVoice[barCount];
        for (int b = 0; b < barCount; b++)
            bars[b] = new ChannelBar_AMetricVoice(channelIndex, b + 1); // 1-based measure numbers

        var allEvents = ImmutableArray.CreateBuilder<ChannelEvent>(entries.Length + 1);
        ulong cursor = 0;

        foreach (var entry in entries)
        {
            ulong absStart = entry.ChrononStart;
            ulong dur = entry.ChrononDuration;
            if (dur == 0) continue;

            int barIdx = (int)(absStart / barWidth);
            if (barIdx >= barCount) barIdx = barCount - 1;
            ulong localStart = absStart - (ulong)barIdx * barWidth;

            ChannelEvent placed;
            if (entry.IsRest)
            {
                placed = new ZyAMRest(localStart, dur, channelIndex);
                // A breath/cadence rest stamped by the emission strategy belongs to
                // the word it follows; carry the link so it is part of that node.
                placed.ProgenitorLink = entry.ProgenitorLink;
            }
            else
            {
                int velocity = AccentToVelocity(entry.AccentWeight);
                placed = new ZyAMNote(
                    startTime: localStart,
                    duration: dur,
                    pitch: entry.MidiPitch,
                    velocity: velocity,
                    channel: channelIndex)
                {
                    ProgenitorLink = entry.ProgenitorLink,
                    Role = entry.Role
                };
            }

            placed.AbsoluteStartTime = absStart;
            bars[barIdx].AddEventDirect(placed);
            allEvents.Add(placed);

            ulong end = absStart + dur;
            if (end > cursor) cursor = end;
        }

        // Trailing artifact — the a-metric channel must be fully covered by
        // a-metric events (no bare gaps), mirroring the metric path's ZyArtifact.
        if (cursor < totalChronons)
        {
            ulong trailLen = totalChronons - cursor;
            int barIdx = (int)(cursor / barWidth);
            if (barIdx >= barCount) barIdx = barCount - 1;
            ulong localStart = cursor - (ulong)barIdx * barWidth;
            var artifact = new ZyAMArtifact("trail", localStart, trailLen, channelIndex)
            {
                AbsoluteStartTime = cursor
            };
            bars[barIdx].AddEventDirect(artifact);
            allEvents.Add(artifact);
        }

        var relativeLocalMaxima = TrackRelativeLocalMaxima(new SchematicProcessorOutput
        {
            Entries = entries,
            TotalChronons = totalChronons,
            Mode = mode,
            FinalisMidi = finalisMidi,
            ResourceNameId = resourceNameId
        });

        return new SurfaceEmission
        {
            Bars = ImmutableArray.Create<ChannelBar>(bars),
            Events = allEvents.ToImmutable(),
            BarKind = SurfaceBarKind.Ametric,
            RhythmApproach = approach,
            ResourceNameId = resourceNameId,
            TotalChronons = totalChronons,
            ChannelIndex = channelIndex,
            RelativeLocalMaxima = relativeLocalMaxima
        };
    }

    internal static SurfaceEmission? EmitMetricUniformBars(
        ImmutableArray<TimedPitchEntry> entries,
        ulong totalChronons,
        int channelIndex,
        string? resourceNameId,
        int mode,
        int finalisMidi,
        RhythmApproach approach)
    {
        if (entries.IsDefaultOrEmpty || totalChronons == 0)
            return null;

        // ── Pass 1: Emit flat events (notes from entries, rests for gaps) ──
        var flatEvents = EmitFlatEvents(entries, channelIndex);

        // ── Bar geometry ──
        ulong barWidth = ActiveBarWidthChronons;
        int barCount = (int)((totalChronons + barWidth - 1) / barWidth); // ceiling division
        if (barCount < 1) barCount = 1;

        var bars = new ChannelBar_Voice[barCount];
        for (int b = 0; b < barCount; b++)
            bars[b] = new ChannelBar_Voice(channelIndex, b + 1); // 1-based measure numbers

        // ── Pass 2: Partition flat events into bars (split at boundaries) ──
        var allEvents = ImmutableArray.CreateBuilder<ChannelEvent>();
        PartitionIntoBars(flatEvents, bars, barWidth, channelIndex, allEvents);

        // ── Pass 3: Trailing artifact in the last bar if melody doesn't fill it ──
        {
            int lastBar = barCount - 1;
            ulong lastBarOrigin = (ulong)lastBar * barWidth;
            ulong lastBarCapacity = totalChronons - lastBarOrigin;
            if (lastBarCapacity > barWidth) lastBarCapacity = barWidth;

            // Find the cursor position (end of last event) in the last bar.
            ulong lastBarCursor = 0;
            foreach (var evt in allEvents)
            {
                if (evt.AbsoluteStartTime >= lastBarOrigin
                    && evt.AbsoluteStartTime < lastBarOrigin + barWidth)
                {
                    ulong localEnd = (evt.AbsoluteStartTime - lastBarOrigin) + (evt.MetricChronons ?? 0);
                    if (localEnd > lastBarCursor)
                        lastBarCursor = localEnd;
                }
            }

            if (lastBarCursor < lastBarCapacity)
            {
                ulong trailLen = lastBarCapacity - lastBarCursor;
                var artifact = new ZyArtifact(lastBarCursor, trailLen, channelIndex);
                artifact.AbsoluteStartTime = lastBarOrigin + lastBarCursor;
                bars[lastBar].AddEventDirect(artifact);
                allEvents.Add(artifact);
            }
        }

        // Build a synthetic SchematicProcessorOutput for relative-local-maxima tracking.
        var relativeLocalMaxima = TrackRelativeLocalMaxima(new SchematicProcessorOutput
        {
            Entries = entries,
            TotalChronons = totalChronons,
            Mode = mode,
            FinalisMidi = finalisMidi,
            ResourceNameId = resourceNameId
        });

        // Publish HOLE spans (emission-local) so the merge/load gap-fill can render each
        // deleted slot as a ZyArtifact rather than a ZyRest. Derived directly from the
        // flagged entries (not the emitted ZyRest events), which keeps holes distinct from
        // the trailing/Pass-3 artifact and from ordinary breath rests.
        ImmutableArray<ChrononSpan>.Builder? holes = null;
        foreach (var e in entries)
        {
            if (!e.IsHole || e.ChrononDuration == 0) continue;
            holes ??= ImmutableArray.CreateBuilder<ChrononSpan>();
            holes.Add(new ChrononSpan(e.ChrononStart, e.ChrononDuration));
        }
        var holeSpans = holes?.ToImmutable() ?? ImmutableArray<ChrononSpan>.Empty;

        return new SurfaceEmission
        {
            Bars = ImmutableArray.Create<ChannelBar>(bars),
            Events = allEvents.ToImmutable(),
            BarKind = SurfaceBarKind.Metric,
            RhythmApproach = approach,
            ResourceNameId = resourceNameId,
            TotalChronons = totalChronons,
            ChannelIndex = channelIndex,
            RelativeLocalMaxima = relativeLocalMaxima,
            HoleSpans = holeSpans
        };
    }

    /// <summary>
    /// Returns the uniform default MIDI velocity for every emitted note.
    /// Dynamics are composed onto the notes afterward by
    /// <see cref="Zylafaun.Services.ChantStudio.VelocityEnvelopeComposer"/>
    /// (D104: velocity is note data), not by phrase-position accent weights
    /// (which are agogic, not dynamic).
    /// The accent parameter is accepted for source compatibility and ignored.
    /// </summary>
    public static int AccentToVelocity(double accent) => DefaultEmittedVelocity;

    /// <summary>
    /// Default MIDI velocity stamped on every freshly emitted note, standing
    /// until the dynamics composer writes the composed value onto the note.
    /// 64 ≈ MIDI dynamic-range midpoint (63.5 rounded up).
    /// </summary>
    public const int DefaultEmittedVelocity = 64;

    // The tie is two marks on the note (2026-11-05); the length is untouched.
    internal static void ApplyTie(ZyNote note, TieFlags tie) => note.Tie = tie;

    /// <summary>
    /// One notation-ready piece of a merged-timeline note: absolute start, duration,
    /// the tie flags binding it to its neighbor pieces in the same chain, and whether
    /// it is one half of a free-metric extension value (struck base or sustaining
    /// tail — the ISS-105 two-tied-notes form).
    /// </summary>
    internal readonly record struct BarGridPiece(
        ulong AbsStart, ulong Duration, TieFlags Tie, bool IsExtensionValue);

    /// <summary>
    /// Fuses tie-linked note chains on the merged absolute timeline back into single
    /// logical notes, so their splitting can be re-derived against the MERGED bar grid.
    ///
    /// <para>Why: each unit's emission is bar-split and tied on its own private grid
    /// (its bars count from the unit's start), but the merge places units at exact
    /// rest gaps — mid-bar on the merged grid. A tie split at a unit-private barline
    /// therefore lands at an arbitrary position of the merged grid, showing pairs
    /// like an eighth tied to an eighth inside one measure where a plain quarter
    /// belongs. Fusing here and re-splitting with
    /// <see cref="ComposeBarGridPieces"/> puts every tie where the merged grid
    /// actually needs one.</para>
    ///
    /// <para>Only chains the emitter itself creates are fused: contiguous same-pitch
    /// <see cref="ZyNote"/> runs linked Right→(Both…)→Left. Repercussion re-attacks
    /// carry no ties and are never fused. The chain's first note is kept as the
    /// representative source (it carries the attack's velocity, role and links).</para>
    /// </summary>
    internal static List<(ulong AbsStart, ulong Duration, ChannelEvent Source)> FuseTiedNoteChains(
        List<(ulong AbsStart, ulong Duration, ChannelEvent Source)> notes)
    {
        var fused = new List<(ulong AbsStart, ulong Duration, ChannelEvent Source)>(notes.Count);
        // Whether the entry at fused[^1] still expects a chain continuation — true
        // while the LAST ABSORBED member carried a Right bit (an opener or a Both
        // middle), false once a Left-only member closed the chain. Read from the
        // arriving members, never from the representative first note (whose Right
        // bit would otherwise hold the chain open forever).
        bool chainOpen = false;
        foreach (var entry in notes)
        {
            TieFlags entryTie = entry.Source is ZyNote zn
                ? zn.Tie & TieFlags.Both
                : TieFlags.None;

            if (chainOpen
                && fused.Count > 0
                && entry.Source is ZyNote next
                && fused[^1].Source is ZyNote prev
                && next.MidiNoteNum == prev.MidiNoteNum
                && entry.AbsStart == fused[^1].AbsStart + fused[^1].Duration
                && (entryTie & TieFlags.Left) != 0)
            {
                var head = fused[^1];
                fused[^1] = (head.AbsStart, head.Duration + entry.Duration, head.Source);
                chainOpen = (entryTie & TieFlags.Right) != 0;
                continue;
            }

            fused.Add(entry);
            chainOpen = (entryTie & TieFlags.Right) != 0;
        }
        return fused;
    }

    /// <summary>
    /// Decomposes one merged-timeline note into the pieces its notation needs on the
    /// MERGED bar grid, in order: (1) a free-metric extension value splits into its
    /// struck base + sustaining tail (<see cref="TrySplitExtensionValue"/>, the
    /// ISS-105 two-tied-notes form); (2) every piece splits at each merged barline it
    /// crosses; (3) a within-bar piece with no single written form (five eighths, say)
    /// splits into single-glyph values, largest first. Pieces of a multi-piece result
    /// are tied in a chain (first Right, middles Both, last Left); a single piece
    /// carries no tie. The pieces exactly cover the input span — total duration is
    /// never altered.
    /// </summary>
    internal static List<BarGridPiece> ComposeBarGridPieces(
        ulong absStart, ulong duration, ulong barWidth)
    {
        var pieces = new List<BarGridPiece>(2);
        if (duration == 0 || barWidth == 0)
        {
            pieces.Add(new BarGridPiece(absStart, duration, TieFlags.None, false));
            return pieces;
        }

        // Stage 1: the extension-value form takes priority — its base|tail split is
        // the ruled presentation, not a grid artifact.
        Span<(ulong Start, ulong Dur, bool Ext)> segments = stackalloc (ulong, ulong, bool)[2];
        int segmentCount;
        if (TrySplitExtensionValue(duration, out ulong baseDur, out ulong extDur))
        {
            segments[0] = (absStart, baseDur, true);
            segments[1] = (absStart + baseDur, extDur, true);
            segmentCount = 2;
        }
        else
        {
            segments[0] = (absStart, duration, false);
            segmentCount = 1;
        }

        for (int s = 0; s < segmentCount; s++)
        {
            var (segStart, segDur, ext) = segments[s];
            ulong pos = segStart;
            ulong remaining = segDur;
            while (remaining > 0)
            {
                // Stage 2: never cross a merged barline within one piece.
                ulong nextBarline = ((pos / barWidth) + 1) * barWidth;
                ulong roomInBar = nextBarline - pos;
                ulong slice = Math.Min(remaining, roomInBar);

                // Stage 3: within the bar, emit single-glyph values, largest first.
                ulong glyph = LargestSingleGlyphAtMost(slice);
                if (glyph == 0)
                    glyph = slice; // finer than a 32nd — emit exactly, never lose span
                pieces.Add(new BarGridPiece(pos, glyph, TieFlags.None, ext));
                pos += glyph;
                remaining -= glyph;
            }
        }

        // Tie the chain: a lone piece stands untied; otherwise first opens Right,
        // the last closes Left, middles carry Both.
        if (pieces.Count > 1)
        {
            for (int i = 0; i < pieces.Count; i++)
            {
                TieFlags tie = i == 0 ? TieFlags.Right
                    : i == pieces.Count - 1 ? TieFlags.Left
                    : TieFlags.Both;
                pieces[i] = pieces[i] with { Tie = tie };
            }
        }
        return pieces;
    }

    /// <summary>
    /// The largest duration ≤ <paramref name="chronons"/> that standard notation
    /// writes as ONE glyph (plain or single-dotted, whole down to 32nd). 0 when
    /// nothing fits (the remainder is finer than a 32nd).
    /// </summary>
    private static ulong LargestSingleGlyphAtMost(ulong chronons)
    {
        ulong w = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        ReadOnlySpan<ulong> glyphs =
        [
            w,            // whole
            w * 3 / 4,    // dotted half
            w / 2,        // half
            w * 3 / 8,    // dotted quarter
            w / 4,        // quarter
            w * 3 / 16,   // dotted eighth
            w / 8,        // eighth
            w * 3 / 32,   // dotted sixteenth
            w / 16,       // sixteenth
            w / 32,       // thirty-second
        ];
        foreach (ulong g in glyphs)
            if (g <= chronons)
                return g;
        return 0;
    }
}

internal enum DiatonicInterval
{
    Second = 1,
    Third = 2,
    Fourth = 3,
    Fifth = 4
}

public readonly record struct RelativeLocalMaximum(
    int EntryIndex,
    int MidiPitch,
    ulong ChrononStart);

/// <summary>
/// Discriminates surface bar type for a <see cref="SurfaceEmission"/>.
/// </summary>
public enum SurfaceBarKind : byte
{
    /// <summary>Metric bar (<see cref="ChannelBar_Voice"/> with <see cref="ZyNote"/> events).</summary>
    Metric,

    /// <summary>A-metric bar (<see cref="ChannelBar_AMetricVoice"/> with <see cref="ZyAMNote"/> events).</summary>
    Ametric
}

/// <summary>
/// Immutable bundle produced by <see cref="SchematicSurfaceEmitter"/>.
/// Contains the emitted bars (the bar list IS the channel), events, and provenance metadata.
/// Ready for placement into the composition or local asset list.
/// </summary>
public sealed record SurfaceEmission
{
    /// <summary>
    /// The ordered list of channel bars constituting this melody's channel.
    /// Each bar holds the events for one logical segment.
    /// For metric chant: <see cref="ChannelBar_Voice"/> bars.
    /// For a-metric chant: <see cref="ChannelBar_AMetricVoice"/> bars.
    /// </summary>
    public required ImmutableArray<ChannelBar> Bars { get; init; }

    /// <summary>All emitted events across all bars, ordered by start time.</summary>
    public required ImmutableArray<ChannelEvent> Events { get; init; }

    /// <summary>Whether the bars are metric or a-metric.</summary>
    public SurfaceBarKind BarKind { get; init; }

    /// <summary>The rhythm approach that produced this emission.</summary>
    public RhythmApproach RhythmApproach { get; init; }

    /// <summary>
    /// Local asset name ID identifying the melody in the resource list.
    /// Null when no asset association exists.
    /// </summary>
    public string? ResourceNameId { get; init; }

    /// <summary>Total chronon span of the emission.</summary>
    public ulong TotalChronons { get; init; }

    /// <summary>Target surface channel index.</summary>
    public int ChannelIndex { get; init; }

    /// <summary>
    /// Relative local maxima accepted while surface notes were emitted.
    /// Two adjacent maxima are considered distinct only when there is an intervening
    /// note at least the configured diatonic interval (default: third) below the
    /// lower of the two maxima in diatonic degree space.
    /// </summary>
    public ImmutableArray<RelativeLocalMaximum> RelativeLocalMaxima { get; init; } = ImmutableArray<RelativeLocalMaximum>.Empty;

    /// <summary>
    /// Emission-local spans (chronons from this emission's origin) of HOLE regions —
    /// user-emptied phrase/word slots. Published by the metric emitter from the
    /// <see cref="TimedPitchEntry.IsHole"/> entries so the merge can rebase them to the
    /// absolute timeline and the load-time gap-fill can render each as a
    /// <see cref="ZyArtifact"/> instead of a <see cref="ZyRest"/>. Empty when there are
    /// no holes (the common case).
    /// </summary>
    public ImmutableArray<ChrononSpan> HoleSpans { get; init; } = ImmutableArray<ChrononSpan>.Empty;

    /// <summary>
    /// ISS-073: the resolved "Chant Unit" rest length (chronons) trailing THIS emission — the
    /// inter-unit gap placed after it during the multi-unit merge. Per-unit, so a single verse
    /// (chant unit) can widen or narrow its own verse-end stop via its <c>RestLengthOverrides</c>.
    /// Zero = unset → the merge falls back to the suite-level inter-chant rest.
    /// </summary>
    public ulong InterUnitRestChronons { get; init; }

    /// <summary>
    /// D443 tenth amendment: under Pseudo-metric the arsis and the thesis play through the
    /// tempo, not the written lengths — each shaped note's SPEED (its drawn length over the
    /// length the shaping would give it), keyed by the note's provenance. Empty in every other
    /// rhythm and where nothing is shaped. The merge turns it into the asset's tempo curve
    /// (<see cref="Structure.ChantTempoCurve"/>).
    /// </summary>
    public ImmutableDictionary<NoteTempoKey, double> NoteTempoFactors { get; init; } = ImmutableDictionary<NoteTempoKey, double>.Empty;

    /// <summary>
    /// D519: how many times its drawn length the emission is written at — 2 under Pseudo-metric
    /// (the ordinary note a crotchet, the rhythm having drawn it as a quaver), 1 everywhere
    /// else. The merge writes and plays the piece at this many times the Crotchet slider's
    /// tempo, so the chant sounds as drawn.
    /// </summary>
    public int LengthFactor { get; init; } = 1;
}
