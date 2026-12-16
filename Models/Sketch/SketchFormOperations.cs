using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// The operations that CHANGE a sketch form's structure, and the rules that
    /// govern them — held here rather than in the sketch view, so that something
    /// other than a hand on a control can invoke them (ruling D78, 2026-08-01:
    /// "you shouldn't build anything that the system can't manipulate when and
    /// if we get to that in any non-trivial way").
    ///
    /// <para>
    /// Each operation takes its arguments explicitly, decides for itself whether
    /// it is allowed, and reports a refusal by returning null rather than by
    /// showing anything. What stays in the view is what is genuinely
    /// presentation: which member is selected, what is logged, what is redrawn,
    /// and what is said to the user.
    /// </para>
    ///
    /// <para>
    /// The rules enforced here are his, and are the same ones the view's buttons
    /// and lists show as unavailable — the two must not drift apart, so the
    /// buttons ask the <c>Can…</c> methods below rather than restating them:
    /// divisions are entered at the top level only, sections and divisions are
    /// mutually exclusive at the top level (D68 and its amendment), and a
    /// division holds sections and never a division (B5, D54). A form BUILT of
    /// divisions still goes into one (D88): its divisions are re-expressed as
    /// sections carrying their own sections as subsections, so no division
    /// ever lands inside a division. A form goes into a DIVISION OR A SECTION,
    /// full or empty, and ADDS to what is already there (D89) — D75's
    /// empty-only target was a session construction and he has overturned it.
    /// </para>
    /// </summary>
    public static class SketchFormOperations
    {
        /// <summary>
        /// The members a container holds: a division's sections, a section's
        /// subsections. Null for anything that is not a container, which
        /// includes a null member — that is the top level.
        /// </summary>
        public static List<FormSection>? ChildrenOf(FormTimelineMember? container) => container switch
        {
            FormDivision division => division.Sections,
            FormSection section => section.Subsections,
            _ => null,
        };

        // ── Adding a member by hand ───────────────────────────────────────────

        /// <summary>
        /// Whether an empty division may be added. Divisions are entered at the
        /// TOP LEVEL only, and not while a loose section stands there — the two
        /// kinds are mutually exclusive at the top level (D68 amendment).
        /// </summary>
        public static bool CanAddDivision(FormDefinition? form) =>
            form != null && !form.Members.Any(m => m is FormSection);

        /// <summary>
        /// Adds an empty division at the end of the top level, named "Division"
        /// and claiming one unit — its own claim from the start (D55), so an
        /// empty timeline gives it the whole strip and a second takes half each.
        /// Returns it, or null when the rule refuses.
        /// </summary>
        public static FormDivision? AddDivision(FormDefinition? form)
        {
            if (!CanAddDivision(form)) return null;

            var division = new FormDivision { Label = "Division", RelativeWeight = 1.0 };
            form!.Members.Add(division);
            return division;
        }

        /// <summary>
        /// Whether an empty section may be added to the level
        /// <paramref name="container"/> holds (null = the top level). Refused
        /// while the TOP level holds divisions — a level that groups its
        /// sections into divisions has no place for a loose section beside them
        /// — and where the new section would stand past
        /// <see cref="FormSection.MaxNestingDepth"/> (the depth the file format
        /// is guaranteed to write and read back): <paramref name="containerLevel"/>
        /// is the level the container itself stands on, 1 at the top of the
        /// timeline, and the section lands one below it. Since D207 the
        /// container may be ANY member — the sketch surface aims these at the
        /// selected member, not only at what is open.
        /// </summary>
        public static bool CanAddSection(
            FormDefinition? form, FormTimelineMember? container, int containerLevel = 1) =>
            form != null
            && (container == null
                ? !form.Members.Any(m => m is FormDivision)
                : containerLevel >= 1 && containerLevel + 1 <= FormSection.MaxNestingDepth);

        /// <summary>
        /// Adds an empty section at the end of the level the container holds —
        /// the top level when the container is null. Returns it, or null when
        /// the rule refuses.
        /// </summary>
        public static FormSection? AddSection(
            FormDefinition? form, FormTimelineMember? container, int containerLevel = 1)
        {
            if (!CanAddSection(form, container, containerLevel)) return null;

            var section = new FormSection { Label = string.Empty };
            var children = ChildrenOf(container);
            if (children != null) children.Add(section);
            else form!.Members.Add(section);
            return section;
        }

        // ── Putting a form onto the timeline ──────────────────────────────────

        /// <summary>
        /// Whether <paramref name="source"/>'s members may be appended at the
        /// top level. The top-level exclusivity governs this path too (his D68
        /// amendment ruling): a form of the other kind from what the timeline
        /// already holds is refused. An empty timeline takes any form.
        /// </summary>
        public static bool CanAppendForm(FormDefinition? form, FormDefinition? source)
        {
            if (form == null || source == null) return false;

            bool topHoldsDivisions = form.Members.Any(m => m is FormDivision);
            bool topHoldsSections = form.Members.Any(m => m is FormSection);
            bool formHoldsDivisions = source.Members.Any(m => m is FormDivision);
            bool formHoldsSections = source.Members.Any(m => m is FormSection);

            return !(formHoldsDivisions && topHoldsSections)
                && !(formHoldsSections && topHoldsDivisions);
        }

        /// <summary>
        /// Appends a form's members to the end of the top level — the standing
        /// multiple-forms rule (2026-07-27): any number of forms may be added
        /// this way, the same form repeatedly. Returns the members that landed,
        /// in order, or null when the rule refuses.
        /// <para>
        /// <paramref name="source"/> is consumed: pass a FRESH copy, as the
        /// libraries build one per call — a form must never be shared by
        /// reference with the timeline.
        /// </para>
        /// </summary>
        public static IReadOnlyList<FormTimelineMember>? AppendForm(
            FormDefinition? form, FormDefinition? source)
        {
            if (!CanAppendForm(form, source)) return null;

            GiveNewIds(source!.Members);
            var added = new List<FormTimelineMember>(source.Members);
            form!.Members.AddRange(added);
            return added;
        }

        /// <summary>
        /// Whether <paramref name="source"/> may be put INTO
        /// <paramref name="container"/> — a division or a section, empty or
        /// already holding sections (rulings D75, D88, D89).
        /// <para>
        /// What the form is BUILT of does not bear on it (D88): a form of
        /// divisions is converted on the way in by
        /// <see cref="SectionFromDivision"/>, so B5 and D54 are kept by the
        /// conversion rather than by a refusal. What the container already
        /// holds does not bear on it either (D89): the form's sections are
        /// added to what is there.
        /// </para>
        /// <para>
        /// A SECTION refuses the stock forms off
        /// <see cref="FormTemplateLibrary.SectionInteriorNames"/> — of the
        /// stock forms, only Binary, Rounded Binary, Bar Form and Strophic go
        /// in (ruling D200, 2026-08-19), while every SAVED form does (its
        /// first amendment, the same day). The refusal is by the form's NAME,
        /// which is how he gave the rule; a division takes any form, as
        /// before.
        /// </para>
        /// <para>
        /// <paramref name="containerLevel"/> is which level the container
        /// itself stands on — 1 at the top of the timeline. It is asked for
        /// because the other refusal is a DEPTH refusal: a form carries
        /// its own nesting, and putting it inside something already deep could
        /// otherwise build a sketch past
        /// <see cref="FormSection.MaxNestingDepth"/>, which is the depth the
        /// composition's file format is guaranteed to write and read back. MY
        /// CONSTRUCTION, flagged: he ruled on what a form does, not on this
        /// limit, but an operation that can build an unsaveable sketch would
        /// break the standing rule that a sketch is always saveable.
        /// </para>
        /// </summary>
        public static bool CanAddFormInto(
            FormTimelineMember? container, FormDefinition? source, int containerLevel = 1) =>
            container is FormDivision or FormSection
            && source != null
            && source.Members.Count > 0
            && (container is not FormSection || FormTemplateLibrary.MayFillSection(source.Name))
            && containerLevel >= 1
            && containerLevel + DepthOf(source) <= FormSection.MaxNestingDepth;

        /// <summary>
        /// How many levels of members a form carries: 1 for a flat sequence, 2
        /// for one whose members hold sections of their own (Sonata), and so on.
        /// A division counts as the one level its converted section will occupy.
        /// </summary>
        public static int DepthOf(FormDefinition form) =>
            form.Members.Count == 0 ? 0 : form.Members.Max(DepthOf);

        private static int DepthOf(FormTimelineMember member) => member switch
        {
            FormDivision division => 1 + (division.Sections.Count == 0
                ? 0 : division.Sections.Max(DepthOf)),
            FormSection section => 1 + (section.Subsections.Count == 0
                ? 0 : section.Subsections.Max(DepthOf)),
            _ => 0,
        };

        /// <summary>
        /// The section a division becomes when it is carried one level down into
        /// another division (ruling D88): the division's own name, its own
        /// length claim, and its sections as that section's SUBSECTIONS. The two
        /// carry the same proportional meaning already — a division's sections
        /// are shares within it exactly as a parent section's subsections are
        /// shares within the parent (D55, B5 amendment) — so nothing about the
        /// form's proportions moves in the conversion.
        /// <para>
        /// The section keeps the default <see cref="FormSectionKind.Custom"/>:
        /// a division's name is a grouping name and makes no functional claim,
        /// and choosing a Kind for it here would be inventing one.
        /// </para>
        /// </summary>
        public static FormSection SectionFromDivision(FormDivision division) =>
            new()
            {
                // The division's id goes with it (D544): an empty division is a sketch leaf,
                // and its bars stay its own as the section it becomes.
                Id = division.Id,
                Label = division.Label,
                RelativeWeight = division.EffectiveWeight,
                Subsections = new List<FormSection>(division.Sections),
            };

        /// <summary>
        /// Puts a form into a division or a section — a division serving as a
        /// movement, or as one piece of a song cycle (ruling D75), and equally
        /// a section being given its inner shape. A form of loose sections goes
        /// in as its sections; a form of divisions goes in as those divisions
        /// converted to sections holding subsections (ruling D88: "The Sonata
        /// can either be a complete work or a division of a larger work").
        /// <para>
        /// The form's sections are ADDED at the END of whatever the container
        /// already holds, and nothing there is disturbed (ruling D89: "a form
        /// is a group of sections, and when dropped into a division or section
        /// holding other sections, it just adds to them, does not replace
        /// them"). Returns the sections that landed at the container's own
        /// child level, in order, or null when the rule refuses.
        /// </para>
        /// <para>
        /// <paramref name="source"/> is consumed: pass a FRESH copy.
        /// </para>
        /// </summary>
        public static IReadOnlyList<FormSection>? AddFormInto(
            FormTimelineMember? container, FormDefinition? source, int containerLevel = 1)
        {
            if (!CanAddFormInto(container, source, containerLevel)) return null;

            GiveNewIds(source!.Members);
            var placed = new List<FormSection>(source.Members.Count);
            foreach (var member in source.Members)
            {
                switch (member)
                {
                    case FormDivision sourceDivision:
                        placed.Add(SectionFromDivision(sourceDivision));
                        break;
                    case FormSection section:
                        placed.Add(section);
                        break;
                }
            }

            ChildrenOf(container)!.AddRange(placed);
            return placed;
        }

        /// <summary>
        /// Gives <paramref name="members"/> and every member inside them a fresh id (D544):
        /// a form copied out of a library carries the ids it was saved with, and a form saved
        /// from this sketch and put back onto it would otherwise share them with the members
        /// it was saved from, whose bars name them.
        /// </summary>
        public static void GiveNewIds(IEnumerable<FormTimelineMember> members)
        {
            foreach (var member in members)
            {
                member.Id = FormTimelineMember.NewId();
                if (ChildrenOf(member) is { } inside) GiveNewIds(inside);
            }
        }
    }
}
