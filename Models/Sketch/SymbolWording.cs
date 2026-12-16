using System.Text;

namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// A symbol's name in separate words, as attribute lists sort by it and searches
    /// read it (ruling D538). Until D538's first amendment (2026-12-07) this file also
    /// built a name for an attribute from its content, which the attribute editor wrote
    /// into the Name box; his note on the Name help card withdrew that ("A symbol should
    /// not be placed as a name"), and the name is now typed by the user alone.
    /// </summary>
    public static class SymbolWording
    {
        /// <summary>
        /// A symbol's name in separate words, as written in the vocabulary otherwise:
        /// TextureDensity is "Texture Density", PhrygianHalfCadence "Phrygian Half
        /// Cadence", Polyphonic_V "Polyphonic V". A word starts at a capital that follows a
        /// small letter or a digit, and at each underscore.
        /// </summary>
        public static string SymbolWords(ZySymbol symbol) => Words(symbol.ToString());

        internal static string Words(string name)
        {
            var text = new StringBuilder(name.Length + 8);
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (c == '_')
                {
                    if (text.Length > 0 && text[^1] != ' ') text.Append(' ');
                    continue;
                }
                if (i > 0 && char.IsUpper(c) && text.Length > 0 && text[^1] != ' '
                    && (char.IsLower(name[i - 1]) || char.IsDigit(name[i - 1])
                        // The last capital of a run of capitals starts the next word
                        // when a small letter follows it ("ABCDef" is "ABC Def").
                        || (char.IsUpper(name[i - 1]) && i + 1 < name.Length && char.IsLower(name[i + 1]))))
                    text.Append(' ');
                text.Append(c);
            }
            return text.ToString().Trim();
        }
    }
}
