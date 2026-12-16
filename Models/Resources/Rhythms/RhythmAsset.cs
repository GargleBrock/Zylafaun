using System.Collections.Immutable;
using Zylafaun.Services.Generators.Periodicity;

namespace Zylafaun.Models.Resources.Rhythms
{
    /// <summary>
    /// A single attack in a rhythm grid: 0-based position index into the strip's
    /// lattice, plus its accent level (1–8; level 0 positions carry no onset and
    /// are not stored). <paramref name="DurationPositions"/> is the WRITTEN duration
    /// in lattice positions when the attack was entered notationally (percussion-line
    /// input); null means "no written duration" — the attack lasts until the next
    /// attack (accent-bar input). A written duration shorter than the gap to the next
    /// attack leaves the remainder as rest.
    /// </summary>
    public sealed record RhythmOnset(int Index, int Level, int? DurationPositions = null);

    /// <summary>
    /// A pitch-less percussion note derived from a rhythm grid: absolute start and
    /// duration in chronons plus the 0–8 accent level. Duration runs to the next
    /// attack (the last note fills to the end of the strip).
    /// </summary>
    public sealed record RhythmNote(ulong StartChronons, ulong DurationChronons, int AccentLevel);

    /// <summary>
    /// A hand-authored rhythm asset — a percussion channel in the abstract: attacks
    /// with accent levels on a per-measure lattice, spanning <see cref="BarCount"/>
    /// bars of <see cref="Signature"/>. No generator, no recipe, no seed; the grid
    /// itself is the definition (like <see cref="ZyMeter"/>, unlike MelodyAsset).
    /// <para>The grid is the editing form (Rhythm Studio accent bars); consumers
    /// that need notes use <see cref="EnumerateNotes"/>, which flattens the grid to
    /// chronon-timed pitch-less events — the same shape asset adapters feed to
    /// engines/agents.</para>
    /// </summary>
    public sealed record RhythmAsset : IEditableAsset
    {
        /// <summary>Identity/name key in the rhythm asset registry.</summary>
        public required string ResourceNameId { get; init; }

        public TimeSignature Signature { get; init; }

        /// <summary>Id of the meter asset the grid was seeded from, if it still exists.</summary>
        public string? MeterId { get; init; }

        public string? MeterLabel { get; init; }

        /// <summary>Number of measures the rhythm covers (≥ 1).</summary>
        public int BarCount { get; init; } = 1;

        /// <summary>Lattice positions per measure (the resolution of the accent grid).</summary>
        public int GridResolution { get; init; }

        /// <summary>
        /// How far into the first measure the rhythm's cycle begins, in lattice
        /// positions (D276 second amendment). Zero — the default, and every asset
        /// from before the field — means the rhythm begins on the downbeat. Greater
        /// than zero means the rhythm is cyclically anacrustic: a rest of this
        /// length opens the written measure, the first attack sits exactly at this
        /// index, and the final note ties over INTO the next cycle by this same
        /// length — the tied-over ending is what fills the opening-rest slot when
        /// the pattern repeats (the Charleston stores 1). It is deliberately NOT
        /// "there is a gap at the start of the grid": a rhythm whose grid opens
        /// silent but whose last stroke is short (Son Clave 2-3) stores zero, its
        /// opening silence being an ordinary rest.
        /// <para><see cref="EnumerateNotes"/> still ends the final note at the strip
        /// end — how the tie-over SOUNDS (a longer last note, or a sustain across
        /// the loop point) is not ruled yet.</para>
        /// </summary>
        public int UpbeatPositions { get; init; }

        /// <summary>The attacks, ordered by <see cref="RhythmOnset.Index"/>.</summary>
        public ImmutableArray<RhythmOnset> Onsets { get; init; } = ImmutableArray<RhythmOnset>.Empty;

        /// <summary>
        /// The generation recipe, when this rhythm was generated rather than entered
        /// by hand (D198 point 4): the clock sets, transform pipeline, constraints
        /// and stored seed that produced the grid, kept so the rhythm can be
        /// regenerated and edited at the recipe level. Null for hand-authored
        /// rhythms. The grid stays the asset's definition either way — consumers
        /// read the grid, never the recipe.
        /// </summary>
        public RhythmRecipe? Recipe { get; init; }

        /// <summary>
        /// The template recipe, when this rhythm was realized from a rhythm template
        /// (D242, 2026-08-25): the template's name, the slider parameters and the
        /// stored seed that produced the realization, kept so it can later be
        /// re-realized. Null otherwise — an asset carries a generator Recipe or a
        /// TemplateRecipe or neither, never both. The grid stays the asset's
        /// definition either way — consumers read the grid, never a recipe.
        /// </summary>
        public RhythmTemplateRecipe? TemplateRecipe { get; init; }

        /// <summary>
        /// Provenance, the ONLY distinction the D198 amendment draws among cells: true
        /// for a cell compiled with the system (shipped in
        /// <c>SystemRhythmCells</c>), false for anything the user created. There is no
        /// separate structural kind for cells — a cell is a rhythm asset like any
        /// other. Saving over a system cell's name in the studio produces the user's
        /// own asset, so the flag falls away with the replacement.
        /// </summary>
        public bool IsSystemRhythm { get; init; }

        public DateTime? CreatedUtc { get; init; }

        /// <inheritdoc />
        public string EditorKey => "Rhythm";

        /// <summary>Chronon length of one measure of <see cref="Signature"/>.</summary>
        public ulong MeasureChronons =>
            (ulong)Signature.BeatsPerMeasure * (ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)Signature.BeatUnit);

        /// <summary>Chronon length of the whole strip.</summary>
        public ulong TotalChronons => MeasureChronons * (ulong)Math.Max(1, BarCount);

        /// <summary>Chronon length of one lattice position.</summary>
        public ulong GridPositionChronons =>
            GridResolution > 0 ? MeasureChronons / (ulong)GridResolution : 0;

        /// <summary>Total lattice positions across the strip.</summary>
        public int TotalPositions => Math.Max(1, BarCount) * Math.Max(0, GridResolution);

        /// <summary>
        /// Expands the sparse onset list back to the full level grid the editor
        /// works on: one 0–8 level per lattice position across all bars.
        /// </summary>
        public int[] ToLevelGrid()
        {
            var grid = new int[TotalPositions];
            foreach (var onset in Onsets)
            {
                if (onset.Index >= 0 && onset.Index < grid.Length)
                    grid[onset.Index] = Math.Clamp(onset.Level, 0, 8);
            }
            return grid;
        }

        /// <summary>
        /// Expands the onsets' written durations back to a per-position array (null
        /// where there is no attack or no written duration) — the editor's form.
        /// </summary>
        public int?[] ToDurationGrid()
        {
            var grid = new int?[TotalPositions];
            foreach (var onset in Onsets)
            {
                if (onset.Index >= 0 && onset.Index < grid.Length)
                    grid[onset.Index] = onset.DurationPositions;
            }
            return grid;
        }

        /// <summary>
        /// Flattens the grid to pitch-less percussion notes. An attack with a written
        /// duration keeps it (clamped to the gap to the next attack / strip end; the
        /// remainder of the gap is rest — no note is emitted for it). An attack
        /// without a written duration lasts the whole gap; the final one fills to the
        /// end of the strip.
        /// </summary>
        public IEnumerable<RhythmNote> EnumerateNotes()
        {
            ulong positionChronons = GridPositionChronons;
            if (positionChronons == 0)
                yield break;

            var ordered = Onsets
                .Where(o => o.Level > 0 && o.Index >= 0 && o.Index < TotalPositions)
                .OrderBy(o => o.Index)
                .ToList();

            for (int i = 0; i < ordered.Count; i++)
            {
                ulong start = (ulong)ordered[i].Index * positionChronons;
                ulong gapEnd = i + 1 < ordered.Count
                    ? (ulong)ordered[i + 1].Index * positionChronons
                    : TotalChronons;

                ulong end = gapEnd;
                if (ordered[i].DurationPositions is int written && written > 0)
                {
                    ulong writtenEnd = start + (ulong)written * positionChronons;
                    end = Math.Min(writtenEnd, gapEnd);
                }

                yield return new RhythmNote(start, end - start, Math.Clamp(ordered[i].Level, 0, 8));
            }
        }

        /// <summary>
        /// Builds an asset from the editor's full level grid, keeping only the
        /// level>0 positions as onsets. <paramref name="durations"/>, when supplied,
        /// carries the written duration (in positions) per grid index for attacks
        /// entered notationally; null entries mean "to next attack".
        /// </summary>
        public static RhythmAsset FromLevelGrid(
            string resourceNameId,
            TimeSignature signature,
            int barCount,
            int gridResolution,
            int[] levels,
            string? meterId = null,
            string? meterLabel = null,
            DateTime? createdUtc = null,
            int?[]? durations = null,
            int upbeatPositions = 0)
        {
            if (string.IsNullOrWhiteSpace(resourceNameId))
                throw new ArgumentException("Rhythm name must be non-empty.", nameof(resourceNameId));
            if (barCount < 1)
                throw new ArgumentOutOfRangeException(nameof(barCount));
            if (gridResolution < 1)
                throw new ArgumentOutOfRangeException(nameof(gridResolution));
            if (upbeatPositions < 0 || upbeatPositions >= gridResolution)
                throw new ArgumentOutOfRangeException(nameof(upbeatPositions),
                    "The upbeat must be shorter than one measure.");
            ArgumentNullException.ThrowIfNull(levels);

            var onsets = ImmutableArray.CreateBuilder<RhythmOnset>();
            int total = barCount * gridResolution;
            for (int i = 0; i < levels.Length && i < total; i++)
            {
                int level = Math.Clamp(levels[i], 0, 8);
                if (level > 0)
                {
                    int? written = durations != null && i < durations.Length ? durations[i] : null;
                    onsets.Add(new RhythmOnset(i, level, written is > 0 ? written : null));
                }
            }

            // The validation rule of D276's second amendment: the encoded upbeat and
            // the grid must agree — the first attack sits exactly where the opening
            // rest ends, or the two are telling different stories.
            if (upbeatPositions > 0 && (onsets.Count == 0 || onsets[0].Index != upbeatPositions))
                throw new ArgumentException(
                    "A rhythm beginning on the upbeat must place its first attack exactly at " +
                    $"position {upbeatPositions}, where the opening rest ends.",
                    nameof(upbeatPositions));

            return new RhythmAsset
            {
                ResourceNameId = resourceNameId.Trim(),
                Signature = signature,
                MeterId = meterId,
                MeterLabel = meterLabel,
                BarCount = barCount,
                GridResolution = gridResolution,
                UpbeatPositions = upbeatPositions,
                Onsets = onsets.ToImmutable(),
                CreatedUtc = createdUtc
            };
        }
    }
}
