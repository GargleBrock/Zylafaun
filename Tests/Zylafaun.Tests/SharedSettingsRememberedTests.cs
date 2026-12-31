using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Xunit;
using Zylafaun.Services.Settings;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling D619 (2026-12-31, his "Settings in the Inspector should be remembered from run to run"):
/// a save writes only what was changed, so no window and no other copy of the program undoes a
/// setting. Each test has a settings file of its own.
/// </summary>
public sealed class SharedSettingsRememberedTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "Zylafaun.Settings." + Guid.NewGuid().ToString("N"));
    private readonly string _file;

    public SharedSettingsRememberedTests() => _file = Path.Combine(_folder, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private JsonObject InTheFile() => JsonNode.Parse(File.ReadAllText(_file))!.AsObject();

    [Fact]
    public void A_window_that_saves_later_does_not_undo_a_setting_made_in_the_Inspector()
    {
        new SharedSettingsStore(_file).Save(new SharedSettings());
        var windowStore = new SharedSettingsStore(_file);
        SharedSettings heldByAWindow = windowStore.Load();

        var inspector = new SharedSettingsStore(_file);
        SharedSettings settings = inspector.Load();
        settings.StoreDerivedAnnotations = true;
        inspector.Save(settings);

        heldByAWindow.DefaultVelocity = 91;
        windowStore.Save(heldByAWindow);

        SharedSettings nextRun = new SharedSettingsStore(_file).Load();
        Assert.True(nextRun.StoreDerivedAnnotations);
        Assert.Equal(91, nextRun.DefaultVelocity);
    }

    [Fact]
    public void A_setting_can_be_changed_and_changed_back()
    {
        var store = new SharedSettingsStore(_file);
        SharedSettings settings = store.Load();
        settings.StoreDerivedAnnotations = true;
        store.Save(settings);
        Assert.True(new SharedSettingsStore(_file).Load().StoreDerivedAnnotations);
        settings.StoreDerivedAnnotations = false;
        store.Save(settings);
        Assert.False(new SharedSettingsStore(_file).Load().StoreDerivedAnnotations);
    }

    [Fact]
    public void A_setting_this_copy_does_not_know_stays_in_the_file()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(_file, """{ "ASettingOfANewerCopy": { "On": true }, "DefaultVelocity": 70 }""");
        var store = new SharedSettingsStore(_file);
        SharedSettings settings = store.Load();
        settings.DefaultVelocity = 71;
        store.Save(settings);
        Assert.True((bool)InTheFile()["ASettingOfANewerCopy"]!["On"]!);
        Assert.Equal(71, (int)InTheFile()["DefaultVelocity"]!);
    }

    [Fact]
    public void A_file_that_cannot_be_read_is_kept_beside_the_new_one()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(_file, "{ \"StoreDerivedAnnotations\": tr");
        var store = new SharedSettingsStore(_file);
        SharedSettings settings = store.Load();
        settings.DefaultVelocity = 71;
        store.Save(settings);
        Assert.Equal(71, new SharedSettingsStore(_file).Load().DefaultVelocity);
        Assert.Equal("{ \"StoreDerivedAnnotations\": tr", File.ReadAllText(_file + ".unreadable"));
    }

    [Fact]
    public void Copies_that_save_at_the_same_time_keep_each_others_settings_and_never_read_half_a_file()
    {
        new SharedSettingsStore(_file).Save(new SharedSettings { DefaultVelocity = 33 });
        Action<SharedSettings, int>[] copies =
        {
            (s, n) => s.DefaultProgram = n, (s, n) => s.ChantBasePitch = n,
            (s, n) => s.ChantNoteDurationMs = n, (s, n) => s.NewCompositionVelocityCeiling = n,
        };
        Parallel.ForEach(copies, new ParallelOptions { MaxDegreeOfParallelism = copies.Length }, set =>
        {
            for (int n = 1; n <= 25; n++)
            {
                var store = new SharedSettingsStore(_file);
                SharedSettings settings = store.Load();
                Assert.Equal(33, settings.DefaultVelocity);   // the default, 80, would mean a file half read
                set(settings, n);
                store.Save(settings);
            }
        });
        SharedSettings after = new SharedSettingsStore(_file).Load();
        Assert.Equal((25, 25, 25, 25), (after.DefaultProgram, after.ChantBasePitch, after.ChantNoteDurationMs, after.NewCompositionVelocityCeiling));
        Assert.Empty(Directory.EnumerateFiles(_folder, "*.next"));
    }
}
