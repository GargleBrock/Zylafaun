using System;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Rhythms;

namespace Zylafaun.Services.Serialization
{
    /// <summary>
    /// A rhythmic cell as saved text, and back (D252 sixteenth amendment, 2026-12-13):
    /// what an attribute holding a cell carries as its atom's value. Until then nothing
    /// saved a cell — cells are compiled into the program — and the general form an atom
    /// copies an asset in could not be read back for a cell.
    /// <para>
    /// The text says what the cell was MADE from, never what is computed from it: its
    /// name, its authored unit, and either its event lengths counted in that unit, or,
    /// for a cell with a tuplet or a tie, its events as written notes. Reading makes the
    /// cell again through its own two factories (<see cref="RhythmCell.FromUnits"/>,
    /// <see cref="RhythmCell.FromNotes"/>), so every computed property is the factory's.
    /// </para>
    /// </summary>
    internal static class RhythmCellText
    {
        private sealed class CellForm
        {
            public string Name { get; set; } = "";

            /// <summary>The authored unit: 8 = eighths, 16 = sixteenths.</summary>
            public int Unit { get; set; }

            /// <summary>The event lengths in units; null when the cell is given by its notes.</summary>
            public int[]? Lengths { get; set; }

            /// <summary>The events as written; null when the cell is given by its lengths.</summary>
            public NoteForm[]? Notes { get; set; }
        }

        private sealed class NoteForm
        {
            /// <summary>The note value: 4 = quarter, 8 = eighth.</summary>
            public int Value { get; set; }

            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
            public int Dots { get; set; }

            /// <summary>For a tuplet member, how many stand in the time of <see cref="InTheTimeOf"/>; absent for a plain note.</summary>
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
            public int Tuplet { get; set; }

            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
            public int InTheTimeOf { get; set; }

            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
            public bool TiedLeft { get; set; }

            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
            public bool TiedRight { get; set; }
        }

        private static readonly JsonSerializerOptions Options = new()
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        /// <summary>The cell as text.</summary>
        public static string Write(RhythmCell cell)
        {
            ArgumentNullException.ThrowIfNull(cell);

            var form = new CellForm { Name = cell.Name, Unit = cell.AuthoredUnitDenominator };
            if (IsGivenByItsLengths(cell))
                form.Lengths = cell.Lengths.ToArray();
            else
                form.Notes = cell.Events.Select(e => ToForm(e.Note)).ToArray();
            return JsonSerializer.Serialize(form, Options);
        }

        /// <summary>The cell a text says, or null when the text is not a cell's.</summary>
        public static RhythmCell? Read(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            try
            {
                var form = JsonSerializer.Deserialize<CellForm>(text, Options);
                if (form is null) return null;
                if (form.Lengths is { Length: > 0 } lengths)
                    return RhythmCell.FromUnits(form.Name, form.Unit, lengths);
                if (form.Notes is { Length: > 0 } notes)
                    return RhythmCell.FromNotes(form.Name, form.Unit, notes.Select(FromForm).ToArray());
                return null;
            }
            catch (Exception ex) when (ex is JsonException or ArgumentException or ArithmeticException)
            {
                return null;
            }
        }

        /// <summary>
        /// Whether the cell's unit-counted lengths say the whole of it: no tuplet, no
        /// tie, and each event exactly its length in authored units.
        /// </summary>
        private static bool IsGivenByItsLengths(RhythmCell cell)
        {
            if (cell.HasTuplet) return false;
            ulong unit = ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)cell.AuthoredUnitDenominator;
            for (int i = 0; i < cell.Events.Length; i++)
            {
                if (cell.Events[i].Note.Tie != TieFlags.None) return false;
                if (cell.Events[i].Chronons != (ulong)cell.Lengths[i] * unit) return false;
            }
            return true;
        }

        private static NoteForm ToForm(ZyNote note)
        {
            var written = note.WrittenValue
                ?? throw new InvalidOperationException("A cell's event has no written note value.");
            bool tuplet = written.TupletDivisor > 1;
            return new NoteForm
            {
                Value = written.BaseNote,
                Dots = written.Dots,
                Tuplet = tuplet ? written.TupletDivisor : 0,
                InTheTimeOf = tuplet ? written.TupletNotes : 0,
                TiedLeft = note.TiedLeft,
                TiedRight = note.TiedRight,
            };
        }

        private static Duration FromForm(NoteForm form)
        {
            var written = form.Tuplet > 1
                ? new MetricLength(form.Value, form.Dots, form.Tuplet, form.InTheTimeOf)
                : new MetricLength(form.Value, form.Dots);
            var tie = (form.TiedLeft ? TieFlags.Left : TieFlags.None)
                    | (form.TiedRight ? TieFlags.Right : TieFlags.None);
            return Duration.FromMetric(written, tie);
        }
    }
}
