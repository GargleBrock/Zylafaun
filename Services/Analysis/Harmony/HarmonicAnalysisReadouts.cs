#nullable disable

using System;
using System.Collections.Generic;
using System.Text;

namespace Zylafaun.Services.Analysis.Harmony
{
    /// <summary>
    /// The analysis values in their readable text forms — the exact strings the
    /// Harmonic Analyzer Studio's readout rows show. One definition serves both the
    /// studio window and the <see cref="TotalAnalysisRecord"/> (ruling D25), so the
    /// record always matches the display. Every method returns an empty string (or
    /// "none" for Tritones) instead of throwing.
    /// </summary>
    public static class HarmonicAnalysisReadouts
    {
        /// <summary>
        /// A spelled pitch as text: letter + accidental character + octave number,
        /// using the accidental characters b, #, % (double flat), * (double sharp);
        /// a natural note is the plain letter. The octave is the LETTER's octave, so
        /// C♭4 (sounding B3) still reads as octave 4. This replaces the engine's
        /// Letter.MIDI form (A.57) everywhere a note is shown.
        /// </summary>
        public static string SpelledNoteName(Pitch p)
        {
            if (p == null || p.ToneName == ToneName.X) return string.Empty;
            string accidental = p.PitchAccidental switch
            {
                Accidental.Flat => "b",
                Accidental.Sharp => "#",
                Accidental.DoubleFlat => "%",
                Accidental.DoubleSharp => "*",
                _ => string.Empty,
            };
            int semitonesFromLetter = p.PitchAccidental switch
            {
                Accidental.Flat => -1,
                Accidental.Sharp => 1,
                Accidental.DoubleFlat => -2,
                Accidental.DoubleSharp => 2,
                _ => 0,
            };
            int octave = (p.Midi - semitonesFromLetter) / 12 - 1;
            return p.ToneName.ToString() + accidental + octave;
        }

        /// <summary>
        /// The Hindemith (interval-ranking) root as a spelled note name with octave —
        /// the same note the engine's HarmonicRootText names, without the MIDI number.
        /// </summary>
        public static string HindemithRootName(HarmonicAnalyzer an)
        {
            try
            {
                return an.ChordRootSans8veIdxHindemith >= 0
                    ? SpelledNoteName(an.Notes[an.ChordRootSans8veIdxHindemith].m_pitch)
                    : string.Empty;
            }
            catch { return string.Empty; }
        }

        /// <summary>
        /// The stacked-thirds root as a spelled note name with octave: the root cell of
        /// the winning rectified-chord row (the note the "Notes in root position"
        /// arrangement is built on).
        /// </summary>
        public static string ThirdsRootName(HarmonicAnalyzer an)
        {
            try
            {
                return an.RectifiedChordIdx_Stckd3rds >= 0
                    ? SpelledNoteName(an.RectifiedChords[an.RectifiedChordIdx_Stckd3rds, 0])
                    : string.Empty;
            }
            catch { return string.Empty; }
        }

        private static readonly string[] InversionNames =
        {
            "root position", "first inversion", "second inversion", "third inversion",
            "fourth inversion", "fifth inversion", "sixth inversion",
        };

        /// <summary>
        /// The inversion of a chord of three or more pitch classes, read from the selected
        /// root's row: which chord degree the LOWEST sounding note is. The root lowest reads
        /// "root position", the third "first inversion", the fifth "second inversion", the
        /// seventh "third inversion", and so on by degree (his order 2026-12-22: "show the
        /// chord name and inversion name"). Empty for an interval or an octave, and where the
        /// lowest note is a tone the stack could not seat (an added tone).
        /// </summary>
        public static string InversionName(HarmonicAnalyzer an)
        {
            try
            {
                if (an.PCSCardinality < 3 || an.SelectedRootRowIdx < 0 || an.MidiNotes == null || an.MidiNotes.Length == 0)
                    return string.Empty;
                int lowest = an.MidiNotes[0];
                foreach (int m in an.MidiNotes) if (m < lowest) lowest = m;
                int lowestPc = ((lowest % 12) + 12) % 12;
                int row = an.SelectedRootRowIdx, top = an.RectifiedChordMetaData[row].top;
                for (int slot = 0; slot <= top && slot < InversionNames.Length; slot++)
                {
                    ChordPitch cP = an.RectifiedChords[row, slot];
                    if (cP == null || cP.ToneName == ToneName.X || cP.m_isInterpolated) continue;
                    if (((cP.Midi % 12) + 12) % 12 == lowestPc) return InversionNames[slot];
                }
                return string.Empty;
            }
            catch { return string.Empty; }
        }

        /// <summary>Per-note root-assertion rankings: "C4_1.0   E4_3.0   G4_2.0".</summary>
        public static string Rankings(HarmonicAnalyzer an)
        {
            try
            {
                var sb = new StringBuilder();
                for (int i = 0; i < an.Cardinality; i++)
                {
                    if (i > 0) sb.Append("   ");
                    sb.Append(SpelledNoteName(an.Notes[i].m_pitch));
                    sb.Append('_');
                    sb.Append(an.HarmonicRootsRankings[i].ToString("F1"));
                }
                return sb.ToString();
            }
            catch { return string.Empty; }
        }

        /// <summary>The sounding tritone pairs as note names: "(B3, F4)"; "none" when empty.</summary>
        public static string Tritones(HarmonicAnalyzer an)
        {
            try
            {
                // Tritones tuples hold INDICES into the sorted note list, not note values.
                var parts = new List<string>();
                foreach (var t in an.Tritones)
                    if (t != null && t.Item1 != -1)
                        parts.Add($"({SpelledNoteName(an.Notes[t.Item1].m_pitch)}, {SpelledNoteName(an.Notes[t.Item2].m_pitch)})");
                return parts.Count > 0 ? string.Join("  ", parts) : "none";
            }
            catch { return string.Empty; }
        }

        /// <summary>Each candidate root with its stack height: "C_2   E_1   G_0".</summary>
        public static string StackedThirds(HarmonicAnalyzer an)
        {
            try
            {
                var sb = new StringBuilder();
                for (int i = 0; i < an.PCSCardinality; i++)
                {
                    if (i > 0) sb.Append("   ");
                    var cp = an.RectifiedChords[i, 0];
                    sb.Append(cp.ToneName.ToString());
                    sb.Append(MuUtils.AccidentalToCharStr(cp.PitchAccidental));
                    sb.Append('_');
                    sb.Append(an.RectifiedChordMetaData[i].top.ToString());
                }
                return sb.ToString();
            }
            catch { return string.Empty; }
        }
    }
}
