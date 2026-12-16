using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// Realizes a <see cref="Ductus"/> skeleton into a sequence of elaborated notes,
    /// driven by the requested texture and the phrase-relative size budget.
    ///
    /// Implementations are registered per <see cref="ModalFunction"/> in
    /// <see cref="DuctusElaboratorRegistry"/>; the selector picks the appropriate elaborator
    /// based on the chosen ductus's function.
    ///
    /// Phase 1 implementations are identity stubs that emit one note per skeletal offset
    /// and ignore <see cref="TextureProfile.NotesPerEventHint"/>. They exist so the rest of
    /// the pipeline can be wired and tested before real neumatic logic lands.
    /// </summary>
    public interface IDuctusElaborator
    {
        ModalFunction TargetFunction { get; }

        IReadOnlyList<ElaboratedNote> Elaborate(
            Ductus ductus,
            TextureProfile texture,
            PhraseFractionBudget budget);

        IReadOnlyList<ElaboratedNote> Elaborate(
            Ductus ductus,
            TextureProfile texture,
            PhraseFractionBudget budget,
            DuctusElaborationSettings settings,
            System.Random rng)
            => Elaborate(ductus, texture, budget);
    }
}
