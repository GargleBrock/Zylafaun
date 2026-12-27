using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using AtColor = AlphaTab.Model.Color;
using AtNote = AlphaTab.Model.Note;
using AtRenderArgs = AlphaTab.Rendering.RenderFinishedEventArgs;
using AtScore = AlphaTab.Model.Score;
using AtScoreRenderer = AlphaTab.Rendering.ScoreRenderer;
using AtSettings = AlphaTab.Settings;
using AtSkiaImage = AlphaTab.Platform.Skia.AlphaSkiaBridge.AlphaSkiaImage;

namespace Zylafaun.Services.Notation
{
    /// <summary>Where one written note stands in its picture, in pixels from the picture's left end:
    /// its head with its stem, its flag and its accidental.</summary>
    public readonly record struct WrittenNotePlace(double Left, double Right);

    /// <summary>A phrase's picture. <paramref name="NotePlaces"/> has one entry for each note of the
    /// phrase, in the phrase's order: the places of its written parts, more than one where it is tied.</summary>
    public sealed record EngravedPhrase(BitmapSource Picture, IReadOnlyList<IReadOnlyList<WrittenNotePlace>> NotePlaces);

    /// <summary>
    /// D508 eleventh amendment (2026-12-25, his "it should display the phrase in notation on the
    /// surface of the node when it is brought forward"): a phrase of the Cantus as one line of
    /// staff notation, a picture with nothing round the ink. The notes stand in bars of four
    /// crotchets, where they stand in the Cantus; the first bar and the last hold the phrase's
    /// own notes only. A voice's phrase (fifteenth amendment) stands in the score's own measures.
    /// The mode's letter stands after the clef as it does in the Notation tab, and the soggetto's
    /// notes are blue.
    /// <para>Runs on the calling thread and touches no window: the caller chooses a thread that
    /// may wait.</para>
    /// </summary>
    public static class PhraseEngraver
    {
        /// <summary>The colour of the soggetto's notes, dark enough to read on white.</summary>
        internal static readonly Color SoggettoColor = Color.FromRgb(0x00, 0x4F, 0xD6);

        /// <summary>How closely the notes are set, 1 the engraver's own spacing: the first at which
        /// the line fills the height given is taken, else the last.</summary>
        private static readonly double[] Spacings = { 1.0, 0.75, 0.5 };

        /// <summary>Phrases are engraved one at a time.</summary>
        private static readonly object OneAtATime = new();

        // The engraver reads the measures of its music font into one list for the whole program the
        // first time any of its settings are made, with nothing to keep two threads apart: made on
        // two at once, both failed with "Collection was modified", and the sections kept their names.
        private static readonly Lazy<AtSettings> FirstSettings = new(() => new AtSettings());

        /// <summary>To be called on the window's thread, where the Notation tab makes its settings,
        /// before the first phrase is engraved on another.</summary>
        public static void MakeReady() => _ = FirstSettings.Value;

        /// <summary>
        /// The phrase as large as it can stand in <paramref name="pixelWidth"/> by
        /// <paramref name="pixelHeight"/>; null where it has no notes or cannot be engraved.
        /// </summary>
        public static EngravedPhrase? Engrave(INotatedPhrase phrase, PieceModeRecord? mode, int pixelWidth, int pixelHeight)
        {
            if (phrase is null) throw new ArgumentNullException(nameof(phrase));
            if (phrase.Notes.Count == 0 || pixelWidth < 1 || pixelHeight < 1) return null;
            MakeReady();
            lock (OneAtATime) return EngraveAlone(phrase, mode, pixelWidth, pixelHeight);
        }

        private static EngravedPhrase? EngraveAlone(INotatedPhrase phrase, PieceModeRecord? mode, int pixelWidth, int pixelHeight)
        {
            Inked? tried = null;
            Inked? Rendered(double scale, double s)
            {
                var (score, notes) = Build(phrase, mode);
                return Render(score, notes, scale, s);
            }
            double spacing = Spacings[0];
            foreach (double s in Spacings)
            {
                spacing = s;
                tried = Rendered(1.0, s);
                if (tried is null) return null;
                if (tried.Width * (double)pixelHeight <= tried.Height * (double)pixelWidth) break;
            }

            // Engraved again at the size it is shown at, so that its lines are as sharp as the
            // screen allows; what rounding adds is taken off by the caller's even scaling.
            double grow = Math.Min(pixelWidth / (double)tried!.Width, pixelHeight / (double)tried.Height);
            var picture = Rendered(grow, spacing) ?? tried;
            var bitmap = BitmapSource.Create(picture.Width, picture.Height, 96, 96, PixelFormats.Pbgra32, null, picture.Pixels, picture.Width * 4);
            bitmap.Freeze();
            return new EngravedPhrase(bitmap, picture.NotePlaces);
        }

        /// <summary>The phrase as bars of notes and rests, the soggetto's notes coloured; and the
        /// written parts of each of the phrase's notes.</summary>
        internal static (AtScore Score, List<List<AtNote>> Notes) Build(INotatedPhrase phrase, PieceModeRecord? mode)
        {
            var (measures, written) = Bars(phrase);
            var letters = LettersOf(mode);
            var map = new NotationBuildMap();
            var score = CompositionToAlphaTab.Build(measures, new[] { 0 }, map: map, lettersForBar: letters is null ? null : (_, _) => letters);
            var blue = new AtColor(SoggettoColor.R, SoggettoColor.G, SoggettoColor.B, 255);
            NotationNoteColoring.Apply(map, written.Where((_, i) => phrase.IsOfTheSoggetto(i)).SelectMany(n => n).ToDictionary(n => n, _ => blue));

            // The engraver ends its last bar with the heavy line that ends a piece; the phrase is
            // not the Cantus's end. It takes an ordinary bar line, or none where it ends inside a bar.
            var last = phrase.Notes[^1];
            score.Tracks[0].Staves[0].Bars[^1].BarLineRight =
                last.Start + last.Length == measures[^1].EndTime
                    ? AlphaTab.Model.BarLineStyle.Regular : AlphaTab.Model.BarLineStyle.None;
            return (score, written.Select(parts => parts.SelectMany(map.NotesFor).ToList()).ToList());
        }

        /// <summary>
        /// The bars from the one the phrase begins in to the one it ends in, each note cut into
        /// written values tied across the bar lines, and each rest between two notes; nothing
        /// before the first note or after the last. With them, each note's written parts, in the
        /// phrase's order.
        /// </summary>
        internal static (List<Measure> Measures, List<List<ZyNote>> Written) Bars(INotatedPhrase phrase)
        {
            var notes = phrase.Notes;
            ulong end = notes.Max(n => n.Start + Math.Max(1UL, n.Length));
            var measures = new List<Measure>();
            void AddMeasure(ulong start, ulong length, int beats, int unit)
            {
                var measure = new Measure(measures.Count + 1, 1, beats, unit) { StartTime = start, Duration = length };
                measure.SetChannelBar(0, new ChannelBar_Voice(0, measures.Count + 1));
                measures.Add(measure);
            }
            foreach (var (start, length, time) in phrase.Measures ?? Array.Empty<(ulong, ulong, TimeSignature)>())
                AddMeasure(start, length, time.BeatsPerMeasure, time.BeatUnit);
            ulong whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            for (ulong at = measures.Count > 0 ? measures[^1].EndTime : notes[0].Start / whole * whole; at < end; at += whole)
                AddMeasure(at, whole, 4, 4);

            // Calls write(start in its bar, length, first piece, last piece) for each written value.
            void Pieces(ulong from, ulong to, Func<ulong, ulong, bool, bool, ChannelEvent> write)
            {
                for (ulong at = from; at < to;)
                {
                    var measure = measures.Last(m => m.StartTime <= at);
                    foreach (ulong piece in StreamPush.GlyphPieces(at - measure.StartTime, Math.Min(to, measure.EndTime) - at))
                    {
                        var made = write(at - measure.StartTime, piece, at == from, at + piece == to);
                        ((ChannelBar_Voice)measure.GetChannelBar(0)!).AddEventDirect(made);
                        at += piece;
                    }
                }
            }

            var written = new List<List<ZyNote>>();
            ulong reached = notes[0].Start;
            foreach (var note in notes)
            {
                var parts = new List<ZyNote>();
                written.Add(parts);
                if (note.Start > reached)
                    Pieces(reached, note.Start, (at, length, _, _) => new ZyRest(at, length, 0, EventSourceKind.Generated)
                    {
                        MetricLength = Duration.WrittenValueFor(length),
                    });
                Pieces(note.Start, note.Start + Math.Max(1UL, note.Length), (at, length, isFirst, isLast) =>
                {
                    var made = new ZyNote(at, length, note.Pitch, 80, 0, EventSourceKind.Generated)
                    {
                        MetricLength = Duration.WrittenValueFor(length),
                    };
                    made.Tie = (isFirst ? TieFlags.None : TieFlags.Left) | (isLast ? TieFlags.None : TieFlags.Right);
                    parts.Add(made);
                    return made;
                });
                reached = Math.Max(reached, note.Start + note.Length);
            }
            return (measures, written);
        }

        /// <summary>The staff letters of the mode the piece was composed in, with the letter that
        /// stands in the key signature's place; null where the record names no such mode.</summary>
        internal static StaffLetterMap? LettersOf(PieceModeRecord? mode)
        {
            if (mode is null || string.IsNullOrWhiteSpace(mode.Mode)) return null;
            const string plagalName = "Hypo";
            bool plagal = mode.Mode.StartsWith(plagalName, StringComparison.Ordinal);
            string name = plagal && mode.Mode.Length > plagalName.Length
                ? char.ToUpperInvariant(mode.Mode[plagalName.Length]) + mode.Mode[(plagalName.Length + 1)..]
                : mode.Mode;
            int final = Array.IndexOf(PitchClassNames, mode.Final);
            if (final < 0 || !IdiomSignature.IsLetteredMode(name)) return null;
            return StaffLetterMap.ForSignature(IdiomSignature.FromKey(new KeySignature(final, name), plagal ? ModeAmbitus.Plagal : ModeAmbitus.Authentic));
        }

        // The names the record gives a final (CounterpointAssetAdapter.ReadModeName).
        private static readonly string[] PitchClassNames = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };

        /// <summary>A picture cut to its ink: premultiplied blue, green, red, alpha.</summary>
        private sealed record Inked(int Width, int Height, byte[] Pixels, IReadOnlyList<IReadOnlyList<WrittenNotePlace>> NotePlaces);

        /// <summary>One endless line of the score, cut to its ink; null where nothing was drawn.</summary>
        private static Inked? Render(AtScore score, List<List<AtNote>> notes, double scale, double spacing)
        {
            var settings = new AtSettings();
            settings.Display.Scale = scale;
            settings.Display.StretchForce = spacing;
            settings.Display.LayoutMode = AlphaTab.LayoutMode.Horizontal;
            // The line in one part: a tie from one part to the next is cut at the join.
            settings.Display.BarCountPerPartial = 10_000;
            settings.Player.PlayerMode = AlphaTab.PlayerMode.Disabled;
            settings.Core.EnableLazyLoading = false;
            settings.Core.IncludeNoteBounds = true;
            var elements = settings.Notation.Elements;
            foreach (var element in new[]
                     {
                         AlphaTab.NotationElement.ScoreTitle, AlphaTab.NotationElement.ScoreSubTitle, AlphaTab.NotationElement.ScoreArtist,
                         AlphaTab.NotationElement.ScoreAlbum, AlphaTab.NotationElement.ScoreWords, AlphaTab.NotationElement.ScoreMusic,
                         AlphaTab.NotationElement.ScoreWordsAndMusic, AlphaTab.NotationElement.ScoreCopyright,
                         AlphaTab.NotationElement.TrackNames, AlphaTab.NotationElement.EffectDynamics, AlphaTab.NotationElement.BarNumber,
                     })
                elements.Set(element, false);
            settings.Display.Resources.StaffLineColor = new AtColor(0, 0, 0, 255);

            var renderer = new AtScoreRenderer(settings) { Width = 1000 };
            var parts = new List<(double X, double Y, double Width, int PixelWidth, int PixelHeight, byte[] Pixels)>();
            Exception? failed = null;
            renderer.Error.On(e => failed ??= e);
            renderer.PartialLayoutFinished.On(a =>
            {
                if (a.FirstMasterBarIndex >= 0) EngravedModeLetters.Apply(renderer, score, a.FirstMasterBarIndex, a.LastMasterBarIndex);
            });
            renderer.PartialRenderFinished.On(a =>
            {
                // The title block and the line "rendered by alphaTab" hold no bar.
                var (width, height, pixels) = PixelsOf(a);
                if (pixels is not null && a.FirstMasterBarIndex >= 0) parts.Add((a.X, a.Y, a.Width, width, height, pixels));
            });
            var places = new Dictionary<AtNote, WrittenNotePlace>();
            try
            {
                renderer.RenderScore(score, new List<double> { 0 });
                foreach (var drawn in NotationClickTarget.EnumerateNoteBounds(renderer.BoundsLookup))
                {
                    var (head, whole) = (drawn.NoteHeadBounds, drawn.BeatBounds?.VisualBounds ?? drawn.NoteHeadBounds);
                    places[drawn.Note] = new WrittenNotePlace(Math.Min(head.X, whole.X), Math.Max(head.X + head.W, whole.X + whole.W));
                }
            }
            finally { renderer.Destroy(); }
            if (failed is not null) throw new InvalidOperationException("The phrase could not be engraved.", failed);
            return parts.Count == 0 ? null
                : JoinedAndCut(parts, notes.Select(n => n.Where(places.ContainsKey).Select(part => places[part]).ToList()).ToList());
        }

        private static (int Width, int Height, byte[]? Pixels) PixelsOf(AtRenderArgs a)
        {
            if (a.RenderResult is not AtSkiaImage bridge) return default;
            try
            {
                var image = bridge.Image;
                return image.Width > 0 && image.Height > 0 ? (image.Width, image.Height, image.ReadPixels()) : default;
            }
            finally { bridge.Dispose(); }
        }

        /// <summary>The parts of the line side by side, cut to the ink. The engine draws a part with
        /// more pixels than its measure where another view has set it to a finer screen: the parts'
        /// places, and the notes', are taken in the same proportion.</summary>
        private static Inked? JoinedAndCut(IReadOnlyList<(double X, double Y, double Width, int PixelWidth, int PixelHeight, byte[] Pixels)> parts,
            IEnumerable<IReadOnlyList<WrittenNotePlace>> notePlaces)
        {
            double fine = Math.Max(1.0, Math.Round(parts[0].PixelWidth / Math.Max(1.0, parts[0].Width) * 100) / 100);
            double left = parts.Min(p => p.X), top = parts.Min(p => p.Y);
            var places = parts.Select(p => (X: (int)Math.Round((p.X - left) * fine), Y: (int)Math.Round((p.Y - top) * fine), p.PixelWidth, p.PixelHeight, p.Pixels)).ToList();
            int width = places.Max(p => p.X + p.PixelWidth), height = places.Max(p => p.Y + p.PixelHeight);
            var whole = new byte[checked(width * height * 4)];
            foreach (var p in places)
                for (int y = 0; y < p.PixelHeight; y++)
                    for (int x = 0; x < p.PixelWidth; x++)
                    {
                        int from = (y * p.PixelWidth + x) * 4, to = ((p.Y + y) * width + p.X + x) * 4;
                        if (p.Pixels[from + 3] > whole[to + 3]) Buffer.BlockCopy(p.Pixels, from, whole, to, 4);
                    }

            int minX = width, minY = height, maxX = -1, maxY = -1;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    if (whole[(y * width + x) * 4 + 3] == 0) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            if (maxX < 0) return null;
            int inkWidth = maxX - minX + 1, inkHeight = maxY - minY + 1;
            var ink = new byte[inkWidth * inkHeight * 4];
            for (int y = 0; y < inkHeight; y++)
                Buffer.BlockCopy(whole, ((minY + y) * width + minX) * 4, ink, y * inkWidth * 4, inkWidth * 4);
            double InInk(double x) => (x - left) * fine - minX;
            return new Inked(inkWidth, inkHeight, ink,
                notePlaces.Select(note => note.Select(p => new WrittenNotePlace(InInk(p.Left), InInk(p.Right))).ToList()).ToList());
        }
    }
}
