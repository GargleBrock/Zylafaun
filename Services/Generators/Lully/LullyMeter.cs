namespace Zylafaun.Services.Generators.Lully;

/// <summary>The meter of a strain: the measure, its beats, and the upbeat every phrase of the dance begins with.</summary>
public readonly record struct LullyMeter(int Beats, int BeatValue, long Upbeat)
{
    public long Measure => LullyNote.Whole * Beats / BeatValue;
    /// <summary>The unit chords are counted in: a quarter, or an eighth where the meter counts eighths.</summary>
    public long Unit => BeatValue == 8 ? LullyNote.Quarter / 2 : LullyNote.Quarter;
    public int UnitsInMeasure => (int)(Measure / Unit);
    /// <summary>0 = in two, 1 = in three, 2 = two groups of three.</summary>
    public int Family => Beats == 6 ? 2 : Beats % 3 == 0 ? 1 : 0;

    /// <summary>How strong a place in the measure is: 0 the bar line, 1 the next strongest, 2 another beat, 3 between the beats.</summary>
    public int Strength(long sinceBarLine)
    {
        long at = ((sinceBarLine % Measure) + Measure) % Measure;
        if (at == 0) return 0;
        if (at % Unit != 0) return 3;
        return Family switch
        {
            0 => at == Measure / 2 ? 1 : 2,
            1 => BeatValue == 2 ? (at % (2 * Unit) == 0 ? (at == 2 * Unit ? 1 : 2) : 3) : at == Unit ? 1 : 2,
            _ => at == Measure / 2 ? 1 : 2,
        };
    }

    /// <summary>0 shorter than the unit, 1 the unit, 2 up to two units, 3 longer.</summary>
    public int LengthClass(long length) => length < Unit ? 0 : length == Unit ? 1 : length <= 2 * Unit ? 2 : 3;
}
