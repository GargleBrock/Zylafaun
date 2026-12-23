using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Views;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D493: the Navigator never shows the surface itself. A branch that reaches a note
    /// ends in a small sphere with no box and no label; a click on the sphere selects that
    /// note in the Piano Roll (and so in an open Notation window).
    /// </summary>
    public class NavigatorSurfaceSphereTests
    {
        private static long W => (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        [Fact]
        public void Each_composed_note_event_finds_the_note_the_assembler_made_of_it()
        {
            // Voice A: a note across the bar line (split in two, tied), and a unison with B
            // that nothing on the notes tells apart — same start, pitch, role, provenance.
            var a = new List<VoiceEvent>
            {
                new(0, W / 2, 67),
                new(W / 2, W, 69),                 // crosses the bar line at W
                new(3 * W / 2, W / 2, 64),
            };
            var b = new List<VoiceEvent>
            {
                new(0, W, 60),
                new(W, W / 2, 62),
                new(3 * W / 2, W / 2, 64),         // A's last note, in unison
            };
            var assembled = PieceAssembler.AssembleBareVoices(new[] { ("A", (IReadOnlyList<VoiceEvent>)a), ("B", b) }, "Lookup");

            Assert.Equal(assembled.VoiceChannelIndices[0], ComposedNoteLookup.ChannelOf(assembled.Composition, a));
            Assert.Equal(assembled.VoiceChannelIndices[1], ComposedNoteLookup.ChannelOf(assembled.Composition, b));

            for (int v = 0; v < 2; v++)
            {
                var voice = v == 0 ? a : b;
                foreach (var ev in voice)
                {
                    var note = ComposedNoteLookup.NoteOf(assembled.Composition, ev, voice);
                    Assert.NotNull(note);
                    Assert.Equal((ulong)ev.StartChronons, note!.AbsoluteStartTime);
                    Assert.Equal(ev.Pitch, note.MidiNoteNum);
                    Assert.Equal(assembled.VoiceChannelIndices[v], note.Channel);
                }
            }

            // A note no longer in the score is not found.
            Assert.Null(ComposedNoteLookup.NoteOf(assembled.Composition, new VoiceEvent(W / 4, W / 4, 61)));
        }

        [Fact]
        public void A_composed_piece_tree_leaves_each_lead_to_their_own_note_in_their_own_voice()
        {
            var cf = StoreCfTestSource.FirstWellFormedMetricCf();
            if (cf is null) return; // self-skip: no local melody store

            var piece = MultiVoiceComposer.Compose(cf, 777001, 2, 0);
            var assembled = PieceAssembler.Assemble(piece, "Spheres");
            var composedSides = piece.Voices
                .Select(v => VoiceBranchNames.BranchOfVoice(piece.StructureTree, v.Name)!)
                .ToList();
            Assert.Equal(2, composedSides.Count);

            for (int v = 0; v < composedSides.Count; v++)
            {
                var leaves = composedSides[v].Nodes.Where(n => n.Children.Count == 0).ToList();
                Assert.NotEmpty(leaves);
                foreach (var leaf in leaves)
                {
                    Assert.True(DeepStructureControl.IsSurfaceNoteNode(leaf), leaf.Name);
                    var ev = (VoiceEvent)leaf.SourceNode!;
                    // The voices of this piece meet in unison (an E5 struck together by both,
                    // same role, same provenance): only the voice tells the two notes apart.
                    var note = ComposedNoteLookup.NoteOfTreeLeaf(assembled.Composition, piece.StructureTree, leaf);
                    Assert.NotNull(note);
                    Assert.Equal((ulong)ev.StartChronons, note!.AbsoluteStartTime);
                    Assert.Equal(assembled.VoiceChannelIndices[v], note.Channel);
                }
            }

            // The leaves of the Cantus's own line are words, not notes: they stay boxes.
            var cantusLine = CantusTrunk.Of(piece.StructureTree)!.Children.Where(c => c.BranchIndex == TwoSidedTreeBranches.Trunk).ToList();
            Assert.NotEmpty(cantusLine);
            Assert.DoesNotContain(cantusLine.SelectMany(n => n.SelfAndDescendants()).Where(n => n.BranchIndex == TwoSidedTreeBranches.Trunk),
                DeepStructureControl.IsSurfaceNoteNode);
        }

        /// <summary>
        /// D515 first amendment: a note leaf read back from a file (no link to its event) still
        /// finds its note in the score — by its voice's channel, its span and its pitch name —
        /// though the tree widened its span to cover the breath before the note.
        /// </summary>
        [Fact]
        public void A_note_leaf_read_back_from_a_file_finds_its_note_in_its_own_voice()
        {
            var a = new List<VoiceEvent> { new(0, W / 2, 67), new(W, W / 2, 64) };     // a breath before the E
            var b = new List<VoiceEvent> { new(0, W, 60), new(W, W / 2, 64) };          // the same E, in unison
            var assembled = PieceAssembler.AssembleBareVoices(new[] { ("A", (IReadOnlyList<VoiceEvent>)a), ("B", b) }, "Leaf lookup");
            var score = assembled.Composition;
            string nameA = score.GetChannelMetadata(assembled.VoiceChannelIndices[0])!.Name;
            string nameB = score.GetChannelMetadata(assembled.VoiceChannelIndices[1])!.Name;

            // As a stored tree comes back: plain nodes, offsets from the parent's start, the E's
            // leaf widened back to the end of the G (half a bar before the note).
            DeepStructureNode Leaf(string name, ulong offset, ulong length, int branch) =>
                new() { Name = name, Role = "Component", IsSurface = true, Offset = offset, Length = length, BranchIndex = branch };
            var phraseA = new DeepStructureNode { Name = "Phrase 1", Offset = 0, Length = (ulong)(2 * W), BranchIndex = 1 };
            var eA = Leaf("E4", (ulong)(W / 2), (ulong)(3 * W / 2), 1);
            phraseA.Children.AddRange(new[] { Leaf("G4", 0, (ulong)(W / 2), 1), eA });
            var voiceA = new DeepStructureNode { Name = nameA, Length = (ulong)(2 * W), BranchIndex = 1 };
            voiceA.Children.Add(phraseA);
            var phraseB = new DeepStructureNode { Name = "Phrase 1", Offset = 0, Length = (ulong)(2 * W), BranchIndex = 2 };
            var eB = Leaf("E4", (ulong)W, (ulong)W, 2);
            phraseB.Children.AddRange(new[] { Leaf("C4", 0, (ulong)W, 2), eB });
            var voiceB = new DeepStructureNode { Name = nameB, Length = (ulong)(2 * W), BranchIndex = 2 };
            voiceB.Children.Add(phraseB);
            var root = new DeepStructureNode { Name = "Counterpoint root", Length = (ulong)(2 * W) };
            root.Children.AddRange(new[] { voiceA, voiceB });

            var noteA = ComposedNoteLookup.NoteOfTreeLeaf(score, root, eA);
            Assert.NotNull(noteA);
            Assert.Equal((ulong)W, noteA!.AbsoluteStartTime);
            Assert.Equal(64, noteA.MidiNoteNum);
            Assert.Equal(assembled.VoiceChannelIndices[0], noteA.Channel);

            var noteB = ComposedNoteLookup.NoteOfTreeLeaf(score, root, eB);
            Assert.Equal(assembled.VoiceChannelIndices[1], noteB!.Channel);

            // A leaf whose pitch the score does not hold there finds nothing.
            Assert.Null(ComposedNoteLookup.NoteOfTreeLeaf(score, root, Leaf("F4", 0, 1, 1)));
        }

        // root ── phrase ── three notes
        private sealed class PhraseOfNotes : INavigableTreeRoot
        {
            public DeepStructureNode Root, Phrase;
            public DeepStructureNode[] Notes;

            public PhraseOfNotes()
            {
                Notes = new[] { 67, 69, 64 }.Select((pitch, i) => new DeepStructureNode
                {
                    Name = "N" + i, Offset = (ulong)(i * 1280), Length = 1280, DepthFromRoot = 2, IsSurface = true,
                    SourceNode = new VoiceEvent(i * 1280, 1280, pitch),
                }).ToArray();
                Phrase = new DeepStructureNode { Name = "Phrase", Offset = 0, Length = 3840, DepthFromRoot = 1 };
                Phrase.Children.AddRange(Notes);
                Root = new DeepStructureNode { Name = "Root", Offset = 0, Length = 3840, DepthFromRoot = 0 };
                Root.Children.Add(Phrase);
                Root.BuildNavigationLinks();
            }

            public string DisplayName => "Phrase of notes";
            public DeepStructureNode RootNode => Root;
            public NavigableRootKind RootKind => default;
            public void RecalculateDeepStructureDistances() { }
        }

        /// <summary>
        /// D515 and its first amendment: a note gets no box and no label; the edge to it
        /// ends in a small sphere, which can be clicked, and the edge runs to its centre.
        /// </summary>
        [Fact]
        public void The_edge_to_a_note_ends_in_a_sphere_with_no_label_that_can_be_clicked()
        {
            RunOnStaThread(() =>
            {
                EnsureApplicationResources();
                var tree = new PhraseOfNotes();
                var navigator = new DeepStructureControl();
                var window = new Window
                {
                    Left = -4000, Top = -4000, Width = 900, Height = 500,
                    ShowActivated = false, ShowInTaskbar = false, Content = navigator
                };
                window.Show();
                try
                {
                    Pump();
                    navigator.TreeRoot = tree;
                    Pump();

                    var boxes = navigator.RenderedBoxes().ToDictionary(b => b.Node);
                    foreach (var note in tree.Notes)
                    {
                        Assert.True(boxes[note].IsSphere, note.Name);
                        Assert.Null(boxes[note].LabelOpacity);
                    }
                    Assert.False(boxes[tree.Phrase].IsSphere);
                    Assert.NotNull(boxes[tree.Phrase].LabelOpacity);

                    // Each edge to a note runs to the sphere's centre.
                    var rods = navigator.RenderedRodBounds().ToList();
                    foreach (var note in tree.Notes)
                    {
                        var s = boxes[note].Bounds;
                        var centre = new System.Windows.Media.Media3D.Point3D(s.X + s.SizeX / 2, s.Y + s.SizeY / 2, s.Z + s.SizeZ / 2);
                        Assert.Contains(rods, r => r.Contains(centre));
                    }

                    // Every sphere is reachable by a click.
                    var reachable = new HashSet<DeepStructureNode>();
                    for (double x = 0; x < navigator.viewport.ActualWidth; x += 3)
                        for (double y = 0; y < navigator.viewport.ActualHeight; y += 3)
                            if (navigator.HitTestNodeOrLabel(new Point(x, y)) is { } node) reachable.Add(node);
                    Assert.All(tree.Notes, n => Assert.Contains(n, reachable));

                    WritePictureWhenAsked(navigator, "note-targets");
                }
                finally
                {
                    window.Close();
                }
            });
        }

        // root ── phrase ── many short notes, too many for the screen's width
        private sealed class ManyShortNotes : INavigableTreeRoot
        {
            public DeepStructureNode Root;
            public DeepStructureNode[] Notes;

            public ManyShortNotes(int count)
            {
                Notes = Enumerable.Range(0, count).Select(i => new DeepStructureNode
                {
                    Name = "N" + i, Offset = (ulong)(i * 160), Length = 160, DepthFromRoot = 2, IsSurface = true,
                    SourceNode = new VoiceEvent(i * 160, 160, 60 + i % 12),
                }).ToArray();
                var phrase = new DeepStructureNode { Name = "Phrase", Offset = 0, Length = (ulong)(count * 160), DepthFromRoot = 1 };
                phrase.Children.AddRange(Notes);
                Root = new DeepStructureNode { Name = "Root", Offset = 0, Length = (ulong)(count * 160), DepthFromRoot = 0 };
                Root.Children.Add(phrase);
                Root.BuildNavigationLinks();
            }

            public string DisplayName => "Many short notes";
            public DeepStructureNode RootNode => Root;
            public NavigableRootKind RootKind => default;
            public void RecalculateDeepStructureDistances() { }
        }

        /// <summary>
        /// D515 second amendment (his words 2026-12-17: "small enough that they never merge
        /// with one another"): with more notes than the screen has room for, no two
        /// neighbouring spheres touch; before, each was held at four pixels across at the
        /// least, and on a long piece they ran together.
        /// </summary>
        [Fact]
        public void Neighbouring_note_spheres_never_touch_however_many_notes_there_are()
        {
            RunOnStaThread(() =>
            {
                EnsureApplicationResources();
                var tree = new ManyShortNotes(600);
                var navigator = new DeepStructureControl();
                var window = new Window
                {
                    Left = -4000, Top = -4000, Width = 900, Height = 500,
                    ShowActivated = false, ShowInTaskbar = false, Content = navigator
                };
                window.Show();
                try
                {
                    Pump();
                    navigator.TreeRoot = tree;
                    Pump();

                    var spheres = navigator.RenderedBoxes().Where(b => b.IsSphere).OrderBy(b => b.Bounds.X).ToList();
                    Assert.Equal(tree.Notes.Length, spheres.Count);
                    for (int i = 1; i < spheres.Count; i++)
                    {
                        var before = spheres[i - 1].Bounds; var after = spheres[i].Bounds;
                        double gap = after.X - (before.X + before.SizeX);
                        // At least as much room between two spheres as either takes.
                        Assert.True(gap >= before.SizeX * 0.99, $"{spheres[i - 1].Node.Name} and {spheres[i].Node.Name}: gap {gap}, sphere {before.SizeX}");
                    }
                }
                finally
                {
                    window.Close();
                }
            });
        }

        // root ── two voices ── notes of very different lengths
        private sealed class NotesOfManyLengths : INavigableTreeRoot
        {
            public DeepStructureNode Root;
            public List<DeepStructureNode> Notes = new();

            public NotesOfManyLengths()
            {
                // A half, an eighth, a whole, two quarters, an eighth, a breve …, in eighths of 640 chronons.
                int[][] voices = { new[] { 4, 1, 8, 2, 2, 1, 16, 6 }, new[] { 8, 8, 2, 6, 12, 4 } };
                Root = new DeepStructureNode { Name = "Root", Offset = 0, Length = 40 * 640, DepthFromRoot = 0 };
                for (int v = 0; v < voices.Length; v++)
                {
                    var voice = new DeepStructureNode { Name = "Voice " + (v + 1), Offset = 0, Length = 40 * 640, DepthFromRoot = 1, BranchIndex = v + 1 };
                    int start = 0;
                    foreach (int eighths in voices[v])
                    {
                        var note = new DeepStructureNode
                        {
                            Name = $"V{v + 1}N{start}", Offset = (ulong)(start * 640), Length = (ulong)(eighths * 640),
                            DepthFromRoot = 2, IsSurface = true, BranchIndex = v + 1,
                            SourceNode = new VoiceEvent(start * 640, eighths * 640, 60 + v),
                        };
                        voice.Children.Add(note);
                        Notes.Add(note);
                        start += eighths;
                    }
                    Root.Children.Add(voice);
                }
                Root.BuildNavigationLinks();
            }

            public string DisplayName => "Notes of many lengths";
            public DeepStructureNode RootNode => Root;
            public NavigableRootKind RootKind => default;
            public void RecalculateDeepStructureDistances() { }
        }

        /// <summary>
        /// D515 third amendment (his words 2026-12-19: "They should all be the same size"):
        /// the spheres of short and long notes, in every voice, are one size, and two
        /// neighbours in a voice still stand apart.
        /// </summary>
        [Theory]
        [InlineData(900, 500)]
        [InlineData(260, 300)]
        public void Every_note_sphere_is_the_same_size_whatever_its_note_s_length(double windowWidth, double windowHeight)
        {
            RunOnStaThread(() =>
            {
                EnsureApplicationResources();
                var tree = new NotesOfManyLengths();
                var navigator = new DeepStructureControl();
                var window = new Window
                {
                    Left = -4000, Top = -4000, Width = windowWidth, Height = windowHeight,
                    ShowActivated = false, ShowInTaskbar = false, Content = navigator
                };
                window.Show();
                try
                {
                    Pump();
                    navigator.TreeRoot = tree;
                    Pump();

                    var spheres = navigator.RenderedBoxes().Where(b => b.IsSphere).ToList();
                    Assert.Equal(tree.Notes.Count, spheres.Count);
                    double size = spheres[0].Bounds.SizeY;
                    Assert.True(size > 0);
                    Assert.All(spheres, s => Assert.True(Math.Abs(s.Bounds.SizeY - size) <= size * 1e-3,
                        $"{s.Node.Name}: {s.Bounds.SizeY}, the first: {size}"));

                    foreach (var voice in spheres.GroupBy(s => s.Node.BranchIndex))
                    {
                        var inOrder = voice.OrderBy(s => s.Bounds.X).ToList();
                        for (int i = 1; i < inOrder.Count; i++)
                        {
                            double gap = inOrder[i].Bounds.X - (inOrder[i - 1].Bounds.X + inOrder[i - 1].Bounds.SizeX);
                            Assert.True(gap >= size * 0.99, $"{inOrder[i - 1].Node.Name} and {inOrder[i].Node.Name}: gap {gap}, sphere {size}");
                        }
                    }
                }
                finally
                {
                    window.Close();
                }
            });
        }
        /// <summary>
        /// D515: a note read back from a file keeps no link to its event (D503); it is known
        /// as a surface leaf with the role "Component" on a composed voice's branch. A word of
        /// the Cantus's own line — also a "Component" surface leaf, on branch 0 — is not a note.
        /// </summary>
        [Fact]
        public void A_note_read_back_from_a_file_is_known_and_a_word_of_the_given_melody_is_not()
        {
            var storedNote = new DeepStructureNode { Name = "G3", Role = "Component", IsSurface = true, BranchIndex = 2 };
            var givenWord = new DeepStructureNode { Name = "Opening", Role = "Component", IsSurface = true, BranchIndex = TwoSidedTreeBranches.Trunk };
            var phrase = new DeepStructureNode { Name = "Phrase 1", Role = "Phrase", BranchIndex = 2 };
            phrase.Children.Add(storedNote);

            Assert.True(DeepStructureControl.IsSurfaceNoteNode(storedNote));
            Assert.False(DeepStructureControl.IsSurfaceNoteNode(givenWord));
            Assert.False(DeepStructureControl.IsSurfaceNoteNode(phrase));
        }

        private static void WritePictureWhenAsked(FrameworkElement view, string name)
        {
            if (Environment.GetEnvironmentVariable("ZZ_NAVIGATOR_PNG") is not { Length: > 0 } folder) return;
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
                (int)view.ActualWidth, (int)view.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(view);
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using var file = System.IO.File.Create(System.IO.Path.Combine(folder, $"navigator-{name}.png"));
            encoder.Save(file);
        }

        private static void EnsureApplicationResources()
        {
            if (Application.Current != null) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
            {
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
                });
            }
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try { body(); }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        private static void Pump()
        {
            for (int i = 0; i < 6; i++)
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
            }
        }
    }
}
