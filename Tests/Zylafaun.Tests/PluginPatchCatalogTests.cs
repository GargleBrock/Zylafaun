using System;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Services.Playback;

namespace Zylafaun.Tests
{
    public class PluginPatchCatalogTests
    {
        [Fact]
        public void TheRegistryHoldsSurgeXt()
        {
            var surge = Assert.Single(PluginPatchCatalog.Registry);
            Assert.Equal("Surge XT", surge.PluginName);
            Assert.Equal(".fxp", surge.Extension);
            Assert.Equal(3, surge.Folders.Count);
            Assert.Contains(surge.Folders, f => f.Kind == PluginPatchSourceKind.Factory);
            Assert.Contains(surge.Folders, f => f.Kind == PluginPatchSourceKind.ThirdParty);
            Assert.Contains(surge.Folders, f => f.Kind == PluginPatchSourceKind.User);
        }

        [Fact]
        public void ScanFindsFilesGroupsByFolderAndSkipsMissingRoots()
        {
            string root = Path.Combine(Path.GetTempPath(), $"zylafaun-patch-test-{Guid.NewGuid():N}");
            string factory = Path.Combine(root, "factory");
            string user = Path.Combine(root, "user");
            try
            {
                Directory.CreateDirectory(Path.Combine(factory, "Pads"));
                Directory.CreateDirectory(Path.Combine(factory, "Keys", "Nested"));
                Directory.CreateDirectory(user);
                File.WriteAllText(Path.Combine(factory, "Pads", "Alpha.fxp"), "");
                File.WriteAllText(Path.Combine(factory, "Keys", "Nested", "Beta.fxp"), "");
                File.WriteAllText(Path.Combine(factory, "Pads", "NotAPatch.txt"), "");
                File.WriteAllText(Path.Combine(user, "Mine.fxp"), "");

                var plugin = new PluginPatchPlugin("Test", "test.clap", new[]
                {
                    new PluginPatchFolder(factory, PluginPatchSourceKind.Factory),
                    new PluginPatchFolder(Path.Combine(root, "absent"),
                                          PluginPatchSourceKind.ThirdParty),
                    new PluginPatchFolder(user, PluginPatchSourceKind.User),
                }, ".fxp");

                var records = PluginPatchCatalog.Scan(plugin);

                Assert.Equal(3, records.Count); // the .txt is excluded, absent folder skipped

                var alpha = records.Single(r => r.DisplayName == "Alpha");
                Assert.Equal("Pads", alpha.Category);
                Assert.Equal(PluginPatchSourceKind.Factory, alpha.Source);
                Assert.True(File.Exists(alpha.FullPath));

                // Nested folders group to the TOP folder under the scanned root.
                var beta = records.Single(r => r.DisplayName == "Beta");
                Assert.Equal("Keys", beta.Category);

                // A file directly in a scanned root takes the kind's name.
                var mine = records.Single(r => r.DisplayName == "Mine");
                Assert.Equal("User", mine.Category);
                Assert.Equal(PluginPatchSourceKind.User, mine.Source);

                // Ordering: factory records precede user records.
                Assert.True(records.IndexOf(alpha) < records.IndexOf(mine));
            }
            finally
            {
                try { Directory.Delete(root, recursive: true); } catch { }
            }
        }

        [Fact]
        public void ScanOfTheInstalledSurgeLibraryFindsTheFactoryPatches()
        {
            var surge = PluginPatchCatalog.Registry[0];
            if (!Directory.Exists(surge.Folders[0].Path)) return; // machine without Surge

            var records = PluginPatchCatalog.Scan(surge);
            Assert.True(records.Count > 100,
                $"expected the factory library's hundreds of patches, found {records.Count}");
            Assert.Contains(records, r => r.Category == "MPE");
        }
    }
}
