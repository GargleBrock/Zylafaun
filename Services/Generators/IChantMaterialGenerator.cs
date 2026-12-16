using System.Threading;
using System.Threading.Tasks;
using Zylafaun.Models;

namespace Zylafaun.Services.Generators
{
    /// <summary>
    /// Generates detached chant material.
    /// The returned material can later be imported/assembled into a Composition.
    /// </summary>
    public interface IChantMaterialGenerator
    {
        string GeneratorName { get; }

        Task<ChantMaterialResult> GenerateMaterialAsync(
            GenerationContext context,
            CancellationToken cancellationToken = default);
    }
}
