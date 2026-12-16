using System;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Opt-in scope for tests that exercise the corpus quotation machinery
    /// (centonization fragments, the corpus word query). D288 (2026-09-06)
    /// turned <see cref="CorpusQuotationPolicy.QuotationEnabled"/> off as the
    /// standing default — the machinery stays in the codebase for analysis and
    /// under his word alone for output, so its tests enable the gate for their
    /// own scope and restore the default afterward. Safe because the test
    /// assembly disables parallelization (AssemblyTestConfig).
    /// </summary>
    public sealed class CorpusQuotationTestScope : IDisposable
    {
        private readonly bool _previous;

        public CorpusQuotationTestScope()
        {
            _previous = CorpusQuotationPolicy.QuotationEnabled;
            CorpusQuotationPolicy.QuotationEnabled = true;
        }

        public void Dispose() => CorpusQuotationPolicy.QuotationEnabled = _previous;
    }
}
