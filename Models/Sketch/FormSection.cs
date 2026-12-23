using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// Structural-function category of a form section. Mirrors the four-way
    /// category coloring already used by the chant structural-timeline palette
    /// (StructuralTimelinePaletteItem: Initial=establishment, Medial=development,
    /// Terminal=closure, Connective=transition), plus Neutral for the plain
    /// Section block. The Sketch palette maps these to the same colors so the
    /// two UIs stay parallel.
    /// </summary>
    public enum FormSectionCategory
    {
        Neutral,
        Initial,
        Medial,
        Terminal,
        Connective
    }

    /// <summary>
    /// The kinds of building block available for constructing an arbitrary form.
    /// Initial vocabulary (2026-07-04) — see AESTHETIC_REGIONS_MODEL.md §9;
    /// expected to be revised from real sketching experience.
    /// </summary>
    public enum FormSectionKind
    {
        /// <summary>
        /// A custom-named section — the type ID behind the FIRST entry of a
        /// section's name dropdown, which frees the name box for a name the
        /// user types. Lives in this single enum together with the named form
        /// sections (2026-07-12 ruling).
        /// </summary>
        Custom,

        /// <summary>A neutral section with no functional claim.</summary>
        Section,

        /// <summary>Prefatory material framing what follows.</summary>
        Introduction,

        /// <summary>Presents primary material — what later sections refer back to.</summary>
        Statement,

        /// <summary>Departure from stated material (the B of ABA thinking).</summary>
        Contrast,

        /// <summary>Restatement of earlier material, literal or varied.</summary>
        Return,

        /// <summary>Connective passage carrying one section into another.</summary>
        Transition,

        /// <summary>Terminal material that ends a span (codetta / coda by scale).</summary>
        Closing
    }

    /// <summary>
    /// One member of the sketch timeline: either one loose FormSection or one
    /// FormDivision grouping sections (2026-07-13 ruling). A DIVISION still
    /// holds sections only — there is no division inside a division — but a
    /// SECTION may now hold sections of its own (B5 amendment, 2026-07-29), so
    /// sections nest to <see cref="FormSection.MaxNestingDepth"/> levels. The
    /// JSON discriminator keeps saved sketches readable
    /// ("$kind": "section" | "division").
    /// </summary>
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "$kind")]
    [JsonDerivedType(typeof(FormSection), "section")]
    [JsonDerivedType(typeof(FormDivision), "division")]
    public abstract class FormTimelineMember
    {
        /// <summary>
        /// This member's own id, never shown (D544): a bar of the score names the sketch leaf
        /// it belongs to by this id (<see cref="Measure.SketchLeafId"/>), so the bars follow
        /// their leaf through a move, an undo of the Sketch and a save. Every new member is
        /// given a fresh one; a member read from a file without one is given one; a form put
        /// onto the timeline from a library is given new ones
        /// (<see cref="SketchFormOperations.GiveNewIds"/>), so two copies of a form never
        /// share an id.
        /// </summary>
        public string Id { get; set; } = NewId();

        /// <summary>A fresh member id.</summary>
        public static string NewId() => System.Guid.NewGuid().ToString("N");

        /// <summary>
        /// The channel resources instantiated at this member, as Ids into the
        /// composition's <see cref="ChannelResourcePool"/> (rulings D165/D168): a
        /// staff stands in the score here, for the portion of the score this
        /// member covers. Only a DIVISION, a division's own section or a
        /// TOP-LEVEL SECTION may hold entries — a subsection never contains or
        /// alters an instantiation (D168) — which the sketch surface enforces; the
        /// field lives on the shared base because both eligible kinds need it.
        /// Since D484 fourth amendment the list is this member's OWN set of staves,
        /// standing in it and in every member inside it that sets none of its own;
        /// a member that sets none follows the level enclosing it
        /// (<see cref="SketchStaves.At"/>). Empty in every sketch saved before
        /// 2026-08-14.
        /// </summary>
        public List<int> ChannelInstantiations { get; set; } = new();

        /// <summary>
        /// True when this member's staves are its own even while
        /// <see cref="ChannelInstantiations"/> is empty (D484 fourth amendment): a
        /// section whose staves were all taken out "for this section only" holds no
        /// staves, rather than following its division again. A member with entries
        /// sets its own whatever this says (<see cref="SketchStaves.SetsOwn"/>).
        /// False in every sketch saved before 2026-11-14.
        /// </summary>
        public bool SetsOwnStaves { get; set; }

        /// <summary>
        /// The assets applied to this member, each to the WHOLE of it (D450 first
        /// amendment; D461): dropped on its block, or under the timeline while it was the
        /// level shown. An asset is never a member of the form: it directs and constrains
        /// what is built in the member it is applied to. A curve's time shape runs over
        /// this member's entire time domain, drawn in a function lane the full width of
        /// the timeline once the member is opened and the asset is opened. The only store
        /// of a member's assets since D461 retired a section's bottom-lane and in-block
        /// lane attributes. Empty in every sketch saved before 2026-11-05.
        /// </summary>
        public List<ZyAttribute> TimelineAttributes { get; set; } = new();

        /// <summary>
        /// The time signature this member sets for itself, or null when it follows the
        /// level enclosing it (D487 first amendment): a member's own setting covers the
        /// member and everything inside it, down to the next member inside that sets its
        /// own. Any member at any level may set one. Read with
        /// <see cref="SketchSignatures.TimeAt"/>. Null in every sketch saved before
        /// 2026-11-11.
        /// </summary>
        public SketchTimeSignature? TimeSignature { get; set; }

        /// <summary>
        /// The key signature this member sets for itself, or null when it follows the
        /// level enclosing it (D487 first amendment), on the same rule as
        /// <see cref="TimeSignature"/>. Read with <see cref="SketchSignatures.KeyAt"/>.
        /// </summary>
        public SketchKeySignature? KeySignature { get; set; }

        /// <summary>
        /// The tempo this member starts at, set for itself, or null when it follows the
        /// level enclosing it (D487 second amendment), on the same rule as
        /// <see cref="TimeSignature"/>. Read with <see cref="SketchSignatures.TempoAt"/>.
        /// </summary>
        public SketchTempo? InitialTempo { get; set; }

        /// <summary>
        /// The styles this member sets for itself, its voices' included, or null when it
        /// follows the level enclosing it (D599), on the same rule as
        /// <see cref="TimeSignature"/>. Read with <see cref="SketchStyles.At"/>.
        /// </summary>
        public SketchStyleSetting? Style { get; set; }

        // No length in bars (D487 third amendment, 2026-11-11 to 2026-11-22): taken out
        // with every composition length (D74 first amendment and its second, his "it should
        // go as well"). A file holding "bars" on a member reads without it.
    }

    /// <summary>
    /// One section in a sketched form — the lower-level unit of the sketch
    /// timeline (2026-07-13 terminology ruling: the lower-level units are
    /// SECTIONS; the major grouping units are DIVISIONS). RelativeWeight is a
    /// proportional length claim among sibling sections: intent for the
    /// sketch→tree transform, never an exact duration (realization settles
    /// actual lengths).
    /// A section's assets are its <see cref="FormTimelineMember.TimelineAttributes"/>,
    /// each applying to the whole section (D461, which retired the bottom-lane
    /// and in-block lane attributes of ruling A18).
    /// <para>
    /// A section may hold SUBSECTIONS (B5 amendment, 2026-07-29). The parent
    /// KEEPS ITS OWN <see cref="RelativeWeight"/>, and its subsections' weights
    /// are shares WITHIN it: editing a subsection changes only how the parent's
    /// span is divided, never the parent's claim on the level it sits in. This
    /// is the reverse of a division, which has no weight of its own and takes
    /// the sum of its sections'.
    /// </para>
    /// </summary>
    public class FormSection : FormTimelineMember
    {
        /// <summary>
        /// How many levels of members a sketch timeline may hold: a top-level
        /// member is level 1, a subsection of a top-level section is level 2,
        /// and so on. The limit is not a design preference but a file-format
        /// guarantee: System.Text.Json refuses to write past a depth of 64
        /// (nothing in this project raises that default), and each level of
        /// nesting costs two of those — an unlimited sketch could therefore be
        /// built in the app and then refuse to save or to open again. Twelve
        /// levels stay far inside the limit whatever else a section carries.
        /// </summary>
        public const int MaxNestingDepth = 12;

        public FormSectionKind Kind { get; set; } = FormSectionKind.Custom;

        /// <summary>
        /// Letter-scheme label ("A", "B", "A′") or a name ("Verse 1").
        /// </summary>
        public string Label { get; set; } = "";

        /// <summary>
        /// Proportional length claim relative to sibling sections. 1.0 = the
        /// weight of a plain statement; a transition might claim 0.25.
        /// </summary>
        public double RelativeWeight { get; set; } = 1.0;

        /// <summary>
        /// For a Return: the Label of the earlier section this restates.
        /// </summary>
        public string? RestatesLabel { get; set; }

        /// <summary>
        /// For a Return: true = varied restatement (A′), false = literal (A).
        /// </summary>
        public bool IsVaried { get; set; }

        /// <summary>
        /// This section's own sections, in order — empty for a section that
        /// holds none (B5 amendment, 2026-07-29). Their RelativeWeights are
        /// shares WITHIN this section's span, so nothing here changes this
        /// section's own <see cref="RelativeWeight"/>. A section's attributes
        /// stay on the section they were placed on: an attribute on a parent
        /// applies across its subsections.
        /// </summary>
        public List<FormSection> Subsections { get; set; } = new();

        /// <summary>True when this section groups sections of its own.</summary>
        [JsonIgnore]
        public bool HasSubsections => Subsections.Count > 0;

        /// <summary>
        /// This section and every section below it, counted once each — what a
        /// message means by "sections" when a parent may hold more.
        /// </summary>
        [JsonIgnore]
        public int SectionCountWithDescendants =>
            1 + Subsections.Sum(s => s.SectionCountWithDescendants);
    }

    /// <summary>
    /// A division: the sketch timeline's major grouping unit — a name over an
    /// ordered list of sections (2026-07-13 ruling). Closed, it renders as one
    /// block on the timeline; double-click opens it to show only its sections.
    /// <para>
    /// A division has its OWN length claim (ruling D55, 2026-07-29). What is
    /// put inside it does not change that claim: its sections' weights are
    /// shares WITHIN it, exactly as a parent section's subsections are shares
    /// within the parent. Until D55 a division had no weight of its own and
    /// took its sections' sum, which meant adding a section to one division
    /// silently took time from every other member of the timeline.
    /// </para>
    /// </summary>
    public class FormDivision : FormTimelineMember
    {
        /// <summary>The division's name ("Exposition", "Recapitulation").</summary>
        public string Label { get; set; } = "";

        /// <summary>The division's sections, in order.</summary>
        public List<FormSection> Sections { get; set; } = new();

        /// <summary>
        /// The division's own proportional length claim among its siblings —
        /// null in a sketch saved before divisions had one. A null is settled
        /// once, at the moment the form is read or built, by
        /// <see cref="FormDefinition.PinUnsetDivisionWeights"/>, so that an
        /// older sketch keeps exactly the proportions it was saved with; after
        /// that the claim is the division's own and nothing but the user
        /// changes it.
        /// </summary>
        public double? RelativeWeight { get; set; }

        /// <summary>
        /// The claim this division makes now: its own weight once set, and
        /// until then what it would have claimed under the pre-D55 rule.
        /// </summary>
        [JsonIgnore]
        public double EffectiveWeight => RelativeWeight ?? WeightFromSections;

        /// <summary>
        /// What the pre-D55 rule gave a division: the sum of its sections'
        /// weights, each floored at 0.05 to match the layout floor; 1.0 for an
        /// empty division, which under that rule could claim nothing at all.
        /// This is the value an unset weight is pinned to, and nothing else
        /// reads it.
        /// </summary>
        [JsonIgnore]
        public double WeightFromSections =>
            Sections.Count == 0
                ? 1.0
                : Sections.Sum(s => System.Math.Max(0.05, s.RelativeWeight));
    }

    /// <summary>
    /// A complete (possibly still coarse) form: a named sequence of timeline
    /// members — loose sections and divisions, in order. Both stock forms
    /// offered in the forms palette and user-constructed custom forms are
    /// FormDefinitions.
    /// </summary>
    public class FormDefinition
    {
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";

        /// <summary>
        /// The timeline's members, in order: each is one loose section or one
        /// division holding sections.
        /// </summary>
        public List<FormTimelineMember> Members { get; set; } = new();

        // No running-time range (D74's FormTimeRange): taken out 2026-11-22 with the
        // composition's length (D74 first amendment). A file holding "TimeRange"
        // reads without it; the researched ranges stand in RULINGS.md under D74.

        /// <summary>
        /// The names of the forms picked from Form Templates onto this timeline's TOP
        /// level, in the order they were added (D438 fourth amendment, 2026-11-05: "If
        /// it's a template, the template name should follow the composition name").
        /// The composition's rectangle reads them between its title and its count. A
        /// form put into a division or a section is not listed: it is not the top
        /// level's. Cleared when the top level is emptied (Reset, or the last member
        /// deleted). Empty in a sketch saved before the list existed.
        /// </summary>
        public List<string> TopLevelForms { get; set; } = new();

        /// <summary>
        /// The attributes applied to the WHOLE composition while the timeline showed its
        /// top level (D450 first amendment): each one's time shape is a curve over the
        /// entire composition, drawn in a function lane the full width of the timeline,
        /// the top-level members marked on it by inert vertical lines.
        /// </summary>
        public List<ZyAttribute> TimelineAttributes { get; set; } = new();

        /// <summary>
        /// The channel resources instantiated at the COMPOSITION itself (D484, his
        /// order 2026-11-10: the undivided composition block gets Add/Edit Channels on
        /// its right-click), as Ids into the composition's
        /// <see cref="ChannelResourcePool"/>: each stands in the score for the whole
        /// composition, before any division exists and after. A division's or a
        /// first-level section's own instantiations
        /// (<see cref="FormTimelineMember.ChannelInstantiations"/>) stand beside these
        /// for the portion that member covers. Empty in every sketch saved before
        /// 2026-11-10.
        /// </summary>
        public List<int> ChannelInstantiations { get; set; } = new();

        /// <summary>
        /// The composition's own time signature (D487 first amendment), followed by every
        /// member that sets none of its own; null until set, when the starting value 4/4
        /// stands (<see cref="SketchSignatures.DefaultTime"/>).
        /// </summary>
        public SketchTimeSignature? TimeSignature { get; set; }

        /// <summary>
        /// The composition's own key signature (D487 first amendment), followed by every
        /// member that sets none of its own; null until set, when the starting value
        /// C major stands (<see cref="SketchSignatures.DefaultKey"/>).
        /// </summary>
        public SketchKeySignature? KeySignature { get; set; }

        /// <summary>
        /// The composition's own initial tempo (D487 second amendment), followed by every
        /// member that sets none of its own; null until set, when the composition's tempo
        /// (<see cref="Composition.Tempo"/>) stands.
        /// </summary>
        public SketchTempo? InitialTempo { get; set; }

        /// <summary>
        /// The composition's own styles, its voices' included (D599), followed by every member
        /// that sets none of its own; null until set, when the composition's starting style
        /// stands everywhere (<see cref="SketchStyles.Starting"/>).
        /// </summary>
        public SketchStyleSetting? Style { get; set; }

        // No length in bars for the composition either (taken out 2026-11-22, D74 second
        // amendment): since D544 every leaf of the sketch holds its own bars.

        /// <summary>
        /// True when the form holds anything worth saving: a member, an asset applied
        /// to the whole composition, a channel instantiated at the composition, or the
        /// composition's own style, time signature, key signature or initial tempo. The
        /// composition file writes the form only then (an undivided composition with its
        /// own assets, channels or signatures holds no member, and is saved all the same).
        /// </summary>
        [JsonIgnore]
        public bool HoldsAnything =>
            Members.Count > 0 || TimelineAttributes.Count > 0 || ChannelInstantiations.Count > 0
            || TimeSignature != null || KeySignature != null || InitialTempo != null || Style != null;

        /// <summary>
        /// Settles every division's own length claim (ruling D55). A division
        /// read from a sketch saved before it had one carries null, and takes
        /// the claim the old rule gave it — its sections' summed weights — so
        /// an older sketch opens looking exactly as it was saved. From then on
        /// the claim is the division's own: putting a section into it changes
        /// nothing, and only the user moves it.
        /// <para>
        /// Call this wherever a form arrives from outside the running sketch —
        /// read from a composition file, built from the stock library, copied
        /// out of the saved-form library. Calling it twice is harmless: a
        /// weight already set is left alone.
        /// </para>
        /// </summary>
        public void PinUnsetDivisionWeights()
        {
            foreach (var member in Members)
            {
                if (member is FormDivision { RelativeWeight: null } division)
                    division.RelativeWeight = division.WeightFromSections;
            }
        }
    }
}
