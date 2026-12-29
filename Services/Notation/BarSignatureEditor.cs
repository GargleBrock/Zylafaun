using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Editing;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// What the bar-signatures editor asks for on one channel at one measure. A null
    /// member is "leave it as it is". <see cref="KeyAllStaves"/> writes the key on every
    /// pitched staff of the piece instead of this one; <see cref="KeyOffset"/> is where in
    /// the measure the key changes, in chronons from its start (0 = the start; else the
    /// start of the clicked note) — D399 first amendment. <see cref="MeterFirst"/> and
    /// <see cref="MeterLast"/>, when both are given with a <see cref="Meter"/>, are the measures
    /// the meter is written over, both included, in place of <see cref="TimeThroughNextChange"/>
    /// (D399 third amendment: the editor's Start and End boxes).
    /// </summary>
    public sealed record BarSignatureEdit(
        TimeSignature? Time,
        bool TimeThroughNextChange,
        KeySignature? Key,
        ClefType? Clef,
        bool KeyAllStaves = false,
        ulong KeyOffset = 0,
        ZyMeter? Meter = null,
        int? MeterFirst = null,
        int? MeterLast = null,
        // D399 fourth amendment: authentic or plagal for a key whose mode is drawn as a letter
        // (Dorian, Phrygian, Lydian, Mixolydian, Aeolian, Ionian); a tonal key takes no notice.
        ModeAmbitus KeyAmbitus = ModeAmbitus.Authentic,
        // D399 eighth amendment: the user has agreed that a staff in the middle of a note or a
        // rest at that point takes the key at its next one; without it such a key is not written.
        bool KeyLaterOnHeldStaves = false,
        // D399 eleventh amendment (the key lane's Start and End boxes): when both are given with a
        // Key, the measures the key is written over, both included: the key changes standing
        // inside are taken out, and the measures after KeyLast keep the key they had. Without
        // them the key is written at this measure and stands to each staff's next key change.
        // KeyOffset counts only where KeyFirst is this measure.
        int? KeyFirst = null,
        int? KeyLast = null,
        // D599 first amendment (the Style lane): one of the composition's styles by its ID, on this
        // staff or on every voice, over the measures StyleFirst to StyleLast when both are given,
        // else to each staff's next change of style. StyleOffset is where in the measure it begins,
        // as KeyOffset is the key's; a style begins at that instant on every staff, notes held or not.
        int? StyleId = null,
        bool StyleAllStaves = false,
        ulong StyleOffset = 0,
        int? StyleFirst = null,
        int? StyleLast = null,
        // D592 second amendment: the user has been told that another mode stands there by an
        // attribute (a style's, or a placed one) and sets the key all the same.
        bool KeyOverMode = false)
    {
        public bool IsEmpty => Time == null && Meter == null && Key == null && Clef == null && StyleId == null;
    }

    /// <summary>One entry of the editor's meter drop list: a meter and the name it is shown by.</summary>
    public sealed record MeterChoice(ZyMeter Meter, string Display)
    {
        public override string ToString() => Display;
    }

    /// <summary>What <see cref="BarSignatureEditor.Apply"/> did.</summary>
    public sealed record BarSignatureEditResult(bool MeterChanged, bool KeyChanged, bool ClefChanged, string Summary, bool StyleChanged = false);

    /// <summary>
    /// Writes the bar-signatures editor's choices into the composition (D399, 2026-10-24):
    /// the style as style changes on that staff or on every voice (<see cref="StyleChanges"/>, D599 first amendment);
    /// the key signature as a marker on that channel — or on every pitched channel — at the
    /// measure's start or before the clicked note (first amendment), a marker already
    /// standing at that point being changed in place, else one placed, and on a staff in the middle
    /// of a note or a rest there at its next one (eighth amendment); the clef as a marker on
    /// that channel at the measure's start; the time signature through
    /// <see cref="Composition.ChangeMeter"/>, which reaches every channel because the
    /// composition keeps one meter per measure. One undo step covers everything one Accept did.
    /// </summary>
    public static class BarSignatureEditor
    {
        /// <summary>The pitched staves of the piece — every channel a key signature can stand on — in index order.</summary>
        public static IReadOnlyList<int> PitchedStaves(Composition composition)
            => composition.ChannelMetadata.Values
                .Where(m => m.ChannelKind is ChannelKind.MetricPitchSurface or ChannelKind.AmetricPitchSurface)
                .OrderBy(m => m.ChannelIndex)
                .Select(m => m.ChannelIndex)
                .ToList();

        /// <summary>
        /// A meter's name in the drop list: its time signature, and the grouping its label
        /// names when it names one — "5/4 (2+3)" for the library's "5-4_2plus3"; "Standard",
        /// "Compound" and "Irregular" add nothing.
        /// </summary>
        public static string MeterDisplay(ZyMeter meter)
        {
            string sig = $"{meter.Signature.BeatsPerMeasure}/{meter.Signature.BeatUnit}";
            string? label = meter.Label;
            if (string.IsNullOrWhiteSpace(label)) return sig;
            int underscore = label.IndexOf('_');
            if (underscore < 0 || underscore >= label.Length - 1) return sig;
            string part = label[(underscore + 1)..].Trim();
            if (part.Equals("Standard", StringComparison.OrdinalIgnoreCase)
                || part.Equals("Compound", StringComparison.OrdinalIgnoreCase)
                || part.Equals("Irregular", StringComparison.OrdinalIgnoreCase))
                return sig;
            string grouping = part.Replace("plus", "+", StringComparison.OrdinalIgnoreCase);
            return grouping.Split('+').All(p => int.TryParse(p, out int n) && n > 0) ? $"{sig} ({grouping})" : sig;
        }

        /// <summary>
        /// The editor's meter drop list (D399 second amendment, "a drop list of all our
        /// meters"): the measure's own meter, the composition's meters and the meter library's,
        /// one entry per name, ordered by beat unit then beat count. A measure whose meter is
        /// not registered gets a plain entry of its time signature. <paramref name="selected"/>
        /// is the entry the measure stands in now.
        /// </summary>
        public static IReadOnlyList<MeterChoice> MeterChoices(
            Composition composition, Measure measure, IEnumerable<ZyMeter> library, out int selected)
        {
            var list = new List<MeterChoice>();
            void Add(ZyMeter m)
            {
                if (list.Any(c => c.Meter.Id == m.Id)) return;
                string display = MeterDisplay(m);
                if (list.Any(c => c.Display == display)) return;
                list.Add(new MeterChoice(m, display));
            }

            var current = MeterLookup.SharedMeter(measure);
            var signature = BarSignatures.TimeOf(measure);
            if (current != null) Add(current);
            foreach (var m in composition.Meters.Values) Add(m);
            foreach (var m in library ?? Enumerable.Empty<ZyMeter>()) Add(m);
            if (current == null && !list.Any(c => c.Display == MeterDisplay(new ZyMeter(signature))))
                Add(new ZyMeter(signature));

            var ordered = list
                .OrderBy(c => c.Meter.Signature.BeatUnit)
                .ThenBy(c => c.Meter.Signature.BeatsPerMeasure)
                .ThenBy(c => c.Display, StringComparer.Ordinal)
                .ToList();
            string want = current != null ? MeterDisplay(current) : MeterDisplay(new ZyMeter(signature));
            selected = ordered.FindIndex(c => current != null ? c.Meter.Id == current.Id : c.Display == want);
            if (selected < 0) selected = ordered.FindIndex(c => c.Display == want);
            return ordered;
        }

        /// <summary>True for a note or chord that continues a tie from the event before it.</summary>
        public static bool IsTieContinuation(ChannelEvent e) => e switch
        {
            ZyChord c => (c.Tie & TieFlags.Left) != 0,
            ZyNote n => (n.Tie & TieFlags.Left) != 0,
            _ => false
        };

        public static BarSignatureEditResult Apply(
            Composition composition, int channelIndex, int measureNumber, BarSignatureEdit edit,
            Action? afterUndoRedo = null)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));
            if (edit == null) throw new ArgumentNullException(nameof(edit));
            var measure = composition.GetMeasure(measureNumber)
                ?? throw new ArgumentOutOfRangeException(nameof(measureNumber));

            var undo = new List<Action>();
            var redo = new List<Action>();
            var summary = new List<string>();

            bool styleChanged = false, keyChanged = false, clefChanged = false, meterChanged = false;

            if (edit.StyleId is int styleId)
            {
                bool named = edit.StyleFirst != null && edit.StyleLast != null;
                if (named && (edit.StyleFirst > edit.StyleLast || composition.GetMeasure(edit.StyleFirst!.Value) == null
                              || KeySpans.EndOf(composition, edit.StyleLast!.Value) == null))
                    throw new ArgumentOutOfRangeException(nameof(edit), $"The piece has no measures {edit.StyleFirst} to {edit.StyleLast}.");
                ulong at = PointOf(composition, measureNumber, named ? edit.StyleFirst!.Value : measureNumber, edit.StyleOffset);
                ulong? until = named ? KeySpans.EndOf(composition, edit.StyleLast!.Value) : null;
                int written = (edit.StyleAllStaves ? ScoreStyles.VoiceChannels(composition) : new[] { channelIndex })
                    .Count(ch => StyleChanges.Write(composition, ch, styleId, at, until, undo, redo));
                styleChanged = written > 0;
                if (styleChanged)
                    summary.Add($"style {ScoreStyles.NameOf(styleId, composition)} on "
                        + (edit.StyleAllStaves ? $"{written} staves" : $"channel {channelIndex}")
                        + $" from measure {KeyChangePoints.MeasureNumberAt(composition, at)}"
                        + (named ? $" to the end of measure {edit.StyleLast}" : string.Empty));
            }

            if (edit.Key is { } key)
            {
                var signature = IdiomSignature.FromKey(key, edit.KeyAmbitus);
                // D399 eleventh amendment: the measures the key is written over, when both are named.
                bool spanNamed = edit.KeyFirst != null && edit.KeyLast != null;
                int firstMeasure = spanNamed ? edit.KeyFirst!.Value : measureNumber;
                if (spanNamed && (edit.KeyFirst > edit.KeyLast
                                  || composition.GetMeasure(firstMeasure) == null || KeySpans.EndOf(composition, edit.KeyLast!.Value) == null))
                    throw new ArgumentOutOfRangeException(nameof(edit), $"The piece has no measures {edit.KeyFirst} to {edit.KeyLast}.");
                ulong offset = firstMeasure == measureNumber && edit.KeyOffset < measure.Duration ? edit.KeyOffset : 0;
                ulong at = KeyPointOf(composition, measureNumber, edit);
                ulong? until = KeyEndOf(composition, edit);
                // D408 seventh amendment (his rule 2026-11-22: "in a modal piece, all staves
                // share the same mode"): a chant mode, or any key written where the staves stand
                // in one, goes on every pitched staff.
                // D414: the key written as the signature it names; a mode drawn as a letter
                // with the form asked for, authentic or plagal (D399 fourth amendment).
                bool modal = !edit.KeyAllStaves
                    && ModalStaves.KeyGoesOnEveryStaff(composition, at, signature, except: channelIndex, until);
                bool allStaves = edit.KeyAllStaves || modal;
                // D399 eighth amendment (his ruling 2026-12-13): a staff in the middle of a note or
                // a rest takes the key at its next one, when the user has agreed to it; all the
                // points are found before anything is written.
                var points = allStaves
                    ? KeyChangePoints.Of(composition, at, PitchedStaves(composition), until)
                    : new[] { new StaffKeyPoint(channelIndex, at) };
                var held = allStaves
                    ? KeyChangePoints.Held(composition, at, PitchedStaves(composition), signature, until)
                    : Array.Empty<StaffKeyPoint>();
                string heldNames = string.Join(", ", held.Select(h => h.Channel));
                if (held.Count > 0 && !edit.KeyLaterOnHeldStaves)
                {
                    summary.Add($"key not written: channel(s) {heldNames} are in the middle of a note or a rest at that point"
                        + (modal ? " (a modal piece shares its mode on every staff)" : string.Empty));
                }
                else
                {
                    // Read before the key is written: afterwards the key itself stands there.
                    var met = edit.KeyOverMode
                        ? KeyMeetsMode.InScore(composition, points.Select(p => p.Channel).ToList(), at, until, signature)
                        : null;
                    int written = 0;
                    foreach (var (ch, takesAt) in points)
                    {
                        // A staff already standing in that key has it from the point itself.
                        bool standsInIt = Equals(KeyChangePoints.InForce(composition, ch, at)?.Signature, signature);
                        if ((standsInIt ? at : takesAt) is not ulong from) continue;
                        if (WriteKeyOverSpan(composition, ch, signature, at, from, until, undo, redo)) written++;
                    }
                    keyChanged = written > 0;
                    if (keyChanged)
                    {
                        string where = offset != 0 ? "before a note inside the measure"
                            : firstMeasure == measureNumber ? "at the measure's start"
                            : $"at the start of measure {firstMeasure}";
                        if (spanNamed) where += $", to the end of measure {edit.KeyLast}";
                        string staves = allStaves
                            ? $"{written} staves" + (modal ? " (a modal piece shares its mode on every staff)" : string.Empty)
                            : $"channel {channelIndex}";
                        string named = signature is LetteredModeSignature lettered
                            ? lettered.LaneName
                            : Views.Dialogs.KeySignatureMarkerDialog.DisplayText(key);
                        met?.Approve(undo, redo);
                        summary.Add($"key {named} on {staves}, {where}"
                            + (held.Count > 0 ? $" (channel(s) {heldNames}: at the next note or rest)" : string.Empty)
                            + (met != null ? $" ({met.Outcome.TrimEnd('.')})" : string.Empty));
                    }
                }
            }

            if (edit.Clef is { } clef)
            {
                clefChanged = WriteMarker<ZyClef>(
                    composition, channelIndex, measure, 0,
                    existing => existing.Clef == clef,
                    existing => { var old = existing.Clef; undo.Add(() => existing.Clef = old); redo.Add(() => existing.Clef = clef); existing.Clef = clef; },
                    () => new ZyClef(clef),
                    undo, redo);
                if (clefChanged) summary.Add($"clef {clef}");
            }

            if (edit.Meter != null || edit.Time != null)
            {
                var change = edit.Meter is { } meter
                    ? (edit.MeterFirst is int first && edit.MeterLast is int last
                        ? composition.ChangeMeter(first, last, meter)
                        : composition.ChangeMeter(measureNumber, meter, edit.TimeThroughNextChange))
                    : composition.ChangeMeter(measureNumber, edit.Time!.Value, edit.TimeThroughNextChange);
                if (change != null)
                {
                    meterChanged = true;
                    undo.Add(() => composition.UndoMeterChange(change));
                    redo.Add(() => composition.RedoMeterChange(change));
                    string span = change.FirstMeasureNumber == change.LastMeasureNumber
                        ? $"measure {change.FirstMeasureNumber}"
                        : $"measures {change.FirstMeasureNumber} to {change.LastMeasureNumber}";
                    string name = edit.Meter != null ? MeterDisplay(edit.Meter) : $"{change.To.BeatsPerMeasure}/{change.To.BeatUnit}";
                    summary.Add($"time {name} over {span}, every channel"
                        + (change.RemovedEvents > 0 ? $", {change.RemovedEvents} event(s) removed" : string.Empty)
                        + (change.ShortenedEvents > 0 ? $", {change.ShortenedEvents} cut at the bar line" : string.Empty)
                        + (change.RestsAdded > 0 ? $", {change.RestsAdded} rest(s) added" : string.Empty));
                }
            }

            if (undo.Count > 0)
            {
                // A key or clef marker written is a change not yet saved (found 2026-12-12: the
                // Save button stayed dark after one; a meter change marks the composition itself).
                composition.NoteMarkersChanged();
                string description = $"Signatures at measure {measureNumber}, channel {channelIndex}";
                try { EditHistory.EnterDocument(composition); } catch { }
                var undoSteps = undo.AsEnumerable().Reverse().ToList();
                var redoSteps = redo.ToList();
                UndoRedoManager.Instance.Push(description,
                    undo: () => Run(composition, undoSteps, afterUndoRedo),
                    redo: () => Run(composition, redoSteps, afterUndoRedo));
            }

            string text = summary.Count == 0
                ? "Nothing changed."
                : $"Measure {measureNumber}, channel {channelIndex}: " + string.Join("; ", summary) + ".";
            return new BarSignatureEditResult(meterChanged, keyChanged, clefChanged, text, styleChanged);
        }

        /// <summary>The instant the edit's key is written at: the beginning of its first measure, or
        /// the clicked note when that measure is the edited one.</summary>
        public static ulong KeyPointOf(Composition composition, int measureNumber, BarSignatureEdit edit)
        {
            int first = edit.KeyFirst != null && edit.KeyLast != null ? edit.KeyFirst.Value : measureNumber;
            return PointOf(composition, measureNumber, first, edit.KeyOffset);
        }

        /// <summary>The beginning of the measure <paramref name="first"/>, or the instant that far
        /// inside it when it is the edited measure.</summary>
        private static ulong PointOf(Composition composition, int measureNumber, int first, ulong offset)
        {
            var measure = composition.GetMeasure(first) ?? throw new ArgumentOutOfRangeException(nameof(first));
            return measure.StartTime + (first == measureNumber && offset < measure.Duration ? offset : 0);
        }

        /// <summary>The instant the edit's key ends at when its measures are named; null when it
        /// stands to each staff's next key change.</summary>
        public static ulong? KeyEndOf(Composition composition, BarSignatureEdit edit)
            => edit.KeyFirst != null && edit.KeyLast is int last ? KeySpans.EndOf(composition, last) : null;

        /// <summary>
        /// Puts the key on one staff from <paramref name="from"/> up to <paramref name="until"/>,
        /// or to the staff's next key change when that is null (D399 eleventh amendment): a marker
        /// where it begins, the staff's own key markers inside the span taken out, and, where the
        /// span ends, a marker of the key that stood there when nothing else says it, so that what
        /// follows reads as before. <paramref name="point"/> is where the change was asked for, before
        /// <paramref name="from"/> on a staff in the middle of a note. False when the staff stands in
        /// the key over that span already, or has no bar there.
        /// </summary>
        private static bool WriteKeyOverSpan(Composition composition, int channel, IdiomSignature signature,
            ulong point, ulong from, ulong? until, List<Action> undo, List<Action> redo)
        {
            ulong? end = until ?? KeySpans.NextChange(composition, channel, from);
            if (KeySpans.StandsThroughout(composition, channel, from, end, signature)) return false;
            var there = composition.Measures.Last(m => m.StartTime <= from);
            if (there.GetChannelBar(channel) == null) return false;

            var after = end is ulong e
                ? KeySpans.ReadingsFrom(composition, channel, e)
                : Array.Empty<(ulong At, IdiomSignature Key)>();
            foreach (var (bar, marker) in KeySpans.OwnMarkersBetween(composition, channel, point, end))
            {
                if (marker.AbsoluteStartTime == from) continue;
                bar.RemoveEvent(marker);
                undo.Add(() => bar.AddEvent(marker));
                redo.Add(() => bar.RemoveEvent(marker));
            }
            if (!KeySpans.StandsThroughout(composition, channel, from, end, signature))
                WriteKeyMarker(composition, channel, from, signature, undo, redo);
            foreach (var (at, key) in after)
                if (!Equals(KeySpans.KeyAt(composition, channel, at), key))
                    WriteKeyMarker(composition, channel, at, key, undo, redo);
            return true;
        }

        private static void WriteKeyMarker(Composition composition, int channel, ulong at, IdiomSignature signature,
            List<Action> undo, List<Action> redo)
        {
            var measure = composition.Measures.Last(m => m.StartTime <= at);
            WriteMarker<ZyKeySignature>(
                composition, channel, measure, at - measure.StartTime,
                existing => existing.Signature.Equals(signature),
                existing =>
                {
                    var old = existing.Signature;
                    undo.Add(() => existing.Signature = old);
                    redo.Add(() => existing.Signature = signature);
                    existing.Signature = signature;
                },
                () => new ZyKeySignature(signature),
                undo, redo);
        }

        private static void Run(Composition composition, List<Action> steps, Action? afterUndoRedo)
        {
            try { if (!EditHistory.IsCurrentDocument(composition)) return; } catch { }
            foreach (var step in steps) step();
            composition.NoteMarkersChanged();
            afterUndoRedo?.Invoke();
        }

        /// <summary>The authored marker of kind <typeparamref name="T"/> on the channel at exactly that point of the measure, or null.</summary>
        private static T? MarkerAt<T>(Measure measure, int channelIndex, ulong offset) where T : ChronLine
            => measure.GetChannelBar(channelIndex)?.Events.OfType<T>()
                .Where(m => m.StartTime == offset && m.Origin == ChronOrigin.Authored)
                .OrderBy(m => m.AbsoluteStartTime)
                .FirstOrDefault();

        /// <summary>
        /// Changes the authored marker of kind <typeparamref name="T"/> standing at
        /// <paramref name="offset"/> in the measure on the channel, or places one there. False
        /// when the value already stood or the channel has no bar in the measure.
        /// </summary>
        private static bool WriteMarker<T>(
            Composition composition, int channelIndex, Measure measure, ulong offset,
            Func<T, bool> alreadyHolds, Action<T> changeInPlace, Func<T> create,
            List<Action> undo, List<Action> redo) where T : ChronLine
        {
            var bar = measure.GetChannelBar(channelIndex);
            if (bar == null) return false;

            var existing = MarkerAt<T>(measure, channelIndex, offset);
            if (existing != null)
            {
                if (alreadyHolds(existing)) return false;
                changeInPlace(existing);
                return true;
            }

            ulong at = measure.StartTime + offset;
            var marker = create();
            var placed = MarkerPlacement.PlaceMarker(composition.Measures, at, marker, channelIndex);
            if (placed == null) return false;
            undo.Add(() => bar.RemoveEvent(marker));
            redo.Add(() => MarkerPlacement.PlaceMarker(composition.Measures, at, marker, channelIndex));
            return true;
        }
    }
}
