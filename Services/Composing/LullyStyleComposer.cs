using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Lully;

namespace Zylafaun.Services.Composing
{
    /// <summary>The parts of a dance that are composed.</summary>
    public enum LullyParts { AllFive, DessusAndBasse }

    /// <summary>How the trills stand in the score, which has no sign for them.</summary>
    public enum LullyTrillWriting { LeftOut, WrittenInNotes }

    /// <summary>One piece in Lully's style asked for (ruling D608).</summary>
    /// <param name="Kind">One of <see cref="LullyStyleComposer.Kinds"/>.</param>
    /// <param name="Seed">The same request with the same seed is the same piece.</param>
    /// <param name="Minor">True for a minor key, false for a major one; null = either, as often as in Lully's pieces.</param>
    /// <param name="Tonic">The tonic on the line of fifths (C 0, G 1, F -1); null = drawn from Lully's.</param>
    /// <param name="Strains">The number of measures of each strain; null = drawn from the forms of Lully's pieces.</param>
    /// <param name="QuartersPerMinute">The tempo, of an ouverture its slow strains'; null = the kind's own.</param>
    public sealed record LullyStyleRequest(
        string Kind, long Seed, bool? Minor = null, int? Tonic = null, IReadOnlyList<int>? Strains = null,
        LullyParts Parts = LullyParts.AllFive, bool StrainsRepeated = true,
        LullyTrillWriting Trills = LullyTrillWriting.LeftOut, int? QuartersPerMinute = null,
        LullyInstruments Instruments = LullyInstruments.StringsAndWoodwinds);

    /// <summary>A composed piece: the score, its tree, and the music as it was written before it stood in a score.</summary>
    public sealed record LullyStylePiece(Composition Composition, Sheaf Tree, LullyPiece Music);

    /// <summary>
    /// Composes a dance, an ouverture or a chaconne in Lully's style (ruling D608) and writes it into a score: the
    /// parts of his orchestra, the strains one after the other. <see cref="LullyPieceWriter"/>
    /// makes the music; here it is given its meters, key signature, spelling, clefs, tempo and tree.
    /// </summary>
    public static class LullyStyleComposer
    {
        /// <summary>The kinds of piece, in the order the window lists them, with their tempo in quarter notes a minute. The tempos
        /// follow Jerold's reading of the pendulum figures of Sauveur, L'Affilard and Choquel; the canarie, in the same
        /// reading, Feuillet's figure: 71 beats of a dotted quarter a minute, which is 106 quarter notes.</summary>
        private static readonly (string Name, int QuartersPerMinute)[] Known =
        {
            ("Menuet", 150), ("Sarabande", 58), ("Gavotte", 120), ("Bourrée", 132), ("Marche", 140), ("Entrée", 88), ("Canarie", 106),
            (LullyChaconneWriter.Chaconne, 78), (LullyChaconneWriter.Passacaille, 60), (LullyOvertureWriter.Slow, SlowStrainTempo),
        };

        /// <summary>The ouverture's two tempos, from Pajot's figures for one of 1689 in the same reading: 48 halves a minute, then 54 dotted halves.</summary>
        private const int SlowStrainTempo = 96, FastStrainTempo = 162;

        private const long ChrononsPerTick = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)LullyNote.Whole);

        public static IReadOnlyList<string> Kinds { get; } = Known.Select(d => d.Name).ToArray();

        public static int TempoOf(string kind) => Known.First(d => d.Name == kind).QuartersPerMinute;

        /// <summary>The tonics of Lully's pieces in one mode, on the line of fifths, the most frequent first.</summary>
        public static IReadOnlyList<int> TonicsOf(bool minor)
            => LullyDanceWriter.TonicsOf(LullyStyleTables.InProgram, minor).OrderByDescending(t => t.Value).Select(t => t.Key).ToList();

        /// <summary>The forms of Lully's pieces of one kind: the measures of each strain, the most frequent first.</summary>
        public static IReadOnlyList<int[]> FormsOf(string kind)
            => (kind == LullyOvertureWriter.Slow ? LullyOvertureWriter.FormsOf(LullyStyleTables.InProgram)
                : HasOneStrain(kind) ? LullyChaconneWriter.Forms() : LullyFormPlanner.FormsOf(LullyStyleTables.InProgram.Dances[kind]))
                .OrderByDescending(f => f.Value).Select(f => f.Key).ToList();

        /// <summary>True for the chaconne and the passacaille: one long strain, not repeated.</summary>
        public static bool HasOneStrain(string kind) => LullyChaconneWriter.Writes(kind);

        public static LullyStylePiece Compose(LullyStyleRequest request, LullyStyleTables? tables = null)
        {
            if (request is null) throw new ArgumentNullException(nameof(request));
            if (!Kinds.Contains(request.Kind)) throw new ArgumentException($"There is no kind of piece \"{request.Kind}\".", nameof(request));
            tables ??= LullyStyleTables.InProgram;
            int seed = unchecked((int)(request.Seed ^ (request.Seed >> 32)));
            // the chaconnes measured are in major, the passacaille in minor
            bool minor = request.Minor ?? (HasOneStrain(request.Kind) ? request.Kind == LullyChaconneWriter.Passacaille : LullyDanceWriter.DrawMinor(tables, seed));
            var asked = new LullyRequest(request.Kind, minor, request.Tonic, seed)
            {
                Tables = tables, Form = request.Strains, OuterVoicesOnly = request.Parts == LullyParts.DessusAndBasse,
            };
            return Write(LullyPieceWriter.Write(asked), request);
        }

        // ── the score ───────────────────────────────────────────────────────

        /// <summary>One playing of a strain: its first bar (0 = the piece's first), the time of its first bar line, and its tempo.</summary>
        private sealed record Playing(LullyStrain Strain, int Index, int Time, int FirstBar, long BarLine, int QuartersPerMinute)
        {
            public long NextBarLine => BarLine + (Strain.Measures * Strain.Meter.Measure);
        }

        /// <summary>The strains in the order they are played. In an ouverture the fast strain and the slow close are repeated as one.</summary>
        private static List<Playing> InOrder(LullyPiece music, bool repeated, int quarters)
        {
            var sections = music.Kind == LullyOvertureWriter.Slow
                ? new[] { new[] { 0 }, Enumerable.Range(1, music.Strains.Count - 1).ToArray() }
                : music.Strains.Select((_, i) => new[] { i }).ToArray();
            var result = new List<Playing>();
            // An upbeat stands at the end of a first bar of its own; every later one in the last bar of the strain before it.
            int bar = music.Strains[0].Meter.Upbeat > 0 ? 1 : 0;
            long at = bar * music.Strains[0].Meter.Measure;
            foreach (var section in sections)
                for (int time = 0; time < (repeated ? 2 : 1); time++)
                    foreach (int i in section)
                    {
                        var strain = music.Strains[i];
                        bool fast = strain.Meter.Beats == 6 && music.Kind == LullyOvertureWriter.Slow;
                        result.Add(new Playing(strain, i, time, bar, at, fast ? (int)Math.Round(quarters * (double)FastStrainTempo / SlowStrainTempo) : quarters));
                        bar += strain.Measures;
                        at = result[^1].NextBarLine;
                    }
            return result;
        }

        /// <summary>Writes a piece into a new score, as the request has its strains, trills, tempo and instruments.</summary>
        internal static LullyStylePiece Write(LullyPiece music, LullyStyleRequest request)
        {
            int quarters = Math.Clamp(request.QuartersPerMinute ?? TempoOf(music.Kind), 20, 400);
            var played = InOrder(music, request.StrainsRepeated && !HasOneStrain(music.Kind), quarters);
            int bars = played[^1].FirstBar + played[^1].Strain.Measures;
            var key = new KeySignature(LullyPitch.LetterOfFifths(music.Tonic), LullyPitch.AlterationOfFifths(music.Tonic), music.Minor ? "Minor" : "Major");

            var score = new Composition(surfaceChannelCount: 0, initialMeasureCount: bars)
            {
                Title = $"{music.Kind} in {key.TonicName} {(music.Minor ? "minor" : "major")}, Lully's style, {request.Seed}",
                Tempo = quarters,
                VibratoEnabled = false,   // the violins of his time did not play with a constant one (D612 third amendment)
            };
            var barStarts = new long[bars + 1];
            for (int i = 0; i < played.Count; i++)
            {
                var meter = played[i].Strain.Meter;
                if (i == 0 || meter != played[i - 1].Strain.Meter)
                    score.ChangeMeter(i == 0 ? 1 : played[i].FirstBar + 1, new TimeSignature(meter.Beats, meter.BeatValue), throughNextChange: true);
                for (int m = 0; m <= played[i].Strain.Measures; m++) barStarts[played[i].FirstBar + m] = played[i].BarLine + (m * meter.Measure);
            }
            foreach (var p in played.Where(p => p.QuartersPerMinute != quarters))
                TempoLine.Write(score, p.FirstBar + 1, p.FirstBar + p.Strain.Measures, p.QuartersPerMinute);
            score.PlaceRootMarker(0, new ZyKeySignature(key));

            var staves = played.Select(p => LullyOrchestration.StavesOf(music.Kind, p.Strain.Meter, AsPlayed(p, request.Trills), request.Instruments)).ToList();
            var channels = new List<int>();
            var lines = new List<List<LullyNote>>();
            for (int s = 0; s < staves[0].Count; s++)
            {
                int channel = score.CreateSurfaceChannel(staves[0][s].Name, s);
                channels.Add(channel);
                score.SetChannelInstrument(channel, new VoiceInstrument(staves[0][s].Instrument, 0, 0));
                var line = played.Zip(staves, (p, of) => of[s].Notes.Select(n => new LullyNote { On = n.On + p.BarLine, Length = n.Length, Pitch = n.Pitch })).SelectMany(notes => notes).ToList();
                PlaceLine(score, channel, line, barStarts);
                lines.Add(line);
            }

            var closes = played.SelectMany(p => p.Strain.Phrases.Select(phrase => (Close: LullyCadences.CloseOf(p.Strain, phrase), p.BarLine, Last: p == played[^1] && phrase == p.Strain.Phrases[^1])))
                .Where(c => c.Close is not null).Select(c => ((ulong)((c.Close!.Value.At + c.BarLine) * ChrononsPerTick), c.Close.Value.Goal, c.Close.Value.Key, c.Close.Value.Kind, c.Last)).ToList();
            LullyCadences.Write(score, channels, closes, music.Tonic);
            HarmonicTensionTags.Place(score, lines.Select(line => line.Where(n => n.Pitch != null)
                    .Select(n => new SoundingNote(n.On * ChrononsPerTick, n.Length * ChrononsPerTick, n.Pitch!.Value.Midi)).ToList()).ToList(),
                ModeOf(music), analyzer: null, "LullyStyle");

            var tree = Tree(music, played);
            score.GenerativeTree = tree;
            return new LullyStylePiece(score, tree, music);
        }

        /// <summary>The piece's key as the tension is measured in it: its tonic and the seven notes of its scale, in minor the natural one.</summary>
        private static ModeContext ModeOf(LullyPiece music)
        {
            // On the line of fifths a major scale is the tonic, one fifth below it and five above; the minor one four below and two above.
            var fifths = Enumerable.Range(music.Minor ? music.Tonic - 4 : music.Tonic - 1, 7);
            static int PitchClass(int f) => ((f * 7 % 12) + 12) % 12;
            return new ModeContext(60 + PitchClass(music.Tonic), fifths.Select(PitchClass).ToImmutableArray());
        }

        /// <summary>The parts of a strain, the dessus with its trills in notes where they are asked for.</summary>
        private static IReadOnlyList<IReadOnlyList<LullyNote>> AsPlayed(Playing playing, LullyTrillWriting trills)
            => trills == LullyTrillWriting.LeftOut ? playing.Strain.Parts
                : playing.Strain.Parts.Select((notes, p) => p == 0 ? LullyTrills.PlayedOut(notes, playing.Strain.Chords, playing.QuartersPerMinute) : notes).ToList();

        /// <summary>Writes one line into its staff: every bar is filled, a note over a bar line is tied, silence is rests.</summary>
        private static void PlaceLine(Composition score, int channel, List<LullyNote> line, long[] barStarts)
        {
            long end = barStarts[^1], at = 0;
            int index = 0;
            foreach (var note in line.Where(n => n.Pitch != null))
            {
                Fill(at, note.On, null);
                Fill(note.On, note.Off, note.Pitch);
                at = note.Off;
            }
            Fill(at, end, null);

            void Fill(long from, long to, LullyPitch? pitch)
            {
                for (long start = from; start < to;)
                {
                    while (barStarts[index + 1] <= start) index++;
                    long measure = barStarts[index], stop = Math.Min(to, barStarts[index + 1]);
                    var bar = score.GetMeasure(index + 1);
                    ChannelEvent placed = pitch is { } p
                        ? new ZyNote((ulong)((start - measure) * ChrononsPerTick), (ulong)((stop - start) * ChrononsPerTick), p.Midi,
                            velocity: 80, channel: channel, sourceKind: EventSourceKind.Generated)
                        {
                            Tie = (start > from ? TieFlags.Left : TieFlags.None) | (stop < to ? TieFlags.Right : TieFlags.None),
                        }
                        : new ZyRest
                        {
                            StartTime = (ulong)((start - measure) * ChrononsPerTick), MetricChronons = (ulong)((stop - start) * ChrononsPerTick),
                            Channel = channel, SourceKind = EventSourceKind.Generated,
                        };
                    placed.MeasureNumber = index + 1;
                    placed.AbsoluteStartTime = (ulong)(start * ChrononsPerTick);
                    bar!.GetChannelBar(channel)!.AddEvent(placed, score);
                    if (placed is ZyNote written) Spell(written, pitch!.Value);
                    start = stop;
                }
            }
        }

        /// <summary>The note gets the letter it was composed with: by its accidental where the key has that
        /// letter for it, else marked as spelled, so the key does not name it again.</summary>
        private static void Spell(ZyNote note, LullyPitch pitch)
        {
            if (Stands()) return;
            note.Accidental = pitch.Alteration > 0 ? Accidental.Sharp : pitch.Alteration < 0 ? Accidental.Flat : Accidental.Natural;
            if (Stands()) return;
            note.Notated = note.Notated.WithPitch(pitch.Letter, pitch.Alteration, pitch.Octave);
            note.IsSpellingManual = true;

            bool Stands() => note.Notated.HasPitch && note.Notated.Letter == pitch.Letter && note.Notated.AccidentalSemitones == pitch.Alteration;
        }

        // ── the tree ────────────────────────────────────────────────────────

        private static readonly string[] OvertureStrains = { "Slow strain", "Fast strain", "Slow close" };

        /// <summary>The piece at the root, its strains toward the surface, their phrases above them. A phrase begins with its upbeat.</summary>
        private static Sheaf Tree(LullyPiece music, List<Playing> played)
        {
            ulong Time(long ticks) => (ulong)(ticks * ChrononsPerTick);
            long end = played[^1].NextBarLine;
            var root = Node(music.Kind, 0, end, "Foundation");
            var strains = new List<Sheaf>();
            for (int s = 0; s < played.Count; s++)
            {
                var (strain, index, time) = (played[s].Strain, played[s].Index, played[s].Time);
                var meter = strain.Meter;
                long barLine = played[s].BarLine;
                // the first strain takes the time before its upbeat with it, the last the time after its end
                long from = s == 0 ? 0 : barLine - meter.Upbeat, to = s == played.Count - 1 ? end : played[s].NextBarLine - meter.Upbeat;
                string name = music.Kind == LullyOvertureWriter.Slow ? OvertureStrains[index] : $"Strain {index + 1}";
                var node = Node(name + (time > 0 ? " again" : ""), from, to, "Strain");
                var phrases = strain.Phrases.Select((phrase, p) => Node(phrase.Name ?? $"Phrase {p + 1}",
                    p == 0 ? from : barLine + (phrase.FirstMeasure * meter.Measure) - meter.Upbeat,
                    p == strain.Phrases.Count - 1 ? to : barLine + ((phrase.FirstMeasure + phrase.Measures) * meter.Measure) - meter.Upbeat, "Phrase")).ToList();
                if (HasOneStrain(music.Kind)) { root.Express(phrases, validateContiguity: true); return root; }
                node.Express(phrases, validateContiguity: true);
                strains.Add(node);
            }
            root.Express(strains, validateContiguity: true);
            return root;

            Sheaf Node(string name, long from, long to, string role) => new() { Name = name, Offset = Time(from), Length = Time(to - from), Role = role };
        }
    }
}
