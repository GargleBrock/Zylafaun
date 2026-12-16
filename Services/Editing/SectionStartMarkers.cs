using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Services.Editing
{
    /// <summary>One place a section start belongs: the bar a leaf of the sketch begins at.</summary>
    public sealed record SectionStartPlace(
        Measure Bar,
        FormTimelineMember Leaf,
        IReadOnlyList<FormTimelineMember> Path,
        int Begins);

    /// <summary>
    /// D551 (his order 2026-11-26): keeps the score's section starts — the
    /// <see cref="ZySectionStart"/> context markers in the root (Foundation) channel — in step
    /// with the Sketch and with the bars its leaves hold (D544, <see cref="Measure.SketchLeafId"/>).
    /// One marker stands at the start of the first bar of every leaf, carrying the members in
    /// force from there; a bar naming no leaf belongs to the leaf of the bar before it, as
    /// <see cref="SketchLeafBars"/> reads it. An undivided composition has none.
    /// <para>The markers are derived: <see cref="Refresh"/> makes them again whenever they
    /// differ from what the sketch and the bars say, and leaves them alone when they do not.
    /// The Sketch calls it after every change it makes, the piano roll before it draws a
    /// composition, so a bar added, removed or moved in either is followed. Adding or removing
    /// them does not mark the composition changed. Runs with no window (D78).</para>
    /// </summary>
    public static class SectionStartMarkers
    {
        /// <summary>Where the section starts of <paramref name="composition"/> belong, in score order.</summary>
        public static IReadOnlyList<SectionStartPlace> Plan(Composition composition)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));
            var places = new List<SectionStartPlace>();
            var form = composition.SketchForm;
            if (form == null || form.Members.Count == 0) return places;

            string? leafBefore = null;
            List<FormTimelineMember>? pathBefore = null;
            foreach (var bar in composition.Measures)
            {
                string? id = bar.SketchLeafId;
                // A bar naming no leaf belongs to the leaf before it (D544); a leaf's bars
                // stand together, so only its first bar starts it.
                if (string.IsNullOrEmpty(id) || id == leafBefore) continue;
                var leaf = SketchLeaves.FindById(form, id);
                var path = leaf == null ? null : SketchSignatures.PathTo(form, leaf);
                if (leaf == null || path == null) continue;   // a leaf no longer in the sketch

                int shared = 0;
                if (pathBefore != null)
                    while (shared < path.Count && shared < pathBefore.Count && ReferenceEquals(path[shared], pathBefore[shared]))
                        shared++;
                places.Add(new SectionStartPlace(bar, leaf, path, path.Count - shared));
                leafBefore = id;
                pathBefore = path;
            }
            return places;
        }

        /// <summary>The section starts standing in <paramref name="composition"/>'s root channel, in score order.</summary>
        public static IReadOnlyList<ZySectionStart> Present(Composition composition)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));
            var root = composition.GetFoundationChannel();
            if (root == null) return Array.Empty<ZySectionStart>();
            return composition.Measures
                .Select(m => m.GetChannelBar(root.ChannelIndex))
                .Where(b => b != null)
                .SelectMany(b => b!.Events.OfType<ZySectionStart>())
                .ToList();
        }

        /// <summary>The instants the section starts stand at, in score order: where the piano
        /// roll draws its blue bar lines.</summary>
        public static IReadOnlyList<ulong> Times(Composition composition) =>
            Present(composition).Select(m => m.AbsoluteStartTime).ToList();

        /// <summary>
        /// Puts the section starts in step with the sketch and the bars. True when anything was
        /// changed; false when they already stood as they should (nothing is touched then) or
        /// the composition has no root channel.
        /// </summary>
        public static bool Refresh(Composition composition)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));
            var root = composition.GetFoundationChannel();
            if (root == null) return false;

            var wanted = Plan(composition);
            var standing = new List<(Measure Bar, ZySectionStart Marker)>();
            foreach (var bar in composition.Measures)
            {
                if (bar.GetChannelBar(root.ChannelIndex) is not { } rootBar) continue;
                foreach (var marker in rootBar.Events.OfType<ZySectionStart>())
                    standing.Add((bar, marker));
            }
            if (StandAsPlanned(standing, wanted)) return false;

            // Derived markers: their coming and going is not a change he made, and neither the
            // bar's own add and remove nor PlaceRootMarker marks the composition changed
            // (SectionStartMarkersTests holds it so).
            foreach (var (bar, marker) in standing)
                bar.GetChannelBar(root.ChannelIndex)?.RemoveEvent(marker);
            foreach (var place in wanted)
                composition.PlaceRootMarker(place.Bar.StartTime, Make(place));
            return true;
        }

        /// <summary>The marker for one place.</summary>
        private static ZySectionStart Make(SectionStartPlace place) => new()
        {
            LeafId = place.Leaf.Id,
            Path = place.Path.Select(SketchLeaves.NameOf).ToList(),
            PathIds = place.Path.Select(m => m.Id).ToList(),
            PathKinds = KindsOf(place.Path),
            Begins = place.Begins,
        };

        /// <summary>"division", "section" or "subsection" for each member of a path: a section
        /// inside a section is a subsection.</summary>
        public static IReadOnlyList<string> KindsOf(IReadOnlyList<FormTimelineMember> path)
        {
            var kinds = new List<string>(path.Count);
            for (int i = 0; i < path.Count; i++)
            {
                kinds.Add(path[i] switch
                {
                    FormDivision => "division",
                    FormSection when i > 0 && path[i - 1] is FormSection => "subsection",
                    _ => "section",
                });
            }
            return kinds;
        }

        private static bool StandAsPlanned(List<(Measure Bar, ZySectionStart Marker)> standing, IReadOnlyList<SectionStartPlace> wanted)
        {
            if (standing.Count != wanted.Count) return false;
            for (int i = 0; i < wanted.Count; i++)
            {
                var (bar, marker) = standing[i];
                var place = wanted[i];
                if (!ReferenceEquals(bar, place.Bar)) return false;
                if (marker.StartTime != 0 || marker.AbsoluteStartTime != bar.StartTime) return false;
                if (marker.LeafId != place.Leaf.Id || marker.Begins != place.Begins) return false;
                if (!marker.PathIds.SequenceEqual(place.Path.Select(m => m.Id))) return false;
                if (!marker.Path.SequenceEqual(place.Path.Select(SketchLeaves.NameOf))) return false;
                if (!marker.PathKinds.SequenceEqual(KindsOf(place.Path))) return false;
            }
            return true;
        }
    }
}
