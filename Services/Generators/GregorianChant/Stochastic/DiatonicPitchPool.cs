using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant.Modal;

namespace Zylafaun.Services.Generators.GregorianChant.Stochastic;

/// <summary>
/// Builds the set of valid scale degree positions within the permitted ambitus of a
/// given Chant mode.
///
/// <para>In scale degree space (finalis = 0, each step = +1, octave = +7), the pool is
/// simply the contiguous integer range [<see cref="ModalContract.AmbitusFloor"/>,
/// <see cref="ModalContract.Ambitusceiling"/>]. There is no B♮/B♭ dual-inclusion problem
/// because each degree maps to exactly one pitch as defined by the mode's
/// <see cref="ModalContract.ScaleIntervals"/>.</para>
/// </summary>
public static class DiatonicPitchPool
{
    /// <summary>
    /// Builds a sorted array of scale degree positions that fall within the
    /// <see cref="ModalContract"/>'s ambitus bounds for the given mode.
    /// </summary>
    /// <param name="mode">Modal mode (1–8).</param>
    /// <returns>
    /// Sorted array of contiguous integer degrees from AmbitusFloor to AmbitusCeiling.
    /// Always includes 0 (the finalis).
    /// </returns>
    public static ImmutableArray<int> Build(int mode)
    {
        var contract = ModalContract.Get(mode);
        int count = contract.Ambitusceiling - contract.AmbitusFloor + 1;

        var degrees = ImmutableArray.CreateBuilder<int>(count);
        for (int d = contract.AmbitusFloor; d <= contract.Ambitusceiling; d++)
            degrees.Add(d);

        return degrees.MoveToImmutable();
    }
}
