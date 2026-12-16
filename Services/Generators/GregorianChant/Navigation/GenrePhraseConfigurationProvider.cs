using System.Collections.Frozen;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;

namespace Zylafaun.Services.Generators.GregorianChant.Navigation;

/// <summary>
/// Provides genre-specific phrase configurations for the palette system.
/// Manages the registry of default sequences per genre.
/// </summary>
/// <remarks>
/// This service provides configurations that use the unified PhraseTypeKind enum.
/// Each genre has its own applicable phrase types, queried from PhraseTypeRegistry.
/// </remarks>
public sealed class GenrePhraseConfigurationProvider
{
    private readonly Dictionary<ChantLevelKind, GenrePhraseConfiguration> _configurations = [];
    private FrozenDictionary<ChantLevelKind, GenrePhraseConfiguration>? _frozen;

    /// <summary>
    /// Gets the singleton instance of the provider.
    /// </summary>
    public static GenrePhraseConfigurationProvider Instance { get; } = new();

    private GenrePhraseConfigurationProvider()
    {
        InitializeConfigurations();
    }

    /// <summary>
    /// Registers a genre-specific configuration.
    /// </summary>
    /// <param name="configuration">The configuration to register.</param>
    public void RegisterConfiguration(GenrePhraseConfiguration configuration)
    {
        _configurations[configuration.Genre] = configuration;
        _frozen = null; // Invalidate frozen dictionary
    }

    /// <summary>
    /// Gets the configuration for a specific genre.
    /// Returns a configuration using default sequence if none is registered.
    /// </summary>
    public GenrePhraseConfiguration GetConfiguration(ChantLevelKind genre)
    {
        EnsureFrozen();
        return _frozen!.TryGetValue(genre, out var config)
            ? config
            : GenrePhraseConfiguration.ForGenre(genre);
    }

    /// <summary>
    /// Gets the default phrase sequence for a genre.
    /// </summary>
    public IReadOnlyList<PhraseTypeKind> GetDefaultSequence(ChantLevelKind genre)
        => GetConfiguration(genre).DefaultPhraseSequence;

    /// <summary>
    /// Gets all phrase types applicable to the specified genre.
    /// </summary>
    public IReadOnlyList<PhraseTypeKind> GetApplicableTypes(ChantLevelKind genre)
        => PhraseTypeRegistry.GetTypesForGenre(genre);

    /// <summary>
    /// Returns true if the phrase type is applicable to the specified genre.
    /// </summary>
    public bool IsApplicable(ChantLevelKind genre, PhraseTypeKind phraseType)
        => PhraseTypeRegistry.IsApplicable(phraseType, genre);

    /// <summary>
    /// Returns all registered configurations.
    /// </summary>
    public IReadOnlyDictionary<ChantLevelKind, GenrePhraseConfiguration> AllConfigurations
    {
        get
        {
            EnsureFrozen();
            return _frozen!;
        }
    }

    private void EnsureFrozen()
    {
        _frozen ??= _configurations.ToFrozenDictionary();
    }

    // ─────────────────────────────────────────────────────────────────────
    // Morphology-aware overloads (phased landing)
    //
    // Callers that have migrated to MelodicMorphologyProfile use these; the
    // resolution still goes through the legacy ChantLevelKind registry via
    // the bridge until step 10 swaps the storage to be morphology-keyed.
    // ─────────────────────────────────────────────────────────────────────

    /// <summary>Morphology-aware overload of <see cref="GetConfiguration"/>.</summary>
    public GenrePhraseConfiguration GetConfiguration(MelodicMorphologyProfile profile)
        => GetConfiguration(profile.ToLegacyKind());

    /// <summary>Morphology-aware overload of <see cref="GetDefaultSequence"/>.</summary>
    public IReadOnlyList<PhraseTypeKind> GetDefaultSequence(MelodicMorphologyProfile profile)
        => profile.DefaultPhraseSequence is { Length: > 0 } seq
            ? seq
            : GetConfiguration(profile).DefaultPhraseSequence;

    /// <summary>Morphology-aware overload of <see cref="GetApplicableTypes"/>.</summary>
    public IReadOnlyList<PhraseTypeKind> GetApplicableTypes(MelodicMorphologyProfile profile)
        => GetApplicableTypes(profile.ToLegacyKind());

    /// <summary>Morphology-aware overload of <see cref="IsApplicable"/>.</summary>
    public bool IsApplicable(MelodicMorphologyProfile profile, PhraseTypeKind phraseType)
        => IsApplicable(profile.ToLegacyKind(), phraseType);

    /// <summary>
    /// Initializes configurations for all known genres using their default sequences.
    /// </summary>
    private void InitializeConfigurations()
    {
        foreach (ChantLevelKind genre in Enum.GetValues<ChantLevelKind>())
        {
            RegisterConfiguration(GenrePhraseConfiguration.ForGenre(genre));
        }
    }
}
