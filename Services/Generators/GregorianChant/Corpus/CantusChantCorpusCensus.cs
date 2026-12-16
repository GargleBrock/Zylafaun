using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    /// <summary>
    /// The census of the Cantus Database corpus folder: what was downloaded, how many
    /// records and melodies, by source, by genre, by mode mark, and the responsorial
    /// and Mass genres by mode — the population the WideBody docket starts from (D294
    /// forty-second to forty-fifth amendments). Counts only; no measurement of any
    /// kind's dimensions happens here. Rendered to
    /// <c>Design, etc/VERSE_CORPUS_CENSUS.md</c> by the test when
    /// <c>ZYLAFAUN_VERSE_CORPUS_CENSUS</c> names a path.
    /// </summary>
    public static class CantusChantCorpusCensus
    {
        /// <summary>A melody of this many notes or more counts as a whole melody in the
        /// census, the same floor the network-dump count used on 2026-10-24.</summary>
        public const int WholeMelodyMinNotes = 20;

        private static readonly string[] ResponsorialAndMassGenres =
            ["R", "V", "Gr", "GrV", "Al", "AlV", "Tc", "TcV", "Of", "OfV", "In", "InV", "Cm", "CmV"];

        public static string Render(CantusChantCorpus corpus, CantusSourceManifest manifest, string folder)
        {
            if (corpus is null) throw new ArgumentNullException(nameof(corpus));
            if (manifest is null) throw new ArgumentNullException(nameof(manifest));

            var all = corpus.Records;
            var withMelody = all.Where(r => r.HasMelody).ToList();
            var whole = withMelody.Where(r => r.DegreesFromFinal.Length >= WholeMelodyMinNotes).ToList();

            var sb = new StringBuilder();
            sb.AppendLine("# Verse corpus census — the Cantus Database folder");
            sb.AppendLine();
            sb.AppendLine($"Rendered {DateTime.Now:yyyy-MM-dd} from `{folder}` ({manifest.Sources.Length} sources in the manifest; " +
                          $"downloaded {MinMax(manifest.Sources.Select(s => s.DownloadedAt[..Math.Min(10, s.DownloadedAt.Length)]))}). " +
                          $"Source: {manifest.Source}. Licence: {manifest.License}. Never shipped (D322, ISS-235, D393 first clarification).");
            sb.AppendLine();
            sb.AppendLine($"- Records: {all.Length}; with a melody: {withMelody.Count}; whole melodies ({WholeMelodyMinNotes}+ notes): {whole.Count}.");
            sb.AppendLine($"- A record's degrees are counted from the mode table's final (modes 1–8), from the LAST NOTE for a transposed mark, and from D when the mode is unknown (the measurement's annex re-bases those).");
            sb.AppendLine($"- Records with a missing-music marker (\"6------6\") inside the melody: {withMelody.Count(r => r.HasMissingMusicMarker())}.");
            sb.AppendLine($"- Alleluia records: {withMelody.Count(r => r.Genre == "Al")}, of which {withMelody.Count(r => r.Genre == "Al" && r.HasInteriorSectionBar())} hold a section bar (\"4\") inside — respond and verse divided.");
            sb.AppendLine();

            // Sources.
            sb.AppendLine("## Sources");
            sb.AppendLine();
            sb.AppendLine("| siglum | records | with melody | whole | R | V | V special (S) | GrV | Al | TcV | OfV |");
            sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
            foreach (var group in all.GroupBy(r => r.Source).OrderByDescending(g => g.Count(r => r.DegreesFromFinal.Length >= WholeMelodyMinNotes)))
            {
                var w = group.Where(r => r.DegreesFromFinal.Length >= WholeMelodyMinNotes).ToList();
                sb.AppendLine($"| {group.Key} | {group.Count()} | {group.Count(r => r.HasMelody)} | {w.Count} " +
                              $"| {w.Count(r => r.Genre == "R")} | {w.Count(r => r.Genre == "V")} | {w.Count(r => r.Genre == "V" && CantusModeMark.IsSpecialVerseMelody(r.ModeMark))} " +
                              $"| {w.Count(r => r.Genre == "GrV")} | {w.Count(r => r.Genre == "Al")} | {w.Count(r => r.Genre == "TcV")} | {w.Count(r => r.Genre == "OfV")} |");
            }
            sb.AppendLine();

            // Genres.
            sb.AppendLine("## Genres");
            sb.AppendLine();
            sb.AppendLine("Note counts are of the melodies with at least one note; P10 / median / P90 are integers.");
            sb.AppendLine();
            sb.AppendLine("| code | genre | records | with melody | whole | notes P10 | median | P90 |");
            sb.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|");
            foreach (var group in all.GroupBy(r => r.Genre).OrderByDescending(g => g.Count(r => r.HasMelody)))
            {
                var notes = group.Where(r => r.HasMelody).Select(r => r.DegreesFromFinal.Length).OrderBy(n => n).ToList();
                string code = group.Key.Length == 0 ? "(none)" : group.Key;
                string name = CantusGenreLookup.GetFullName(CantusGenreLookup.Parse(group.Key));
                sb.AppendLine($"| {code} | {name} | {group.Count()} | {notes.Count} | {notes.Count(n => n >= WholeMelodyMinNotes)} " +
                              $"| {Percentile(notes, 10)} | {Percentile(notes, 50)} | {Percentile(notes, 90)} |");
            }
            sb.AppendLine();

            // Mode marks.
            sb.AppendLine("## Mode marks (records with a melody)");
            sb.AppendLine();
            sb.AppendLine("The database's mode field as written: a digit 1–8 is the mode; T after it, transposed; S after it, a responsory verse to a special melody; r, a simple formula; \\*, notation not provided; ?, not identifiable; a letter A–G, the final named instead of the mode.");
            sb.AppendLine();
            sb.AppendLine("| reading | records |");
            sb.AppendLine("|---|---:|");
            sb.AppendLine($"| plain digit 1–8 | {withMelody.Count(r => r.Mode != 0 && !r.Transposed && !CantusModeMark.IsSpecialVerseMelody(r.ModeMark) && !CantusModeMark.IsUncertain(r.ModeMark))} |");
            sb.AppendLine($"| digit + T (transposed) | {withMelody.Count(r => r.Transposed)} |");
            sb.AppendLine($"| digit + S (special verse melody) | {withMelody.Count(r => CantusModeMark.IsSpecialVerseMelody(r.ModeMark))} |");
            sb.AppendLine($"| digit + ? (uncertain) | {withMelody.Count(r => r.Mode != 0 && CantusModeMark.IsUncertain(r.ModeMark))} |");
            sb.AppendLine($"| r (formula) | {withMelody.Count(r => CantusModeMark.IsFormula(r.ModeMark))} |");
            sb.AppendLine($"| \\* (notation not provided) | {withMelody.Count(r => CantusModeMark.NotationNotProvided(r.ModeMark))} |");
            sb.AppendLine($"| ? alone | {withMelody.Count(r => r.Mode == 0 && CantusModeMark.IsUncertain(r.ModeMark))} |");
            sb.AppendLine($"| final letter (A–G …) | {withMelody.Count(r => CantusModeMark.IsFinalLetter(r.ModeMark))} |");
            sb.AppendLine($"| empty | {withMelody.Count(r => r.ModeMark.Length == 0)} |");
            sb.AppendLine($"| other | {withMelody.Count(r => r.Mode == 0 && r.ModeMark.Length > 0 && !CantusModeMark.IsFormula(r.ModeMark) && !CantusModeMark.NotationNotProvided(r.ModeMark) && !CantusModeMark.IsUncertain(r.ModeMark) && !CantusModeMark.IsFinalLetter(r.ModeMark))} |");
            sb.AppendLine();

            // Responsorial and Mass genres by mode.
            sb.AppendLine($"## Responsorial and Mass genres by mode (whole melodies, {WholeMelodyMinNotes}+ notes)");
            sb.AppendLine();
            sb.AppendLine("A transposed record counts under its mode digit and again under T; S counts the responsory verses to a special melody; r the formula verses; 0 the records with no mode digit.");
            sb.AppendLine();
            sb.AppendLine("| genre | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 0 | T | S | r | total |");
            sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
            foreach (var code in ResponsorialAndMassGenres)
            {
                var g = whole.Where(r => r.Genre == code).ToList();
                if (g.Count == 0) continue;
                var cells = Enumerable.Range(1, 8).Select(m => g.Count(r => r.Mode == m).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine($"| {code} {CantusGenreLookup.GetFullName(CantusGenreLookup.Parse(code))} | {string.Join(" | ", cells)} " +
                              $"| {g.Count(r => r.Mode == 0)} | {g.Count(r => r.Transposed)} | {g.Count(r => CantusModeMark.IsSpecialVerseMelody(r.ModeMark))} " +
                              $"| {g.Count(r => CantusModeMark.IsFormula(r.ModeMark))} | {g.Count} |");
            }
            var alSplit = whole.Where(r => r.Genre == "Al" && r.HasInteriorSectionBar()).ToList();
            if (alSplit.Count > 0)
            {
                var cells = Enumerable.Range(1, 8).Select(m => alSplit.Count(r => r.Mode == m).ToString(CultureInfo.InvariantCulture));
                sb.AppendLine($"| Al with its verse (section bar inside) | {string.Join(" | ", cells)} | {alSplit.Count(r => r.Mode == 0)} | {alSplit.Count(r => r.Transposed)} | 0 | 0 | {alSplit.Count} |");
            }
            sb.AppendLine();

            // Note counts of the verse genres.
            sb.AppendLine("## Note counts of the verse genres (melodies with at least one note)");
            sb.AppendLine();
            sb.AppendLine("| genre | melodies | P10 | median | P90 | max |");
            sb.AppendLine("|---|---:|---:|---:|---:|---:|");
            foreach (var code in new[] { "V", "GrV", "Al", "TcV", "OfV", "InV", "AlV" })
            {
                var notes = withMelody.Where(r => r.Genre == code).Select(r => r.DegreesFromFinal.Length).OrderBy(n => n).ToList();
                if (notes.Count == 0) continue;
                sb.AppendLine($"| {code} {CantusGenreLookup.GetFullName(CantusGenreLookup.Parse(code))} | {notes.Count} | {Percentile(notes, 10)} | {Percentile(notes, 50)} | {Percentile(notes, 90)} | {notes[^1]} |");
            }
            var special = withMelody.Where(r => r.Genre == "V" && CantusModeMark.IsSpecialVerseMelody(r.ModeMark)).Select(r => r.DegreesFromFinal.Length).OrderBy(n => n).ToList();
            if (special.Count > 0)
                sb.AppendLine($"| V to a special melody (S) | {special.Count} | {Percentile(special, 10)} | {Percentile(special, 50)} | {Percentile(special, 90)} | {special[^1]} |");
            var formula = withMelody.Where(r => r.Genre == "V" && CantusModeMark.IsFormula(r.ModeMark)).Select(r => r.DegreesFromFinal.Length).OrderBy(n => n).ToList();
            if (formula.Count > 0)
                sb.AppendLine($"| V to a formula (r) | {formula.Count} | {Percentile(formula, 10)} | {Percentile(formula, 50)} | {Percentile(formula, 90)} | {formula[^1]} |");
            sb.AppendLine();

            return sb.ToString();
        }

        /// <summary>The value at the k-th percentile of a sorted integer list (nearest rank); 0 for an empty list.</summary>
        public static int Percentile(IReadOnlyList<int> sorted, int k)
        {
            if (sorted.Count == 0) return 0;
            int index = (int)Math.Round((sorted.Count - 1) * (k / 100.0), MidpointRounding.AwayFromZero);
            return sorted[Math.Clamp(index, 0, sorted.Count - 1)];
        }

        private static string MinMax(IEnumerable<string> dates)
        {
            var list = dates.Where(d => d.Length > 0).OrderBy(d => d, StringComparer.Ordinal).ToList();
            if (list.Count == 0) return "no date";
            return list[0] == list[^1] ? list[0] : $"{list[0]} to {list[^1]}";
        }
    }
}
