using System.Diagnostics;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.ViewModels.ChantStudio;

/// <summary>
/// A timeline node representing a melodic word — the smallest structural unit in the
/// compositional hierarchy. A word is a cohesive melodic gesture that functions as a
/// building block within a phrase.
///
/// Style-agnostic: <see cref="WordNode"/> is used by all composition styles (Modal chant,
/// twelve-tone, Romantic, etc.). The <see cref="MelodicSegmentKind"/> enum defines the
/// vocabulary of melodic functions a word can serve; its interpretation varies by style.
///
/// In Modal chant these correspond to historically-grounded sub-phrase segments
/// (Initium, Tuba, Mediatio, Differentia, etc.). In other styles the same structural
/// concept applies — a word is the atomic melodic unit that combines with peers to
/// form a phrase arch.
/// </summary>
public sealed class WordNode : ChantTimelineNode
{
    private MelodicSegmentKind _melodicSegment;

    private ChantSchematic? _lastSchematic;

    private ChantSchematic? _realizedSchematic;

    private bool _isSurfaceStale;

    /// <summary>
    /// Transient (non-persisted) flag set by the hybrid Word-Edit propagation layer
    /// when this word's <see cref="LastSchematic"/> has been edited but the piano-roll
    /// surface span owned by this word could not be auto-updated in place — either
    /// because the span contains user-authored notes (refusing to silently overwrite
    /// manual edits) or because the new schematic changes the note count (a structural
    /// change that requires a full chant-studio re-emission).
    ///
    /// <para>UI surfaces (Navigator badge, piano-roll amber overlay, status bar count)
    /// observe this flag through <c>WordStalenessTracker</c>. Cleared on a successful
    /// regenerate. Intentionally in-memory only: reload regenerates surface from
    /// schematic so staleness is meaningless across sessions.</para>
    /// </summary>
    public bool IsSurfaceStale
    {
        get => _isSurfaceStale;
        set
        {
            if (_isSurfaceStale == value) return;
            _isSurfaceStale = value;
            OnPropertyChanged(nameof(IsSurfaceStale));
        }
    }

    /// <summary>
    /// Cached schematic from the last Generate operation in the word editor.
    /// Preserves the generated pitch list across dialog open/close cycles so the
    /// stochastic generator is not re-invoked unless the user explicitly clicks Generate.
    ///
    /// Setting this property re-stamps the schematic with this word's
    /// <see cref="DeepStructureNode.Id"/> and <see cref="ChantTimelineNode.PhraseComponent"/>
    /// so the surface events emitted from it carry an upward link back to
    /// this word — preserving the deep-structure tree's bidirectional
    /// searchability without requiring callers to know to set those fields.
    /// </summary>
    public ChantSchematic? LastSchematic
    {
        get => _lastSchematic;
        set
        {
            _lastSchematic = value is null
                ? null
                : value with
                {
                    SourceWordId = Id.ToString("N"),
                    PhraseComponent = PhraseComponent,
                };

            // ISS-066: capture the REALIZED (surface-emitted) schematic unless this
            // write is part of a draft re-projection. The eager draft rebuild mutates
            // LastSchematic without re-emitting the piano-roll surface, so excluding it
            // keeps RealizedSchematic equal to whatever the roll was last emitted from
            // (a real Generate/Save, an asset load, or a hand-edit — all of which write
            // LastSchematic outside any draft scope). The Word Editor reads
            // RealizedSchematic so its pitch list and highlight cannot drift from the roll.
            if (!Zylafaun.Services.ChantStudio.ChantDraftScope.IsActive)
                _realizedSchematic = _lastSchematic;
        }
    }

    /// <summary>
    /// The schematic the piano-roll surface was ACTUALLY emitted from for this word —
    /// the read-only "realization artifact" (ISS-066). Unlike <see cref="LastSchematic"/>,
    /// which the eager draft rebuild freely re-projects (and which therefore drifts away
    /// from the frozen surface), this is captured by the <see cref="LastSchematic"/>
    /// setter only when no <see cref="Zylafaun.Services.ChantStudio.ChantDraftScope"/> is
    /// active — i.e. only on a real emission, an asset load, or a hand-edit, never on a
    /// draft re-projection. The Word Editor reads THIS so its pitch list and highlight
    /// cannot diverge from what plays; it falls back to <see cref="LastSchematic"/> only
    /// when the word has never been realized on the surface (<c>null</c>).
    /// </summary>
    public ChantSchematic? RealizedSchematic => _realizedSchematic;

    /// <summary>
    /// The melodic function this word serves within its parent phrase.
    /// The meaning is style-dependent but the structural role (atomic melodic unit) is universal.
    ///
    /// <para>Setting this property also re-derives <see cref="ChantTimelineNode.PhraseComponent"/>
    /// from the new segment via <see cref="MelodicSegmentToPhraseComponent.Map"/>, so the
    /// schematic / provenance pipeline downstream (see <see cref="LastSchematic"/>) carries an
    /// honest phrase role instead of the legacy <see cref="PhraseComponentKind.Intonation"/>
    /// default.</para>
    /// </summary>
    public MelodicSegmentKind MelodicSegment
    {
        get => _melodicSegment;
        set
        {
            if (_melodicSegment != value)
            {
                _melodicSegment = value;
                PhraseComponent = MelodicSegmentToPhraseComponent.Map(value);
                OnPropertyChanged(nameof(MelodicSegment));
                OnPropertyChanged(nameof(Label));
                OnPropertyChanged(nameof(Letter));
            }
        }
    }

    /// <inheritdoc />
    public override string Label => _melodicSegment.GetDisplayName();

    /// <inheritdoc />
    public override string Letter => _melodicSegment.GetAbbreviation();

    /// <inheritdoc />
    public override bool IsCauda => _melodicSegment == MelodicSegmentKind.Cauda
        || PhraseComponent == PhraseComponentKind.Cauda;

    /// <summary>
    /// Creates a new word node representing the specified melodic segment. The
    /// node's <see cref="ChantTimelineNode.PhraseComponent"/> is derived from the
    /// segment via <see cref="MelodicSegmentToPhraseComponent.Map"/> so the
    /// schematic / provenance pipeline downstream stamps an honest phrase role
    /// instead of the legacy <see cref="PhraseComponentKind.Intonation"/>
    /// default.
    /// </summary>
    /// <param name="segment">The melodic segment kind.</param>
    /// <param name="duration">Relative duration of the node.</param>
    public WordNode(MelodicSegmentKind segment, double duration = 1.0)
        : base(MelodicSegmentToPhraseComponent.Map(segment), duration)
    {
        _melodicSegment = segment;
    }
}
