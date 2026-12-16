using System.Linq;
using Xunit;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Tests;

/// <summary>
/// The operations that change a sketch form's structure, and the rules that
/// govern them. That these tests exist at all is the point of ruling D78 ("you
/// shouldn't build anything that the system can't manipulate"): every one of
/// them drives a real operation with no window anywhere, which is exactly what
/// a system driving the sketch would do.
///
/// <para>
/// The rules under test are his: divisions are entered at the top level only and
/// are mutually exclusive there with loose sections (D68 and its amendment); a
/// division holds sections and never a division (B5, D54); the top-level
/// exclusivity governs an appended form too; a form built of divisions goes
/// into a division all the same, its divisions re-expressed as sections holding
/// subsections (D88); a form goes into a division OR a section, empty or full,
/// ADDING to whatever is already there (D89); and every stock form is built of
/// sections, Sonata included, so no form is refused a division on account of
/// what it is made of (D90).
/// </para>
/// </summary>
public class SketchFormOperationsTests
{
    private static FormDefinition Form(params FormTimelineMember[] members)
    {
        var form = new FormDefinition();
        form.Members.AddRange(members);
        return form;
    }

    private static FormSection Section(string label = "A") => new() { Label = label };

    private static FormDivision Division(string label = "D", params FormSection[] sections)
    {
        var division = new FormDivision { Label = label, RelativeWeight = 1.0 };
        division.Sections.AddRange(sections);
        return division;
    }

    /// <summary>
    /// A form built of DIVISIONS. No stock form is one since D90 — Sonata was
    /// the last and is now sections — so the rules that govern such a form are
    /// tested against a hand-built one. A saved form can still be built this
    /// way: save a timeline of divisions as a form.
    /// </summary>
    private static FormDefinition DivisionForm() =>
        Form(Division("I", Section("a"), Section("b")), Division("II", Section("c")));

    // ── Adding a division ─────────────────────────────────────────────────────

    [Fact]
    public void ADivisionMayBeAddedToAnEmptyTimeline()
    {
        var form = Form();
        var division = SketchFormOperations.AddDivision(form);

        Assert.NotNull(division);
        Assert.Same(division, form.Members.Single());
        Assert.Equal("Division", division!.Label);
        Assert.Equal(1.0, division.RelativeWeight);
    }

    [Fact]
    public void ADivisionMayNotBeAddedWhileALooseSectionStandsAtTheTopLevel()
    {
        // The two kinds are mutually exclusive at the top level (D68 amendment).
        var form = Form(Section());

        Assert.False(SketchFormOperations.CanAddDivision(form));
        Assert.Null(SketchFormOperations.AddDivision(form));
        Assert.Single(form.Members);
    }

    [Fact]
    public void ADivisionMayJoinOtherDivisions()
    {
        var form = Form(Division("I"), Division("II"));

        Assert.NotNull(SketchFormOperations.AddDivision(form));
        Assert.Equal(3, form.Members.Count);
    }

    // ── Adding a section ──────────────────────────────────────────────────────

    [Fact]
    public void ASectionMayNotJoinATopLevelHoldingDivisions()
    {
        var form = Form(Division());

        Assert.False(SketchFormOperations.CanAddSection(form, container: null));
        Assert.Null(SketchFormOperations.AddSection(form, container: null));
        Assert.Single(form.Members);
    }

    [Fact]
    public void ASectionMayBeAddedInsideADivisionEvenThoughTheTopLevelHoldsDivisions()
    {
        // Below the top level there are only sections, so it is always allowed.
        var division = Division();
        var form = Form(division);

        var section = SketchFormOperations.AddSection(form, division);

        Assert.NotNull(section);
        Assert.Same(section, division.Sections.Single());
    }

    [Fact]
    public void ASubsectionIsAddedToItsParentAndNotToTheLevelAbove()
    {
        var parent = Section("parent");
        var form = Form(parent);

        var subsection = SketchFormOperations.AddSection(form, parent);

        Assert.Same(subsection, parent.Subsections.Single());
        Assert.Single(form.Members);
    }

    // ── Appending a form at the top level ─────────────────────────────────────

    [Fact]
    public void AFormOfSectionsAppendsToAnEmptyTimeline()
    {
        var form = Form();
        var added = SketchFormOperations.AppendForm(form, FormTemplateLibrary.Create("Ternary"));

        Assert.NotNull(added);
        Assert.Equal(3, added!.Count);
        Assert.Equal(3, form.Members.Count);
    }

    [Fact]
    public void TheSameFormMayBeAppendedMoreThanOnce()
    {
        // The standing multiple-forms rule of 2026-07-27.
        var form = Form();
        SketchFormOperations.AppendForm(form, FormTemplateLibrary.Create("Binary"));
        SketchFormOperations.AppendForm(form, FormTemplateLibrary.Create("Binary"));

        Assert.Equal(4, form.Members.Count);
    }

    [Fact]
    public void AFormOfDivisionsIsRefusedWhileLooseSectionsStandAtTheTopLevel()
    {
        var form = Form(Section());

        Assert.False(SketchFormOperations.CanAppendForm(form, DivisionForm()));
        Assert.Null(SketchFormOperations.AppendForm(form, DivisionForm()));
        Assert.Single(form.Members);
    }

    [Fact]
    public void AFormOfSectionsIsRefusedWhileDivisionsStandAtTheTopLevel()
    {
        var form = Form(Division());

        Assert.Null(SketchFormOperations.AppendForm(form, FormTemplateLibrary.Create("Rondo")));
        Assert.Single(form.Members);
    }

    // ── Putting a form into a division or a section (D75, D88, D89) ───────────

    [Fact]
    public void AnEmptyDivisionIsFilledWithAFormsSections()
    {
        var movement = Division("II");
        var form = Form(Division("I"), movement);

        var placed = SketchFormOperations.AddFormInto(movement, FormTemplateLibrary.Create("Ternary"));

        Assert.NotNull(placed);
        Assert.Equal(3, placed!.Count);
        Assert.Equal(3, movement.Sections.Count);
        // The top level did not grow: the sections went INSIDE.
        Assert.Equal(2, form.Members.Count);
    }

    [Fact]
    public void SonataIsBuiltOfSectionsAndGoesStraightIntoADivision()
    {
        // Ruling D90: "The sonata should no longer be divided into divisions,
        // but sections and subsections. This is what allows it to be added to a
        // division, since divisions can't be inside of divisions." Nothing is
        // converted on the way in — the form is already sections.
        var sonata = FormTemplateLibrary.Create("Sonata")!;
        Assert.DoesNotContain(sonata.Members, m => m is FormDivision);

        var movement = Division("II");
        Assert.True(SketchFormOperations.CanAddFormInto(movement, sonata));
        var placed = SketchFormOperations.AddFormInto(movement, sonata);

        Assert.NotNull(placed);
        Assert.Equal(
            new[] { "Introduction", "Exposition", "Development", "Recapitulation", "Coda" },
            movement.Sections.Select(s => s.Label));
        // Exposition and Recapitulation hold their four zones; the other three
        // hold nothing, which is not a claim that they have no inner parts —
        // those belong to the particular piece (his words, 2026-08-02).
        Assert.Equal(new[] { "P", "TR", "S", "C" }, movement.Sections[1].Subsections.Select(s => s.Label));
        Assert.Equal(new[] { "P′", "TR′", "S′", "C′" }, movement.Sections[3].Subsections.Select(s => s.Label));
        Assert.Empty(movement.Sections[0].Subsections);
        Assert.Empty(movement.Sections[2].Subsections);
        Assert.Empty(movement.Sections[4].Subsections);
    }

    [Fact]
    public void SonataKeepsTheProportionsItsDivisionsHad()
    {
        // The five take the weights their divisions were pinned to, so the
        // rewrite moved nothing on the timeline.
        var sonata = FormTemplateLibrary.Create("Sonata")!;
        var five = sonata.Members.Cast<FormSection>().ToList();

        Assert.Equal(new[] { 0.5, 3.1, 1.6, 2.9, 0.6 }, five.Select(s => s.RelativeWeight));
        // A parent's subsections are shares WITHIN it, so they do not add to it.
        Assert.Equal(3.1, five[1].RelativeWeight);
        Assert.Equal(3.1, five[1].Subsections.Sum(s => s.RelativeWeight), 6);
    }

    [Fact]
    public void AFormOfDivisionsGoesIntoADivisionAsSectionsHoldingSubsections()
    {
        // Ruling D88, now reachable only through a SAVED form built of
        // divisions: each is converted to a section holding its own sections as
        // subsections, so there is still no division inside a division (B5, D54).
        var movement = Division("II");

        Assert.True(SketchFormOperations.CanAddFormInto(movement, DivisionForm()));
        var placed = SketchFormOperations.AddFormInto(movement, DivisionForm());

        Assert.NotNull(placed);
        Assert.Equal(new[] { "I", "II" }, movement.Sections.Select(s => s.Label));
        Assert.Equal(new[] { "a", "b" }, movement.Sections[0].Subsections.Select(s => s.Label));
        Assert.Equal(3, movement.Sections.Sum(s => s.Subsections.Count));
    }

    [Fact]
    public void AConvertedDivisionKeepsItsOwnLengthClaim()
    {
        // A division's weight and a parent section's weight already mean the
        // same thing (D55, B5 amendment), so the conversion moves no proportion.
        var movement = Division("II");
        var source = DivisionForm();
        double firstWeight = source.Members.OfType<FormDivision>().First().EffectiveWeight;

        SketchFormOperations.AddFormInto(movement, source);

        Assert.Equal(firstWeight, movement.Sections[0].RelativeWeight);
    }

    [Fact]
    public void AFormJoinsTheSectionsADivisionAlreadyHolds()
    {
        // Ruling D89: "a form is a group of sections, and when dropped into a
        // division or section holding other sections, it just adds to them,
        // does not replace them."
        var held = Division("II", Section("kept"));

        Assert.True(SketchFormOperations.CanAddFormInto(held, FormTemplateLibrary.Create("Ternary")));
        var placed = SketchFormOperations.AddFormInto(held, FormTemplateLibrary.Create("Ternary"));

        Assert.NotNull(placed);
        Assert.Equal(4, held.Sections.Count);
        // What was there is untouched, and still FIRST — the form went after it.
        Assert.Equal("kept", held.Sections[0].Label);
        Assert.Equal(new[] { "A", "B", "A" }, held.Sections.Skip(1).Select(s => s.Label));
    }

    [Fact]
    public void AFormGoesIntoASectionAsItsSubsections()
    {
        // D89 names a section as a target beside a division.
        var section = Section("Verse");

        Assert.True(SketchFormOperations.CanAddFormInto(section, FormTemplateLibrary.Create("Binary")));
        var placed = SketchFormOperations.AddFormInto(section, FormTemplateLibrary.Create("Binary"));

        Assert.NotNull(placed);
        Assert.Equal(new[] { "A", "B" }, section.Subsections.Select(s => s.Label));
        // The section's own claim on its level did not move (B5 amendment).
        Assert.Equal(1.0, section.RelativeWeight);
    }

    [Fact]
    public void AFormIsRefusedWhenItWouldNestPastTheDepthLimit()
    {
        // MY CONSTRUCTION, not his: the depth limit is what keeps a sketch
        // saveable, so an operation must not build past it. The target is a
        // DIVISION so the depth rule is seen alone — a hand-built form has no
        // stock name, and D200 would refuse it a section on the name first.
        var movement = Division("deep");
        var deep = Form(Nest(FormSection.MaxNestingDepth));

        Assert.False(SketchFormOperations.CanAddFormInto(movement, deep));
        Assert.Null(SketchFormOperations.AddFormInto(movement, deep));
        Assert.Empty(movement.Sections);
        // One level shallower fits exactly, standing at the top level.
        Assert.True(SketchFormOperations.CanAddFormInto(
            movement, Form(Nest(FormSection.MaxNestingDepth - 1))));
    }

    // ── What a SECTION may be filled with (ruling D200) ───────────────────────

    [Fact]
    public void ASectionTakesOnlyTheFourStockFormsOfD200()
    {
        // His list, verbatim: "Binary, rounded binary, bar form, strophic.
        // These forms only should be available to drop into sections."
        var allowed = new[] { "Binary", "Rounded Binary", "Bar Form", "Strophic" };
        Assert.Equal(allowed, FormTemplateLibrary.SectionInteriorNames);

        foreach (string name in FormTemplateLibrary.Names)
        {
            var section = Section("Verse");
            bool may = SketchFormOperations.CanAddFormInto(
                section, FormTemplateLibrary.Create(name));
            Assert.Equal(allowed.Contains(name), may);
        }
    }

    [Fact]
    public void D200BindsSectionsAloneADivisionStillTakesAnyForm()
    {
        // D88 stands: "The Sonata can either be a complete work or a division
        // of a larger work."
        foreach (string name in FormTemplateLibrary.Names)
        {
            Assert.True(SketchFormOperations.CanAddFormInto(
                Division("II"), FormTemplateLibrary.Create(name)));
        }
    }

    [Fact]
    public void ASavedFormGoesIntoASectionWhateverItHolds()
    {
        // D200 first amendment, his order: "Somebody probably will want them
        // included, so include them." Only the stock forms off the four-name
        // list are refused a section; a saved form — which cannot take a stock
        // name, FormTemplateStore refuses it — always passes the name rule.
        var saved = Form(Section("a"), Section("b"));
        saved.Name = "My Saved Form";

        Assert.True(SketchFormOperations.CanAddFormInto(Section("Verse"), saved));
        Assert.True(SketchFormOperations.CanAddFormInto(Division("II"), saved));
    }

    /// <summary>A chain of sections nested <paramref name="levels"/> deep.</summary>
    private static FormSection Nest(int levels)
    {
        var top = Section("L1");
        var deepest = top;
        for (int level = 2; level <= levels; level++)
        {
            var next = Section("L" + level);
            deepest.Subsections.Add(next);
            deepest = next;
        }
        return top;
    }

    [Fact]
    public void ASectionGoesIntoASelectedMemberAtAnyDepth()
    {
        // D207: the hand-building buttons aim at the selected member, so the
        // operation takes ANY member as its container, not only what is open.
        var division = Division("II", Section("kept"));
        Assert.NotNull(SketchFormOperations.AddSection(Form(division), division));
        Assert.Equal(2, division.Sections.Count);

        var parent = Section("Verse");
        Assert.NotNull(SketchFormOperations.AddSection(Form(parent), parent, containerLevel: 1));
        Assert.Single(parent.Subsections);
    }

    [Fact]
    public void ASectionIsRefusedWhereItWouldNestPastTheDepthLimit()
    {
        // D207 moved the depth guard into the operation: a target standing at
        // the last level cannot take a child, and one level shallower can.
        var target = Section("deep");
        var form = Form(target);

        Assert.False(SketchFormOperations.CanAddSection(
            form, target, containerLevel: FormSection.MaxNestingDepth));
        Assert.Null(SketchFormOperations.AddSection(
            form, target, containerLevel: FormSection.MaxNestingDepth));
        Assert.True(SketchFormOperations.CanAddSection(
            form, target, containerLevel: FormSection.MaxNestingDepth - 1));
    }

    [Fact]
    public void AFourMovementWorkIsBuiltWithNoWindowAnywhere()
    {
        // What a system driving the sketch would do, start to finish: four
        // empty divisions at the top level, each filled with a form.
        var form = Form();
        foreach (string _ in new[] { "I", "II", "III", "IV" })
            Assert.NotNull(SketchFormOperations.AddDivision(form));

        // The first movement is in sonata form — which is exactly what D90
        // made possible by rebuilding Sonata out of sections.
        string[] movements = { "Sonata", "Ternary", "Rounded Binary", "Rondo" };
        for (int i = 0; i < movements.Length; i++)
        {
            var chosen = FormTemplateLibrary.Create(movements[i]);
            Assert.NotNull(SketchFormOperations.AddFormInto(form.Members[i], chosen));
        }

        Assert.Equal(4, form.Members.Count);
        Assert.All(form.Members, m => Assert.IsType<FormDivision>(m));
        // Movement I holds Sonata's five parts as sections, each with its own
        // sections below it; movement II holds Ternary's three flat.
        Assert.Equal(5, ((FormDivision)form.Members[0]).Sections.Count);
        Assert.Equal("Exposition", ((FormDivision)form.Members[0]).Sections[1].Label);
        Assert.Equal(3, ((FormDivision)form.Members[1]).Sections.Count);
    }

    [Fact]
    public void NothingHappensWithoutAForm()
    {
        Assert.Null(SketchFormOperations.AddDivision(null));
        Assert.Null(SketchFormOperations.AddSection(null, container: null));
        Assert.Null(SketchFormOperations.AppendForm(null, FormTemplateLibrary.Create("Binary")));
        Assert.Null(SketchFormOperations.AddFormInto(null, FormTemplateLibrary.Create("Binary")));
        Assert.Null(SketchFormOperations.AddFormInto(Division(), source: null));
    }
}
