namespace Zylafaun.Models.Resources
{
    /// <summary>
    /// Implemented by asset model types that can be edited via a registered editor.
    /// The asset itself stays in the Models layer (no WPF dependency); the
    /// <see cref="EditorKey"/> is a string token resolved at runtime by the
    /// Views-layer AssetEditorRegistry to a concrete editor factory.
    /// </summary>
    public interface IEditableAsset
    {
        /// <summary>
        /// Stable token identifying this asset's editor (e.g. "Meter", "Melody").
        /// The Views-layer AssetEditorRegistry maps this to an editor factory.
        /// </summary>
        string EditorKey { get; }
    }
}
