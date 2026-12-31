using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Midi.Quantization;

namespace Zylafaun.Services.Midi.Recording
{
    /// <summary>
    /// One note-on or note-off as it was played, placed on the composition's timeline:
    /// <paramref name="Chronons"/> is where the playback clock stood when it arrived.
    /// </summary>
    public readonly record struct CapturedNoteEvent(bool IsOn, int Pitch, int Velocity, double Chronons);

    /// <summary>One tone of a recorded note or chord.</summary>
    public readonly record struct TakeTone(int Pitch, int Velocity);

    /// <summary>
    /// One event of a quantized take, in absolute chronons: a single note when it holds
    /// one tone, a chord when it holds several. No two overlap in time.
    /// </summary>
    public sealed record TakeNote(ulong Start, ulong End, IReadOnlyList<TakeTone> Tones)
    {
        public ulong Duration => End - Start;
    }

    /// <summary>A measure as the assembler needs it: where it stands and its meter.</summary>
    public readonly record struct TakeMeasure(ulong Start, ulong Duration, int Numerator, int Denominator);

    /// <summary>
    /// Turns what was played into what is written (rulings D326, D327): pairs the
    /// note-ons with their note-offs, quantizes the starts and ends beat by beat with
    /// <see cref="BeatQuantizer"/>, gathers notes that start together into one chord, and
    /// trims a note held into the next one — a voice channel holds one event at a time.
    /// It reads no model object and writes none, so it runs with no window.
    /// </summary>
    public static class TakeAssembler
    {
        /// <summary>
        /// The divisions of a beat a take is quantized to unless the caller says
        /// otherwise: halves, triplets, quarters, sextuplets, eighths. Five and seven are
        /// left out — with them allowed, one note a little past the half-beat is read as
        /// a septuplet, because 4/7 of a beat lies so close to it.
        /// </summary>
        public static readonly IReadOnlyList<int> DefaultDivisors = new[] { 2, 3, 4, 6, 8 };

        // Every grid point the quantizer can produce — a beat that is a multiple of a
        // 32nd note, divided in 2 through 8 — is a whole multiple of this many chronons,
        // so rounding to it turns the quantizer's floating-point quarter notes back into
        // exact chronons.
        private const ulong GridUnit = ChrononTime.CHRONONS_PER_QUARTER_NOTE / (64UL * 3 * 5 * 7);

        /// <summary>
        /// The notes as PLAYED — each note-on paired with its note-off, nothing
        /// quantized, a key still down running to <paramref name="nowChronons"/> — for
        /// showing a take while it is being played (ruling D333). What is finally
        /// written is <see cref="Assemble"/>'s, and differs: it is quantized, gathered
        /// into chords and trimmed.
        /// </summary>
        public static List<(double Start, double End, int Pitch)> AsPlayed(
            IReadOnlyList<CapturedNoteEvent> events, double nowChronons)
        {
            var notes = new List<(double, double, int)>();
            if (events == null) return notes;

            var open = new Dictionary<int, double>();
            void Close(int pitch, double end)
            {
                if (open.Remove(pitch, out double start) && end > start)
                    notes.Add((start, end, pitch));
            }
            foreach (var e in events)
            {
                Close(e.Pitch, e.Chronons);
                if (e.IsOn) open[e.Pitch] = e.Chronons;
            }
            foreach (var (pitch, start) in open)
                if (nowChronons > start) notes.Add((start, nowChronons, pitch));
            return notes;
        }

        /// <param name="events">What was played, in arrival order.</param>
        /// <param name="measures">The composition's measures, in order from its start.</param>
        /// <param name="takeEndChronons">Where the take ended; a key still held then ends there.</param>
        public static List<TakeNote> Assemble(
            IReadOnlyList<CapturedNoteEvent> events,
            IReadOnlyList<TakeMeasure> measures,
            double takeEndChronons,
            IReadOnlyList<int>? divisors = null,
            double simplicityPreference = QuantizationDefaults.SimplicityPreference)
            => Assemble(events, measures, takeEndChronons, divisors, simplicityPreference, monophonic: false, out _);

        /// <summary>
        /// The same for a chant, which holds no chords (D616): of notes that start together the
        /// highest alone is kept, at its own length. <paramref name="leftOut"/> says how many
        /// others there were.
        /// </summary>
        public static List<TakeNote> AssembleMonophonic(
            IReadOnlyList<CapturedNoteEvent> events, IReadOnlyList<TakeMeasure> measures, double takeEndChronons, out int leftOut)
            => Assemble(events, measures, takeEndChronons, null, QuantizationDefaults.SimplicityPreference, monophonic: true, out leftOut);

        private static List<TakeNote> Assemble(
            IReadOnlyList<CapturedNoteEvent> events,
            IReadOnlyList<TakeMeasure> measures,
            double takeEndChronons,
            IReadOnlyList<int>? divisors,
            double simplicityPreference,
            bool monophonic,
            out int leftOut)
        {
            leftOut = 0;
            var result = new List<TakeNote>();
            if (events == null || events.Count == 0 || measures == null || measures.Count == 0)
                return result;

            double origin = measures[0].Start;
            double timelineEnd = measures[measures.Count - 1].Start + (double)measures[measures.Count - 1].Duration;
            const double perQuarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

            // 1. Pair each note-on with the next note-off of its pitch.
            var played = new List<(QuantizableNote Note, TakeTone Tone)>();
            var open = new Dictionary<int, (double Start, int Velocity)>();
            void Close(int pitch, double end)
            {
                if (!open.Remove(pitch, out var on)) return;
                double start = Math.Clamp(on.Start, origin, timelineEnd);
                end = Math.Clamp(end, origin, timelineEnd);
                if (end <= start) return;
                played.Add((new QuantizableNote((start - origin) / perQuarter, (end - origin) / perQuarter),
                            new TakeTone(pitch, Math.Clamp(on.Velocity, 1, 127))));
            }
            foreach (var e in events)
            {
                if (e.IsOn)
                {
                    Close(e.Pitch, e.Chronons); // the same key struck again with no note-off between
                    open[e.Pitch] = (e.Chronons, e.Velocity);
                }
                else
                {
                    Close(e.Pitch, e.Chronons);
                }
            }
            foreach (int pitch in open.Keys.ToList())
                Close(pitch, takeEndChronons);

            if (played.Count == 0) return result;

            // 2. Quantize, each measure under its own meter.
            var allowed = (divisors != null && divisors.Count > 0) ? divisors : DefaultDivisors;
            var scheme = new QuantizationScheme(
                measures.Select(m => MeasureScheme(m, allowed, simplicityPreference)).ToArray());
            BeatQuantizer.Quantize(played.Select(p => p.Note).ToArray(), scheme);

            // 3. Back to exact chronons; notes that start together become one chord.
            ulong ToChronons(double quarters)
            {
                double chronons = Math.Max(0, quarters) * perQuarter;
                return (ulong)origin + (ulong)Math.Round(chronons / GridUnit) * GridUnit;
            }

            var placed = played
                .Select(p => (Start: ToChronons(p.Note.Start), End: ToChronons(p.Note.End), p.Tone))
                .Where(n => n.End > n.Start)
                .ToList();
            ulong EndOf(ulong start, int pitch) => placed.Where(n => n.Start == start && n.Tone.Pitch == pitch).Max(n => n.End);

            var groups = placed
                .GroupBy(n => n.Start)
                .OrderBy(g => g.Key)
                .Select(g => (
                    Start: g.Key,
                    End: g.Max(n => n.End),
                    Tones: g.GroupBy(n => n.Tone.Pitch)                 // one tone per pitch
                            .Select(t => t.OrderByDescending(n => n.Tone.Velocity).First().Tone)
                            .OrderBy(t => t.Pitch)
                            .Take(ZyChord.MaxNotes)
                            .ToArray()))
                .ToList();

            if (monophonic)
            {
                leftOut = groups.Sum(g => g.Tones.Length - 1);
                groups = groups.Select(g => g with { Tones = g.Tones[^1..], End = EndOf(g.Start, g.Tones[^1].Pitch) }).ToList();
            }

            // 4. One event at a time: a note held into the next ends where the next begins.
            ulong lastChronon = (ulong)timelineEnd;
            for (int i = 0; i < groups.Count; i++)
            {
                ulong end = Math.Min(groups[i].End, lastChronon);
                if (i + 1 < groups.Count) end = Math.Min(end, groups[i + 1].Start);
                if (end > groups[i].Start)
                    result.Add(new TakeNote(groups[i].Start, end, groups[i].Tones));
            }
            return result;
        }

        private static MeasureQuantizationScheme MeasureScheme(TakeMeasure measure, IReadOnlyList<int> divisors, double simplicityPreference)
        {
            var signature = SignatureFor(measure);
            var beats = signature.BeatLengths
                .Select(length => new BeatQuantizationScheme(length, divisors, simplicityPreference))
                .ToArray();
            return new MeasureQuantizationScheme(beats, signature);
        }

        // The measure's own meter when it accounts for the measure's length; otherwise a
        // meter made from the length, so the beats still fill the measure exactly.
        private static QuantizationTimeSignature SignatureFor(TakeMeasure measure)
        {
            double quarters = measure.Duration / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            try
            {
                if (measure.Numerator > 0 && QuantizationMath.IsPowerOfTwo(measure.Denominator))
                {
                    var stated = new QuantizationTimeSignature(measure.Numerator, measure.Denominator);
                    if (Math.Abs(stated.MeasureLength - quarters) < 1e-9) return stated;
                }
                var (numerator, denominator) = QuantizationMath.ToFraction(quarters);
                return new QuantizationTimeSignature(numerator, denominator * 4);
            }
            catch (ArgumentException)
            {
                // A length no meter with a power-of-two denominator describes. Common time
                // keeps the take quantizable; its beats will not line up with this measure.
                return new QuantizationTimeSignature(4, 4);
            }
        }
    }
}
