using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Settings;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views.Help;

/// <summary>
/// The card an <see cref="HelpCard"/> shows: the explanation window that
/// stands in for a plain WPF tooltip when a control needs more than one line.
/// It wears the same look as <see cref="Views.Dialogs.NotificationWindow"/> —
/// borderless medium light grey card, rounded corners, black text, drop shadow —
/// and holds a top lane — the control's title at the left, and hard against the
/// right edge the standing note "Click to pin, click again to close" — then the
/// wrapped explanation and a "Don't show this tip again" checkbox.
///
/// Left alone it dismisses itself: it holds for <see cref="InitialHoldSeconds"/>,
/// then fades to nothing over <see cref="FadeSeconds"/> and closes. The pointer
/// resting on the card cancels that fade for as long as it stays there.
///
/// The FIRST click on the card PINS it: the fade stops and the card returns to full
/// opacity. The SECOND click CLOSES it (D95 sixth amendment, 2026-08-08 — two single
/// clicks, not one double click). A click on the checkbox toggles the checkbox and
/// does neither.
///
/// Holding the left button down and moving MOVES the card. Pressing it has already
/// pinned it, so it stays where it is put; the release that ends a move is not a
/// click and does not close it. A press on the checkbox neither pins nor moves.
///
/// Two things end a pinned card: a click anywhere on it but the checkbox, and the
/// user activating the control it explains (see <see cref="HelpCard"/>).
/// Nothing else takes it away — the card carries no close control of its own.
///
/// While the card is being edited nothing takes it away but its own Save and Cancel
/// (D604): it goes neither at a click on it nor when its control is used, and a window it
/// would close with asks first.
///
/// Checking the box records the tip's key through <see cref="InfoDialogSuppression"/>,
/// the same store the notification and message-box checkboxes write, so
/// Settings ▸ "Restore suppressed notices" brings tips back too.
/// </summary>
public partial class HelpCardWindow : Window
{
    /// <summary>Seconds the card holds at full opacity before it starts fading.</summary>
    public const double InitialHoldSeconds = 1.25;

    /// <summary>Seconds the card takes to fade from full opacity to nothing.</summary>
    public const double FadeSeconds = 0.5;

    /// <summary>Shorter hold used when the pointer leaves the card after resting on it.</summary>
    private const double ReHoldSeconds = 1.0;

    /// <summary>Gap in device-independent units between the explained control and the card.</summary>
    private const double GapFromTarget = 6.0;

    /// <summary>Width of the transparent shadow margin around the visible card.</summary>
    private const double ShadowMargin = 12.0;

    /// <summary>Room left for the card's title, checkbox and edges when the height of its
    /// words is first held to the main screen's; <see cref="PlaceNear"/> then holds it to
    /// the screen the card stands on.</summary>
    private const double RoomRoundTheWords = 120.0;

    private readonly string _suppressionKey;
    private readonly string _suppressionTitle;
    private bool _closing;
    private int _fadeGeneration;
    private string _closeReason = "fade";
    private Point _dragStart;
    private bool _dragArmed;
    private bool _dragged;
    private bool _pinnedBeforePress;

    /// <summary>Name this card reports itself by in the Inspector log.</summary>
    public string TraceName { get; set; } = "tip";

    /// <summary>True once the user has clicked the card. A pinned card never fades.</summary>
    public bool IsPinned { get; private set; }

    /// <summary>Raised the moment the user pins the card by clicking it.</summary>
    public event EventHandler? Pinned;

    // The card's words as they stand — the ones an edit is matched against in the
    // XAML source, and replaced by a saved edit.
    private string _title;
    private string _text;

    /// <summary>
    /// Raised when an edit of the card is saved, with the new title and text, so the
    /// control the card explains can be given the new words at once.
    /// </summary>
    public event Action<string, string>? EditSaved;

    /// <summary>
    /// Whether the card offers its ✎ edit button. Set from whether the project's
    /// source folder is reachable, since that is where a saved edit is written.
    /// </summary>
    public bool CanEdit
    {
        get => EditButton.Visibility == Visibility.Visible;
        set => EditButton.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>True while the title and text stand as text boxes.</summary>
    public bool IsEditing => EditPanel.Visibility == Visibility.Visible;

    /// <summary>
    /// What makes the card's parts, for a card the code puts together
    /// (<see cref="HelpCard.PartsProperty"/>, his order 2026-12-19); null for a card
    /// authored in XAML. The editor then shows a box for each written part in place of
    /// the title and text boxes: the title is the control's own name, not words of the card.
    /// </summary>
    internal Func<IReadOnlyList<HelpCardPart>>? MakeParts { get; set; }

    /// <summary>The editor's box for each written part, with the part it edits.</summary>
    private readonly List<(TextBox Box, HelpCardPart Part)> _partBoxes = new();

    /// <summary>The box a note to Claude goes into: the one the cursor was in last.</summary>
    private TextBox? _noteBox;

    public HelpCardWindow(string title, string text, string suppressionKey, string suppressionTitle)
    {
        InitializeComponent();
        _suppressionKey = suppressionKey;
        _suppressionTitle = suppressionTitle;

        if (!string.IsNullOrWhiteSpace(title))
        {
            TitleText.Text = title;
            TitleText.Visibility = Visibility.Visible;
        }
        BodyScroll.MaxHeight = Math.Max(100, SystemParameters.WorkArea.Height - RoomRoundTheWords);
        RenderBodyText(text ?? string.Empty);
        _title = title ?? string.Empty;
        _text = text ?? string.Empty;

        // The pointer arriving and leaving is not logged: it happens on every stray
        // movement and would bury everything else in the Inspector.
        MouseEnter += (_, _) => CancelFade();
        MouseLeave += (_, _) => { if (!IsPinned) BeginFade(ReHoldSeconds); };
        PreviewMouseLeftButtonDown += OnCardMouseDown;
        PreviewMouseMove += OnCardMouseMove;
        PreviewMouseLeftButtonUp += OnCardMouseUp;
    }

    /// <summary>
    /// Places the card CLOSE TO the control it explains (D293 first amendment,
    /// his order 2026-10-31: "the cards need to appear close to the item"; a
    /// card can always be dragged away): beside the control — below, above,
    /// right, then left — and NEVER over the control itself. D293's first
    /// choice, fully outside the window that holds the control, is retired: in
    /// a wide dialog it stood the card far from what it explained. Only when
    /// the card fits nowhere does it fall back to the old clamped
    /// below-the-control spot, pushed sideways off the control when it can be.
    /// All arithmetic is in the work area of the CONTROL's own monitor. Call
    /// after Show(), once SizeToContent has settled the window's size.
    /// </summary>
    public void PlaceNear(FrameworkElement target)
    {
        if (PresentationSource.FromVisual(target) is not { } source) return;

        Matrix fromDevice = source.CompositionTarget.TransformFromDevice;
        Point physTL = target.PointToScreen(new Point(0, 0));
        Point physBR = target.PointToScreen(new Point(target.ActualWidth, target.ActualHeight));
        var control = new Rect(fromDevice.Transform(physTL), fromDevice.Transform(physBR));

        // The control's own monitor, asked by the physical point at its center.
        Rect area = MonitorWorkArea.ForPhysicalPoint(
            new NearInvocationPlacement.POINT
            {
                X = (int)((physTL.X + physBR.X) / 2),
                Y = (int)((physTL.Y + physBR.Y) / 2),
            }, this);

        // A card taller than this screen: its words scroll, so all of it stands on the screen.
        double tooTall = ActualHeight - 2 * ShadowMargin - area.Height;
        if (tooTall > 0)
        {
            BodyScroll.MaxHeight = Math.Max(100, BodyScroll.ActualHeight - tooTall);
            UpdateLayout();
        }

        // All candidate positions are for the VISIBLE card; the window origin
        // is ShadowMargin up-left of it (the shadow may overhang the edges).
        double visW = Math.Max(1, ActualWidth - 2 * ShadowMargin);
        double visH = Math.Max(1, ActualHeight - 2 * ShadowMargin);
        double alignX = Clamp(control.Left, area.Left, Math.Max(area.Left, area.Right - visW));
        double alignY = Clamp(control.Top, area.Top, Math.Max(area.Top, area.Bottom - visH));

        // Beside the control.
        var candidates = new System.Collections.Generic.List<Rect>();
        candidates.Add(new Rect(alignX, control.Bottom + GapFromTarget, visW, visH));
        candidates.Add(new Rect(alignX, control.Top - GapFromTarget - visH, visW, visH));
        candidates.Add(new Rect(control.Right + GapFromTarget, alignY, visW, visH));
        candidates.Add(new Rect(control.Left - GapFromTarget - visW, alignY, visW, visH));

        foreach (var r in candidates)
        {
            if (r.Left >= area.Left && r.Top >= area.Top
                && r.Right <= area.Right && r.Bottom <= area.Bottom
                && !r.IntersectsWith(control))
            {
                Left = r.X - ShadowMargin;
                Top = r.Y - ShadowMargin;
                return;
            }
        }

        // Nothing fits whole: the old clamped below-the-control placement,
        // pushed sideways off the control when that leaves it overlapping.
        var fallback = new Rect(
            alignX,
            Clamp(control.Bottom + GapFromTarget, area.Top, Math.Max(area.Top, area.Bottom - visH)),
            visW, visH);
        if (fallback.IntersectsWith(control))
        {
            if (control.Right + GapFromTarget + visW <= area.Right)
                fallback.X = control.Right + GapFromTarget;
            else if (control.Left - GapFromTarget - visW >= area.Left)
                fallback.X = control.Left - GapFromTarget - visW;
        }
        Left = fallback.X - ShadowMargin;
        Top = fallback.Y - ShadowMargin;

        static double Clamp(double value, double low, double high)
            => Math.Max(low, Math.Min(value, high));
    }

    /// <summary>
    /// Starts the hold-then-fade that dismisses the card by itself. The fade is
    /// stamped with a generation number and its Completed handler acts only on the
    /// current stamp, so a fade that was cancelled or replaced cannot close a card
    /// that is meant to stay.
    /// </summary>
    public void BeginFade(double holdSeconds)
    {
        if (IsPinned) return;
        int generation = ++_fadeGeneration;
        var fade = new DoubleAnimation
        {
            From = 1.0,
            To = 0.0,
            BeginTime = TimeSpan.FromSeconds(holdSeconds),
            Duration = TimeSpan.FromSeconds(FadeSeconds),
            FillBehavior = FillBehavior.HoldEnd,
        };
        fade.Completed += (_, _) =>
        {
            if (generation != _fadeGeneration || IsPinned) return;
            _closeReason = "faded out";
            CloseOnce();
        };
        BeginAnimation(OpacityProperty, fade);
    }

    /// <summary>Stops any running fade and returns the card to full opacity.</summary>
    public void CancelFade()
    {
        _fadeGeneration++;
        BeginAnimation(OpacityProperty, null);
        Opacity = 1.0;
    }

    private void OnCardMouseDown(object sender, MouseButtonEventArgs e)
    {
        // A click on the checkbox (or its label) toggles it and must not pin the
        // card or start a drag. The same for the ✎ button and everything in the
        // editor — a click in the text boxes is typing, not a card gesture.
        if (IsEditorPart(e.OriginalSource)) return;
        // The scroll bar scrolls; it does not move the card. The card is being read, so it stays.
        if (IsScrollBar(e.OriginalSource)) { Pin(); return; }
        _dragStart = e.GetPosition(this);
        _dragArmed = true;
        _dragged = false;
        // Whether the card was ALREADY pinned before this press is what tells the
        // first click from the second; Pin() below would otherwise erase the
        // difference.
        _pinnedBeforePress = IsPinned;
        Pin();
    }

    /// <summary>
    /// The SECOND click closes the card (D95 sixth amendment, 2026-08-08: two single
    /// clicks, not one double click). The first click pins it, as it always has; a
    /// click on the card once it is pinned ends it. A release that ends a move is not
    /// a click and does not close the card — it is put where the user put it and
    /// stays there. The checkbox is exempt, as it is from every other card gesture.
    /// </summary>
    private void OnCardMouseUp(object sender, MouseButtonEventArgs e)
    {
        _dragArmed = false;
        if (_dragged) { _dragged = false; return; }
        if (!_pinnedBeforePress) return;
        if (IsEditing || IsEditorPart(e.OriginalSource) || IsScrollBar(e.OriginalSource)) return;
        CloseOnce("second click");
    }

    /// <summary>
    /// The parts of the card exempt from its click/pin/close/drag gestures: the
    /// checkbox, the ✎ button, the editor with its text boxes and buttons, and a
    /// Glossary word.
    /// </summary>
    private bool IsEditorPart(object originalSource) =>
        CameFrom(originalSource, DontShowAgainCheckBox)
        || CameFrom(originalSource, EditButton)
        || CameFrom(originalSource, EditPanel)
        || IsGlossaryWord(originalSource);

    /// <summary>The scroll bar of a card taller than the screen.</summary>
    private static bool IsScrollBar(object originalSource)
    {
        for (var cur = originalSource as DependencyObject; cur is Visual; cur = VisualTreeHelper.GetParent(cur))
            if (cur is System.Windows.Controls.Primitives.ScrollBar) return true;
        return false;
    }

    private static bool IsGlossaryWord(object originalSource)
    {
        for (var cur = originalSource as DependencyObject; cur is System.Windows.Documents.TextElement;
             cur = LogicalTreeHelper.GetParent(cur))
            if (cur is System.Windows.Documents.Hyperlink) return true;
        return false;
    }

    // ── Editing the card (his order 2026-08-23) ──

    /// <summary>
    /// ✎: the title and text become text boxes holding the card's words. The card is
    /// pinned first so it cannot fade out from under the edit, and the window is
    /// activated so the text boxes take the keyboard.
    /// </summary>
    private void OnEditClick(object sender, RoutedEventArgs e)
    {
        OpenEditor();
        Dispatcher.BeginInvoke(new Action(KeepOnScreen), System.Windows.Threading.DispatcherPriority.Loaded);
        Activate();
        if (_noteBox == null) return;
        _noteBox.Focus();
        _noteBox.CaretIndex = _noteBox.Text.Length;
    }

    /// <summary>Pins the card and puts its words into the editor's boxes, without taking
    /// the keyboard (the tests open the editor so).</summary>
    internal void OpenEditor()
    {
        Pin();
        EditStatusText.Visibility = Visibility.Collapsed;
        if (MakeParts != null) FillPartBoxes(MakeParts());
        else
        {
            TitleEditBox.Text = _title;
            BodyEditBox.Text = _text;
            _noteBox = BodyEditBox;
        }
        SetEditing(true);
    }

    /// <summary>The editor is taller than the card was: where its lower edge, with the
    /// Save button, would stand below the screen, the card moves toward the screen's top.</summary>
    private void KeepOnScreen()
    {
        if (PresentationSource.FromVisual(this) == null) return;
        Point corner = PointToScreen(new Point(ShadowMargin, ShadowMargin));
        Rect area = MonitorWorkArea.ForPhysicalPoint(
            new NearInvocationPlacement.POINT { X = (int)corner.X, Y = (int)corner.Y }, this);
        double below = Top + ActualHeight - ShadowMargin - area.Bottom;
        if (below > 0) Top = Math.Max(area.Top - ShadowMargin, Top - below);
    }

    /// <summary>The editor of a card of parts: a text box for each written part, the parts
    /// the program makes drawn between them as they stand on the card.</summary>
    private void FillPartBoxes(IReadOnlyList<HelpCardPart> parts)
    {
        PartsEditPanel.Children.Clear();
        _partBoxes.Clear();
        _noteBox = null;
        foreach (HelpCardPart part in parts)
        {
            if (part.Words.Trim().Length == 0) continue;
            if (part.Save == null)
            {
                var made = new StackPanel { Margin = new Thickness(4, 0, 4, 8) };
                RenderLines(made, part.Shown);
                PartsEditPanel.Children.Add(made);
                continue;
            }
            if (part.Heading is { } heading)
            {
                var entry = new StackPanel { Margin = new Thickness(4, 0, 4, 2) };
                RenderLines(entry, $"**{heading}**");
                PartsEditPanel.Children.Add(entry);
            }
            var box = new TextBox
            {
                Text = part.Words,
                FontSize = 12,
                Foreground = Brushes.Black,
                Background = Brushes.White,
                BorderBrush = BodyEditBox.BorderBrush,
                Padding = new Thickness(3, 2, 3, 2),
                Margin = new Thickness(0, 0, 0, 8),
                TextWrapping = TextWrapping.Wrap,
                AcceptsReturn = true,
                MinHeight = 50,   // as tall as its words; PartsScroll scrolls the boxes together
                ToolTip = part.Values.Count == 0 ? BodyEditBox.ToolTip
                    : "The program puts in " + string.Join(", ", part.Values.Keys.Select(name => "{" + name + "}")),
            };
            box.GotKeyboardFocus += (_, _) => _noteBox = box;
            PartsEditPanel.Children.Add(box);
            _partBoxes.Add((box, part));
            _noteBox ??= box;
        }
    }

    private void OnCancelEditClick(object sender, RoutedEventArgs e)
    {
        SetEditing(false);
    }

    /// <summary>The opening and closing of a note to Claude, as the help window writes
    /// them into a help page (D457).</summary>
    private const string NoteOpening = "<!-- FOR-CLAUDE: ";
    private const string NoteClosing = " -->";

    /// <summary>
    /// Insert note to Claude (D457, his order 2026-11-06, "as we do with the help
    /// windows"): a hidden note at the cursor in the card's text,
    /// <c>&lt;!-- FOR-CLAUDE:  --&gt;</c>, the cursor placed inside so typing can start
    /// at once. Saved with the text into the tip's XAML; the card never shows it
    /// (<see cref="WithoutNotes"/>); a later Claude session digests each note, corrects
    /// the card, and deletes the note (help-audit.ps1 reports the cards holding notes).
    /// </summary>
    private void OnInsertNoteClick(object sender, RoutedEventArgs e)
    {
        if (_noteBox == null) return;
        int caret = _noteBox.CaretIndex;
        _noteBox.Text = _noteBox.Text.Insert(caret, NoteOpening + NoteClosing);
        _noteBox.Focus();
        _noteBox.CaretIndex = caret + NoteOpening.Length;
    }

    private static readonly System.Text.RegularExpressions.Regex NotePattern =
        new(@"<!--.*?-->", System.Text.RegularExpressions.RegexOptions.Singleline);

    /// <summary>The card's text with every hidden note taken out (D457): what the card
    /// shows. A note standing alone on its line takes its line with it.</summary>
    internal static string WithoutNotes(string text)
    {
        string normalized = (text ?? string.Empty).Replace("\r\n", "\n");
        if (!normalized.Contains("<!--", StringComparison.Ordinal)) return normalized;
        var kept = new System.Text.StringBuilder(normalized.Length);
        foreach (string line in NotePattern.Replace(normalized, "\u0001").Split('\n'))
        {
            string stripped = line.Replace("\u0001", string.Empty);
            // A line that held only a note goes; a line with words beside a note keeps them.
            if (stripped.Trim().Length == 0 && line.Contains('\u0001')) continue;
            if (kept.Length > 0) kept.Append('\n');
            kept.Append(stripped.TrimEnd());
        }
        return kept.ToString();
    }

    /// <summary>
    /// Save: the edited words go into the XAML file that authors this tip, onto every
    /// control there with the same card (through <see cref="HelpCardSource"/>), and onto
    /// the live control (through <see cref="EditSaved"/>), and the card shows them. When
    /// the words cannot be placed in the source — no project folder, or no authoring
    /// found — the live control still takes them for this run and the card says so.
    /// </summary>
    private void OnSaveEditClick(object sender, RoutedEventArgs e) => SaveEdit();

    private string TypedTitle => (TitleEditBox.Text ?? string.Empty).Replace("\r\n", "\n").Trim();
    private string TypedText => TypedIn(BodyEditBox);
    private static string TypedIn(TextBox box) => (box.Text ?? string.Empty).Replace("\r\n", "\n").TrimEnd();

    /// <summary>True while the editor holds words that differ from the card's.</summary>
    private bool HoldsUnsavedWords => IsEditing && (MakeParts != null
        ? _partBoxes.Any(p => TypedIn(p.Box) != p.Part.Words.TrimEnd())
        : TypedTitle != _title.Trim() || TypedText != _text.Replace("\r\n", "\n").TrimEnd());

    /// <summary>Saves the edit; false when the words could not be kept in a file.</summary>
    private bool SaveEdit()
    {
        if (MakeParts != null) return SaveParts();

        string newTitle = TypedTitle;
        string newText = TypedText;
        if (WithoutNotes(newText).Trim().Length == 0)
        {
            ShowEditStatus("The text cannot be empty — a tip with no text is no tip. Cancel to leave the card as it was.");
            return false;
        }

        string? failure = null;
        string? written = null;
        try
        {
            written = HelpCardSource.WriteBack(_title, _text, newTitle, newText);
        }
        catch (Exception ex)
        {
            failure = ex.Message;
        }

        _title = newTitle;
        _text = newText;
        TitleText.Text = newTitle;
        TitleText.Visibility = newTitle.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        RenderBodyText(newText);
        EditSaved?.Invoke(newTitle, newText);

        SetEditing(false);
        if (failure != null)
        {
            ShowEditStatus(failure);
            TraceLogger.LogInspectorEvent("HelpCard", $"{TraceName}: edit NOT written to source — {failure}");
        }
        else
        {
            TraceLogger.LogInspectorEvent("HelpCard", $"{TraceName}: edit written into {written}");
        }
        return failure == null;
    }

    // ── A window that closes under an open editor (D604) ──

    /// <summary>The windows whose closing would take the card with it, listened to while it is edited.</summary>
    private readonly List<Window> _windowsUnderneath = new();

    /// <summary>For the tests: the answer to the question below, in place of its box.</summary>
    [ThreadStatic] internal static Func<SaveClearChoice>? AnswerInTests;

    private void ListenToWindowsUnderneath(bool listen)
    {
        foreach (Window window in _windowsUnderneath) window.Closing -= OnWindowUnderneathClosing;
        _windowsUnderneath.Clear();
        if (!listen) return;
        for (Window? window = Owner; window != null; window = window.Owner)
        {
            window.Closing += OnWindowUnderneathClosing;
            _windowsUnderneath.Add(window);
        }
    }

    /// <summary>
    /// The card closes with the window it stands on, and nothing he typed is lost without a
    /// question (D212): Save &amp; Close, Close, or Cancel, which keeps the window open. Words
    /// that could not be saved keep it open too, the card saying why.
    /// </summary>
    private void OnWindowUnderneathClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (e.Cancel || !HoldsUnsavedWords) return;
        SaveClearChoice choice = AnswerInTests?.Invoke() ?? SaveClearConfirmDialog.Show(this,
            _title.Length > 0 ? $"The help card “{_title}” holds an edit that is not saved." : "A help card holds an edit that is not saved.",
            "Help card", "Save & Close", "Close",
            "Saves the card, then closes the window", "Closes the window; the edit is lost", "Keeps the window and the card open");
        switch (choice)
        {
            case SaveClearChoice.SaveAndClear: e.Cancel = !SaveEdit(); break;
            case SaveClearChoice.ClearWithoutSave: SetEditing(false); break;
            default: e.Cancel = true; break;
        }
    }

    /// <summary>
    /// Save, on a card of parts: each part whose words were changed is written where it is
    /// written, and the card is put together again from its parts. When one cannot be
    /// written the card says why and the editor stays open with the words typed, so
    /// nothing typed is lost; the parts already written stay written.
    /// </summary>
    private bool SaveParts()
    {
        if (_partBoxes.Any(p => WithoutNotes(p.Box.Text).Trim().Length == 0))
        {
            ShowEditStatus("The text cannot be empty. Cancel to leave the card as it was.");
            return false;
        }
        foreach (var (box, part) in _partBoxes)
        {
            string words = TypedIn(box);
            if (words == part.Words) continue;
            try
            {
                string written = part.Save!(words);
                TraceLogger.LogInspectorEvent("HelpCard", $"{TraceName}: edit written into {written}");
            }
            catch (Exception ex)
            {
                ShowEditStatus(ex.Message);
                TraceLogger.LogInspectorEvent("HelpCard", $"{TraceName}: edit NOT written — {ex.Message}");
                return false;
            }
        }

        EditStatusText.Visibility = Visibility.Collapsed;
        _text = HelpCardPart.Text(MakeParts!());
        RenderBodyText(_text);
        EditSaved?.Invoke(_title, _text);
        SetEditing(false);
        return true;
    }

    /// <summary>
    /// Puts the card's words into <see cref="BodyPanel"/>, one wrapped line per
    /// block. Two markings carry the D291/D292 card form: a **double-asterisk**
    /// span draws BOLD (the entry headings, left-justified like every line),
    /// and a line written with two or more leading spaces draws INDENTED under
    /// the heading above it, holding the indent when it wraps. A blank line
    /// separates paragraphs. Markers and leading spaces are authoring text:
    /// the XAML source and the ✎ editor keep them verbatim; only the displayed
    /// card interprets them. An unpaired ** renders as the literal characters.
    /// Words written [words](glossary:file-name) open that Glossary entry beside
    /// the card, at their first appearance on it (D567 first amendment).
    /// Hidden notes to Claude (D457) are never shown.
    /// </summary>
    private void RenderBodyText(string text)
    {
        BodyPanel.Children.Clear();
        RenderLines(BodyPanel, text);
    }

    private void RenderLines(StackPanel into, string text)
    {
        bool gapPending = false;
        var linked = new System.Collections.Generic.HashSet<string>();
        foreach (string raw in WithoutNotes(text).Split('\n'))
        {
            if (raw.Trim().Length == 0)
            {
                gapPending = into.Children.Count > 0;
                continue;
            }
            bool indented = raw.StartsWith("  ", StringComparison.Ordinal);
            var block = new System.Windows.Controls.TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Foreground = Brushes.Black,
                FontSize = 12,
                Margin = new Thickness(indented ? 14 : 0, gapPending ? 6 : 0, 0, 0),
            };
            // Blue, with no line under it, as on an information card (D567 third amendment).
            GlossaryLinkedText.Append(block.Inlines, indented ? raw.TrimStart(' ') : raw, linked, InformationCard.LinkBrush,
                slug => GlossaryWindow.ShowLinkedEntry(slug, this));
            into.Children.Add(block);
            gapPending = false;
        }
    }

    private void SetEditing(bool editing)
    {
        ListenToWindowsUnderneath(editing);
        EditPanel.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
        bool ofParts = MakeParts != null;
        TitleEditBox.Visibility = ofParts ? Visibility.Collapsed : Visibility.Visible;
        BodyEditBox.Visibility = ofParts ? Visibility.Collapsed : Visibility.Visible;
        PartsScroll.Visibility = ofParts ? Visibility.Visible : Visibility.Collapsed;
        BodyPanel.Visibility = editing ? Visibility.Collapsed : Visibility.Visible;
        // The title of a card of parts is not edited, so it stays in sight.
        TitleText.Visibility = (editing && !ofParts) || _title.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        DontShowAgainCheckBox.Visibility = editing ? Visibility.Hidden : Visibility.Visible;
        EditButton.IsEnabled = !editing;
    }

    private void ShowEditStatus(string message)
    {
        EditStatusText.Text = message;
        EditStatusText.Visibility = Visibility.Visible;
    }

    /// <summary>
    /// Moves the card under a held left button. The drag only begins once the
    /// pointer has travelled past the system's drag threshold, so a stationary
    /// click still pins the card and a stationary second click still closes it —
    /// neither is swallowed by the move. Pressing the card has already pinned it, so
    /// it cannot fade out from under a drag, and it stays put once dropped.
    /// </summary>
    private void OnCardMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragArmed) return;
        if (e.LeftButton != MouseButtonState.Pressed) { _dragArmed = false; return; }

        Point now = e.GetPosition(this);
        if (Math.Abs(now.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(now.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        _dragArmed = false;
        // Set before the move, not after: DragMove does not return until the button
        // is released and the release often never reaches OnCardMouseUp, so the flag
        // has to be standing already for a dropped card not to read as a click.
        _dragged = true;
        DragMove();
    }

    /// <summary>True when <paramref name="originalSource"/> sits inside <paramref name="part"/>.</summary>
    private static bool CameFrom(object originalSource, DependencyObject part)
    {
        for (DependencyObject? cur = originalSource as DependencyObject; cur != null;
             cur = cur is Visual or System.Windows.Media.Media3D.Visual3D
                 ? VisualTreeHelper.GetParent(cur)
                 : LogicalTreeHelper.GetParent(cur))
        {
            if (cur == part) return true;
        }
        return false;
    }

    /// <summary>
    /// Holds the card open: cancels the fade and restores full opacity. It then
    /// stays until it is clicked or until its control is used.
    /// </summary>
    public void Pin()
    {
        if (IsPinned) return;
        IsPinned = true;
        CancelFade();
        TraceLogger.LogInspectorEvent("HelpCard", $"{TraceName}: pinned");
        Pinned?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Closes the card, once, whatever asked for it.</summary>
    public void CloseOnce(string reason = "")
    {
        if (_closing) return;
        _closing = true;
        if (!string.IsNullOrEmpty(reason)) _closeReason = reason;
        TraceLogger.LogInspectorEvent("HelpCard",
            $"{TraceName}: closed — {_closeReason}{(IsPinned ? ", was pinned" : "")}");
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        ListenToWindowsUnderneath(false);
        if (!string.IsNullOrEmpty(_suppressionKey) && DontShowAgainCheckBox.IsChecked == true)
            InfoDialogSuppression.Suppress(_suppressionKey, _suppressionTitle);
        base.OnClosed(e);
    }
}
