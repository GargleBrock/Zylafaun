using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D383 (2026-10-20): leaving an asset asks first only when it holds notes,
    /// and only when they changed since it was begun, loaded or saved.
    /// </summary>
    public class AssetLeaveGuardTests
    {
        private static InputWorkspace Blank()
        {
            var ws = new InputWorkspace(measureCount: 8);
            ws.FillChannelWithRests(ws.DefaultChannel);
            return ws;
        }

        [Fact]
        public void BlankAsset_HoldsNoSoundingEvents()
        {
            Assert.False(Blank().HoldsSoundingEvents());
        }

        [Fact]
        public void AddedNote_IsSoundingAndChangesTheFingerprint()
        {
            var ws = Blank();
            string before = ws.ContentFingerprint();
            Assert.NotNull(ws.AddNote(0UL, 60, MetricLength.Quarter));
            Assert.True(ws.HoldsSoundingEvents());
            Assert.NotEqual(before, ws.ContentFingerprint());
        }

        [Fact]
        public void Fingerprint_IsStableWhenNothingChanges_AndFollowsAPitchChange()
        {
            var ws = Blank();
            var note = ws.AddNote(0UL, 60, MetricLength.Quarter)!;
            string saved = ws.ContentFingerprint();
            Assert.Equal(saved, ws.ContentFingerprint());

            note.MidiNoteNum = 62;
            Assert.NotEqual(saved, ws.ContentFingerprint());
        }
    }
}
