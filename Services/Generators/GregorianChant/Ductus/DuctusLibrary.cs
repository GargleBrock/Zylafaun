using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// In-memory keyed store of <see cref="Ductus"/> entries plus the eight <see cref="Mode"/>
    /// records they belong to. The library is the single source of truth at runtime; the
    /// catalogue translation step populates it once at startup.
    ///
    /// Lookup APIs intentionally accept nullable filters (genre, evidence) so callers can
    /// query without committing to a value when the active context lacks that information
    /// (per the user's "genre data will often be null" requirement).
    /// </summary>
    public sealed class DuctusLibrary
    {
        private readonly Dictionary<string, Ductus> _byId;
        private readonly Dictionary<int, Mode> _modesByNumber;

        public DuctusLibrary(IEnumerable<Mode> modes)
        {
            if (modes is null) throw new ArgumentNullException(nameof(modes));

            _modesByNumber = new Dictionary<int, Mode>();
            _byId = new Dictionary<string, Ductus>(StringComparer.Ordinal);

            foreach (var mode in modes)
            {
                if (mode is null) continue;
                _modesByNumber[mode.Number] = mode;

                foreach (var ductus in EnumerateAllDuctus(mode))
                {
                    if (ductus is null) continue;
                    if (!ductus.Validate(out var err))
                        throw new ArgumentException($"Invalid ductus '{ductus.Id}' in mode {mode.Number}: {err}");
                    _byId[ductus.Id] = ductus;
                }
            }
        }

        public IReadOnlyCollection<Mode> Modes => _modesByNumber.Values;

        public Mode GetMode(int modeNumber)
        {
            if (!_modesByNumber.TryGetValue(modeNumber, out var mode))
                throw new KeyNotFoundException($"Mode {modeNumber} not in library.");
            return mode;
        }

        public bool TryGetById(string id, out Ductus ductus) => _byId.TryGetValue(id, out ductus!);

        /// <summary>All ductus for the given (mode × modal function) bucket.</summary>
        public IReadOnlyList<Ductus> GetByModeAndFunction(int modeNumber, ModalFunction function)
            => GetMode(modeNumber).GetDuctus(function);

        /// <summary>
        /// All ductus matching the given genre. Empty <see cref="Ductus.GenreTags"/> list
        /// (or <see cref="GenreTag.AllChantGenres"/>) is treated as universal and always matches.
        /// Pass <c>null</c> to skip genre filtering entirely.
        /// </summary>
        public IReadOnlyList<Ductus> GetByGenre(GenreTag? genre)
            => _byId.Values.Where(d => MatchesGenre(d, genre)).ToList();

        /// <summary>All ductus with the given evidence class. Pass <c>null</c> to skip filter.</summary>
        public IReadOnlyList<Ductus> GetByEvidenceClass(EvidenceClass? evidenceClass)
            => _byId.Values.Where(d => evidenceClass is null || d.EvidenceClass == evidenceClass).ToList();

        /// <summary>
        /// Combined query used by the selector. All non-null filters are AND-combined.
        /// Mode and function are required (selection is always anchored in a (mode, function) bucket);
        /// genre and evidence are optional.
        /// </summary>
        public IReadOnlyList<Ductus> Query(
            int modeNumber,
            ModalFunction function,
            GenreTag? genre = null,
            EvidenceClass? evidenceClass = null)
        {
            return GetByModeAndFunction(modeNumber, function)
                .Where(d => MatchesGenre(d, genre))
                .Where(d => evidenceClass is null || d.EvidenceClass == evidenceClass)
                .ToList();
        }

        /// <summary>Genre-matching rule: empty list = universal; AllChantGenres = universal.</summary>
        internal static bool MatchesGenre(Ductus ductus, GenreTag? genre)
        {
            if (genre is null) return true;
            if (ductus.GenreTags.Count == 0) return true;
            if (ductus.GenreTags.Contains(GenreTag.AllChantGenres)) return true;
            return ductus.GenreTags.Contains(genre.Value);
        }

        private static IEnumerable<Ductus> EnumerateAllDuctus(Mode mode)
        {
            foreach (var d in mode.InitiumDuctus) yield return d;
            foreach (var d in mode.TenorDuctus) yield return d;
            foreach (var d in mode.FlexDuctus) yield return d;
            foreach (var d in mode.MediatioDuctus) yield return d;
            foreach (var d in mode.PhraseBodyDuctus) yield return d;
            foreach (var d in mode.TerminatioDuctus) yield return d;
        }
    }
}
