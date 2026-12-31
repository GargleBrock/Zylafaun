using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Analysis.Harmony;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Composing
{
    /// <summary>One note as the tension is measured: when it sounds, in chronons, and its MIDI number.</summary>
    internal readonly record struct SoundingNote(long Start, long Length, int Pitch);

    /// <summary>
    /// The harmonic tension of a composed piece, shown in the annotation lane (user order 2026-07-27; in the pieces in
    /// Lully's style since ruling D608 eighth amendment): one <see cref="ZyHarmonicTension"/> at every moment a note is
    /// struck, with the total tension of everything that sounds there, struck or held.
    /// </summary>
    internal static class HarmonicTensionTags
    {
        /// <summary>Places the tags in the composition's annotation channel, which is made where it is missing.</summary>
        /// <param name="voices">Each voice's notes, in the order of time.</param>
        /// <param name="analyzer">The analyzer that measures; null for the program's default one.</param>
        /// <param name="logCategory">The category of the line in the Inspector log.</param>
        public static void Place(
            Composition composition, IReadOnlyList<IReadOnlyList<SoundingNote>> voices, ModeContext mode,
            DissonanceProfile? analyzer, string logCategory)
        {
            var onsets = voices.SelectMany(v => v.Select(n => n.Start)).Distinct().OrderBy(t => t).ToList();
            if (onsets.Count == 0) return;

            var oracle = new SonorityTensionOracle(mode, analyzer);
            composition.EnsureAnnotationChannel();
            int placed = 0;
            var next = new int[voices.Count];
            var sounding = new List<int>();
            foreach (long t in onsets)
            {
                sounding.Clear();
                for (int v = 0; v < voices.Count; v++)
                {
                    var notes = voices[v];
                    while (next[v] < notes.Count && notes[next[v]].Start + notes[next[v]].Length <= t) next[v]++;
                    if (next[v] < notes.Count && notes[next[v]].Start <= t) sounding.Add(notes[next[v]].Pitch);
                }
                if (composition.PlaceAnnotation((ulong)t, new ZyHarmonicTension { Tension = oracle.Tension(sounding.ToArray()) }) != null) placed++;
            }
            TraceLogger.LogInspectorEvent(logCategory, $"Harmonic-tension channel: {placed} onsets tagged (analyzer '{oracle.AnalyzerName}').");
        }
    }
}
