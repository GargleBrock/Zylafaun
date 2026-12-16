namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;

/// <summary>
/// What makes a suite's words (D294 ninety-fifth amendment, his "2c"): the stochastic
/// WALKER, as before the word-morphology profile existed, or the PROFILE. A choice on the
/// suite, kept in the recipe. The walker is kept for good — his words: "The Walker seems
/// more amenable to playground purposes, so I wouldn't want to consider removing it
/// entirely." Values are persisted: append only, never renumber.
/// </summary>
public enum ChantWordMaker
{
    /// <summary>The stochastic walker and its layers (cells, formula memory, the opening
    /// figures, the medial-landing snap). Every suite built before the profile was connected,
    /// and every recipe that names no word maker.</summary>
    Walker = 0,

    /// <summary>The word-morphology profile: each word with a profile row is made from it;
    /// the walker makes the kinds the profile does not cover and any word it cannot make.</summary>
    Profile = 1,
}
