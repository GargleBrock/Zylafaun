using System;
using System.Collections.Generic;

namespace Zylafaun.Models
{
    // ─────────────────────────────────────────────────────────────────────────
    // The generic analysis annotation (ruling C90, 2026-09-06): derived analysis
    // facts carried on a note as DISPLAY-SHAPED text — a provenance line naming
    // the battery and run that wrote them, plus an ordered list of label-and-
    // value lines shown verbatim in the Event Data dialog's Analysis section.
    //
    // Distinct from the C50 NoteAnnotationRecord and touching nothing of it:
    // C50 is the write-once decision context of a generator-emitted note; this
    // record is REWRITABLE derived data, recomputable from its source corpus at
    // any time, attached by analysis tools (first writer: the harmonic-cogency
    // excerpt mode). Any battery writes its own labels; the model never grows a
    // per-battery field. Promoting a value to a typed field later, should a
    // consumer need to compute with it, costs one rerun of the writer — never a
    // data loss (the deciding argument of the ruling).
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>One displayed line: a label and its value, both plain text,
    /// shown verbatim (C90).</summary>
    public sealed record AnalysisLine(string Label, string Value);

    /// <summary>The generic analysis annotation of one note (C90): provenance
    /// plus ordered labeled lines. Null on a note = no analysis; the display
    /// renders nothing.</summary>
    public sealed record AnalysisAnnotation(
        string Provenance, IReadOnlyList<AnalysisLine> Lines)
    {
        /// <summary>Value equality including the line list ELEMENT-WISE — the
        /// C50 lesson: the compiler-written record equality compares a list
        /// field by reference, which breaks any comparison of notes carrying
        /// equal annotations built separately.</summary>
        public bool Equals(AnalysisAnnotation? other)
        {
            if (other is null) return false;
            if (ReferenceEquals(this, other)) return true;
            if (Provenance != other.Provenance || Lines.Count != other.Lines.Count)
                return false;
            for (int i = 0; i < Lines.Count; i++)
                if (Lines[i] != other.Lines[i]) return false;
            return true;
        }

        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.Add(Provenance);
            foreach (var line in Lines) hash.Add(line);
            return hash.ToHashCode();
        }
    }
}
