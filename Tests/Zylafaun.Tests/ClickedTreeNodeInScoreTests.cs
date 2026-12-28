using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Settings;
using Zylafaun.ViewModels;
using Zylafaun.Views;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D515 fifth amendment (his order 2026-12-27: "When the user clicks on a node in the tree,
    /// the expanse of score that is covered by that node should have a slight highlighting in its
    /// background, just a tinting of our highlight color"): which part of the score a node covers.
    /// </summary>
    public class TreeNodeInScoreTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        [Fact]
        public void AGeneratedPiecesNode_CoversItsTime_OnItsVoicesStaffOrOnEvery()
        {
            var (root, score) = VoicePhraseNotesTests.Piece();
            var tree = new CompositionFormTreeRoot("A piece", root);
            ScoreExtent? Of(DeepStructureNode node) => TreeNodeInScore.InComposition(score, tree, node);
            int Channel(string voice) => score.ChannelMetadata.Single(c => c.Value.Name == voice).Key;

            Assert.Equal(new ScoreExtent(0, 8 * W, null), Of(root));
            var sections = CantusTrunk.SectionsOf(root);
            Assert.Equal(new ScoreExtent(4 * W, 8 * W, null), Of(sections[1].Node));

            // A phrase, and a note of it: on the voice's own staff only.
            var alto = VoicePhraseNotesTests.Phrase(root, "Alto 1");
            var ofAlto = Of(alto)!.Value;
            Assert.Equal(Channel("Alto"), ofAlto.Channel);
            Assert.Equal(CantusTrunk.VoicesOf(root).Single(v => v.Name == "Alto").Phrases[0].Start, ofAlto.Start);
            Assert.Equal(ofAlto.Start + alto.Length, ofAlto.End);
            var note = alto.SelfAndDescendants().Last(n => n.Children.Count == 0);
            var ofNote = Of(note)!.Value;
            Assert.Equal(Channel("Alto"), ofNote.Channel);
            Assert.True(ofNote.Start >= ofAlto.Start && ofNote.End <= ofAlto.End && ofNote.End > ofNote.Start);
            Assert.Equal(Channel("Soprano"), Of(VoicePhraseNotesTests.Phrase(root, "Soprano 2"))!.Value.Channel);

            // Another score, and a node of another tree, have no part.
            Assert.Null(TreeNodeInScore.InComposition(new Composition(2, 8), tree, alto));
            Assert.Null(Of(VoicePhraseNotesTests.Phrase(VoicePhraseNotesTests.Piece().Root, "Alto 1")));
            Assert.Null(TreeNodeInScore.InAsset(Array.Empty<ZyNote>(), null, tree, alto));
        }

        [Fact]
        public void TheSketchsNode_CoversTheBarsOfItsLeaves()
        {
            var score = new Composition(surfaceChannelCount: 2, initialMeasureCount: 7);
            var a = new FormSection { Label = "A" };
            var b1 = new FormSection { Label = "B1" };
            var b2 = new FormSection { Label = "B2" };
            var b = new FormSection { Label = "B" };
            b.Subsections.Add(b1);
            b.Subsections.Add(b2);
            score.SketchForm.Members.Add(a);
            score.SketchForm.Members.Add(b);
            var leaves = new[] { a, a, b1, b1, b1, b2, b2 };
            for (int i = 0; i < 7; i++) score.Measures[i].SketchLeafId = leaves[i].Id;
            var tree = SketchFormTreeRoot.From("Sketch", score.SketchForm)!;
            ScoreExtent? Of(FormTimelineMember member) => TreeNodeInScore.InComposition(score, tree, tree.NodeFor(member));
            ulong At(int bar) => bar == 8 ? score.Measures[6].StartTime + score.Measures[6].Duration : score.Measures[bar - 1].StartTime;

            Assert.Equal(new ScoreExtent(At(1), At(3), null), Of(a));
            Assert.Equal(new ScoreExtent(At(3), At(8), null), Of(b));
            Assert.Equal(new ScoreExtent(At(3), At(6), null), Of(b1));
            Assert.Equal(new ScoreExtent(At(6), At(8), null), Of(b2));
            Assert.Equal(new ScoreExtent(At(1), At(8), null), TreeNodeInScore.InComposition(score, tree, tree.RootNode));
            // A sketch of another composition.
            Assert.Null(TreeNodeInScore.InComposition(new Composition(2, 7), tree, tree.NodeFor(a)));
        }

        /// <summary>Two words, the first repeated after the second: each occurrence is told from the other.</summary>
        [Fact]
        public void AChantsWords_CoverTheirOwnNotes_ARepeatedWordItsOwnOccurrence()
        {
            ZyNote Note(ulong at, string? word)
            {
                var note = new ZyNote(at * W, W, 60, 80, 0, EventSourceKind.Generated);
                if (word != null) note.ProgenitorLink = new ProgenitorLink { SourceWordId = word };
                return note;
            }
            var notes = new[] { Note(0, "one"), Note(1, "one"), Note(2, "two"), Note(3, "one"), Note(4, "one"), Note(5, null) };
            (ulong, ulong)? Of(params (string, int)[] words) => WordSurfaceSyncService.SpanOfWordOccurrences(notes, words);
            Assert.Equal<(ulong, ulong)?>((0UL, 2 * W), Of(("one", 0)));
            Assert.Equal<(ulong, ulong)?>((3 * W, 5 * W), Of(("one", 1)));
            Assert.Equal<(ulong, ulong)?>((2 * W, 5 * W), Of(("two", 0), ("one", 1)));
            Assert.Null(Of(("three", 0)));
            Assert.Null(Of());
        }

        [Fact]
        public void TheSetting_IsKeptByName_AndAFileWithoutItLeavesItOn()
        {
            string folder = Path.Combine(Path.GetTempPath(), "zylafaun-tree-node-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var store = new SharedSettingsStore(Path.Combine(folder, "settings.json"));
                store.Save(new SharedSettings { HighlightClickedTreeNode = false });
                Assert.Contains("\"HighlightClickedTreeNode\"", File.ReadAllText(store.SettingsPath));
                Assert.False(store.Load().HighlightClickedTreeNode);

                var plain = new SharedSettingsStore(Path.Combine(folder, "plain.json"));
                File.WriteAllText(plain.SettingsPath, "{ \"DefaultVelocity\": 80 }");
                Assert.True(plain.Load().HighlightClickedTreeNode);
            }
            finally
            {
                try { Directory.Delete(folder, recursive: true); } catch { }
            }
        }
    }

    /// <summary>
    /// D515 fifth amendment, drawn: the Notation's tint, the Navigator's clicks and the Settings
    /// window's box. The clicked nodes and the setting are one for the whole program, so this
    /// runs alone.
    /// </summary>
    [Collection(PianoRollWindowAloneCollection.Name)]
    public class ClickedTreeNodeHighlightTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        private static void InADrawnNotation(Composition score, Action<NotationView, AlphaTabEngineHost, Action> body, double height = 600)
        {
            NotationSpanLaneTests.RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel { Composition = score };
                var view = new NotationView();
                var host = (AlphaTabEngineHost)view.FindName("NotationHost");
                void Layout() { view.Measure(new Size(900, height)); view.Arrange(new Rect(0, 0, 900, height)); view.UpdateLayout(); }
                void Settle() => Assert.True(NotationSpanLaneTests.PumpUntil(() => { Layout(); return host.Bounds != null && view.IsDrawn; }, 20000), "the score should be drawn");
                HighlightClickedTreeNode.Set(true);
                ClickedTreeNodes.Clear();
                try
                {
                    Layout();
                    view.LoadFromPianoRoll(vm);
                    Settle();
                    body(view, host, Settle);
                }
                finally
                {
                    ClickedTreeNodes.Clear();
                    HighlightClickedTreeNode.ResetForTests();
                    view.Shutdown();
                }
            });
        }

        // Every drawn notehead with its staff and its note's time.
        private static List<(Rect Head, int Staff, ulong At)> Heads(NotationView view, AlphaTabEngineHost host)
        {
            var heads = new List<(Rect, int, ulong)>();
            var map = (NotationBuildMap)typeof(NotationView).GetField("_map", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(view)!;
            foreach (var system in host.Bounds!.StaffSystems)
                foreach (var masterBar in system.Bars)
                    foreach (var staff in masterBar.Bars)
                        foreach (var beat in staff.Beats)
                            foreach (var note in beat.Notes ?? new List<AlphaTab.Rendering.Utils.NoteBounds>())
                                if (map.SourceOf.TryGetValue(note.Note, out var source))
                                {
                                    var h = note.NoteHeadBounds;
                                    heads.Add((new Rect(h.X, h.Y, h.W, h.H), (int)staff.Bar.Staff.Track.Index, source.AbsoluteStartTime));
                                }
            return heads;
        }

        /// <summary>The noteheads standing on the tint are the node's own and no others, on every
        /// line: for a section every staff's, for a phrase its voice's. The tint lies under the engraving.</summary>
        [Fact]
        public void TheTint_StandsBehindTheNodesNotes_AndNoOthers()
        {
            var (root, score) = VoicePhraseNotesTests.Piece();
            var tree = new CompositionFormTreeRoot("A piece", root);
            InADrawnNotation(score, (view, host, settle) =>
            {
                var layer = (Canvas)view.FindName("TreeNodeHighlight");
                var content = (Grid)view.FindName("NotationContent");
                Assert.True(content.Children.IndexOf(layer) < content.Children.IndexOf(host));
                Assert.Empty(layer.Children);

                var heads = Heads(view, host);
                Assert.Equal(2, heads.Select(h => h.Staff).Distinct().Count());
                foreach (var node in new[] { root, CantusTrunk.SectionsOf(root)[1].Node,
                             VoicePhraseNotesTests.Phrase(root, "Alto 1"), VoicePhraseNotesTests.Phrase(root, "Soprano 2") })
                {
                    ClickedTreeNodes.Set(tree, new[] { node });
                    var extent = TreeNodeInScore.InComposition(score, tree, node)!.Value;
                    int? staff = extent.Channel is int c ? score.GetSurfaceChannelsByScoreOrder().Select(x => x.ChannelIndex).ToList().IndexOf(c) : null;
                    var shape = Assert.IsType<System.Windows.Shapes.Path>(Assert.Single(layer.Children));
                    var fill = ((SolidColorBrush)shape.Fill).Color;
                    Assert.Equal((0x02, 0xD1, 0xD4), (fill.R, fill.G, fill.B));
                    Assert.Equal(0x1A, fill.A);
                    foreach (var (head, onStaff, at) in heads)
                    {
                        bool own = at >= extent.Start && at < extent.End && (staff == null || staff == onStaff);
                        var center = new Point(head.X + head.Width / 2, head.Y + head.Height / 2);
                        Assert.True(own == view.TreeNodeBoxes.Any(b => b.Contains(center)), $"{node.Name}: the note at {at / (double)W} on staff {onStaff}");
                        if (own) Assert.Contains(view.TreeNodeBoxes, b => b.Contains(head));
                    }
                }

                // The black ground has a stronger tint than the light, at once when the ground is changed.
                byte Strength() => ((SolidColorBrush)Assert.IsType<System.Windows.Shapes.Path>(Assert.Single(layer.Children)).Fill).Color.A;
                var ground = typeof(NotationView).GetField("_blackGround", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
                var shade = typeof(NotationView).GetMethod("ApplyGroundBrush", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
                ground.SetValue(view, true);
                shade.Invoke(view, null);
                Assert.Equal(0x2A, Strength());
                ground.SetValue(view, false);
                shade.Invoke(view, null);
                Assert.Equal(0x1A, Strength());

                // Two nodes together are one shape.
                ClickedTreeNodes.Set(tree, new[] { VoicePhraseNotesTests.Phrase(root, "Alto 1"), root });
                Assert.Single(layer.Children);

                string? folder = Environment.GetEnvironmentVariable("TREE_NODE_PICTURE_OUT");
                if (string.IsNullOrEmpty(folder)) return;
                ClickedTreeNodes.Set(tree, new[] { VoicePhraseNotesTests.Phrase(root, "Alto 1") });
                settle();
                NotationSpanLaneTests.Picture(view, folder, "phrase");
                ClickedTreeNodes.Set(tree, new[] { CantusTrunk.SectionsOf(root)[1].Node });
                settle();
                NotationSpanLaneTests.Picture(view, folder, "section");
            });
        }

        [Fact]
        public void TheTint_GoesWithTheSetting_WithTheClick_AndWithThePiece()
        {
            var (root, score) = VoicePhraseNotesTests.Piece();
            var tree = new CompositionFormTreeRoot("A piece", root);
            InADrawnNotation(score, (view, _, settle) =>
            {
                var layer = (Canvas)view.FindName("TreeNodeHighlight");
                ClickedTreeNodes.Set(tree, new[] { root });
                Assert.Single(layer.Children);
                HighlightClickedTreeNode.Set(false);
                Assert.Empty(layer.Children);
                Assert.Empty(view.TreeNodeBoxes);
                HighlightClickedTreeNode.Set(true);
                Assert.Single(layer.Children);
                ClickedTreeNodes.Clear();
                Assert.Empty(layer.Children);

                // Another piece in the piano roll: the tree is not its tree.
                ClickedTreeNodes.Set(tree, new[] { root });
                ((PianoRollViewModel)typeof(NotationView).GetField("_vm", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                    .GetValue(view)!).Composition = VoicePhraseNotesTests.Piece().Score;
                NotationSpanLaneTests.PumpUntil(() => false, 300);
                settle();
                Assert.Empty(layer.Children);
            });
        }

        /// <summary>A node whose part of the score is out of view brings the line it begins on into
        /// view; one already in view moves nothing. On a page of the playback the tint stands at the
        /// page's own bars.</summary>
        [Fact]
        public void TheTintedPart_IsBroughtIntoView_AndStandsOnThePlaybacksPageToo()
        {
            var score = Composition.CreateTestComposition();
            var first = new FormSection { Label = "First" };
            var last = new FormSection { Label = "Last" };
            score.SketchForm.Members.Clear();
            score.SketchForm.Members.Add(first);
            score.SketchForm.Members.Add(last);
            int bars = score.Measures.Count;
            for (int i = 0; i < bars; i++) score.Measures[i].SketchLeafId = (i < bars - 2 ? first : last).Id;
            var tree = SketchFormTreeRoot.From("Sketch", score.SketchForm)!;
            InADrawnNotation(score, (view, host, settle) =>
            {
                var scroll = (ScrollViewer)view.FindName("NotationScroll");
                scroll.ScrollToTop();
                NotationSpanLaneTests.PumpUntil(() => false, 200);
                settle();
                Assert.Equal(0, scroll.VerticalOffset);
                ClickedTreeNodes.Set(tree, new[] { tree.NodeFor(first)! });
                settle();
                Assert.Equal(0, scroll.VerticalOffset);
                ClickedTreeNodes.Set(tree, new[] { tree.NodeFor(last)! });
                settle();
                Assert.True(scroll.VerticalOffset > 0);
                var box = view.TreeNodeBoxes[0];
                Assert.True(box.Top + 12 >= scroll.VerticalOffset - 1 && box.Top + 12 < scroll.VerticalOffset + scroll.ViewportHeight);

                // The page holding the last bars, and the first page, which has none of them.
                var feed = PlaybackPositionFeed.Instance;
                try
                {
                    ulong at = score.Measures[bars - 1].StartTime + 1;
                    Assert.True(NotationSpanLaneTests.PumpUntil(() =>
                    {
                        feed.Publish(at, PlaybackContentSource.Composition);
                        settle();
                        return view.TreeNodeBoxes.Count > 0 && view.SpanLanes.Count > 0 && Math.Abs(view.TreeNodeBoxes[^1].Right - view.SpanLanes[^1].Right) < 0.5;
                    }, 15000), "the last page should end with the tint");
                }
                finally
                {
                    feed.PublishStopped();
                }
            }, height: 420);
        }

        /// <summary>The user's own acts in the Navigator set and clear the clicked nodes; a
        /// selection the program moves does not.</summary>
        [Fact]
        public void TheNavigator_NamesTheNodesClicked()
        {
            NotationSpanLaneTests.RunOnStaThread(() =>
            {
                var (root, _) = VoicePhraseNotesTests.Piece();
                var tree = new CompositionFormTreeRoot("A piece", root);
                var phrase = VoicePhraseNotesTests.Phrase(root, "Alto 1");
                var other = VoicePhraseNotesTests.Phrase(root, "Soprano 1");
                var navigator = new DeepStructureControl();
                ClickedTreeNodes.Clear();
                try
                {
                    navigator.TreeRoot = tree;
                    navigator.ClickNode(phrase, multi: false, isolate: false);
                    Assert.Same(tree, ClickedTreeNodes.Tree);
                    Assert.Same(phrase, Assert.Single(ClickedTreeNodes.Nodes));

                    navigator.SelectNode(other, moveCamera: false);   // the program's, as in playback
                    navigator.ClearSelection();
                    Assert.Same(phrase, Assert.Single(ClickedTreeNodes.Nodes));

                    navigator.ClickNode(phrase, multi: false, isolate: false);
                    navigator.ClickNode(other, multi: true, isolate: false);
                    Assert.Equal(2, ClickedTreeNodes.Nodes.Count);
                    navigator.ClickNode(other, multi: true, isolate: false);
                    Assert.Same(phrase, Assert.Single(ClickedTreeNodes.Nodes));

                    navigator.LeftClickAt(new Point(-5000, -5000));   // empty space
                    Assert.Empty(ClickedTreeNodes.Nodes);
                    navigator.ClickNode(phrase, multi: false, isolate: false);
                    navigator.ShowWholeTree();   // Escape
                    Assert.Empty(ClickedTreeNodes.Nodes);
                    navigator.ClickNode(phrase, multi: false, isolate: false);
                    navigator.TreeRoot = new CompositionFormTreeRoot("Another", VoicePhraseNotesTests.Piece().Root);
                    Assert.Empty(ClickedTreeNodes.Nodes);
                }
                finally
                {
                    ClickedTreeNodes.Clear();
                }
            });
        }

        /// <summary>The Settings window's box shows what is kept and keeps what is ticked.</summary>
        [Fact]
        public void TheSettingsWindowsBox_IsKept()
        {
            NotationSpanLaneTests.RunOnStaThread(() =>
            {
                string folder = Path.Combine(Path.GetTempPath(), "zylafaun-tree-node-box-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(folder);
                try
                {
                    var store = new SharedSettingsStore(Path.Combine(folder, "settings.json"));
                    var dialog = new SharedSettingsDialog(store, null);
                    var box = (CheckBox)dialog.FindName("HighlightClickedTreeNodeCheck");
                    Assert.Equal("Highlight clicked tree node", box.Content);
                    Assert.True(box.IsChecked);
                    box.IsChecked = false;
                    var said = new object[] { "" };
                    Assert.True((bool)typeof(SharedSettingsDialog).GetMethod("SaveFromUi", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(dialog, said)!, (string)said[0]);
                    Assert.False(dialog.Settings.HighlightClickedTreeNode);
                    dialog.Close();
                }
                finally
                {
                    try { Directory.Delete(folder, recursive: true); } catch { }
                }
            });
        }
    }
}
