using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D553 (his order 2026-11-28): "the Event Properties dialog needs its channel name added
    /// to it. Right now, it only shows the channel number." The Channel line under the
    /// dialog's fields reads "Channel: 3, Violoncello"; the group view's line reads
    /// "Channels: 1, Soprano; 2, Alto"; a channel with no name shows its number alone.
    /// The real window is built and never shown, so it stores no place in the settings.
    /// </summary>
    public class EventPropertiesChannelNameTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        [Theory]
        [InlineData(3, "Violoncello", "3, Violoncello")]
        [InlineData(4, "String Ensemble 1 (2)", "4, String Ensemble 1 (2)")]
        [InlineData(2, "  Alto  ", "2, Alto")]
        [InlineData(5, "", "5")]
        [InlineData(5, "   ", "5")]
        [InlineData(5, null, "5")]
        public void A_channel_is_its_number_then_its_name(int channel, string? name, string expected)
            => Assert.Equal(expected, EventPropertiesDialog.FormatChannel(channel, name));

        [Fact]
        public void A_note_a_rest_and_an_artifact_each_show_the_channel_name()
        {
            RunOnStaThread(() =>
            {
                var c = TwoVoices();
                var note = EventsOn(c, 1).OfType<ZyNote>().First();
                var dlg = new EventPropertiesDialog(note) { ChannelNameOf = ch => c.GetChannelMetadata(ch)?.Name };
                dlg.UpdateEvent(note);
                Assert.Equal("Channel: 1, Soprano", ChannelLine(dlg));

                var artifact = EventsOn(c, 1).First(e => e is ZyArtifact);
                dlg.UpdateEvent(artifact);
                Assert.Equal("Channel: 1, Soprano", ChannelLine(dlg));

                var rest = new ZyRest(0, Q, 2);
                dlg.UpdateEvent(rest);   // a rest with no composition: the lookup still names its channel
                Assert.Equal("Channel: 2, Alto", ChannelLine(dlg));
            });
        }

        [Fact]
        public void A_group_names_every_channel_it_holds()
        {
            RunOnStaThread(() =>
            {
                var c = TwoVoices();
                var group = EventsOn(c, 2).OfType<ZyNote>().Take(1)
                    .Concat(EventsOn(c, 1).OfType<ZyNote>().Take(2)).ToList();
                var dlg = new EventPropertiesDialog(group[0]) { ChannelNameOf = ch => c.GetChannelMetadata(ch)?.Name };
                dlg.ShowGroup(group);
                Assert.Equal("Channels: 1, Soprano; 2, Alto", Lines(dlg).Single(l => l.StartsWith("Channels: ")));
            });
        }

        [Fact]
        public void With_no_name_found_the_channel_is_its_number_alone()
        {
            RunOnStaThread(() =>
            {
                var rest = new ZyRest(0, Q, 6);   // no composition, as in asset mode
                var dlg = new EventPropertiesDialog(rest) { ChannelNameOf = _ => null };
                dlg.UpdateEvent(rest);
                Assert.Equal("Channel: 6", ChannelLine(dlg));
            });
        }

        /// <summary>D138 second amendment (his order 2026-12-15): the Annotations tab, once open,
        /// stays open through a note with no record, an artifact, a group and an empty selection.</summary>
        [Fact]
        public void The_tab_chosen_stays_whatever_the_window_is_turned_to()
        {
            RunOnStaThread(() =>
            {
                var c = TwoVoices();
                var notes = EventsOn(c, 1).OfType<ZyNote>().ToList();
                var dlg = new EventPropertiesDialog(notes[0]);
                var tabs = (System.Windows.Controls.TabControl)dlg.FindName("SectionTabs");
                var annotations = (System.Windows.Controls.TabItem)dlg.FindName("NoteAnnotationsTab");
                tabs.SelectedItem = annotations;
                dlg.UpdateEvent(notes[1]);
                Assert.Same(annotations, tabs.SelectedItem);
                dlg.UpdateEvent(EventsOn(c, 1).First(e => e is ZyArtifact));
                Assert.Same(annotations, tabs.SelectedItem);
                dlg.ShowGroup(notes);
                Assert.Same(annotations, tabs.SelectedItem);
                dlg.ShowNothing();
                Assert.Same(annotations, tabs.SelectedItem);
                Assert.True(annotations.IsEnabled);
            });
        }

        /// <summary>C50 fifth amendment: what the tab shows of a cadence's arrival note.</summary>
        [Fact]
        public void The_annotations_of_a_cadence_note_name_its_place_and_the_kind_of_cadence()
        {
            RunOnStaThread(() =>
            {
                var c = TwoVoices();
                var note = EventsOn(c, 1).OfType<ZyNote>().First();
                note.Annotation = new NoteAnnotationRecord(note.MidiNoteNum, 0, (long)Q, NoteBindingKind.CadencePin, 255, -1, 0, 8,
                    new List<NoteChargeEntry>(),
                    new NoteCadenceRecord(1, NoteCadencePlace.Arrival, NoteCadenceKind.LowestFromTheFifth, true, true, true, false,
                        false, false, 9, 7, NoteCadenceVoicePart.RisesByStep, 0, false, 0),
                    Phrase: 2, AboveFinal: 7, AboveLowestVoice: 16);
                var dlg = new EventPropertiesDialog(note);
                var lines = new List<string> { "" };
                foreach (var inline in ((System.Windows.Documents.Paragraph)dlg.FindName("NoteAnnotationsParagraph")).Inlines)
                {
                    if (inline is System.Windows.Documents.LineBreak) lines.Add("");
                    else if (inline is System.Windows.Documents.Run run) lines[^1] += run.Text;
                }
                Assert.Contains("This note: the arrival (the final cadential event)", lines);
                Assert.Contains("Kind of cadence: authentic cadence, with a suspension", lines);
                Assert.Contains("Lowest voice: comes to A from its fifth", lines);
                Assert.Contains("Goal note: A, a fifth above the mode's final", lines);
                Assert.Contains("Where: arrives in measure 1, at the end of a phrase, inside the piece", lines);
                Assert.Contains("This voice: rises by step to A", lines);
                Assert.Contains("Against the lowest voice: a major third above, and an octave", lines);
                Assert.Contains("Pitch binding: fixed by the cadence plan", lines);
            });
        }

        /// <summary>Two voices, "Soprano" on channel 1 and "Alto" on channel 2, two quarter notes each in bar 1.</summary>
        private static Composition TwoVoices()
        {
            var c = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
            Assert.True(c.RenameChannel(1, "Soprano"));
            Assert.True(c.RenameChannel(2, "Alto"));
            foreach (int ch in new[] { 1, 2 })
                foreach (ulong at in new[] { 0UL, Q })
                    NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, at, 60 + ch,
                        new MetricLength(4), 90, ch);
            return c;
        }

        private static List<ChannelEvent> EventsOn(Composition c, int channel)
            => c.Measures.SelectMany(m => m.GetChannelBar(channel)!.Events).OrderBy(e => e.AbsoluteStartTime).ToList();

        private static List<string> Lines(EventPropertiesDialog dlg)
        {
            var lines = new List<string> { "" };
            foreach (var inline in ((System.Windows.Controls.TextBlock)dlg.FindName("ReadOnlyBlock")).Inlines)
            {
                if (inline is System.Windows.Documents.LineBreak) lines.Add("");
                else if (inline is System.Windows.Documents.Run run) lines[^1] += run.Text;
            }
            return lines;
        }

        private static string ChannelLine(EventPropertiesDialog dlg) => Lines(dlg).Single(l => l.StartsWith("Channel: "));

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try
                {
                    EnsureApplicationResources();
                    body();
                }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        private static void EnsureApplicationResources()
        {
            if (System.Windows.Application.Current != null) return;
            var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
            {
                app.Resources.MergedDictionaries.Add(new System.Windows.ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
                });
            }
        }
    }
}
