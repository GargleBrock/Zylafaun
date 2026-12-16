using System.Collections.Generic;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Settings;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D552 sixth amendment (his words 2026-12-11: "The alto should really have a C clef, but
    /// some people have problems with that. Can we make that an option in settings?"): the
    /// Settings window's box "Alto voices in the alto clef" is kept by name, off as shipped.
    /// </summary>
    public class AltoClefChoiceTests
    {
        [Fact]
        public void TheBox_IsKeptByName_AndAFileWithoutItLeavesItOff()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "zylafaun-alto-clef-" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(folder);
            try
            {
                var store = new SharedSettingsStore(System.IO.Path.Combine(folder, "settings.json"));
                store.Save(new SharedSettings { AltoVoiceInAltoClef = true });
                Assert.Contains("\"AltoVoiceInAltoClef\": true", System.IO.File.ReadAllText(store.SettingsPath).Replace("\":true", "\": true"));
                Assert.True(store.Load().AltoVoiceInAltoClef);

                var plain = new SharedSettingsStore(System.IO.Path.Combine(folder, "plain.json"));
                System.IO.File.WriteAllText(plain.SettingsPath, "{ \"DefaultVelocity\": 80 }");
                Assert.False(plain.Load().AltoVoiceInAltoClef);
            }
            finally
            {
                try { System.IO.Directory.Delete(folder, recursive: true); } catch { }
            }
        }
    }

    /// <summary>
    /// D552 sixth amendment: the Notation's clefs (<see cref="StaffClefs"/>) follow the box in
    /// force, and a change is announced. The choice is one value for the whole program, so
    /// this runs alone.
    /// </summary>
    [Collection(PianoRollWindowAloneCollection.Name)]
    public class AltoClefChoiceInForceTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        [Fact]
        public void TheAltosStaff_FollowsTheBox_AndAChangeIsAnnounced()
        {
            // The Alto of "ByLengthPitchTogether Ionian seed 1", D3 to E4.
            int[][] lines = { new[] { 50, 52, 53, 55 }, new[] { 57, 59, 60, 62 }, new[] { 64, 60, 57, 55 } };
            var measures = new List<Measure>();
            for (int i = 0; i < lines.Length; i++)
            {
                var m = new Measure(i + 1, 2) { StartTime = (ulong)i * 4 * Q };
                var bar = new ChannelBar_Voice(1, i + 1);
                for (int b = 0; b < lines[i].Length; b++)
                    bar.AddEventDirect(new ZyNote((ulong)b * Q, Q, lines[i][b], 80, 0, EventSourceKind.Generated));
                m.SetChannelBar(1, bar);
                measures.Add(m);
            }
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var md = comp.GetChannelMetadata(1)!;
            md.Name = "Alto";

            int announced = 0;
            void OnChanged(object? s, System.EventArgs e) => announced++;
            AltoClefChoice.Set(false);
            AltoClefChoice.Changed += OnChanged;
            try
            {
                Assert.Equal(ClefType.TrebleG_OctaveDown, new StaffClefs(measures, 1, md).At(0));

                AltoClefChoice.Set(true);
                Assert.Equal(1, announced);
                Assert.Equal(ClefType.AltoC, new StaffClefs(measures, 1, md).At(0));
                Assert.Equal(ClefType.AltoC, new StaffClefs(measures, 1, md).At(measures[2].StartTime));

                AltoClefChoice.Set(true);   // the same again: nothing to announce
                Assert.Equal(1, announced);

                md.Name = "Soprano";   // the box acts on altos only
                Assert.Equal(ClefType.TrebleG_OctaveDown, new StaffClefs(measures, 1, md).At(0));
            }
            finally
            {
                AltoClefChoice.Changed -= OnChanged;
                AltoClefChoice.Set(false);
                AltoClefChoice.ResetForTests();
            }
        }
    }
}
