using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>
/// The D124 note-role record and provenance pair, Stage A: the 8-byte struct
/// (layout A), the counterpoint accessor view, the ZyNote fields, and the
/// composition-file round trip. The encodings pinned here are part of the
/// saved-file format — a failure means saved compositions break.
/// </summary>
public class NoteRoleRecordTests
{
    // ── The record itself ────────────────────────────────────────────────────

    [Fact]
    public void Default_IsUntagged_AndPacksToZero()
    {
        var record = default(NoteRoleRecord);
        Assert.True(record.IsUntagged);
        Assert.Equal(NoteRoleRecord.Untagged, record);
        Assert.Equal(0UL, record.Packed);
    }

    [Fact]
    public void Packed_RoundTrips_EveryByteInLittleEndianOrder()
    {
        var record = new NoteRoleRecord(
            RoleVocabulary.Counterpoint, CoarseRole: 0x11, Flags: 0x22,
            B3: 0x33, B4: 0x44, B5: 0x55, B6: 0x66, B7: 0x77);

        // Byte 0 (the discriminator) sits in the LOWEST bits — the ruled
        // byte order, pinned so a saved number never changes meaning.
        Assert.Equal(0x7766554433221102UL, record.Packed);
        Assert.Equal(record, NoteRoleRecord.FromPacked(record.Packed));
    }

    // ── The counterpoint view (layout A) ─────────────────────────────────────

    [Fact]
    public void CounterpointView_RefusesAnotherVocabularysRecord()
    {
        Assert.Null(CounterpointNoteRole.Read(NoteRoleRecord.Untagged));
        Assert.Null(CounterpointNoteRole.Read(new NoteRoleRecord(
            RoleVocabulary.Chant, 0, 0, 1, 2, 3, 4, 5)));
    }

    [Fact]
    public void Make_ThenRead_ReturnsEveryFieldExactly()
    {
        var record = CounterpointNoteRole.Make(
            dissonance: DissonanceRole.Suspension76,
            cadence: CadenceRole.Cantizans,
            device: CadenceDevice.Suspension,
            figure: FigureKind.Soggetto,
            figureIndex: 300);

        var view = CounterpointNoteRole.Read(record);
        Assert.NotNull(view);
        Assert.Equal(DissonanceRole.Suspension76, view!.Value.Dissonance);
        Assert.Equal(CadenceRole.Cantizans, view.Value.Cadence);
        Assert.Equal(CadenceDevice.Suspension, view.Value.Device);
        Assert.Equal(FigureKind.Soggetto, view.Value.Figure);
        Assert.Equal(300, view.Value.FigureIndex); // needs both index bytes
    }

    [Fact]
    public void Make_NoneStates_ReadBackAsNulls()
    {
        var view = CounterpointNoteRole.Read(
            CounterpointNoteRole.Make(dissonance: DissonanceRole.Unlicensed));
        Assert.NotNull(view);
        Assert.Equal(DissonanceRole.Unlicensed, view!.Value.Dissonance);
        Assert.Null(view.Value.Cadence);   // nibble 0 = no cadence role
        Assert.Null(view.Value.Figure);    // byte 0 = no figure membership
    }

    [Fact]
    public void LayoutA_PersistedEncodings_ArePinned()
    {
        // CadenceRole rides the LOW nibble of B4 as value+1; CadenceDevice the
        // HIGH nibble raw; FigureKind is B5 as value+1; the figure index is
        // B6 | B7<<8. These numbers are the saved format — never re-pack.
        var record = CounterpointNoteRole.Make(
            dissonance: DissonanceRole.PassingTone,
            cadence: CadenceRole.StepClose,          // 3 → nibble 4
            device: CadenceDevice.Suspension,        // 1 → high nibble 1
            figure: FigureKind.InteriorSegment,      // 3 → B5 = 4
            figureIndex: 0x0201);

        Assert.Equal((byte)RoleVocabulary.Counterpoint, (byte)record.Vocabulary);
        Assert.Equal((byte)1, record.B3);
        Assert.Equal((byte)0x14, record.B4);
        Assert.Equal((byte)4, record.B5);
        Assert.Equal((byte)0x01, record.B6);
        Assert.Equal((byte)0x02, record.B7);
    }

    // ── The provenance pair ──────────────────────────────────────────────────

    [Fact]
    public void Provenance_DefaultHasNoSource_RelationCarriesTheState()
    {
        Assert.False(NoteProvenance.None.HasSource);
        Assert.False(default(NoteProvenance).HasSource);
        Assert.True(new NoteProvenance(0, SourceRelationKind.Identical).HasSource);
    }

    // ── VoiceEvent carriage ──────────────────────────────────────────────────

    [Fact]
    public void VoiceEvent_ThreeArgumentForm_IsUntaggedAndEqualsItsOldSelf()
    {
        var plain = new VoiceEvent(0, 480, 62);
        Assert.True(plain.Role.IsUntagged);
        Assert.False(plain.Provenance.HasSource);
        Assert.Equal(plain, new VoiceEvent(0, 480, 62));
    }

    // ── ZyNote + the composition file round trip ─────────────────────────────

    [Fact]
    public void ZyNote_RoleAndProvenance_SurviveTheDtoRoundTrip()
    {
        var note = new ZyNote(0L, 480L, 62)
        {
            Role = CounterpointNoteRole.Make(
                dissonance: DissonanceRole.Suspension43,
                cadence: CadenceRole.Basizans),
            Provenance = new NoteProvenance(7, SourceRelationKind.Transposed),
        };

        var dto = CompositionMapper.ToDto(note);
        Assert.Equal(note.Role.Packed, dto.NoteRole);
        Assert.Equal(7, dto.RoleSourceIndex);
        Assert.Equal((byte)SourceRelationKind.Transposed, dto.RoleSourceRelation);

        var back = Assert.IsType<ZyNote>(CompositionMapper.FromDto(dto));
        Assert.Equal(note.Role, back.Role);
        Assert.Equal(note.Provenance, back.Provenance);
    }

    [Fact]
    public void ZyNote_Untagged_WritesNoRoleFields_AndLegacyDtoLoadsUntagged()
    {
        var dto = CompositionMapper.ToDto(new ZyNote(0L, 480L, 62));
        Assert.Null(dto.NoteRole);           // omitted, not zero
        Assert.Null(dto.RoleSourceIndex);
        Assert.Null(dto.RoleSourceRelation);

        // A pre-D124 file has no such fields at all: the null path IS the
        // legacy path, and it must land on the untagged defaults.
        var back = Assert.IsType<ZyNote>(CompositionMapper.FromDto(dto));
        Assert.True(back.Role.IsUntagged);
        Assert.False(back.Provenance.HasSource);
    }

    [Fact]
    public void ZyNote_Clone_CarriesRoleAndProvenance()
    {
        var note = new ZyNote(0L, 480L, 62)
        {
            Role = CounterpointNoteRole.Make(dissonance: DissonanceRole.Cambiata),
            Provenance = new NoteProvenance(3, SourceRelationKind.Elaborated),
        };
        var clone = Assert.IsType<ZyNote>(note.Clone());
        Assert.Equal(note.Role, clone.Role);
        Assert.Equal(note.Provenance, clone.Provenance);
    }
}
