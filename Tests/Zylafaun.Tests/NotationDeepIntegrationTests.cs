using System.Collections.ObjectModel;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Playback;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The alphaTab deep-integration machinery (D298; Design, etc/ALPHATAB_DEEP_INTEGRATION_PLAN.md):
    /// the chronon → alphaTab time conversions, the builder's identity map (ZyNote ⇄ rendered note),
    /// the coloring pass, the content-change relay, and the playback position feed.
    /// </summary>
    public class NotationDeepIntegrationTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static ZyNote Note(ulong start, ulong dur, int pitch = 60) =>
            new(start, dur, pitch, 80, 0, EventSourceKind.Generated);

        private static Measure MeasureWithBar(out ChannelBar_Voice bar, int measureNumber = 1)
        {
            var m = new Measure(measureNumber, 1);
            bar = new ChannelBar_Voice(0, measureNumber);
            m.SetChannelBar(0, bar);
            return m;
        }

        // ---------------------------------------------------------------- conversions

        [Fact]
        public void ChrononToAlphaTabTicks_QuarterIs960()
        {
            Assert.Equal(960.0, NotationBuildMap.AlphaTabTicksFromChronons(Q), 6);
            Assert.Equal(3840.0, NotationBuildMap.AlphaTabTicksFromChronons(4.0 * Q), 6);
            Assert.Equal(0.0, NotationBuildMap.AlphaTabTicksFromChronons(0), 6);
        }

        [Fact]
        public void ChrononToMilliseconds_WholeNoteAt120Is2000()
        {
            Assert.Equal(2000.0, NotationBuildMap.MillisecondsFromChronons(4.0 * Q, 120), 6);
            Assert.Equal(500.0, NotationBuildMap.MillisecondsFromChronons(Q, 120), 6);
            Assert.Equal(1000.0, NotationBuildMap.MillisecondsFromChronons(Q, 60), 6);
        }

        // ---------------------------------------------------------------- builder map

        [Fact]
        public void Build_RegistersEveryRenderedNote_BothDirections()
        {
            var m = MeasureWithBar(out var bar);
            var a = Note(0, Q, 60);
            var b = Note(Q, Q, 64);
            bar.AddEventDirect(a);
            bar.AddEventDirect(b);

            var map = new NotationBuildMap();
            CompositionToAlphaTab.Build(new[] { m }, new[] { 0 }, map: map);

            Assert.Equal(2, map.Count);
            Assert.Single(map.NotesFor(a));
            Assert.Single(map.NotesFor(b));
            Assert.Same(a, map.SourceOf[map.NotesFor(a)[0]]);
            Assert.Same(b, map.SourceOf[map.NotesFor(b)[0]]);
        }

        [Fact]
        public void Build_ChordNotes_EachMapToTheirOwnRenderedNote()
        {
            var m = MeasureWithBar(out var bar);
            var lo = Note(0, Q, 60);
            var hi = Note(0, Q, 67); // same onset ⇒ one beat, two notes
            bar.AddEventDirect(lo);
            bar.AddEventDirect(hi);

            var map = new NotationBuildMap();
            CompositionToAlphaTab.Build(new[] { m }, new[] { 0 }, map: map);

            Assert.Equal(2, map.Count);
            var loAt = map.NotesFor(lo)[0];
            var hiAt = map.NotesFor(hi)[0];
            Assert.Same(loAt.Beat, hiAt.Beat);
            Assert.Equal(60, (int)(loAt.Octave * 12 + loAt.Tone));
            Assert.Equal(67, (int)(hiAt.Octave * 12 + hiAt.Tone));
        }

        [Fact]
        public void Build_TiedSegments_MapSeparately_AndAreTiedInTheScore()
        {
            var m = MeasureWithBar(out var bar);
            var head = Note(0, Q, 62);
            head.Tie = TieFlags.Right;
            var cont = Note(Q, Q, 62);
            cont.Tie = TieFlags.Left;
            bar.AddEventDirect(head);
            bar.AddEventDirect(cont);

            var map = new NotationBuildMap();
            CompositionToAlphaTab.Build(new[] { m }, new[] { 0 }, map: map);

            var headAt = map.NotesFor(head)[0];
            var contAt = map.NotesFor(cont)[0];
            Assert.True(contAt.IsTieDestination);
            Assert.Same(headAt, contAt.TieOrigin);
        }

        // ---------------------------------------------------------------- coloring

        [Fact]
        public void Coloring_AppliesAndClears_ThroughTheMap()
        {
            var m = MeasureWithBar(out var bar);
            var a = Note(0, Q, 60);
            var b = Note(Q, Q, 64);
            bar.AddEventDirect(a);
            bar.AddEventDirect(b);

            var map = new NotationBuildMap();
            CompositionToAlphaTab.Build(new[] { m }, new[] { 0 }, map: map);

            var teal = new AlphaTab.Model.Color(0x02, 0xD1, 0xD4, 255);
            int applied = NotationNoteColoring.Apply(map,
                new System.Collections.Generic.Dictionary<ZyNote, AlphaTab.Model.Color> { [a] = teal });

            Assert.Equal(1, applied);
            Assert.NotNull(map.NotesFor(a)[0].Style);
            Assert.Null(map.NotesFor(b)[0].Style);

            // Applying an empty set removes the style again (exclusive semantics).
            applied = NotationNoteColoring.Apply(map,
                new System.Collections.Generic.Dictionary<ZyNote, AlphaTab.Model.Color>());
            Assert.Equal(0, applied);
            Assert.Null(map.NotesFor(a)[0].Style);
        }

        // ---------------------------------------------------------------- change relay

        [Fact]
        public void Relay_RaisesOnBarEdit_MeasureAdd_AndBarReplacement()
        {
            var m = MeasureWithBar(out var bar);
            var measures = new ObservableCollection<Measure> { m };
            using var relay = new CompositionChangeRelay(measures);
            int raised = 0;
            relay.ContentChanged += (_, _) => raised++;

            // 1. an edit inside an already-hooked bar
            bar.AddEventDirect(Note(0, Q));
            Assert.Equal(1, raised);

            // 2. a structural change: a measure added to the collection
            var m2 = MeasureWithBar(out var bar2, measureNumber: 2);
            measures.Add(m2);
            Assert.Equal(2, raised);

            // 3. the added measure's bar is hooked from then on
            bar2.AddEventDirect(Note(0, Q, 65));
            Assert.Equal(3, raised);

            // 4. a bar replaced inside a measure re-hooks and notifies
            var replacement = new ChannelBar_Voice(0, 1);
            m.SetChannelBar(0, replacement);
            Assert.Equal(4, raised);
            replacement.AddEventDirect(Note(Q, Q));
            Assert.Equal(5, raised);
        }

        [Fact]
        public void Relay_Dispose_StopsAllNotifications()
        {
            var m = MeasureWithBar(out var bar);
            var measures = new ObservableCollection<Measure> { m };
            var relay = new CompositionChangeRelay(measures);
            int raised = 0;
            relay.ContentChanged += (_, _) => raised++;

            relay.Dispose();
            bar.AddEventDirect(Note(0, Q));
            measures.Add(MeasureWithBar(out _, 2));
            Assert.Equal(0, raised);
        }

        // D556 (his report 2026-11-29: "Changes in the piano roll window are not consistently
        // reflected in the notation window"): a change made IN PLACE adds and removes nothing,
        // so no bar announces it; the relay hears the notes themselves.

        [Fact]
        public void Relay_D556_HearsAPitchALengthATieAndASpellingChangedInPlace()
        {
            var m = MeasureWithBar(out var bar);
            var note = Note(0, Q, 61);
            bar.AddEventDirect(note);
            var measures = new ObservableCollection<Measure> { m };
            using var relay = new CompositionChangeRelay(measures);
            int raised = 0;
            relay.ContentChanged += (_, _) => raised++;

            note.MidiNoteNum = 63;
            Assert.True(raised > 0, "a pitch changed in place should be heard");
            raised = 0;
            note.MetricChronons = 2 * Q;
            Assert.True(raised > 0, "a length changed in place should be heard");
            raised = 0;
            note.TiedRight = true;
            Assert.True(raised > 0, "a tie set in place should be heard");

            // The spelling alone: C sharp written D flat, the key number unchanged.
            note.MidiNoteNum = 61;
            note.Notated = note.Notated.WithPitch(0, 1, 4);
            int octave = Enumerable.Range(1, 7).First(o => note.Notated.WithPitch(1, -1, o).KeyNumber == 61);
            raised = 0;
            note.Notated = note.Notated.WithPitch(1, -1, octave);
            Assert.Equal(61, note.MidiNoteNum);
            Assert.True(raised > 0, "a change of spelling alone should be heard");
        }

        [Fact]
        public void Relay_D556_LetsPassWhatTheNotationDoesNotDraw()
        {
            var m = MeasureWithBar(out var bar);
            var note = Note(0, Q, 60);
            bar.AddEventDirect(note);
            var measures = new ObservableCollection<Measure> { m };
            using var relay = new CompositionChangeRelay(measures);
            int raised = 0;
            relay.ContentChanged += (_, _) => raised++;

            note.IsSelected = true;
            note.Velocity = 30;
            note.OffVelocity = 20;
            note.AlteredByUser = true;
            note.PerformedChronons = Q / 2;
            note.InsertAftertouchAnchor(Q / 2, 90);
            Assert.Equal(0, raised);
        }

        [Fact]
        public void Relay_D556_HearsANoteAddedLaterAndAChordsTone_AndForgetsANoteRemoved()
        {
            var m = MeasureWithBar(out var bar);
            var measures = new ObservableCollection<Measure> { m };
            using var relay = new CompositionChangeRelay(measures);
            int raised = 0;
            relay.ContentChanged += (_, _) => raised++;

            var added = Note(0, Q, 64);
            bar.AddEventDirect(added);
            raised = 0;
            added.MidiNoteNum = 65;
            Assert.True(raised > 0, "a note added after the relay was made should be heard");

            Assert.True(bar.RemoveEvent(added));
            raised = 0;
            added.MidiNoteNum = 67;
            Assert.Equal(0, raised);

            var chord = new ZyChord { StartTime = Q, MetricChronons = Q };
            var tone = Note(Q, Q, 60);
            chord.AddNote(tone);
            bar.AddEventDirect(chord);
            raised = 0;
            tone.MidiNoteNum = 62;
            Assert.True(raised > 0, "a chord's tone changed in place should be heard");

            var second = Note(Q, Q, 67);
            chord.AddNote(second);
            raised = 0;
            second.MidiNoteNum = 69;
            Assert.True(raised > 0, "a tone added to a chord in place should be heard");
        }

        [Fact]
        public void Relay_D556_HearsTheChannelSettingsTheNotationDrawsFrom()
        {
            var comp = Composition.CreateTestComposition();
            using var relay = new CompositionChangeRelay(comp.Measures, comp);
            int raised = 0;
            relay.ContentChanged += (_, _) => raised++;

            var channel = comp.GetSurfaceChannelsByScoreOrder().First();
            channel.Volume = channel.Volume == 50 ? 60 : 50;
            channel.IsSolo = !channel.IsSolo;
            Assert.Equal(0, raised);

            channel.Name = channel.Name + " (renamed)";
            Assert.True(raised > 0, "a channel renamed should be heard");

            // Without the composition, the measures alone are watched, as before.
            using var measuresOnly = new CompositionChangeRelay(comp.Measures);
            int heard = 0;
            measuresOnly.ContentChanged += (_, _) => heard++;
            channel.Name = "Again";
            Assert.Equal(0, heard);
        }

        // ---------------------------------------------------------------- page cutting (D299)

        [Fact]
        public void CutPage_TakesThePrefixOfSystemsThatFit()
        {
            var systems = new[]
            {
                new ScoutedSystem(0, 3, 100),
                new ScoutedSystem(4, 7, 200),
                new ScoutedSystem(8, 11, 300),
            };
            int bars = NotationPageMap.CutPage(systems, 250, out bool allFit);
            Assert.Equal(8, bars);      // systems 1 and 2 fit; bars 0..7
            Assert.False(allFit);
        }

        [Fact]
        public void CutPage_AllSystemsFitting_SignalsTheRunMayBeTooShort()
        {
            var systems = new[]
            {
                new ScoutedSystem(0, 3, 100),
                new ScoutedSystem(4, 7, 200),
            };
            int bars = NotationPageMap.CutPage(systems, 900, out bool allFit);
            Assert.Equal(8, bars);
            Assert.True(allFit);
        }

        [Fact]
        public void CutPage_SingleOvertallSystem_IsStillTakenWhole()
        {
            var systems = new[] { new ScoutedSystem(0, 2, 400) };
            int bars = NotationPageMap.CutPage(systems, 250, out bool allFit);
            Assert.Equal(3, bars);      // never an empty page
            Assert.False(allFit);
        }

        [Fact]
        public void FindPage_BoundariesAreStartInclusiveEndExclusive()
        {
            var pages = new[]
            {
                new NotationPageRange(0, 8, 0, 1000),
                new NotationPageRange(8, 16, 1000, 2000),
            };
            Assert.Equal(0, NotationPageMap.FindPage(pages, 0));
            Assert.Equal(0, NotationPageMap.FindPage(pages, 999.9));
            Assert.Equal(1, NotationPageMap.FindPage(pages, 1000));
            Assert.Equal(1, NotationPageMap.FindPage(pages, 1999.9));
            Assert.Equal(-1, NotationPageMap.FindPage(pages, 2000));
        }

        // ---------------------------------------------------------------- click target

        private static System.Collections.Generic.List<AlphaTab.Rendering.Utils.NoteBounds> Heads(
            params (AlphaTab.Model.Note note, double x, double y)[] entries)
        {
            var list = new System.Collections.Generic.List<AlphaTab.Rendering.Utils.NoteBounds>();
            foreach (var (note, x, y) in entries)
                list.Add(new AlphaTab.Rendering.Utils.NoteBounds
                {
                    Note = note,
                    NoteHeadBounds = new AlphaTab.Rendering.Utils.Bounds { X = x, Y = y, W = 9, H = 7 }
                });
            return list;
        }

        [Fact]
        public void ClickResolution_YCounts_TheStaffUnderThePointerWins()
        {
            var upperStaff = new AlphaTab.Model.Note();
            var lowerStaff = new AlphaTab.Model.Note();
            // Same X (the same beat column), two staves ~55 px apart vertically.
            var heads = Heads((upperStaff, 100, 20), (lowerStaff, 100, 75));

            Assert.Same(upperStaff, NotationClickTarget.Nearest(heads, 104, 24, NotationClickTarget.MaxReach));
            Assert.Same(lowerStaff, NotationClickTarget.Nearest(heads, 104, 78, NotationClickTarget.MaxReach));
        }

        [Fact]
        public void ClickResolution_AccidentalLeftOfTheHead_SelectsItsNote()
        {
            var sharped = new AlphaTab.Model.Note();
            var neighbor = new AlphaTab.Model.Note();
            // The neighbor beat sits 40 px right; the click lands 10 px left of the
            // sharped head's center — where its accidental glyph is drawn.
            var heads = Heads((sharped, 100, 40), (neighbor, 140, 40));

            Assert.Same(sharped, NotationClickTarget.Nearest(heads, 94, 43, NotationClickTarget.MaxReach));
        }

        [Fact]
        public void ClickResolution_EmptySpace_SelectsNothing()
        {
            var note = new AlphaTab.Model.Note();
            var heads = Heads((note, 100, 40));

            Assert.Null(NotationClickTarget.Nearest(heads, 100, 140, NotationClickTarget.MaxReach));
            Assert.Null(NotationClickTarget.Nearest(
                new System.Collections.Generic.List<AlphaTab.Rendering.Utils.NoteBounds>(), 0, 0,
                NotationClickTarget.MaxReach));
        }

        [Fact]
        public void ClickResolution_WalksTheWholeBoundsTree()
        {
            // Parents before children: AddBeat registers into the lookup through the
            // back-references, so the chain lookup → system → masterbar → staff bar must
            // stand before a beat is added, and the beat carries its model object.
            var lookup = new AlphaTab.Rendering.Utils.BoundsLookup();
            var system = new AlphaTab.Rendering.Utils.StaffSystemBounds();
            lookup.AddStaffSystem(system);
            var masterBar = new AlphaTab.Rendering.Utils.MasterBarBounds();
            system.AddBar(masterBar);
            var staffBar = new AlphaTab.Rendering.Utils.BarBounds();
            masterBar.AddBar(staffBar);

            var note = new AlphaTab.Model.Note();
            var beat = new AlphaTab.Rendering.Utils.BeatBounds { Beat = new AlphaTab.Model.Beat() };
            staffBar.AddBeat(beat);
            beat.AddNote(new AlphaTab.Rendering.Utils.NoteBounds
            {
                Note = note,
                NoteHeadBounds = new AlphaTab.Rendering.Utils.Bounds { X = 50, Y = 30, W = 9, H = 7 }
            });

            Assert.Same(note, NotationClickTarget.Resolve(lookup, 47, 28));
            Assert.Null(NotationClickTarget.Resolve(lookup, 300, 300));
            Assert.Null(NotationClickTarget.Resolve(null, 0, 0));
        }

        // ---------------------------------------------------------------- position feed

        [Fact]
        public void Feed_PublishAndStop_NotifyWithStateAndSource()
        {
            var feed = new PlaybackPositionFeed(); // fresh instance; Instance is app-wide
            var seen = new System.Collections.Generic.List<(double pos, bool playing, PlaybackContentSource src)>();
            feed.PositionChanged += (_, e) => seen.Add((e.PositionChronons, e.IsPlaying, e.Source));

            feed.Publish(123.0, PlaybackContentSource.Composition);
            feed.Publish(456.0, PlaybackContentSource.Composition);
            feed.PublishStopped();
            feed.PublishStopped(); // idempotent — no second stop notification

            Assert.Equal(3, seen.Count);
            Assert.Equal((123.0, true, PlaybackContentSource.Composition), seen[0]);
            Assert.Equal((456.0, true, PlaybackContentSource.Composition), seen[1]);
            Assert.False(seen[2].playing);
            Assert.Equal(456.0, seen[2].pos);
            Assert.False(feed.IsPlaying);
        }
    }
}
