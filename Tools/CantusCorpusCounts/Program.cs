using System;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

var corpus = CantusGeneratedMelodyCorpusAccess.TryGetGeneratedMelodyCorpus();
if (corpus == null)
{
    Console.Error.WriteLine("Generated Cantus melody corpus not available.");
    Environment.Exit(2);
}

var melodies = corpus.Melodies;

Console.WriteLine($"TotalMelodies={melodies.Length}");

var byMode = melodies
    .GroupBy(m => m.Mode)
    .OrderBy(g => g.Key)
    .Select(g => new { Mode = g.Key, Count = g.Count() })
    .ToList();

foreach (var g in byMode.Where(x => x.Mode >= 1 && x.Mode <= 8).OrderBy(x => x.Mode))
    Console.WriteLine($"Mode {g.Mode}={g.Count}");

var unknown = byMode.Where(x => x.Mode < 1 || x.Mode > 8).Sum(x => x.Count);
Console.WriteLine($"UnknownOrOutOfRange={unknown}");
