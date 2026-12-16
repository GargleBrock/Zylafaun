using System.Collections.Generic;
using System.Text;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    /// <summary>
    /// A small RFC 4180 reader: fields separated by commas, a field optionally
    /// enclosed in double quotes (a quote inside written twice), records ended by
    /// a newline, a quoted field free to hold commas and newlines. Enough for the
    /// Cantus Database's per-source CSV export; no external package. The same
    /// code stands in the scraper project (E:\ZylaphonX\CantusCorpusScraper).
    /// </summary>
    public static class SimpleCsv
    {
        public static List<string[]> Parse(string text)
        {
            var rows = new List<string[]>();
            if (string.IsNullOrEmpty(text)) return rows;

            int i = 0;
            if (text[0] == '\uFEFF') i = 1; // byte-order mark

            var row = new List<string>();
            var field = new StringBuilder();
            bool inQuotes = false;
            bool fieldStarted = false;

            while (i < text.Length)
            {
                char c = text[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i += 2; continue; }
                        inQuotes = false; i++; continue;
                    }
                    field.Append(c); i++; continue;
                }

                switch (c)
                {
                    case '"':
                        inQuotes = true; fieldStarted = true; i++; break;
                    case ',':
                        row.Add(field.ToString()); field.Clear(); fieldStarted = true; i++; break;
                    case '\r':
                        i++; break;
                    case '\n':
                        row.Add(field.ToString()); field.Clear();
                        rows.Add(row.ToArray()); row.Clear(); fieldStarted = false;
                        i++; break;
                    default:
                        field.Append(c); fieldStarted = true; i++; break;
                }
            }

            if (fieldStarted || row.Count > 0)
            {
                row.Add(field.ToString());
                rows.Add(row.ToArray());
            }
            return rows;
        }
    }
}
