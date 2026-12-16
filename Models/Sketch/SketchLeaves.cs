using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// The leaves of a composition's sketch (D544): the members holding no members — a section
    /// with no subsections, a division with no sections — in the sketch's order, which is the
    /// order their bars stand in the score. An undivided composition is its own single leaf,
    /// given here as a null member. The sketch is the part of the composition's one tree nearest
    /// the root; its leaves may stand at different depths.
    /// </summary>
    public static class SketchLeaves
    {
        /// <summary>
        /// The leaves of <paramref name="form"/> in order; a list holding one null (the
        /// composition itself) when the form holds no member.
        /// </summary>
        public static IReadOnlyList<FormTimelineMember?> Of(FormDefinition form)
        {
            var leaves = new List<FormTimelineMember?>();
            if (form == null || form.Members.Count == 0)
            {
                leaves.Add(null);
                return leaves;
            }
            foreach (var member in form.Members) Collect(member, leaves);
            return leaves;
        }

        private static void Collect(FormTimelineMember member, List<FormTimelineMember?> leaves)
        {
            var inside = SketchFormOperations.ChildrenOf(member);
            if (inside == null || inside.Count == 0)
            {
                leaves.Add(member);
                return;
            }
            foreach (var child in inside) Collect(child, leaves);
        }

        /// <summary>True when <paramref name="member"/> holds no members.</summary>
        public static bool IsLeaf(FormTimelineMember member) =>
            SketchFormOperations.ChildrenOf(member) is not { Count: > 0 };

        /// <summary>Every member of the form, at every level, in the sketch's order (a member before those inside it).</summary>
        public static IEnumerable<FormTimelineMember> AllMembers(FormDefinition form)
        {
            if (form == null) yield break;
            foreach (var member in form.Members)
                foreach (var m in WithInside(member))
                    yield return m;
        }

        private static IEnumerable<FormTimelineMember> WithInside(FormTimelineMember member)
        {
            yield return member;
            if (SketchFormOperations.ChildrenOf(member) is { } inside)
                foreach (var child in inside)
                    foreach (var m in WithInside(child))
                        yield return m;
        }

        /// <summary>The member of <paramref name="form"/> whose id is <paramref name="id"/>, at any level; null when none is.</summary>
        public static FormTimelineMember? FindById(FormDefinition form, string? id) =>
            string.IsNullOrEmpty(id) ? null : AllMembers(form).FirstOrDefault(m => m.Id == id);

        /// <summary>The first leaf inside <paramref name="member"/>, or the member itself when it is a leaf.</summary>
        public static FormTimelineMember FirstLeafOf(FormTimelineMember member)
        {
            var at = member;
            while (SketchFormOperations.ChildrenOf(at) is { Count: > 0 } inside) at = inside[0];
            return at;
        }

        /// <summary>
        /// Gives a fresh id to every member whose id is empty or already taken by a member
        /// earlier in the sketch's order. Returns how many were given one. A member read from
        /// a file written before members had ids has one already (its constructor gives it),
        /// so this mends only a form put together from copies that share ids.
        /// </summary>
        public static int MakeIdsUnique(FormDefinition form)
        {
            int given = 0;
            var seen = new HashSet<string>();
            foreach (var member in AllMembers(form))
            {
                if (string.IsNullOrEmpty(member.Id) || !seen.Add(member.Id))
                {
                    member.Id = FormTimelineMember.NewId();
                    seen.Add(member.Id);
                    given++;
                }
            }
            return given;
        }

        /// <summary>
        /// The name a leaf is called by in a window: the member's own name, "(unnamed section)"
        /// or "(unnamed division)" when it has none, "the composition" for the undivided
        /// composition.
        /// </summary>
        public static string NameOf(FormTimelineMember? member) => member switch
        {
            null => "the composition",
            FormDivision d when d.Label.Length > 0 => d.Label,
            FormDivision => "(unnamed division)",
            FormSection s when s.Label.Length > 0 => s.Label,
            _ => "(unnamed section)",
        };
    }
}
