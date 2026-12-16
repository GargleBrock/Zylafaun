using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models
{
    /// <summary>
    /// The record of one time-signature change made through <see cref="Composition.ChangeMeter"/>,
    /// holding what it did to every measure it touched so the change can be taken back
    /// (<see cref="Composition.UndoMeterChange"/>) and done again (<see cref="Composition.RedoMeterChange"/>).
    /// </summary>
    public sealed class MeterChange
    {
        public int FirstMeasureNumber { get; init; }
        public int LastMeasureNumber { get; init; }
        public TimeSignature From { get; init; }
        public TimeSignature To { get; init; }
        internal string NewMeterId { get; init; } = string.Empty;
        internal List<MeasureMeterSnapshot> Snapshots { get; } = new();

        /// <summary>
        /// Events that stood at or past a shortened measure's new end and were removed —
        /// notes, chords, rests and markers; the artifacts that fill a bar's unwritten
        /// time are not counted, though they are taken back by undo like the rest.
        /// </summary>
        public int RemovedEvents => Snapshots.Sum(s => s.Removed.Count(r => r.Event is not ZyArtifact));
        /// <summary>Events that ran past a shortened measure's new end and were cut there (artifacts not counted).</summary>
        public int ShortenedEvents => Snapshots.Sum(s => s.Shortened.Count(r => r.Event is not ZyArtifact));
        /// <summary>Rests written into the tails of lengthened measures, one per voice channel.</summary>
        public int RestsAdded => Snapshots.Sum(s => s.AddedRests.Count);
    }

    internal sealed class MeasureMeterSnapshot
    {
        public Measure Measure { get; init; } = null!;
        public string? OldMeterId { get; init; }
        public List<(ChannelBar Bar, ChannelEvent Event)> Removed { get; } = new();
        public List<(ChannelEvent Event, ulong OldChronons)> Shortened { get; } = new();
        public List<(ChannelBar Bar, ChannelEvent Event)> AddedRests { get; } = new();
    }

    public partial class Composition
    {
        /// <summary>
        /// Changes the time signature from <paramref name="fromMeasureNumber"/> on (D399,
        /// 2026-10-24: the bar-signatures editor). The composition keeps one meter per measure
        /// for every channel, so the change reaches every channel. With
        /// <paramref name="throughNextChange"/> it runs over every following measure that
        /// carries the same signature as the first, stopping where the signature already
        /// differs — as a time signature does in a score; without it, the one measure only.
        /// A measure that becomes shorter loses the events that start at or after its new
        /// end and cuts the ones that run past it; a measure that becomes longer has its new
        /// tail written as a rest on every voice channel (D363: a channel has no undefined
        /// region). Every later measure moves; the music inside it does not change. Returns
        /// the record for undo, or null when nothing changed (the signature already stood
        /// there, or the measure does not exist).
        /// </summary>
        public MeterChange? ChangeMeter(int fromMeasureNumber, TimeSignature signature, bool throughNextChange)
        {
            int first = fromMeasureNumber - 1;
            if (first < 0 || first >= _measures.Count) return null;
            var from = MeterSignatureOf(_measures[first]);
            if (from.Equals(signature)) return null;

            int last = first;
            if (throughNextChange)
                while (last + 1 < _measures.Count && MeterSignatureOf(_measures[last + 1]).Equals(from)) last++;

            return ApplyMeterRun(first, last, FindOrRegisterMeter(signature), from, signature);
        }

        /// <summary>
        /// Changes the meter from <paramref name="fromMeasureNumber"/> on to a meter of the
        /// meter library (D399 second amendment: the editor's drop list of all our meters), so
        /// its accent map comes with its time signature. The meter is registered in the
        /// composition under its own Id. "To the next change" runs over the following measures
        /// carrying the same meter as the first; everything else is as in the time-signature
        /// overload. Null when that meter already stands there.
        /// </summary>
        public MeterChange? ChangeMeter(int fromMeasureNumber, ZyMeter meter, bool throughNextChange)
        {
            if (meter == null) throw new ArgumentNullException(nameof(meter));
            int first = fromMeasureNumber - 1;
            if (first < 0 || first >= _measures.Count) return null;
            string fromKey = MeterKeyOf(_measures[first]);
            if (fromKey == meter.Id) return null;

            int last = first;
            if (throughNextChange)
                while (last + 1 < _measures.Count && MeterKeyOf(_measures[last + 1]) == fromKey) last++;

            string meterId = RegisterMeter(meter);
            return ApplyMeterRun(first, last, meterId, MeterSignatureOf(_measures[first]), meter.Signature);
        }

        /// <summary>
        /// Writes <paramref name="meter"/> into every measure from <paramref name="firstMeasureNumber"/>
        /// to <paramref name="lastMeasureNumber"/>, both included (D399 third amendment, his order
        /// 2026-10-26: the editor's Start and End boxes). Each measure is changed as in the other
        /// overloads; the measures outside the span are not touched. Null when the span does not
        /// lie inside the piece, or every measure in it already carries that meter.
        /// </summary>
        public MeterChange? ChangeMeter(int firstMeasureNumber, int lastMeasureNumber, ZyMeter meter)
        {
            if (meter == null) throw new ArgumentNullException(nameof(meter));
            int first = firstMeasureNumber - 1;
            int last = lastMeasureNumber - 1;
            if (first < 0 || last >= _measures.Count || first > last) return null;

            bool allCarryIt = true;
            for (int i = first; i <= last && allCarryIt; i++)
                allCarryIt = _measures[i].MeterId == meter.Id;
            if (allCarryIt) return null;

            string meterId = RegisterMeter(meter);
            return ApplyMeterRun(first, last, meterId, MeterSignatureOf(_measures[first]), meter.Signature);
        }

        /// <summary>
        /// The measures, by number, of the run of one meter that holds
        /// <paramref name="measureNumber"/>: from the first measure of that run to its last, the
        /// run ending where the meter already differs. Null when the measure does not exist.
        /// </summary>
        public (int First, int Last)? MeterRunAround(int measureNumber)
        {
            int index = measureNumber - 1;
            if (index < 0 || index >= _measures.Count) return null;
            string key = MeterKeyOf(_measures[index]);
            int first = index, last = index;
            while (first > 0 && MeterKeyOf(_measures[first - 1]) == key) first--;
            while (last + 1 < _measures.Count && MeterKeyOf(_measures[last + 1]) == key) last++;
            return (_measures[first].MeasureNumber, _measures[last].MeasureNumber);
        }

        /// <summary>A measure's meter as one key: its registered meter's Id, else its time signature.</summary>
        private static string MeterKeyOf(Measure measure)
            => measure.Meter?.Id ?? ("sig:" + MeterSignatureOf(measure));

        private MeterChange ApplyMeterRun(int first, int last, string meterId, TimeSignature from, TimeSignature to)
        {
            var change = new MeterChange
            {
                FirstMeasureNumber = _measures[first].MeasureNumber,
                LastMeasureNumber = _measures[last].MeasureNumber,
                From = from,
                To = to,
                NewMeterId = meterId
            };
            for (int i = first; i <= last; i++)
                change.Snapshots.Add(ApplyMeterToMeasure(_measures[i], meterId));

            AfterMeterChange();
            return change;
        }

        /// <summary>Takes a <see cref="ChangeMeter"/> back: the meters, the removed and cut events and the added rests.</summary>
        public void UndoMeterChange(MeterChange change)
        {
            if (change == null) throw new ArgumentNullException(nameof(change));
            for (int i = change.Snapshots.Count - 1; i >= 0; i--)
            {
                var snapshot = change.Snapshots[i];
                var measure = snapshot.Measure;
                measure.MeterId = snapshot.OldMeterId;
                measure.CalculateDuration(TicksPerQuarterNote);
                foreach (var (bar, rest) in snapshot.AddedRests) bar.RemoveEvent(rest);
                foreach (var (ev, old) in snapshot.Shortened) ev.MetricChronons = old;
                foreach (var (bar, ev) in snapshot.Removed) bar.AddEventDirect(ev);
            }
            AfterMeterChange();
        }

        /// <summary>Does a <see cref="ChangeMeter"/> again after <see cref="UndoMeterChange"/>; the record is refilled.</summary>
        public void RedoMeterChange(MeterChange change)
        {
            if (change == null) throw new ArgumentNullException(nameof(change));
            var measures = change.Snapshots.Select(s => s.Measure).ToList();
            change.Snapshots.Clear();
            foreach (var measure in measures)
                change.Snapshots.Add(ApplyMeterToMeasure(measure, change.NewMeterId));
            AfterMeterChange();
        }

        private MeasureMeterSnapshot ApplyMeterToMeasure(Measure measure, string meterId)
        {
            var snapshot = new MeasureMeterSnapshot { Measure = measure, OldMeterId = measure.MeterId };
            ulong oldDuration = measure.Duration;
            measure.MeterId = meterId;
            measure.CalculateDuration(TicksPerQuarterNote);
            ulong newDuration = measure.Duration;

            foreach (var bar in measure.ChannelBars)
            {
                if (bar == null) continue;
                if (newDuration < oldDuration)
                {
                    foreach (var ev in bar.Events.ToList())
                    {
                        if (ev.StartTime >= newDuration)
                        {
                            if (bar.RemoveEvent(ev)) snapshot.Removed.Add((bar, ev));
                        }
                        else if (ev.MetricChronons is { } chronons && chronons > 0 && ev.StartTime + chronons > newDuration)
                        {
                            snapshot.Shortened.Add((ev, chronons));
                            ev.MetricChronons = newDuration - ev.StartTime;
                        }
                    }
                }
                else if (newDuration > oldDuration && bar is ChannelBar_Voice voice)
                {
                    var rest = new ZyRest(oldDuration, newDuration - oldDuration, voice.ChannelIndex, EventSourceKind.Generated) // D141 seventh amendment: filler, not set by the user
                    {
                        MeasureNumber = measure.MeasureNumber
                    };
                    voice.AddEvent(rest, this);
                    snapshot.AddedRests.Add((voice, rest));
                }
            }
            return snapshot;
        }

        private void AfterMeterChange()
        {
            RecalculateMeasureTimes();
            UpdateModifiedTime();
            OnPropertyChanged(nameof(Measures));
            OnPropertyChanged(nameof(TotalDuration));
        }

        private static TimeSignature MeterSignatureOf(Measure measure)
            => measure.Meter?.Signature ?? new TimeSignature(4, 4);

        /// <summary>The id of a registered meter with this signature, registering one when none has it.</summary>
        private string FindOrRegisterMeter(TimeSignature signature)
        {
            foreach (var pair in _meters)
                if (pair.Value.Signature.Equals(signature)) return pair.Key;
            return RegisterMeter(new ZyMeter(signature));
        }
    }
}
