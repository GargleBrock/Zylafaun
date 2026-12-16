using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using NFluidsynth;
using Zylafaun.Services;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Tuning;

namespace ScalaTuningAudition
{
    /// <summary>
    /// Reads a Scala scale file, hands the resulting tuning to FluidSynth, and then
    /// checks in two independent ways that FluidSynth is really sounding it: it reads
    /// the tuning back out of the synth, and it renders each note to audio and
    /// measures the pitch that actually came out.
    ///
    /// <para>Run with no arguments for a self-contained check on a built-in
    /// quarter-comma meantone scale.</para>
    ///
    /// <code>
    ///   ScalaTuningAudition [--scl PATH] [--kbm PATH] [--soundfont PATH]
    ///                       [--program N] [--keys 60,62,64] [--note-ms N]
    ///                       [--tolerance-cents N] [--silent]
    /// </code>
    /// </summary>
    internal static class Program
    {
        private const int SampleRate = 44100;
        private const int MeasurementVelocity = 100;

        private static int Main(string[] args)
        {
            try
            {
                var options = AuditionOptions.Parse(args);
                if (options is null)
                    return 2;

                return Run(options) ? 0 : 1;
            }
            catch (ScalaFormatException ex)
            {
                Console.Error.WriteLine($"That Scala file could not be read: {ex.Message}");
                return 2;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"{ex.GetType().Name}: {ex.Message}");
                return 2;
            }
        }

        private static bool Run(AuditionOptions options)
        {
            var table = BuildTable(options);

            Console.WriteLine($"Tuning : {table.Name}");
            Console.WriteLine($"Scale  : {options.ScaleDescription}");
            Console.WriteLine($"Mapping: {options.MappingDescription}");
            Console.WriteLine();
            PrintTable(table, options.Keys);

            var soundfont = options.SoundfontPath ?? FindSoundfont();
            if (soundfont is null)
            {
                Console.Error.WriteLine("No soundfont found. Pass one with --soundfont, or put an .sf2 in a SoundFonts folder.");
                return false;
            }
            Console.WriteLine();
            Console.WriteLine($"Soundfont: {soundfont}");

            // Creating the app's player is also what loads the native FluidSynth
            // library into this process, which the measurement synth below then finds
            // already loaded. It is the same path the app itself takes.
            using var player = new SoundfontPlayer();
            if (!player.Initialize(soundfont))
            {
                Console.Error.WriteLine("FluidSynth would not initialize. The native library is probably missing from this tool's output folder.");
                return false;
            }
            player.SetProgram(0, options.Program);

            var measurementPassed = MeasureEveryKey(table, soundfont, options);

            if (!options.Silent)
            {
                Console.WriteLine();
                Console.WriteLine("Playing the scale through the app's player, tuning applied...");
                PlayAudibly(player, table, options);
            }

            Console.WriteLine();
            Console.WriteLine(measurementPassed
                ? "PASS — every measured pitch matched the tuning."
                : "FAIL — at least one key did not sound the pitch the tuning gives it.");
            return measurementPassed;
        }

        private static TuningTable BuildTable(AuditionOptions options)
        {
            if (options.ScalePath is not null)
            {
                var scale = ScalaScale.Load(options.ScalePath);
                var mapping = options.MappingPath is null
                    ? ScalaKeyboardMapping.Linear()
                    : ScalaKeyboardMapping.Load(options.MappingPath);

                options.ScaleDescription = scale.ToString();
                options.MappingDescription = mapping.ToString();
                return ScalaTuningBuilder.Build(scale, mapping);
            }

            var builtIn = ScalaScale.ParseText(BuiltInMeantone);
            options.ScaleDescription = builtIn.ToString() + "  (built in; pass --scl for a file)";
            options.MappingDescription = ScalaKeyboardMapping.Linear().ToString();
            return ScalaTuningBuilder.Build(builtIn);
        }

        private static void PrintTable(TuningTable table, IReadOnlyList<int> keys)
        {
            Console.WriteLine("  key   cents from key 0        Hz     vs equal temperament");
            Console.WriteLine("  ---   ----------------   -------     ---------------------");
            foreach (var key in keys)
            {
                if (!table.IsMapped(key))
                {
                    Console.WriteLine($"  {key,3}   {"(silent)",16}");
                    continue;
                }

                var cents = table.CentsFor(key);
                var deviation = cents - key * 100.0;
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "  {0,3}   {1,16:0.000}   {2,7:0.000}     {3,9} vs equal temperament",
                    key, cents, table.FrequencyHz(key), Cents(deviation)));
            }
        }

        /// <summary>
        /// Applies the tuning to a synth of this tool's own, reads it back, then
        /// renders each key and measures the pitch that came out.
        /// </summary>
        private static bool MeasureEveryKey(TuningTable table, string soundfontPath, AuditionOptions options)
        {
            using var settings = new NFluidsynth.Settings();
            settings["synth.sample-rate"].DoubleValue = SampleRate;
            settings["synth.gain"].DoubleValue = 0.5;
            settings["synth.polyphony"].IntValue = 64;

            using var synth = new Synth(settings);
            synth.LoadSoundFont(soundfontPath, true);
            for (int channel = 0; channel < 16; channel++)
                synth.CC(channel, 7, 127);
            synth.ProgramChange(0, options.Program);

            // Reverb and chorus smear the measurement without changing the pitch under
            // test, so they are off for this pass only.
            TryQuietly(() => synth.SetReverbOn(false));
            TryQuietly(() => synth.SetChorusOn(false));

            var controller = new FluidSynthTuningController(synth, new object());

            // Measure every key untuned first. A sampled instrument can sit a fixed
            // distance off concert pitch — the soundfont's own tuning generators do
            // that deliberately — and that offset would otherwise be read as an error
            // in the Scala tuning. Comparing each tuned key against its own untuned
            // self isolates what the tuning did and nothing else.
            controller.Clear();
            var everyKeySounds = TuningTable.EqualTemperament();
            var baseline = new Dictionary<int, double?>();
            foreach (var key in options.Keys)
                baseline[key] = PitchMeasurement.FundamentalHz(Render(synth, everyKeySounds, key, options.MeasureSeconds), SampleRate);

            ReportSoundfontOffset(baseline);

            controller.Apply(table);

            Console.WriteLine();
            if (!ReadBackMatches(synth, table))
                return false;

            Console.WriteLine();
            Console.WriteLine($"Rendering each key and measuring what came out (tolerance {options.ToleranceCents:0.##} cents):");
            Console.WriteLine("  key      expected Hz     measured Hz   moved by   should move       error");
            Console.WriteLine("  ---   --------------   -------------   --------   -----------   ---------");

            var allMatched = true;
            foreach (var key in options.Keys)
            {
                if (!table.IsMapped(key))
                {
                    // The mapping marks this key silent. Render it exactly as the app
                    // would — SoundfontPlayer.NoteOn declines such a key — and confirm
                    // nothing came out. Sending NoteOn straight at the synth instead
                    // WOULD sound it, at its equal-tempered pitch, because FluidSynth's
                    // tuning array cannot express silence; that is the limitation this
                    // check exists to keep honest.
                    var silence = Render(synth, table, key, 0.6);
                    var heard = PitchMeasurement.FundamentalHz(silence, SampleRate);
                    var silent = heard is null;
                    Console.WriteLine($"  {key,3}   {"(silent)",14}   {(silent ? "silent" : $"{heard:0.000} SOUNDED"),13}   {(silent ? "ok" : "FAIL"),41}");
                    allMatched &= silent;
                    continue;
                }

                var expected = table.FrequencyHz(key);
                var measured = PitchMeasurement.FundamentalHz(Render(synth, table, key, options.MeasureSeconds), SampleRate);

                if (measured is null || baseline[key] is null)
                {
                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                        "  {0,3}   {1,14:0.000}   {2,13}   {3,41}", key, expected, "no pitch", "FAIL"));
                    allMatched = false;
                    continue;
                }

                var movedBy = PitchMeasurement.CentsBetween(baseline[key]!.Value, measured.Value);
                var shouldMove = table.CentsFor(key) - key * 100.0;
                var errorCents = movedBy - shouldMove;
                var ok = Math.Abs(errorCents) <= options.ToleranceCents;
                allMatched &= ok;

                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "  {0,3}   {1,14:0.000}   {2,13:0.000}   {3,8}   {4,11}   {5,8} {6}",
                    key, expected, measured.Value,
                    Cents(movedBy), Cents(shouldMove), Cents(errorCents),
                    ok ? " " : "FAIL"));
            }

            allMatched &= HeldNoteFollowsATuningChange(synth, controller, table, baseline, options);
            return allMatched;
        }

        /// <summary>
        /// Starts a note under equal temperament, changes the tuning while it is still
        /// sounding, and measures the rest of that same note. A tuning change that
        /// takes effect only on the next note would pass every other check in this
        /// tool and still fail here.
        /// </summary>
        private static bool HeldNoteFollowsATuningChange(
            Synth synth,
            FluidSynthTuningController controller,
            TuningTable table,
            Dictionary<int, double?> baseline,
            AuditionOptions options)
        {
            // A key the tuning actually moves, or the check proves nothing. The first
            // key is often the one the tuning anchors on and so does not move at all,
            // which is why this looks past it rather than giving up at it.
            var key = options.Keys.FirstOrDefault(
                k => table.IsMapped(k)
                     && baseline.TryGetValue(k, out var b) && b is not null
                     && Math.Abs(table.CentsFor(k) - k * 100.0) >= 2.0,
                -1);

            Console.WriteLine();
            if (key < 0)
            {
                Console.WriteLine("Held-note retune: skipped — none of the keys checked is both measurable and moved by this tuning.");
                return true;
            }

            var shouldMove = table.CentsFor(key) - key * 100.0;

            controller.Clear();

            var left = new float[512];
            var right = new float[512];
            synth.NoteOn(0, key, MeasurementVelocity);

            // Let the note settle at its untuned pitch first.
            for (int i = 0; i < (int)(SampleRate * 0.5) / 512; i++)
                synth.WriteSampleFloat(512, left, 0, 1, right, 0, 1);

            controller.Apply(table);

            // Everything measured from here on belongs to the same, still-sounding note.
            var total = (int)(SampleRate * options.MeasureSeconds);
            var mono = new float[total];
            var written = 0;
            while (written < total)
            {
                var count = Math.Min(512, total - written);
                synth.WriteSampleFloat(count, left, 0, 1, right, 0, 1);
                for (int i = 0; i < count; i++)
                    mono[written + i] = 0.5f * (left[i] + right[i]);
                written += count;
            }
            synth.NoteOff(0, key);
            for (int i = 0; i < 120; i++)
                synth.WriteSampleFloat(512, left, 0, 1, right, 0, 1);

            var measured = PitchMeasurement.FundamentalHz(mono, SampleRate, skipSeconds: 0.20);
            if (measured is null)
            {
                Console.WriteLine($"Held-note retune: FAIL — no pitch could be measured from key {key}.");
                return false;
            }

            var movedBy = PitchMeasurement.CentsBetween(baseline[key]!.Value, measured.Value);
            var errorCents = movedBy - shouldMove;
            var ok = Math.Abs(errorCents) <= options.ToleranceCents;

            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "Held-note retune: key {0} was sounding when the tuning changed; it moved {1}, should have moved {2} — {3}",
                key, Cents(movedBy), Cents(shouldMove), ok ? "ok" : "FAIL"));
            return ok;
        }

        /// <summary>
        /// How far the soundfont sits from concert pitch with no tuning applied. This
        /// is the instrument's own business, not the Scala tuning's, so it is reported
        /// and then taken out of the comparison rather than counted as an error.
        /// </summary>
        private static void ReportSoundfontOffset(Dictionary<int, double?> baseline)
        {
            var offsets = baseline
                .Where(entry => entry.Value is not null)
                .Select(entry => PitchMeasurement.CentsBetween(
                    TuningTable.EqualTemperament().FrequencyHz(entry.Key), entry.Value!.Value))
                .ToList();

            if (offsets.Count == 0)
            {
                Console.WriteLine("Untuned baseline: no pitch could be measured from this soundfont.");
                return;
            }

            var average = offsets.Average();
            var spread = offsets.Max() - offsets.Min();
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "Untuned baseline: this soundfont sounds {0:+0.00;-0.00} cents from concert pitch (spread {1:0.00} cents across the keys measured).",
                average, spread));
        }

        /// <summary>
        /// Reads the tuning back out of the synth. This catches the failure the audio
        /// measurement cannot tell apart from a bad soundfont: the 128 pitches never
        /// arriving, or arriving shifted by one slot.
        /// </summary>
        private static bool ReadBackMatches(Synth synth, TuningTable table)
        {
            double[] stored;
            string storedName;
            try
            {
                stored = synth.TuningDump(FluidSynthTuningController.TuningBank, FluidSynthTuningController.TuningProgram, out storedName);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Could not read the tuning back out of the synth: {ex.Message}");
                return false;
            }

            if (stored is null || stored.Length != TuningTable.KeyCount)
            {
                Console.WriteLine($"The synth returned {stored?.Length ?? 0} pitches; 128 were expected.");
                return false;
            }

            var worst = 0.0;
            var worstKey = -1;
            for (int key = 0; key < TuningTable.KeyCount; key++)
            {
                var difference = Math.Abs(stored[key] - table.CentsFor(key));
                if (difference > worst)
                {
                    worst = difference;
                    worstKey = key;
                }
            }

            if (worst > 0.001)
            {
                Console.WriteLine($"Read back from the synth: MISMATCH — key {worstKey} is off by {worst:0.####} cents.");
                return false;
            }

            Console.WriteLine($"Read back from the synth: all 128 pitches match (slot named \"{storedName}\").");
            return true;
        }

        /// <summary>
        /// Renders one key to audio, following the same rule the app's player does: a
        /// key the tuning leaves unmapped is never started, so it renders as silence.
        /// </summary>
        private static float[] Render(Synth synth, TuningTable table, int key, double seconds)
        {
            var total = (int)(SampleRate * seconds);
            var mono = new float[total];
            var left = new float[512];
            var right = new float[512];

            var sounds = table.IsMapped(key);
            if (sounds)
                synth.NoteOn(0, key, MeasurementVelocity);

            var written = 0;
            while (written < total)
            {
                var count = Math.Min(512, total - written);
                synth.WriteSampleFloat(count, left, 0, 1, right, 0, 1);
                for (int i = 0; i < count; i++)
                    mono[written + i] = 0.5f * (left[i] + right[i]);
                written += count;
            }

            if (sounds)
                synth.NoteOff(0, key);

            // Let the release finish so the next key starts from silence.
            for (int i = 0; i < 120; i++)
                synth.WriteSampleFloat(512, left, 0, 1, right, 0, 1);

            return mono;
        }

        /// <summary>
        /// A cents figure with an explicit sign, e.g. "+10.26c" or "-0.00c". The sign
        /// is written here rather than left to a two-section number format: a value a
        /// hair below zero came out of that as "-+0.00c", the minus from the value and
        /// the plus from the format, and a reader cannot tell what that means.
        /// </summary>
        private static string Cents(double value)
        {
            var sign = value < 0 ? "-" : "+";
            return sign + Math.Abs(value).ToString("0.00", CultureInfo.InvariantCulture) + "c";
        }

        private static void PlayAudibly(SoundfontPlayer player, TuningTable table, AuditionOptions options)
        {
            player.ApplyTuning(table);
            player.Start();

            foreach (var key in options.Keys)
            {
                player.NoteOn(0, key, 96);
                Thread.Sleep(options.NoteMs);
                player.NoteOff(0, key);
                Thread.Sleep(40);
            }

            // The same passage untuned, for comparison by ear.
            Thread.Sleep(500);
            Console.WriteLine("...and the same keys at standard equal temperament, for comparison:");
            player.ClearTuning();
            foreach (var key in options.Keys)
            {
                player.NoteOn(0, key, 96);
                Thread.Sleep(options.NoteMs);
                player.NoteOff(0, key);
                Thread.Sleep(40);
            }

            Thread.Sleep(600);
            player.Stop();
        }

        private static string? FindSoundfont()
        {
            var cursor = new DirectoryInfo(AppContext.BaseDirectory);
            for (int i = 0; i < 8 && cursor is not null; i++)
            {
                var folder = Path.Combine(cursor.FullName, "SoundFonts");
                if (Directory.Exists(folder))
                {
                    var found = Directory.EnumerateFiles(folder, "*.sf2", SearchOption.TopDirectoryOnly).FirstOrDefault();
                    if (found is not null)
                        return found;
                }
                cursor = cursor.Parent;
            }
            return null;
        }

        private static void TryQuietly(Action action)
        {
            try { action(); } catch { /* an optional convenience; never worth failing the run */ }
        }

        private const string BuiltInMeantone = """
            1/4-comma meantone (Pietro Aaron, 1523)
            12
            76.04900
            193.15686
            310.26471
            386.31371
            503.42157
            579.47057
            696.57843
            772.62742
            889.73529
            1006.84314
            1082.89214
            2/1
            """;
    }

    internal sealed class AuditionOptions
    {
        public string? ScalePath { get; private set; }
        public string? MappingPath { get; private set; }
        public string? SoundfontPath { get; private set; }
        public int Program { get; private set; }
        public int NoteMs { get; private set; } = 700;
        public double ToleranceCents { get; private set; } = 5.0;
        public double MeasureSeconds { get; private set; } = 1.4;
        public bool Silent { get; private set; }
        public IReadOnlyList<int> Keys { get; private set; } = Enumerable.Range(60, 13).ToList();

        public string ScaleDescription { get; set; } = string.Empty;
        public string MappingDescription { get; set; } = string.Empty;

        public static AuditionOptions? Parse(string[] args)
        {
            var options = new AuditionOptions();

            for (int i = 0; i < args.Length; i++)
            {
                var argument = args[i];
                string Next(string name)
                {
                    if (i + 1 >= args.Length)
                        throw new ArgumentException($"{name} needs a value.");
                    return args[++i];
                }

                switch (argument)
                {
                    case "--scl": options.ScalePath = Next(argument); break;
                    case "--kbm": options.MappingPath = Next(argument); break;
                    case "--soundfont": options.SoundfontPath = Next(argument); break;
                    case "--program": options.Program = int.Parse(Next(argument), CultureInfo.InvariantCulture); break;
                    case "--note-ms": options.NoteMs = int.Parse(Next(argument), CultureInfo.InvariantCulture); break;
                    case "--tolerance-cents": options.ToleranceCents = double.Parse(Next(argument), CultureInfo.InvariantCulture); break;
                    case "--measure-seconds": options.MeasureSeconds = double.Parse(Next(argument), CultureInfo.InvariantCulture); break;
                    case "--silent": options.Silent = true; break;
                    case "--keys":
                        options.Keys = Next(argument)
                            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(k => int.Parse(k, CultureInfo.InvariantCulture))
                            .ToList();
                        break;
                    case "--help":
                    case "-h":
                        PrintUsage();
                        return null;
                    default:
                        Console.Error.WriteLine($"Unrecognised argument: {argument}");
                        PrintUsage();
                        return null;
                }
            }

            return options;
        }

        private static void PrintUsage()
        {
            Console.WriteLine("""
                ScalaTuningAudition — read a Scala tuning, hand it to FluidSynth, check it sounds.

                  --scl PATH               Scala scale file. Omit for a built-in meantone scale.
                  --kbm PATH               Scala keyboard mapping file. Omit for the linear mapping.
                  --soundfont PATH         .sf2 to play. Omit to find one in a SoundFonts folder.
                  --program N              Instrument program number (default 0).
                  --keys 60,62,64          Keys to check (default 60 through 72).
                  --note-ms N              Length of each audible note (default 700).
                  --measure-seconds N      Audio rendered per key for measurement (default 1.4).
                  --tolerance-cents N      How far a measured pitch may stray (default 5).
                  --silent                 Measure only; play nothing.
                """);
        }
    }
}
