using System;
using System.Collections.Generic;
using System.Windows;
using Zylafaun.Models.Resources;

namespace Zylafaun.Views.Assets
{
    /// <summary>
    /// Maps an asset's <see cref="IEditableAsset.EditorKey"/> to a Views-layer
    /// editor factory. Populated once at app startup so the asset Models layer
    /// stays free of any WPF / dialog references.
    /// </summary>
    public static class AssetEditorRegistry
    {
        /// <summary>
        /// Editor factory: given an owner window and the asset instance, open the
        /// appropriate editor and return true if the asset was edited (and any
        /// caller-side refresh should occur).
        /// </summary>
        public delegate bool EditorFactory(Window? owner, object asset);

        private static readonly Dictionary<string, EditorFactory> _factories =
            new(StringComparer.Ordinal);

        /// <summary>
        /// Registers (or replaces) the editor factory for a given key.
        /// </summary>
        public static void Register(string editorKey, EditorFactory factory)
        {
            if (string.IsNullOrEmpty(editorKey))
                throw new ArgumentException("Editor key must be non-empty.", nameof(editorKey));
            ArgumentNullException.ThrowIfNull(factory);

            _factories[editorKey] = factory;
        }

        /// <summary>
        /// Returns true if a factory is registered for the given key.
        /// </summary>
        public static bool CanEdit(string? editorKey) =>
            !string.IsNullOrEmpty(editorKey) && _factories.ContainsKey(editorKey);

        /// <summary>
        /// Returns true if the asset implements <see cref="IEditableAsset"/> and
        /// a factory is registered for its key.
        /// </summary>
        public static bool CanEdit(object? asset) =>
            asset is IEditableAsset e && CanEdit(e.EditorKey);

        /// <summary>
        /// Opens the registered editor for the given asset. Returns true if an
        /// editor was found and the asset was edited; false otherwise.
        /// </summary>
        public static bool OpenEditor(Window? owner, object asset)
        {
            if (asset is IEditableAsset editable &&
                _factories.TryGetValue(editable.EditorKey, out var factory))
            {
                return factory(owner, asset);
            }
            return false;
        }
    }
}
