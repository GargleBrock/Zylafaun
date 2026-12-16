namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// Coarse texture classification used to drive elaboration density.
    /// Phase 1 placeholder: a richer profile (rest density, ornament density, accent
    /// behavior, etc.) is anticipated, but elaborators only need <see cref="NotesPerEventHint"/>
    /// for now.
    /// </summary>
    public enum TextureKind
    {
        /// <summary>Roughly one note per skeletal event (psalm tones, simple antiphons).</summary>
        Syllabic,

        /// <summary>A few notes per skeletal event (typical office antiphons, responsories).</summary>
        Neumatic,

        /// <summary>Many notes per skeletal event (graduals, alleluias, melismatic responsories).</summary>
        Melismatic,
    }

    /// <summary>
    /// Texture-driven inputs to neumatic elaboration. Phase 1 carries only the kind plus a
    /// notes-per-event hint; this is intentionally minimal so that the catalogue and
    /// elaborator surfaces can be exercised before the texture model is fleshed out.
    /// </summary>
    public sealed class TextureProfile
    {
        public TextureKind Kind { get; init; } = TextureKind.Syllabic;

        /// <summary>
        /// Suggested mean notes-per-skeletal-event. Elaborators may treat this as an average
        /// and apply local variation. Values per <see cref="Kind"/> default conventions:
        /// Syllabic ~1.0, Neumatic ~2.5, Melismatic ~6.0.
        /// </summary>
        public double NotesPerEventHint { get; init; } = 1.0;

        public static TextureProfile DefaultFor(TextureKind kind) => kind switch
        {
            TextureKind.Syllabic => new TextureProfile { Kind = TextureKind.Syllabic, NotesPerEventHint = 1.0 },
            TextureKind.Neumatic => new TextureProfile { Kind = TextureKind.Neumatic, NotesPerEventHint = 2.5 },
            TextureKind.Melismatic => new TextureProfile { Kind = TextureKind.Melismatic, NotesPerEventHint = 6.0 },
            _ => new TextureProfile(),
        };
    }
}
