using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Windows.Input;
using Zylafaun.Models;
using Zylafaun.Models.Resources;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Playback;
using Zylafaun.Views.Controls;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// 12 Tone Row Studio — the window that builds rows (Asset Creation &gt; Semina
/// Musica &gt; Rows, his order 2026-08-07: a tone row is a semen musicum, so
/// the studio that makes one is reached through the kind it makes, and the
/// separate top-level "12 Tone Studio" entry of D92 is gone). It was named
/// "12 Tone Studio" until his order of 2026-08-12 (D149) put "Row" into the
/// name.
/// From 2026-08-02 (D92) to 2026-08-07 this window
/// held three tabs; his D113 ruling dissolved that form: the "Tone row
/// atonality" tab became <see cref="Views.MotivicToneRowView"/>, a tab of the
/// MAIN window beside Sketch and Piano Roll (the D113 first amendment, his
/// correction the same day); the empty "Serial atonality" tab was removed until
/// its content is designed; and this window remains the fixed little DialogLite
/// holding the row-building surface alone — everything described below.
/// A compressed two-octave piano roll (C4..B5) with a pitch-name lane above
/// it shows the series; the square generator button puts up a seeded random
/// 12-tone series. A treble-staff lane across the top of the roll shows the
/// same series in standard notation, each notehead over its roll column; a
/// marker lane sits between the pitch-name lane and the note grid, holding
/// POINT markers (one order position each), each carrying the text ID the
/// user entered at creation (his spec 2026-07-27, D36). SPAN markers (a run
/// of positions) were marked here too until his order of 2026-08-12 (D148)
/// removed span marking from this studio; a span on a loaded row rides
/// through untouched but nothing here draws or edits it. Right of the roll block, the
/// Trial Rows list collects accepted melodies: the Accept Data button adds
/// the melody now in the roll as a new entry; entries highlight several at
/// a time (Ctrl+click one by one, Shift+click a run) and the small red X
/// on the label line deletes the highlighted ones. The Name box under the
/// list, with the Save text button at its right (D72), saves the
/// highlighted entries as TONE ROW assets (D103) — one under the entered
/// name, several en masse as name_0, name_1, ... — into the loaded
/// composition's local assets, or into the system assets when no
/// composition is loaded. Saving is ALL it does (D113): the Tone Row
/// Atonality tab reads the saved rows back from the assets itself.
///
/// Playback audition (his spec 2026-07-29, D49 + its same-day amendment) —
/// ONE core path serves the two play/stop buttons and the space bar.
/// ▶ plays forward, ◀ backward; each pass plays as one scheduled track
/// (the notes ring into each other), then rests ONE SECOND and plays
/// again, looping until stopped. Every stop is followed by an
/// all-notes-off, and every start is preceded by one. A press of either
/// button while the loop runs stops it; so does a press of the space bar.
/// The difference between the two: a play/stop BUTTON always REWINDS —
/// its run starts at the direction's beginning — while the SPACE BAR
/// stops ON the playing note and, pressed again, begins ON that note
/// (the first pass finishes the row from there; later passes play the
/// whole row). The direction is stored whenever a play direction is
/// selected, and plain Space plays the stored direction; Shift+Space
/// REVERSES the direction — a running loop turns around on the current
/// note, a stopped one flips what the next play will use. While a note
/// sounds its rectangle fills teal, and the playing button's border is
/// illuminated only while the loop runs.
///
/// Editing: click a note to select it, then the Up/Down ARROW KEYS move it
/// one semitone per press, or grab the note and drag it through the rows of
/// its column (the swaps happen live under the drag). The series is rebuilt
/// from the state it stood in when the note was selected (the step
/// baseline): the one baseline note holding the target pitch class takes
/// the selected note's original pitch class, and every earlier displaced
/// note returns to its baseline place — the series always contains each
/// pitch class exactly once.
///
/// Two sliders shape the octave placement of the series without ever
/// changing its pitch-class order:
/// — RANGE limits the pitch range symmetrically, one semitone off the top
///   and bottom per step, from the full C4..B5 down to F#4..F5 (one octave
///   centered on the C5 line). Unlocked notes outside the limit flip octave
///   to come inside, each on its own; a LOCKED group transposes by whole
///   octaves as ONE BLOCK, keeping its shape (his ruling 2026-07-27).
///   Excluded rows are dimmed; relaxing the slider restores what it moved.
/// — SMOOTH is a preference rule (his ruling 2026-07-27, D33): leaps up
///   to a third are free; a wider leap pays a penalty that grows
///   non-linearly as it approaches the octave, and the slider modulates
///   the contour of that increase. Octave placements are chosen to
///   minimize the row's total penalty; locked notes never move. (The
///   curve's constants are designer values awaiting his tuning — ISS-114.)
/// The sliders derive the display from the authored series (trial +
/// edits); a hand edit bakes the current display into the authored state.
/// </summary>
public partial class TwelveToneRowDialog : DialogLiteWindow
{
    private static readonly string[] PitchClassNames =
        { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

    /// <summary>How long each note sounds during playback.</summary>
    private static readonly System.TimeSpan NoteDuration = System.TimeSpan.FromMilliseconds(400);

    /// <summary>
    /// The MIDI channel a CLICKED note sounds on (his order 2026-08-02).
    /// Deliberately NOT channel 0, which the row's playback loop uses: the
    /// click's note-off would otherwise cut short a loop note of the same
    /// pitch sounding at that moment. The synthesizer gives every channel the
    /// same loaded preset, so the two sound alike.
    /// </summary>
    private const int ClickAuditionChannel = 1;

    /// <summary>Velocity of a clicked note — the same 80 the row's playback uses.</summary>
    private const int ClickAuditionVelocity = 80;

    /// <summary>
    /// The restart delay at the end of the row — the rest between passes of
    /// the playback loop (his amendment 2026-07-29: reduced to one second
    /// from the original half-measure).
    /// </summary>
    private static readonly System.TimeSpan LoopRestartDelay = System.TimeSpan.FromSeconds(1);

    private readonly ScheduledPlaybackService? _playback;

    /// <summary>
    /// The shared synthesizer, kept for the single-note click audition, which
    /// wants one short note now rather than a scheduled sequence.
    /// </summary>
    private readonly SoundfontPlayer? _soundfontPlayer;
    private CancellationTokenSource? _playbackCts;

    // Playback position: the order index of the note now (or last) sounding.
    private int _playheadIndex;

    // Direction of the running playback loop (+1 forward, -1 backward,
    // 0 = none). While non-zero, a play/stop press stops the loop instead
    // of starting one.
    private int _buttonPlayDirection;

    // The play direction the space bar uses (+1 forward, -1 backward):
    // stored whenever a play direction is selected — starting a loop in a
    // direction stores it, and Shift+Space flips it (his spec 2026-07-29).
    private int _storedPlayDirection = +1;

    // The authored series: set by Generate Trial and updated by hand edits.
    // The Range slider never changes it — it derives the display from it.
    private int[]? _authoredPitches;

    // The displayed series: the authored series with Range folding applied.
    // This is what the roll shows and Audit plays.
    private int[]? _seriesPitches;

    // Series snapshot taken when a note becomes selected; every move of that
    // note is applied against this, so displaced notes swap back as the
    // selected note moves on.
    private int[]? _stepBaseline;

    // Block-move baseline (ruling D27): the series and the locked columns as
    // they stood when the locked block last started moving. Every block move
    // is recomputed from this, so displaced outside notes swap back when the
    // block moves onward — the block extension of the single-note rule. The
    // committed deltas accumulate arrow presses and finished drags; the
    // baseline drops (next move starts fresh) whenever anything else changes
    // the series or the lock set.
    private int[]? _blockBaselinePitches;
    private int[]? _blockBaselineLocked;
    private int _blockCommittedDeltaColumns;
    private int _blockCommittedDeltaSemitones;

    // The whole-octave transposition (a multiple of 12) the RANGE slider is
    // currently applying to keep the locked block inside the active range.
    // Only the Range slider recomputes it (his ruling: that slider is the
    // user's own deliberate action on the block). Whenever the displayed
    // series is baked into the authored one the shift is baked with it, and
    // this resets to zero.
    private int _blockRangeShift;

    public TwelveToneRowDialog() : this(null)
    {
    }

    public TwelveToneRowDialog(SoundfontPlayer? soundfontPlayer)
    {
        InitializeComponent();

        _soundfontPlayer = soundfontPlayer;
        if (soundfontPlayer != null)
            _playback = new ScheduledPlaybackService(soundfontPlayer);

        SeriesRoll.SelectedNoteChanged += SeriesRoll_SelectedNoteChanged;
        SeriesRoll.NoteClicked += SeriesRoll_NoteClicked;
        SeriesRoll.NoteMoveRequested += SeriesRoll_NoteMoveRequested;
        SeriesRoll.BlockMoveRequested += SeriesRoll_BlockMoveRequested;
        SeriesRoll.MarkerCreationRequested += SeriesRoll_MarkerCreationRequested;
        SeriesRoll.MarkerEditRequested += SeriesRoll_MarkerEditRequested;

        Closed += (_, __) =>
        {
            _playbackCts?.Cancel();
            _playback?.Stop();
        };
    }

    private static string NoteName(int midiPitch)
        => PitchClassNames[midiPitch % 12] + (midiPitch / 12 - 1);

    private int ActiveLowPitch => TwoOctavePianoRollControl.LowestMidiPitch
        + (int)Math.Round(RangeSlider?.Value ?? 0);

    private int ActiveHighPitch => TwoOctavePianoRollControl.LowestMidiPitch
        + TwoOctavePianoRollControl.PitchRowCount - 1
        - (int)Math.Round(RangeSlider?.Value ?? 0);

    /// <summary>Flips a pitch by octaves until it lies in the active range.</summary>
    private int FoldIntoActiveRange(int pitch)
    {
        int low = ActiveLowPitch, high = ActiveHighPitch;
        while (pitch < low) pitch += 12;
        while (pitch > high) pitch -= 12;
        return pitch;
    }

    /// <summary>
    /// Derives the displayed series from the authored one: Range placement.
    /// Unlocked notes fold octave by octave, each on its own; the LOCKED
    /// notes sit where the user put them — even outside the active range
    /// (his answer 2026-07-27: a block move may leave the range; the shading
    /// does not follow it, and the range keeps binding every other note) —
    /// displaced only by the whole-octave shift the RANGE slider holds in
    /// <see cref="_blockRangeShift"/>. The Smooth preference rule (D33) ran
    /// here until his ruling of 2026-07-31 removed Smooth outright.
    /// </summary>
    private int[] DeriveDisplayedSeries(int[] authored)
    {
        var lockedColumns = SeriesRoll.LockedColumns;
        var pitches = new int[authored.Length];
        for (int i = 0; i < authored.Length; i++)
        {
            pitches[i] = lockedColumns.Contains(i)
                ? authored[i] + _blockRangeShift
                : FoldIntoActiveRange(authored[i]);
        }

        return pitches;
    }

    /// <summary>
    /// The whole-octave transposition (in semitones, a multiple of 12) that
    /// brings the locked block inside the active range as one unit — the
    /// smallest such move, trying down before up (his ruling 2026-07-27:
    /// the Range slider is the user's own deliberate action, so it
    /// transposes the entire block as necessary to keep it within the
    /// given range). Zero when the block already fits — and zero when NO
    /// whole-octave shift can fit it (the block stands taller than the
    /// narrowed window): it then stays where it is, in the dimmed rows.
    /// Called only from the Range slider's handler; the result lives in
    /// <see cref="_blockRangeShift"/> until the next Range movement or the
    /// next bake of displayed into authored.
    /// </summary>
    private int LockedBlockRangeShift(int[] authored, IReadOnlyCollection<int> lockedColumns)
    {
        int low = ActiveLowPitch, high = ActiveHighPitch;
        int min = lockedColumns.Min(c => authored[c]);
        int max = lockedColumns.Max(c => authored[c]);
        foreach (int shift in new[] { 0, -12, +12, -24, +24 })
        {
            if (min + shift >= low && max + shift <= high) return shift;
        }
        return 0;
    }

    /// <summary>
    /// Writes the displayed series to the roll and to the treble-staff lane
    /// above it together, so the two views never diverge.
    /// </summary>
    private void ShowDisplayedSeries(int[] pitches)
    {
        _seriesPitches = pitches;
        SeriesRoll.SeriesPitches = pitches;
        SeriesStaffLane.SeriesPitches = pitches;
    }

    /// <summary>Re-derives the display after a slider move; ends any note edit.</summary>
    private void RefreshDisplayedSeries()
    {
        SeriesRoll.LowestActivePitch = ActiveLowPitch;
        SeriesRoll.HighestActivePitch = ActiveHighPitch;

        if (_authoredPitches == null) return;
        SeriesRoll.ClearSelection();
        InvalidateBlockBaseline();
        ShowDisplayedSeries(DeriveDisplayedSeries(_authoredPitches));
    }

    /// <summary>
    /// The Range slider is the user's own deliberate action on the locked
    /// block (ruling D28): each movement recomputes the whole-octave shift
    /// that keeps the block inside the range as one unit. Only this slider
    /// recomputes the shift, so an out-of-range block the user placed by
    /// hand stays put until the user touches Range.
    /// </summary>
    private void RangeSlider_ValueChanged(object sender,
        System.Windows.RoutedPropertyChangedEventArgs<double> e)
    {
        _blockRangeShift = _authoredPitches != null && SeriesRoll.LockedColumns.Count > 0
            ? LockedBlockRangeShift(_authoredPitches, SeriesRoll.LockedColumns)
            : 0;
        RefreshDisplayedSeries();
    }

    /// <summary>Places a pitch class at a random octave inside the active range.</summary>
    private int PlacePitchClassInActiveRange(int pitchClass, Random rng)
    {
        int low = ActiveLowPitch, high = ActiveHighPitch;
        int lower = TwoOctavePianoRollControl.LowestMidiPitch + pitchClass;
        int upper = lower + 12;
        bool lowerFits = lower >= low && lower <= high;
        bool upperFits = upper >= low && upper <= high;
        if (lowerFits && upperFits) return rng.Next(2) == 0 ? lower : upper;
        return lowerFits ? lower : upper;
    }

    // The locked-note blue, the same value the roll fills locked notes with.
    private static readonly System.Windows.Media.SolidColorBrush LockedIconBrush =
        MakeFrozenBrush(0x2F, 0x6A, 0xE6);

    private static System.Windows.Media.SolidColorBrush MakeFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    /// <summary>
    /// The padlock button carries the lock state in its own color (his spec
    /// 2026-07-30): the locked-note blue while a group is locked, white while
    /// nothing is. The blue is written as a LOCAL value, which outranks the
    /// button style's mouse-over and pressed foreground triggers, so it holds
    /// under the pointer; the white is restored by CLEARING that local value
    /// rather than writing white, so the unlocked button keeps the style's
    /// ordinary press feedback.
    /// </summary>
    private void RefreshLockButtonColor()
    {
        if (SeriesRoll.LockedColumns.Count > 0)
            LockButton.Foreground = LockedIconBrush;
        else
            LockButton.ClearValue(System.Windows.Controls.Control.ForegroundProperty);
    }

    /// <summary>
    /// The lock button is a toggle over ONE locked group (his four-point
    /// spec, 2026-07-27 — ruling D28). While any notes are locked, a click
    /// unlocks the whole group. Otherwise a click locks the selected notes:
    /// they fill plain blue and the selection clears (no magenta outline on
    /// a locked note), generation holds them constant, and no edit to other
    /// notes can move them — only the user's own block moves can.
    /// </summary>
    private void Lock_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (_seriesPitches == null) return;

        if (SeriesRoll.LockedColumns.Count > 0)
        {
            var lockedNow = SeriesRoll.LockedColumns.OrderBy(c => c).ToArray();
            SeriesRoll.SetColumnLockState(lockedNow, locked: false);
            _blockRangeShift = 0;
            InvalidateBlockBaseline();
            RefreshLockButtonColor();
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                $"Unlocked the locked group ({lockedNow.Length} note(s) at position(s) "
                + string.Join(" ", lockedNow.Select(c => c + 1)) + ").");
            return;
        }

        var selected = SeriesRoll.SelectedColumns.ToArray();
        if (selected.Length == 0)
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                "Lock: no notes are selected.");
            return;
        }

        SeriesRoll.SetColumnLockState(selected, locked: true);
        SeriesRoll.ClearSelection();
        InvalidateBlockBaseline();
        RefreshLockButtonColor();
        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Locked {selected.Length} note(s) at position(s) "
            + string.Join(" ", selected.OrderBy(c => c).Select(c => c + 1)));
    }

    /// <summary>
    /// The seed of the LAST generation, kept so an accepted trial can record
    /// its provenance (the row recipe, 2026-08-05). Null while nothing has
    /// been generated — after a reset, or when a saved row was loaded back
    /// for editing, whose generation this studio never saw.
    /// </summary>
    private int? _lastGeneratedSeed;

    /// <summary>
    /// A Trials-list entry: the accepted pitch sequence (ordered MIDI
    /// pitches), the row markers standing on it at the moment it was
    /// accepted, the studio settings standing at that same moment (the row
    /// recipe — provenance, not identity), its note names for display, and
    /// its list number. The numbers are kept consecutive — deleting entries
    /// renumbers the rest.
    ///
    /// The markers ride in the entry because a marker is part of the row data
    /// (his ruling 2026-07-28, D42): the entry holds a whole row, so it holds
    /// the row's markers too, and they go on into the saved tone row asset.
    /// </summary>
    private sealed record TrialListEntry(int[] Pitches, RowMarker[] Markers, ToneRowRecipe? Recipe, string NoteNames, int Number)
    {
        public override string ToString() => $"{Number}.  {NoteNames}";
    }

    /// <summary>
    /// The Accept Data button: adds the melody now showing in the piano roll
    /// to the Trials list. The entry keeps the pitch sequence itself and the
    /// row's markers, and displays the note names in order.
    /// </summary>
    private void AcceptData_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        var entry = BuildEntryFromRoll(TrialsListBox.Items.Count + 1);
        if (entry == null)
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                "Accept data: there is no melody in the roll to accept.");
            return;
        }

        var markers = entry.Markers;
        TrialsListBox.Items.Add(entry);
        TrialsListBox.ScrollIntoView(entry);
        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Accepted melody into Trials as entry {TrialsListBox.Items.Count}: {entry.NoteNames}"
            + (markers.Length > 0 ? $" (with {markers.Length} marker(s))" : ""));
    }

    /// <summary>
    /// The row as the roll now stands, packed as a Trials entry: its pitch
    /// sequence, the markers standing on it, and the studio settings at this
    /// moment as its recipe (provenance only — the pitches are authoritative,
    /// since hand edits made since the last generation are in them and not in
    /// the seed). Null when the roll holds no series.
    ///
    /// Two callers read the roll this way: Accept Data, which puts the entry
    /// into the Trials list, and the edit-session Save (D117), which writes it
    /// straight to the assets under the edited row's name without going
    /// through the Trials list at all.
    /// </summary>
    private TrialListEntry? BuildEntryFromRoll(int number)
    {
        if (_seriesPitches == null) return null;

        var pitches = (int[])_seriesPitches.Clone();
        var markers = SeriesRoll.Markers.ToArray();

        string preferName = IntervalPreferenceName();
        var recipe = new ToneRowRecipe
        {
            Seed = _lastGeneratedSeed,
            LockedPositions = SeriesRoll.LockedColumns.ToImmutableArray(),
            RangeSteps = (int)Math.Round(RangeSlider.Value),
            PreferInterval = preferName == "∅" ? null : preferName,
            PreferBinding = PreferenceStrengthSlider.Value,
        };

        return new TrialListEntry(pitches, markers, recipe,
            string.Join(" ", pitches.Select(NoteName)), number);
    }

    /// <summary>
    /// The red X button between the accept-data and reset buttons: after a
    /// red warning confirm (his ruling 2026-07-26), deletes the highlighted
    /// Trials entries (nothing else is touched), then renumbers the
    /// remaining entries so the list stays 1..n.
    /// </summary>
    private void DeleteTrials_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        var selected = TrialsListBox.SelectedItems.Cast<TrialListEntry>().ToArray();
        if (selected.Length == 0)
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                "Delete trials: no Trials entries are highlighted.");
            return;
        }

        string what = selected.Length == 1
            ? "the highlighted trial"
            : $"the {selected.Length} highlighted trials";
        bool confirmed = MessageBoxLite.ShowConfirmOverride(
            $"This will delete {what} from the Trial Rows list.",
            "Delete the highlighted trials?", this,
            overrideButtonText: "Delete",
            mode: MessageBoxLiteMode.DeletionWarning);
        if (!confirmed) return;

        DeleteHighlightedTrials(selected);
    }

    /// <summary>Removes the given Trials entries and renumbers the rest 1..n.</summary>
    private void DeleteHighlightedTrials(TrialListEntry[] selected)
    {
        var remaining = TrialsListBox.Items.Cast<TrialListEntry>()
            .Where(entry => !selected.Contains(entry)).ToArray();
        TrialsListBox.Items.Clear();
        for (int i = 0; i < remaining.Length; i++)
            TrialsListBox.Items.Add(remaining[i] with { Number = i + 1 });

        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Deleted {selected.Length} trial(s); {remaining.Length} remain, renumbered.");
    }

    /// <summary>
    /// The Save button at the right of the Name box (the accept-trial
    /// action; a text button since his order of 2026-08-01, D72): saves the
    /// highlighted Trials entries as TONE ROW assets (D103), under
    /// Musica Semina &gt; Rows. With a composition loaded the assets go
    /// into that composition's local assets (the Assets panel's Composition
    /// pane); with none they go into the system assets. Saving is ALL it
    /// does (D113): nothing is handed to any other surface — the Tone Row
    /// Atonality tab reads the saved rows back from the assets itself.
    ///
    /// ONE entry highlighted: it is saved under the entered name; a name
    /// already in use raises a choice box — overwrite the existing melody,
    /// save under the name with a numeric suffix added, or save with the
    /// name's numeric suffix incremented.
    ///
    /// SEVERAL entries highlighted: they are accepted en masse — the first
    /// (in list order) takes the entered name with _0 appended, the rest
    /// count on from there (_1, _2, ...). When any of those names is
    /// already in use, one red warning box asks before overwriting them.
    /// </summary>
    private void AcceptTrialToAssets_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        // An EDIT SESSION saves what the roll now holds, straight back over
        // the row that was opened for editing, and closes (D117). It does not
        // reach the Trials-list path below at all — the Trials list is where
        // freshly generated trials are collected, and requiring the edited row
        // to be pushed through it is the loop he was caught in.
        if (_editingSavedRowName != null)
        {
            SaveEditedRowAndClose();
            return;
        }

        var selectedEntries = TrialsListBox.SelectedItems.Cast<TrialListEntry>()
            .OrderBy(entry => TrialsListBox.Items.IndexOf(entry)).ToArray();
        // Both refusals SAY so (his order 2026-08-04). They used to write a
        // line to the Inspector log and stop, so the button looked as though
        // it had done nothing — which cost him a long debugging session, the
        // same complaint that produced the tooltip rule.
        //
        // Each refusal names the ONE requirement that actually failed (his
        // report 2026-08-07). Both used to show a single sentence naming BOTH
        // requirements — "must be selected in the Trial Rows list and named in
        // the Name box" — so a save refused for a missing NAME read as a
        // complaint about the selection. He hunted the selection instead of the
        // empty box and could not get out of the loop. A message that does not
        // say which of two conditions failed is the defect the tooltip rule was
        // written against; these two now say it.
        if (selectedEntries.Length == 0)
        {
            NotificationWindow.Show(
                "No tone row is highlighted in the Trial Rows list. "
                + "Click the entry to save, then Save.",
                owner: this);
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                "Accept trial: no Trials entry is highlighted.");
            return;
        }

        string name = TrialNameTextBox.Text.Trim();
        if (name.Length == 0)
        {
            NotificationWindow.Show(
                "The Name box is empty. Type the name to save the highlighted "
                + (selectedEntries.Length == 1 ? "tone row" : $"{selectedEntries.Length} tone rows")
                + " under, then Save. The Trial Rows highlighting is unchanged.",
                owner: this);
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                "Accept trial: a name is required in the Name box.");
            return;
        }

        var composition = ResolveActiveComposition();
        Func<string, bool> nameInUse = composition != null
            ? n => composition.Resources.EnumerateAll()
                .Any(x => x.Kind == ResourceKind.Melody && x.Id == n)
            : n => ToneRowAssetManager.Instance.Get(n) != null;
        string destination = composition != null
            ? "the composition's local assets (Musica Semina > Rows)"
            : "the system assets (Musica Semina > Rows)";

        if (selectedEntries.Length == 1)
        {
            string? finalName = name;
            bool collided = nameInUse(name);
            if (collided)
            {
                finalName = ResolveNameCollision(name, nameInUse, destination);
                if (finalName == null)
                {
                    TraceLogger.LogInspectorEvent("TwelveToneRow",
                        $"Accept trial: cancelled at the name choice box ('{name}' is already in use).");
                    return;
                }
            }

            SaveRowAsToneRowAsset(selectedEntries[0], finalName, composition);
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                $"Trial saved as tone row asset '{finalName}' into {destination}"
                + (collided && finalName == name ? " (overwrote the existing row)." : "."));
            RetireSavedTrials(selectedEntries);
            return;
        }

        // Several trials highlighted: accepted en masse under numbered names.
        string[] targetNames = Enumerable.Range(0, selectedEntries.Length)
            .Select(i => $"{name}_{i}").ToArray();
        string[] collisions = targetNames.Where(nameInUse).ToArray();
        if (collisions.Length > 0)
        {
            bool overwrite = MessageBoxLite.ShowConfirmOverride(
                $"Accepting these {selectedEntries.Length} trials would overwrite " +
                $"melodies already in {destination}: {string.Join(", ", collisions)}.",
                "Melody names already in use", this,
                overrideButtonText: "Overwrite",
                mode: MessageBoxLiteMode.DeletionWarning);
            if (!overwrite)
            {
                TraceLogger.LogInspectorEvent("TwelveToneRow",
                    $"Accept trials: cancelled — {collisions.Length} of the names are already in use.");
                return;
            }
        }

        for (int i = 0; i < selectedEntries.Length; i++)
            SaveRowAsToneRowAsset(selectedEntries[i], targetNames[i], composition);

        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"{selectedEntries.Length} trials saved as tone row assets '{targetNames[0]}' .. '{targetNames[^1]}' " +
            $"into {destination}" + (collisions.Length > 0 ? $" ({collisions.Length} overwritten)." : "."));
        RetireSavedTrials(selectedEntries);
    }

    /// <summary>
    /// A trial that has been SAVED leaves the Trial Rows list (his ruling
    /// 2026-08-08, D118): "when you do a save, the studio should be cleared of
    /// the saved row … if there is only one, saving should clear it entirely
    /// and close it down. If there's more than one, it saves the one that's
    /// highlighted, leaves the others, and leaves it open."
    ///
    /// So the saved entries are removed and the rest renumber; the Name box
    /// clears, its name having been used. If nothing is left in the list, the
    /// studio's work is done and it closes.
    ///
    /// This is what makes the closing warning true again. It counts the
    /// entries in the list, and a saved entry used to stay there, so closing
    /// after a verified save still said the trial was unsaved and would be
    /// discarded — the opposite of the truth. Entries that remain now really
    /// are unsaved, and the warning is right to name them.
    /// </summary>
    private void RetireSavedTrials(TrialListEntry[] saved)
    {
        var remaining = TrialsListBox.Items.Cast<TrialListEntry>()
            .Where(entry => !saved.Contains(entry)).ToArray();
        TrialsListBox.Items.Clear();
        for (int i = 0; i < remaining.Length; i++)
            TrialsListBox.Items.Add(remaining[i] with { Number = i + 1 });

        TrialNameTextBox.Clear();

        if (remaining.Length == 0)
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                "Trial Rows list is empty after the save; the studio closes.");
            Close();
            return;
        }

        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"{saved.Length} saved trial(s) left the Trial Rows list; "
            + $"{remaining.Length} unsaved trial(s) remain, renumbered.");
    }

    /// <summary>
    /// Puts a saved tone row into this studio's piano roll and marker lane,
    /// ready to edit — the Motivic Row Studio tab's "Edit Row" button
    /// calls this (his order 2026-08-03, carried into the separate window by
    /// D113). The row's POINT markers travel with it and are edited here.
    /// Its SPAN markers travel with it too, but only as cargo: since D148
    /// (2026-08-12) the lane neither draws nor touches them, so they pass
    /// through the edit session unchanged and are written back on Save.
    ///
    /// Loading REPLACES whatever the studio held, so it asks first when a
    /// series is standing here. Nothing is written to the assets: the edited
    /// row reaches them only through the Save button, under whatever name is
    /// typed there. The studio comes to the front either way.
    /// </summary>
    /// <summary>
    /// The name of the saved row this studio was opened on by the Motivic Row Studio tab's Edit Row button, or null when the studio is not in an edit
    /// session (his ruling 2026-08-08, D117). While it is set, the Save button
    /// writes the roll straight back over that row and closes the studio.
    /// Cleared by the reset button, and when the edit session's Save has run.
    /// </summary>
    private string? _editingSavedRowName;

    /// <summary>
    /// True only while the edit session's own Save is closing the window, so
    /// <see cref="OnClosing"/> does not stop to warn about trials that were
    /// never the subject of the edit.
    /// </summary>
    private bool _closingAfterEditSave;

    /// <summary>
    /// The row exactly as Edit Row loaded it — its notes and its markers. The
    /// closing offer (D117 amendment) compares the roll against this, so an
    /// edit session closed without a single change asks nothing.
    /// </summary>
    private int[]? _editingSavedRowPitches;
    private RowMarker[]? _editingSavedRowMarkers;

    public void LoadSavedRowForEditing(ToneRowResource row)
    {
        var pitches = row.MidiPitches();
        if (pitches.Length == 0)
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                "Edit Row: the handed row holds no notes.");
            return;
        }

        Activate();

        if (_authoredPitches != null)
        {
            bool replace = MessageBoxLite.ShowConfirmOverride(
                "The 12 Tone Row Studio is holding a series. Loading this row there will "
                + "replace it, along with its locks and markers.",
                "Replace the series in the 12 Tone Row Studio?", this,
                overrideButtonText: "Replace",
                mode: MessageBoxLiteMode.DeletionWarning);
            if (!replace)
            {
                TraceLogger.LogInspectorEvent("TwelveToneRow",
                    "Edit Row: cancelled - the 12 Tone Row Studio's series was kept.");
                return;
            }
        }

        StopPlayback();

        var loaded = pitches.ToArray();
        SeriesRoll.SetColumnLockState(SeriesRoll.LockedColumns.ToArray(), locked: false);
        RefreshLockButtonColor();
        SeriesRoll.ClearSelection();
        SeriesRoll.ClearMarkers();

        ShowDisplayedSeries(loaded);
        _authoredPitches = (int[])loaded.Clone();
        _blockRangeShift = 0;
        InvalidateBlockBaseline();
        // This studio never saw the loaded row's generation, so a trial
        // accepted from here must not claim the last unrelated seed.
        _lastGeneratedSeed = null;

        var markers = row.Markers.IsDefaultOrEmpty
            ? Array.Empty<RowMarker>()
            : row.Markers.ToArray();
        foreach (var marker in markers)
            SeriesRoll.AddMarker(marker);

        // The edit session opens here (D117): the row's own name goes into the
        // Name box, so the box already reads what Save will write under, and
        // Save from now on overwrites that row and closes the studio.
        _editingSavedRowName = row.ResourceNameId;
        _editingSavedRowPitches = (int[])loaded.Clone();
        _editingSavedRowMarkers = (RowMarker[])markers.Clone();
        TrialNameTextBox.Text = row.ResourceNameId ?? string.Empty;

        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Row '{row.ResourceNameId}' loaded into the 12 Tone Row Studio for editing: {loaded.Length} notes, "
            + $"{markers.Count(m => m.Kind == RowMarkerKind.Point)} point marker(s), "
            + $"{markers.Count(m => m.Kind == RowMarkerKind.Span)} span(s) carried through untouched.");
    }

    /// <summary>
    /// The Save button during an EDIT SESSION (his ruling 2026-08-08, D117):
    /// "When it's saved, it should overwrite the original and close and return
    /// me to the Motivic Atonality window with the edited tone row loaded into
    /// it."
    ///
    /// It saves the row AS THE ROLL NOW STANDS — its notes and every marker on
    /// it — under the name in the Name box, which Edit Row filled with the
    /// row's own name. Under that same name it overwrites the row silently:
    /// overwriting IS the point of an edit, so the name-in-use choice box is
    /// not raised. Typing a DIFFERENT name makes it a new row and the ordinary
    /// choice box appears if that name is taken; either way the studio closes
    /// and the Motivic Row Studio tab is brought to the saved row.
    ///
    /// Nothing goes through the Trials list. A trial the user generated during
    /// the session is discarded with the window and the closing warning is not
    /// raised, since the edited row itself has just been saved.
    /// </summary>
    private void SaveEditedRowAndClose()
    {
        if (!TrySaveEditedRow()) return;
        _closingAfterEditSave = true;
        Close();
    }

    /// <summary>
    /// Writes the edit session's row to the assets and brings the Motivic Row Studio tab to it. Returns false when nothing was written — the roll is
    /// empty, the Name box is empty, or the user cancelled the name-in-use
    /// choice box — in which case a message has already said which, and the
    /// caller must leave the studio open.
    ///
    /// Separate from <see cref="SaveEditedRowAndClose"/> because the closing
    /// offer (D117 amendment) saves from inside OnClosing, where calling Close
    /// again would re-enter.
    /// </summary>
    private bool TrySaveEditedRow()
    {
        string originalName = _editingSavedRowName ?? string.Empty;

        var entry = BuildEntryFromRoll(number: 1);
        if (entry == null)
        {
            NotificationWindow.Show(
                "There is no row in the roll to save. The row being edited was cleared; "
                + "load it again with Edit Row.", owner: this);
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                "Edit save: the roll holds no series.");
            return false;
        }

        string name = TrialNameTextBox.Text.Trim();
        if (name.Length == 0)
        {
            NotificationWindow.Show(
                "The Name box is empty. It held the name of the row you are editing; "
                + $"type '{originalName}' back into it to overwrite that row, or another "
                + "name to save this as a new row.", owner: this);
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                "Edit save: the Name box is empty.");
            return false;
        }

        var composition = ResolveActiveComposition();
        Func<string, bool> nameInUse = composition != null
            ? n => composition.Resources.EnumerateAll()
                .Any(x => x.Kind == ResourceKind.Melody && x.Id == n)
            : n => ToneRowAssetManager.Instance.Get(n) != null;
        string destination = composition != null
            ? "the composition's local assets (Musica Semina > Rows)"
            : "the system assets (Musica Semina > Rows)";

        string? finalName = name;
        bool sameRow = string.Equals(name, originalName, StringComparison.Ordinal);
        if (!sameRow && nameInUse(name))
        {
            finalName = ResolveNameCollision(name, nameInUse, destination);
            if (finalName == null)
            {
                TraceLogger.LogInspectorEvent("TwelveToneRow",
                    $"Edit save: cancelled at the name choice box ('{name}' is already in use).");
                return false;
            }
        }

        SaveRowAsToneRowAsset(entry, finalName, composition);
        TraceLogger.LogInspectorEvent("TwelveToneRow",
            sameRow
                ? $"Edited row '{finalName}' saved back over the original in {destination} "
                  + $"({entry.Pitches.Length} notes, {entry.Markers.Length} marker(s))."
                : $"Edited row saved as a NEW row '{finalName}' in {destination}; "
                  + $"'{originalName}' is unchanged.");

        // Back to the tab, showing the row that was just written.
        (Owner as MainWindow)?.motivicToneRowView?.ShowRow(finalName);

        _editingSavedRowName = null;
        _editingSavedRowPitches = null;
        _editingSavedRowMarkers = null;
        return true;
    }

    /// <summary>
    /// True when the edit session's row now differs from the row that was
    /// loaded into it — a note moved, a marker added, renamed or removed, or
    /// the Name box changed so that Save would write a different row. False
    /// when there is no edit session, or when the roll still stands exactly as
    /// it was loaded, so closing an untouched edit asks nothing.
    /// </summary>
    private bool EditSessionHasUnsavedChanges()
    {
        if (_editingSavedRowName == null) return false;

        if (!string.Equals(TrialNameTextBox.Text.Trim(), _editingSavedRowName,
                StringComparison.Ordinal))
            return true;

        var pitches = _seriesPitches ?? Array.Empty<int>();
        if (!pitches.SequenceEqual(_editingSavedRowPitches ?? Array.Empty<int>()))
            return true;

        // RowMarker is a record, so the comparison is by value. Both sides are
        // ordered the same way, since the lane's order is a drawing order and
        // reordering it is not an edit.
        static RowMarker[] Ordered(IEnumerable<RowMarker> markers) => markers
            .OrderBy(m => m.FirstColumn).ThenBy(m => m.LastColumn)
            .ThenBy(m => m.Kind).ThenBy(m => m.TextId, StringComparer.Ordinal)
            .ToArray();

        return !Ordered(SeriesRoll.Markers)
            .SequenceEqual(Ordered(_editingSavedRowMarkers ?? Array.Empty<RowMarker>()));
    }

    /// <summary>
    /// The typed part of a marker's TextId — the fixed position prefix the
    /// marker-entry panel composes ("3:") is dropped, since the staff already
    /// shows which note the marker stands on. A marker with no typed name
    /// falls back to the whole TextId.
    /// </summary>
    private static string MarkerTypedName(RowMarker? marker)
    {
        string id = marker?.TextId ?? string.Empty;
        int colon = id.IndexOf(':');
        if (colon < 0 || colon + 1 >= id.Length) return id.Trim();
        string typed = id[(colon + 1)..].Trim();
        return typed.Length > 0 ? typed : id.Trim();
    }

    /// <summary>
    /// Registers one trial as a TONE ROW ASSET at the destination the caller
    /// resolved: the composition's resources when one is loaded, else the
    /// system-wide tone row store. His ruling 2026-08-05 — the row object
    /// replaces the melody asset Save used to write. The trial's MIDI pitches
    /// split into the row's identity (the twelve pitch classes) and its
    /// display octave placement; the markers and the recipe ride along as
    /// stored data and provenance respectively. Registering an existing name
    /// replaces that row. The Assets panel refresh: the system store raises
    /// its own change event; the composition pane is refreshed here.
    /// </summary>
    private void SaveRowAsToneRowAsset(TrialListEntry entry, string finalName, Composition? composition)
    {
        var row = ToneRowResource.FromMidiPitches(entry.Pitches) with
        {
            Markers = entry.Markers.Length > 0
                ? entry.Markers.ToImmutableArray()
                : ImmutableArray<RowMarker>.Empty,
            Recipe = entry.Recipe,
            ResourceNameId = finalName,
            GeneratedUtc = DateTime.UtcNow,
        };

        if (composition != null)
        {
            composition.Resources.Register(ResourceKind.Melody, finalName, version: 1, row);
            (Owner as MainWindow)?.assetExplorerControl?.RefreshCompositionAssets();
            // The Motivic Row Studio tab is told to RE-READ, the same way the
            // Assets panel is on the line above: a composition's resource
            // collection announces no changes of its own, where the system
            // store below raises AssetsChanged and needs no telling. This is a
            // re-read trigger, not a hand-off — the rows still come out of the
            // assets, which is what D113 requires of Save.
            (Owner as MainWindow)?.motivicToneRowView?.RefreshRowNameList();
        }
        else
        {
            ToneRowAssetManager.Instance.Register(row);
        }
    }

    /// <summary>
    /// The composition now loaded, or null when none is. Resolved through the
    /// owning MainWindow's piano roll, the same way the Assets panel does.
    /// </summary>
    private Composition? ResolveActiveComposition()
    {
        if (Owner is not MainWindow mw) return null;
        return (mw.pianoRollView?.DataContext as ViewModels.PianoRollViewModel)?.Composition;
    }

    /// <summary>
    /// The entered name is already in use at the destination: asks the user
    /// to overwrite the existing melody, save under the name with a numeric
    /// suffix added, or save with the name's existing numeric suffix
    /// incremented. Each button shows the exact name it would save under;
    /// the increment choice appears only when it differs from the added
    /// suffix (i.e. when the name itself ends in a number). Returns the
    /// chosen name, or null when the user cancels.
    /// </summary>
    private string? ResolveNameCollision(string name, Func<string, bool> nameInUse, string destination)
    {
        (string stem, int? suffix) = SplitNumericSuffix(name);

        // Add a numeric suffix: the whole entered name plus the smallest
        // unused number ("Row" → "Row 1").
        string addedName = FirstFreeName(k => $"{name} {k}", 1, nameInUse);

        // Increment the existing numeric suffix: the smallest unused number
        // above the one the name already carries ("Row 4" → "Row 5").
        string incrementedName = suffix is int s
            ? FirstFreeName(k => stem + k, s + 1, nameInUse)
            : addedName;

        var choices = new List<string>
        {
            $"Overwrite \"{name}\"",
            $"Save as \"{addedName}\"",
        };
        if (incrementedName != addedName)
            choices.Add($"Save as \"{incrementedName}\"");

        int chosen = MessageBoxLite.ShowChoices(
            $"A melody named \"{name}\" already exists in {destination}.",
            "Melody name already in use", this, choices);

        return chosen switch
        {
            0 => name,
            1 => addedName,
            2 => incrementedName,
            _ => null,
        };
    }

    /// <summary>
    /// Splits a trailing integer off a name: "Row 4" → ("Row ", 4),
    /// "Row4" → ("Row", 4), "Row" → ("Row", null). The stem keeps its
    /// trailing space (or lack of one) so the incremented name preserves
    /// the user's spelling. Internal because the Motivic Row Studio tab
    /// orders its Row list by the same reading of the naming convention.
    /// </summary>
    internal static (string Stem, int? Suffix) SplitNumericSuffix(string name)
    {
        int i = name.Length;
        while (i > 0 && char.IsAsciiDigit(name[i - 1])) i--;
        if (i == name.Length) return (name, null);
        return int.TryParse(name[i..], out int n) ? (name[..i], n) : (name, null);
    }

    /// <summary>
    /// The first name of the form <paramref name="format"/>(k), k counting up
    /// from <paramref name="start"/>, that is not already in use.
    /// </summary>
    private static string FirstFreeName(Func<int, string> format, int start, Func<string, bool> inUse)
    {
        for (int k = start; ; k++)
        {
            string candidate = format(k);
            if (!inUse(candidate)) return candidate;
        }
    }

    // The 12/4 quarter-note melody rendering that used to be built here at
    // save time is now DERIVED where note events are actually needed —
    // ToneRowMelodyRenderer.Render (ruling 2026-08-05: the stored object is
    // the row itself, not its note-event rendering).

    /// <summary>
    /// The reset button (U+21BA): after a red warning confirm, a COMPLETE
    /// reset of the studio for a fresh start (his ruling 2026-07-24) — the
    /// series leaves the roll and the staff, the selection, locks, markers,
    /// and edit baseline are dropped, playback stops, the playback position
    /// returns to the first note, the Range slider returns to zero, the
    /// Prefer list returns to no preference, the Trial Rows list empties,
    /// and the Name box clears.
    /// </summary>
    private void Reset_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        bool confirmed = MessageBoxLite.ShowConfirmOverride(
            "This will clear and delete the entire contents of the melody " +
            "generator for a fresh start: the series in the piano roll and " +
            "on the staff, all selections, locks, and markers, the Range " +
            "and Prefer settings, the Trial Rows list, and the Name box.",
            "Reset the 12 Tone Row Studio?", this,
            overrideButtonText: "Clear",
            mode: MessageBoxLiteMode.DeletionWarning);
        if (!confirmed) return;

        ClearStudioToEmpty(
            "Studio reset for a fresh start (series, selection, locks, markers, Range, Prefer, Trial Rows list, name).");
    }

    /// <summary>
    /// Opens a NEW row: the studio cleared to empty, ready to build one from
    /// nothing (his order 2026-08-16, reached from the Motivic Row Studio tab's
    /// New button — "there was supposed to be a way to open the 12-tone row
    /// studio to create a new row, to call it from within the Motivic Row
    /// Studio").
    ///
    /// Asks first when a series is already standing here, for the same reason
    /// and in the same form <see cref="LoadSavedRowForEditing"/> asks: starting
    /// a new row replaces it along with its locks and markers. Answering Cancel
    /// leaves the studio exactly as it was.
    ///
    /// Writes nothing to the assets. A new row reaches them only through Save.
    /// </summary>
    public void BeginNewRow()
    {
        Activate();

        if (_authoredPitches != null)
        {
            bool replace = MessageBoxLite.ShowConfirmOverride(
                "The 12 Tone Row Studio is holding a series. Starting a new row will "
                + "replace it, along with its locks and markers.",
                "Start a new row?", this,
                overrideButtonText: "New row",
                mode: MessageBoxLiteMode.DeletionWarning);
            if (!replace)
            {
                TraceLogger.LogInspectorEvent("TwelveToneRow",
                    "New Row: cancelled - the 12 Tone Row Studio's series was kept.");
                return;
            }
        }

        ClearStudioToEmpty("New Row: the studio was cleared for a fresh row.");
    }

    /// <summary>
    /// Clears the studio to its empty state — the whole of what Reset does, but
    /// without the confirmation box, so a caller that has already asked (or that
    /// has nothing to discard) can reach it. Reset asks and then calls this;
    /// <see cref="BeginNewRow"/> does the same. One body, so the two cannot
    /// clear different amounts.
    /// </summary>
    private void ClearStudioToEmpty(string logLine)
    {
        StopPlayback();
        SeriesRoll.SetColumnLockState(SeriesRoll.LockedColumns.ToArray(), locked: false);
        RefreshLockButtonColor();
        SeriesRoll.ClearSelection();
        SeriesRoll.ClearMarkers();
        SeriesRoll.CancelMarkerGesture();
        HideMarkerEntry();
        _authoredPitches = null;
        _seriesPitches = null;
        _stepBaseline = null;
        _blockRangeShift = 0;
        SeriesRoll.SeriesPitches = null;
        SeriesStaffLane.SeriesPitches = null;
        RangeSlider.Value = 0;
        IntervalPreferenceComboBox.SelectedIndex = 0;
        MovePlaybackPosition(0);
        _storedPlayDirection = +1;
        InvalidateBlockBaseline();
        _lastGeneratedSeed = null;
        _editingSavedRowName = null;
        _editingSavedRowPitches = null;
        _editingSavedRowMarkers = null;
        TrialsListBox.Items.Clear();
        TrialNameTextBox.Clear();
        TraceLogger.LogInspectorEvent("TwelveToneRow", logLine);
    }

    /// <summary>
    /// The semitone distances the Prefer drop list's selected entry means
    /// between consecutive NOTES (actual pitches, either direction), for
    /// the generator's preference (his orders 2026-07-31, D64 + D65 — the
    /// D65 vocabulary: a leading "-" is the minor size, "+" the major, the
    /// bare number either size; t.t. the tritone; U+2205 no preference).
    /// Empty = no preference.
    /// </summary>
    private int[] PreferredIntervalDistances()
        => IntervalPreferenceComboBox.SelectedIndex switch
        {
            1 => new[] { 3 },       // -1/3  minor third
            2 => new[] { 3, 4 },    //  1/3  either third
            3 => new[] { 4 },       // +1/3  major third
            4 => new[] { 5 },       //  1/4  perfect fourth
            5 => new[] { 6 },       //  t.t. tritone
            6 => new[] { 7 },       //  1/5  perfect fifth
            7 => new[] { 8 },       // -1/6  minor sixth
            8 => new[] { 8, 9 },    //  1/6  either sixth
            9 => new[] { 9 },       // +1/6  major sixth
            10 => new[] { 10 },     // -1/7  minor seventh
            11 => new[] { 10, 11 }, //  1/7  either seventh
            12 => new[] { 11 },     // +1/7  major seventh
            _ => System.Array.Empty<int>(),
        };

    /// <summary>The selected preference entry's own text, for the Inspector log.</summary>
    private string IntervalPreferenceName()
        => ((IntervalPreferenceComboBox.SelectedItem as System.Windows.Controls.ComboBoxItem)
            ?.Content as string ?? "∅").Trim();

    /// <summary>
    /// The strength slider is FROZEN at zero while ∅ is chosen (his order
    /// 2026-07-31, D66) — no preference leaves no degree to set. Choosing an
    /// interval frees it where it stands (at zero after ∅, so the preference
    /// binds only once the slider is raised).
    /// </summary>
    private void IntervalPreference_SelectionChanged(object sender,
        System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (PreferenceStrengthSlider == null) return;   // fires during XAML load
        if (IntervalPreferenceComboBox.SelectedIndex == 0)
        {
            PreferenceStrengthSlider.Value = 0;
            PreferenceStrengthSlider.IsEnabled = false;
        }
        else
        {
            PreferenceStrengthSlider.IsEnabled = true;
        }
    }

    /// <summary>
    /// Every in-range pitch of a pitch class standing a preferred distance
    /// above or below the previous note. Empty when the pitch class cannot
    /// realize the preferred interval inside the active range.
    /// </summary>
    private List<int> PreferredPlacements(int pitchClass, int previousPitch, int[] distances)
    {
        var result = new List<int>();
        int low = ActiveLowPitch, high = ActiveHighPitch;
        foreach (int d in distances)
        {
            foreach (int p in new[] { previousPitch + d, previousPitch - d })
            {
                if (p >= low && p <= high && p % 12 == pitchClass && !result.Contains(p))
                    result.Add(p);
            }
        }
        return result;
    }

    /// <summary>
    /// Generates a trial series: a seeded random ordering of the 12 pitch
    /// classes, each note placed at random among that pitch class's
    /// positions inside the active (Range-limited) range. The seed is
    /// logged to the Inspector so a trial can be reproduced (with the same
    /// Range and interval-preference settings, which the log records).
    ///
    /// LOCKED notes (the blue ones) are held CONSTANT: they keep their
    /// exact pitch, and the generator re-fills only the remaining
    /// positions, drawing a random ordering of the pitch classes not
    /// already held. The result is still a full 12-tone series (every
    /// pitch class once). The locks survive the generation, so the fill
    /// can be re-rolled against the same constants.
    ///
    /// With an INTERVAL PREFERENCE chosen (D64), each next note is drawn
    /// from the remaining pitch classes that can stand the preferred
    /// interval from the note before it (held notes included), and placed
    /// at an octave that realizes it; where no remaining pitch class can,
    /// that one step falls back to the ordinary free draw. The DEGREE of
    /// preference is the strength slider (D66): each step where the
    /// interval is available takes it with probability strength/10 — full
    /// = always, 0 = the preference never binds (the plain free fill).
    /// </summary>
    private void GenerateTrial_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        int seed = Random.Shared.Next();
        _lastGeneratedSeed = seed;
        var rng = new Random(seed);

        // The locked positions are held constant (only when there is a
        // current series to read their pitches from).
        var heldColumns = _seriesPitches == null
            ? new HashSet<int>()
            : new HashSet<int>(SeriesRoll.LockedColumns);

        var heldPitchClasses = new HashSet<int>();
        foreach (int c in heldColumns)
            heldPitchClasses.Add(_seriesPitches![c] % 12);

        // A random ordering of the pitch classes NOT already held.
        int[] freePitchClasses = Enumerable.Range(0, 12)
            .Where(pc => !heldPitchClasses.Contains(pc)).ToArray();
        for (int i = freePitchClasses.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (freePitchClasses[i], freePitchClasses[j]) = (freePitchClasses[j], freePitchClasses[i]);
        }

        // Held positions keep their exact pitch. With no preference, the
        // free positions take the shuffled remaining pitch classes, each
        // placed at a random octave; with one, each free position draws
        // from the remaining pitch classes that can stand the preferred
        // interval from the note before it, placed at an octave realizing
        // it, falling back to the free draw when none can (D64).
        var pitches = new int[TwoOctavePianoRollControl.OrderColumnCount];
        int[] preferred = PreferredIntervalDistances();
        int strength = (int)Math.Round(PreferenceStrengthSlider.Value);
        if (preferred.Length == 0 || strength <= 0)
        {
            int fill = 0;
            for (int col = 0; col < pitches.Length; col++)
            {
                if (heldColumns.Contains(col))
                    pitches[col] = _seriesPitches![col];
                else
                    pitches[col] = PlacePitchClassInActiveRange(freePitchClasses[fill++], rng);
            }
        }
        else
        {
            var remaining = new List<int>(freePitchClasses);
            int? previous = null;
            for (int col = 0; col < pitches.Length; col++)
            {
                if (heldColumns.Contains(col))
                {
                    pitches[col] = _seriesPitches![col];
                    previous = pitches[col];
                    continue;
                }

                int pc;
                int pitch;
                if (previous == null)
                {
                    // The row's first note has nothing to stand an interval
                    // from — a free draw.
                    pc = remaining[rng.Next(remaining.Count)];
                    pitch = PlacePitchClassInActiveRange(pc, rng);
                }
                else
                {
                    var matching = new List<int>();
                    foreach (int candidate in remaining)
                    {
                        if (PreferredPlacements(candidate, previous.Value, preferred).Count > 0)
                            matching.Add(candidate);
                    }
                    // The DEGREE of preference (D66): a step where the
                    // interval is available takes it with probability
                    // strength/10; a declined or unavailable step is the
                    // plain free draw.
                    bool binds = matching.Count > 0 && rng.Next(10) < strength;
                    if (binds)
                    {
                        pc = matching[rng.Next(matching.Count)];
                        var placements = PreferredPlacements(pc, previous.Value, preferred);
                        pitch = placements[rng.Next(placements.Count)];
                    }
                    else
                    {
                        pc = remaining[rng.Next(remaining.Count)];
                        pitch = PlacePitchClassInActiveRange(pc, rng);
                    }
                }
                remaining.Remove(pc);
                pitches[col] = pitch;
                previous = pitch;
            }
        }
        _authoredPitches = pitches;
        _blockRangeShift = 0;   // held notes were read from the display, shift and all

        ShowDisplayedSeries(DeriveDisplayedSeries(_authoredPitches));

        // Any selection survives the trial. Refresh the edit baseline so a
        // lone selected note can still be stepped/dragged against the new
        // series; clear it when the selection is not a single note.
        if (SeriesRoll.SelectedOrderIndex >= 0)
        {
            _authoredPitches = (int[])_seriesPitches.Clone();
            _stepBaseline = (int[])_seriesPitches.Clone();
        }
        else
        {
            _stepBaseline = null;
        }

        StopPlayback();
        MovePlaybackPosition(0);
        InvalidateBlockBaseline();

        int range = (int)Math.Round(RangeSlider.Value);
        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Trial series seed={seed}: pc order {string.Join(" ", _seriesPitches.Select(p => p % 12))}"
            + (heldColumns.Count > 0
                ? $"; held {heldColumns.Count} locked note(s) at position(s) "
                    + string.Join(" ", heldColumns.OrderBy(c => c).Select(c => c + 1))
                : "")
            + (range > 0 ? $"; range={range}" : "")
            + (preferred.Length > 0 && strength > 0
                ? $"; prefer={IntervalPreferenceName()} strength={strength}" : ""));
    }

    /// <summary>
    /// A finished creation gesture in the marker lane: a click asks for a
    /// POINT marker, whose name entry unrolls from under the marker lane
    /// (his ruling 2026-07-30 — the small ID dialog is gone). A point has
    /// nothing to leave on screen, so nothing is drawn in the lane until the
    /// entry is accepted; cancelling creates nothing (D36). The drag that
    /// asked for a SPAN went with D148 (2026-08-12).
    /// </summary>
    private void SeriesRoll_MarkerCreationRequested(object? sender, MarkerCreationRequestedEventArgs e)
        => ShowMarkerEntryForNewPoint(e.Column);

    // The marker-name entry's own height, matching Height="76" on the panel
    // in the XAML. The roll holds exactly this much space open under the
    // marker lane while the entry is showing. It was 70 until 2026-07-30,
    // about 4px short of what the two rows measure, so the buttons hung past
    // the panel's bottom edge onto the note grid.
    private const double MarkerEntryPanelHeight = 76.0;

    // The existing marker the open entry is renaming, or null when the entry
    // is naming a newly drawn one.
    private RowMarker? _markerBeingRenamed;

    // The order position a newly clicked POINT marker will stand on while its
    // entry is open, or -1 when the entry is not naming a new point. A point
    // has no drawing until it is accepted, so the dialog holds the position
    // itself.
    private int _pendingPointColumn = -1;

    /// <summary>
    /// The fixed, uneditable part of a marker's name: the order position it
    /// stands on, 1-based, ending in a colon ("7:"). Markers of an older row
    /// may carry the two-ended span form ("4-7:"); this composes only the
    /// point form, which is the only kind the studio now names.
    /// </summary>
    private static string MarkerPrefix(int column) => $"{column + 1}:";

    /// <summary>
    /// A typed name is REQUIRED on every marker this entry names (his ruling
    /// 2026-07-30: more than one point marker may stand on one position with
    /// different meanings, so the position alone cannot identify it). The
    /// accept button stays disabled until the box holds text — the same gate
    /// the point ID box carried before (D36). Called when the entry opens and
    /// on every keystroke in the name box.
    /// </summary>
    private void RefreshMarkerEntryAcceptGate()
    {
        MarkerEntryAcceptButton.IsEnabled = MarkerEntryNameTextBox.Text.Trim().Length > 0;
    }

    private void MarkerEntryName_TextChanged(object sender,
        System.Windows.Controls.TextChangedEventArgs e) => RefreshMarkerEntryAcceptGate();

    // The name as last ENTERED with a carriage return (or as the entry loaded
    // it). Typing alone does not change it — his ruling 2026-07-30: a name
    // entry or edit must be entered with a carriage return before anything
    // will act on it.
    private string _markerEntryEnteredName = string.Empty;

    /// <summary>True when the box holds typing that has not been entered.</summary>
    private bool MarkerEntryHasUnenteredChange
        => !string.Equals(MarkerEntryNameTextBox.Text.Trim(),
            _markerEntryEnteredName, StringComparison.Ordinal);

    /// <summary>
    /// The carriage return ENTERS what is typed (his ruling 2026-07-30). It
    /// does not submit anything — the accept button alone creates or renames
    /// a marker, so a bare Enter still commits no dialog (D4).
    /// </summary>
    private void MarkerEntryName_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter && e.Key != Key.Return) return;

        e.Handled = true;
        if (!MarkerEntryHasUnenteredChange) return;

        _markerEntryEnteredName = MarkerEntryNameTextBox.Text.Trim();
        TraceLogger.LogInspectorEvent("TwelveToneRow",
            _markerEntryEnteredName.Length > 0
                ? $"Marker name entered: \"{_markerEntryEnteredName}\"."
                : "Marker name entered: empty.");
    }

    /// <summary>
    /// Refuses an action that would act on typing nobody has entered, and says
    /// why (his ruling 2026-07-30). Returns true when the caller must stop.
    /// </summary>
    private bool RefuseUnenteredMarkerName()
    {
        if (!MarkerEntryHasUnenteredChange) return false;

        MessageBoxLite.Show(
            "The name in the box has been changed but not entered. Press the "
            + "carriage return in the name box to enter it, or cancel the entry "
            + "to leave the name as it was.",
            "The name has not been entered", this);
        return true;
    }

    /// <summary>
    /// The wastebasket in the name entry: the ONLY way a marker is deleted
    /// (his ruling 2026-07-30, which took the Delete key off that job). It
    /// removes the marker the entry is loaded on, after the red ask-first box,
    /// and closes the entry — there is nothing left to name.
    /// </summary>
    private void MarkerEntryDelete_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (_markerBeingRenamed is not RowMarker marker) return;

        bool confirmed = MessageBoxLite.ShowConfirmOverride(
            $"This will delete the marker \"{marker.TextId}\" from the marker lane.",
            "Delete this marker?", this,
            overrideButtonText: "Delete",
            mode: MessageBoxLiteMode.DeletionWarning);
        if (!confirmed) return;

        SeriesRoll.RemoveMarker(marker);
        HideMarkerEntry();
        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Deleted marker \"{marker.TextId}\".");
    }

    /// <summary>
    /// Unrolls the name entry under the marker lane for a newly clicked POINT
    /// marker (his ruling 2026-07-30, replacing the small ID dialog). The
    /// fixed prefix is the position; the typed name is REQUIRED, because he
    /// places more than one point marker on a position and they carry
    /// different meanings, so the position alone cannot tell them apart; the
    /// marker itself is created only when the entry is accepted.
    /// </summary>
    private void ShowMarkerEntryForNewPoint(int column)
    {
        _markerBeingRenamed = null;
        _pendingPointColumn = column;
        _markerStack = Array.Empty<RowMarker>();
        _markerStackIndex = 0;
        OpenMarkerEntry(column, existingName: string.Empty);
        RefreshMarkerStackWalker();
    }

    /// <summary>
    /// The same entry opened on an EXISTING marker (his ruling 2026-07-28: a
    /// double-click on a marker rolls its name entry open, and a further click
    /// where several stand steps to the next one). The fixed prefix comes from
    /// the marker's own position; the box holds whatever name it already
    /// carries, so accepting with the box untouched leaves the name as it was.
    /// Only POINT markers reach here — the lane does not hit-test spans since
    /// D148.
    /// </summary>
    // Every marker standing on the spot the entry was opened on, topmost
    // first, and which of them is loaded now. The numbered button walks them
    // (his spec 2026-07-30); an entry opened to CREATE a marker has no stack.
    private IReadOnlyList<RowMarker> _markerStack = Array.Empty<RowMarker>();
    private int _markerStackIndex;

    /// <summary>
    /// Shows which flag of a stack is loaded — "1 of 4" — and hides the walker
    /// entirely while the entry is naming a marker that does not exist yet.
    /// </summary>
    private void RefreshMarkerStackWalker()
    {
        if (_markerStack.Count == 0)
        {
            MarkerStackWalker.Visibility = System.Windows.Visibility.Collapsed;
            return;
        }

        MarkerStackWalker.Visibility = System.Windows.Visibility.Visible;
        MarkerStackIndexButton.Content = (_markerStackIndex + 1).ToString();
        MarkerStackCountText.Text = _markerStack.Count.ToString();
    }

    /// <summary>
    /// The numbered button: step to the next flag on this spot, wrapping back
    /// to the first, select it in the lane, and load its name into the entry
    /// (his spec 2026-07-30). Anything typed but not accepted is dropped —
    /// stepping on is not a way to rename.
    /// </summary>
    private void MarkerStackIndex_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (_markerStack.Count < 2) return;
        if (RefuseUnenteredMarkerName()) return;

        var stack = _markerStack;
        int next = (_markerStackIndex + 1) % stack.Count;
        var marker = stack[next];
        SeriesRoll.SelectMarker(marker);
        ShowMarkerEntryForMarker(marker);
        _markerStack = stack;
        _markerStackIndex = next;
        RefreshMarkerStackWalker();
        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Loaded flag {next + 1} of {stack.Count} on this spot: \"{marker.TextId}\".");
    }

    private void ShowMarkerEntryForMarker(RowMarker marker)
    {
        _markerBeingRenamed = marker;
        _pendingPointColumn = -1;
        _markerStack = Array.Empty<RowMarker>();
        _markerStackIndex = 0;
        OpenMarkerEntry(marker.FirstColumn,
            OptionalNamePart(marker.TextId, marker.FirstColumn));
        RefreshMarkerStackWalker();
    }

    /// <summary>
    /// The typed part of a marker's ID: everything after the required
    /// position prefix. Returns the whole ID unchanged when it does not carry
    /// the expected prefix — an older point marker, whose ID was the bare
    /// typed text before 2026-07-30, or a marker read back from an older file
    /// — so nothing the user typed is ever silently dropped.
    /// </summary>
    private static string OptionalNamePart(string textId, int column)
    {
        string prefix = MarkerPrefix(column);
        return textId.StartsWith(prefix, StringComparison.Ordinal)
            ? textId[prefix.Length..].TrimStart()
            : textId;
    }

    // True while the entry's roll-up animation runs; its Completed handler
    // collapses the panel only when a reopen has not intervened.
    private bool _markerEntryClosing;

    /// <summary>
    /// Rolls the entry open under the marker lane and squeezes the roll's
    /// pitch rows down into the height left below it, both over the same
    /// short growth (his ruling 2026-07-28 — the entry no longer covers the
    /// note grid). Reopening while the roll-up is still running picks up
    /// from wherever it stands.
    /// </summary>
    private void OpenMarkerEntry(int column, string existingName)
    {
        MarkerEntryPrefixText.Text = MarkerPrefix(column);

        // The prefix is drawn inside the name box; open exactly its width of
        // left padding so the typed name starts after it (his spec
        // 2026-07-30). DesiredSize carries the TextBlock's own 4px left
        // margin, and 3 more clears the box's 1px border and leaves a small
        // gap between the prefix and the first typed character.
        MarkerEntryPrefixText.Measure(new System.Windows.Size(
            double.PositiveInfinity, double.PositiveInfinity));
        MarkerEntryNameTextBox.Padding = new System.Windows.Thickness(
            MarkerEntryPrefixText.DesiredSize.Width + 3, 1, 2, 1);

        MarkerEntryNameTextBox.Text = existingName;
        MarkerEntryNameTextBox.CaretIndex = existingName.Length;
        // What the entry opened with counts as entered; only the user's own
        // typing has to be entered with a carriage return.
        _markerEntryEnteredName = existingName.Trim();
        RefreshMarkerEntryAcceptGate();
        MarkerEntryDeleteButton.Visibility = _markerBeingRenamed != null
            ? System.Windows.Visibility.Visible
            : System.Windows.Visibility.Collapsed;

        // From 0 on a fresh open; from the current part-way value when the
        // entry is already showing (a reopen or an interrupted close).
        bool fresh = MarkerEntryPanel.Visibility != System.Windows.Visibility.Visible;
        _markerEntryClosing = false;
        MarkerEntryPanel.Visibility = System.Windows.Visibility.Visible;

        var unroll = new System.Windows.Media.Animation.DoubleAnimation(
            1.0, System.TimeSpan.FromMilliseconds(160));
        var squeeze = new System.Windows.Media.Animation.DoubleAnimation(
            MarkerEntryPanelHeight, System.TimeSpan.FromMilliseconds(160));
        if (fresh)
        {
            unroll.From = 0.0;
            squeeze.From = 0.0;
        }
        MarkerEntryUnrollTransform.BeginAnimation(
            System.Windows.Media.ScaleTransform.ScaleYProperty, unroll);
        SeriesRoll.BeginAnimation(
            TwoOctavePianoRollControl.LaneSqueezeHeightProperty, squeeze);

        MarkerEntryNameTextBox.Focus();
    }

    /// <summary>
    /// ROLLS the marker-name entry back up — the same 160 ms growth in reverse
    /// (his 2026-07-28 word: it rolled down but popped up) — and lets the
    /// squeezed pitch rows back out alongside it. The panel collapses when
    /// the roll-up finishes, unless a reopen interrupted it.
    /// </summary>
    private void HideMarkerEntry()
    {
        _markerBeingRenamed = null;
        _pendingPointColumn = -1;
        _markerStack = Array.Empty<RowMarker>();
        _markerStackIndex = 0;
        RefreshMarkerStackWalker();
        if (MarkerEntryPanel.Visibility != System.Windows.Visibility.Visible)
            return;

        _markerEntryClosing = true;
        var rollUp = new System.Windows.Media.Animation.DoubleAnimation(
            0.0, System.TimeSpan.FromMilliseconds(160));
        rollUp.Completed += (_, __) =>
        {
            if (!_markerEntryClosing) return;
            _markerEntryClosing = false;
            MarkerEntryPanel.Visibility = System.Windows.Visibility.Collapsed;
            SeriesRoll.BeginAnimation(TwoOctavePianoRollControl.LaneSqueezeHeightProperty, null);
            SeriesRoll.LaneSqueezeHeight = 0;
        };
        MarkerEntryUnrollTransform.BeginAnimation(
            System.Windows.Media.ScaleTransform.ScaleYProperty, rollUp);
        SeriesRoll.BeginAnimation(
            TwoOctavePianoRollControl.LaneSqueezeHeightProperty,
            new System.Windows.Media.Animation.DoubleAnimation(
                0.0, System.TimeSpan.FromMilliseconds(160)));
    }

    /// <summary>
    /// The entry's accept button, serving both cases it can be open for. On a
    /// newly clicked POINT it creates the marker named "position:" plus the
    /// typed text (his ruling 2026-07-30). On an EXISTING marker (the entry
    /// was opened by double-clicking it) it renames that marker in place — the
    /// marker itself does not move. The newly drawn SPAN this button also used
    /// to commit went with D148 (2026-08-12).
    /// </summary>
    private void MarkerEntryAccept_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (RefuseUnenteredMarkerName()) return;

        string typedName = MarkerEntryNameTextBox.Text.Trim();

        // The gate on the button should have prevented this; refuse anyway, so
        // no path can create a marker without its required name.
        if (typedName.Length == 0) return;

        string ComposeId(int column) => MarkerPrefix(column) + " " + typedName;

        if (_markerBeingRenamed is RowMarker existing)
        {
            string newId = ComposeId(existing.FirstColumn);
            SeriesRoll.ReplaceMarker(existing, existing with { TextId = newId });
            // The cycle ends here, but only after ReplaceMarker has kept its
            // list current — HideMarkerEntry clears it.
            HideMarkerEntry();
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                $"Renamed point marker to \"{newId}\".");
            return;
        }

        if (_pendingPointColumn < 0)
        {
            HideMarkerEntry();
            return;
        }

        int column = _pendingPointColumn;

        // At most ONE point marker may stand on a note (ruling D98,
        // 2026-08-03). A second is refused rather than silently dropped,
        // and the entry stays open so the position can be reconsidered.
        var standing = SeriesRoll.Markers.FirstOrDefault(
            m => m.Kind == RowMarkerKind.Point && m.FirstColumn == column);
        if (standing != null)
        {
            NotificationWindow.Show(
                $"Position {column + 1} already carries the point marker \"{MarkerTypedName(standing)}\". "
                + "A note takes only one point marker.",
                owner: this);
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                $"Refused a second point marker on position {column + 1} (D98).");
            return;
        }

        string pointId = ComposeId(column);
        SeriesRoll.AddMarker(new RowMarker(RowMarkerKind.Point, column, column, pointId));
        HideMarkerEntry();
        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Added point marker \"{pointId}\" on position {column + 1}.");
    }

    /// <summary>
    /// The entry's red X: on a newly clicked point it creates nothing (there
    /// is no drawing to discard); on an existing marker it just closes the
    /// entry, leaving that marker's name as it was.
    /// </summary>
    private void MarkerEntryCancel_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        string what = _markerBeingRenamed != null
            ? "Marker rename cancelled."
            : "Point marker creation cancelled.";
        SeriesRoll.CancelMarkerGesture();
        HideMarkerEntry();
        TraceLogger.LogInspectorEvent("TwelveToneRow", what);
    }

    /// <summary>
    /// A double-click on a marker loads the SELECTED marker into its name
    /// entry (his ruling 2026-07-28 — single clicks only select, cycling
    /// where markers share a spot). It loads into the roll-down entry since
    /// his ruling of 2026-07-30; accepting renames in place.
    /// Since his ruling of 2026-07-31 the same request also comes from the
    /// stack list a hovered stack drops: a click on a name there loads that
    /// name's marker.
    /// </summary>
    private void SeriesRoll_MarkerEditRequested(object? sender, MarkerEditRequestedEventArgs e)
    {
        // The whole stack rides with the loaded marker for the numbered
        // button to walk (his spec 2026-07-30), and the walker's number is
        // the loaded marker's own place in it — 1 on a double-click (the
        // flag on top loads), the clicked name's place on a list click.
        ShowMarkerEntryForMarker(e.Marker);
        _markerStack = e.Stack;
        _markerStackIndex = 0;
        for (int i = 0; i < e.Stack.Count; i++)
        {
            if (ReferenceEquals(e.Stack[i], e.Marker))
            {
                _markerStackIndex = i;
                break;
            }
        }
        RefreshMarkerStackWalker();
    }

    // ---- TEMPORARY octave diagnostics (2026-08-02, ISS-129) ------------------
    // Three members: the position readout both lines share, the range readout,
    // and the click-time capture. They come out together when ISS-129 closes.

    /// <summary>
    /// For each order position: the roll row the note draws on (0 = the top
    /// row, B5; 23 = the bottom, C4), the name the pitch-name lane puts on it,
    /// and its MIDI number. The three come from three separate formulas, so a
    /// disagreement between them shows here as a number out of step with its
    /// neighbours.
    /// </summary>
    private static string PositionReadout(IReadOnlyList<int> pitches)
        => string.Join("  ", pitches.Select((p, i) =>
            $"{i + 1}:row{TwoOctavePianoRollControl.PitchRowCount - 1 - (p - TwoOctavePianoRollControl.LowestMidiPitch)}"
            + $"/{NoteName(p)}/midi{p}"));

    private string ActiveRangeReadout()
        => $"range {ActiveLowPitch}({NoteName(ActiveLowPitch)})"
           + $"..{ActiveHighPitch}({NoteName(ActiveHighPitch)})";

    /// <summary>
    /// The capture ISS-129 most needs. A click CURES the fault he reported, so
    /// the state one instant BEFORE the click is the faulty state — and this
    /// runs there: the roll raises NoteClicked before any selection branch
    /// acts, and it is the selection change that bakes the display into
    /// <see cref="_authoredPitches"/> and resets <see cref="_blockRangeShift"/>
    /// to zero. So this line holds what the bake is about to destroy.
    /// It prints the DISPLAYED series beside the AUTHORED one, the shift, and
    /// the locked positions, because the standing lead is that a locked note
    /// takes <c>authored + _blockRangeShift</c> and is never folded into the
    /// active range — so a shift left over from a state that no longer exists
    /// would displace exactly one group of notes by whole octaves.
    /// </summary>
    private void LogClickedState(NoteClickedEventArgs e)
    {
        if (_seriesPitches == null) return;

        var locked = SeriesRoll.LockedColumns.OrderBy(c => c).Select(c => c + 1).ToArray();
        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"click on position {e.OrderIndex + 1} ({NoteName(e.MidiPitch)}/midi{e.MidiPitch})"
            + $" — {ActiveRangeReadout()} — blockRangeShift {_blockRangeShift}"
            + $" — locked {(locked.Length == 0 ? "none" : string.Join(",", locked))}"
            + $" — displayed {PositionReadout(_seriesPitches)}"
            + $" — authored {(_authoredPitches == null ? "none" : string.Join(" ", _authoredPitches))}");
    }

    // ---- end TEMPORARY octave diagnostics ------------------------------------

    /// <summary>
    /// A click on a note sounds that note (his order 2026-08-02), for the
    /// length a note takes in the row's own playback — the studio carries no
    /// tempo of its own, so its playing note IS its note length. It sounds on
    /// its own channel so a running playback loop is not cut into, and it
    /// neither starts nor stops that loop.
    /// </summary>
    private void SeriesRoll_NoteClicked(object? sender, NoteClickedEventArgs e)
    {
        LogClickedState(e);

        _soundfontPlayer?.PlayNotePreview(
            e.MidiPitch,
            velocity: ClickAuditionVelocity,
            channel: ClickAuditionChannel,
            durationMs: (int)NoteDuration.TotalMilliseconds);
    }

    /// <summary>
    /// A new selection bakes the current display into the authored series
    /// and freezes it as the step baseline; deselection clears the baseline.
    /// </summary>
    private void SeriesRoll_SelectedNoteChanged(object? sender, EventArgs e)
    {
        if (SeriesRoll.SelectedOrderIndex >= 0 && _seriesPitches != null)
        {
            _authoredPitches = (int[])_seriesPitches.Clone();
            _blockRangeShift = 0;
            _stepBaseline = (int[])_seriesPitches.Clone();
        }
        else
        {
            _stepBaseline = null;
        }
    }

    /// <summary>
    /// Arrow keys, handled at the window level so they work no matter which
    /// control holds the keyboard focus. Up/Down move the selected note one
    /// semitone per press when exactly one UNLOCKED note is selected;
    /// otherwise, with locked notes present, Up/Down move the whole locked
    /// block one semitone and Left/Right move it one order position per
    /// press (ruling D27).
    /// </summary>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        // Keys typed while a text box holds the focus (the marker-name box,
        // the Name box) belong to the text box — the studio's key gestures
        // (Space playback, arrow steps, Delete) stay out of its way. Only
        // Escape passes through: it cancels all actions (his ruling
        // 2026-07-27).
        if (Keyboard.FocusedElement is System.Windows.Controls.TextBox && e.Key != Key.Escape)
        {
            base.OnPreviewKeyDown(e);
            return;
        }

        // The studio's key gestures act on the ROW tab's surface, so with a
        // different tab forward (Rhythm Cells / Rhythm Cycles, 2026-08-18)
        // they do nothing — Space must not start a playback the user cannot
        // see. Escape still passes through to the dialog's own handling.
        if (!RowTab.IsSelected && e.Key != Key.Escape)
        {
            base.OnPreviewKeyDown(e);
            return;
        }

        if (e.Key == Key.Space)
        {
            // A press toggles play/stop through the buttons' core path (his
            // spec 2026-07-29, D49 + amendment): plain Space stops ON the
            // playing note, and pressed again begins ON that note, in the
            // stored direction; Shift+Space reverses the play direction.
            // Auto-repeat while the key stays down is ignored — the toggle
            // acts once per press.
            if (!e.IsRepeat)
            {
                if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
                    ReversePlayDirection();
                else
                    HandleSpacePress();
            }
            e.Handled = true;
            return;
        }

        // Escape cancels all marker actions (his ruling 2026-07-27): a
        // creation press still under the mouse and the marker-name entry,
        // whichever of the two is open.
        if (e.Key == Key.Escape)
        {
            bool cancelled = SeriesRoll.CancelMarkerGesture();
            string what = _markerBeingRenamed != null
                ? "Marker rename cancelled."
                : "Point marker creation cancelled.";
            if (MarkerEntryPanel.Visibility == System.Windows.Visibility.Visible)
            {
                HideMarkerEntry();
                cancelled = true;
            }
            if (cancelled)
            {
                TraceLogger.LogInspectorEvent("TwelveToneRow", what);
                e.Handled = true;
                return;
            }
        }

        // The Delete key no longer removes a marker: deleting one is done on
        // the name entry's wastebasket and nowhere else (his ruling
        // 2026-07-30), so a stray Delete press cannot lose one.

        if (e.Key == Key.Up || e.Key == Key.Down)
        {
            int selected = SeriesRoll.SelectedOrderIndex;
            if (selected >= 0 && _seriesPitches != null
                && !SeriesRoll.LockedColumns.Contains(selected))
            {
                int current = _seriesPitches[selected];
                int delta = e.Key == Key.Up ? +1 : -1;

                // The step SKIPS past pitch classes held by locked notes
                // (his ruling 2026-07-27, D28 follow-up): it lands on the
                // nearest pitch in the arrow's direction whose class no
                // locked note holds.
                int? target = ComputeArrowStepTarget(current, delta, selected);
                if (target == null)
                {
                    // Nothing free between here and the range edge. Log only
                    // when locked notes were actually in the way — a plain
                    // press against the range edge stays silent, as before.
                    if (current + delta >= ActiveLowPitch && current + delta <= ActiveHighPitch)
                    {
                        TraceLogger.LogInspectorEvent("TwelveToneRow",
                            $"Position {selected + 1} step refused - every pitch {(delta > 0 ? "above" : "below")} within the range belongs to a locked note.");
                    }
                }
                else if (ApplySelectedNoteMove(target.Value, out string correction))
                {
                    TraceLogger.LogInspectorEvent("TwelveToneRow",
                        $"Position {selected + 1} stepped {NoteName(current)}→{NoteName(_seriesPitches![selected])}; {correction}");
                }
                e.Handled = true;
                return;
            }

            if (_seriesPitches != null && SeriesRoll.LockedColumns.Count > 0)
            {
                NudgeBlock(stepColumns: 0, stepSemitones: e.Key == Key.Up ? +1 : -1);
                e.Handled = true;
                return;
            }
        }

        if ((e.Key == Key.Left || e.Key == Key.Right)
            && _seriesPitches != null && SeriesRoll.LockedColumns.Count > 0)
        {
            NudgeBlock(stepColumns: e.Key == Key.Right ? +1 : -1, stepSemitones: 0);
            e.Handled = true;
            return;
        }
        base.OnPreviewKeyDown(e);
    }

    /// <summary>
    /// Live drag moves from the roll: apply silently while the drag runs,
    /// log one summary line on release.
    /// </summary>
    private void SeriesRoll_NoteMoveRequested(object? sender, NoteMoveRequestedEventArgs e)
    {
        if (_seriesPitches == null || _stepBaseline == null) return;

        ApplySelectedNoteMove(e.RequestedMidiPitch, out string correction);

        if (e.IsFinal && _seriesPitches[e.OrderIndex] != _stepBaseline[e.OrderIndex])
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                $"Position {e.OrderIndex + 1} dragged {NoteName(_stepBaseline[e.OrderIndex])}→{NoteName(_seriesPitches[e.OrderIndex])}; {correction}");
        }
    }

    /// <summary>
    /// Moves the selected note to <paramref name="targetPitch"/> (clamped to
    /// the active range) and rebuilds the series from the step baseline:
    /// selected note at its new pitch; the baseline holder of that pitch
    /// class (if the pitch class differs from the selected note's baseline
    /// one) takes the vacated pitch class in its own octave, folded into the
    /// active range; every other note stands at its baseline pitch. When the
    /// holder of the target pitch class is LOCKED, the move is REFUSED — a
    /// locked note can never be displaced by an edit to another note (ruling
    /// D28); <paramref name="correction"/> carries the refusal message. The
    /// result is baked into the authored series. Returns false when nothing
    /// moved.
    /// </summary>
    private bool ApplySelectedNoteMove(int targetPitch, out string correction)
    {
        correction = "";
        int selected = SeriesRoll.SelectedOrderIndex;
        if (selected < 0 || _seriesPitches == null || _stepBaseline == null) return false;

        int low = ActiveLowPitch, high = ActiveHighPitch;
        int target = Math.Max(low, Math.Min(high, targetPitch));
        if (target == _seriesPitches[selected]) return false;

        int basePc = _stepBaseline[selected] % 12;
        int targetPc = target % 12;

        var pitches = (int[])_stepBaseline.Clone();
        pitches[selected] = target;

        if (targetPc == basePc)
        {
            correction = "octave apart from its origin, no other note displaced";
        }
        else
        {
            int displaced = -1;
            for (int k = 0; k < _stepBaseline.Length; k++)
            {
                if (k != selected && _stepBaseline[k] % 12 == targetPc)
                {
                    displaced = k;
                    break;
                }
            }

            if (displaced >= 0 && SeriesRoll.LockedColumns.Contains(displaced))
            {
                // A single-note edit never moves columns, so the baseline
                // index is the current column: the swap partner is locked.
                correction = $"refused - position {displaced + 1} holds that pitch class and is locked";
                return false;
            }

            if (displaced < 0)
            {
                correction = "no note held the new pitch class (series was not serial?)";
            }
            else
            {
                int displacedBase = _stepBaseline[displaced];
                int keepOctave = (displacedBase - TwoOctavePianoRollControl.LowestMidiPitch) / 12;
                pitches[displaced] = FoldIntoActiveRange(
                    TwoOctavePianoRollControl.LowestMidiPitch + basePc + 12 * keepOctave);
                correction = $"position {displaced + 1} {NoteName(displacedBase)}→{NoteName(pitches[displaced])}, others at baseline";
            }
        }

        ShowDisplayedSeries(pitches);
        _authoredPitches = (int[])pitches.Clone();
        _blockRangeShift = 0;
        InvalidateBlockBaseline();
        return true;
    }

    /// <summary>
    /// True when the pitch class of <paramref name="pitch"/> is held (in the
    /// step baseline) by a LOCKED note other than the selected one — landing
    /// there would displace a locked note, which ruling D28 forbids. The
    /// selected note's own pitch class is never blocked (same-class moves
    /// are octave moves, displacing nothing).
    /// </summary>
    private bool IsPitchClassHeldByLockedNote(int pitch, int selected)
    {
        if (_stepBaseline == null) return false;
        int pc = pitch % 12;
        if (_stepBaseline[selected] % 12 == pc) return false;
        for (int k = 0; k < _stepBaseline.Length; k++)
        {
            if (k != selected && _stepBaseline[k] % 12 == pc
                && SeriesRoll.LockedColumns.Contains(k))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Where an Up/Down arrow step from <paramref name="current"/> lands:
    /// the nearest pitch in the step's direction whose pitch class no locked
    /// note holds (the skip ruling, 2026-07-27), inside the active range.
    /// Null when no such pitch exists before the range edge.
    /// </summary>
    private int? ComputeArrowStepTarget(int current, int delta, int selected)
    {
        for (int target = current + delta;
             target >= ActiveLowPitch && target <= ActiveHighPitch;
             target += delta)
        {
            if (!IsPitchClassHeldByLockedNote(target, selected)) return target;
        }
        return null;
    }

    // ── Locked-block movement (ruling D27) ─────────────────────────────────

    /// <summary>Drops the block-move baseline; the next block move starts fresh.</summary>
    private void InvalidateBlockBaseline()
    {
        _blockBaselinePitches = null;
        _blockBaselineLocked = null;
        _blockCommittedDeltaColumns = 0;
        _blockCommittedDeltaSemitones = 0;
    }

    /// <summary>
    /// Captures the block-move baseline (the displayed series + the locked
    /// columns as they stand) if none is held. False when there is nothing
    /// to move — no series or no locked notes.
    /// </summary>
    private bool EnsureBlockBaseline()
    {
        if (_blockBaselinePitches != null) return true;
        if (_seriesPitches == null || SeriesRoll.LockedColumns.Count == 0) return false;
        _blockBaselinePitches = (int[])_seriesPitches.Clone();
        _blockBaselineLocked = SeriesRoll.LockedColumns.OrderBy(c => c).ToArray();
        _blockCommittedDeltaColumns = 0;
        _blockCommittedDeltaSemitones = 0;
        return true;
    }

    /// <summary>
    /// One arrow-key step of the locked block; the step adds to the committed
    /// offset from the baseline.
    /// </summary>
    private void NudgeBlock(int stepColumns, int stepSemitones)
    {
        if (!EnsureBlockBaseline()) return;

        ApplyBlockMove(_blockCommittedDeltaColumns + stepColumns,
                       _blockCommittedDeltaSemitones + stepSemitones,
                       out _blockCommittedDeltaColumns, out _blockCommittedDeltaSemitones);
    }

    /// <summary>
    /// A drag of the locked block (the roll raises cumulative deltas from the
    /// drag's start cell). The drag rides on top of the committed offset; the
    /// release commits it. Block moves are not logged (his ruling
    /// 2026-07-27: no justification for the lines, so none are written).
    /// </summary>
    private void SeriesRoll_BlockMoveRequested(object? sender, BlockMoveRequestedEventArgs e)
    {
        if (!EnsureBlockBaseline()) return;

        ApplyBlockMove(_blockCommittedDeltaColumns + e.DeltaColumns,
                       _blockCommittedDeltaSemitones + e.DeltaSemitones,
                       out int appliedColumns, out int appliedSemitones);

        if (e.IsFinal)
        {
            _blockCommittedDeltaColumns = appliedColumns;
            _blockCommittedDeltaSemitones = appliedSemitones;
        }
    }

    /// <summary>
    /// Moves the locked block to the given total offset from the baseline,
    /// rebuilds the series per ruling D27, moves the lock marks with the
    /// block, and bakes the result into the authored series. The block
    /// stops only at the roll's edges — it MAY leave the active range (his
    /// answer 2026-07-27): the range shading does not follow it, and the
    /// range keeps binding every other note. A block move ends any
    /// single-note edit (the selection clears).
    /// </summary>
    private void ApplyBlockMove(int totalColumns, int totalSemitones,
        out int appliedColumns, out int appliedSemitones)
    {
        var baseline = _blockBaselinePitches!;
        var locked = _blockBaselineLocked!;

        int minColumn = locked[0], maxColumn = locked[^1];
        appliedColumns = Math.Max(-minColumn,
            Math.Min(TwoOctavePianoRollControl.OrderColumnCount - 1 - maxColumn, totalColumns));

        int minPitch = locked.Min(c => baseline[c]);
        int maxPitch = locked.Max(c => baseline[c]);
        int lowestRollPitch = TwoOctavePianoRollControl.LowestMidiPitch;
        int highestRollPitch = TwoOctavePianoRollControl.LowestMidiPitch
            + TwoOctavePianoRollControl.PitchRowCount - 1;
        appliedSemitones = Math.Max(lowestRollPitch - minPitch,
            Math.Min(highestRollPitch - maxPitch, totalSemitones));

        var pitches = ComputeBlockMovedSeries(appliedColumns, appliedSemitones);

        // The lock marks travel with the block.
        SeriesRoll.SetColumnLockState(SeriesRoll.LockedColumns.ToArray(), locked: false);
        int columnShift = appliedColumns;
        SeriesRoll.SetColumnLockState(locked.Select(c => c + columnShift).ToArray(), locked: true);

        SeriesRoll.ClearSelection();
        _stepBaseline = null;

        ShowDisplayedSeries(pitches);
        _authoredPitches = (int[])pitches.Clone();
        _blockRangeShift = 0;
    }

    /// <summary>
    /// Rebuilds the series from the block baseline at the given offset,
    /// per ruling D27:
    /// — the locked notes shift together by the column offset and transpose
    ///   together by the semitone offset;
    /// — the outside notes keep their order and re-flow through the columns
    ///   the block does not occupy;
    /// — each outside note whose pitch class the block has taken moves to a
    ///   pitch class the block vacated (walking back by the transposition
    ///   step until a free pitch class appears — the chain form of his
    ///   single-note swap rule), staying in its own octave, folded into the
    ///   active range. Recomputing from the baseline every time is what makes
    ///   displaced notes swap back when the block moves onward.
    /// </summary>
    private int[] ComputeBlockMovedSeries(int deltaColumns, int deltaSemitones)
    {
        var baseline = _blockBaselinePitches!;
        var locked = _blockBaselineLocked!;
        var lockedSet = new HashSet<int>(locked);
        var pitches = new int[baseline.Length];

        int stepPc = ((deltaSemitones % 12) + 12) % 12;
        var blockPcs = new HashSet<int>(locked.Select(c => baseline[c] % 12));
        var targetPcs = new HashSet<int>(locked.Select(c => (baseline[c] + stepPc) % 12));

        var newLockedSet = new HashSet<int>(locked.Select(c => c + deltaColumns));
        foreach (int c in locked)
            pitches[c + deltaColumns] = baseline[c] + deltaSemitones;

        var freeColumns = Enumerable.Range(0, baseline.Length)
            .Where(c => !newLockedSet.Contains(c)).ToArray();
        var outsideColumns = Enumerable.Range(0, baseline.Length)
            .Where(c => !lockedSet.Contains(c)).ToArray();

        for (int i = 0; i < outsideColumns.Length; i++)
        {
            int pitch = baseline[outsideColumns[i]];
            int pc = pitch % 12;
            if (stepPc != 0 && targetPcs.Contains(pc) && !blockPcs.Contains(pc))
            {
                int vacated = pc;
                do { vacated = ((vacated - stepPc) + 12) % 12; }
                while (targetPcs.Contains(vacated));

                int keepOctave = (pitch - TwoOctavePianoRollControl.LowestMidiPitch) / 12;
                pitch = FoldIntoActiveRange(
                    TwoOctavePianoRollControl.LowestMidiPitch + vacated + 12 * keepOctave);
            }
            pitches[freeColumns[i]] = pitch;
        }

        return pitches;
    }

    /// <summary>
    /// Commits a series the user's own action produced: it becomes both the
    /// displayed and the authored row — the same bake the block move performs
    /// at its tail, plus clearing the block baseline (a block DRAG keeps its
    /// baseline alive between moves, so <see cref="ApplyBlockMove"/> does its
    /// own bake and is left alone). Any note edit in progress ends, and the
    /// Range slider's whole-octave block shift is dropped into the authored
    /// pitches.
    /// </summary>
    private void BakeUserEditedSeries(int[] pitches)
    {
        SeriesRoll.ClearSelection();
        _stepBaseline = null;
        ShowDisplayedSeries(pitches);
        _authoredPitches = (int[])pitches.Clone();
        _blockRangeShift = 0;
        InvalidateBlockBaseline();
    }

    /// <summary>
    /// Folds a pitch into the two-octave roll, octave by octave, keeping its
    /// pitch class. Used by the inversion, whose mirror can throw a note off
    /// the top or bottom of the roll. Note this folds into the ROLL, not into
    /// the active Range: per his D27 amendment the locked group may stand in
    /// the dimmed rows outside the Range limit, and only the Range slider
    /// itself pulls it back in.
    /// </summary>
    private static int FoldIntoRoll(int pitch)
    {
        int low = TwoOctavePianoRollControl.LowestMidiPitch;
        int high = low + TwoOctavePianoRollControl.PitchRowCount - 1;
        while (pitch < low) pitch += 12;
        while (pitch > high) pitch -= 12;
        return pitch;
    }

    /// <summary>
    /// The ⇅ button (his order 2026-08-01, ruling D81, coined D74): invert the locked
    /// group around its central tone.
    ///
    /// The central tone is read in PITCH HEIGHT — the group's median pitch —
    /// not in order position. MY READING, taken on his "run it" when I put the
    /// two readings to him (LOOSE_ENDS carries it for his audition): the
    /// vertical-arrow button is the pitch-axis operation, as the horizontal
    /// pair is the order-axis one, so its axis is measured in the same
    /// dimension it works in. With an odd count the median note is a real tone
    /// of the group and holds still while the rest mirror around it; with an
    /// even count the axis is the midpoint between the two middle tones, which
    /// then exchange places. The mirror is p → twiceAxis − p, and twiceAxis is
    /// always a whole number (twice the median, or the two middle pitches
    /// added), so every result lands on a whole semitone.
    ///
    /// A mirrored note can fall off the roll — reflection keeps the group's
    /// span but not its position — and is folded back in by octave, which
    /// keeps its pitch class.
    ///
    /// Inversion CHANGES pitch classes, so unlocked notes must yield. The rule
    /// is his D27 chain rule carried over rather than a new invention: an
    /// unlocked note whose pitch class the inverted group has taken moves by
    /// the SAME inversion, staying in its own octave and folded into the
    /// active range; every other unlocked note keeps its pitch class. That can
    /// never collide — the displaced notes land exactly on the classes the
    /// inversion vacated — so the row still holds each of the 12 pitch classes
    /// exactly once.
    /// </summary>
    private void Invert_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (_seriesPitches == null) return;

        var locked = SeriesRoll.LockedColumns.OrderBy(c => c).ToArray();
        if (locked.Length == 0)
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                "Invert: no notes are locked.");
            return;
        }
        if (locked.Length == 1)
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                "Invert: the locked group is a single note - it is its own central tone.");
            return;
        }

        var byHeight = locked.Select(c => _seriesPitches[c]).OrderBy(p => p).ToArray();
        int twiceAxis = byHeight[(byHeight.Length - 1) / 2] + byHeight[byHeight.Length / 2];

        var pitches = ComputeInvertedSeries(locked, twiceAxis);
        BakeUserEditedSeries(pitches);

        string axis = byHeight.Length % 2 == 1
            ? $"around {NoteName(twiceAxis / 2)}"
            : $"around the midpoint between {NoteName(byHeight[byHeight.Length / 2 - 1])}"
              + $" and {NoteName(byHeight[byHeight.Length / 2])}";
        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Inverted the locked group ({locked.Length} notes at positions "
            + string.Join(" ", locked.Select(c => c + 1))
            + $") {axis}.");
    }

    /// <summary>
    /// Builds the series the inversion produces. The locked notes mirror about
    /// <paramref name="twiceAxis"/> (p → twiceAxis − p) and fold back into the
    /// roll if the mirror threw them off it; each unlocked note whose pitch
    /// class the mirrored group now holds moves by the same mirror, keeping
    /// its own octave, folded into the active range; every other note is left
    /// untouched. Order positions do not move — inversion is a pitch
    /// operation — so the locks stay where they are.
    /// </summary>
    private int[] ComputeInvertedSeries(int[] locked, int twiceAxis)
    {
        var source = _seriesPitches!;
        var pitches = (int[])source.Clone();
        var lockedSet = new HashSet<int>(locked);

        int MirrorPitchClass(int pc) => (((twiceAxis - pc) % 12) + 12) % 12;

        var beforePcs = new HashSet<int>(locked.Select(c => source[c] % 12));
        var afterPcs = new HashSet<int>(beforePcs.Select(MirrorPitchClass));

        foreach (int c in locked)
            pitches[c] = FoldIntoRoll(twiceAxis - source[c]);

        for (int c = 0; c < source.Length; c++)
        {
            if (lockedSet.Contains(c)) continue;

            int pitch = source[c];
            int pc = pitch % 12;
            if (!afterPcs.Contains(pc) || beforePcs.Contains(pc)) continue;

            int keepOctave = (pitch - TwoOctavePianoRollControl.LowestMidiPitch) / 12;
            pitches[c] = FoldIntoActiveRange(
                TwoOctavePianoRollControl.LowestMidiPitch
                + MirrorPitchClass(pc) + 12 * keepOctave);
        }

        return pitches;
    }

    /// <summary>
    /// The ⇄ button (his order 2026-08-01, ruling D81, coined D74): retrograde the locked
    /// group. The blue notes' pitches reverse among the order positions the
    /// group stands on — the first locked note takes the last one's pitch, the
    /// last takes the first's — while the positions themselves, the locks, and
    /// every unlocked note stay exactly where they are. Locked positions need
    /// not be adjacent: the reversal runs over the group's own members in
    /// order, skipping whatever stands between them. The operation only
    /// permutes pitches already present, so the row still holds each of the 12
    /// pitch classes exactly once and no outside note is displaced.
    /// </summary>
    private void Retrograde_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (_seriesPitches == null) return;

        var locked = SeriesRoll.LockedColumns.OrderBy(c => c).ToArray();
        if (locked.Length == 0)
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                "Retrograde: no notes are locked.");
            return;
        }
        if (locked.Length == 1)
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                "Retrograde: the locked group is a single note - nothing to reverse.");
            return;
        }

        var pitches = (int[])_seriesPitches.Clone();
        for (int i = 0; i < locked.Length; i++)
            pitches[locked[i]] = _seriesPitches[locked[locked.Length - 1 - i]];

        BakeUserEditedSeries(pitches);

        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"Retrograded the locked group ({locked.Length} notes at positions "
            + string.Join(" ", locked.Select(c => c + 1)) + ").");
    }

    /// <summary>
    /// Closing raises at most one box, and which one depends on what stands
    /// unsaved.
    ///
    /// An EDIT SESSION holding changes: a three-way box — save the edits, close
    /// and discard them, or keep editing (the D117 amendment). It comes first,
    /// and once it has been answered it stands for the whole close, so the
    /// trials box below does not follow it.
    ///
    /// Otherwise, trials still in the Trials list: a warning box offers the
    /// chance to rethink (his ruling 2026-07-27, D38) — the trials vanish with
    /// the window, and only rows saved as tone row assets survive. Cancel keeps
    /// the window open; the deliberate affirmative closes and discards.
    /// </summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        // Leaving an edit session by any route other than its own Save STOPS
        // AND OFFERS THE CHANCE TO SAVE (his order 2026-08-08, the D117
        // amendment): "it should stop and offer a chance to save." Before this
        // the edit was discarded silently. The offer is raised only when the
        // roll actually differs from the row that was loaded, so closing an
        // untouched edit asks nothing.
        bool editSessionAnswered = false;
        if (!_closingAfterEditSave && EditSessionHasUnsavedChanges())
        {
            string editedName = _editingSavedRowName ?? string.Empty;
            int choice = MessageBoxLite.ShowChoices(
                $"The row '{editedName}' has been edited here and the edits are not "
                + "saved. Closing the studio discards them.",
                "Save the edits before closing?", this,
                new[] { $"Save the edits", "Close and discard the edits" },
                cancelButtonText: "Keep editing",
                mode: MessageBoxLiteMode.DeletionWarning);

            if (choice == 0)
            {
                // A refused save (empty Name box, or the name-in-use box
                // cancelled) has already said why; the studio stays open so it
                // can be answered, rather than closing over the edits.
                if (!TrySaveEditedRow())
                {
                    e.Cancel = true;
                    return;
                }
                _closingAfterEditSave = true;
            }
            else if (choice == 1)
            {
                _editingSavedRowName = null;
                _editingSavedRowPitches = null;
                _editingSavedRowMarkers = null;
                editSessionAnswered = true;
                TraceLogger.LogInspectorEvent("TwelveToneRow",
                    $"Studio closed; the edits to '{editedName}' were discarded.");
            }
            else
            {
                e.Cancel = true;
                TraceLogger.LogInspectorEvent("TwelveToneRow",
                    $"Close cancelled; still editing '{editedName}'.");
                return;
            }
        }

        // The edit session's own Save closes the window straight after writing
        // the edited row (D117), so there is nothing unsaved to warn about —
        // the warning at that moment said the opposite of the truth. The same
        // holds once the offer above has been answered: one box per close.
        if (!_closingAfterEditSave && !editSessionAnswered && TrialsListBox.Items.Count > 0)
        {
            int count = TrialsListBox.Items.Count;
            string what = count == 1 ? "1 trial" : $"{count} trials";
            bool discard = MessageBoxLite.ShowConfirmOverride(
                $"The Trial Rows list still holds {what} never saved as a tone " +
                "row. Closing the studio discards them.",
                "Close and discard the trials?", this,
                overrideButtonText: "Discard",
                mode: MessageBoxLiteMode.DeletionWarning);
            if (!discard)
            {
                e.Cancel = true;
                return;
            }
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                $"Studio closed; {what} discarded from the Trials list.");
        }
        base.OnClosing(e);
    }

    private void ForwardPlayStop_Click(object sender, System.Windows.RoutedEventArgs e)
        => HandlePlayStopButton(+1);

    private void ReversePlayStop_Click(object sender, System.Windows.RoutedEventArgs e)
        => HandlePlayStopButton(-1);

    /// <summary>
    /// A play/stop BUTTON press (his spec 2026-07-29, D49 + amendment).
    /// While the playback loop runs, the press stops it. Otherwise it
    /// ALWAYS REWINDS: the loop starts at the direction's beginning — the
    /// first note forward, the last note backward — and the direction is
    /// stored for the space bar.
    /// </summary>
    private void HandlePlayStopButton(int direction)
    {
        if (_buttonPlayDirection != 0)
        {
            StopPlayback();
            TraceLogger.LogInspectorEvent("TwelveToneRow", "Playback stopped.");
            return;
        }

        // The click already flipped the toggle's visual state; put both
        // toggles back to the truth before any early exit.
        SyncPlayStopButtons(0);
        StartLoopPlayback(direction, DirectionStartIndex(direction));
    }

    /// <summary>
    /// A space-bar press (his amendment 2026-07-29): while the loop runs it
    /// stops ON the playing note; pressed again it BEGINS ON that note, in
    /// the stored direction. The stop remembered the note, so the resume
    /// picks it back up; a fresh studio (nothing stopped yet) starts at the
    /// direction's beginning like a button.
    /// </summary>
    private void HandleSpacePress()
    {
        if (_buttonPlayDirection != 0)
        {
            StopPlayback();
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                $"Playback stopped on note {_playheadIndex + 1}.");
            return;
        }

        int start = _seriesPitches != null
            ? Math.Clamp(_playheadIndex, 0, _seriesPitches.Length - 1)
            : 0;
        StartLoopPlayback(_storedPlayDirection, start);
    }

    /// <summary>
    /// Starts the playback loop: all notes off first (his amendment
    /// 2026-07-29 — starting is preceded by one), the first pass from
    /// <paramref name="startIndex"/>, every later pass the whole row. The
    /// direction is stored as the one the space bar plays.
    /// </summary>
    private void StartLoopPlayback(int direction, int startIndex)
    {
        if (_seriesPitches == null) return;
        if (_playback == null)
        {
            TraceLogger.LogInspectorEvent("TwelveToneRow",
                "Playback unavailable: no soundfont player was supplied to this window.");
            return;
        }

        StopPlayback();
        _playback.AllNotesOff();   // starting is preceded by an all-notes-off
        _storedPlayDirection = direction;
        _buttonPlayDirection = direction;
        SyncPlayStopButtons(direction);

        var cts = new CancellationTokenSource();
        _playbackCts = cts;
        _ = RunLoopPlaybackAsync(direction, startIndex, cts);
        TraceLogger.LogInspectorEvent("TwelveToneRow",
            (direction > 0 ? "Playback started, forward" : "Playback started, backward")
            + (startIndex != DirectionStartIndex(direction) ? $", from note {startIndex + 1}." : "."));
    }

    /// <summary>The direction's beginning: the first note forward, the last backward.</summary>
    private int DirectionStartIndex(int direction)
        => direction > 0 ? 0 : (_seriesPitches?.Length ?? 12) - 1;

    /// <summary>
    /// Shift+Space (his spec 2026-07-29, D49): reverses the play direction.
    /// While the loop runs it turns the loop around ON the current note;
    /// otherwise it flips the stored direction the next play will use.
    /// </summary>
    private void ReversePlayDirection()
    {
        if (_buttonPlayDirection != 0)
        {
            int here = _seriesPitches != null
                ? Math.Clamp(_playheadIndex, 0, _seriesPitches.Length - 1)
                : 0;
            StartLoopPlayback(-_buttonPlayDirection, here);
            return;
        }

        _storedPlayDirection = -_storedPlayDirection;
        TraceLogger.LogInspectorEvent("TwelveToneRow",
            _storedPlayDirection > 0
                ? "Play direction is now forward."
                : "Play direction is now backward.");
    }

    /// <summary>
    /// Shows which direction button playback is running in on the two
    /// toggles (0 = none; the stopped toggle shows its triangle, the
    /// running one shows the stop square).
    /// </summary>
    private void SyncPlayStopButtons(int direction)
    {
        if (ForwardPlayStopButton != null) ForwardPlayStopButton.IsChecked = direction > 0;
        if (ReversePlayStopButton != null) ReversePlayStopButton.IsChecked = direction < 0;
    }

    /// <summary>
    /// The playback loop (his spec 2026-07-29, D49 + amendment): the first
    /// pass plays from <paramref name="firstStartIndex"/> to the
    /// direction's end as ONE scheduled track — the notes ring into each
    /// other instead of the player stopping between them — highlighting
    /// each note as it sounds; then the row rests for the restart delay
    /// and EVERY LATER PASS plays the whole row from the direction's
    /// beginning, looping until a play/stop press, the space bar, a new
    /// trial, or the window's close stops it. During the rest the playback
    /// position stands on the next pass's first note, so a stop there
    /// resumes at the row's start.
    /// </summary>
    private async System.Threading.Tasks.Task RunLoopPlaybackAsync(
        int direction, int firstStartIndex, CancellationTokenSource cts)
    {
        var series = _seriesPitches;
        if (series == null || series.Length == 0) return;

        int startIndex = Math.Clamp(firstStartIndex, 0, series.Length - 1);

        // TEMPORARY (2026-08-02, ISS-129) — the octave report at playback start.
        TraceLogger.LogInspectorEvent("TwelveToneRow",
            $"play {(direction > 0 ? "forward" : "reverse")} — {ActiveRangeReadout()} — "
            + PositionReadout(series));

        try
        {
            while (!cts.IsCancellationRequested)
            {
                // EVERY PASS READS THE ROW AS IT NOW STANDS (his report
                // 2026-08-07: "I can manipulate the notes in the row, but the
                // pitches played don't change"). The row was read ONCE, before
                // this loop, and every edit REPLACES _seriesPitches with a new
                // array (ShowDisplayedSeries assigns, it does not write into
                // the old one) — so a loop begun before an edit went on
                // replaying the array it captured, for as long as it ran. The
                // edit reached the roll and the staff and never the ear.
                // Re-reading here is what makes the looping audition an
                // audition: drag a note and the next pass sounds it.
                series = _seriesPitches;
                if (series == null || series.Length == 0) return;
                startIndex = Math.Clamp(startIndex, 0, series.Length - 1);

                int count = direction > 0 ? series.Length - startIndex : startIndex + 1;
                var pitches = new int[count];
                for (int k = 0; k < count; k++)
                    pitches[k] = series[startIndex + k * direction];

                int passStart = startIndex;
                SetPlayheadIndex(passStart);
                await _playback!.PlayPitchSequenceAsync(
                    pitches,
                    NoteDuration,
                    channel: 0,
                    velocity: 80,
                    cancellationToken: cts.Token,
                    onNoteStart: k => SetPlayheadIndex(passStart + k * direction),
                    stopWhenDone: false);

                if (cts.IsCancellationRequested) break;

                // The restart delay between passes; the highlight goes out
                // while the row rests, and the position moves to the next
                // pass's first note.
                HidePlayingHighlight();
                startIndex = DirectionStartIndex(direction);
                MovePlaybackPosition(startIndex);
                await System.Threading.Tasks.Task.Delay(LoopRestartDelay, cts.Token);
            }
        }
        catch (OperationCanceledException)
        {
            // A stop press, the space bar, a new trial, or the window's
            // close — StopPlayback already put the buttons and highlight right.
        }
    }

    /// <summary>
    /// Cancels the running playback loop and silences the player — every
    /// stop is FOLLOWED by an all-notes-off (his amendment 2026-07-29).
    /// Both play/stop toggles return to their triangles (borders out) and
    /// the sounding-note highlight goes out. The playback position keeps
    /// the stopped note, so a Space press resumes there, and the stored
    /// play direction keeps its value.
    /// </summary>
    private void StopPlayback()
    {
        _playbackCts?.Cancel();
        _playbackCts = null;
        _playback?.Stop();
        _playback?.AllNotesOff();   // stopping is followed by an all-notes-off
        _buttonPlayDirection = 0;
        SyncPlayStopButtons(0);
        HidePlayingHighlight();
    }

    /// <summary>
    /// Moves the playback position and highlights its note on the roll —
    /// used only while that note is actually sounding.
    /// </summary>
    private void SetPlayheadIndex(int index)
    {
        _playheadIndex = index;
        SeriesRoll.PlayheadOrderIndex = index;
    }

    /// <summary>
    /// Moves the playback position without any highlight — the roll marks
    /// a note only while it sounds.
    /// </summary>
    private void MovePlaybackPosition(int index) => _playheadIndex = index;

    /// <summary>Removes the sounding-note highlight; the position keeps its value.</summary>
    private void HidePlayingHighlight() => SeriesRoll.PlayheadOrderIndex = -1;

    protected override void OnHelpRequested()
    {
        MessageBoxLite.Show(
            "12 Tone Row Studio.\n\n" +
            "The window holds three tabs. ROW is the row-building surface " +
            "described below — everything the studio does lives there. " +
            "RHYTHM CELLS and RHYTHM CYCLES are empty surfaces: nothing is " +
            "built behind either yet.\n\n" +
            "The window builds a 12-tone row and saves it as a tone row asset " +
            "under Musica Semina > Rows. The saved rows are studied on " +
            "the main window's Motivic Row Studio tab, beside Sketch and " +
            "Piano Roll, which reads them back from the assets.\n\n" +
            "The compressed grid is a two-octave piano roll: 24 pitch rows from " +
            "C4 (bottom) to B5 (top), 12 columns, one per order position of the " +
            "series. The lane above it names each position's pitch; the notes " +
            "themselves are plain gray rectangles. Between the pitch-name lane " +
            "and the note grid is the marker lane. It holds POINT markers: " +
            "a point marker names one order position and carries the text ID " +
            "you enter when it is created. Click empty lane space to create " +
            "one on that position, and the name entry unrolls from under the " +
            "marker lane. It does not cover the notes: the roll's pitch rows " +
            "squeeze down into the height left below it while the entry is " +
            "open, and roll back out when it closes. The name begins with a " +
            "required prefix the entry draws uneditable inside the name box " +
            "— the position and a colon — and the typed name after it is " +
            "REQUIRED, since several markers may stand on one position. A " +
            "typed name must be ENTERED with a carriage return before the " +
            "accept button acts (the carriage return itself submits " +
            "nothing). The accept button below creates the marker, which " +
            "draws as a teal triangle on its position. The red X button " +
            "beside it — or Escape — cancels: nothing is created. " +
            "No marker shows its name in the lane — double-click a marker " +
            "to see or change it, and its triangle turns magenta when it is " +
            "selected. Where several markers stand on one spot, each " +
            "further click steps the selection to the next one there, " +
            "round and round, so every one can be reached. DOUBLE-CLICK " +
            "loads the marker on top into the name entry, holding its " +
            "current name; accepting renames it where it stands. With the " +
            "entry open on a stacked spot, the numbered button at the " +
            "entry's left — reading, say, 2 of 4 — steps through the markers " +
            "standing there, loading each in turn. Hovering a spot where " +
            "more than one stands drops a list of their names, " +
            "topmost first: move the pointer down into the list and click " +
            "a name, and that marker loads into the entry directly. The " +
            "wastebasket in the middle of the entry's button lane deletes " +
            "the loaded marker after a warning box asks first — it is the " +
            "only place a marker is deleted.\n\n" +
            "SPAN MARKERS ARE NOT MADE HERE. A span marker names a run of " +
            "order positions rather than one, and this studio marked them " +
            "until 2026-08-12, when they were taken out of it. Nothing in " +
            "this window draws, selects, renames or deletes a span now. A " +
            "saved row that already carries spans keeps them: load it with " +
            "Edit Row, change its notes and its point markers, save it, and " +
            "its spans are written back exactly as they were. They are " +
            "written out in notation on the main window's Motivic Row Studio " +
            "tab, on the lower of its two staves.\n\n" +
            "Markers name positions, not notes — they stay put " +
            "through generation, edits, and block moves — and the reset " +
            "button clears them with everything else. A marker is part of " +
            "the row data: the markers standing on the row when you accept " +
            "it into the Trial Rows list are kept in that trial, and they are " +
            "saved with the row when the trial becomes a tone row asset. They " +
            "are stored as order positions, so they do not depend on the " +
            "placeholder note lengths the saved row carries.\n\n" +
            "The treble staff across the top shows the same series in standard " +
            "notation: one stemless notehead per note, drawn directly over its " +
            "column in the roll, sharps for the black-key pitches.\n\n" +
            "The Trial Rows list at the right collects accepted rows: the " +
            "accept-data button (the arrow entering an open rectangle) adds the " +
            "melody now in the roll as a new numbered entry showing its note " +
            "names in order. Entries can be highlighted several at a time: a " +
            "click selects one, Ctrl+click adds or removes one, Shift+click " +
            "selects the run between. The small red X at the right end of the " +
            "Trial Rows label line deletes the highlighted entries after a " +
            "warning box asks first; the remaining entries renumber. A SAVED " +
            "trial leaves the list of its own accord — it has been written to " +
            "the assets and there is nothing left to keep — and the rest " +
            "renumber; when the save empties the list, the studio closes. " +
            "Closing the studio with trials still in the list raises a warning " +
            "box offering the chance to rethink — those trials were never " +
            "saved and go with the window.\n\n" +
            "Under the list, the Name box and the Save button at its right " +
            "save the highlighted Trial Rows entries as tone row assets, " +
            "under Musica Semina > Rows: with a composition loaded they " +
            "go into that composition's local assets (the Assets panel's " +
            "Composition pane); with none they go into the system assets. " +
            "Saving is all the button does — the main window's Motivic Tone " +
            "Row tab reads the saved rows from the assets itself. One " +
            "entry highlighted: it is saved under the entered name; when that " +
            "name is already in use, a choice box asks — overwrite the existing " +
            "melody, save under the name with a numeric suffix added, or save " +
            "with the name's numeric suffix incremented — each button showing " +
            "the exact resulting name. Several entries highlighted: they are " +
            "accepted en masse — the first (in list order) takes the entered " +
            "name with _0 appended, the rest count on (_1, _2, ...); when any " +
            "of those names is already in use, one red warning box asks before " +
            "overwriting. Whatever was saved then LEAVES the Trial Rows list " +
            "and the Name box clears: if entries remain the studio stays open " +
            "for them, and if the list is now empty the studio closes.\n\n" +
            "AN EDIT SESSION works differently. When the studio was opened by " +
            "the Motivic Row Studio tab's Edit Row button, that row's own name is " +
            "already in the Name box, and the Save button then acts on the row " +
            "AS THE ROLL STANDS — the Trial Rows list is not used and nothing " +
            "need be highlighted in it. Under the row's own name it overwrites " +
            "that row without asking, since overwriting is what editing it " +
            "means; type a different name over it and it saves a new row " +
            "instead, leaving the original alone. Either way the studio then " +
            "closes and the Motivic Row Studio tab comes up showing the saved " +
            "row, and no closing warning is raised — any trials collected " +
            "along the way go with the window. Leaving an edit session ANY " +
            "OTHER WAY — the corner X, Escape — stops and asks: save the " +
            "edits, close and discard them, or keep editing. It asks only " +
            "when the roll actually differs from the row that was loaded, so " +
            "closing an untouched edit asks nothing.\n\n" +
            "The reset button (the circling arrow, the FIRST button of the " +
            "generator lane) is a complete reset of the studio for a fresh " +
            "start — the series, selections, locks, the Range and Prefer " +
            "settings, the Trial Rows list, and the Name box all clear — " +
            "after a warning box asks first.\n\n" +
            "The generator button (the square button with the dice icon under the " +
            "roll) puts up a trial series: a random ordering of the 12 pitch " +
            "classes, each note placed at random within the allowed range. Each " +
            "trial's seed is logged to the Inspector.\n\n" +
            "Locking notes — click a note to select it, Ctrl+click to select " +
            "several one by one, or drag a box from empty space to select every " +
            "note the box touches (each selected note keeps the magenta " +
            "outline). The lock button (the padlock beside the generator button) " +
            "locks the selected notes: they fill plain blue (the magenta " +
            "selection clears), and the generator holds them fixed, re-filling " +
            "only the remaining positions, so the result is still a full " +
            "12-tone series. A locked note cannot be changed by any edit to " +
            "the other notes: an arrow step skips past the pitch classes the " +
            "locked notes hold and lands on the next free pitch, and a " +
            "dragged note cannot drop onto them; only you can move the " +
            "locked group, chronologically and in pitch, with the arrow keys " +
            "or by dragging it. Locks survive each generation, so you can " +
            "press the generator again to try another fill against the same " +
            "constants. While a group is locked, pressing the lock button " +
            "unlocks it.\n\n" +
            "Moving the locked block — the blue notes move as one block, both " +
            "ways: the Up/Down arrow keys move the block one semitone per " +
            "press, the Left/Right arrow keys move it one order position per " +
            "press, or grab any blue note and drag it — the whole block " +
            "follows the pointer in both directions. Moving left/right, the " +
            "outside notes keep their order and re-flow around the block (a " +
            "note pushed off the block's front edge reappears at its back " +
            "edge); the block stops at the roll's first and last columns. " +
            "Moving up/down, each outside note whose pitch class the block " +
            "takes moves to a pitch class the block vacated, staying in its " +
            "own octave, and swaps back when the block moves onward — the " +
            "series always contains each pitch class exactly once. The " +
            "block may be moved outside the Range limit, into the dimmed " +
            "rows, stopping only at the roll's top and bottom; the dimming " +
            "does not follow it, and the limit keeps binding every other " +
            "note. When exactly one unlocked note is selected, Up/Down " +
            "still move that single note.\n\n" +
            "Playback audition — the two play/stop buttons at the right end of " +
            "the generator lane carry small triangles: the right-pointing one " +
            "plays the series forward, the left-pointing one backward. Each " +
            "pass plays as one continuous track, then the row rests one " +
            "second and plays again, looping until stopped — press either " +
            "play/stop button, or the space bar, to stop it. A play/stop " +
            "button always rewinds: its run starts at the direction's " +
            "beginning — the first note going forward, the last going " +
            "backward. Every stop is followed by an all-notes-off, and " +
            "every start is preceded by one. The playing button's border is " +
            "lit only while the loop runs, and while a note sounds its " +
            "rectangle fills teal.\n\n" +
            "The space bar works through the buttons' path with one " +
            "difference: it stops ON the playing note, and pressed again it " +
            "begins ON that note — the first pass finishes the row from " +
            "there, later passes play the whole row. The play direction is " +
            "stored whenever a direction is selected, and plain Space plays " +
            "the stored direction. Shift+Space reverses the direction — a " +
            "running loop turns around on the current note, a stopped one " +
            "flips what the next play will use.\n\n" +
            "Editing — with a single note selected (magenta outline), the Up/Down " +
            "arrow keys move it one semitone per press, or grab the note and drag " +
            "it up and down within its column. The note already holding the pitch " +
            "class you land on swaps out — it takes the selected note's original " +
            "pitch class — and swaps back the moment you move onward, so the " +
            "series always contains each pitch class exactly once.\n\n" +
            "Range — limits the pitch range one semitone off the top and bottom " +
            "per step, from the full two octaves down to one octave centered on " +
            "the C5 line. Unlocked notes outside the limit flip octave to come " +
            "inside, each on its own; moving this slider brings a locked " +
            "group inside as one block — it transposes by whole octaves, " +
            "keeping its shape, rather than folding note by note. Only this " +
            "slider does that: a block you moved into the dimmed rows stays " +
            "there until you touch Range again. The excluded rows are " +
            "dimmed; relaxing the slider restores what it moved.\n\n" +
            "Prefer — the drop list beside the Range slider, naming the " +
            "interval the generator prefers between consecutive notes of a " +
            "trial row. The entries: ∅ (no preference — the opening " +
            "state, generating freely), -1/3, 1/3, +1/3, 1/4, t.t., 1/5, " +
            "-1/6, 1/6, +1/6, -1/7, 1/7, +1/7. A leading - means the minor " +
            "size, a leading + the major, and the bare number either size; " +
            "1/4 and 1/5 are the perfect fourth and fifth, and t.t. the " +
            "tritone. With an interval chosen, each next note is drawn " +
            "from the remaining pitch classes that can stand it above or " +
            "below the note before (locked notes included), and placed at " +
            "an octave that realizes it; where none of the remaining pitch " +
            "classes can, that one step falls back to the free draw. The " +
            "slider after the list sets the DEGREE of preference: at full, " +
            "every step takes the interval when it is available; lower, " +
            "each available step takes it with matching likelihood; at 0 " +
            "the preference never binds. While ∅ is chosen the slider is " +
            "frozen at 0 — choosing an interval frees it, standing at 0 " +
            "until raised.\n\n" +
            "The marker lane's left end, over the keyboard column, carries " +
            "a small white triangle: hovering that spot shows the reminder " +
            "of how a point marker is placed.\n\n" +
            "The ⇅ button beside the padlock inverts the locked group around " +
            "its central tone: the blue notes mirror in pitch about the " +
            "middle one by height. With an odd number of them that middle " +
            "tone is one of the group and holds still while the rest turn " +
            "over around it; with an even number the axis falls between the " +
            "two middle tones, which exchange places. A mirrored note that " +
            "would fall off the roll folds back in by octave, keeping its " +
            "pitch class. Inverting changes pitch classes, so an unlocked " +
            "note whose class the mirrored group takes moves by the same " +
            "mirror, staying in its own octave — the same yielding a locked " +
            "block already causes when you transpose it — while every other " +
            "unlocked note keeps its class. Pressing it a second time turns " +
            "the group back.\n\n" +
            "The ⇄ button beside it retrogrades the locked group: " +
            "the blue notes' pitches reverse among the order positions the " +
            "group stands on — the first locked note takes the last one's " +
            "pitch, the last takes the first's. The positions themselves, " +
            "the locks and every unlocked note stay where they are, and the " +
            "row still holds each pitch class exactly once. The locked " +
            "positions need not be adjacent: the reversal runs over the " +
            "group's own members in order, skipping whatever stands between " +
            "them.",
            "12 Tone Row Studio", this);
    }
}
