using System.Linq;
using Xunit;
using Zylafaun.Views.Controls.StyleTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// The texture→style filter (user, 2026-07-07: styles that make no sense for
/// the placed textures gray — never removed). Mapping content is provisional;
/// these tests pin the MECHANISM: empty input filters nothing, a style stays
/// lit if ANY placed texture suits it, unknown keys are ignored.
/// </summary>
public class StyleTextureApplicabilityTests
{
    [Fact]
    public void Empty_timeline_disables_nothing()
    {
        Assert.Empty(StyleTextureApplicability.DisabledStyleLabels(System.Array.Empty<string>()));
    }

    [Fact]
    public void Unknown_keys_are_ignored()
    {
        Assert.Empty(StyleTextureApplicability.DisabledStyleLabels(new[] { "no-such-texture" }));
    }

    [Fact]
    public void Continuous_drone_is_the_drone_style_and_early_organum_only()
    {
        // User ruling 2026-07-09: an intact moving chant over a held tone below
        // is the enchiriadis OBLIQUE practice (Early organum). The sustained-
        // tenor repertories invert the roles (the held voice IS the chant), so
        // Aquitanian and Notre Dame are excluded outright. Ruling C211
        // (2026-12-28) gave the drone a style of its own, before organum.
        var disabled = StyleTextureApplicability.DisabledStyleLabels(new[] { "cf-drone" });

        Assert.Contains("Late Renaissance polyphony", disabled);
        Assert.Contains("Roman school", disabled);
        Assert.Contains("Plainchant", disabled);     // monophony: the agent adds voices
        Assert.Contains("Aquitanian polyphony", disabled);
        Assert.Contains("Notre Dame polyphony", disabled);
        Assert.DoesNotContain("Early organum", disabled);
        Assert.DoesNotContain("Drone (contended)", disabled);
    }

    [Fact]
    public void The_drone_style_suits_the_chant_over_a_drone_and_no_other_texture()
    {
        // Ruling C211: the style is the chant and its drone. A texture with an
        // organal voice as well, or with none but free voices, is not it.
        Assert.DoesNotContain("Drone (contended)", StyleTextureApplicability.DisabledStyleLabels(new[] { "cf-intermittent-drone" }));
        foreach (var key in new[] { "organum-a", "organum-a-drone", "organum-b-drone", "cf-upper-free" })
            Assert.Contains("Drone (contended)", StyleTextureApplicability.DisabledStyleLabels(new[] { key }));
    }

    [Fact]
    public void Every_drone_bearing_texture_suits_early_organum()
    {
        // User rulings 2026-07-09: an added voice holding beneath a MOVING
        // chant is the enchiriadis oblique practice; the sustained-tenor
        // repertories invert the roles. The intermittent drone — released,
        // retaken, re-pitched per occurrence to the C.F.'s mode — is the
        // tightest oblique match. The interleaved organum-drone textures
        // LAYER an independent drone beneath a continuously sounding
        // note-against-note pair (three parts, documented nowhere); Early
        // organum is the nearest relative, and the under-drone component
        // excludes the sustained-tenor styles by the role principle anyway.
        foreach (var key in new[]
            { "cf-intermittent-drone", "organum-a-drone", "organum-b-drone" })
        {
            var disabled = StyleTextureApplicability.DisabledStyleLabels(new[] { key });

            Assert.DoesNotContain("Early organum", disabled);
            Assert.Contains("Aquitanian polyphony", disabled);
            Assert.Contains("Notre Dame polyphony", disabled);
        }
    }

    [Fact]
    public void A_style_stays_lit_when_any_placed_texture_suits_it()
    {
        // Drone alone grays Late Renaissance polyphony; adding an upper-free-voices
        // texture relights it (union across placed textures).
        var disabled = StyleTextureApplicability.DisabledStyleLabels(
            new[] { "cf-drone", "cf-upper-free" });

        Assert.DoesNotContain("Late Renaissance polyphony", disabled);
        Assert.Contains("Plainchant", disabled); // still suits no texture
    }

    [Fact]
    public void Disabled_labels_all_exist_in_the_catalog()
    {
        var disabled = StyleTextureApplicability.DisabledStyleLabels(new[] { "organum-a" });
        var catalog = DiatonicModalityStyleCatalog.All.Select(s => s.Label).ToHashSet();
        Assert.All(disabled, label => Assert.Contains(label, catalog));
    }
}
