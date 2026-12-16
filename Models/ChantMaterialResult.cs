using System;
using System.Collections.Generic;

namespace Zylafaun.Models
{
    /// <summary>
    /// Result of a chant material generation run.
    /// Mirrors the success/error + diagnostics pattern used elsewhere, without implying Composition mutation.
    /// </summary>
    public sealed class ChantMaterialResult
    {
        public bool Success { get; set; }
        public string? ErrorMessage { get; set; }
        public ChantMaterial? Material { get; set; }

        public Dictionary<string, object> AdditionalData { get; } = new();

        public static ChantMaterialResult Ok(ChantMaterial material)
        {
            if (material == null) throw new ArgumentNullException(nameof(material));
            return new ChantMaterialResult { Success = true, Material = material };
        }

        public static ChantMaterialResult Fail(string message)
        {
            return new ChantMaterialResult { Success = false, ErrorMessage = message };
        }
    }
}
