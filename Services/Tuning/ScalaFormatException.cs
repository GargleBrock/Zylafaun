using System;

namespace Zylafaun.Services.Tuning
{
    /// <summary>
    /// Thrown when a Scala scale file (.scl) or keyboard mapping file (.kbm) cannot
    /// be read as the format requires. Carries the 1-based line number of the
    /// offending line where one is known, so a caller can report the exact place in
    /// the file rather than only that the file was bad.
    /// </summary>
    public sealed class ScalaFormatException : Exception
    {
        public ScalaFormatException(string message, string? filePath = null, int lineNumber = 0)
            : base(Compose(message, filePath, lineNumber))
        {
            FilePath = filePath;
            LineNumber = lineNumber;
        }

        /// <summary>Full path of the file being read, when it was read from disk.</summary>
        public string? FilePath { get; }

        /// <summary>1-based line number, or 0 when the fault belongs to no single line.</summary>
        public int LineNumber { get; }

        private static string Compose(string message, string? filePath, int lineNumber)
        {
            var where = filePath is null
                ? string.Empty
                : (lineNumber > 0 ? $" [{System.IO.Path.GetFileName(filePath)} line {lineNumber}]"
                                  : $" [{System.IO.Path.GetFileName(filePath)}]");
            return message + where;
        }
    }
}
