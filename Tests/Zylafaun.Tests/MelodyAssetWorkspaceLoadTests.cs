using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.ViewModels;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests
{
    public class MelodyAssetWorkspaceLoadTests
    {
        [Fact]
        public void LoadMelodyAsset_DoesNotRenderEmptyTrailingBarBeyondTotalChronons()
        {
            RunOnStaThread(() =>
            {
                ulong whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
                var bars = ImmutableArray.CreateBuilder<ChannelBar>();

                for (int i = 0; i < 100; i++)
                {
                    var bar = new ChannelBar_Voice(0, i + 1);
                    if (i == 98)
                    {
                        var note = new ZyNote(0, ChrononTime.CHRONONS_PER_QUARTER_NOTE, 60, 80, 0, EventSourceKind.Generated)
                        {
                            AbsoluteStartTime = (ulong)i * whole
                        };
                        bar.AddEventDirect(note);
                    }

                    bars.Add(bar);
                }

                var asset = new MelodyAsset
                {
                    Bars = bars.ToImmutable(),
                    BarKind = SurfaceBarKind.Metric,
                    RhythmApproach = default,
                    ChannelKey = 0,
                    ResourceNameId = "6",
                    TotalChronons = 99 * whole
                };

                var vm = new PianoRollViewModel();
                vm.LoadMelodyAsset(asset);

                Assert.NotNull(vm.AssetWorkspace);
                Assert.Equal(99, vm.AssetWorkspace!.Measures.Count);
                Assert.Equal(99 * whole, vm.AssetWorkspace.TotalDurationChronons);
                Assert.DoesNotContain(vm.AssetWorkspace.GetAllEvents(), evt => evt.MeasureNumber == 100);
            });
        }

        [Fact]
        public void LoadMelodyAsset_ClampsFinalNoteAtTotalChrononsBoundary()
        {
            RunOnStaThread(() =>
            {
                ulong whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
                var bars = ImmutableArray.CreateBuilder<ChannelBar>();

                for (int i = 0; i < 100; i++)
                {
                    var bar = new ChannelBar_Voice(0, i + 1);
                    if (i == 98)
                    {
                        var note = new ZyNote(
                            startTime: ChrononTime.CHRONONS_PER_QUARTER_NOTE * 2,
                            duration: ChrononTime.CHRONONS_PER_QUARTER_NOTE * 2,
                            pitch: 60,
                            velocity: 80,
                            channel: 0,
                            sourceKind: EventSourceKind.Generated)
                        {
                            AbsoluteStartTime = (ulong)i * whole + ChrononTime.CHRONONS_PER_QUARTER_NOTE * 2
                        };
                        bar.AddEventDirect(note);
                    }

                    bars.Add(bar);
                }

                var asset = new MelodyAsset
                {
                    Bars = bars.ToImmutable(),
                    BarKind = SurfaceBarKind.Metric,
                    RhythmApproach = default,
                    ChannelKey = 0,
                    ResourceNameId = "6",
                    TotalChronons = 99 * whole
                };

                var vm = new PianoRollViewModel();
                vm.LoadMelodyAsset(asset);

                var loadedNote = Assert.Single(vm.AssetWorkspace!.GetAllNotes());
                Assert.Equal(99, loadedNote.MeasureNumber);
                Assert.Equal(ChrononTime.CHRONONS_PER_QUARTER_NOTE * 2, loadedNote.StartTime);
                Assert.Equal(ChrononTime.CHRONONS_PER_QUARTER_NOTE * 2, loadedNote.MetricChronons);
                Assert.Equal(99 * whole, loadedNote.AbsoluteStartTime + loadedNote.MetricChronons!.Value);
            });
        }

        [Fact]
        public void LoadMelodyAsset_PreservesPersistedLocalStartsAndDurations()
        {
            RunOnStaThread(() =>
            {
                ulong whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
                var bars = ImmutableArray.CreateBuilder<ChannelBar>();

                for (int i = 0; i < 4; i++)
                {
                    var bar = new ChannelBar_Voice(0, i + 1);
                    if (i == 1)
                    {
                        bar.AddEventDirect(new ZyNote(
                            startTime: ChrononTime.CHRONONS_PER_QUARTER_NOTE * 3,
                            duration: ChrononTime.CHRONONS_PER_EIGHTH_NOTE,
                            pitch: 60,
                            velocity: 80,
                            channel: 0,
                            sourceKind: EventSourceKind.Generated));
                    }
                    else if (i == 2)
                    {
                        bar.AddEventDirect(new ZyNote(
                            startTime: ChrononTime.CHRONONS_PER_32ND_NOTE,
                            duration: ChrononTime.CHRONONS_PER_HALF_NOTE,
                            pitch: 62,
                            velocity: 80,
                            channel: 0,
                            sourceKind: EventSourceKind.Generated));
                    }

                    bars.Add(bar);
                }

                var asset = new MelodyAsset
                {
                    Bars = bars.ToImmutable(),
                    BarKind = SurfaceBarKind.Metric,
                    RhythmApproach = default,
                    ChannelKey = 0,
                    ResourceNameId = "diagnostic",
                    TotalChronons = 4 * whole
                };

                var vm = new PianoRollViewModel();
                vm.LoadMelodyAsset(asset);

                var loadedNotes = vm.AssetWorkspace!.GetAllNotes()
                    .OrderBy(n => n.AbsoluteStartTime)
                    .ToList();

                Assert.Equal(2, loadedNotes.Count);
                Assert.Equal(2, loadedNotes[0].MeasureNumber);
                Assert.Equal(ChrononTime.CHRONONS_PER_QUARTER_NOTE * 3, loadedNotes[0].StartTime);
                Assert.Equal(ChrononTime.CHRONONS_PER_EIGHTH_NOTE, loadedNotes[0].MetricChronons);
                Assert.Equal(whole + ChrononTime.CHRONONS_PER_QUARTER_NOTE * 3, loadedNotes[0].AbsoluteStartTime);

                Assert.Equal(3, loadedNotes[1].MeasureNumber);
                Assert.Equal(ChrononTime.CHRONONS_PER_32ND_NOTE, loadedNotes[1].StartTime);
                Assert.Equal(ChrononTime.CHRONONS_PER_HALF_NOTE, loadedNotes[1].MetricChronons);
                Assert.Equal(2 * whole + ChrononTime.CHRONONS_PER_32ND_NOTE, loadedNotes[1].AbsoluteStartTime);
            });
        }

        [Fact]
        public void LoadMelodyAsset_PreservesNonstandardExactChrononDurationMetadata()
        {
            RunOnStaThread(() =>
            {
                ulong whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
                ulong exactDuration = ChrononTime.CHRONONS_PER_QUARTER_NOTE + ChrononTime.CHRONONS_PER_128TH_NOTE;

                var bar = new ChannelBar_Voice(0, 1);
                bar.AddEventDirect(new ZyNote(
                    startTime: ChrononTime.CHRONONS_PER_EIGHTH_NOTE,
                    duration: exactDuration,
                    pitch: 60,
                    velocity: 80,
                    channel: 0,
                    sourceKind: EventSourceKind.Generated));

                var asset = new MelodyAsset
                {
                    Bars = ImmutableArray.Create<ChannelBar>(bar),
                    BarKind = SurfaceBarKind.Metric,
                    RhythmApproach = default,
                    ChannelKey = 0,
                    ResourceNameId = "exact-duration-diagnostic",
                    TotalChronons = whole
                };

                var vm = new PianoRollViewModel();
                vm.LoadMelodyAsset(asset);

                var loadedNote = Assert.Single(vm.AssetWorkspace!.GetAllNotes());
                Assert.Equal(ChrononTime.CHRONONS_PER_EIGHTH_NOTE, loadedNote.StartTime);
                Assert.Equal(exactDuration, loadedNote.MetricChronons);
                Assert.NotNull(loadedNote.WrittenValue);
            });
        }

        [Fact]
        public void DisplayDurations_DoNotTruncateNotesAtGeneratedFillerEvents()
        {
            RunOnStaThread(() =>
            {
                ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
                ulong half = ChrononTime.CHRONONS_PER_HALF_NOTE;

                var note = new ZyNote(0, half, 60, 80, 0, EventSourceKind.Generated)
                {
                    AbsoluteStartTime = 0
                };

                var filler = new ZyRest(quarter, quarter, 0, EventSourceKind.Generated)
                {
                    AbsoluteStartTime = quarter
                };

                var durations = InvokeBuildMonophonicDisplayDurations(new ChannelEvent[] { note, filler });

                Assert.Equal(half, durations[note]);
            });
        }

        /// <summary>
        /// REWRITTEN for ruling D143 (2026-08-11). It used to assert the opposite —
        /// that a tied chain is drawn as ONE rectangle, the head carrying the whole
        /// chain's width and every continuation given width ZERO. That is exactly
        /// what his seed-1001 report exposed: a continuation with width zero gets no
        /// rectangle at all, so it cannot be clicked, and the Event Data dialog
        /// showed the head twice. D143 rules that each segment is a real event,
        /// separately selectable, inspectable and deletable, so each is drawn at its
        /// own length. The tie stays visible through D110's end caps.
        /// </summary>
        [Fact]
        public void DisplayDurations_DrawEachTiedSegmentAtItsOwnLength()
        {
            RunOnStaThread(() =>
            {
                ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
                ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
                ulong half = ChrononTime.CHRONONS_PER_HALF_NOTE;

                var first = new ZyNote(quarter * 3, quarter, 60, 80, 0, EventSourceKind.Generated)
                {
                    AbsoluteStartTime = quarter * 3
                };
                first.Tie = TieFlags.Right;

                var second = new ZyNote(0, eighth, 60, 80, 0, EventSourceKind.Generated)
                {
                    AbsoluteStartTime = ChrononTime.CHRONONS_PER_WHOLE_NOTE
                };
                second.Tie = TieFlags.Both;

                var third = new ZyNote(eighth, eighth, 60, 80, 0, EventSourceKind.Generated)
                {
                    AbsoluteStartTime = ChrononTime.CHRONONS_PER_WHOLE_NOTE + eighth
                };
                third.Tie = TieFlags.Left;

                var durations = InvokeBuildMonophonicDisplayDurations(new ChannelEvent[] { first, second, third });

                // Each segment keeps its own stored length, so each gets a rectangle
                // of its own and can be reached: quarter, eighth, eighth — which is
                // still the same half-note of sound, drawn end to end.
                Assert.Equal(quarter, durations[first]);
                Assert.Equal(eighth, durations[second]);
                Assert.Equal(eighth, durations[third]);
                Assert.Equal(half, durations.Values.Aggregate(0UL, (a, b) => a + b));
            });
        }

        [Fact]
        public void LoadMelodyAsset_RendersHoleSpanAsArtifactNotRest()
        {
            RunOnStaThread(() =>
            {
                // One whole-note bar: note [0,Q), HOLE [Q,2Q), note [2Q,3Q), trailing gap
                // [3Q,4Q). The hole span must render as a ZyArtifact; the trailing gap (not a
                // hole) must stay a plain ZyRest on the metric path.
                ulong q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
                ulong whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

                var bar = new ChannelBar_Voice(0, 1);
                bar.AddEventDirect(new ZyNote(0, q, 60, 80, 0, EventSourceKind.Generated) { AbsoluteStartTime = 0 });
                bar.AddEventDirect(new ZyNote(2 * q, q, 62, 80, 0, EventSourceKind.Generated) { AbsoluteStartTime = 2 * q });

                var asset = new MelodyAsset
                {
                    Bars = ImmutableArray.Create<ChannelBar>(bar),
                    BarKind = SurfaceBarKind.Metric,
                    RhythmApproach = default,
                    ChannelKey = 0,
                    ResourceNameId = "hole-artifact",
                    TotalChronons = whole,
                    HoleSpans = ImmutableArray.Create(new ChrononSpan(q, q))
                };

                var vm = new PianoRollViewModel();
                vm.LoadMelodyAsset(asset);

                var events = vm.AssetWorkspace!.GetAllEvents().ToList();

                // The hole [Q,2Q) is a single artifact; no rest occupies it.
                var artifact = Assert.Single(events.OfType<ZyArtifact>());
                Assert.Equal(q, artifact.AbsoluteStartTime);
                Assert.Equal(q, artifact.MetricChronons);
                Assert.DoesNotContain(events.OfType<ZyRest>(), r => r.AbsoluteStartTime == q);

                // The trailing gap [3Q,4Q) is a rest (not a hole → not an artifact).
                Assert.Contains(events.OfType<ZyRest>(), r => r.AbsoluteStartTime == 3 * q);
            });
        }

        [Fact]
        public void LoadMelodyAsset_GapFillRest_InheritsPrecedingNotesWordProvenance()
        {
            RunOnStaThread(() =>
            {
                // ISS-076: the saved asset stores notes only — every rest is regenerated by
                // the load gap-fill. One whole-note bar: note[0,Q) from wordA, gap [Q,2Q),
                // note[2Q,3Q) from wordB, trailing gap [3Q,4Q). The mid gap belongs to wordA
                // (the note that just ended); the closing rest belongs to wordB (the terminal
                // word owns its closing rest). Both marked EntryIndex -1 = "a rest, not a degree".
                ulong q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
                ulong whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

                var linkA = new ProgenitorLink(Guid.NewGuid(), "wordA", 0,
                    MelodicSegmentKind.Termination, PhraseComponentKind.Cadential);
                var linkB = new ProgenitorLink(Guid.NewGuid(), "wordB", 0,
                    MelodicSegmentKind.Termination, PhraseComponentKind.Cadential);

                var bar = new ChannelBar_Voice(0, 1);
                bar.AddEventDirect(new ZyNote(0, q, 60, 80, 0, EventSourceKind.Generated)
                    { AbsoluteStartTime = 0, ProgenitorLink = linkA });
                bar.AddEventDirect(new ZyNote(2 * q, q, 62, 80, 0, EventSourceKind.Generated)
                    { AbsoluteStartTime = 2 * q, ProgenitorLink = linkB });

                var asset = new MelodyAsset
                {
                    Bars = ImmutableArray.Create<ChannelBar>(bar),
                    BarKind = SurfaceBarKind.Metric,
                    RhythmApproach = default,
                    ChannelKey = 0,
                    ResourceNameId = "gapfill-provenance",
                    TotalChronons = whole
                };

                var vm = new PianoRollViewModel();
                vm.LoadMelodyAsset(asset);

                var rests = vm.AssetWorkspace!.GetAllEvents().OfType<ZyRest>()
                    .OrderBy(r => r.AbsoluteStartTime).ToList();

                var midGap = rests.Single(r => r.AbsoluteStartTime == q);
                Assert.NotNull(midGap.ProgenitorLink);
                Assert.Equal("wordA", midGap.ProgenitorLink!.Value.SourceWordId);
                Assert.Equal(-1, midGap.ProgenitorLink.Value.EntryIndex);

                var closingRest = rests.Single(r => r.AbsoluteStartTime == 3 * q);
                Assert.NotNull(closingRest.ProgenitorLink);
                Assert.Equal("wordB", closingRest.ProgenitorLink!.Value.SourceWordId);
                Assert.Equal(-1, closingRest.ProgenitorLink.Value.EntryIndex);
            });
        }

        [Fact]
        public void LoadMelodyAsset_LeadingGapBeforeFirstNote_HasNoWordProvenance()
        {
            RunOnStaThread(() =>
            {
                // ISS-076: a rest before any note has no preceding word to belong to — its
                // ProgenitorLink stays null rather than borrowing the upcoming word's.
                ulong q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
                ulong whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

                var link = new ProgenitorLink(Guid.NewGuid(), "wordA", 0,
                    MelodicSegmentKind.Termination, PhraseComponentKind.Cadential);

                var bar = new ChannelBar_Voice(0, 1);
                bar.AddEventDirect(new ZyNote(2 * q, q, 60, 80, 0, EventSourceKind.Generated)
                    { AbsoluteStartTime = 2 * q, ProgenitorLink = link });

                var asset = new MelodyAsset
                {
                    Bars = ImmutableArray.Create<ChannelBar>(bar),
                    BarKind = SurfaceBarKind.Metric,
                    RhythmApproach = default,
                    ChannelKey = 0,
                    ResourceNameId = "leading-gap",
                    TotalChronons = whole
                };

                var vm = new PianoRollViewModel();
                vm.LoadMelodyAsset(asset);

                var rests = vm.AssetWorkspace!.GetAllEvents().OfType<ZyRest>()
                    .OrderBy(r => r.AbsoluteStartTime).ToList();

                var leadingRest = rests.Single(r => r.AbsoluteStartTime == 0);
                Assert.Null(leadingRest.ProgenitorLink);

                // The trailing gap after the note still belongs to wordA (terminal word).
                var trailingRest = rests.Single(r => r.AbsoluteStartTime == 3 * q);
                Assert.NotNull(trailingRest.ProgenitorLink);
                Assert.Equal("wordA", trailingRest.ProgenitorLink!.Value.SourceWordId);
            });
        }

        [Fact]
        public void LoadMelodyAsset_KeepsEveryNotesRoleRecord_InsideABarAndAcrossABarLine()
        {
            // D483 (2026-11-10): the load rebuilt each note for the workspace's bars and copied
            // its progenitor link but not its role record, so the Annotations tab was gray on
            // every generated note an asset showed. Both placements — a note inside one bar and
            // the tie segments of a note crossing a bar line — must carry the record whole.
            RunOnStaThread(() =>
            {
                ulong q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
                ulong whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
                var role = Services.Generators.GregorianChant.NoteRoles.ChantNoteRole.Make(
                    origin: Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.AuthoredCell,
                    formulaPosition: 2);
                var link = new ProgenitorLink(Guid.NewGuid(), "wordA", 1, MelodicSegmentKind.Mediatio,
                    PhraseComponentKind.StableRecitation, SourceTag: "cell:Mediatio/Tenor@m1");

                var bar1 = new ChannelBar_Voice(0, 1);
                bar1.AddEventDirect(new ZyNote(0, q, 60, 80, 0, EventSourceKind.Generated)
                    { AbsoluteStartTime = 0, ProgenitorLink = link, Role = role });
                bar1.AddEventDirect(new ZyNote(3 * q, 2 * q, 62, 80, 0, EventSourceKind.Generated)
                    { AbsoluteStartTime = 3 * q, ProgenitorLink = link, Role = role });
                var bar2 = new ChannelBar_Voice(0, 2);

                var asset = new MelodyAsset
                {
                    Bars = ImmutableArray.Create<ChannelBar>(bar1, bar2),
                    BarKind = SurfaceBarKind.Metric,
                    RhythmApproach = default,
                    ChannelKey = 0,
                    ResourceNameId = "role-records",
                    TotalChronons = 2 * whole
                };

                var vm = new PianoRollViewModel();
                vm.LoadMelodyAsset(asset);

                var notes = vm.AssetWorkspace!.GetAllNotes().OfType<ZyNote>().ToList();
                Assert.True(notes.Count >= 3, $"expected the bar-crossing note split in two, got {notes.Count} notes");
                Assert.All(notes, n =>
                {
                    Assert.Equal(role, n.Role);
                    Assert.Equal("cell:Mediatio/Tenor@m1", n.ProgenitorLink?.SourceTag);
                });
            });
        }

        [Fact]
        public void MelodyAsset_HoleSpansRoundTripThroughSerialization()
        {
            ulong q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

            var bar = new ChannelBar_Voice(0, 1);
            bar.AddEventDirect(new ZyNote(0, q, 60, 80, 0, EventSourceKind.Generated) { AbsoluteStartTime = 0 });

            var asset = new MelodyAsset
            {
                Bars = ImmutableArray.Create<ChannelBar>(bar),
                BarKind = SurfaceBarKind.Metric,
                RhythmApproach = default,
                ChannelKey = 0,
                ResourceNameId = "hole-roundtrip",
                TotalChronons = ChrononTime.CHRONONS_PER_WHOLE_NOTE,
                HoleSpans = ImmutableArray.Create(new ChrononSpan(q, q), new ChrononSpan(3 * q, q))
            };

            var dto = Zylafaun.Services.Serialization.CompositionMapper.ToDto(asset);
            var restored = Zylafaun.Services.Serialization.CompositionMapper.FromDto(dto);

            // Compare element-wise: ImmutableArray<T>.Equals is reference-based on the
            // backing array, so the struct overload would fail despite equal contents.
            Assert.Equal(asset.HoleSpans.ToArray(), restored.HoleSpans.ToArray());
        }

        private static Dictionary<ChannelEvent, ulong> InvokeBuildMonophonicDisplayDurations(IEnumerable<ChannelEvent> events)
        {
            var method = typeof(NoteChannelLane).GetMethod(
                "BuildMonophonicDisplayDurations",
                BindingFlags.Static | BindingFlags.NonPublic);

            Assert.NotNull(method);
            return Assert.IsType<Dictionary<ChannelEvent, ulong>>(method!.Invoke(null, new object[] { events }));
        }

        private static void RunOnStaThread(ThreadStart testBody)
        {
            Exception? exception = null;
            var thread = new Thread(() =>
            {
                try
                {
                    testBody();
                }
                catch (Exception ex)
                {
                    exception = ex;
                }
            });

            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            if (exception is not null)
            {
                throw exception;
            }
        }
    }
}
