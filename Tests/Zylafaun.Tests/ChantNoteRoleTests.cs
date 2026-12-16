using System.Collections.Immutable;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Services.Generators.GregorianChant.NoteRoles;
using CounterpointRole = Zylafaun.Services.Generators.Counterpoint.NoteRoles.CounterpointNoteRole;
using DissonanceRole = Zylafaun.Services.Generators.Counterpoint.NoteRoles.DissonanceRole;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The chant half of the D124 role registry (drafted 2026-08-26):
    /// ChantNoteRole packs and reads the payload bytes, the vocabulary guard
    /// refuses foreign records, and SchematicProcessor mints a role for every
    /// emitted entry from what the schematic knows.
    /// </summary>
    public class ChantNoteRoleTests
    {
        [Fact]
        public void Make_Read_RoundTripsEveryField()
        {
            var record = ChantNoteRole.Make(
                noteFlags: ChantNoteFlags.CadenceFinal | ChantNoteFlags.StartOfWord | ChantNoteFlags.MelodyPeak,
                origin: ChantNoteOrigin.CorpusFragment,
                cadentialRole: CadentialEventRole.Terminatio,
                isRepercussionRepetition: true,
                formulaPosition: 3,
                function: ChantMelodicFunction.CadenceTone);

            Assert.Equal(RoleVocabulary.Chant, record.Vocabulary);

            var view = ChantNoteRole.Read(record);
            Assert.NotNull(view);
            Assert.Equal(
                ChantNoteFlags.CadenceFinal | ChantNoteFlags.StartOfWord | ChantNoteFlags.MelodyPeak,
                view.Value.NoteFlags);
            Assert.Equal(ChantNoteOrigin.CorpusFragment, view.Value.Origin);
            Assert.Equal(CadentialEventRole.Terminatio, view.Value.CadentialRole);
            Assert.True(view.Value.IsRepercussionRepetition);
            Assert.Equal(3, view.Value.FormulaPosition);
            Assert.Equal(ChantMelodicFunction.CadenceTone, view.Value.Function);
        }

        [Fact]
        public void Make_Defaults_ReadAsNoneStates()
        {
            var view = ChantNoteRole.Read(ChantNoteRole.Make());
            Assert.NotNull(view);
            Assert.Equal(ChantNoteFlags.None, view.Value.NoteFlags);
            Assert.Equal(ChantNoteOrigin.Unknown, view.Value.Origin);
            Assert.Null(view.Value.CadentialRole);
            Assert.False(view.Value.IsRepercussionRepetition);
            Assert.Equal(0, view.Value.FormulaPosition);
            Assert.Equal(ChantMelodicFunction.FreeTone, view.Value.Function);
        }

        [Fact]
        public void Make_SurvivesThePackedRoundTrip()
        {
            var record = ChantNoteRole.Make(
                noteFlags: ChantNoteFlags.CadenceTenor | ChantNoteFlags.Quilisma,
                origin: ChantNoteOrigin.FormulaMemoryReplay,
                cadentialRole: CadentialEventRole.Mediatio,
                formulaPosition: 7,
                function: ChantMelodicFunction.RecitationTone);

            var restored = NoteRoleRecord.FromPacked(record.Packed);
            Assert.Equal(record, restored);

            var view = ChantNoteRole.Read(restored);
            Assert.NotNull(view);
            Assert.Equal(ChantNoteFlags.CadenceTenor | ChantNoteFlags.Quilisma, view.Value.NoteFlags);
            Assert.Equal(CadentialEventRole.Mediatio, view.Value.CadentialRole);
        }

        [Fact]
        public void VocabularyGuards_RefuseForeignRecords()
        {
            var chant = ChantNoteRole.Make(origin: ChantNoteOrigin.StochasticWalker);
            var counterpoint = CounterpointRole.Make(DissonanceRole.PassingTone);

            Assert.Null(ChantNoteRole.Read(counterpoint));
            Assert.Null(CounterpointRole.Read(chant));
            Assert.Null(ChantNoteRole.Read(NoteRoleRecord.Untagged));
        }

        [Fact]
        public void FormulaPosition_ClampsToOneByte()
        {
            var view = ChantNoteRole.Read(ChantNoteRole.Make(formulaPosition: 999));
            Assert.NotNull(view);
            Assert.Equal(255, view.Value.FormulaPosition);
        }

        [Fact]
        public void ZyAMNote_Clone_CarriesTheRole()
        {
            var role = ChantNoteRole.Make(origin: ChantNoteOrigin.CorpusWordQuery);
            var note = new ZyAMNote(0UL, 10UL, 62) { Role = role };
            var clone = (ZyAMNote)note.Clone();
            Assert.Equal(role, clone.Role);
        }

        [Fact]
        public void SchematicProcessor_MintsRoles_FromSchematicKnowledge()
        {
            // A four-degree word: a tristropha on the first degree, an authored
            // cadence-formula region starting at structural index 2, and a
            // final-cadence flag on the last note. Expanded, the entries are
            // six: structural [0,0,0,1,2,3], attack sub-index [0,1,2,0,0,0].
            var schematic = new ChantSchematic
            {
                Degrees = [4, 2, 1, 0],
                NoteFlags =
                [
                    ChantNoteFlags.StartOfWord, ChantNoteFlags.None,
                    ChantNoteFlags.None, ChantNoteFlags.CadenceFinal
                ],
                RepercussionCounts = [3, 1, 1, 1],
                Mode = 1,
                FinalisMidi = 62,
                SupplyRoute = ChantNoteOrigin.StochasticWalker,
                CellRegionStart = 2,
                CadentialRole = CadentialEventRole.Terminatio
            };

            var processor = new SchematicProcessor { Length = 3840, TargetChannel = 0 };
            processor.Process(schematic);

            Assert.NotNull(processor.Output);
            var entries = processor.Output!.Entries;
            Assert.Equal(6, entries.Length);

            ChantNoteRole ViewOf(int i)
            {
                var view = ChantNoteRole.Read(entries[i].Role);
                Assert.NotNull(view);
                return view!.Value;
            }

            // The tristropha: first sounding is the skeleton pitch, the two
            // tails are repetitions; all three sit in the approach region.
            Assert.False(ViewOf(0).IsRepercussionRepetition);
            Assert.True(ViewOf(1).IsRepercussionRepetition);
            Assert.True(ViewOf(2).IsRepercussionRepetition);
            Assert.Equal(ChantNoteOrigin.StochasticWalker, ViewOf(0).Origin);
            Assert.Equal(ChantNoteOrigin.StochasticWalker, ViewOf(3).Origin);
            Assert.Equal(0, ViewOf(3).FormulaPosition);

            // The authored formula region: origin flips to AuthoredCell and
            // the 1-based position counts from the region start.
            Assert.Equal(ChantNoteOrigin.AuthoredCell, ViewOf(4).Origin);
            Assert.Equal(1, ViewOf(4).FormulaPosition);
            Assert.Equal(ChantNoteOrigin.AuthoredCell, ViewOf(5).Origin);
            Assert.Equal(2, ViewOf(5).FormulaPosition);

            // The cadence arrival: function, cadential standing, and the flag
            // itself all ride the record; non-cadential notes carry no standing.
            Assert.Equal(ChantMelodicFunction.CadenceTone, ViewOf(5).Function);
            Assert.Equal(CadentialEventRole.Terminatio, ViewOf(5).CadentialRole);
            Assert.True((ViewOf(5).NoteFlags & ChantNoteFlags.CadenceFinal) != 0);
            Assert.Null(ViewOf(0).CadentialRole);
        }
    }
}
