using System.IO;
using System.Windows;
using System.Xml.Linq;
using AvalonDock.Layout.Serialization;
using Zylafaun.Diagnostics;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Views
{
    /// <summary>
    /// Window layouts with the Blackboard's place in them (D482 fourth amendment, his order
    /// 2026-11-10): Windows ▸ Save Layout and Load Layout keep and restore where the Blackboard
    /// stands, and Windows ▸ Save Layout With Composition, ticked, writes the layout into every
    /// composition saved, File ▸ Open putting it back. The layout of the last session, read at
    /// a launch, still opens no Blackboard (D482 (c)).
    /// </summary>
    public partial class MainWindow
    {
        /// <summary>
        /// The main window's layout as text: the docking layout as the docking library writes it
        /// (the right-hand tabbed window recorded open, D474) with the Blackboard's place added
        /// (<see cref="BlackboardLayoutRecord"/>). Null without a docking manager.
        /// </summary>
        private string? CaptureLayoutXml()
        {
            if (_dockingManager == null) return null;
            string docking = "";
            var serializer = new XmlLayoutSerializer(_dockingManager);
            SaveWithRightHandWindowOpen(() =>
            {
                using var writer = new StringWriter();
                serializer.Serialize(writer);
                docking = writer.ToString();
            });
            var layout = XDocument.Parse(docking);
            BlackboardLayoutRecord.Write(layout, CurrentBlackboardPlace());
            // No XML declaration: written from a string writer it would say UTF-16, wrong for a
            // layout file written in UTF-8; the reader needs none.
            return layout.ToString();
        }

        /// <summary>
        /// Puts a saved layout on the screen — a named one or a composition's — the
        /// Blackboard where it records it. The on-demand tabs it may name are left out as at a
        /// launch, and the standing tabs and their rules restored, as Load Layout always did.
        /// </summary>
        private void ApplyLayout(XDocument layout)
        {
            if (_dockingManager == null) return;

            bool blackboardWasOpen = TakeBlackboardOffForLayout();
            using (var reader = ReadLayout(layout, keepDockingBlackboard: true, out var blackboard))
            {
                var serializer = CreateLayoutSerializer();
                serializer.Deserialize(reader);

                // A layout saved before a tab existed does not name it, and deserializing
                // drops it — the same repair the startup path runs. The second call drops the
                // opposite case: an on-demand tab the saved layout names.
                EnsureSketchDocument();
                DiscardRestoredOnDemandDocuments();
                ApplyStandingContentRules();

                PutBlackboardWhereLayoutSays(blackboard, blackboardWasOpen);
            }
        }

        // ── Windows ▸ Save Layout With Composition ────────────────────────────────────────

        /// <summary>Whether a composition's save writes the layout into its file.</summary>
        private static bool SaveLayoutWithComposition
        {
            get
            {
                try { return new Services.Settings.SharedSettingsStore().Load().SaveLayoutWithComposition; }
                catch { return false; }
            }
        }

        /// <summary>The menu item shows the setting each time the Windows menu opens.</summary>
        private void WindowsMenu_SubmenuOpened(object sender, RoutedEventArgs e)
        {
            if (!ReferenceEquals(e.OriginalSource, sender)) return;
            saveLayoutWithCompositionMenuItem.IsChecked = SaveLayoutWithComposition;
        }

        private void SaveLayoutWithComposition_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var store = new Services.Settings.SharedSettingsStore();
                var settings = store.Load();
                settings.SaveLayoutWithComposition = saveLayoutWithCompositionMenuItem.IsChecked;
                store.Save(settings);
            }
            catch (System.Exception ex)
            {
                TraceLogger.LogInspectorEvent("Layout", "Could not keep the Save Layout With Composition choice: " + ex.Message);
            }
        }

        /// <summary>The layout a composition's save writes into its file: the layout now when
        /// the menu item is ticked, else none.</summary>
        private string? LayoutForCompositionSave()
        {
            if (!SaveLayoutWithComposition) return null;
            try { return CaptureLayoutXml(); }
            catch (System.Exception ex)
            {
                TraceLogger.LogInspectorEvent("Layout", "The window layout could not be saved with the composition: " + ex.Message);
                return null;
            }
        }

        /// <summary>A composition just opened by File ▸ Open puts the layout its file holds on
        /// the screen, whether or not the menu item is ticked now.</summary>
        private void ApplyCompositionLayout(string? layoutXml)
        {
            if (string.IsNullOrWhiteSpace(layoutXml)) return;
            try
            {
                ApplyLayout(XDocument.Parse(layoutXml));
                StartupLogger.Log("ApplyCompositionLayout: the composition's window layout put on the screen");
            }
            catch (System.Exception ex)
            {
                TraceLogger.LogInspectorEvent("Layout", "The composition's window layout could not be put on the screen: " + ex.Message);
            }
        }
    }
}
