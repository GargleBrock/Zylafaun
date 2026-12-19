using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Views
{
    /// <summary>
    /// D493, D515 and its first amendment: the Navigator never shows the surface itself —
    /// the notes are not nodes and get no box and no label. An edge that reaches a note
    /// ends in a small sphere, a click target: a click on it opens the Notation window if
    /// it is not open, shows the score being worked on there, and moves the Notation's
    /// cursor to that note. Today the notes the tree carries are the composed voices'
    /// notes in a counterpoint tree (the leaves <see cref="Services.Composing.TwoSidedTreeBuilder"/>
    /// makes).
    /// </summary>
    public partial class DeepStructureControl
    {
        /// <summary>Smallest drawn diameter of a note's sphere, in screen pixels, so it can be clicked.</summary>
        private const double MinSurfaceSpherePixels = 4.0;

        /// <summary>
        /// A leaf that stands for one note of the surface. D515 (his words 2026-11-15: "we
        /// don't want note nodes ... that's where we get to the surface, so those should not
        /// be shown ... Their edges are, however, and the edges just terminate in space"):
        /// such a leaf gets no box and no label; its first amendment ends the edge to it in
        /// a small sphere to click. A leaf of a composed voice made in this session keeps
        /// its <see cref="VoiceEvent"/>; one read back from a file keeps no link (D503), and
        /// is known by what the counterpoint tree builder makes of a note: a surface leaf
        /// with the role "Component" on a composed voice's branch (branch number 1 and up;
        /// the given melody's words, also "Component", stand on branch −1 and are shown).
        /// </summary>
        internal static bool IsSurfaceNoteNode(DeepStructureNode node) =>
            node.Children.Count == 0
            && (node.SourceNode is VoiceEvent
                || (node.SourceNode is null && node.IsSurface
                    && string.Equals(node.Role, "Component", StringComparison.Ordinal)
                    && node.BranchIndex >= Services.Composing.TwoSidedTreeBranches.ComposedSide));

        /// <summary>
        /// The most of the distance between the two closest neighbouring spheres that a
        /// sphere's diameter may take (D515 second and third amendments): at least as much
        /// room stays clear between any two neighbours as either takes, at any distance
        /// from the camera.
        /// </summary>
        internal const double MaxSurfaceSphereShareOfSpacing = 0.5;

        /// <summary>The radius of every note's sphere in the scene being drawn.</summary>
        private double _surfaceSphereRadius;

        /// <summary>
        /// The one radius all the note spheres of the tree are drawn with (D515 third
        /// amendment, his words 2026-12-19: "They should all be the same size"): a fifth of
        /// the box height across, widened to <see cref="MinSurfaceSpherePixels"/> across on
        /// screen at the farthest sphere so each can be clicked, but never past
        /// <see cref="MaxSurfaceSphereShareOfSpacing"/> of the distance between the two
        /// closest neighbours in any voice (his words 2026-12-17: "small enough that they
        /// never merge with one another"). The neighbours are measured in chronons, voice
        /// by voice, since the voices stand at different depths.
        /// </summary>
        private double SharedSurfaceSphereRadius(double worldPerChronon, Dictionary<int, double> rowHeights, Dictionary<int, double> rowYPositions)
        {
            // Twice each note's middle, so that it stays a whole number of chronons.
            var doubledMiddlesByVoice = new Dictionary<int, List<ulong>>();
            double lowestBox = BoxHeight, widestPixel = 0.0;
            double rootHalf = _rootNode!.Length * worldPerChronon / 2.0;

            void Visit(DeepStructureNode node, ulong parentStart, int? parentBranchIndex, int? parentRenderDepth)
            {
                // The same row as in RenderNode.
                int renderDepth = parentRenderDepth ?? node.DepthFromRoot;
                bool lateral = parentBranchIndex.HasValue && node.BranchIndex != parentBranchIndex.Value
                    && !ParentIsTheRoot(parentRenderDepth);
                if (parentRenderDepth.HasValue && !lateral)
                    renderDepth += LevelsAboveParent(node, parentBranchIndex, parentRenderDepth);
                ulong start = parentStart + node.Offset;

                if (IsSurfaceNoteNode(node))
                {
                    if (!doubledMiddlesByVoice.TryGetValue(node.BranchIndex, out var middles))
                        doubledMiddlesByVoice[node.BranchIndex] = middles = new List<ulong>();
                    ulong doubledMiddle = 2 * start + node.Length;
                    middles.Add(doubledMiddle);

                    if (rowHeights.TryGetValue(renderDepth, out double boxHeight)) lowestBox = Math.Min(lowestBox, boxHeight);
                    var at = new Point3D(doubledMiddle * worldPerChronon / 2.0 - rootHalf,
                        GetRowY(rowYPositions, renderDepth) - BoxHeight / 2.0, -node.BranchIndex * BranchDepthSpacing);
                    widestPixel = Math.Max(widestPixel, UnitsPerPixelAt(at).ux);
                }

                foreach (var child in node.Children) Visit(child, start, node.BranchIndex, renderDepth);
            }
            Visit(_rootNode, 0, null, null);

            double radius = Math.Max(lowestBox * 0.1, widestPixel * MinSurfaceSpherePixels / 2.0);
            if (ClosestDoubledSpacing(doubledMiddlesByVoice.Values) is { } closest)
                radius = Math.Min(radius, closest * worldPerChronon / 2.0 * MaxSurfaceSphereShareOfSpacing / 2.0);
            return radius;
        }

        /// <summary>
        /// The smallest distance between two neighbours in any one of the lists, or null
        /// when no list holds two places. Two notes at the very same place are passed over:
        /// no size could part them.
        /// </summary>
        private static ulong? ClosestDoubledSpacing(IEnumerable<List<ulong>> doubledMiddlesOfEachVoice)
        {
            ulong? closest = null;
            foreach (var middles in doubledMiddlesOfEachVoice)
            {
                middles.Sort();
                for (int i = 1; i < middles.Count; i++)
                {
                    ulong spacing = middles[i] - middles[i - 1];
                    if (spacing > 0 && (closest is null || spacing < closest)) closest = spacing;
                }
            }
            return closest;
        }

        /// <summary>A lit sphere of 16 slices and 10 stacks, outward-facing.</summary>
        private static GeometryModel3D CreateSphere(double cx, double cy, double cz, double radius, Color color)
        {
            const int slices = 16, stacks = 10;
            var mesh = new MeshGeometry3D();
            for (int i = 0; i <= stacks; i++)
            {
                double phi = Math.PI * i / stacks;          // 0 at the top, π at the bottom
                double up = Math.Cos(phi), ring = Math.Sin(phi);
                for (int j = 0; j <= slices; j++)
                {
                    double theta = 2.0 * Math.PI * j / slices;
                    var normal = new Vector3D(ring * Math.Cos(theta), up, ring * Math.Sin(theta));
                    mesh.Positions.Add(new Point3D(cx + radius * normal.X, cy + radius * normal.Y, cz + radius * normal.Z));
                    mesh.Normals.Add(normal);
                }
            }
            for (int i = 0; i < stacks; i++)
            {
                for (int j = 0; j < slices; j++)
                {
                    int a = i * (slices + 1) + j, b = a + slices + 1;
                    // Counter-clockwise seen from outside: the face WPF lights.
                    mesh.TriangleIndices.Add(a); mesh.TriangleIndices.Add(a + 1); mesh.TriangleIndices.Add(b);
                    mesh.TriangleIndices.Add(a + 1); mesh.TriangleIndices.Add(b + 1); mesh.TriangleIndices.Add(b);
                }
            }
            var material = new DiffuseMaterial(new SolidColorBrush(color));
            return new GeometryModel3D(mesh, material) { BackMaterial = material };
        }

        /// <summary>
        /// The click on a note's sphere (D515 first amendment): the main window opens the
        /// Notation window if it is not open, shows the score being worked on, and moves the
        /// Notation's cursor to the note. Does nothing for any other node.
        /// </summary>
        private void ShowSurfaceNoteInNotation(DeepStructureNode node)
        {
            if (!IsSurfaceNoteNode(node) || _rootNode is null) return;
            // The Navigator may float in a window of its own; the Notation window and the
            // score being worked on belong to the main window.
            var main = Window.GetWindow(this) as MainWindow ?? Application.Current?.MainWindow as MainWindow;
            main?.ShowTreeNoteInNotation(_rootNode, node);
        }

        /// <summary>
        /// Every note event of the voice <paramref name="note"/> belongs to: the leaves of
        /// its voice's lateral branch (the highest ancestor still on the note's branch).
        /// Lets the lookup tell two voices in unison apart.
        /// </summary>
        internal static List<VoiceEvent> VoiceEventsOfVoice(DeepStructureNode note)
        {
            var side = note;
            while (side.Parent is { } parent && parent.BranchIndex == note.BranchIndex)
                side = parent;
            return side.SelfAndDescendants()
                .Where(n => IsSurfaceNoteNode(n) && n.SourceNode is VoiceEvent)
                .Select(n => (VoiceEvent)n.SourceNode!)
                .ToList();
        }
    }
}
