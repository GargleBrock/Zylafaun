using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models.Sketch
{
    /// <summary>The staves standing at a level and the level they are set on.</summary>
    /// <param name="Owner">The <see cref="FormDefinition"/> (the composition) or the
    /// <see cref="FormTimelineMember"/> whose list stands there.</param>
    /// <param name="Ids">That owner's list: resource Ids into the composition's pool.</param>
    public sealed record SketchStaffSource(object Owner, List<int> Ids);

    /// <summary>
    /// D484 fourth amendment (his words 2026-11-14): "If a composition has divisions, each
    /// division, by default, has the same staves throughout, varying only from division to
    /// division though a subsection can change this. If a composition is entirely composed of
    /// sections and no division then that choice is optional. The first set of staves added to
    /// any top-level section may be applied to all the sections or only the selected section.
    /// When staves are added to a unit, the option to apply those to all its subunits, should
    /// be an available option."
    /// <para>
    /// A level's staves stand in it and in every level inside it, down to a level that sets
    /// its own — the rule time signatures and keys already follow (D487 first amendment). The
    /// levels that may set their own are those D168 names: the composition, a division, a
    /// division's own section, and a section at the top level; a subsection never does, and
    /// always has the staves of the section holding it.
    /// </para>
    /// <para>
    /// A change made in the channel drawer goes either to EVERY SECTION or to the aimed level
    /// ONLY. Every section: aimed at a section, the change is made on the level holding it
    /// (its division, or the composition) and on every section in that level that sets its
    /// own staves; aimed at the composition or a division, on it and on every level inside it
    /// that sets its own. Only: on the aimed level's own list; a section that followed starts
    /// its own list from the staves it had, so nothing it had is lost but what was taken out.
    /// </para>
    /// </summary>
    public static class SketchStaves
    {
        /// <summary>
        /// True when the member at the end of <paramref name="path"/> may set staves of its
        /// own (D168): a member at the top level (a division or a section), or a division's own
        /// section. Never a subsection.
        /// </summary>
        public static bool MayHoldStaves(IReadOnlyList<FormTimelineMember> path) =>
            path.Count == 1 || (path.Count == 2 && path[0] is FormDivision);

        /// <summary>True when the member's staves are its own, not the enclosing level's.</summary>
        public static bool SetsOwn(FormTimelineMember member) =>
            member.SetsOwnStaves || member.ChannelInstantiations.Count > 0;

        /// <summary>
        /// The staves standing at <paramref name="member"/> (null = the composition itself):
        /// the nearest level, from the member upwards, that may set its own and does; else the
        /// composition's. A member the form does not hold reads as the composition.
        /// </summary>
        public static SketchStaffSource At(FormDefinition form, FormTimelineMember? member)
        {
            if (member != null && SketchSignatures.PathTo(form, member) is { } path)
            {
                for (int i = path.Count - 1; i >= 0; i--)
                {
                    if (MayHoldStaves(path.Take(i + 1).ToList()) && SetsOwn(path[i]))
                        return new(path[i], path[i].ChannelInstantiations);
                }
            }
            return new(form, form.ChannelInstantiations);
        }

        /// <summary>
        /// Where an "every section" change aimed at <paramref name="member"/> is made: the
        /// composition or a division aimed at is its own; a section's is the level holding it
        /// (its division, or the composition for a top-level section). Null for a member that
        /// may not hold staves.
        /// </summary>
        public static object? EverySectionLevel(FormDefinition form, FormTimelineMember? member)
        {
            if (member is null) return form;
            if (SketchSignatures.PathTo(form, member) is not { } path || !MayHoldStaves(path)) return null;
            if (member is FormDivision) return member;
            return path.Count == 2 ? path[0] : form;
        }

        /// <summary>
        /// Adds staff <paramref name="id"/> at the aimed level (null = the composition):
        /// to every section, or to the aimed level only (see the class summary).
        /// </summary>
        public static void Add(FormDefinition form, FormTimelineMember? aim, int id, bool everySection)
        {
            foreach (var list in ListsToChange(form, aim, everySection))
                if (!list.Contains(id)) list.Add(id);
        }

        /// <summary>
        /// Takes staff <paramref name="id"/> out at the aimed level (null = the composition):
        /// from every section, or from the aimed level only. The resource stays in the pool.
        /// </summary>
        public static void Remove(FormDefinition form, FormTimelineMember? aim, int id, bool everySection)
        {
            foreach (var list in ListsToChange(form, aim, everySection))
                list.Remove(id);
        }

        /// <summary>
        /// The lists a change touches, each member's made its own first (a member that followed
        /// takes a copy of the staves it had).
        /// </summary>
        private static List<List<int>> ListsToChange(FormDefinition form, FormTimelineMember? aim, bool everySection)
        {
            var lists = new List<List<int>>();
            object? level = everySection ? EverySectionLevel(form, aim) : (object?)aim ?? form;
            if (level is null) return lists;

            if (level is FormDefinition)
            {
                lists.Add(form.ChannelInstantiations);
                if (!everySection) return lists;
                foreach (var member in form.Members)
                {
                    if (SetsOwn(member)) lists.Add(member.ChannelInstantiations);
                    if (member is FormDivision division)
                        lists.AddRange(division.Sections.Where(SetsOwn).Select(s => s.ChannelInstantiations));
                }
                return lists;
            }

            var owner = (FormTimelineMember)level;
            if (SketchSignatures.PathTo(form, owner) is not { } path || !MayHoldStaves(path)) return lists;
            MakeOwn(form, owner);
            lists.Add(owner.ChannelInstantiations);
            if (everySection && owner is FormDivision held)
                lists.AddRange(held.Sections.Where(SetsOwn).Select(s => s.ChannelInstantiations));
            return lists;
        }

        /// <summary>
        /// Makes the member's staves its own: one that followed the level enclosing it starts
        /// its list from the staves standing there.
        /// </summary>
        private static void MakeOwn(FormDefinition form, FormTimelineMember member)
        {
            if (SetsOwn(member)) { member.SetsOwnStaves = true; return; }
            var enclosing = SketchSignatures.Enclosing(form, member);
            member.ChannelInstantiations.AddRange(At(form, enclosing).Ids);
            member.SetsOwnStaves = true;
        }
    }
}
