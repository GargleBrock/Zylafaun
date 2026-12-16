using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// Ruling D496 (his order 2026-11-13, "2. And two is how the save should work in the asset
    /// mode as well"): when the name in the piano roll's Name box is no longer the name the
    /// composition or asset was saved under, Save asks — save a NEW file or asset under the
    /// typed name (the old one stays as it was), or RENAME the old one to the typed name (the
    /// old name is gone), or Cancel (nothing is saved). His report that led to it: he typed a
    /// new name over "Span Test" and pressed Save; the save wrote over the old file and its
    /// melody was lost.
    ///
    /// This class holds the decisions and the wording, with no window, so the tests can reach
    /// them (D78). The asking itself is done by the main window (compositions) and the piano
    /// roll (assets).
    /// </summary>
    public static class SaveNameChange
    {
        /// <summary>Index of "save a new file / asset" in <see cref="Choices"/>.</summary>
        public const int SaveAsNew = 0;

        /// <summary>Index of "rename" in <see cref="Choices"/>.</summary>
        public const int Rename = 1;

        /// <summary>
        /// True when a Save must ask: the typed name is not blank, there is a saved name, and
        /// the two differ (spaces at either end ignored; a change of capital letters counts
        /// as a change). A blank box saves under the saved name, as before.
        /// </summary>
        public static bool MustAsk(string? typedName, string? savedName)
        {
            string typed = (typedName ?? string.Empty).Trim();
            string saved = (savedName ?? string.Empty).Trim();
            if (typed.Length == 0 || saved.Length == 0) return false;
            return !string.Equals(typed, saved, StringComparison.Ordinal);
        }

        /// <summary>The question's text. <paramref name="kind"/> is "file" or "asset".</summary>
        public static string Question(string savedName, string typedName, string kind)
            => $"The name in the box, “{typedName.Trim()}”, is not the name this {kind} was saved under, "
               + $"“{savedName.Trim()}”.\n\n"
               + $"Save as a new {kind}: “{savedName.Trim()}” stays as it was.\n"
               + $"Rename: the {kind} “{savedName.Trim()}” is saved as “{typedName.Trim()}” and the old name is gone.";

        /// <summary>The two choice buttons, top to bottom; the dismiss button is Cancel.</summary>
        public static string[] Choices(string savedName, string typedName, string kind)
            => new[]
            {
                $"Save as a new {kind} named “{typedName.Trim()}”",
                $"Rename “{savedName.Trim()}” to “{typedName.Trim()}”",
            };

        /// <summary>The question asked before a save would replace another file or asset.</summary>
        public static string ReplaceQuestion(string typedName, string kind)
            => kind == "file"
                ? $"A file named “{typedName.Trim()}” already stands in this folder. Saving under that name replaces it, and what it holds is lost."
                : $"An asset named “{typedName.Trim()}” already exists. Saving under that name replaces it, and what it holds is lost.";

        /// <summary>The one choice button of the replace question; the dismiss button is Cancel.</summary>
        public static string ReplaceChoice(string typedName) => $"Replace “{typedName.Trim()}”";

        /// <summary>
        /// Null when <paramref name="name"/> can be a file name; otherwise the sentence that
        /// says why not (the characters Windows refuses in a file name).
        /// </summary>
        public static string? FileNameProblem(string name)
        {
            string stem = FileStem(name);
            if (stem.Length == 0)
                return "The name in the box cannot be a file name: nothing is left of it once the spaces and full stops at its end are taken off.";
            var bad = name.Where(c => Path.GetInvalidFileNameChars().Contains(c))
                          .Distinct()
                          .Select(c => char.IsControl(c) ? "a control character" : $"“{c}”")
                          .ToList();
            if (bad.Count == 0) return null;
            return $"The name in the box cannot be a file name: Windows does not allow {string.Join(", ", bad)} in a file name. Nothing was saved.";
        }

        /// <summary>
        /// The new file's full path: the typed name in the folder of the file the composition
        /// came from, with that file's extension. Spaces and full stops at the name's end are
        /// left off, as Windows would drop them.
        /// </summary>
        public static string TargetPath(string currentFilePath, string typedName)
        {
            string folder = Path.GetDirectoryName(currentFilePath) ?? string.Empty;
            string extension = Path.GetExtension(currentFilePath);
            return Path.Combine(folder, FileStem(typedName) + extension);
        }

        /// <summary>True when two paths name the same file (Windows paths: capitals ignored).</summary>
        public static bool SamePath(string a, string b)
            => string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

        private static string FileStem(string name) => (name ?? string.Empty).Trim().TrimEnd('.', ' ');
    }
}
