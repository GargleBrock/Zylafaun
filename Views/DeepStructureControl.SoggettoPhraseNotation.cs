using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using System.Windows.Threading;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Notation;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Help;

namespace Zylafaun.Views
{
    /// <summary>
    /// D508 eleventh amendment (2026-12-25, on each section recording which phrase of the Cantus its
    /// soggetto came from: "Yes, and it should display the phrase in notation on the surface of the
    /// node when it is brought forward"): while a section of the Cantus is as near as a
    /// double-click brings it, its face shows its name at the left and beside it that phrase in
    /// staff notation, the soggetto's notes blue.
    /// <para>It is the nearness that shows it, not the double-click: the neighbouring sections show
    /// theirs as the view is moved to them, and a section reached with the wheel shows its own. The
    /// phrase goes when the view goes back. It is engraved on a thread of its own; until that is
    /// done the face shows the name alone.</para>
    /// <para>Fifteenth amendment (2026-12-26, his "yes, show the voices' phrases in notation too"): a
    /// voice's phrase brought forward shows its own notes in the same way, those of the soggetto
    /// blue. They are the notes that stand in the score now (<see cref="VoicePhraseNotes"/>): an edit
    /// of the score shows here too.</para>
    /// </summary>
    public partial class DeepStructureControl
    {
        /// <summary>How much farther than a double-click leaves the camera a section still shows its phrase.</summary>
        private const double BroughtForwardTolerance = 1.02;

        /// <summary>The share of a section's face, from its left end, that its name has beside the phrase.</summary>
        private const double NameShareOfFace = 0.11;

        /// <summary>The share of the face's height the plate with the phrase covers, and at most of
        /// the view's width; the box's own colour, blue where it is chosen, shows round it.</summary>
        private const double PlateShareOfFace = 0.94;

        /// <summary>The widest picture, in pixels, that WPF lays on a plate as sharp as it was made:
        /// a wider one is made narrower first, and its notes blur. The plate of a section on a
        /// screen set to 225 % is nearly twice as wide, so its picture is made in rows, one under the
        /// other, and the plate shows the rows side by side.</summary>
        private const double WidestSharpPicture = 2000;

        /// <summary>A phrase's picture for the room its section has now. Until it is engraved,
        /// <see cref="Picture"/> is the one made for the room before, where there was one.</summary>
        private sealed class PhraseOnFace
        {
            public required int Width, Height;
            public EngravedPhrase? Picture;
            /// <summary>True once the section has another room: the engraving, if it has not begun, is left out.</summary>
            public volatile bool Outdated;
        }

        private readonly Dictionary<INotatedPhrase, PhraseOnFace> _phrasePictures = new();

        /// <summary>The last engraving asked for; the next begins when it is done.</summary>
        private Task _phraseEngraving = Task.CompletedTask;

        /// <summary>The tree the pictures belong to; another tree lets them go.</summary>
        private DeepStructureNode? _phrasePicturesOf;

        /// <summary>The section of the Cantus that <paramref name="node"/> is, as the plan recorded it,
        /// where its soggetto's phrase is recorded with it; null for any other node.</summary>
        private PlanSectionRecord? SectionWithPhrase(DeepStructureNode node)
        {
            if (_rootNode is null || CantusTrunk.SectionNumberOf(_rootNode, node) is not (> 0 and var number)) return null;
            return CantusTrunk.Of(_rootNode)?.PlanSections?.FirstOrDefault(s => s.Number == number) is { SoggettoPhrase.Notes.Count: > 0 } section
                ? section : null;
        }

        /// <summary>The phrase a node's face shows when it is brought forward, and where in the piece
        /// it begins; with the section, where the node is a section of the Cantus. Null for a node
        /// that shows its name alone.</summary>
        private (INotatedPhrase Phrase, ulong Start, PlanSectionRecord? Section)? PhraseOf(DeepStructureNode node)
        {
            // The times of a tree made for a passage are counted from the passage's start.
            ulong passage = _rootNode?.Generator?.PassageStart ?? 0;
            if (SectionWithPhrase(node) is { SoggettoPhrase: { } its } section) return (its, passage + section.Start, section);
            return VoicePhraseOf(node) is { } phrase ? (phrase, phrase.Notes[0].Start, null) : null;
        }

        /// <summary>What a label whose face shows a phrase carries as its tag: the phrase, where in the
        /// piece it begins, and the section, where the node is one; where the notes' white ground
        /// begins, as a share of the label's width; and for the mark of the note that sounds, where
        /// each note stands along the label, in pixels, and the canvas under the notes in each of the
        /// label's rows.</summary>
        private sealed record NotesOnLabel(INotatedPhrase Phrase, ulong Start, PlanSectionRecord? Section, double From,
            IReadOnlyList<IReadOnlyList<WrittenNotePlace>> NotePlaces, IReadOnlyList<Canvas> UnderNotes);

        /// <summary>The phrase playing and which of its notes sounds, counted from 0; null where none does.</summary>
        private (INotatedPhrase Phrase, int Note)? _soundingNote;

        /// <summary>
        /// D508 thirteenth amendment (2026-12-25, his "yes, mark the note that is sounding"): the
        /// ground behind this note, on the face of the node that shows its phrase, is teal; all
        /// the written parts of a tied note take it together. With null no note is marked.
        /// </summary>
        public void MarkSoundingNote((INotatedPhrase Phrase, int Note)? note)
        {
            if (Equals(note, _soundingNote)) return;
            _soundingNote = note;
            foreach (var label in _labelContainerByNode.Values)
                if (label.Tag is NotesOnLabel notes) MarkSoundingNoteOn(notes);
        }

        private void MarkSoundingNoteOn(NotesOnLabel notes)
        {
            foreach (var canvas in notes.UnderNotes) canvas.Children.Clear();
            if (_soundingNote is not var (phrase, note) || !ReferenceEquals(phrase, notes.Phrase) || note >= notes.NotePlaces.Count) return;
            foreach (var place in notes.NotePlaces[note])
                for (int row = 0; row < notes.UnderNotes.Count; row++)
                {
                    var canvas = notes.UnderNotes[row];
                    double left = place.Left - row * canvas.Width, right = place.Right - row * canvas.Width;
                    if (right <= 0 || left >= canvas.Width) continue;
                    var ground = new Rectangle { Fill = TwoOctavePianoRollControl.PlayingNoteBrush, Width = right - left, Height = canvas.Height };
                    Canvas.SetLeft(ground, left);
                    canvas.Children.Add(ground);
                }
        }

        public sealed class PhraseSoundEventArgs(INotatedPhrase? phrase, ulong start) : EventArgs
        {
            /// <summary>The phrase to play, or to end where it is the one sounding; null ends any.</summary>
            public INotatedPhrase? Phrase { get; } = phrase;

            /// <summary>Where in the piece it begins: a phrase of the Cantus, where the section that shows it does.</summary>
            public ulong Start { get; } = start;
        }

        /// <summary>
        /// D508 twelfth amendment (2026-12-25, his "when I click on the representation of the score,
        /// have it play"): raised by a left click on the notes a node's face shows, with their
        /// phrase; and with none by a left click anywhere else, and when another tree is shown.
        /// </summary>
        public event EventHandler<PhraseSoundEventArgs>? PhraseSoundRequested;

        /// <summary>Asks for the sound a plain left click at <paramref name="pos"/> calls for. A click
        /// with Ctrl, Shift or Alt held is for selecting and isolating, and plays nothing.</summary>
        private void RequestPhraseSoundAt(Point pos)
        {
            var notes = Keyboard.Modifiers == ModifierKeys.None && NotesAt(HitTestNodeOrLabel(pos), pos) is { } at && at.Along >= at.Notes.From
                ? at.Notes : null;
            PhraseSoundRequested?.Invoke(this, new PhraseSoundEventArgs(notes?.Phrase, notes?.Start ?? 0));
        }

        /// <summary>The notes on the face of <paramref name="hit"/>, the node under the pointer, and
        /// how far along its label the pointer stands, from 0 to 1; null where its face shows none.</summary>
        private (NotesOnLabel Notes, double Along)? NotesAt(DeepStructureNode? hit, Point pos) =>
            hit is not null && _labelContainerByNode.TryGetValue(hit, out var container) && container.Tag is NotesOnLabel notes
            && LabelAt(pos) is { } label && ReferenceEquals(label.Node, hit) ? (notes, label.Along) : null;

        /// <summary>
        /// D508 fourteenth amendment (2026-12-25, his "Hovering over the blue notes should open a
        /// little explanatory window that explains it"): the pointer has moved over
        /// <paramref name="hit"/>. From the first of the blue notes to the last, at any height on the
        /// face, it is on them, and their help card is put beside them. Where a voice's phrase has two
        /// statements of the soggetto, each has its own place.
        /// </summary>
        private void PointerAtSoggetto(DeepStructureNode? hit, Point pos)
        {
            if (NotesAt(hit, pos) is not { } at
                || SoggettoPlaces(at.Notes).Where(p => at.Along >= p.From && at.Along <= p.To).Take(1).ToList() is not [var place])
            {
                PointerLeftSoggetto();
                return;
            }
            var blue = at.Notes.Section is not { } section ? soggettoNotesOfAVoice
                : section.NoVoiceEntersWithSoggetto ? soggettoNotesNoVoiceEntersWith : soggettoNotes;
            foreach (var other in BlueNotes)
                if (!ReferenceEquals(other, blue)) HelpCard.SetPointerIsOnDrawn(other, false);

            var label = _labelVisualByNode[hit!];
            var plate = label.Geometry.Bounds;
            var toView = label.TransformToAncestor(viewport);
            Point InView(double along, double y) => toView.Transform(new Point3D(plate.X + plate.SizeX * along, y, 0));
            var stands = Rect.Intersect(new Rect(viewport.RenderSize),
                new Rect(InView(place.From, plate.Y), InView(place.To, plate.Y + plate.SizeY)));
            if (stands.IsEmpty) return;
            var margin = new Thickness(stands.X, stands.Y, 0, 0);
            if (HelpCard.GetPointerIsOnDrawn(blue))
            {
                if (blue.Margin == margin) return;
                HelpCard.SetPointerIsOnDrawn(blue, false);   // come straight from other blue notes
            }
            blue.Margin = margin;
            (blue.Width, blue.Height) = (stands.Width, stands.Height);
            HelpCard.SetPointerIsOnDrawn(blue, true);
        }

        /// <summary>Where the blue notes begin and end along their label, from 0 to 1: one place for
        /// each run of them.</summary>
        private static IEnumerable<(double From, double To)> SoggettoPlaces(NotesOnLabel notes)
        {
            double all = notes.UnderNotes.Sum(canvas => canvas.Width);
            for (int first = 0; first < notes.NotePlaces.Count; first++)
            {
                if (!notes.Phrase.IsOfTheSoggetto(first)) continue;
                int next = first + 1;
                while (next < notes.NotePlaces.Count && notes.Phrase.IsOfTheSoggetto(next)) next++;
                var places = notes.NotePlaces.Skip(first).Take(next - first).SelectMany(note => note).ToList();
                if (places.Count > 0 && all > 0) yield return (places.Min(p => p.Left) / all, places.Max(p => p.Right) / all);
                first = next;
            }
        }

        /// <summary>The elements that carry the blue notes' help cards.</summary>
        private Border[] BlueNotes => new[] { soggettoNotes, soggettoNotesNoVoiceEntersWith, soggettoNotesOfAVoice };

        private void PointerLeftSoggetto()
        {
            foreach (var blue in BlueNotes) HelpCard.SetPointerIsOnDrawn(blue, false);
        }

        /// <summary>A press on the blue notes takes their card away, as a press on a control does its card.</summary>
        private void SoggettoPressed()
        {
            foreach (var blue in BlueNotes)
                if (HelpCard.GetPointerIsOnDrawn(blue)) HelpCard.DrawnThingUsed(blue);
        }

        /// <summary>True where the camera faces this place from no farther than a double-click leaves it.</summary>
        private bool IsBroughtForward(Point3D faceCenter)
        {
            if (viewport?.Camera is not PerspectiveCamera camera) return false;
            var look = camera.LookDirection;
            if (look.LengthSquared < 1e-12) return false;
            look.Normalize();
            return Vector3D.DotProduct(faceCenter - camera.Position, look) is > 0 and var distance
                   && distance <= FarthestDoubleClickDistance * BroughtForwardTolerance;
        }

        /// <summary>
        /// Gives a node brought forward the label with its phrase. False where the node has none,
        /// or its phrase is not engraved yet: the caller makes the label with the name alone,
        /// and this one takes its place when the phrase is there.
        /// </summary>
        private bool TryAddLabelWithPhrase(DrawnShape shape, double frontFaceZ)
        {
            // Not during a glide: the tree is then drawn again at every step.
            var place = new Point3D(shape.Center.X, shape.Center.Y, frontFaceZ);
            if (_isExpandingTree || shape.IsSphere || !IsBroughtForward(place) || PhraseOf(shape.Node) is not var (phrase, start, section)) return false;

            var (ux, uy) = UnitsPerPixelAt(place);
            double margin = shape.BoxHeight * (1 - PlateShareOfFace);
            // A node wider than the view runs off both sides of it: the plate stays in the
            // middle, as wide as the view shows whole.
            double plateWidth = Math.Min(DrawnWidth(shape) - margin, ux * viewport.ActualWidth * PlateShareOfFace);
            double plateHeight = shape.BoxHeight - margin;
            if (plateWidth <= plateHeight) return false;
            // One pixel of the picture for each pixel of the screen, whatever the screen's scale.
            double screen = VisualTreeHelper.GetDpi(this).DpiScaleX;
            var (width, height) = LabelPixelSize(plateWidth, plateHeight, ux / screen, uy / screen);
            int rows = (int)Math.Ceiling(width / WidestSharpPicture), rowWidth = (int)Math.Round(width / rows), rowHeight = (int)Math.Round(height);
            double nameWidth = width * NameShareOfFace, inset = height * 0.06;
            double roomLeft = nameWidth + 3 * inset;
            int roomWidth = (int)(rows * rowWidth - roomLeft - inset), roomHeight = (int)(height - 2 * inset);
            if (PhrasePicture(shape.Node, phrase, roomWidth, roomHeight) is not var (picture, places)) return false;

            // As it was engraved, one for one; only the picture of the size before is fitted in.
            double fit = Math.Min(roomWidth / (double)picture.PixelWidth, roomHeight / (double)picture.PixelHeight);
            if (Math.Abs(fit - 1) < 0.03) fit = 1;
            double shownWidth = picture.PixelWidth * fit, shownHeight = picture.PixelHeight * fit;
            double left = Math.Round(roomLeft + (roomWidth - shownWidth) / 2), top = Math.Round((rowHeight - shownHeight) / 2);

            double ground = Math.Round(nameWidth + 2 * inset);
            var folded = new StackPanel();
            var underNotes = new List<Canvas>();
            for (int row = 0; row < rows; row++)
            {
                var part = new Canvas { Width = rowWidth, Height = rowHeight, ClipToBounds = true };
                void Put(FrameworkElement element, double x, double y, double w, double h)
                {
                    (element.Width, element.Height) = (w, h);
                    Canvas.SetLeft(element, x - row * rowWidth);
                    Canvas.SetTop(element, y);
                    part.Children.Add(element);
                }
                Put(new Viewbox
                {
                    Child = new TextBlock { Text = shape.LabelText, FontWeight = FontWeights.Bold, Foreground = Brushes.Black },
                }, inset, inset, nameWidth, rowHeight - 2 * inset);
                // White under the notes in every colour the label takes.
                Put(new Border { Background = Brushes.White }, ground, 0, rows * rowWidth - ground, rowHeight);
                var under = new Canvas();
                underNotes.Add(under);
                Put(under, row * rowWidth, 0, rowWidth, rowHeight);
                Put(new Image { Source = picture, Stretch = Stretch.Fill }, left, top, shownWidth, shownHeight);
                folded.Children.Add(part);
            }
            // The ground of a sounding note passes its ink by a little on each side.
            double beside = rowHeight * 0.02;
            var notes = new NotesOnLabel(phrase, start, section, ground / (rows * rowWidth),
                places.Select(note => note.Select(p => new WrittenNotePlace(left + p.Left * fit - beside, left + p.Right * fit + beside)).ToList()).ToList(), underNotes);
            MarkSoundingNoteOn(notes);
            var container = new Border
            {
                Background = Brushes.White, IsHitTestVisible = false, Width = rowWidth, Height = rows * rowHeight, Child = folded,
                Tag = notes,
            };
            AddLabelVisual(shape.Node, container, FoldedPlateMesh(plateWidth, plateHeight, rows), place);
            return true;
        }

        /// <summary>A plate that shows a picture's rows side by side, the first at its left end.</summary>
        internal static MeshGeometry3D FoldedPlateMesh(double plateWidth, double height, int rows)
        {
            var mesh = new MeshGeometry3D();
            for (int row = 0; row < rows; row++)
            {
                double left = plateWidth * row / rows - plateWidth / 2, right = plateWidth * (row + 1) / rows - plateWidth / 2;
                double top = row / (double)rows, bottom = (row + 1) / (double)rows;
                int first = mesh.Positions.Count;
                foreach (var (x, y, u, v) in new[] { (left, -height / 2, 0.0, bottom), (right, -height / 2, 1.0, bottom), (right, height / 2, 1.0, top), (left, height / 2, 0.0, top) })
                {
                    mesh.Positions.Add(new Point3D(x, y, 0));
                    mesh.TextureCoordinates.Add(new Point(u, v));
                }
                foreach (int corner in new[] { 0, 1, 2, 0, 2, 3 }) mesh.TriangleIndices.Add(first + corner);
            }
            return mesh;
        }

        /// <summary>The phrase's picture for this room, or the one made for the room before while
        /// this one is being engraved; null where there is none yet.</summary>
        private EngravedPhrase? PhrasePicture(DeepStructureNode node, INotatedPhrase phrase, int width, int height)
        {
            if (width < 1 || height < 1) return null;
            if (_phrasePictures.TryGetValue(phrase, out var before))
            {
                if (before.Width == width && before.Height == height) return before.Picture;
                before.Outdated = true;
            }

            var wanted = _phrasePictures[phrase] = new PhraseOnFace { Width = width, Height = height, Picture = before?.Picture };
            var mode = _rootNode?.PieceMode;
            PhraseEngraver.MakeReady();
            _phraseEngraving = _phraseEngraving.ContinueWith(_ =>
            {
                if (wanted.Outdated) return;
                EngravedPhrase? engraved = null;
                string? failure = null;
                try { engraved = PhraseEngraver.Engrave(phrase, mode, width, height); }
                catch (Exception e) { failure = e.GetBaseException().Message; }
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => ShowEngraved(node, wanted, engraved, failure));
            }, TaskScheduler.Default);
            return wanted.Picture;
        }

        private void ShowEngraved(DeepStructureNode node, PhraseOnFace wanted, EngravedPhrase? engraved, string? failure)
        {
            if (failure is not null)
                TraceLogger.LogInspectorEvent("Navigator", $"The phrase of {node.Name} could not be engraved for its face: {failure}");
            if (engraved is null || wanted.Outdated) return;
            wanted.Picture = engraved;
            MakeLabelAgain(node);
        }

        /// <summary>The node may have gone since, or show no label.</summary>
        private void MakeLabelAgain(DeepStructureNode node)
        {
            if (!_drawnNodes.TryGetValue(node, out var shape) || !_labelContainerByNode.ContainsKey(node)) return;
            RemoveLabelOf(node);
            AddLabelOf(shape);
        }

        /// <summary>To be called when the tree may be another one: its phrases are not kept for the next.</summary>
        private void ForgetPhrasesOfAnotherTree()
        {
            if (ReferenceEquals(_phrasePicturesOf, _rootNode)) return;
            ForgetPhrasePictures();
            ForgetVoicePhrases();
            _phrasePicturesOf = _rootNode;
        }

        private void ForgetPhrasePictures()
        {
            foreach (var picture in _phrasePictures.Values) picture.Outdated = true;
            _phrasePictures.Clear();
        }

        /// <summary>For the tests: the phrase picture a node's face shows now; null where it shows its name alone.</summary>
        internal BitmapSource? PhraseShownOn(DeepStructureNode node) =>
            _labelContainerByNode.TryGetValue(node, out var label) ? PhraseIn(label) : null;

        /// <summary>For the tests: where the left and the right end of a node's label stand in the view, in pixels.</summary>
        internal (double Left, double Right) LabelPlateOnScreen(DeepStructureNode node)
        {
            var label = _labelVisualByNode[node];
            var plate = label.Geometry.Bounds;
            var toView = label.TransformToAncestor(viewport);
            double At(double x) => toView.Transform(new Point3D(x, 0, 0)).X;
            return (At(plate.X), At(plate.X + plate.SizeX));
        }

        /// <summary>For the tests: where the marked grounds on a node's face stand, as shares of its
        /// label's width from the left end; none where no note on it is marked.</summary>
        internal IReadOnlyList<(double Left, double Right)> MarkedOn(DeepStructureNode node)
        {
            if (!_labelContainerByNode.TryGetValue(node, out var label) || label.Tag is not NotesOnLabel notes) return Array.Empty<(double, double)>();
            double all = notes.UnderNotes.Sum(c => c.Width);
            return notes.UnderNotes.SelectMany((canvas, row) => canvas.Children.OfType<Rectangle>()
                .Select(m => ((Canvas.GetLeft(m) + row * canvas.Width) / all, (Canvas.GetLeft(m) + m.Width + row * canvas.Width) / all))).ToList();
        }

        private static BitmapSource? PhraseIn(Border label) =>
            label.Child is StackPanel { Children: [Canvas part, ..] } ? part.Children.OfType<Image>().FirstOrDefault()?.Source as BitmapSource : null;
    }
}
