using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Zylafaun.Services.Settings;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// One sounding stop: a soundfont file, the name shown for it, and how loud it
    /// is in the mix relative to the reference stop.
    ///
    /// <para><see cref="Level"/> is a plain multiplier applied to that stop's audio
    /// before the stops are added together. 1.0 is the soundfont's own natural
    /// level; 0.0 is silence. The reference stop (the 8' Diapason) is always 1.0
    /// and has no control — everything else is balanced against it, which is the
    /// user's ruling of 2026-08-10.</para>
    /// </summary>
    public sealed record SoundfontStop(string Name, string Path, double Level)
    {
        public static SoundfontStop Reference(string name, string path) => new(name, path, 1.0);
    }

    /// <summary>
    /// The set of stops that sound TOGETHER on one player. Every note is sent to
    /// every stop in the set; each stop renders on its own synthesizer and the
    /// results are added with each stop's <see cref="SoundfontStop.Level"/>
    /// applied.
    ///
    /// <para>One synthesizer per stop, rather than one synthesizer playing several
    /// soundfonts, is deliberate. A FluidSynth synthesizer sounds ONE preset per
    /// MIDI channel, so making three stops sound at once on a single synthesizer
    /// would mean sending every note on three MIDI channels. The composition's own
    /// channels already occupy the 16 available, so that route would have taken
    /// channels away from the composition. Giving each stop its own synthesizer
    /// leaves the composition's channel model untouched.</para>
    /// </summary>
    public sealed class SoundfontStopSet
    {
        /// <summary>The file name of the shipped 8' Diapason, the reference stop.</summary>
        public const string Diapason8FileName = "Aeolus Open Diapason 8.sf2";

        /// <summary>The file name of the shipped 4' Diapason.</summary>
        public const string Diapason4FileName = "Aeolus Open Diapason 4.sf2";

        public SoundfontStopSet(IEnumerable<SoundfontStop> stops, double masterLevel = 1.0)
        {
            Stops = (stops ?? Enumerable.Empty<SoundfontStop>())
                .Where(s => s != null && !string.IsNullOrWhiteSpace(s.Path))
                .ToList();
            MasterLevel = ClampLevel(masterLevel);
        }

        public IReadOnlyList<SoundfontStop> Stops { get; }

        /// <summary>
        /// How loud the stops are AFTER being added together — the height of the
        /// whole mix, applied once at the output and governing every stop including
        /// the 8', which has no level of its own.
        ///
        /// <para>This is what keeps dense music from distorting. Each stop is
        /// generated at a level suited to one note, so several notes sounding at
        /// once sum past what the output can carry. The sum is computed in floating
        /// point, where exceeding 1.0 costs nothing and loses nothing — the damage
        /// happens only at the final conversion to the sound card. Scaling here, on
        /// the float mix and before that conversion, therefore removes the
        /// distortion outright rather than merely quietening something already
        /// spoiled.</para>
        /// </summary>
        public double MasterLevel { get; }

        public bool IsEmpty => Stops.Count == 0;

        /// <summary>A set holding one stop at its natural level — what a caller that
        /// names a single soundfont file gets.</summary>
        public static SoundfontStopSet Single(string path)
            => new(new[] { SoundfontStop.Reference(Path.GetFileNameWithoutExtension(path) ?? "SoundFont", path) });

        /// <summary>
        /// True when <paramref name="other"/> names exactly the same files in the
        /// same order. Levels are ignored: a set differing only in levels can be
        /// applied to a running player by changing multipliers, with no reload.
        /// </summary>
        public bool HasSameFilesAs(SoundfontStopSet? other)
        {
            if (other == null || other.Stops.Count != Stops.Count)
                return false;
            for (int i = 0; i < Stops.Count; i++)
            {
                if (!string.Equals(Stops[i].Path, other.Stops[i].Path, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Builds the stop set the user's settings describe. Stops that are turned
        /// off, and stops whose file cannot be found, are simply left out — a
        /// missing piano soundfont costs the piano, not the whole set.
        ///
        /// <para>The 8' Diapason is the reference stop. Its file is
        /// <see cref="SharedSettings.DefaultSoundfontPath"/> when that is set and
        /// exists, so the existing path box keeps pointing the base stop at any
        /// soundfont; otherwise it is the shipped 8' file found beside the
        /// application.</para>
        /// </summary>
        public static SoundfontStopSet FromSharedSettings(SharedSettings settings)
        {
            if (settings == null) return new SoundfontStopSet(Array.Empty<SoundfontStop>());

            var stops = new List<SoundfontStop>();

            if (settings.Diapason8Enabled)
            {
                var path = !string.IsNullOrWhiteSpace(settings.DefaultSoundfontPath)
                           && File.Exists(settings.DefaultSoundfontPath)
                    ? settings.DefaultSoundfontPath!
                    : SoundfontLocator.FindByFileName(Diapason8FileName);
                if (!string.IsNullOrWhiteSpace(path))
                    stops.Add(SoundfontStop.Reference("Diapason 8'", path!));
            }

            if (settings.Diapason4Enabled)
            {
                var path = SoundfontLocator.FindByFileName(Diapason4FileName);
                if (!string.IsNullOrWhiteSpace(path))
                    stops.Add(new SoundfontStop("Diapason 4'", path!, ClampLevel(settings.Diapason4Level)));
            }

            if (settings.PianoEnabled
                && !string.IsNullOrWhiteSpace(settings.PianoSoundfontPath)
                && File.Exists(settings.PianoSoundfontPath))
            {
                stops.Add(new SoundfontStop("Piano", settings.PianoSoundfontPath!, ClampLevel(settings.PianoLevel)));
            }

            return new SoundfontStopSet(stops, settings.MasterLevel);
        }

        public static double ClampLevel(double level)
            => double.IsNaN(level) ? 1.0 : Math.Clamp(level, 0.0, 1.0);
    }

    /// <summary>
    /// Finds soundfont files in the SoundFonts folders that sit beside the
    /// application or above it. The executable runs from bin\Debug\... during
    /// development, so the search walks up toward the project root as well as
    /// looking next to the exe.
    /// </summary>
    public static class SoundfontLocator
    {
        public static IEnumerable<string> EnumerateSoundfontDirectories()
        {
            var baseDir = AppContext.BaseDirectory;
            yield return Path.Combine(baseDir, "SoundFonts");

            var cursor = new DirectoryInfo(baseDir);
            for (int i = 0; i < 6 && cursor != null; i++)
            {
                yield return Path.Combine(cursor.FullName, "SoundFonts");
                cursor = cursor.Parent;
            }

            yield return Path.Combine(Environment.CurrentDirectory, "SoundFonts");
        }

        /// <summary>Full path of the first readable copy of <paramref name="fileName"/>,
        /// or null when no SoundFonts folder holds it.</summary>
        public static string? FindByFileName(string fileName)
        {
            foreach (var dir in EnumerateSoundfontDirectories())
            {
                try
                {
                    var candidate = Path.Combine(dir, fileName);
                    if (File.Exists(candidate))
                        return Path.GetFullPath(candidate);
                }
                catch
                {
                    // Unreadable directory — keep looking.
                }
            }
            return null;
        }
    }
}
