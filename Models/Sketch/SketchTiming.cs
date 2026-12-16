using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// Reads a sketch's members as shares of the whole: a member's share of the
    /// level it stands in, carried through every member holding it — the same
    /// arithmetic the strip lays out. Nothing here changes a weight or a
    /// duration: this is a READING of the sketch, never a deformation of it (C1).
    /// <para>
    /// From 2026-08-01 (D74) these shares were also read in minutes against the
    /// composition's approximate length. The length was taken out 2026-11-22
    /// (D74 first amendment, his order: "I don't want to specify a composition
    /// length anywhere at this time"), and the minutes reading with it.
    /// </para>
    /// </summary>
    public static class SketchTiming
    {
        /// <summary>
        /// A member's claim on the level it stands in — the same claim the
        /// timeline lays out (ruling D55).
        /// </summary>
        public static double WeightOf(FormTimelineMember member) => member switch
        {
            FormDivision division => System.Math.Max(0.05, division.EffectiveWeight),
            FormSection section => System.Math.Max(0.05, section.RelativeWeight),
            _ => 1.0,
        };

        /// <summary>
        /// The members a member holds: a division's sections, a section's
        /// subsections. Null for one that holds none.
        /// </summary>
        public static IReadOnlyList<FormTimelineMember>? ChildrenOf(FormTimelineMember? member) => member switch
        {
            FormDivision division => division.Sections,
            FormSection section => section.Subsections,
            _ => null,
        };

        /// <summary>
        /// The share of the WHOLE composition a member takes, between 0 and 1 —
        /// its share of its own level multiplied through every member holding
        /// it. Returns 0 for a member the form does not hold.
        /// </summary>
        public static double ShareOfWhole(FormDefinition form, FormTimelineMember member)
        {
            if (form == null || member == null) return 0;
            return ShareWithin(form.Members, member, 1.0);
        }

        private static double ShareWithin(
            IReadOnlyList<FormTimelineMember> level, FormTimelineMember wanted, double levelShare)
        {
            double total = level.Sum(WeightOf);
            if (total <= 0) return 0;

            foreach (var member in level)
            {
                double share = levelShare * (WeightOf(member) / total);
                if (ReferenceEquals(member, wanted)) return share;

                var held = ChildrenOf(member);
                if (held is { Count: > 0 })
                {
                    double found = ShareWithin(held, wanted, share);
                    if (found > 0) return found;
                }
            }
            return 0;
        }

        /// <summary>
        /// The share of the whole composition that a RUN of members standing in
        /// one level takes together — what a form's own members take once they
        /// have been added. <paramref name="container"/> is the member holding
        /// that level, or null for the top level.
        /// <para>
        /// It says the same thing in both cases his rulings name: a form
        /// appended at the top level takes its share of the whole, and a form
        /// filling a division takes exactly that division's share, since its
        /// sections are all the division holds.
        /// </para>
        /// </summary>
        public static double ShareOfWhole(
            FormDefinition form, FormTimelineMember? container, IEnumerable<FormTimelineMember> members)
        {
            if (form == null) return 0;

            var level = (IReadOnlyList<FormTimelineMember>?)ChildrenOf(container) ?? form.Members;
            double total = level.Sum(WeightOf);
            if (total <= 0) return 0;

            double claimed = members.Sum(WeightOf) / total;
            double containerShare = container == null ? 1.0 : ShareOfWhole(form, container);
            return containerShare * claimed;
        }
    }
}
