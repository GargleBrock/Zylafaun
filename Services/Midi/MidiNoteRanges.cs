using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Zylafaun.Services.Midi
{
    /// <summary>The notes an instrument has, from its lowest MIDI note to its highest, both included.</summary>
    public readonly record struct MidiNoteRange(int Lowest, int Highest)
    {
        /// <summary>True when the instrument has the note <paramref name="pitch"/>.</summary>
        public bool Holds(int pitch) => pitch >= Lowest && pitch <= Highest;

        /// <summary>A range written with its two notes in either order, held within 0 to 127.</summary>
        public static MidiNoteRange Between(int one, int other)
            => new(Math.Clamp(Math.Min(one, other), 0, 127), Math.Clamp(Math.Max(one, other), 0, 127));
    }

    /// <summary>
    /// The note range of the instrument that listens on each MIDI number, 1 to 48 (D281
    /// twelfth amendment, his order 2026-12-20: "When a voice moves outside its range it goes
    /// silent. What should happen is those notes are passed the choir that can handle those
    /// notes"). A number with no range here is taken to have every note.
    ///
    /// <para>The range belongs to the instrument outside the program and not to a piece, so it
    /// is kept on this computer. It names no instrument. It is not the range of a staff
    /// (<see cref="Models.ChannelResource"/>), which says what is written for a voice.</para>
    ///
    /// <para>Kept in a file of its own beside settings.json: an older build of the program
    /// writes settings.json whole, without the entries it does not know, and several builds
    /// run on this computer at once.</para>
    /// </summary>
    public sealed class MidiNoteRanges
    {
        private readonly SortedDictionary<int, MidiNoteRange> _byNumber = new();

        /// <summary>The file this computer's ranges are kept in.</summary>
        public static string DefaultPath => PathBeside(new Settings.SharedSettingsStore().SettingsPath);

        /// <summary>The file of ranges that stands beside the settings file <paramref name="settingsPath"/>.</summary>
        public static string PathBeside(string settingsPath)
            => Path.Combine(Path.GetDirectoryName(settingsPath) ?? ".", "midi-note-ranges.json");

        /// <summary>The ranges set, by MIDI number, in ascending order.</summary>
        public IReadOnlyDictionary<int, MidiNoteRange> ByNumber => _byNumber;

        /// <summary>The range of MIDI number <paramref name="number"/> (1 to 48), or null when none is set.</summary>
        public MidiNoteRange? Of(int number) => _byNumber.TryGetValue(number, out var range) ? range : null;

        /// <summary>
        /// Sets the range of a MIDI number, or takes it away with null. A number outside 1 to
        /// 48 changes nothing.
        /// </summary>
        public void Set(int number, MidiNoteRange? range)
        {
            if (number is < StaffMidiNumbers.Lowest or > StaffMidiNumbers.Highest) return;
            if (range is { } r) _byNumber[number] = MidiNoteRange.Between(r.Lowest, r.Highest);
            else _byNumber.Remove(number);
        }

        // One entry of the file.
        private sealed record SavedRange(int MidiNumber, int LowestNote, int HighestNote);

        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        /// <summary>The ranges saved at <paramref name="path"/>; none when there is no file or it cannot be read.</summary>
        public static MidiNoteRanges Load(string? path = null)
        {
            var ranges = new MidiNoteRanges();
            try
            {
                path ??= DefaultPath;
                if (!File.Exists(path)) return ranges;
                foreach (var saved in JsonSerializer.Deserialize<List<SavedRange>>(File.ReadAllText(path)) ?? new())
                    ranges.Set(saved.MidiNumber, new MidiNoteRange(saved.LowestNote, saved.HighestNote));
            }
            catch (Exception ex)
            {
                Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "MidiOut", $"The note ranges could not be read from {path}: {ex.Message}");
            }
            return ranges;
        }

        /// <summary>Saves the ranges at <paramref name="path"/>.</summary>
        public void Save(string? path = null)
        {
            path ??= DefaultPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
            File.WriteAllText(path, JsonSerializer.Serialize(
                _byNumber.Select(e => new SavedRange(e.Key, e.Value.Lowest, e.Value.Highest)).ToList(), JsonOptions));
        }
    }
}
