namespace Zylafaun.Services
{
    /// <summary>
    /// The definition of the <b>Musica Semina</b> top-level asset folder: which
    /// sub-folders it has, the order they stand in, and how many assets each may hold.
    ///
    /// It differs from every other top-level asset folder in three ways, all of them
    /// the user's ruling of 2026-08-04:
    /// <list type="number">
    /// <item>It holds ONLY sub-folders. An asset cannot sit directly under it, so it
    /// has no unfiled lane.</item>
    /// <item>Its sub-folders are FIXED and ORDERED — Motifs, Rows, Idée Fixe,
    /// Leitmotifs — not user-created, not renamable, not removable, and not sorted
    /// alphabetically as other categories' folders are.</item>
    /// <item><b>Idée Fixe is capacity-limited.</b> Its eventual maximum is 3, but
    /// more than one idée fixe in a composition requires a DEFINED RELATIONSHIP
    /// between them, and the heuristics for those relationships are neither designed
    /// nor built. Until they are, the folder holds ONE asset.</item>
    /// </list>
    ///
    /// The rules live here rather than in the Asset Explorer so that any caller can
    /// apply them — the explorer's drag-and-drop is one caller, not the authority
    /// (ruling D78).
    /// </summary>
    public static class SententiaeMusicae
    {
        /// <summary>
        /// The key the <see cref="AssetFolderRegistry"/> files this category under.
        /// Every category is keyed by its <c>AssetCategory</c> MEMBER NAME, so this
        /// string must stay equal to <c>AssetCategory.SententiaeMusicae.ToString()</c>.
        /// </summary>
        public const string CategoryKey = "SententiaeMusicae";

        /// <summary>The folder's name as it reads on screen — with its space and its accent.</summary>
        public const string DisplayName = "Musica Semina";

        public const string Motifs = "Motifs";
        public const string Rows = "Rows";
        public const string IdeeFixe = "Idée Fixe";
        public const string Leitmotifs = "Leitmotifs";

        /// <summary>
        /// The four sub-folders, IN THE ORDER THEY ARE SHOWN. This order is the
        /// user's and is not alphabetical — do not sort it.
        /// </summary>
        public static readonly IReadOnlyList<string> Subfolders = new[]
        {
            Motifs, Rows, IdeeFixe, Leitmotifs,
        };

        /// <summary>
        /// How many assets Idée Fixe will hold once the relationship heuristics
        /// exist. NOT the limit in force — see <see cref="IdeeFixeCapacity"/>.
        /// </summary>
        public const int IdeeFixeCapacityWhenRelationshipsAreDefined = 3;

        /// <summary>
        /// How many assets Idée Fixe holds TODAY. One, because a second idée fixe
        /// would need a defined relationship to the first and nothing defines one
        /// yet. Raise this to <see cref="IdeeFixeCapacityWhenRelationshipsAreDefined"/>
        /// in the same commit that builds those heuristics, and not before.
        /// </summary>
        public const int IdeeFixeCapacity = 1;

        /// <summary>True if <paramref name="folder"/> is one of the four.</summary>
        public static bool IsSubfolder(string? folder) =>
            folder != null && Subfolders.Any(f => string.Equals(f, folder, StringComparison.CurrentCultureIgnoreCase));

        /// <summary>
        /// How many assets the named sub-folder may hold. Only Idée Fixe is limited;
        /// the other three are unbounded, which <see cref="int.MaxValue"/> says.
        /// </summary>
        public static int CapacityOf(string folder) =>
            string.Equals(folder, IdeeFixe, StringComparison.CurrentCultureIgnoreCase)
                ? IdeeFixeCapacity
                : int.MaxValue;

        /// <summary>
        /// Whether one more asset may go into <paramref name="folder"/>, given how
        /// many are in it already. <paramref name="refusal"/> carries the reason to
        /// show the user when the answer is false, and is empty when it is true.
        /// </summary>
        public static bool CanAcceptOneMore(string folder, int assetsAlreadyThere, out string refusal)
        {
            int capacity = CapacityOf(folder);
            if (assetsAlreadyThere < capacity)
            {
                refusal = string.Empty;
                return true;
            }

            refusal = string.Equals(folder, IdeeFixe, StringComparison.CurrentCultureIgnoreCase)
                ? $"{IdeeFixe} holds one asset. More than one idée fixe needs a defined " +
                  "relationship between them, and those relationships are not yet worked out. " +
                  $"When they are, this folder will hold {IdeeFixeCapacityWhenRelationshipsAreDefined}."
                : $"{folder} is full.";
            return false;
        }
    }
}
