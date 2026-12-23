using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// The end of a composition, settled when it is SAVED (D440 third amendment, his order
    /// 2026-11-05): "The measure where the notes end should be tidied up, although any
    /// complete composition must end at a bar line. Whether or not such trailing bars are
    /// preserved should be a checkbox in settings."
    ///
    /// <para>Two steps, run on the composition in memory just before it is written, so what
    /// the piano roll shows and what the file holds agree:</para>
    /// <list type="number">
    /// <item>THE LAST BAR. The bar in which the last note of the piece ends (on any voice) is
    /// tidied on every metric voice channel that holds a note somewhere in the piece: the time after that voice's own last note in
    /// the bar — artifacts, and time holding nothing — becomes rest, so the bar is complete
    /// to its bar line. Rests already written there stay as written; the time filled
    /// joins the rest just before it, as D440's shortened-note rule extends a rest.</item>
    /// <item>THE BARS AFTER IT. Unless <c>keepTrailingBars</c> is set (the Settings check box
    /// <see cref="Settings.SharedSettings.KeepEmptyBarsAfterLastNoteOnSave"/>), they are
    /// removed — as far back as the last bar holding anything but rests and artifacts (a
    /// marker, a slur, a tempo or key change), which is kept with every bar before it.</item>
    /// </list>
    /// <para>A-metric voices (no bar lines, D112) are not rest-filled. A composition with no
    /// note at all is left alone. Taking its arguments explicitly, it runs with no window
    /// (D78); the piano roll wraps it in an undo step.</para>
    /// </summary>
    public static class CompositionEndTidy
    {
        /// <summary>What a tidy did, for the status line.</summary>
        /// <param name="LastBar">The bar (1-based) where the music ends; 0 when the piece holds no note.</param>
        /// <param name="RestsWritten">Rests added or lengthened in that bar.</param>
        /// <param name="BarsRemoved">Bars removed after it.</param>
        /// <param name="KeptBecause">When bars after the music were kept although removal was
        /// asked: the first bar that held something, and what (e.g. "bar 12 holds a key signature").</param>
        public sealed record Outcome(int LastBar, int RestsWritten, int BarsRemoved, string? KeptBecause)
        {
            public bool ChangedAnything => RestsWritten > 0 || BarsRemoved > 0;

            /// <summary>Set by the piano roll when the tidy was recorded as an undo step.</summary>
            public bool Undoable { get; init; }
        }

        /// <summary>Tidies the end of <paramref name="composition"/> in place. See the class summary.</summary>
        public static Outcome Apply(Composition composition, bool keepTrailingBars)
        {
            if (composition == null) return new Outcome(0, 0, 0, null);
            var measures = composition.Measures.ToList();
            if (measures.Count == 0) return new Outcome(0, 0, 0, null);

            // Where the music ends: the latest end of any sounding event on any voice.
            // The voices that sound anywhere are the ones tidied: a voice channel with no note
            // in the whole piece is not given a lone rest in its last bar.
            ulong musicEnd = 0;
            var soundingChannels = new HashSet<int>();
            foreach (var m in measures)
            {
                foreach (var bar in m.ChannelBars)
                {
                    if (!IsVoiceBar(bar)) continue;
                    foreach (var evt in bar!.Events)
                    {
                        if (!IsSounding(evt)) continue;
                        soundingChannels.Add(bar.ChannelIndex);
                        ulong end = m.StartTime + evt.StartTime + (evt.MetricChronons ?? 0UL);
                        if (end > musicEnd) musicEnd = end;
                    }
                }
            }
            if (musicEnd == 0) return new Outcome(0, 0, 0, null);

            int lastIndex = measures.FindIndex(m => musicEnd > m.StartTime && musicEnd <= m.EndTime);
            if (lastIndex < 0) lastIndex = measures.Count - 1; // music past the last bar line: tidy the last bar
            var lastMeasure = measures[lastIndex];
            var previous = lastIndex > 0 ? measures[lastIndex - 1] : null;

            int restsWritten = 0;
            foreach (var bar in lastMeasure.ChannelBars)
            {
                if (bar is ChannelBar_Voice voiceBar && soundingChannels.Contains(voiceBar.ChannelIndex))
                    restsWritten += TidyVoiceBar(composition, lastMeasure, previous, voiceBar);
            }

            int barsRemoved = 0;
            string? keptBecause = null;
            if (!keepTrailingBars && lastIndex < measures.Count - 1)
            {
                int keepThrough = lastIndex;
                for (int i = measures.Count - 1; i > lastIndex; i--)
                {
                    string? what = ContentIn(measures[i]);
                    if (what == null) continue;
                    keepThrough = i;
                    break;
                }
                if (keepThrough > lastIndex)
                {
                    // Name the FIRST bar after the music that holds something: that is the
                    // one he will look for when the empty bars do not go.
                    for (int i = lastIndex + 1; i <= keepThrough; i++)
                    {
                        string? what = ContentIn(measures[i]);
                        if (what == null) continue;
                        keptBecause = $"bar {measures[i].MeasureNumber} holds {what}";
                        break;
                    }
                }

                if (keepThrough < measures.Count - 1)
                {
                    barsRemoved = measures.Count - 1 - keepThrough;
                    composition.RestoreMeasureList(measures.Take(keepThrough + 1).ToList());
                    ClampPastEnd(measures.Take(keepThrough + 1).ToList());
                }
            }

            return new Outcome(lastMeasure.MeasureNumber, restsWritten, barsRemoved, keptBecause);
        }

        /// <summary>
        /// Fills one voice's time after its last note in the bar with rest, to the bar line.
        /// Returns the number of rests written or lengthened.
        /// </summary>
        private static int TidyVoiceBar(Composition composition, Measure measure, Measure? previous, ChannelBar bar)
        {
            ulong barLength = measure.Duration;
            if (barLength == 0) return 0;

            // The voice's last sound in this bar, in the bar's own time (a note carried in
            // from the bar before counts, though metric notes do not cross bar lines, D143).
            ulong soundEnd = 0;
            foreach (var evt in bar.Events)
            {
                if (!IsSounding(evt)) continue;
                ulong end = evt.StartTime + (evt.MetricChronons ?? 0UL);
                if (end > soundEnd) soundEnd = end;
            }
            if (previous?.GetChannelBar(bar.ChannelIndex) is { } prevBar)
            {
                foreach (var evt in prevBar.Events)
                {
                    if (!IsSounding(evt)) continue;
                    ulong absEnd = previous.StartTime + evt.StartTime + (evt.MetricChronons ?? 0UL);
                    if (absEnd > measure.StartTime)
                        soundEnd = Math.Max(soundEnd, absEnd - measure.StartTime);
                }
            }
            if (soundEnd >= barLength) return 0;

            int written = 0;
            ulong cursor = soundEnd;
            ZyRest? lastRest = null;

            // Lengthens the rest that ends at a, or writes a new one, over [a, b).
            void Fill(ulong a, ulong b)
            {
                if (b <= a) return;
                if (lastRest != null && lastRest.StartTime + (lastRest.MetricChronons ?? 0UL) == a)
                {
                    bar.RemoveEvent(lastRest);
                    lastRest.MetricChronons = (lastRest.MetricChronons ?? 0UL) + (b - a);
                    bar.AddEvent(lastRest);
                }
                else
                {
                    var rest = new ZyRest(a, b - a, bar.ChannelIndex, EventSourceKind.Generated); // D141 seventh amendment: filler, not set by the user
                    rest.MeasureNumber = measure.MeasureNumber;
                    rest.Composition = composition;
                    rest.AbsoluteStartTime = measure.StartTime + a;
                    rest.AlteredByUser = false;
                    bar.AddEvent(rest, composition);
                    lastRest = rest;
                }
                written++;
            }

            var after = bar.Events
                .Where(e => !IsSounding(e) && (e.MetricChronons ?? 0UL) > 0
                            && e.StartTime + (e.MetricChronons ?? 0UL) > soundEnd)
                .OrderBy(e => e.StartTime)
                .ToList();

            foreach (var evt in after)
            {
                ulong start = evt.StartTime;
                ulong end = Math.Min(start + (evt.MetricChronons ?? 0UL), barLength);

                if (start < cursor)
                {
                    // Begins before the voice's last note ends (a polyphonic channel).
                    if (evt is ZyRest straddling) { lastRest = straddling; cursor = Math.Max(cursor, end); }
                    else if (evt is ZyArtifact straddlingArtifact)
                    {
                        bar.RemoveEvent(straddlingArtifact);
                        straddlingArtifact.MetricChronons = cursor - start;
                        bar.AddEvent(straddlingArtifact);
                        Fill(cursor, end);
                        cursor = end;
                    }
                    continue;
                }

                if (start > cursor) { Fill(cursor, start); cursor = start; }

                switch (evt)
                {
                    case ZyRest rest:
                        lastRest = rest;
                        cursor = Math.Max(cursor, end);
                        break;
                    case ZyArtifact artifact:
                        bar.RemoveEvent(artifact);
                        Fill(start, end);
                        cursor = Math.Max(cursor, end);
                        break;
                    default:
                        // Anything else with a length (none is expected here) is left as it
                        // stands, and a rest is not carried across it.
                        lastRest = null;
                        cursor = Math.Max(cursor, end);
                        break;
                }
            }

            if (cursor < barLength) Fill(cursor, barLength);
            return written;
        }

        /// <summary>
        /// What a bar after the music holds that keeps it, in a few plain words; null when it
        /// holds nothing but rests and artifacts on its voices and nothing on its other channels.
        /// </summary>
        private static string? ContentIn(Measure measure)
        {
            foreach (var bar in measure.ChannelBars)
            {
                if (bar == null) continue;
                bool voice = IsVoiceBar(bar);
                foreach (var evt in bar.Events)
                {
                    if (voice && evt is ZyRest or ZyArtifact or ZyAMRest or ZyAMArtifact) continue;
                    return Describe(evt);
                }
            }
            return null;
        }

        private static string Describe(ChannelEvent evt) => evt switch
        {
            ZyKeySignature => "a key signature",
            ZyTimeSignature => "a time signature",
            ZyTempoChange => "a tempo change",
            ZyClef => "a clef",
            ZyStyleChange => "a style change",
            ZySlur => "a slur",
            ZyNote or ZyChord or ZyAMNote => "a note",
            _ => $"a {evt.GetType().Name.Replace("Zy", string.Empty).ToLowerInvariant()} event",
        };

        /// <summary>
        /// After bars are removed, a rest or artifact that ran on past the new last bar line
        /// (only an a-metric one can) is cut at it.
        /// </summary>
        private static void ClampPastEnd(IReadOnlyList<Measure> kept)
        {
            if (kept.Count == 0) return;
            ulong pieceEnd = kept[^1].EndTime;
            foreach (var m in kept)
            {
                foreach (var bar in m.ChannelBars)
                {
                    if (bar == null) continue;
                    foreach (var evt in bar.Events.ToList())
                    {
                        if (IsSounding(evt) || evt.MetricChronons is not ulong len || len == 0) continue;
                        ulong absStart = m.StartTime + evt.StartTime;
                        if (absStart + len <= pieceEnd || absStart >= pieceEnd) continue;
                        bar.RemoveEvent(evt);
                        evt.MetricChronons = pieceEnd - absStart;
                        bar.AddEvent(evt);
                    }
                }
            }
        }

        private static bool IsVoiceBar(ChannelBar? bar) => bar is ChannelBar_Voice or ChannelBar_AMetricVoice;

        private static bool IsSounding(ChannelEvent evt) => evt is ZyNote or ZyChord or ZyAMNote;
    }
}
