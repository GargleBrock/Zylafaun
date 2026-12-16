using System;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Infrastructure;

var repoRoot = RepositoryRootLocator.FindRepositoryRoot(AppContext.BaseDirectory);
Console.WriteLine($"Repository root: {repoRoot}");
int count = CantusDerivedCodegenService.ReparseGeneratedCorpus(repoRoot);
Console.WriteLine($"Reparsed {count} melody entries with corrected offsets from final.");
