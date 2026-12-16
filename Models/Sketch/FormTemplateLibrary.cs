using System.Collections.Generic;

namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// The stock form templates offered in the sketch window's Form Templates
    /// combo box. Selecting a name drops that template's timeline members
    /// into the sketch timeline (a fresh copy every time — templates are never
    /// shared by reference).
    ///
    /// <para>
    /// EVERY STOCK FORM IS BUILT OF SECTIONS (ruling D90, 2026-08-02). Most are
    /// flat sequences; Sonata is five sections, two of which hold subsections.
    /// Sonata was five DIVISIONS from 2026-07-13 until D90, which is what kept
    /// it out of a division — a division cannot hold a division. Built of
    /// sections it goes anywhere: appended at the top level it is a whole
    /// composition, put into a division it is one movement of a larger work.
    /// No stock form is built of divisions any more; divisions are entered by
    /// hand with +Division, at the top level, and forms go inside them.
    /// </para>
    ///
    /// <para>
    /// A SECTION WRITTEN WITH NO SUBSECTIONS IS NOT A CLAIM THAT IT HAS NONE
    /// (his words, 2026-08-02, on Development and Coda: "they inherently
    /// contain subsections. They are just not listed because those subsections
    /// are dependent on the details of the construction and must be added as
    /// those are developed"). This governs every leaf section in every form
    /// here, not Sonata's alone — Binary's A and B equally.
    /// </para>
    ///
    /// PROVISIONAL (2026-07-12): this list — the form names, their section
    /// sequences, and the relative weights — is a first draft written by the
    /// assistant for the user to correct. Nothing here is a settled vocabulary.
    /// </summary>
    public static class FormTemplateLibrary
    {
        /// <summary>The template names, in combo-box order.</summary>
        public static IReadOnlyList<string> Names { get; } = new[]
        {
            "Binary",
            "Rounded Binary",
            "Ternary",
            "Rondo",
            "Arch",
            "Bar Form",
            "Strophic",
            "Sonata",
        };

        /// <summary>
        /// The STOCK forms a SECTION may be filled with (ruling D200,
        /// 2026-08-19, his list verbatim: "Binary, rounded binary, bar form,
        /// strophic. These forms only should be available to drop into
        /// sections"). The other stock forms are refused a section; they still
        /// go into a DIVISION or at the top level as before. USER-SAVED forms
        /// are all allowed into a section — D200's first amendment, his order
        /// the same day ("Somebody probably will want them included, so
        /// include them").
        /// </summary>
        public static IReadOnlyList<string> SectionInteriorNames { get; } = new[]
        {
            "Binary",
            "Rounded Binary",
            "Bar Form",
            "Strophic",
        };

        /// <summary>
        /// Whether a form of this name may be put into a SECTION (ruling D200
        /// and its first amendment): a STOCK name must be one of the four on
        /// <see cref="SectionInteriorNames"/>; any other name — a saved form,
        /// or a form built by a caller with no window — is allowed. Saved
        /// forms cannot take a stock form's name (FormTemplateStore refuses
        /// it), so a stock name here is always the stock form itself.
        /// </summary>
        public static bool MayFillSection(string name)
        {
            bool stock = false;
            foreach (string stockName in Names)
                if (string.Equals(stockName, name, System.StringComparison.Ordinal)) { stock = true; break; }
            if (!stock) return true;

            foreach (string allowed in SectionInteriorNames)
                if (string.Equals(allowed, name, System.StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>
        /// Builds a fresh copy of the named template, or null if the name is
        /// not in the library.
        /// </summary>
        public static FormDefinition? Create(string name) => name switch
        {
            "Binary" => Form(name, "Two sections: a statement and a contrast (A B).",
                Statement("A", 1.0),
                Contrast("B", 1.0)),

            "Rounded Binary" => Form(name, "A statement, a contrast, and a shortened varied return (A B A′).",
                Statement("A", 1.0),
                Contrast("B", 0.8),
                Return("A′", 0.6, restates: "A", varied: true)),

            "Ternary" => Form(name, "A statement, a contrast, and a full return (A B A).",
                Statement("A", 1.0),
                Contrast("B", 1.0),
                Return("A", 1.0, restates: "A", varied: false)),

            "Rondo" => Form(name, "A refrain alternating with two episodes (A B A C A).",
                Statement("A", 1.0),
                Contrast("B", 0.8),
                Return("A", 1.0, restates: "A", varied: false),
                Contrast("C", 0.8),
                Return("A", 1.0, restates: "A", varied: false)),

            "Arch" => Form(name, "A symmetrical span around a central section (A B C B A).",
                Statement("A", 1.0),
                Contrast("B", 0.8),
                Contrast("C", 1.2),
                Return("B", 0.8, restates: "B", varied: false),
                Return("A", 1.0, restates: "A", varied: false)),

            "Bar Form" => Form(name, "Two statements of the same material, then a longer contrast (A A B).",
                Statement("A", 1.0),
                Return("A", 1.0, restates: "A", varied: false),
                Contrast("B", 1.5)),

            "Strophic" => Form(name, "One statement restated in varied strophes (A A′ A″).",
                Statement("A", 1.0),
                Return("A′", 1.0, restates: "A", varied: true),
                Return("A″", 1.0, restates: "A", varied: true)),

            // Five SECTIONS (his ruling D90, 2026-08-02, replacing the five
            // divisions of 2026-07-13): Introduction, Exposition, Development,
            // Recapitulation, Coda — double-click one that holds subsections to
            // open its detail. Subsections drafted with Sonata Theory zone
            // labels (P, TR, S, C); the recapitulation restates (P′, S′, C′
            // varied — S′ resolved to the tonic area).
            //
            // The five keep exactly the weights their divisions were pinned to
            // (0.5, 3.1, 1.6, 2.9, 0.6 — each division's sections summed), so
            // Sonata's proportions are unchanged by the rewrite.
            //
            // Introduction, Development and Coda are PLAIN sections at his
            // order — each was a division holding one section repeating its own
            // name, which carried nothing the name did not already carry. Their
            // inner divisions belong to the particular piece and are added as
            // it is worked out.
            //
            // MY DRAFT, flagged: the section KINDS. Introduction, Development
            // and Coda take the kind their single section carried
            // (Introduction, Contrast, Closing). Exposition and Recapitulation
            // are mine to answer for — Statement and Return-restating-the-
            // Exposition, mirroring their own P and P′. (This differs from the
            // runtime conversion in SketchFormOperations, which leaves a
            // converted division neutral: there the name really is only a
            // grouping name, while these are written by hand and can say what
            // they mean.)
            "Sonata" => Form(name, "Five sections: Introduction, Exposition (P TR S C), Development, Recapitulation (P′ TR′ S′ C′), Coda.",
                Introduction("Introduction", 0.5),
                Holding(Statement("Exposition", 3.1),
                    Statement("P", 1.0),
                    Transition("TR", 0.6),
                    Contrast("S", 1.0),
                    Closing("C", 0.5)),
                Contrast("Development", 1.6),
                Holding(Return("Recapitulation", 2.9, restates: "Exposition", varied: true),
                    Return("P′", 0.9, restates: "P", varied: true),
                    Transition("TR′", 0.5),
                    Return("S′", 1.0, restates: "S", varied: true),
                    Return("C′", 0.5, restates: "C", varied: true)),
                Closing("Coda", 0.6)),

            _ => null,
        };

        // The stock forms carried running-time ranges from 2026-08-01 (D74) until
        // 2026-11-22, when the composition's length was taken out (D74 first
        // amendment). The researched table stands in RULINGS.md under D74.
        private static FormDefinition Form(string name, string description, params FormTimelineMember[] members)
        {
            var form = new FormDefinition { Name = name, Description = description };
            form.Members.AddRange(members);
            // No stock form holds a division since D90, so this settles nothing
            // here now. It stays because a FormDefinition arriving from
            // anywhere must have had it called, and calling it twice is
            // harmless (ruling D55).
            form.PinUnsetDivisionWeights();
            return form;
        }

        /// <summary>
        /// Puts <paramref name="subsections"/> inside <paramref name="parent"/>
        /// and returns the parent. The parent keeps its own weight and theirs
        /// are shares within it (B5 amendment, 2026-07-29), so writing a form
        /// this way changes none of its proportions on the level it stands in.
        /// </summary>
        private static FormSection Holding(FormSection parent, params FormSection[] subsections)
        {
            parent.Subsections.AddRange(subsections);
            return parent;
        }

        private static FormSection Introduction(string label, double weight) =>
            new() { Kind = FormSectionKind.Introduction, Label = label, RelativeWeight = weight };

        private static FormSection Statement(string label, double weight) =>
            new() { Kind = FormSectionKind.Statement, Label = label, RelativeWeight = weight };

        private static FormSection Contrast(string label, double weight) =>
            new() { Kind = FormSectionKind.Contrast, Label = label, RelativeWeight = weight };

        private static FormSection Transition(string label, double weight) =>
            new() { Kind = FormSectionKind.Transition, Label = label, RelativeWeight = weight };

        private static FormSection Closing(string label, double weight) =>
            new() { Kind = FormSectionKind.Closing, Label = label, RelativeWeight = weight };

        private static FormSection Return(string label, double weight, string restates, bool varied) =>
            new()
            {
                Kind = FormSectionKind.Return,
                Label = label,
                RelativeWeight = weight,
                RestatesLabel = restates,
                IsVaried = varied,
            };
    }
}
