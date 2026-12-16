namespace Zylafaun.Models
{
    /// <summary>
    /// Semantic MarkerLane color token (mapping A, the engraved-symbol test). The model stays free of WPF
    /// types — the view maps these tokens to actual brushes: score-visible → bright green, meta → sky blue.
    /// </summary>
    public enum ScoreColor
    {
        /// <summary>Context marks engraved in the score: clef, key signature, time signature and the rest. Yellow is the edit span's alone (D550 first amendment).</summary>
        ScoreGreen,

        /// <summary>Meta marks — information about the composition a performer never sees.</summary>
        MetaSkyBlue
    }

    /// <summary>
    /// The reading role a ChronLine plays — which mode consumes it. The load-bearing <c>role</c> DataTag
    /// (<see cref="DataTagKeys.Role"/>). Implemented by the shared singletons on <see cref="ReadingRole"/>.
    /// </summary>
    public interface IReadingRole
    {
        /// <summary>Stable name: "notation" | "structurally-expressive" | "meta".</summary>
        string Name { get; }

        /// <summary>True if composition mode reads this (notation); false for structurally-expressive / meta.</summary>
        bool ReadInCompositionMode { get; }
    }

    /// <summary>
    /// Shared, stateless reading-role singletons. <see cref="StructurallyExpressive"/> replaces the old
    /// "Performance" domain: these are not divorced from the composition's structure — tempo/hairpin/pedal
    /// are root-structural, slur is phrase-structural, and even pedal is structural because sustain converts
    /// a melodic reading into a harmonic one.
    /// </summary>
    public sealed class ReadingRole : IReadingRole
    {
        /// <summary>Changes the notated/sounding reading; read in composition mode. Meter, key, clef, tuplet, 8va.</summary>
        public static readonly ReadingRole Notation = new("notation", readInCompositionMode: true);

        /// <summary>Shapes performed rendering / structural expression; read in performance mode. Tempo, slur, hairpin, pedal.</summary>
        public static readonly ReadingRole StructurallyExpressive = new("structurally-expressive", readInCompositionMode: false);

        /// <summary>Read by neither mode — information about the composition. Structural / analytical / imported marks.</summary>
        public static readonly ReadingRole Meta = new("meta", readInCompositionMode: false);

        public string Name { get; }
        public bool ReadInCompositionMode { get; }

        private ReadingRole(string name, bool readInCompositionMode)
        {
            Name = name;
            ReadInCompositionMode = readInCompositionMode;
        }

        public override string ToString() => Name;
    }

    /// <summary>
    /// Whether a ChronLine appears in the printed score, plus its MarkerLane color. The load-bearing
    /// <c>score-visibility</c> DataTag (<see cref="DataTagKeys.ScoreVisibility"/>). Mapping (A), the
    /// engraved-symbol test: "would a musician see this mark in printed notation?" Implemented by the
    /// shared singletons on <see cref="ScoreVisibility"/>.
    /// </summary>
    public interface IScoreVisibility
    {
        /// <summary>True if engraved in the score (→ bright green); false if meta / system info (→ sky blue).</summary>
        bool IsScoreVisible { get; }

        /// <summary>The MarkerLane color token.</summary>
        ScoreColor Color { get; }
    }

    /// <summary>Shared, stateless score-visibility singletons.</summary>
    public sealed class ScoreVisibility : IScoreVisibility
    {
        /// <summary>Standard engraved notation → bright green. Every marker kind the keypad and the dialogs set is this.</summary>
        public static readonly ScoreVisibility ScoreVisible = new(isScoreVisible: true, ScoreColor.ScoreGreen);

        /// <summary>System / structural / analytical info → sky blue: section starts (D551) and other information about the piece.</summary>
        public static readonly ScoreVisibility Meta = new(isScoreVisible: false, ScoreColor.MetaSkyBlue);

        public bool IsScoreVisible { get; }
        public ScoreColor Color { get; }

        private ScoreVisibility(bool isScoreVisible, ScoreColor color)
        {
            IsScoreVisible = isScoreVisible;
            Color = color;
        }
    }
}
