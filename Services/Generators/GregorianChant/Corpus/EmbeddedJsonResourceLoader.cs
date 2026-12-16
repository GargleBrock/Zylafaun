using System;
using System.Reflection;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    [Obsolete("Embedded Cantus JSON resources are no longer supported. Use compiled generated corpus via CantusGeneratedDataAccess.")]
    internal static class EmbeddedJsonResourceLoader
    {
        public static string ReadAllText(string resourceName, Assembly? assembly = null)
            => throw new NotSupportedException("Embedded JSON resource loading is disabled. Use the compiled generated Cantus corpus.");

        public static string GetDefaultCantusMelodiesFullResourceName()
            => throw new NotSupportedException("Embedded JSON resource loading is disabled. Use the compiled generated Cantus corpus.");

        public static string GetDefaultCantusMelodiesSampleResourceName()
            => throw new NotSupportedException("Embedded JSON resource loading is disabled. Use the compiled generated Cantus corpus.");

        public static string GetBestAvailableCantusMelodiesResourceName(Assembly? assembly = null)
            => throw new NotSupportedException("Embedded JSON resource loading is disabled. Use the compiled generated Cantus corpus.");
    }
}
