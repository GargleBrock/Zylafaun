namespace Zylafaun.Services.Generators.Lully;

/// <summary>
/// Writes an overture: a slow section in dotted rhythm that closes on the dominant, a fast one in which the parts enter
/// one after another with a motive, and sometimes a slow close. The sections are strains, made as those of a dance.
/// </summary>
public static class LullyOvertureWriter
{
    /// <summary>The names of the two tables of values: the slow sections, with the forms of the overtures, and the fast ones.</summary>
    public const string Slow = "Ouverture", Fast = "Ouverture, fast section";

    /// <summary>The forms of Lully's overtures: the measures of the slow section, of the fast one, and of the slow close where there is one.</summary>
    public static Dictionary<int[], double> FormsOf(LullyStyleTables tables)
        => tables.Dances[Slow].Forms.ToDictionary(f => f.Key.Split(' ').Select(int.Parse).ToArray(), f => f.Value);

    public static LullyPiece Write(LullyRequest request)
    {
        var tables = request.Tables ?? throw new ArgumentException("No tables were given.", nameof(request));
        LullyDanceTables slow = tables.Dances[Slow], fast = tables.Dances[Fast];
        var random = new Random(request.Seed);
        LullyHarmonyPlanner planner = LullyDanceWriter.PlannerFor(tables, slow, request.Minor), fastPlanner = LullyDanceWriter.PlannerFor(tables, fast, request.Minor);
        int tonic = request.Tonic ?? LullyDraw.From(LullyDanceWriter.TonicsOf(tables, request.Minor), random);
        var form = request.Form?.ToArray() ?? LullyDraw.From(FormsOf(tables), random);
        var slowForms = new LullyFormPlanner(tables, slow, planner, request.Minor, random);
        var fastForms = new LullyFormPlanner(tables, fast, fastPlanner, request.Minor, random) { OpeningsAlike = 0 };

        // the slow section closes on the dominant, as a chord or as a key; before a slow close the fast one does too
        var onDominant = new LullyCloseCount(0, request.Minor, LullyClose.OnDominant, 1);
        var inDominant = new LullyCloseCount(1, request.Minor, LullyClose.OnTonic, 1);
        var ending = planner.Knows(new LullyKey(1, request.Minor)) && random.NextDouble() < 0.45 ? inDominant : onDominant;
        var strains = new List<LullyStrain>
        {
            LullyDanceWriter.WriteStrain(request, slow, planner, tonic, random, () => slowForms.DrawPhrases(form[0], first: true, last: false, ending), first: true, last: false),
        };
        bool slowClose = form.Length > 2;
        var entries = new LullyImitationWriter(tables, fast, new LullyKey(tonic, request.Minor), random).DrawEntries(form[1]);
        strains.Add(LullyDanceWriter.WriteStrain(request, fast, fastPlanner, tonic, random,
            () => fastForms.DrawPhrases(form[1], first: false, last: !slowClose, slowClose ? onDominant : null, opening: entries.MeasuresOfFirstPhrase(random.Next(2))),
            first: false, last: !slowClose, entries));
        if (slowClose)
            strains.Add(LullyDanceWriter.WriteStrain(request, slow, planner, tonic, random, () => slowForms.DrawPhrases(form[2], first: false, last: true), first: false, last: true));
        return new LullyPiece(Slow, tonic, request.Minor, strains);
    }
}
