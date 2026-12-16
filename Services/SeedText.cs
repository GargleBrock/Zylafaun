using System;
using System.Globalization;
using System.Text;

namespace Zylafaun.Services
{
    /// <summary>The outcome of reading a seed field: empty text, a literal
    /// number, or a phrase translated to a number.</summary>
    /// <param name="IsEmpty">The text was blank — nothing to seed with.</param>
    /// <param name="Seed">The resolved seed (0 when <paramref name="IsEmpty"/>).</param>
    /// <param name="FromText">True when the seed came from hashing a phrase
    /// rather than parsing a literal number — callers surface the translation
    /// so the number stays visible and shareable.</param>
    public readonly record struct SeedResolution(bool IsEmpty, long Seed, bool FromText);

    /// <summary>
    /// Translates arbitrary keyboard text in a seed field into a number for the
    /// random number generator (user request 2026-07-11).
    ///
    /// Rules, in order:
    /// 1. Blank (or whitespace-only) text resolves to nothing — the caller keeps
    ///    its "no seed" behavior.
    /// 2. A literal whole number (optional sign, invariant digits) is used
    ///    EXACTLY as typed — every numeric seed ever used keeps producing the
    ///    identical output (the seed-reproducibility invariant).
    /// 3. Anything else is hashed with FNV-1a 64-bit over the UTF-8 bytes of the
    ///    NORMALIZED text. Normalization is deliberately forgiving of imprecise
    ///    keystrokes: ends trimmed, runs of internal whitespace collapsed to one
    ///    space, letters folded to lower case — so "Kyrie  Eleison" and
    ///    "kyrie eleison" are the same seed, while different words are
    ///    different seeds.
    ///
    /// FNV-1a is pinned here as data, not an implementation detail: the same
    /// phrase must map to the same seed across builds, machines, and years.
    /// Do not change the constants, the normalization, or the algorithm —
    /// that would silently re-seed every phrase (SeedTextTests pins a golden
    /// value against this).
    /// </summary>
    public static class SeedText
    {
        public static SeedResolution Resolve(string? text)
        {
            string trimmed = text?.Trim() ?? "";
            if (trimmed.Length == 0)
                return new SeedResolution(IsEmpty: true, Seed: 0, FromText: false);

            if (long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out long literal))
                return new SeedResolution(IsEmpty: false, Seed: literal, FromText: false);

            return new SeedResolution(IsEmpty: false, Seed: HashPhrase(trimmed), FromText: true);
        }

        /// <summary>FNV-1a 64-bit over the normalized phrase's UTF-8 bytes,
        /// reinterpreted as a signed long.</summary>
        internal static long HashPhrase(string phrase)
        {
            const ulong FnvOffsetBasis = 14695981039346656037UL;
            const ulong FnvPrime = 1099511628211UL;

            ulong hash = FnvOffsetBasis;
            foreach (byte b in Encoding.UTF8.GetBytes(Normalize(phrase)))
            {
                hash ^= b;
                hash *= FnvPrime;
            }
            return unchecked((long)hash);
        }

        /// <summary>Trim, collapse internal whitespace runs to one space, fold
        /// to invariant lower case.</summary>
        internal static string Normalize(string text)
        {
            var sb = new StringBuilder(text.Length);
            bool pendingSpace = false;
            foreach (char c in text.Trim())
            {
                if (char.IsWhiteSpace(c))
                {
                    pendingSpace = true;
                    continue;
                }
                if (pendingSpace && sb.Length > 0)
                    sb.Append(' ');
                pendingSpace = false;
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }
    }
}
