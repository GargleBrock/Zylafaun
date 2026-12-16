using System;
using System.IO;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Settings;

namespace Zylafaun.Tests;

/// <summary>
/// Verifies the Solesmes rhythm parameter snapshot survives the SharedSettings
/// JSON round-trip. SolesmesParameters is a record with init-only properties, so
/// System.Text.Json must construct it via its implicit parameterless constructor
/// and set each property — a silent failure here would quietly break the
/// SolesmesRhythmTuningDialog's global persistence.
/// </summary>
public class SolesmesRhythmPersistenceTests
{
    [Fact]
    public void SolesmesRhythm_RoundTripsThroughSharedSettings()
    {
        var path = Path.Combine(Path.GetTempPath(), $"zyla-solesmes-{Guid.NewGuid():N}.json");
        try
        {
            var tuned = SolesmesParameters.Default with
            {
                EnableIctusGrouping = true,
                IctusGroupingStrength = 0.73,
                BinaryTernaryBias = 0.62,
                IctusTouchWeight = 1.18,
                IctusUndulation = 1.09,
                IctusFromCadence = false,
                EpisemaFactor = 1.42,
                CadenceFinalWeight = 1.95,
                EnableMoraVocis = false,
                MoraVocisMinRatio = 2.1,
                EnableContourShaping = false,
                ArsisShortening = 0.71,
                ContourMinRunLength = 4,
                SmoothingStrength = 0.33
            };

            var store = new SharedSettingsStore(path);
            var settings = store.Load();
            settings.SolesmesRhythm = tuned;
            store.Save(settings);

            var reloaded = new SharedSettingsStore(path).Load().SolesmesRhythm;

            Assert.NotNull(reloaded);
            Assert.Equal(tuned, reloaded); // record value-equality covers every knob
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void SolesmesRhythm_AbsentWhenNeverSaved()
    {
        var path = Path.Combine(Path.GetTempPath(), $"zyla-solesmes-{Guid.NewGuid():N}.json");
        try
        {
            // A settings file with no Solesmes snapshot deserializes to null,
            // so the dialog falls back to SolesmesParameters.Default.
            var store = new SharedSettingsStore(path);
            store.Save(store.Load());

            Assert.Null(new SharedSettingsStore(path).Load().SolesmesRhythm);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
