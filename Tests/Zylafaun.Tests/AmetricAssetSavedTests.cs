using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.NoteRoles;
using Zylafaun.ViewModels;

namespace Zylafaun.Tests
{
    /// <summary>
    /// ISS-282 (2026-12-31): an a-metric asset saved from the piano roll was not there when the
    /// library's file was next read, and the next save of any melody wrote the file without it.
    /// Every test keeps its library file in a folder of its own; his is never touched.
    /// </summary>
    public sealed class AmetricAssetSavedTests : IDisposable
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        private readonly string _folder = Path.Combine(Path.GetTempPath(), "Zylafaun.AmetricAsset." + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            try { Directory.Delete(_folder, recursive: true); } catch { }
        }

        private MelodyAssetManager Copy()
        {
            var store = new MelodyAssetManager(_folder);
            store.StopWatching();
            return store;
        }

        private string FileText() => File.ReadAllText(LibraryFile());
        private string LibraryFile() => Directory.GetFiles(_folder, "*.json").Single(f => !f.Contains("not-read"));

        /// <summary>A chant as a generator makes it: a note over the bar line, a rest, two notes, in a-metric bars.</summary>
        private static MelodyAsset Chant(string name = "chant")
        {
            var first = new ChannelBar_AMetricVoice(0, 1);
            var second = new ChannelBar_AMetricVoice(0, 2);
            first.AddEventDirect(new ZyAMNote(0UL, 3 * Q, 62, velocity: 70)
            {
                AbsoluteStartTime = 0, Role = ChantNoteRole.Make(origin: ChantNoteOrigin.WordProfile, formulaPosition: 1),
            });
            first.AddEventDirect(new ZyAMNote(3 * Q, 2 * Q, 65, velocity: 81) { AbsoluteStartTime = 3 * Q });   // one quarter over the line
            second.AddEventDirect(new ZyAMRest(Q, Q) { AbsoluteStartTime = W + Q });
            second.AddEventDirect(new ZyAMNote(2 * Q, Q / 3, 64, velocity: 66) { AbsoluteStartTime = W + 2 * Q });
            return new MelodyAsset
            {
                Bars = ImmutableArray.Create<ChannelBar>(first, second),
                BarKind = SurfaceBarKind.Ametric,
                ResourceNameId = name,
                TimeSignature = new TimeSignature(4, 4),
                TotalChronons = W + 2 * Q + Q / 3,
                GeneratorProvenance = MelodyAsset.GeneratorGregorian,
            };
        }

        private static PianoRollViewModel Opened(MelodyAsset asset)
        {
            var vm = new PianoRollViewModel();
            vm.LoadMelodyAsset(asset);
            return vm;
        }

        /// <summary>The asset Save makes of the workspace, as <c>SaveCurrentAsset</c> does.</summary>
        private static MelodyAsset Saved(InputWorkspace ws, MelodyAsset source)
        {
            var (bars, total) = PianoRollViewModel.SnapshotAsset(ws, source.BarKind, source.TimeSignature);
            return source with { Bars = bars, TotalChronons = total };
        }

        private static string Notes(InputWorkspace ws) => string.Join(" ", ws.GetAllNotes()
            .OrderBy(n => n.AbsoluteStartTime)
            .Select(n => $"{n.AbsoluteStartTime}+{n.MetricChronons}:{n.MidiNoteNum}/{n.Velocity}/{n.Tie}"));

        private static ZyNote NoteAt(InputWorkspace ws, ulong at) => ws.GetAllNotes().Single(n => n.AbsoluteStartTime == at);

        [Fact]
        public void AChantChangedInTheRollAndSaved_IsThereWhenTheFileIsReadAgain() => OnSta(() =>
        {
            var ws = Opened(Chant()).AssetWorkspace!;
            NoteAt(ws, 0).MidiNoteNum = 60;
            NoteAt(ws, 0).Velocity = 99;
            string before = Notes(ws);

            Copy().Register(Saved(ws, Chant()));
            var again = Copy().Get("chant");

            Assert.NotNull(again);
            Assert.Equal(SurfaceBarKind.Ametric, again!.BarKind);
            Assert.All(again.Bars, bar => Assert.IsType<ChannelBar_AMetricVoice>(bar));
            Assert.All(again.Bars.SelectMany(b => b.Events), e => Assert.True(AmetricAssetBars.IsAmetricKind(e), e.GetType().Name));
            Assert.Equal(W + 2 * Q + Q / 3, again.TotalChronons);
            var opened = Opened(again).AssetWorkspace!;
            Assert.Equal(before, Notes(opened));
            Assert.Equal(2 * Q, NoteAt(opened, 3 * Q).MetricChronons);   // still one note over the bar line
            Assert.False(NoteAt(opened, 0).Role.IsUntagged);
        });

        [Fact]
        public void SavingAndOpeningAgain_LeavesNothingUnsaved_HoweverOften() => OnSta(() =>
        {
            var asset = Chant();
            string first = Opened(asset).AssetWorkspace!.ContentFingerprint();
            for (int i = 0; i < 3; i++)
            {
                Copy().Register(Saved(Opened(asset).AssetWorkspace!, asset));
                asset = Copy().Get("chant")!;
                Assert.Equal(first, Opened(asset).AssetWorkspace!.ContentFingerprint());
                Thread.Sleep(40);   // past one step of the file's clock (MelodyStoreSharedFileTests)
            }
        });

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void AftertouchAndASpellingByHand_ComeBack(bool ametric) => OnSta(() =>
        {
            MelodyAsset asset = Chant();
            if (!ametric)
            {
                var bar = new ChannelBar_Voice(0, 1);
                bar.AddEventDirect(new ZyNote(0UL, 4 * Q, 62, 80));
                asset = new MelodyAsset { Bars = [bar], BarKind = SurfaceBarKind.Metric, ResourceNameId = "chant", TotalChronons = W };
            }
            var ws = Opened(asset).AssetWorkspace!;
            string untouched = ws.ContentFingerprint();
            var note = NoteAt(ws, 0);
            note.InsertAftertouchAnchor(Q, 90);
            note.InsertAftertouchAnchor(2 * Q, 40);
            note.SetAftertouchSegmentKind(1, AftertouchSegmentKind.Curve);
            Assert.NotEqual(untouched, ws.ContentFingerprint());      // the Save button lights
            note.IsSpellingManual = true;
            note.Notated = note.Notated.WithPitch(letter: 0, semitones: 2, octave: 4);   // D4 written as C double sharp
            note.AlteredByUser = true;
            string before = ws.ContentFingerprint();

            Copy().Register(Saved(ws, asset));
            var opened = Opened(Copy().Get("chant")!).AssetWorkspace!;

            var back = NoteAt(opened, 0);
            Assert.Equal(new[] { new NoteAftertouchAnchor(Q, 90), new NoteAftertouchAnchor(2 * Q, 40) }, back.AftertouchAnchors);
            Assert.Equal(new[] { AftertouchSegmentKind.Linear, AftertouchSegmentKind.Curve, AftertouchSegmentKind.Linear }, back.GetAftertouchSegmentKinds());
            Assert.True(back.IsSpellingManual);
            Assert.Equal((0, 2, 62), (back.Notated.Letter, back.Notated.AccidentalSemitones, back.MidiNoteNum));
            Assert.True(back.AlteredByUser);
            Assert.Equal(before, opened.ContentFingerprint());
        });

        /// <summary>What the roll stored before the repair: the kinds it shows, under the a-metric kind of bars.</summary>
        private static MelodyAsset SavedTheOldWay(InputWorkspace ws, MelodyAsset source) => source with
        {
            Bars = ws.Measures.Select(m => (ChannelBar)PianoRollViewModel.SnapshotAssetBar(m)).ToImmutableArray(),
        };

        [Fact]
        public void AChantThatWasSavedWrongly_OpensAgain_AndIsStoredRightAtTheNextSave() => OnSta(() =>
        {
            var ws = Opened(Chant()).AssetWorkspace!;
            string before = Notes(ws);
            Copy().Register(SavedTheOldWay(ws, Chant()));
            Assert.Contains("\"ZyNote\"", FileText());

            var store = Copy();
            Assert.Empty(store.UnreadableAssets);
            Assert.Equal(before, Notes(Opened(store.Get("chant")!).AssetWorkspace!));

            store.Register(Chant("another"));
            Assert.DoesNotContain("\"ZyNote\"", FileText());
            Assert.Equal(before, Notes(Opened(Copy().Get("chant")!).AssetWorkspace!));
        });

        /// <summary>A note drawn over a bar line stands in the roll as two tied notes; an a-metric note has no tie.</summary>
        [Fact]
        public void TiedNotes_AreSavedAsTheOneNoteTheySoundAs() => OnSta(() =>
        {
            var ws = Opened(Chant()).AssetWorkspace!;
            foreach (var bar in ws.Measures.Select(m => m.GetChannelBar(0)!))
                foreach (var e in bar.Events.ToList()) bar.RemoveEvent(e);
            var head = new ZyNote(3 * Q, Q, 67, 75) { AbsoluteStartTime = 3 * Q, TiedRight = true };
            var tail = new ZyNote(0UL, Q, 67, 75) { AbsoluteStartTime = W, TiedLeft = true };
            head.InsertAftertouchAnchor(Q / 2, 50);
            tail.InsertAftertouchAnchor(Q / 2, 60);
            var struckAgain = new ZyNote(Q, Q, 67, 75) { AbsoluteStartTime = W + Q };
            ws.Measures[0].GetChannelBar(0)!.AddEventDirect(head);
            ws.Measures[1].GetChannelBar(0)!.AddEventDirect(tail);
            ws.Measures[1].GetChannelBar(0)!.AddEventDirect(struckAgain);

            var notes = Saved(ws, Chant()).Bars.SelectMany(b => b.Events).OfType<ZyAMNote>().ToList();

            Assert.Equal(new[] { (3 * Q, 2 * Q), (W + Q, Q) }, notes.Select(n => (n.AbsoluteStartTime, n.MetricChronons!.Value)));
            Assert.Equal(new[] { new NoteAftertouchAnchor(Q / 2, 50), new NoteAftertouchAnchor(Q + Q / 2, 60) }, notes[0].AftertouchAnchors);
            Assert.Equal(3, notes[0].AftertouchSegmentKinds.Count);
        });

        /// <summary>
        /// No chord can be entered in a chant (ChantHoldsNoChordsTests). One that stood there all
        /// the same stops the save, before anything stored is touched; it is never dropped in silence.
        /// </summary>
        [Fact]
        public void AChordThatStoodInAChant_StopsTheSave() => OnSta(() =>
        {
            var vm = Opened(Chant());
            var bar = vm.AssetWorkspace!.Measures[1].GetChannelBar(0)!;
            var chord = new ZyChord { StartTime = Q, AbsoluteStartTime = W + Q, MetricChronons = Q };
            chord.AddNote(new ZyNote(0UL, Q, 60));
            chord.AddNote(new ZyNote(0UL, Q, 67));
            bar.AddEventDirect(chord);

            Assert.Contains("chord", Assert.Throws<InvalidOperationException>(() => Saved(vm.AssetWorkspace!, Chant())).Message);
            Assert.False(vm.SaveCurrentAsset());             // the bars are made before the library is touched
            Assert.Contains("chord", vm.StatusText);
            Assert.Contains(chord, bar.Events);              // still in the roll
        });

        /// <summary>
        /// An asset the program cannot read — here an a-metric one stored with a chord — stays in
        /// the file through the saves of other melodies, word for word, and is named.
        /// </summary>
        [Fact]
        public void AnAssetThatCannotBeRead_StaysInTheFileAsItIs_AndIsNamed() => OnSta(() =>
        {
            var ws = Opened(Chant("chant with a chord")).AssetWorkspace!;
            var chord = new ZyChord { StartTime = Q, AbsoluteStartTime = W + Q, MetricChronons = Q };
            chord.AddNote(new ZyNote(0UL, Q, 60));
            ws.Measures[1].GetChannelBar(0)!.AddEventDirect(chord);
            Copy().Register(SavedTheOldWay(ws, Chant("chant with a chord")));
            string stored = Stored("chant with a chord");

            var store = Copy();
            Assert.Null(store.Get("chant with a chord"));
            Assert.Equal("chant with a chord", Assert.Single(store.UnreadableAssets).Name);
            Assert.True(store.HasAssetNamed("Chant with a chord"));       // the name is taken

            store.Register(Chant("another"));
            Thread.Sleep(40);
            Copy().Register(Chant("a third"));
            Thread.Sleep(40);
            Copy().Remove("another");

            Assert.Equal(stored, Stored("chant with a chord"));
            Assert.Equal(new[] { "a third" }, Copy().GetAll().Select(a => a.ResourceNameId));
            Assert.Contains("chant with a chord", UnreadableMelodies.Words(Copy().UnreadableAssets.Select(u => u.Name).ToList()));
        });

        private string Stored(string name)
        {
            using var file = System.Text.Json.JsonDocument.Parse(FileText());
            return file.RootElement.EnumerateArray().Single(a => a.GetProperty("ResourceNameId").GetString() == name).GetRawText();
        }

        [Fact]
        public void ALibraryFileThatCannotBeReadAtAll_IsKeptBeforeItIsWrittenOver() => OnSta(() =>
        {
            Copy().Register(Chant());
            string broken = FileText()[..^40];
            File.WriteAllText(LibraryFile(), broken);

            Copy().Register(Chant("another"));

            Assert.Equal(broken, File.ReadAllText(Directory.GetFiles(_folder, "*not-read*").Single()));
            Assert.NotNull(Copy().Get("another"));
        });

        private static void OnSta(Action body)
        {
            Exception? thrown = null;
            var thread = new Thread(() => { try { body(); } catch (Exception ex) { thrown = ex; } });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (thrown is not null) ExceptionDispatchInfo.Capture(thrown).Throw();
        }
    }
}
