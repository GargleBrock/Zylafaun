using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services
{
    /// <summary>What the user is told of melody assets the library holds and the program cannot read (ISS-282).</summary>
    public static class UnreadableMelodies
    {
        public static string Words(IReadOnlyList<string> names)
        {
            bool one = names.Count == 1;
            return (one ? "This melody asset could not be read:" : "These melody assets could not be read:")
                + Environment.NewLine + Environment.NewLine
                + string.Join(Environment.NewLine, names.Select(n => string.IsNullOrWhiteSpace(n) ? "(an asset with no name)" : n))
                + Environment.NewLine + Environment.NewLine
                + (one
                    ? "It is not in the Assets window. Nothing of it is lost: it stays in the library file as it was saved."
                    : "They are not in the Assets window. Nothing of them is lost: they stay in the library file as they were saved.");
        }
    }
}
