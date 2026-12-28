using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Views.Controls.StyleTimeline;

/// <summary>
/// Which Diatonic Modality styles make sense for which textures (user, 2026-07-07:
/// filter styles by the texture — never delete, just gray). A style stays lit when
/// it suits AT LEAST ONE texture placed on the timeline; with nothing placed, no
/// filter applies.
///
/// ── Mapping content (corrected pass, 2026-07-07; drone rulings 2026-07-09) ──
/// - The chant over a drone and nothing else (cf-drone, cf-intermittent-drone) → the
///   style Drone (contended), whose own texture it is (ruling C211, 2026-12-28), and
///   Early organum, as before.
/// - EVERY drone-bearing texture → Early organum ONLY (until C211). The governing principle
///   (user ruling, 2026-07-09): an added voice holding a tone beneath an intact
///   MOVING chant is the enchiriadis oblique practice — the vox organalis holds
///   below while the chant moves, converging at the cadence. The sustained-
///   tenor repertories (Aquitanian, Notre Dame) INVERT the roles — there the
///   held voice IS the chant and the added voice is the florid one — so no
///   under-drone component can be theirs.
///   · CONTINUOUS drone: one held tone throughout (tacitly one mode); the
///     looser analogy to the oblique practice, but its nearest relative.
///   · INTERMITTENT drone: released at each cadence, retaken with the next
///     phrase, each occurrence re-pitched to the C.F.'s mode at that point
///     (user, 2026-07-09) — exactly the oblique practice's phrase-by-phrase
///     boundary tone, the TIGHTEST match of all.
///   · Organum A/B interleaved with drone: SIMULTANEOUS LAYERING (user
///     confirmation, 2026-07-09) — the note-against-note organum pair sounds
///     continuously while an independent drone enters and leaves BENEATH it.
///     Three sounding parts documented nowhere: speculative in every era
///     (user: perhaps playground rather than historical at all). Early
///     organum is the nearest relative — both ingredients (the note-against-
///     note pair; a held tone under a moving voice) are enchiriadis elements,
///     never attested together — and the under-drone component excludes the
///     sustained-tenor styles by the role principle regardless.
/// - Organum A/B (pure note-against-note organum) → the enchiriadis-to-
///   Micrologus era, plus Aquitanian note-against-note discant.
/// - C.F. with UPPER free voices → the whole cantus-firmus tradition, from
///   Aquitanian versus and Notre Dame discant through the stile antico.
/// - C.F. with LOWER (or both-sides) free voices → chant-on-top / voices-under
///   practice: faburden/fauxbourdon onward (contenance angloise, Burgundian,
///   and the full Renaissance line). NOT Ars nova — the 14th-c. motet puts its
///   free voices ABOVE the tenor.
/// - Free voices alone (no C.F.) → newly-composed polyphony: the Aquitanian
///   versus and the conductus (Notre Dame, Ars antiqua), then cantilena-style
///   song and the free/imitative tradition from Ars nova onward.
/// - Plainchant is monophony — the agent always adds voices, so it grays for
///   every texture (it remains on the wheel as historical context).
/// </summary>
public static class StyleTextureApplicability
{
    private static readonly string[] NoteAgainstNoteOrganum =
        { "Early organum", "Aquitanian polyphony" };

    private static readonly string[] EarlyOrganumOnly =
        { "Early organum" };

    private const string Drone = "Drone (contended)";

    private static readonly string[] ChantOverADrone =
        { Drone, "Early organum" };

    private static readonly string[] CfUpperTradition =
    {
        "Aquitanian polyphony", "Notre Dame polyphony", "Ars antiqua", "Ars nova",
        "Trecento polyphony", "Ars subtilior", "Contenance angloise",
        "Burgundian (Du Fay)", "Franco-Flemish polyphony", "Ockeghem", "Josquin",
        "Gombert–Willaert", "Late Renaissance polyphony", "English Tudor polyphony",
        "Venetian school", "Roman school", "Stile antico",
    };

    private static readonly string[] CfLowerTradition =
    {
        "Contenance angloise", "Burgundian (Du Fay)",
        "Franco-Flemish polyphony", "Ockeghem", "Josquin", "Gombert–Willaert",
        "Late Renaissance polyphony", "English Tudor polyphony", "Venetian school",
        "Roman school", "Stile antico",
    };

    private static readonly string[] FreeComposition =
    {
        "Aquitanian polyphony", "Notre Dame polyphony", "Ars antiqua",
        "Ars nova", "Trecento polyphony", "Ars subtilior", "Contenance angloise",
        "Burgundian (Du Fay)", "Franco-Flemish polyphony", "Ockeghem", "Josquin",
        "Gombert–Willaert", "Late Renaissance polyphony", "English Tudor polyphony",
        "Venetian school", "Roman school", "Stile antico",
    };

    private static readonly IReadOnlyDictionary<string, string[]> ByTextureKey =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["cf-drone"] = ChantOverADrone,
            ["cf-intermittent-drone"] = ChantOverADrone,
            ["organum-a"] = NoteAgainstNoteOrganum,
            ["organum-b"] = NoteAgainstNoteOrganum,
            ["organum-a-drone"] = EarlyOrganumOnly,
            ["organum-b-drone"] = EarlyOrganumOnly,
            ["cf-upper-free"] = CfUpperTradition,
            ["cf-lower-free"] = CfLowerTradition,
            ["cf-free-above-below"] = CfLowerTradition,
            ["free-voices"] = FreeComposition,
        };

    /// <summary>
    /// The style labels that SUIT a single texture — its own lit set. Unknown or
    /// null key → empty. Used to scrub the wheel to a clicked texture's own era
    /// (user, 2026-07-09): clicking a placed texture reveals its period the way
    /// Cantus-Firmus-over-Drone reveals Early organum.
    /// </summary>
    public static IReadOnlyList<string> ApplicableStyleLabels(string? textureKey)
        => textureKey != null && ByTextureKey.TryGetValue(textureKey, out var labels)
            ? labels
            : Array.Empty<string>();

    /// <summary>The style whose own texture this is, or null: the chant over a drone and nothing
    /// else is the style Drone's (ruling C211).</summary>
    public static string? OwnStyleLabel(string? textureKey) =>
        textureKey is "cf-drone" or "cf-intermittent-drone" ? Drone : null;

    /// <summary>
    /// The style labels to GRAY for the given placed textures: every catalog
    /// style that suits none of them. Empty/unknown input → nothing grays.
    /// </summary>
    public static ISet<string> DisabledStyleLabels(IEnumerable<string> textureKeys)
    {
        var known = textureKeys
            .Where(k => k != null && ByTextureKey.ContainsKey(k))
            .Select(k => ByTextureKey[k])
            .ToList();
        if (known.Count == 0) return new HashSet<string>(StringComparer.Ordinal);

        var lit = new HashSet<string>(known.SelectMany(s => s), StringComparer.Ordinal);
        return DiatonicModalityStyleCatalog.All
            .Select(s => s.Label)
            .Where(label => !lit.Contains(label))
            .ToHashSet(StringComparer.Ordinal);
    }
}
