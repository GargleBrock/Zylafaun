using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Zylafaun.Models;

namespace Zylafaun.Services.Midi
{
    /// <summary>
    /// How the instrument that listens on one MIDI number is played (D281 fifteenth and
    /// sixteenth amendments). Either part may be left unset, with null.
    /// </summary>
    /// <param name="Aftertouch">The message it takes aftertouch as, and the highest mod wheel value.</param>
    /// <param name="ModWheelPosition">Where its mod wheel stands, 0 to 127, while neither a mod
    /// wheel lane nor the notes move it.</param>
    public sealed record MidiInstrumentSetting(ChannelAftertouch? Aftertouch = null, int? ModWheelPosition = null)
    {
        /// <summary>Nothing set.</summary>
        public static readonly MidiInstrumentSetting None = new();

        /// <summary>Where the mod wheel stands, 0 to 127, or null when it is left alone.</summary>
        public int? ModWheelPosition { get; init; } =
            ModWheelPosition is { } position ? Math.Clamp(position, 0, ChannelAftertouch.ModWheelMaximum) : null;
    }

    /// <summary>
    /// How the instrument that listens on each MIDI number, 1 to 48, is played: the message it
    /// takes its aftertouch as and the highest mod wheel value (D281 fifteenth amendment, his
    /// order 2026-12-25: "remember the choir's aftertouch settings for every piece"), and where
    /// its mod wheel stands (sixteenth amendment, the same day: "remember a mod wheel position
    /// for each section"). A number with nothing set takes key pressure,
    /// <see cref="ChannelAftertouch.Default"/>, and its mod wheel is left as it is.
    ///
    /// <para>The settings belong to the instrument outside the program and not to a piece, so
    /// they are kept on this computer, as <see cref="MidiNoteRanges"/> are, and name no
    /// instrument. A voice of any piece has the settings of its MIDI number until something
    /// else is chosen for the voice itself, which is saved with the piece: an aftertouch
    /// message (<see cref="ChannelMetadata.Aftertouch"/>), or a mod wheel lane
    /// (<see cref="ChannelMetadata.ModWheelCurve"/>).</para>
    ///
    /// <para>Kept in a file of its own beside settings.json, because an older build of the
    /// program writes settings.json whole, without the entries it does not know.</para>
    /// </summary>
    public sealed class MidiInstrumentSettings
    {
        private readonly SortedDictionary<int, MidiInstrumentSetting> _byNumber = new();

        /// <summary>The file this computer's settings are kept in.</summary>
        public static string DefaultPath => PathOverride ?? PathBeside(new Settings.SharedSettingsStore().SettingsPath);

        /// <summary>Set by a test run, whose results must not follow the settings of the computer it runs on.</summary>
        internal static string? PathOverride { get; set; }

        /// <summary>The file that stands beside the settings file <paramref name="settingsPath"/>.</summary>
        public static string PathBeside(string settingsPath)
            => Path.Combine(Path.GetDirectoryName(settingsPath) ?? ".", "midi-instrument-settings.json");

        /// <summary>The settings made, by MIDI number, in ascending order.</summary>
        public IReadOnlyDictionary<int, MidiInstrumentSetting> ByNumber => _byNumber;

        /// <summary>The settings of MIDI number <paramref name="number"/> (1 to 48).</summary>
        public MidiInstrumentSetting Of(int number) => _byNumber.GetValueOrDefault(number, MidiInstrumentSetting.None);

        /// <summary>Makes the settings of a MIDI number. A number outside 1 to 48 changes nothing.</summary>
        public void Set(int number, MidiInstrumentSetting setting)
        {
            if (number is < StaffMidiNumbers.Lowest or > StaffMidiNumbers.Highest) return;
            if (setting == MidiInstrumentSetting.None) _byNumber.Remove(number);
            else _byNumber[number] = setting;
        }

        /// <summary>
        /// The setting a voice's aftertouch is sent by: its own, when one was chosen for it in
        /// the piece; otherwise that of the MIDI number it sounds on; otherwise key pressure.
        /// </summary>
        /// <param name="voice">The voice, or null for a channel of an asset, which has no setting of its own.</param>
        /// <param name="soundingChannel">The MIDI number less one, 0 to 47; -1 for a voice with no number.</param>
        public ChannelAftertouch AftertouchInForce(ChannelMetadata? voice, int soundingChannel)
            => voice?.Aftertouch ?? Of(soundingChannel + 1).Aftertouch ?? ChannelAftertouch.Default;

        /// <summary>
        /// Where the mod wheel of <paramref name="soundingChannel"/> is put for a voice with no
        /// mod wheel lane, whose aftertouch is sent by <paramref name="aftertouch"/>; null when
        /// it is left alone: no position is set, or the notes themselves move the wheel.
        /// </summary>
        public int? ModWheelPositionInForce(int soundingChannel, ChannelAftertouch aftertouch)
            => aftertouch.Message == AftertouchMessage.ModWheel ? null : Of(soundingChannel + 1).ModWheelPosition;

        // One entry of the file. The message has the name it has in a saved composition.
        private sealed record SavedSetting(int MidiNumber, string? AftertouchMessage, int? HighestModWheelValue, int? ModWheelPosition);

        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        /// <summary>The settings saved at <paramref name="path"/>; none when there is no file or it cannot be read.</summary>
        public static MidiInstrumentSettings Load(string? path = null)
        {
            var settings = new MidiInstrumentSettings();
            try
            {
                path ??= DefaultPath;
                if (!File.Exists(path)) return settings;
                foreach (var saved in JsonSerializer.Deserialize<List<SavedSetting>>(File.ReadAllText(path)) ?? new())
                    settings.Set(saved.MidiNumber, new MidiInstrumentSetting(
                        ChannelAftertouch.FromSaved(saved.AftertouchMessage, saved.HighestModWheelValue), saved.ModWheelPosition));
            }
            catch (Exception ex)
            {
                Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "MidiOut", $"The settings of the MIDI instruments could not be read from {path}: {ex.Message}");
            }
            return settings;
        }

        /// <summary>Saves the settings at <paramref name="path"/>.</summary>
        public void Save(string? path = null)
        {
            path ??= DefaultPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
            File.WriteAllText(path, JsonSerializer.Serialize(
                _byNumber.Select(e => new SavedSetting(
                    e.Key,
                    e.Value.Aftertouch is { } aftertouch ? ChannelAftertouch.SavedNameOf(aftertouch.Message) : null,
                    e.Value.Aftertouch?.HighestModWheelValue,
                    e.Value.ModWheelPosition)).ToList(), JsonOptions));
        }
    }
}
