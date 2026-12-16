using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NAudio.Midi;
using Zylafaun.Models;
using Zylafaun.Services.Midi.Recording;

namespace Zylafaun.Services.Midi
{
    /// <summary>
    /// The composition read from a MIDI file, with a short account of what was read, and
    /// every voice whose own track named keys other than the file's (D403 second
    /// amendment), for the user to be shown.
    /// </summary>
    public sealed record MidiImportResult(Composition Composition, string Summary, int ChannelCount, int MeasureCount, int NoteCount,
        IReadOnlyList<ImportedKeyChoice> KeyChoices, IReadOnlyList<ImportedVoice> Voices);

    /// <summary>
    /// One voice of an imported MIDI file, with what the file says of it, for the user to
    /// name it where the file does not (D411, his ruling 2026-10-26: "If there is no
    /// instrument information for staff, the user should have the opportunity to enter it
    /// themselves").
    /// </summary>
    /// <param name="ChannelIndex">The voice's channel in the imported composition.</param>
    /// <param name="Name">The name the import gave it.</param>
    /// <param name="MidiChannel">The MIDI channel its notes are on, 1 to 16.</param>
    /// <param name="TrackName">The track's name in the file, or null.</param>
    /// <param name="InstrumentName">The track's instrument name in the file, or null.</param>
    /// <param name="ProgramName">The General MIDI sound the file selects for it ("French Horn"), or null.</param>
    /// <param name="NoteCount">Its notes as read.</param>
    /// <param name="LowestPitch">Its lowest MIDI note number.</param>
    /// <param name="HighestPitch">Its highest MIDI note number.</param>
    /// <param name="FileNamesTheStaff">False when the file gives the track no name, or only a number or a placeholder ("two", "Track 3", "untitled").</param>
    /// <param name="KeyFromName">The key the track's name says the instrument is in ("Corno 1 in Eb": E♭), as an instrument with no name (D407); null when the name says none.</param>
    /// <param name="Program">The General MIDI sound number the file selects for it, 0 to 127 as the file stores it (French Horn 60), or null; null on channel 10 (D411 third amendment).</param>
    /// <param name="NamedFromSound">True when the file leaves the voice unnamed and the import named it for its General MIDI sound ("French Horn 1"; D411 fourth amendment).</param>
    public sealed record ImportedVoice(
        int ChannelIndex,
        string Name,
        int MidiChannel,
        string? TrackName,
        string? InstrumentName,
        string? ProgramName,
        int NoteCount,
        int LowestPitch,
        int HighestPitch,
        bool FileNamesTheStaff,
        VoiceInstrument? KeyFromName = null,
        int? Program = null,
        bool NamedFromSound = false);

    /// <summary>One key of an imported reading: where it starts, in chronons from the piece's start, and the key.</summary>
    public readonly record struct ImportedKey(ulong Chronon, KeySignature Key);

    /// <summary>
    /// D403 second amendment (his ruling 2026-10-26, "1b. But the user needs to be notified
    /// of each of these decisions so they can act on it and choose a different key if they
    /// know better"): a voice whose own track carries keys that differ from the file's keys.
    /// Both readings, how many of the voice's notes fit each, and which one the import
    /// placed as the voice's key-signature markers. <see cref="MidiFileImporter.ApplyKeyChoice"/>
    /// places the other one.
    /// </summary>
    /// <param name="ChannelIndex">The voice's channel in the imported composition.</param>
    /// <param name="VoiceName">The voice's name, as the import gave it.</param>
    /// <param name="TrackKeys">The keys the voice's own track carries, in time order.</param>
    /// <param name="FileKeys">The file's keys: those of the tracks holding no notes, or the keys most tracks carry.</param>
    /// <param name="NoteCount">The voice's notes as read from the file.</param>
    /// <param name="NotesFittingTrackKeys">Notes whose pitch class lies in the seven-note collection of the track's key in force at the note.</param>
    /// <param name="NotesFittingFileKeys">The same count under the file's keys.</param>
    /// <param name="FileKeysApplied">True when the import gave the voice the file's keys; false when it kept the track's.</param>
    public sealed record ImportedKeyChoice(
        int ChannelIndex,
        string VoiceName,
        IReadOnlyList<ImportedKey> TrackKeys,
        IReadOnlyList<ImportedKey> FileKeys,
        int NoteCount,
        int NotesFittingTrackKeys,
        int NotesFittingFileKeys,
        bool FileKeysApplied);

    /// <summary>
    /// Reads a Standard MIDI File into a NEW composition (D355, his order 2026-10-11: a
    /// MIDI file dropped on the piano roll opens in it).
    ///
    /// <para>Each MIDI channel of each track that holds notes becomes one surface
    /// channel, in order of first appearance, named from the track's name and the
    /// track's instrument name, as the file gives them (D410: "two (english horn)"; the
    /// one alone when the other is missing or the same; channel 10 with neither is
    /// "Drums"); where the file gives no name, only a number or placeholder, and no
    /// instrument name, from the General MIDI sound it selects for the voice ("Bassoon",
    /// "French Horn 1", D411 fourth amendment). The file's time signatures lay out the
    /// measures, 4/4 where it states none, a change taking effect at the next bar line;
    /// its first tempo sets the composition's tempo. The notes go through the path a
    /// recorded take goes through (<see cref="TakeAssembler"/>, <see cref="TakeWriter"/>):
    /// ticks become chronons exactly; starts and ends are quantized to the beat's halves,
    /// thirds, quarters, sixths and eighths; notes that start together become one chord;
    /// and, a voice channel holding one event at a time, a note still sounding when the
    /// next one on its channel begins is cut there. A note crossing a bar line is written
    /// as tied segments. A file whose velocities are levels held over spans rather than
    /// set note by note loads with every note at mezzo piano. The file's key signatures
    /// become key-signature markers in each voice's own channel, as D403's first amendment
    /// rules; where a voice's own track names keys other than the file's, the voice's notes
    /// decide between the two, and the result lists the voice for the user (D403 second
    /// amendment; see <see cref="PlaceKeySignatures"/>).
    /// Tempo changes after the first, controllers, pitch bend and
    /// program changes are not read.</para>
    ///
    /// <para>Reads the file and builds the model only; no window.</para>
    /// </summary>
    public static class MidiFileImporter
    {
        /// <summary>The extensions a dropped file is taken as a MIDI file by.</summary>
        public static readonly string[] Extensions = { ".mid", ".midi", ".smf" };

        /// <summary>The velocity every note is given when the file's velocities are held levels.</summary>
        public const int MezzoPianoVelocity = 64;

        /// <summary>A file using this many different velocities or fewer is read as held levels.</summary>
        public const int MaxVelocitiesForHeldLevels = 16;

        public static bool IsMidiPath(string? path)
            => !string.IsNullOrWhiteSpace(path)
               && Extensions.Contains(Path.GetExtension(path).ToLowerInvariant());

        public static MidiImportResult Import(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("No file was named.", nameof(path));
            var midi = new MidiFile(path, strictChecking: false);
            return Import(midi, Path.GetFileNameWithoutExtension(path));
        }

        /// <summary>Builds the composition from an already-read file; <paramref name="title"/> names it.</summary>
        public static MidiImportResult Import(MidiFile midi, string title)
        {
            if (midi == null) throw new ArgumentNullException(nameof(midi));
            int ppq = Math.Max(1, midi.DeltaTicksPerQuarterNote);

            // ── 1. Gather: signatures, the first tempo, track names, and each voice's notes.
            var signatures = new SortedDictionary<long, (int Num, int Den)>();
            double? firstTempoBpm = null;
            long firstTempoTick = long.MaxValue;
            long lastTick = 0;
            var voices = new List<VoiceBuild>();
            var voiceIndex = new Dictionary<(int Track, int Channel), VoiceBuild>();
            var trackNames = new Dictionary<int, string>();
            var instrumentNames = new Dictionary<int, string>();
            var programs = new Dictionary<(int Track, int Channel), int>();
            var programsByChannel = new Dictionary<int, int>();
            var keySignatures = new List<TrackKey>();

            for (int t = 0; t < midi.Tracks; t++)
            {
                foreach (var evt in midi.Events[t])
                {
                    switch (evt)
                    {
                        case TimeSignatureEvent ts:
                            signatures[ts.AbsoluteTime] = (Math.Max(1, ts.Numerator), 1 << Math.Clamp(ts.Denominator, 0, 6));
                            break;
                        case TempoEvent tempo:
                            if (tempo.AbsoluteTime < firstTempoTick)
                            {
                                firstTempoTick = tempo.AbsoluteTime;
                                firstTempoBpm = tempo.Tempo;
                            }
                            break;
                        case TextEvent text when text.MetaEventType == MetaEventType.SequenceTrackName:
                            if (!trackNames.ContainsKey(t) && !string.IsNullOrWhiteSpace(text.Text))
                                trackNames[t] = text.Text.Trim();
                            break;
                        case TextEvent text when text.MetaEventType == MetaEventType.TrackInstrumentName:
                            // D410: the file's instrument name for the track (LilyPond writes
                            // its staff's MIDI sound here and numbers the track's name).
                            if (!instrumentNames.ContainsKey(t) && !string.IsNullOrWhiteSpace(text.Text))
                                instrumentNames[t] = text.Text.Trim();
                            break;
                        case PatchChangeEvent patch:
                            // D411: the first sound the file selects, shown to help the user name the voice.
                            programs.TryAdd((t, patch.Channel), patch.Patch);
                            programsByChannel.TryAdd(patch.Channel, patch.Patch);
                            break;
                        case KeySignatureEvent key:
                            // The count is a signed byte: flats are negative.
                            keySignatures.Add(new TrackKey(t, key.AbsoluteTime,
                                Math.Clamp((int)unchecked((sbyte)key.SharpsFlats), -7, 7), key.MajorMinor != 0));
                            break;
                        case NoteOnEvent on when on.Velocity > 0:
                        {
                            // NAudio pairs each note-on with its note-off (a velocity-0 note-on
                            // included) as it reads the track; a note-on left unpaired is given a
                            // quarter note, so it is not lost.
                            var key = (t, on.Channel);
                            if (!voiceIndex.TryGetValue(key, out var voice))
                            {
                                voice = new VoiceBuild(t, on.Channel);
                                voiceIndex[key] = voice;
                                voices.Add(voice);
                            }
                            long offTick = on.OffEvent?.AbsoluteTime ?? (on.AbsoluteTime + ppq);
                            if (offTick <= on.AbsoluteTime) offTick = on.AbsoluteTime + 1;
                            voice.Events.Add(new CapturedNoteEvent(true, on.NoteNumber, on.Velocity, ChrononsOf(on.AbsoluteTime, ppq)));
                            voice.Events.Add(new CapturedNoteEvent(false, on.NoteNumber, 0, ChrononsOf(offTick, ppq)));
                            voice.Onsets.Add((on.AbsoluteTime, on.NoteNumber));
                            voice.NoteCount++;
                            lastTick = Math.Max(lastTick, offTick);
                            break;
                        }
                    }
                }
            }

            if (voices.Count == 0)
                throw new InvalidDataException("The MIDI file holds no notes.");

            // His order 2026-10-16: a file whose notes carry no velocity of their own but
            // one value held over spans of measures (a printed dynamic level written into
            // every note) loads with every note at mezzo piano. Such a file is told by how
            // few velocities it uses: the session measured 1 to 5 in the engraved and
            // scholarly symphony files, 2 to 16 in most hand-sequenced ones, 37 and more
            // in files shaped note by note. The cut-off of 16 is the session's, his to change.
            int distinctVelocities = voices.SelectMany(v => v.Events).Where(e => e.IsOn)
                                           .Select(e => e.Velocity).Distinct().Count();
            bool velocitiesSetToMezzoPiano = distinctVelocities <= MaxVelocitiesForHeldLevels;
            if (velocitiesSetToMezzoPiano)
            {
                foreach (var voice in voices)
                    for (int i = 0; i < voice.Events.Count; i++)
                        if (voice.Events[i].IsOn)
                            voice.Events[i] = voice.Events[i] with { Velocity = MezzoPianoVelocity };
            }

            // ── 2. The measures the signatures lay out, up to the last note's end.
            var signatureList = signatures.Select(kv => (Tick: kv.Key, kv.Value.Num, kv.Value.Den)).ToList();
            if (signatureList.Count == 0 || signatureList[0].Tick > 0)
                signatureList.Insert(0, (0L, 4, 4));

            var measureMeters = new List<(int Num, int Den)>();
            long tick = 0;
            int signatureAt = 0;
            while (measureMeters.Count == 0 || tick < lastTick)
            {
                while (signatureAt + 1 < signatureList.Count && signatureList[signatureAt + 1].Tick <= tick) signatureAt++;
                var (_, num, den) = signatureList[signatureAt];
                measureMeters.Add((num, den));
                long length = Math.Max(1, (long)Math.Round(ppq * 4.0 * num / den));
                tick += length;
                if (measureMeters.Count >= 100_000) break;   // a guard, not a limit anyone reaches
            }

            // ── 3. The composition: its channels, then its measures with their meters.
            var comp = new Composition(surfaceChannelCount: 0, initialMeasureCount: 1) { Title = title };
            if (firstTempoBpm is double bpm && bpm > 0)
                comp.Tempo = (int)Math.Round(Math.Clamp(bpm, 20, 400));

            // The first sound the file selects for a voice: its own track's on its channel,
            // else the first any track selects on that channel; none on channel 10 (drums).
            int? ProgramOf(VoiceBuild v)
                => v.Channel == 10 ? null
                 : programs.TryGetValue((v.Track, v.Channel), out var p) ? p
                 : programsByChannel.TryGetValue(v.Channel, out var q) ? q : null;

            // D411 fourth amendment (his order 2026-11-28, "read the sound where there's no
            // name and use that for the name"): a voice whose track the file leaves unnamed
            // (no track name, or only a number or placeholder, and no instrument name) is
            // named for the General MIDI sound the file selects for it; several voices of
            // one sound are numbered in the order they appear ("French Horn 1", "French
            // Horn 2"), in brackets where the sound's name ends in a figure ("String
            // Ensemble 1 (2)").
            string? SoundNameOf(VoiceBuild v)
                => NamesAStaff(trackNames.GetValueOrDefault(v.Track))
                   || !string.IsNullOrWhiteSpace(instrumentNames.GetValueOrDefault(v.Track))
                   || ProgramOf(v) is not int program
                    ? null
                    : GeneralMidiSounds.Name(program);
            var soundNames = voices.Select(SoundNameOf).ToList();
            var soundTotals = soundNames.Where(s => s != null).GroupBy(s => s!, StringComparer.OrdinalIgnoreCase)
                                        .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
            var soundSeen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < voices.Count; i++)
            {
                var voice = voices[i];
                bool trackHasSeveralChannels = voices.Count(v => v.Track == voice.Track) > 1;
                string? fileName = NameFromFile(trackNames.GetValueOrDefault(voice.Track), instrumentNames.GetValueOrDefault(voice.Track));
                string baseName;
                if (soundNames[i] is string sound)
                {
                    int nth = soundSeen[sound] = soundSeen.GetValueOrDefault(sound) + 1;
                    baseName = soundTotals[sound] == 1 ? sound
                             : char.IsDigit(sound[^1]) ? $"{sound} ({nth})"
                             : $"{sound} {nth}";
                    voice.NamedFromSound = true;
                }
                else
                {
                    baseName = fileName != null
                        ? (trackHasSeveralChannels ? $"{fileName} (ch {voice.Channel})" : fileName)
                        : voice.Channel == 10 ? "Drums" : $"MIDI channel {voice.Channel}";
                }
                string name = baseName;
                for (int n = 2; !usedNames.Add(name); n++) name = $"{baseName} {n}";
                voice.ChannelIndex = comp.CreateSurfaceChannel(name, i);
                voice.Name = name;
            }

            var meterIds = new Dictionary<(int Num, int Den), string>();
            string MeterIdFor((int Num, int Den) meter)
            {
                if (!meterIds.TryGetValue(meter, out var id))
                {
                    id = comp.RegisterMeter(new ZyMeter(new TimeSignature(meter.Num, meter.Den)));
                    meterIds[meter] = id;
                }
                return id;
            }
            // The first measure is the one the constructor made; each later one is added
            // and given its meter at once, so the next one's start is measured from a
            // measure already the right length.
            comp.AssignMeterToMeasure(1, MeterIdFor(measureMeters[0]));
            for (int i = 1; i < measureMeters.Count; i++)
            {
                var measure = comp.AddMeasure(measureMeters[i].Num, measureMeters[i].Den);
                comp.AssignMeterToMeasure(measure.MeasureNumber, MeterIdFor(measureMeters[i]));
            }

            // ── 4. The notes, voice by voice, as a recorded take is written.
            IReadOnlyList<Measure> measures = comp.Measures;
            var takeMeasures = measures
                .Select((m, i) => new TakeMeasure(m.StartTime, m.Duration, measureMeters[i].Num, measureMeters[i].Den))
                .ToList();
            var last = measures[measures.Count - 1];
            double timelineEnd = last.StartTime + (double)last.Duration;

            int written = 0;
            foreach (var voice in voices)
            {
                var notes = TakeAssembler.Assemble(voice.Events, takeMeasures, timelineEnd);
                written += TakeWriter.Write(measures, voice.ChannelIndex, notes, TakeWriteMode.Add);
                // ── 5. The gaps become rests (D373, his ruling 2026-10-17).
                FillGapsWithRests(measures, voice.ChannelIndex);
                // D141 sixth amendment: what the file holds is not set by the user.
                MarkImported(measures, voice.ChannelIndex);
            }

            // ── 6. The key signatures become key-signature markers on the voices (D403 first
            //       amendment); a voice whose track's keys differ from the file's takes the
            //       keys more of its notes fit (second amendment).
            var (keyMarkers, keyedVoices, keyChoices) = PlaceKeySignatures(comp, ppq, keySignatures, voices);
            int givenFileKeys = keyChoices.Count(c => c.FileKeysApplied);

            int played = voices.Sum(v => v.NoteCount);
            string summary =
                $"\"{title}\": {played} notes read on {voices.Count} channel{(voices.Count == 1 ? "" : "s")}, " +
                $"{measures.Count} measure{(measures.Count == 1 ? "" : "s")}, " +
                $"{written} notes and chords written, gaps filled with rests" +
                (firstTempoBpm is double shown ? $", tempo {Math.Round(shown)}" : "") +
                (keyMarkers > 0
                    ? $", key signatures: {keyMarkers} marker{(keyMarkers == 1 ? "" : "s")} on {keyedVoices} voice{(keyedVoices == 1 ? "" : "s")}"
                    : "") +
                (keyChoices.Count > 0
                    ? $" ({keyChoices.Count} voice{(keyChoices.Count == 1 ? "'s" : "s'")} own track{(keyChoices.Count == 1 ? "" : "s")} named other keys than the file's; " +
                      $"{givenFileKeys} given the file's keys, {keyChoices.Count - givenFileKeys} kept their own, by their notes)"
                    : "") +
                (velocitiesSetToMezzoPiano ? $", velocities set to mezzo piano ({distinctVelocities} held levels in the file)" : "") + ".";
            var importedVoices = voices.Select(v =>
            {
                string? trackName = trackNames.GetValueOrDefault(v.Track);
                int? program = ProgramOf(v);
                return new ImportedVoice(
                    v.ChannelIndex, v.Name, v.Channel, trackName, instrumentNames.GetValueOrDefault(v.Track),
                    program is int prog ? GeneralMidiSounds.Name(prog) : null,
                    v.NoteCount, v.Onsets.Min(o => o.Pitch), v.Onsets.Max(o => o.Pitch),
                    NamesAStaff(trackName),
                    KeyFromTrackName(trackName) is var (letter, alteration) ? new VoiceInstrument(null, letter, alteration) : null,
                    program,
                    v.NamedFromSound);
            }).ToList();
            return new MidiImportResult(comp, summary, voices.Count, measures.Count, played, keyChoices, importedVoices);
        }

        /// <summary>
        /// D411: whether a track's name names its staff — false when there is none, or it is
        /// only a number ("17", "two", the way LilyPond names its tracks) or a placeholder
        /// a sequencer writes ("Track 3", "Instrument17", "untitled").
        /// </summary>
        public static bool NamesAStaff(string? trackName)
        {
            if (string.IsNullOrWhiteSpace(trackName)) return false;
            string name = trackName.Trim().ToLowerInvariant();
            if (name is "untitled" or "untitled track" or "new track" or "no name") return false;
            if (System.Text.RegularExpressions.Regex.IsMatch(name, @"^(track|staff|instrument|channel|part|voice|ch\.?)?\s*\d+$")) return false;
            return !NumberWords.Contains(name);
        }

        private static readonly HashSet<string> NumberWords = new()
        {
            "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten",
            "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen",
            "eighteen", "nineteen", "twenty", "twentyone", "twentytwo", "twentythree", "twentyfour"
        };

        /// <summary>
        /// D411: gives the voice in <paramref name="channelIndex"/> the name the user entered.
        /// A blank name changes nothing. Returns true when the name was set.
        /// </summary>
        public static bool RenameVoice(Composition comp, int channelIndex, string? name)
        {
            if (comp == null) throw new ArgumentNullException(nameof(comp));
            if (string.IsNullOrWhiteSpace(name)) return false;
            var metadata = comp.GetChannelMetadata(channelIndex);
            if (metadata == null) return false;
            metadata.Name = name.Trim();
            return true;
        }

        /// <summary>
        /// D412 first amendment: gives the voice in <paramref name="channelIndex"/> the
        /// instrument the user entered — its name and its key (letter 0 = C … 6 = B,
        /// alteration −1 flat, +1 sharp). A blank name with the key C takes the instrument
        /// away. Returns false when the channel does not exist.
        /// </summary>
        public static bool SetVoiceInstrument(Composition comp, int channelIndex, string? name, int keyLetter, int keyAlteration)
        {
            if (comp == null) throw new ArgumentNullException(nameof(comp));
            var instrument = new VoiceInstrument(name, keyLetter, keyAlteration);
            return comp.SetChannelInstrument(channelIndex,
                instrument.Name.Length == 0 && instrument.SoundsAsWritten ? null : instrument);
        }

        /// <summary>
        /// D407 (his ruling 2026-10-25), built with D412's first amendment: the key a track's
        /// name says its instrument is in, read from "in" or "en" followed by a note name —
        /// "Clarinetto 1 in Bb" B♭, "Corno 2 in Eb" E♭, "French Horn in F" F, "Corno 1 in Bb
        /// (basso)" B♭. The note names read: English letters with b, ♭, #, ♯, "flat" or
        /// "sharp" after them; German (B is B♭, H is B, Es, As, Des, Fis …); Italian and
        /// French syllables (do or ut, re or ré, mi, fa, sol, la, si, with b, bemolle, bémol,
        /// diesis or dièse). A bare B reads B♭, as the classical scores' German and Italian
        /// "in B" means. Null when the name says no key, and for timpani, whose "in C, G"
        /// names the drums' tuning. Alto and basso are not read: the octave is not held.
        /// </summary>
        public static (int Letter, int Alteration)? KeyFromTrackName(string? trackName)
        {
            if (string.IsNullOrWhiteSpace(trackName)) return null;
            string name = trackName.Trim();
            if (System.Text.RegularExpressions.Regex.IsMatch(name, @"timpan|pauke|timbale|kettle", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                return null;

            var match = System.Text.RegularExpressions.Regex.Match(name,
                @"(?:^|[\s(,])(?:in|en)\s+(?<note>do|ut|ré|re|mi|fa|sol|la|si|[a-h](?:es|is|s)?)(?:\s*(?<acc>b(?![a-z])|♭|#|♯|flat|sharp|bemolle|bémol|bemol|diesis|dièse|diese))?(?![\p{L}\d#♯♭])",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (!match.Success) return null;

            string note = match.Groups["note"].Value.ToLowerInvariant();
            string acc = match.Groups["acc"].Value.ToLowerInvariant();
            int? letter = note switch
            {
                "do" or "ut" or "c" => 0,
                "re" or "ré" or "d" => 1,
                "mi" or "e" => 2,
                "fa" or "f" => 3,
                "sol" or "g" => 4,
                "la" or "a" => 5,
                "si" or "h" or "b" => 6,
                _ => null
            };
            int alteration = 0;
            if (letter == null && note.Length >= 2)
            {
                // German names with a suffix: es, as (and "s" after a vowel) lower, is raises.
                letter = "cdefgab".IndexOf(note[0]);
                alteration = note.EndsWith("is") ? 1 : -1;
                if (note == "hes") { letter = 6; alteration = -1; }
            }
            if (letter is not int l || l < 0) return null;
            if (note == "b" && acc.Length == 0) alteration = -1;   // German and Italian "in B": B♭
            alteration += acc switch
            {
                "b" or "♭" or "flat" or "bemolle" or "bémol" or "bemol" => -1,
                "#" or "♯" or "sharp" or "diesis" or "dièse" or "diese" => 1,
                _ => 0
            };
            return (l, Math.Clamp(alteration, -2, 2));
        }

        /// <summary>
        /// D410 (his order 2026-10-26, "The name is important"): a voice's name from what the
        /// file says of its track — the track's name, then the track's instrument name in
        /// parentheses when the file gives one that differs ("two (english horn)"); either
        /// alone when the other is missing or the same; null when the file gives neither.
        /// </summary>
        public static string? NameFromFile(string? trackName, string? instrumentName)
        {
            bool hasTrack = !string.IsNullOrWhiteSpace(trackName);
            bool hasInstrument = !string.IsNullOrWhiteSpace(instrumentName);
            if (hasTrack && hasInstrument && !string.Equals(trackName!.Trim(), instrumentName!.Trim(), StringComparison.OrdinalIgnoreCase))
                return $"{trackName.Trim()} ({instrumentName.Trim()})";
            if (hasTrack) return trackName!.Trim();
            if (hasInstrument) return instrumentName!.Trim();
            return null;
        }

        /// <summary>
        /// D403 second amendment: replaces the key-signature markers in the voice's channel
        /// with the reading chosen — the file's keys when <paramref name="useFileKeys"/>,
        /// otherwise the keys of the voice's own track. Every key-signature marker in that
        /// channel is removed first, so this is for the moment after the import, before
        /// anyone has placed markers of their own there. Returns how many markers were placed.
        /// </summary>
        public static int ApplyKeyChoice(Composition comp, ImportedKeyChoice choice, bool useFileKeys)
        {
            if (comp == null) throw new ArgumentNullException(nameof(comp));
            if (choice == null) throw new ArgumentNullException(nameof(choice));
            foreach (var measure in comp.Measures)
            {
                if (measure.GetChannelBar(choice.ChannelIndex) is not ChannelBar bar) continue;
                foreach (var marker in bar.Events.OfType<ZyKeySignature>().ToList())
                    bar.RemoveEvent(marker);
            }
            int placed = 0;
            foreach (var key in useFileKeys ? choice.FileKeys : choice.TrackKeys)
                if (MarkerPlacement.PlaceMarker(comp.Measures, key.Chronon, new ZyKeySignature(key.Key), choice.ChannelIndex) != null)
                    placed++;
            return placed;
        }

        /// <summary>
        /// A reading's keys as words, each change with the measure it falls in:
        /// "C Major", or "A Major; D Major from measure 95; A Major from measure 140".
        /// </summary>
        public static string DescribeKeys(Composition comp, IReadOnlyList<ImportedKey> keys)
        {
            if (keys == null || keys.Count == 0) return "none";
            var parts = new List<string>();
            foreach (var key in keys)
            {
                string name = $"{key.Key.TonicName} {key.Key.Mode}";
                if (key.Chronon == 0 || comp == null) { parts.Add(name); continue; }
                var measure = comp.Measures.FirstOrDefault(m => key.Chronon >= m.StartTime && key.Chronon < m.StartTime + m.Duration);
                parts.Add(measure != null ? $"{name} from measure {measure.MeasureNumber}" : name);
            }
            return string.Join("; ", parts);
        }

        /// <summary>
        /// D373 (his ruling 2026-10-17: "a MIDI import fills its gaps with rests"). A voice
        /// bar fills the time its notes leave uncovered with ARTIFACTS as the notes are
        /// written in — undefined time. An imported channel has no undefined time (D363's
        /// rule for a new asset's channel, "there must be an event filling every duration.
        /// In this case, a rest"), so every artifact left in the channel's bars, between
        /// the notes and before the first and after the last, is written over with a rest
        /// of the same span; the bar removes what the rest covers. Returns how many.
        /// </summary>
        /// <summary>
        /// D141 sixth amendment (his words 2026-12-15: marking an event as set by the user
        /// "needs to be done explicitly"): every note, chord, chord tone and rest written into
        /// the voice's channel from the file is <see cref="EventSourceKind.Imported"/>. They
        /// were written with the starting origin, User, and so read "Set by user: yes" from
        /// the moment the file was opened.
        /// </summary>
        internal static void MarkImported(IReadOnlyList<Measure> measures, int channel)
        {
            foreach (var measure in measures)
            {
                if (measure.GetChannelBar(channel) is not ChannelBar_Voice bar) continue;
                foreach (var evt in bar.Events)
                {
                    if (evt is not (ZyNote or ZyChord or ZyRest)) continue;
                    if (evt is ZyRest && evt.SourceKind == EventSourceKind.Artifact) continue;
                    evt.SourceKind = EventSourceKind.Imported;
                    if (evt is ZyChord chord)
                        foreach (var tone in chord.Notes) tone.SourceKind = EventSourceKind.Imported;
                }
            }
        }

        private static int FillGapsWithRests(IReadOnlyList<Measure> measures, int channel)
        {
            int filled = 0;
            foreach (var measure in measures)
            {
                if (measure.GetChannelBar(channel) is not ChannelBar_Voice bar) continue;
                var artifacts = bar.Events.OfType<ZyArtifact>()
                    .Where(a => (a.MetricChronons ?? 0) > 0)
                    .ToList();
                foreach (var artifact in artifacts)
                {
                    var rest = new ZyRest(artifact.StartTime, artifact.MetricChronons!.Value, channel)
                    {
                        AbsoluteStartTime = measure.StartTime + artifact.StartTime,
                        MeasureNumber = measure.MeasureNumber
                    };
                    bar.AddEvent(rest);
                    filled++;
                }
            }
            return filled;
        }

        /// <summary>
        /// D403 first amendment (his order 2026-10-25: "each Channel is on its own track.
        /// It's in that track that the markers go"): the file's key signatures become
        /// authored key-signature markers on the VOICES, each in its own channel; none goes
        /// on the master channel.
        /// <list type="number">
        /// <item>A voice made from a track that carries keys takes that track's keys.</item>
        /// <item>A voice made from a track that carries none takes the file's keys: those of
        /// the tracks holding no notes (the first track of most files), merged in time
        /// order; when no such track carries a key, the sequence most voice tracks carry
        /// (the earliest track breaking a tie).</item>
        /// </list>
        /// Within a track a second key at the same tick replaces the first, and a key
        /// restating the one before it is dropped. A key falling past the last measure is
        /// not placed. MIDI names only major or minor: the count of sharps or flats names
        /// the tonic (D404: six sharps F♯ major, not G♭; a minor key its relative minor),
        /// stored with the mode "Major" or "Minor".
        /// <para>D403 second amendment (his ruling 2026-10-26, "1b"): where a voice's own
        /// track carries keys that differ from the file's keys — a horn track written in C
        /// over notes sounding in G minor — the voice's notes decide. Each note is counted
        /// as fitting a reading when its pitch class lies in the seven-note collection of the
        /// key signature in force at the note (a minor key's collection is its relative
        /// major's); a note before a reading's first key fits nothing. The voice takes the
        /// file's keys when at least as many of its notes fit them, and keeps its track's
        /// keys only when more notes fit those. A tie goes to the file's keys: the notes
        /// cannot tell, and in composition mode every voice stands at concert pitch (the
        /// alphaTab thread's D405 first amendment) — the horns in G of Mozart's Symphony
        /// No. 25 play only G, D, A and C, which fit C major and G minor alike. Every voice
        /// so tested is returned, for the user to be
        /// shown both readings and to choose the other (his words: "the user needs to be
        /// notified of each of these decisions so they can act on it").</para>
        /// Returns how many markers were placed, on how many voices, and the voices tested.
        /// </summary>
        private static (int Markers, int Voices, IReadOnlyList<ImportedKeyChoice> Choices) PlaceKeySignatures(
            Composition comp, int ppq, IReadOnlyList<TrackKey> keys, IReadOnlyList<VoiceBuild> voices)
        {
            var choices = new List<ImportedKeyChoice>();
            if (keys.Count == 0) return (0, 0, choices);

            var tracksWithNotes = voices.Select(v => v.Track).ToHashSet();
            var byTrack = keys.GroupBy(k => k.Track).ToDictionary(g => g.Key, g => KeySequence(g));

            var tracksWithoutNotes = byTrack.Keys.Where(t => !tracksWithNotes.Contains(t)).OrderBy(t => t).ToList();
            List<KeyAt> fileKeys = tracksWithoutNotes.Count > 0
                ? KeySequence(tracksWithoutNotes.SelectMany(t => keys.Where(k => k.Track == t)))
                : byTrack
                    .GroupBy(kv => string.Join(";", kv.Value))
                    .OrderByDescending(g => g.Count())
                    .ThenBy(g => g.Min(kv => kv.Key))
                    .First()
                    .First()
                    .Value;

            int markers = 0, keyedVoices = 0;
            foreach (var voice in voices)
            {
                var sequence = fileKeys;
                if (byTrack.TryGetValue(voice.Track, out var own))
                {
                    sequence = own;
                    if (!own.SequenceEqual(fileKeys))
                    {
                        int fitOwn = NotesFitting(voice, own);
                        int fitFile = NotesFitting(voice, fileKeys);
                        bool takeFile = fitFile >= fitOwn;   // a tie: the notes cannot tell, and the file's keys are the concert keys
                        if (takeFile) sequence = fileKeys;
                        choices.Add(new ImportedKeyChoice(
                            voice.ChannelIndex, voice.Name,
                            own.Select(k => new ImportedKey(ChrononsAt(k.Tick, ppq), KeyOf(k))).ToList(),
                            fileKeys.Select(k => new ImportedKey(ChrononsAt(k.Tick, ppq), KeyOf(k))).ToList(),
                            voice.NoteCount, fitOwn, fitFile, takeFile));
                    }
                }
                int placed = 0;
                foreach (var key in sequence)
                    if (MarkerPlacement.PlaceMarker(comp.Measures, ChrononsAt(key.Tick, ppq),
                            new ZyKeySignature(KeyOf(key)), voice.ChannelIndex) != null)
                        placed++;
                markers += placed;
                if (placed > 0) keyedVoices++;
            }
            return (markers, keyedVoices, choices);
        }

        /// <summary>
        /// How many of the voice's notes have a pitch class in the seven-note collection of
        /// the key signature in force at the note under <paramref name="sequence"/>. A note
        /// before the sequence's first key counts as not fitting.
        /// </summary>
        private static int NotesFitting(VoiceBuild voice, IReadOnlyList<KeyAt> sequence)
        {
            int fitting = 0;
            foreach (var (tick, pitch) in voice.Onsets)
            {
                KeyAt? inForce = null;
                foreach (var key in sequence)
                {
                    if (key.Tick > tick) break;
                    inForce = key;
                }
                if (inForce is not KeyAt k) continue;
                // The major key the signature names: its tonic seven semitones on per sharp.
                int tonic = ((7 * k.SharpsOrFlats) % 12 + 12) % 12;
                int degree = ((pitch - tonic) % 12 + 12) % 12;
                if (degree is 0 or 2 or 4 or 5 or 7 or 9 or 11) fitting++;
            }
            return fitting;
        }

        /// <summary>
        /// Keys in time order: the last of several at one tick kept, a key restating the
        /// one before it dropped.
        /// </summary>
        private static List<KeyAt> KeySequence(IEnumerable<TrackKey> keys)
        {
            var sequence = new List<KeyAt>();
            foreach (var group in keys.GroupBy(k => k.Tick).OrderBy(g => g.Key))
            {
                var last = group.Last();
                var key = new KeyAt(last.Tick, last.SharpsOrFlats, last.IsMinor);
                if (sequence.Count > 0 && sequence[^1].SharpsOrFlats == key.SharpsOrFlats && sequence[^1].IsMinor == key.IsMinor)
                    continue;
                sequence.Add(key);
            }
            return sequence;
        }

        /// <summary>
        /// The key a MIDI key signature names, its tonic NAMED (D404): the major key whose
        /// signature it is, or its relative minor — six sharps F♯ major or D♯ minor, six
        /// flats G♭ major or E♭ minor, seven flats C♭ major or A♭ minor.
        /// </summary>
        private static KeySignature KeyOf(KeyAt key) => KeySignature.FromSignature(key.SharpsOrFlats, key.IsMinor);

        // Ticks to chronons exactly, in whole numbers: whole quarters first, then the remainder.
        private static ulong ChrononsAt(long ticks, int ppq)
        {
            if (ticks <= 0) return 0;
            return (ulong)(ticks / ppq) * ChrononTime.CHRONONS_PER_QUARTER_NOTE
                 + (ulong)(ticks % ppq) * ChrononTime.CHRONONS_PER_QUARTER_NOTE / (ulong)ppq;
        }

        /// <summary>One key-signature event as read: its track, its tick, sharps (positive) or flats (negative), minor or not.</summary>
        private readonly record struct TrackKey(int Track, long Tick, int SharpsOrFlats, bool IsMinor);

        /// <summary>One key of a track's sequence.</summary>
        private readonly record struct KeyAt(long Tick, int SharpsOrFlats, bool IsMinor);

        // Ticks to chronons without overflow: whole quarters first, then the remainder.
        private static double ChrononsOf(long ticks, int ppq)
        {
            if (ticks <= 0) return 0;
            ulong whole = (ulong)(ticks / ppq) * ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            ulong part = (ulong)(ticks % ppq) * ChrononTime.CHRONONS_PER_QUARTER_NOTE / (ulong)ppq;
            return whole + part;
        }

        private sealed class VoiceBuild
        {
            public VoiceBuild(int track, int channel) { Track = track; Channel = channel; }
            public int Track { get; }
            public int Channel { get; }
            public int ChannelIndex { get; set; } = -1;
            public string Name { get; set; } = string.Empty;
            /// <summary>D411 fourth amendment: the name was made from the voice's General MIDI sound, the file giving none.</summary>
            public bool NamedFromSound { get; set; }
            public int NoteCount { get; set; }
            public List<CapturedNoteEvent> Events { get; } = new();
            /// <summary>Each note's start tick and MIDI note number, for the key test (D403 second amendment).</summary>
            public List<(long Tick, int Pitch)> Onsets { get; } = new();
        }
    }
}
