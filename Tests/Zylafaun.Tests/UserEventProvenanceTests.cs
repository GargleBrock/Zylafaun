using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Serialization;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

// ─────────────────────────────────────────────────────────────────────────────
// Ruling D141, second and third amendments: every event's basic provenance is
// system-or-user (SourceKind, which existed) PLUS the altered-by-user mark
// (AlteredByUser, built here); the notification guard reports any system
// modification of the user's events — User-created or user-altered — with an
// Inspector line always and a notification window unless the Settings ▸ Other
// switch turns the window off.
// ─────────────────────────────────────────────────────────────────────────────
public class UserEventProvenanceTests
{
    private static ZyNote Note(EventSourceKind kind, bool altered = false)
    {
        var n = new ZyNote(0, ChrononTime.CHRONONS_PER_WHOLE_NOTE, 62,
            velocity: 100, channel: 0, sourceKind: kind);
        n.AlteredByUser = altered;
        return n;
    }

    [Fact]
    public void AlteredByUser_RoundTrips_AndUnalteredWritesNothing()
    {
        var altered = Note(EventSourceKind.Generated, altered: true);
        var dto = CompositionMapper.ToDto(altered);
        Assert.True(dto.AlteredByUser);

        var back = (ZyNote)CompositionMapper.FromDto(dto)!;
        Assert.True(back.AlteredByUser);

        // The common unaltered case writes no key at all, so existing rows
        // are byte-identical — and a pre-D141 file reads back unaltered.
        var plain = Note(EventSourceKind.Generated);
        Assert.Null(CompositionMapper.ToDto(plain).AlteredByUser);
        Assert.False(((ZyNote)CompositionMapper.FromDto(CompositionMapper.ToDto(plain))!).AlteredByUser);
    }

    [Fact]
    public void Clone_CarriesTheAlteredMark()
    {
        var note = Note(EventSourceKind.Generated, altered: true);
        var clone = (ZyNote)note.Clone();
        Assert.True(clone.AlteredByUser);
        Assert.Equal(EventSourceKind.Generated, clone.SourceKind);
    }

    [Fact]
    public void CountUserEvents_CountsCreatedAndAltered_NotPlainGenerated()
    {
        var events = new List<ChannelEvent>
        {
            Note(EventSourceKind.User),                      // created by the user
            Note(EventSourceKind.Generated, altered: true),  // altered by the user
            Note(EventSourceKind.Generated),                 // the system's alone
            Note(EventSourceKind.Artifact),                  // imported
        };
        Assert.Equal(2, NotificationGuard.CountUserEvents(events));
    }

    [Fact]
    public void WordSync_SpanWithAUserAlteredNote_IsNotClean()
    {
        // IsSpanClean's stated meaning is "no manual edits"; with the D141
        // mark it can finally see one — an altered span goes stale for the
        // regenerate flow instead of being rewritten in place.
        var word = new WordNode(MelodicSegmentKind.Cauda)
        {
            LastSchematic = new ChantSchematic { Degrees = ImmutableArray.Create(0, 1, 2) },
        };
        var span = new List<ZyNote>();
        for (int i = 0; i < 3; i++)
        {
            var n = Note(EventSourceKind.Generated);
            n.ProgenitorLink = new ProgenitorLink(
                Guid.NewGuid(), "w", i,
                MelodicSegmentKind.Cauda, PhraseComponentKind.Cauda);
            span.Add(n);
        }

        Assert.True(WordSurfaceSyncService.IsSpanClean(word, span));

        span[1].AlteredByUser = true;
        Assert.False(WordSurfaceSyncService.IsSpanClean(word, span));
    }

    [Fact]
    public void ConfirmSystemChange_AsksFirst_AndTheAnswerGoverns()
    {
        var asked = new List<string>();
        var oldConfirmer = NotificationGuard.Confirmer;
        var oldOverride = NotificationGuard.ConfirmSettingOverride;
        try
        {
            NotificationGuard.ConfirmSettingOverride = () => true;

            // The user says Proceed: true, one ask.
            NotificationGuard.Confirmer = m => { asked.Add(m); return true; };
            bool proceed = NotificationGuard.ConfirmSystemChange(
                "Probe process", "rewrite two notes",
                new List<ChannelEvent> { Note(EventSourceKind.User), Note(EventSourceKind.Generated) });
            Assert.True(proceed);
            Assert.Single(asked);
            Assert.Contains("Probe process", asked[0]);

            // The user says Cancel: false — the caller must not change anything.
            NotificationGuard.Confirmer = m => { asked.Add(m); return false; };
            proceed = NotificationGuard.ConfirmSystemChange(
                "Probe process", "rewrite two notes",
                new List<ChannelEvent> { Note(EventSourceKind.Generated, altered: true) });
            Assert.False(proceed);
            Assert.Equal(2, asked.Count);

            // The switch off: proceeds without asking.
            NotificationGuard.ConfirmSettingOverride = () => false;
            proceed = NotificationGuard.ConfirmSystemChange(
                "Probe process", "rewrite two notes",
                new List<ChannelEvent> { Note(EventSourceKind.User) });
            Assert.True(proceed);
            Assert.Equal(2, asked.Count);

            // Nothing of the user's affected: proceeds silently.
            NotificationGuard.ConfirmSettingOverride = () => true;
            proceed = NotificationGuard.ConfirmSystemChange(
                "Probe process", "rewrite two notes",
                new List<ChannelEvent> { Note(EventSourceKind.Generated) });
            Assert.True(proceed);
            Assert.Equal(2, asked.Count);
        }
        finally
        {
            NotificationGuard.Confirmer = oldConfirmer;
            NotificationGuard.ConfirmSettingOverride = oldOverride;
        }
    }

    [Fact]
    public void DynamicsApply_CancelWritesNothing_ProceedWrites()
    {
        var oldConfirmer = NotificationGuard.Confirmer;
        var oldOverride = NotificationGuard.ConfirmSettingOverride;
        try
        {
            NotificationGuard.ConfirmSettingOverride = () => true;
            var altered = Note(EventSourceKind.Generated, altered: true);
            int velocityBefore = altered.Velocity;
            var writes = new List<(ulong Start, double Velocity01)> { (altered.AbsoluteStartTime, 0.25) };

            NotificationGuard.Confirmer = _ => false;
            bool applied = Services.ChantStudio.VelocityEnvelopeComposer.ApplyWrites(
                new List<ChannelEvent> { altered }, writes);
            Assert.False(applied);
            Assert.Equal(velocityBefore, altered.Velocity);

            NotificationGuard.Confirmer = _ => true;
            applied = Services.ChantStudio.VelocityEnvelopeComposer.ApplyWrites(
                new List<ChannelEvent> { altered }, writes);
            Assert.True(applied);
            Assert.NotEqual(velocityBefore, altered.Velocity);
        }
        finally
        {
            NotificationGuard.Confirmer = oldConfirmer;
            NotificationGuard.ConfirmSettingOverride = oldOverride;
        }
    }
}
