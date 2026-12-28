using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Settings;

namespace Zylafaun.Views
{
    /// <summary>
    /// D515 fifth amendment (his order 2026-12-27: "When the user clicks on a node in the tree,
    /// the expanse of score that is covered by that node should have a slight highlighting in its
    /// background, just a tinting of our highlight color."): the part of the score covered by a
    /// node clicked in the Navigator (<see cref="ClickedTreeNodes"/>) is tinted behind the staves
    /// and notes, on every line it reaches. A node of one voice tints that voice's staff; any
    /// other, every staff. The Settings window's box "Highlight clicked tree node" turns it off
    /// (<see cref="HighlightClickedTreeNode"/>).
    /// </summary>
    public partial class NotationView
    {
        // How strong the tint is: the highlight color's share of the ground, of 255 (16 and 10 per
        // cent). Each ground has its own since 2026-12-27, his words of 16 per cent on both: "the
        // lighter tint passes on the dark background, but it's still too intense in the light
        // background."
        private const byte TreeNodeTintOnBlack = 0x2A;
        private const byte TreeNodeTintOnLight = 0x1A;

        // Set by a click in the Navigator; the finished layout completes it.
        private bool _scrollTreeNodeIntoView;

        /// <summary>The boxes tinted now, in the engraving's pixels (tests read them).</summary>
        internal IReadOnlyList<Rect> TreeNodeBoxes { get; private set; } = Array.Empty<Rect>();

        private void HookClickedTreeNodes()
        {
            ClickedTreeNodes.Changed += OnClickedTreeNodesChanged;
            HighlightClickedTreeNode.Changed += OnHighlightChoiceChanged;
        }

        private void UnhookClickedTreeNodes()
        {
            ClickedTreeNodes.Changed -= OnClickedTreeNodesChanged;
            HighlightClickedTreeNode.Changed -= OnHighlightChoiceChanged;
        }

        private void OnClickedTreeNodesChanged(object? sender, EventArgs e)
        {
            // While the piece plays the playback places the view.
            _scrollTreeNodeIntoView = ClickedTreeNodes.Tree != null && !PlaybackPositionFeed.Instance.IsPlaying;
            DrawClickedTreeNodes();
        }

        private void OnHighlightChoiceChanged(object? sender, EventArgs e) => DrawClickedTreeNodes();

        /// <summary>Tints the clicked nodes' part of the score, or nothing when none is clicked,
        /// their tree is not this score's, or the setting is off.</summary>
        private void DrawClickedTreeNodes()
        {
            if (TreeNodeHighlight == null) return;
            TreeNodeHighlight.Children.Clear();
            TreeNodeBoxes = Array.Empty<Rect>();
            if (!HighlightClickedTreeNode.InForce || _map == null || _vm == null) { _scrollTreeNodeIntoView = false; return; }

            var boxes = new List<Rect>();
            try
            {
                foreach (var node in ClickedTreeNodes.Nodes)
                {
                    var extent = _vm.IsAssetMode
                        ? TreeNodeInScore.InAsset(_vm.InputWorkspace?.GetAllNotes(), _vm.SourceAssetTemplate, ClickedTreeNodes.Tree, node)
                        : TreeNodeInScore.InComposition(_vm.Composition, ClickedTreeNodes.Tree, node);
                    if (extent is not { } part) continue;
                    // A voice whose staff is not shown here has nothing to tint.
                    int? staff = part.Channel is int channel ? StaffOfChannel(channel) : null;
                    if (staff < 0) continue;
                    boxes.AddRange(NotationExtentGeometry.Boxes(NotationHost.Bounds, _map, _spanLanes,
                        part.Start - RenderStartChronon, part.End - RenderStartChronon, staff));
                }
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Notation", "The clicked tree node's part of the score could not be placed: " + ex.Message);
                return;
            }
            TreeNodeBoxes = boxes;
            if (boxes.Count == 0) return;

            // One shape for all of them, so boxes that overlap are tinted once.
            var shape = new GeometryGroup { FillRule = FillRule.Nonzero };
            foreach (var box in boxes) shape.Children.Add(new RectangleGeometry(box));
            shape.Freeze();
            TreeNodeHighlight.Children.Add(new System.Windows.Shapes.Path { Data = shape, Fill = TreeNodeBrush(), IsHitTestVisible = false });

            if (_scrollTreeNodeIntoView) ScrollTreeNodeIntoView();
        }

        // Called when the ground changes (ApplyGroundBrush): each ground has its own strength.
        private void TintTreeNodesForGround()
        {
            foreach (var shape in TreeNodeHighlight.Children.OfType<System.Windows.Shapes.Path>()) shape.Fill = TreeNodeBrush();
        }

        private Brush TreeNodeBrush()
        {
            var color = TryFindResource("ZySplitBorderHighlightColor") is Color house ? house : Color.FromRgb(0x02, 0xD1, 0xD4);
            var brush = new SolidColorBrush(Color.FromArgb(_blackGround ? TreeNodeTintOnBlack : TreeNodeTintOnLight, color.R, color.G, color.B));
            brush.Freeze();
            return brush;
        }

        /// <summary>When nothing of the tinted part is in view, shows the line it begins on; a
        /// part already in view moves nothing. A page during playback is never scrolled.</summary>
        private void ScrollTreeNodeIntoView()
        {
            if (_renderIsPage || _zipPlaying) { _scrollTreeNodeIntoView = false; return; }
            if (!NotationHost.IsLayoutCurrent || NotationScroll.ViewportHeight <= 0) return;   // the finished layout completes it
            _scrollTreeNodeIntoView = false;
            double top = NotationScroll.VerticalOffset - ContentMargin, bottom = top + NotationScroll.ViewportHeight;
            var first = TreeNodeBoxes[0];
            foreach (var box in TreeNodeBoxes)
            {
                if (box.Bottom > top && box.Top < bottom) return;
                if (box.Top < first.Top) first = box;
            }
            foreach (var lane in _spanLanes)
            {
                if (NotationHost.Bounds?.FindMasterBarByIndex(lane.FirstBar)?.StaffSystemBounds?.VisualBounds is not { } line) continue;
                if (first.Top < lane.Top || first.Top > line.Y + line.H) continue;
                NotationScroll.ScrollToVerticalOffset(NotationLineInView.OffsetFor(
                    lane.MeasureLaneTop + ContentMargin, line.Y + line.H + ContentMargin,
                    first.Top + ContentMargin, first.Bottom + ContentMargin,
                    NotationScroll.VerticalOffset, NotationScroll.ViewportHeight,
                    NotationHost.ContentHeight + 2 * ContentMargin - NotationScroll.ViewportHeight));
                return;
            }
        }
    }
}
