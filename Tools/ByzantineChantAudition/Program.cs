using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NFluidsynth;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.ByzantineChant;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Serialization;

namespace ByzantineChantAudition
{
    /// <summary>
    /// Writes listening files of the Byzantine chant generator: for each chosen form of the
    /// formula library one chant, as a sound file (.wav) rendered through FluidSynth IN THE
    /// FORM'S OWN TUNING, and as a composition (.zycomp) holding the same notes on the white
    /// keys with the tuning embedded. A guide (Guide.txt) names what each file holds.
    ///
    /// <para>The composition sounds in the same tuning when the program plays it (D580), and
    /// holds the chant's tree, which the Navigator shows when it is opened (D582), and the chant
    /// itself as an asset saved with its generator (D583).</para>
    ///
    /// <code>
    ///   ByzantineChantAudition --out FOLDER [--seed N] [--phrases N] [--bpm N]
    ///                          [--soundfont PATH] [--forms "profileId;profileId"]
    /// </code>
    /// </summary>
    internal static class Program
    {
        private const int SampleRate = 44100;

        /// <summary>One form a mode, chosen for the first listening set: the sticheraric
        /// document of each mode, read from the final its closing formulas end on.</summary>
        private static readonly string[] DefaultForms =
        {
            "main/Formula1|Pa", "main/Formula2|Di", "main/Formula3|Ga", "main/Formula4|Vou",
            "main/Formula5|Di", "main/Formula6|Pa", "main/Formula7p|Low Zo", "main/Formula8|Ni",
        };

        private static int Main(string[] args)
        {
            try
            {
                string? outFolder = null, soundfont = null, forms = null;
                int seed = 1, phrases = 8, bpm = 100;
                for (int i = 0; i < args.Length; i++)
                {
                    string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value.");
                    switch (args[i])
                    {
                        case "--out": outFolder = Next(); break;
                        case "--seed": seed = int.Parse(Next(), CultureInfo.InvariantCulture); break;
                        case "--phrases": phrases = int.Parse(Next(), CultureInfo.InvariantCulture); break;
                        case "--bpm": bpm = int.Parse(Next(), CultureInfo.InvariantCulture); break;
                        case "--soundfont": soundfont = Next(); break;
                        case "--forms": forms = Next(); break;
                        default: throw new ArgumentException($"Unknown argument {args[i]}.");
                    }
                }
                if (outFolder == null) throw new ArgumentException("--out FOLDER is required.");

                var library = ByzantineFormulaLibraryFolder.TryLoad();
                if (library == null)
                {
                    Console.Error.WriteLine($"The formula library is not in {ByzantineFormulaLibraryFolder.Resolve()}.");
                    return 2;
                }
                soundfont ??= FindSoundfont();
                if (soundfont == null)
                {
                    Console.Error.WriteLine("No soundfont found. Pass one with --soundfont, or put an .sf2 in a SoundFonts folder.");
                    return 2;
                }

                // Creating the app's player loads the native FluidSynth library into this
                // process (the route Tools\ScalaTuningAudition takes).
                using var player = new SoundfontPlayer();
                if (!player.Initialize(soundfont))
                {
                    Console.Error.WriteLine("FluidSynth would not initialize.");
                    return 2;
                }

                Directory.CreateDirectory(outFolder);
                var guide = new StringBuilder();
                guide.AppendLine("Byzantine chant generator: listening files");
                guide.AppendLine($"Written {DateTime.Now:yyyy-MM-dd HH:mm}; seed {seed}; {phrases} phrases a chant; {bpm} beats a minute; soundfont {Path.GetFileName(soundfont)}.");
                guide.AppendLine();
                guide.AppendLine("Each chant is in two files of the same name:");
                guide.AppendLine("  .wav     the sound, in the mode's own tuning (moria).");
                guide.AppendLine("  .zycomp  the same notes as a composition, on the white keys. It plays in the same tuning,");
                guide.AppendLine("           and the Navigator shows its tree: the chant, its phrases, their formulas.");
                guide.AppendLine("           It holds the chant as an asset: in the Assets panel, among the composition's");
                guide.AppendLine("           own Melodies, a double-click opens it in the Byzantine Chant Studio.");
                guide.AppendLine();

                int number = 0;
                var measured = new Dictionary<ByzantineScale, double>();
                foreach (string profileId in (forms ?? string.Join(";", DefaultForms)).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    number++;
                    var form = library.Form(profileId);
                    if (form == null) { Console.Error.WriteLine($"No form {profileId} in the library."); return 2; }
                    var chant = ByzantineChantAssembler.Assemble(form, ByzantineChantPlan.Default(form, phrases), seed);
                    if (!chant.IsBuilt) { Console.Error.WriteLine($"{profileId}: {chant.Failure}"); return 1; }

                    var scale = ByzantineChantSurface.ScaleOf(form);
                    var notes = ByzantineChantSurface.ToNotes(chant);
                    string name = $"{number:00} {ByzantineFormulaLibrary.ModeName(form.Mode)}, {form.Kind.ToString().ToLowerInvariant()}, final {form.FinalName}";

                    WriteWave(Path.Combine(outFolder, name + ".wav"), notes, scale, soundfont, bpm);
                    WriteComposition(Path.Combine(outFolder, name + ".zycomp"), name, chant, notes, scale, bpm);
                    Describe(guide, name, chant, scale, notes, bpm);
                    if (!measured.TryGetValue(scale, out double worst))
                        measured[scale] = worst = MeasureTuning(scale, soundfont);
                    Console.WriteLine($"{name}: {notes.Count} notes, {chant.Phrases.Sum(p => p.Formulas.Length)} formulas; "
                        + $"tuning measured within {worst.ToString("0.0", CultureInfo.InvariantCulture)} cents of the {scale.Name.ToLowerInvariant()} scale.");
                }
                guide.AppendLine("The tunings, as measured from the rendered sound (each white key from Low Di to High Ke,");
                guide.AppendLine("against the same key untuned):");
                foreach (var pair in measured)
                    guide.AppendLine($"  {pair.Key.Name}: every degree within {pair.Value.ToString("0.0", CultureInfo.InvariantCulture)} cents of the scale.");
                File.WriteAllText(Path.Combine(outFolder, "Guide.txt"), guide.ToString());
                // A tuning that did not reach the sound is a failed run, not a listening set.
                return measured.Values.All(w => w <= 3.0) ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"{ex.GetType().Name}: {ex.Message}");
                return 2;
            }
        }

        private static void Describe(StringBuilder guide, string name, ByzantineChant chant, ByzantineScale scale,
            IReadOnlyList<ByzantineSurfaceNote> notes, int bpm)
        {
            var form = chant.Form;
            double beats = notes.Count == 0 ? 0 :
                (double)(notes[^1].StartChronons + notes[^1].LengthChronons) / ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            guide.AppendLine(name);
            guide.AppendLine($"  Book document {form.Document}; scale: {scale.Name.ToLowerInvariant()}, steps {string.Join("-", scale.StepsMoria)} moria from {ByzantineScale.DegreeNames[scale.BaseStepFromNi]}"
                + (ByzantineChantSurface.ScaleIsAssumed(form) ? " (ASSUMED: the library names no scale for this document)" : "") + ".");
            guide.AppendLine($"  {notes.Count} notes, about {System.TimeSpan.FromSeconds(beats * 60.0 / bpm):m\\:ss}. Begins after {NameOf(form, chant.Phrases[0].StartDegree)}.");
            for (int p = 0; p < chant.Phrases.Length; p++)
            {
                var phrase = chant.Phrases[p];
                string close = phrase.Plan.Closure == ByzantineClosure.Final ? "closes the chant on" : "cadences on";
                guide.AppendLine($"  Phrase {p + 1} {close} {NameOf(form, phrase.ExitDegree)}; syllables {phrase.AccentPattern}; formulas: "
                    + string.Join("; ", phrase.Formulas.Select(f =>
                        $"{f.Function.ToString().ToLowerInvariant()} {f.VariantId.Replace("#segment1", "")}" + (f.PrintedLine is { } line ? $" (book page {PageOf(line)})" : ""))));
            }
            guide.AppendLine();
        }

        private static string NameOf(ByzantineModeForm form, int degree) => ByzantineScale.NameOfStep(form.FinalStepFromNi + degree);

        // "PDF:0027:013" is page 27, line 13.
        private static string PageOf(string printedLine)
        {
            var parts = printedLine.Split(':');
            return parts.Length >= 2 && int.TryParse(parts[1], out int page) ? page.ToString() : printedLine;
        }

        private static void WriteComposition(string path, string title, ByzantineChant chant, IReadOnlyList<ByzantineSurfaceNote> notes, ByzantineScale scale, int bpm)
        {
            var events = notes.Select(n => new VoiceEvent((long)n.StartChronons, (long)n.LengthChronons, n.Key)).ToList();
            const string staff = "Chant";
            var voices = new List<(string Name, IReadOnlyList<VoiceEvent> Events)> { (staff, events) };
            var composition = PieceAssembler.AssembleBareVoices(voices, title).Composition;
            composition.Title = title;
            composition.Tempo = bpm;
            composition.Tuning = scale.BuildTuning();
            composition.GenerativeTree = ByzantineChantTree.BuildForComposition(chant, restBeatsBetweenPhrases: 1, title, staff);
            // D583: the chant is an asset, saved with its generator; the composition holds it.
            var draft = ByzantineChantDraft.FromChant(chant);
            draft.BeatsPerMinute = bpm;
            var held = composition.RegisterMelodyAsset(draft.BuildAsset(title, chant.Seed));
            CompositionFileService.Save(composition, path, storeDerivedAnnotations: false, storeGenerativeTree: true);

            // Read the file back: it must open, hold the tuning, and sound every note of
            // the chant (a note that crosses a bar line is stored as tied parts, so the
            // sounding time is compared, not the number of notes).
            var reopened = CompositionFileService.Load(path).Composition;
            if (reopened.Tuning?.ResourceNameId != scale.TuningName)
                throw new InvalidOperationException($"{Path.GetFileName(path)} did not keep its tuning.");
            if (reopened.GenerativeTree?.Children.Single().Children.Count != chant.Phrases.Length)
                throw new InvalidOperationException($"{Path.GetFileName(path)} did not keep its tree.");
            if (!reopened.Resources.TryResolve(held, out var asset) || asset is not Zylafaun.Models.Resources.Melodies.MelodyAsset { HasGenerator: true })
                throw new InvalidOperationException($"{Path.GetFileName(path)} did not keep the chant's generator.");
            ulong written = 0, read = 0;
            foreach (var n in notes) written += n.LengthChronons;
            foreach (var n in reopened.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>()) read += (ulong)(n.MetricChronons ?? 0);
            if (written != read)
                throw new InvalidOperationException($"{Path.GetFileName(path)} holds {read} chronons of notes; the chant has {written}.");
        }

        /// <summary>
        /// Checks that the synth really sounds the scale: renders each white key from Low Di
        /// to High Ke once untuned and once with the tuning applied, measures both pitches,
        /// and compares the difference with what the tuning asks. Returns the largest
        /// departure in cents. (A soundfont can sit a fixed distance off concert pitch, so a
        /// key is compared with its own untuned self; the route of Tools\ScalaTuningAudition.)
        /// </summary>
        private static double MeasureTuning(ByzantineScale scale, string soundfontPath)
        {
            using var settings = new Settings();
            settings["synth.sample-rate"].DoubleValue = SampleRate;
            settings["synth.gain"].DoubleValue = 0.5;
            settings["synth.midi-channels"].IntValue = SynthChannels;
            using var synth = new Synth(settings);
            synth.LoadSoundFont(soundfontPath, true);
            synth.CC(0, 7, 127);
            synth.ProgramChange(0, 0);
            try { synth.SetReverbOn(false); synth.SetChorusOn(false); } catch { /* measured with them on */ }

            var controller = new FluidSynthTuningController(synth, new object());
            var table = scale.BuildTuning().BuildTuningTable();
            var keys = Enumerable.Range(-3, 13).Select(ByzantineScale.KeyOfStep).ToList();

            float[] Render(int key)
            {
                int total = (int)(SampleRate * 0.9);
                var mono = new float[total];
                var l = new float[512];
                var r = new float[512];
                synth.NoteOn(0, key, 100);
                for (int done = 0; done < total;)
                {
                    int count = Math.Min(512, total - done);
                    synth.WriteSampleFloat(count, l, 0, 1, r, 0, 1);
                    for (int i = 0; i < count; i++) mono[done + i] = 0.5f * (l[i] + r[i]);
                    done += count;
                }
                synth.NoteOff(0, key);
                for (int i = 0; i < 120; i++) synth.WriteSampleFloat(512, l, 0, 1, r, 0, 1);
                return mono;
            }

            controller.Clear();
            var untuned = keys.ToDictionary(k => k, k => ScalaTuningAudition.PitchMeasurement.FundamentalHz(Render(k), SampleRate));
            controller.Apply(table);
            double worst = 0;
            foreach (int key in keys)
            {
                var tuned = ScalaTuningAudition.PitchMeasurement.FundamentalHz(Render(key), SampleRate);
                if (untuned[key] is not double before || tuned is not double after)
                    throw new InvalidOperationException($"The pitch of key {key} could not be measured.");
                double asked = table.CentsFor(key) - 100.0 * key;
                double got = ScalaTuningAudition.PitchMeasurement.CentsBetween(before, after);
                worst = Math.Max(worst, Math.Abs(got - asked));
            }
            return worst;
        }

        // Every channel of the app's synthesizer (Midi.MidiChannelRouting.SoundingChannelCount);
        // the tuning controller points all of them at the tuning and fails on a synth with fewer.
        private const int SynthChannels = 48;

        /// <summary>Renders the notes through a synth of this tool's own with the scale's
        /// tuning applied, and writes a 16-bit stereo sound file.</summary>
        private static void WriteWave(string path, IReadOnlyList<ByzantineSurfaceNote> notes, ByzantineScale scale, string soundfontPath, int bpm)
        {
            using var settings = new Settings();
            settings["synth.sample-rate"].DoubleValue = SampleRate;
            settings["synth.gain"].DoubleValue = 0.6;
            settings["synth.midi-channels"].IntValue = SynthChannels;
            using var synth = new Synth(settings);
            synth.LoadSoundFont(soundfontPath, true);
            synth.CC(0, 7, 127);
            synth.ProgramChange(0, 0);

            var table = scale.BuildTuning().BuildTuningTable();
            new FluidSynthTuningController(synth, new object()).Apply(table);

            double secondsPerChronon = 60.0 / bpm / ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            var left = new List<float>();
            var right = new List<float>();
            var bufferLeft = new float[512];
            var bufferRight = new float[512];
            long written = 0;

            void RenderUntil(double seconds)
            {
                long target = (long)Math.Round(seconds * SampleRate);
                while (written < target)
                {
                    int count = (int)Math.Min(512, target - written);
                    synth.WriteSampleFloat(count, bufferLeft, 0, 1, bufferRight, 0, 1);
                    for (int i = 0; i < count; i++) { left.Add(bufferLeft[i]); right.Add(bufferRight[i]); }
                    written += count;
                }
            }

            RenderUntil(0.3);                                   // a short silence before the first note
            const double lead = 0.3;
            foreach (var note in notes)
            {
                double start = lead + note.StartChronons * secondsPerChronon;
                double end = lead + (note.StartChronons + note.LengthChronons) * secondsPerChronon;
                RenderUntil(start);
                if (table.IsMapped(note.Key)) synth.NoteOn(0, note.Key, 90);
                RenderUntil(end - 0.02);                        // a small gap, so repeated notes are heard apart
                synth.NoteOff(0, note.Key);
                RenderUntil(end);
            }
            RenderUntil(written / (double)SampleRate + 2.5);    // the release and the reverberation

            using var stream = File.Create(path);
            using var writer = new BinaryWriter(stream);
            int dataBytes = left.Count * 4;
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + dataBytes);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);                             // PCM
            writer.Write((short)2);                             // two channels
            writer.Write(SampleRate);
            writer.Write(SampleRate * 4);
            writer.Write((short)4);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(dataBytes);
            for (int i = 0; i < left.Count; i++)
            {
                writer.Write((short)Math.Clamp((int)Math.Round(left[i] * 32767.0), short.MinValue, short.MaxValue));
                writer.Write((short)Math.Clamp((int)Math.Round(right[i] * 32767.0), short.MinValue, short.MaxValue));
            }
        }

        private static string? FindSoundfont()
        {
            var cursor = new DirectoryInfo(AppContext.BaseDirectory);
            for (int i = 0; i < 8 && cursor is not null; i++)
            {
                var folder = Path.Combine(cursor.FullName, "SoundFonts");
                if (Directory.Exists(folder))
                {
                    // The eight-foot stop where it is there: it sounds at written pitch.
                    var fonts = Directory.EnumerateFiles(folder, "*.sf2", SearchOption.TopDirectoryOnly).OrderBy(f => f, StringComparer.Ordinal).ToList();
                    var found = fonts.FirstOrDefault(f => Path.GetFileName(f).Contains("Diapason 8", StringComparison.OrdinalIgnoreCase)) ?? fonts.FirstOrDefault();
                    if (found is not null) return found;
                }
                cursor = cursor.Parent;
            }
            return null;
        }
    }
}
