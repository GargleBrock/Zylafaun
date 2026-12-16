using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests
{
    public class CantusModeInferenceHookTests
    {
        private sealed class FakeInference : ICantusModeInferenceService
        {
            public CantusInferredMode? TryInferMode(string melodyId, string rawVolpiano)
                => null;
        }

        [Fact]
        public void ModeInferenceHook_Interface_CanReturnNull()
        {
            ICantusModeInferenceService svc = new FakeInference();
            var res = svc.TryInferMode("x", "d--d--5");
            Assert.Null(res);
        }
    }
}
