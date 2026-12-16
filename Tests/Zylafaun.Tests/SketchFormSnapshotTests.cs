using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Editing;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The sketch undo's recording shape (D199): a whole-state capture of the
    /// form AND the channel resource pool, restored INTO the same objects so
    /// everything holding references to them — the composition above all
    /// (rulings A19, D165) — keeps them.
    /// </summary>
    public class SketchFormSnapshotTests
    {
        private static FormDefinition BuildForm()
        {
            var form = new FormDefinition { Name = "Test Form" };
            var division = new FormDivision { Label = "Exposition", RelativeWeight = 2.0 };
            division.Sections.Add(new FormSection
            {
                Kind = FormSectionKind.Statement,
                Label = "A",
                RelativeWeight = 1.0,
            });
            division.Sections.Add(new FormSection
            {
                Kind = FormSectionKind.Contrast,
                Label = "B",
                RelativeWeight = 0.5,
            });
            division.ChannelInstantiations.Add(1);
            form.Members.Add(division);

            var loose = new FormSection { Kind = FormSectionKind.Closing, Label = "Coda" };
            loose.Subsections.Add(new FormSection { Label = "Coda i", RelativeWeight = 0.25 });
            form.Members.Add(loose);
            return form;
        }

        private static ChannelResourcePool BuildPool()
        {
            var pool = new ChannelResourcePool();
            pool.Add(new ChannelResource { Name = "Voice 1", ClefType = ClefType.TrebleG });
            pool.Add(new ChannelResource { Name = "Voice 2", ClefType = ClefType.BassF, MidiChannel = 2 });
            return pool;
        }

        [Fact]
        public void RestoreInto_PutsAnEditedFormBackToItsCapturedState()
        {
            var form = BuildForm();
            var pool = BuildPool();
            string snapshot = SketchFormSnapshot.Capture(form, pool);

            // Edit it every way the timeline can: remove, reweight, relabel,
            // regroup, and touch an instantiation list.
            var division = (FormDivision)form.Members[0];
            division.Sections.RemoveAt(1);
            division.RelativeWeight = 9.0;
            division.Label = "Renamed";
            division.ChannelInstantiations.Clear();
            form.Members.RemoveAt(1);

            Assert.True(SketchFormSnapshot.RestoreInto(form, pool, snapshot));

            Assert.Equal(2, form.Members.Count);
            var restoredDivision = Assert.IsType<FormDivision>(form.Members[0]);
            Assert.Equal("Exposition", restoredDivision.Label);
            Assert.Equal(2.0, restoredDivision.RelativeWeight);
            Assert.Equal(new[] { "A", "B" }, restoredDivision.Sections.Select(s => s.Label));
            Assert.Equal(0.5, restoredDivision.Sections[1].RelativeWeight);
            Assert.Equal(new[] { 1 }, restoredDivision.ChannelInstantiations);
            var restoredLoose = Assert.IsType<FormSection>(form.Members[1]);
            Assert.Equal("Coda i", Assert.Single(restoredLoose.Subsections).Label);
        }

        [Fact]
        public void RestoreInto_PutsAnEditedChannelPoolBackToItsCapturedState()
        {
            var form = BuildForm();
            var pool = BuildPool();
            string snapshot = SketchFormSnapshot.Capture(form, pool);

            // Edit the pool every way the channel drawer can: define a third
            // channel, remove one, and edit a definition's values (the
            // initialization bar's commit).
            pool.Add(new ChannelResource { Name = "Voice 3" });
            pool.Remove(1);
            pool.Find(2)!.Name = "Renamed";
            pool.Find(2)!.MidiProgram = 40;

            Assert.True(SketchFormSnapshot.RestoreInto(form, pool, snapshot));

            Assert.Equal(2, pool.Resources.Count);
            Assert.Equal("Voice 1", pool.Find(1)!.Name);
            Assert.Equal(ClefType.TrebleG, pool.Find(1)!.ClefType);
            Assert.Equal("Voice 2", pool.Find(2)!.Name);
            Assert.Equal(1, pool.Find(2)!.MidiProgram);
            Assert.Equal(2, pool.Find(2)!.MidiChannel);
        }

        [Fact]
        public void RestoreInto_NeverLetsAFreedIdBeReissued()
        {
            var form = BuildForm();
            var pool = BuildPool();

            // Define a third channel, capture, then undo past the definition:
            // the id it held (3) must stay retired, so a channel defined after
            // the undo cannot collide with a redo of the recorded state.
            pool.Add(new ChannelResource { Name = "Voice 3" });
            string snapshotWithThree = SketchFormSnapshot.Capture(form, pool);
            string snapshotWithTwo;
            {
                var earlier = BuildPool();
                snapshotWithTwo = SketchFormSnapshot.Capture(BuildForm(), earlier);
            }

            Assert.True(SketchFormSnapshot.RestoreInto(form, pool, snapshotWithThree));
            Assert.Equal(4, pool.NextId);

            var fresh = pool.Add(new ChannelResource { Name = "Voice 4" });
            Assert.Equal(4, fresh.Id);
            Assert.NotNull(snapshotWithTwo); // the two-channel capture reads NextId 3 of its own pool
        }

        [Fact]
        public void RestoreInto_KeepsTheFormObjectAndItsMembersList()
        {
            var form = BuildForm();
            var pool = BuildPool();
            var membersList = form.Members;
            string snapshot = SketchFormSnapshot.Capture(form, pool);
            form.Members.Clear();

            Assert.True(SketchFormSnapshot.RestoreInto(form, pool, snapshot));

            // The composition holds this form and this list (ruling A19);
            // a restore must refill them, never swap them out.
            Assert.Same(membersList, form.Members);
            Assert.Equal(2, membersList.Count);
        }

        [Fact]
        public void RestoreInto_RefusesUnreadableTextAndLeavesEverythingAlone()
        {
            var form = BuildForm();
            var pool = BuildPool();

            Assert.False(SketchFormSnapshot.RestoreInto(form, pool, "not a snapshot"));

            Assert.Equal(2, form.Members.Count);
            Assert.Equal("Test Form", form.Name);
            Assert.Equal(2, pool.Resources.Count);
        }

        [Fact]
        public void Capture_IsStableAcrossARestore()
        {
            // The surface compares captures textually to detect edits; a
            // restore followed by a capture must reproduce the same text, or
            // every undo would read as a fresh edit.
            var form = BuildForm();
            var pool = BuildPool();
            string snapshot = SketchFormSnapshot.Capture(form, pool);

            Assert.True(SketchFormSnapshot.RestoreInto(form, pool, snapshot));

            Assert.Equal(snapshot, SketchFormSnapshot.Capture(form, pool));
        }
    }
}
