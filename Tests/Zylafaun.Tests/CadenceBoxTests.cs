using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;
using Zylafaun.Services.Serialization;
using Zylafaun.ViewModels;
using Zylafaun.Views;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Help;

namespace Zylafaun.Tests;

/// <summary>
/// C50 sixth amendment (his order 2026-12-15): a small square at the bottom of the piano roll's
/// annotation lane at each cadence's final event, its colour the kind of cadence; a click on it
/// names the kind.
/// </summary>
public class CadenceBoxTests
{
    private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    private static NoteAnnotationRecord Arrives(int number, NoteCadenceKind kind, bool evaded = false, int goal = 2)
        => new(60, 0, 0, NoteBindingKind.FreeDraw, 255, -1, 0, 0, new List<NoteChargeEntry>(),
            new NoteCadenceRecord(number, NoteCadencePlace.Arrival, kind, true, false, true, evaded, false, false, goal, 0,
                NoteCadenceVoicePart.ReachesTheGoal, 0, false, 0));

    /// <summary>C sharp to D over A to D, then G sharp to A over B to A.</summary>
    private static readonly int[][] Sung = { new[] { 64, 61, 62, 68, 69, 69, 67, 65 }, new[] { 45, 45, 50, 47, 45, 45, 48, 50 } };

    /// <summary>Two voices over two bars; both strike the arrivals, at bar 1 beat 3 and bar 2 beat 1.</summary>
    private static Composition Piece()
    {
        var c = new Composition(surfaceChannelCount: 2, initialMeasureCount: 2);
        foreach (int ch in new[] { 1, 2 })
            for (int i = 0; i < 8; i++)
                NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, (ulong)i * Q, Sung[ch - 1][i], new MetricLength(4), 90, ch);
        foreach (var n in Notes(c))
        {
            if (n.AbsoluteStartTime == 2 * Q) n.Annotation = Arrives(1, NoteCadenceKind.LowestFromTheFifth);
            if (n.AbsoluteStartTime == 4 * Q) n.Annotation = Arrives(2, NoteCadenceKind.LowestStepsDownAWholeTone, goal: 9);
        }
        return c;
    }

    private static IEnumerable<ZyNote> Notes(Composition c) => c.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>();

    [Fact]
    public void Each_cadence_is_read_once_at_its_arrival()
    {
        var c = Piece();
        Assert.Equal(new[] { (2 * Q, 1), (4 * Q, 2) }, CompositionCadences.Read(c).Select(x => (x.Arrival, x.MeasureNumber)));
        // The lower voice's arrival note changed by hand into another moment's: still one cadence.
        var notes = Notes(c).Where(n => n.Channel == 2).OrderBy(n => n.AbsoluteStartTime).ToList();
        notes[3].Annotation = notes[2].Annotation;
        notes[2].Annotation = null;
        Assert.Equal(2, CompositionCadences.Read(c).Count);
    }

    [Fact]
    public void The_kinds_of_cadence_have_colours_of_their_own()
    {
        // C50 eleventh amendment: the two cadences of the chant share one colour.
        Assert.Equal(AnnotationChannelLane.CadenceColor(Arrives(1, NoteCadenceKind.Occursus).Cadence!),
            AnnotationChannelLane.CadenceColor(Arrives(1, NoteCadenceKind.Clausula).Cadence!));
        var all = Enum.GetValues<NoteCadenceKind>().Where(k => k is not (NoteCadenceKind.LowestGoesElsewhere or NoteCadenceKind.Clausula))
            .Select(k => AnnotationChannelLane.CadenceColor(Arrives(1, k).Cadence!))
            .Append(AnnotationChannelLane.CadenceColor(Arrives(1, NoteCadenceKind.LowestGoesElsewhere, evaded: true).Cadence!)).ToList();
        Assert.Equal(all.Count, all.Distinct().Count());
    }

    [Fact]
    public void A_box_stands_on_the_lanes_lower_edge_at_each_arrival_and_names_the_cadence()
    {
        TestApplication.RunOnApplicationThread(() =>
        {
            var lane = new AnnotationChannelLane { Composition = Piece(), PixelsPerUnit = 40 };
            lane.Measure(new Size(400, 62));
            lane.Arrange(new Rect(0, 0, 400, 62));
            lane.RenderContent();
            var boxes = Boxes(lane);
            Assert.Equal(new[] { 80.0, 160.0 }, boxes.Select(b => Canvas.GetLeft(b) + AnnotationChannelLane.CadenceBoxSize / 2));
            Assert.NotEqual(((SolidColorBrush)boxes[0].BorderBrush).Color, ((SolidColorBrush)boxes[1].BorderBrush).Color);
            Assert.All(boxes, b => Assert.Null(b.Background));   // outlines: the bar shows through
            var popup = lane.ShowCadenceName((CompositionCadence)boxes[1].Tag);
            var told = ((StackPanel)((Border)popup.Child).Child).Children.OfType<TextBlock>().ToList();
            // The cadence's name and place, then its three parts (C50 ninth amendment), each under a bold heading.
            var lines = told.Take(3).ToList();
            Assert.Equal(CadencePassageWords.Lines(lane.Composition, (CompositionCadence)boxes[1].Tag).Select(l => (l.Heading ? FontWeights.Bold : FontWeights.SemiBold, GlossaryLinkedText.WithoutLinks(l.Text))),
                told.Skip(3).Select(t => (t.FontWeight, Words(t))));
            Assert.Equal(3, told.Skip(3).Count(t => t.FontWeight == FontWeights.Bold));
            Assert.Equal(new[] { "Stepwise cadence (clausula vera) on A, measure 2", "Inside the piece, at the end of a phrase", "A is the mode's final" },
                lines.Select(Words));
            // D567 second amendment: the word "cadence" by itself is no link. A Glossary word is
            // blue with no line under it; the other words are black on the help card's light
            // gray, a step heavier than a help card's.
            var links = lines.SelectMany(t => t.Inlines.OfType<Hyperlink>()).ToList();
            Assert.Equal(new[] { "clausula vera", "phrase", "final" }, links.Select(l => ((Run)l.Inlines.FirstInline).Text));
            Assert.All(links, l =>
            {
                Assert.Same(InformationCard.LinkBrush, l.Foreground);
                Assert.True(l.TextDecorations == null || l.TextDecorations.Count == 0, "no line under a Glossary word");
            });
            Assert.All(lines, t => Assert.Equal(Colors.Black, ((SolidColorBrush)t.Foreground).Color));
            Assert.Equal(FontWeights.Bold, lines[0].FontWeight);
            Assert.All(lines.Skip(1), t => Assert.Equal(FontWeights.SemiBold, t.FontWeight));
            var plate = (Border)popup.Child;
            Assert.Equal(Color.FromRgb(0xC0, 0xC0, 0xC0), ((SolidColorBrush)plate.Background).Color);
            Assert.Equal(new CornerRadius(8), plate.CornerRadius);
            popup.IsOpen = false;

            // The whole name "Authentic cadence" opens the entry that tells of it.
            popup = lane.ShowCadenceName((CompositionCadence)boxes[0].Tag);
            var name = ((StackPanel)((Border)popup.Child).Child).Children.OfType<TextBlock>().First();
            var whole = Assert.Single(name.Inlines.OfType<Hyperlink>());
            Assert.Equal("Authentic cadence", ((Run)whole.Inlines.FirstInline).Text);
            Assert.Equal("authentic-cadence", (string)whole.Tag);
            WritePicture((Border)popup.Child, popup);
            popup.IsOpen = false;
        });
    }

    /// <summary>D567 fourth amendment (his "Yes, glossary entry for the evaded cadence",
    /// 2026-12-25): the whole name "Evaded cadence" opens the entry that tells of it.</summary>
    [Fact]
    public void An_evaded_cadences_whole_name_opens_its_own_Glossary_entry()
    {
        var c = Piece();
        foreach (var n in Notes(c).Where(n => n.AbsoluteStartTime == 2 * Q))
        {
            n.Annotation = Arrives(1, NoteCadenceKind.LowestGoesElsewhere, evaded: true);
            if (n.Channel == 2) n.MidiNoteNum = 46;   // B flat, not D
        }
        string name = EventPropertiesDialog.CadenceLines(CompositionCadences.Read(c).First())[0];
        Assert.Equal("[Evaded cadence](glossary:evaded-cadence), directed to D, measure 1", name);
        Assert.NotNull(Zylafaun.Services.Help.GlossaryService.FindBySlug("evaded-cadence"));

        TestApplication.RunOnApplicationThread(() =>
        {
            var lane = new AnnotationChannelLane { Composition = c, PixelsPerUnit = 40 };
            lane.Measure(new Size(400, 62));
            lane.Arrange(new Rect(0, 0, 400, 62));
            lane.RenderContent();
            var popup = lane.ShowCadenceName((CompositionCadence)Boxes(lane)[0].Tag);
            var first = ((StackPanel)((Border)popup.Child).Child).Children.OfType<TextBlock>().First();
            var whole = Assert.Single(first.Inlines.OfType<Hyperlink>());
            Assert.Equal("Evaded cadence", ((Run)whole.Inlines.FirstInline).Text);
            Assert.Equal("evaded-cadence", (string)whole.Tag);
            WritePicture((Border)popup.Child, popup, "CADENCE_TEXT_PICTURE_EVADED");
            popup.IsOpen = false;
        });
    }

    /// <summary>The cadence's text as a picture, on the roll's dark ground: CADENCE_TEXT_PICTURE.</summary>
    private static void WritePicture(Border plate, System.Windows.Controls.Primitives.Popup popup, string variable = "CADENCE_TEXT_PICTURE")
    {
        string picture = Environment.GetEnvironmentVariable(variable) ?? "";
        if (picture.Length == 0) return;
        popup.IsOpen = false;
        popup.Child = null;
        var ground = new Border { Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E)), Child = plate };
        ground.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        ground.Arrange(new Rect(ground.DesiredSize));
        ground.UpdateLayout();
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(ground.ActualWidth * 2.25), (int)Math.Ceiling(ground.ActualHeight * 2.25), 216, 216, PixelFormats.Pbgra32);
        bmp.Render(ground);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using var o = File.Create(picture);
        png.Save(o);
    }

    /// <summary>C50 eighth amendment: the suspension is told in the measure it stands in, by its
    /// figure against the lowest voice, and the goal note by its place in the mode. The notes are
    /// those of the Dorian listening piece at its measures 21 to 23.</summary>
    [Fact]
    public void The_suspension_is_told_in_its_own_measure_and_the_goal_by_its_place_in_the_mode()
    {
        var c = new Composition(surfaceChannelCount: 3, initialMeasureCount: 3);
        void Note(int ch, int beat, int beats, int pitch)
            => NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, (ulong)beat * Q, pitch,
                beats == 4 ? new MetricLength(1) : new MetricLength(2), 90, ch);
        Note(1, 0, 2, 67); Note(1, 2, 2, 69); Note(1, 4, 2, 69); Note(1, 6, 2, 68); Note(1, 8, 2, 69);
        Note(2, 0, 2, 59); Note(2, 2, 2, 57); Note(2, 4, 4, 59); Note(2, 8, 2, 60);
        Note(3, 0, 2, 48); Note(3, 2, 2, 53); Note(3, 4, 4, 52); Note(3, 8, 2, 57);
        foreach (var n in Notes(c))
        {
            bool soprano = n.Channel == 1;
            var place = n.AbsoluteStartTime == 8 * Q ? NoteCadencePlace.Arrival : NoteCadencePlace.Approach;
            n.Annotation = Arrives(3, NoteCadenceKind.LowestFromTheFifth, goal: 9) with
            {
                Cadence = new NoteCadenceRecord(3, place, NoteCadenceKind.LowestFromTheFifth, true, true, true, false, false, false, 9, 7,
                    soprano ? NoteCadenceVoicePart.RisesByStep : NoteCadenceVoicePart.StrikesAnotherNote, 0, false, 0),
            };
            if (soprano && n.AbsoluteStartTime == 4 * Q) n.Tie = TieFlags.Left;
            if (soprano && n.AbsoluteStartTime == 2 * Q) n.Tie = TieFlags.Right;
            if (soprano && n.MidiNoteNum == 69 && n.AbsoluteStartTime < 8 * Q)
                n.Role = CounterpointNoteRole.Make(DissonanceRole.Suspension76);
        }
        Assert.Equal(new[]
        {
            "Authentic cadence on A, measure 3", "Inside the piece, at the end of a phrase",
            "A is a fifth above the mode's final, D", "Prepared by a 4-3 suspension in measure 2",
        }, EventPropertiesDialog.CadenceLines(CompositionCadences.Read(c).Single()).Select(GlossaryLinkedText.WithoutLinks));
    }

    /// <summary>Writes every cadence's lines for the pieces of a folder: CADENCE_LINES_FOLDER,
    /// CADENCE_LINES_OUT.</summary>
    [Fact]
    public void Writes_the_lines_of_every_cadence()
    {
        string folder = Environment.GetEnvironmentVariable("CADENCE_LINES_FOLDER") ?? "";
        if (folder.Length == 0) return;
        File.WriteAllLines(Environment.GetEnvironmentVariable("CADENCE_LINES_OUT")!, Directory.GetFiles(folder, "*.zycomp")
            .SelectMany(f => CompositionFileService.Load(f).Composition is var piece ? CompositionCadences.Read(piece)
                .Select(c => string.Join(" | ", EventPropertiesDialog.CadenceLines(c).Select(GlossaryLinkedText.WithoutLinks))
                    + string.Concat(CadencePassageWords.Lines(piece, c).Select(l => (l.Heading ? "\n  " : "\n    ") + GlossaryLinkedText.WithoutLinks(l.Text))))
                .Prepend("== " + Path.GetFileNameWithoutExtension(f)) : Array.Empty<string>()));
    }

    /// <summary>In the piano roll itself (called from its one window test): a click on a box puts
    /// the cursor on the cadence's final event and opens the name, which stays open when the
    /// roll scrolls to bring the cursor clear of the window's edge.</summary>
    internal static void CheckRoll(PianoRollView view, PianoRollViewModel vm, Action<Composition> open, Action<int> pump)
    {
        var c = new Composition(surfaceChannelCount: 2, initialMeasureCount: 60);
        var at = new ulong[] { 8 * Q, 120 * Q };
        foreach (int ch in new[] { 1, 2 })
            for (int i = 0; i < 240; i++)
                NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, (ulong)i * Q, 60 + ch, new MetricLength(4), 90, ch);
        foreach (var n in Notes(c).Where(n => at.Contains(n.AbsoluteStartTime)))
            n.Annotation = Arrives(n.AbsoluteStartTime == at[0] ? 1 : 2, NoteCadenceKind.LowestFromTheFifth);
        open(c);
        vm.Mode = PianoRollViewModel.PianoRollMode.Composition;
        pump(600);

        var lane = Find<AnnotationChannelLane>(view).Single(l => Boxes(l).Count > 0);
        var scroll = view.TimelineScrollViewer;
        foreach (int i in new[] { 0, 1 })
        {
            double x = Canvas.GetLeft(Boxes(lane)[i]);
            if (i == 1) scroll.ScrollToHorizontalOffset(x - scroll.ViewportWidth + 20);
            pump(300);
            double before = scroll.HorizontalOffset;
            var box = Boxes(lane)[i];
            var middle = box.TranslatePoint(new Point(box.Width / 2, box.Height / 2), lane);
            var hit = (UIElement)lane.InputHitTest(middle);
            hit.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
            pump(300);
            Assert.Equal(at[i], vm.CursorChronon);
            Assert.True(lane.CadenceNameIsOpen, $"the name of cadence {i + 1} is open");
            Assert.Equal(i == 1, scroll.HorizontalOffset > before);
            if (i == 0) continue;

            // A click on a Glossary word in the text opens its entry.
            // (The Glossary stands open, unshown: this test's thread is not the Application's.)
            var glossary = new GlossaryWindow();
            var text = lane.CadenceText!;
            var final = text.Children.OfType<TextBlock>().SelectMany(t => t.Inlines.OfType<Hyperlink>()).Single(l => (string)l.Tag == "final-finalis");
            final.RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent, final));
            Assert.Same(glossary, GlossaryWindow.Current);
            Assert.Equal("final-finalis", ((Services.Help.GlossaryEntry)glossary.TermList.SelectedItem).Slug);
            glossary.Close();
        }
    }

    private static string Words(TextBlock line) => string.Concat(line.Inlines.Select(i => i switch
    {
        Run run => run.Text,
        Hyperlink link => ((Run)link.Inlines.FirstInline).Text,
        _ => "",
    }));

    private static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T found) yield return found;
            foreach (var deeper in Find<T>(child)) yield return deeper;
        }
    }

    /// <summary>Draws the text of the cadence that arrives in a measure of a piece on disk: CADENCE_BOX_FILE,
    /// CADENCE_TEXT_MEASURE, CADENCE_TEXT_PICTURE.</summary>
    [Fact]
    public void Writes_a_picture_of_one_cadences_text()
    {
        if (!int.TryParse(Environment.GetEnvironmentVariable("CADENCE_TEXT_MEASURE"), out int measure)) return;
        TestApplication.RunOnApplicationThread(() =>
        {
            var lane = new AnnotationChannelLane { Composition = CompositionFileService.Load(Environment.GetEnvironmentVariable("CADENCE_BOX_FILE")!).Composition, PixelsPerUnit = 6, Width = 1400 };
            lane.Measure(new Size(1400, 90));
            lane.Arrange(new Rect(0, 0, 1400, 90));
            lane.RenderContent();
            var popup = lane.ShowCadenceName(CompositionCadences.Read(lane.Composition).First(c => c.MeasureNumber == measure));
            WritePicture((Border)popup.Child, popup);
        });
    }

    /// <summary>Draws the lane for a piece on disk: CADENCE_BOX_FILE, CADENCE_BOX_PICTURE.</summary>
    [Fact]
    public void Writes_a_picture_of_the_lane()
    {
        string file = Environment.GetEnvironmentVariable("CADENCE_BOX_FILE") ?? "";
        if (file.Length == 0) return;
        TestApplication.RunOnApplicationThread(() =>
        {
            var lane = new AnnotationChannelLane { Composition = CompositionFileService.Load(file).Composition, PixelsPerUnit = 6, Width = 1400 };
            lane.Measure(new Size(1400, 90));
            lane.Arrange(new Rect(0, 0, 1400, 90));
            lane.RenderContent();
            lane.UpdateLayout();
            var bmp = new RenderTargetBitmap(2100, 135, 144, 144, PixelFormats.Pbgra32);
            bmp.Render(lane);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using var o = File.Create(Environment.GetEnvironmentVariable("CADENCE_BOX_PICTURE")!);
            png.Save(o);
        });
    }

    private static List<Border> Boxes(DependencyObject root)
    {
        var found = new List<Border>();
        void Walk(DependencyObject at)
        {
            if (at is Border { Tag: CompositionCadence } box) found.Add(box);
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++) Walk(VisualTreeHelper.GetChild(at, i));
        }
        Walk(root);
        return found.OrderBy(Canvas.GetLeft).ToList();
    }
}
