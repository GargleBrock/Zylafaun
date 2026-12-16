using System.Collections.Immutable;
using System.Windows;
using System.Windows.Media;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// DialogLite editor for sheaf nodes whose source is a <see cref="WordNode"/>.
/// Primary data representation: annotated pitch list showing generated scale degrees
/// with note names and accent weights.
/// Also exposes MelodicSegmentKind, TextureState, the realization vector, and HasMoraVoci.
/// </summary>
public partial class WordEditorDialog : DialogLiteWindow
{
    private DeepStructureNode _node;
    private WordNode _sourceNode;
    private int _effectiveMode;

    /// <summary>
    /// The post-closure DISPLAY copy of the word's realized schematic currently shown
    /// in the pitch list. Sourced from <see cref="WordNode.RealizedSchematic"/> (the
    /// schematic the piano-roll surface was actually emitted from), falling back to
    /// <see cref="WordNode.LastSchematic"/> only for a word never realized on the
    /// surface — see PopulateFromSourceNode (ISS-066). READ-ONLY: the editor never
    /// generates a local preview (Plan A); the only way to change a word's realization
    /// is to Re-roll it through the studio pipeline. Null when the word has no
    /// realization yet.
    /// </summary>
    private ChantSchematic? _lastSchematic;
    private int? _highlightEntryIndex;
    private bool _isBlanked;

    /// <summary>
    /// Distinct durations (chronons) of the breath/cadence rests this word owns on
    /// the realized surface, stamped with its id at emission time (ISS-075). The
    /// rest is NOT part of the schematic, so the editor reads it from the surface
    /// and appends it after the pitch list. Refreshed by
    /// <see cref="RefreshTrailingRests"/> whenever the displayed word changes.
    /// </summary>
    private IReadOnlyList<ulong> _trailingRests = System.Array.Empty<ulong>();

    /// <summary>
    /// The <see cref="WordNode"/> currently being edited.  Updated by
    /// <see cref="LoadWord"/> when the editor is retargeted to a different word
    /// without being recreated.
    /// </summary>
    public WordNode CurrentWord => _sourceNode;

    /// <summary>
    /// Raised after the dialog commits edits back to <see cref="CurrentWord"/>
    /// (Save click). Listened to by the hybrid Word-Edit propagation layer to
    /// either refresh the surface in place or flag the word as stale.
    ///
    /// <para>The event fires AFTER <c>WordNode.LastSchematic</c> and the
    /// metadata properties have been updated, so subscribers can read the
    /// new schematic directly.  No event-args payload is provided; subscribers
    /// resolve the word via the sender (this dialog) and its
    /// <see cref="CurrentWord"/>.</para>
    /// </summary>
    public event System.EventHandler? WordEdited;

    /// <summary>
    /// Raised when the user explicitly clicks Regenerate.  Distinguished from
    /// <see cref="WordEdited"/> because regeneration must always run the full
    /// chant-studio re-emission pipeline (no in-place shortcut), while a
    /// routine save may be safe to update in place.
    /// </summary>
    public event System.EventHandler? RegenerateRequested;

    /// <summary>Note names for the Guidonian gamut, indexed by finalis MIDI and degree.</summary>
    private static readonly string[] ProtusNotes = ["D", "E", "F", "G", "A", "B\u266D", "C"];
    private static readonly string[] DeuterusNotes = ["E", "F", "G", "A", "B", "C", "D"];
    private static readonly string[] TritusNotes = ["F", "G", "A", "B", "C", "D", "E"];
    private static readonly string[] TetrardusNotes = ["G", "A", "B\u266D", "C", "D", "E", "F"];

    /// <summary>Single-instance: it carries a corner minus button and parks in the lane.</summary>
    protected override bool IsSingleInstance => true;

    public WordEditorDialog(DeepStructureNode node, WordNode sourceNode)
    {
        _node = node;
        _sourceNode = sourceNode;
        _effectiveMode = ResolveMode(sourceNode, node);

        InitializeComponent();

        MelodicSegmentCombo.ItemsSource = Enum.GetValues<MelodicSegmentKind>();
        TextureComboHelper.Populate(TextureStateCombo);

        PopulateFromSourceNode();
    }

    /// <summary>
    /// Retargets this open editor at a different <see cref="WordNode"/> without
    /// closing/recreating the window.  Called by the host control whenever the
    /// active word selection changes — by click, programmatic selection, or any
    /// other selection path — so the editor always reflects the current word.
    /// </summary>
    public void LoadWord(DeepStructureNode node, WordNode sourceNode)
        => LoadWord(node, sourceNode, highlightEntryIndex: null);

    /// <summary>
    /// Retargets this open editor and optionally highlights the generated pitch
    /// entry that corresponds to a selected piano-roll surface event.
    /// </summary>
    public void LoadWord(DeepStructureNode node, WordNode sourceNode, int? highlightEntryIndex)
    {
        bool sameWord = ReferenceEquals(_node, node) && ReferenceEquals(_sourceNode, sourceNode);
        // When the editor is in the blanked state (data cleared by a manual
        // cursor move), bypass the same-word short-circuit so the dialog
        // re-populates even if the incoming word and highlight match what was
        // displayed before blanking.
        if (sameWord && _highlightEntryIndex == highlightEntryIndex && !_isBlanked)
            return;

        if (!sameWord)
        {
            _node = node;
            _sourceNode = sourceNode;
            _effectiveMode = ResolveMode(sourceNode, node);
        }

        _highlightEntryIndex = highlightEntryIndex;
        _isBlanked = false;

        PopulateFromSourceNode();
    }

    /// <summary>
    /// Blanks the editor's visible content (pitch list, header label, status
    /// label, mode label, mixer dimmed) while keeping the dialog window open.
    /// Wired to the piano roll's manual-cursor-move events so the editor stops
    /// displaying stale data the moment the user starts navigating. The editor
    /// remains in this blank state until <see cref="LoadWord"/> is invoked
    /// — typically by the user clicking a note in the piano roll, or by
    /// playback retargeting on a new note-on.
    /// </summary>
    public void ClearAllData()
    {
        _isBlanked = true;
        _lastSchematic = null;
        _trailingRests = System.Array.Empty<ulong>();
        _highlightEntryIndex = null;
        if (PitchListControl != null)
            PitchListControl.ItemsSource = null;
        if (PitchStatusLabel != null)
            PitchStatusLabel.Text = string.Empty;
        if (HeaderLabel != null)
            HeaderLabel.Text = "Word: (none)";
        if (RoleLabel != null)
            RoleLabel.Text = "Role: (none)";
        if (ModeInfoLabel != null)
            ModeInfoLabel.Text = string.Empty;
        if (DurationLabel != null)
            DurationLabel.Text = string.Empty;
        if (OriginBadge != null)
            OriginBadge.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// Highlights a single entry in the already-loaded word without retargeting
    /// the editor.  Used when piano-roll selection moves among notes belonging
    /// to the same source word.
    /// </summary>
    public void HighlightEntry(int? entryIndex)
    {
        if (_highlightEntryIndex == entryIndex)
            return;

        _highlightEntryIndex = entryIndex;
        if (_lastSchematic is { } schematic)
            DisplaySchematic(schematic);
    }

    /// <summary>
    /// Repaints the editor from the current source node even when the editor is
    /// already targeted at that same word.  Piano-roll back-propagation mutates
    /// WordNode.LastSchematic in place from outside this dialog, so the normal
    /// same-word retargeting short-circuit is intentionally bypassed here.
    /// </summary>
    public void RefreshFromSource(int? highlightEntryIndex)
    {
        _highlightEntryIndex = highlightEntryIndex;
        PopulateFromSourceNode();
    }

    private void PopulateFromSourceNode()
    {
        HeaderLabel.Text = $"Word: {_sourceNode.Label}";
        RoleLabel.Text = $"Role: {_node.Role ?? "(none)"}";

        MelodicSegmentCombo.SelectedItem = _sourceNode.MelodicSegment;
        TextureComboHelper.Select(TextureStateCombo, _sourceNode.TextureState);

        // Realization (D375): one slider, Stochastic to Centonization; an unset word
        // shows the middle (D375 first amendment).
        RealizationSlider.LoadFrom(_sourceNode);

        MoraVociCheck.IsChecked = _sourceNode.HasMoraVoci;
        LockCheck.IsChecked = _sourceNode.IsLocked;
        DurationLabel.Text = _sourceNode.Duration.ToString("F2");

        var contract = ModalContract.Get(_effectiveMode);
        ModeInfoLabel.Text = $"Mode {_effectiveMode} \u2014 {contract.Name}";

        // Plan A: the pitch list is a pure READOUT of the word's realized schematic \u2014
        // the editor never fabricates a local preview (an isolated preview could not
        // match the production surface, which is what made the list and the roll
        // disagree). The realization is owned by the studio pipeline and changes only
        // via Re-roll.
        // ISS-066: read the schematic the piano-roll surface was ACTUALLY emitted from
        // (WordNode.RealizedSchematic), NOT the mutable LastSchematic the eager draft
        // rebuild re-projects without re-emitting the surface. RealizedSchematic is
        // frozen against draft drift, so the pitch list and highlight cannot diverge
        // from what plays. Fall back to LastSchematic only when the word has never been
        // realized on the surface (a brand-new word before any emission).
        var sourceSchematic = _sourceNode.RealizedSchematic ?? _sourceNode.LastSchematic;
        if (sourceSchematic is { } cached)
        {
            // ── ISS-066 diagnostic probe (temporary) — writes to startup-log.txt ──
            Zylafaun.Diagnostics.StartupLogger.Log(
                $"[WORDSYNC] WordEditor.open word.Id={_sourceNode.Id:N} label='{_sourceNode.Label}' " +
                $"source={(_sourceNode.RealizedSchematic is not null ? "Realized" : "LastSchematic")} " +
                $"schematicId={cached.SchematicId:N} lastId={(_sourceNode.LastSchematic?.SchematicId.ToString("N") ?? "(null)")} " +
                $"degCount={cached.Degrees.Length} degs=[{string.Join(",", cached.Degrees.Take(12))}]");

            // Display the REALIZED (post-closure-policy) schematic — the exact
            // degree list the piano-roll surface and every ProgenitorLink.EntryIndex
            // were built over (ISS-066). The cached schematic stores PRE-closure
            // degrees, so for cadence/final words the editor would otherwise list a
            // different count/tail than the roll and the playback/seek highlight
            // (post-closure index) would land an eighth or so off.
            var realized = NormalizeForDisplay(cached);
            _lastSchematic = realized;
            RefreshTrailingRests();
            DisplaySchematic(realized);
        }
        else
        {
            _lastSchematic = null;
            _trailingRests = System.Array.Empty<ulong>();
            PitchListControl.ItemsSource = null;
            // A statement of state, not an instruction: what Re-gen does is on
            // the Re-gen button's own tooltip.
            PitchStatusLabel.Text = "No realization yet.";
            if (OriginBadge != null)
                OriginBadge.Visibility = Visibility.Collapsed;
        }

        UpdateRegenerateButtonVisibility();
    }


    /// <summary>
    /// Returns a display copy of <paramref name="schematic"/> whose
    /// <see cref="ChantSchematic.Degrees"/>, <see cref="ChantSchematic.NoteFlags"/>
    /// and <see cref="ChantSchematic.AccentWeights"/> are the REALIZED, post-closure
    /// arrays the piano-roll surface was emitted from — mirroring
    /// <see cref="SchematicProcessor.ApplyClosurePolicy"/> and its cadence-flag
    /// migration (ISS-066). A no-op (returns the input unchanged) when the closure
    /// policy does not change the degree count, so non-cadence words are unaffected.
    /// Interim alignment: the durable fix is to single-source the realized degrees
    /// at schematic creation so every consumer shares one index space.
    /// </summary>
    private static ChantSchematic NormalizeForDisplay(ChantSchematic schematic)
    {
        var realized = SchematicProcessor.ApplyClosurePolicy(schematic.ClosurePolicy, schematic.Degrees);
        if (realized.Length == schematic.Degrees.Length)
            return schematic;

        const ChantNoteFlags cadenceMask =
            ChantNoteFlags.CadenceFinal | ChantNoteFlags.CadenceConfinal | ChantNoteFlags.CadenceInternal;

        var srcFlags = schematic.NoteFlags;
        ImmutableArray<ChantNoteFlags> flags = srcFlags;
        if (!srcFlags.IsDefaultOrEmpty && realized.Length > 0)
        {
            var b = ImmutableArray.CreateBuilder<ChantNoteFlags>(realized.Length);
            for (int i = 0; i < realized.Length; i++)
                b.Add(i < srcFlags.Length ? srcFlags[i] : ChantNoteFlags.None);

            // Migrate the cadence flag onto the new last note (the bridge descends to,
            // or the trim lands on, the true finalis) — exactly as SchematicProcessor.
            int origLast = srcFlags.Length - 1;
            ChantNoteFlags migrated = origLast >= 0 ? srcFlags[origLast] & cadenceMask : ChantNoteFlags.None;
            if (migrated != ChantNoteFlags.None)
            {
                if (origLast < realized.Length)
                    b[origLast] &= ~cadenceMask;
                b[realized.Length - 1] |= migrated;
            }
            flags = b.ToImmutable();
        }

        var srcAcc = schematic.AccentWeights;
        ImmutableArray<double> accents = srcAcc;
        if (!srcAcc.IsDefaultOrEmpty && srcAcc.Length != realized.Length && realized.Length > 0)
        {
            var ab = ImmutableArray.CreateBuilder<double>(realized.Length);
            for (int i = 0; i < realized.Length; i++)
                ab.Add(i < srcAcc.Length ? srcAcc[i] : srcAcc[^1]);
            accents = ab.ToImmutable();
        }

        return schematic with { Degrees = realized, NoteFlags = flags, AccentWeights = accents };
    }

    /// <summary>
    /// Reads this word's breath/cadence rests off the realized piano-roll surface
    /// (by ProgenitorLink.SourceWordId — ISS-075) so the pitch list can show the
    /// silence that belongs to the word. The surface lives on the active
    /// <see cref="MainWindow"/>; mirrors the lookup pattern used by the note lane's
    /// stale-word check. No surface / no owned rest → an empty list (no rest rows).
    /// </summary>
    private void RefreshTrailingRests()
    {
        _trailingRests = System.Array.Empty<ulong>();

        var main = Application.Current?.Windows
            .OfType<Zylafaun.Views.MainWindow>()
            .FirstOrDefault(w => w.IsActive)
            ?? Application.Current?.MainWindow as Zylafaun.Views.MainWindow;

        if (main != null)
            _trailingRests = main.GetWordSurfaceRestDurations(_sourceNode.Id.ToString("N"));
    }

    /// <summary>
    /// Builds a pitch-list box representing a breath/cadence rest the word owns,
    /// shown after its pitches: a sky-blue bar over the rest's length in beats,
    /// labelled "rest". Sky blue — deliberately NOT the finalis gold — so the rest
    /// never reads as a pitch. EntryIndex -1 keeps it out of the pitch-entry
    /// highlight space.
    /// </summary>
    private static PitchDisplayItem BuildRestDisplayItem(ulong chronons)
    {
        double beats = chronons / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        string beatsText = beats.ToString("0.##");
        return new PitchDisplayItem(
            EntryIndex: -1,
            NoteName: "rest",
            NoteBase: "▬",                                   // ▬ — the rest bar
            OctaveSuffix: "",
            DegreeText: beatsText,
            NoteColor: new SolidColorBrush(Color.FromRgb(0x87, 0xCE, 0xEB)),    // sky blue
            AccentBrush: new SolidColorBrush(Color.FromRgb(0x40, 0x40, 0x40)),
            FlagAnnotation: "rest",
            Tooltip: $"Breath rest — {beatsText} beat(s) ({chronons} chronons)",
            BackgroundBrush: new SolidColorBrush(Color.FromRgb(0x2D, 0x2D, 0x30)),
            BorderBrush: new SolidColorBrush(Color.FromRgb(0x2E, 0x4C, 0x5A)),  // dim sky blue
            BorderThickness: new Thickness(1));
    }

    private void DisplaySchematic(ChantSchematic schematic)
    {
        var noteNames = GetNoteNames(_effectiveMode);
        var items = new List<PitchDisplayItem>(schematic.Degrees.Length);

        // Pre-compute neume context for every note: "Type N of M"
        var neumeContexts = new string?[schematic.Degrees.Length];
        if (!schematic.NoteFlags.IsDefaultOrEmpty)
        {
            // Collect neume start indices
            var neumeStarts = new List<int>();
            for (int j = 0; j < schematic.NoteFlags.Length; j++)
            {
                if ((schematic.NoteFlags[j] & ChantNoteFlags.StartOfNeume) != 0)
                    neumeStarts.Add(j);
            }

            // If no StartOfNeume flags, treat the entire sequence as one neume
            if (neumeStarts.Count == 0)
                neumeStarts.Add(0);

            // For each neume, classify and assign context to all its notes
            for (int k = 0; k < neumeStarts.Count; k++)
            {
                int start = neumeStarts[k];
                int end = (k + 1 < neumeStarts.Count) ? neumeStarts[k + 1] : schematic.Degrees.Length;
                var neumeType = ClassifyNeumeFromDegrees(schematic.Degrees, schematic.NoteFlags, start);
                int neumeLength = end - start;
                string typeName = neumeType.ToString();

                for (int n = start; n < end; n++)
                {
                    int posInNeume = n - start + 1;
                    neumeContexts[n] = $"{typeName} {posInNeume} of {neumeLength}";
                }
            }
        }

        for (int i = 0; i < schematic.Degrees.Length; i++)
        {
            int degree = schematic.Degrees[i];
            double accent = schematic.AccentWeights.IsDefaultOrEmpty
                ? 1.0
                : schematic.AccentWeights[i];

            ChantNoteFlags noteFlags = schematic.NoteFlags.IsDefaultOrEmpty
                ? ChantNoteFlags.None
                : schematic.NoteFlags[i];

            var (noteBase, octaveSuffix) = DegreeToNoteNameParts(degree, noteNames);
            string noteName = noteBase + octaveSuffix;
            string degreeText = degree >= 0 ? $"+{degree}" : $"{degree}";

            // Color by structural role: finalis=gold, tenor=cyan, others=white
            var contract = ModalContract.Get(_effectiveMode);
            Brush noteColor = Brushes.White;
            int normalizedDegree = ((degree % 7) + 7) % 7;
            if (normalizedDegree == 0)
                noteColor = new SolidColorBrush(Color.FromRgb(0xFF, 0xD7, 0x00)); // gold — finalis
            else if (normalizedDegree == contract.TenorDegree % 7)
                noteColor = new SolidColorBrush(Color.FromRgb(0x00, 0xBC, 0xD4)); // cyan — tenor

            // Accent bar: interpolate from dim gray to teal
            byte r = (byte)(0x40 + (int)(accent * (0x00 - 0x40)));
            byte g = (byte)(0x40 + (int)(accent * (0x80 - 0x40)));
            byte b = (byte)(0x40 + (int)(accent * (0x80 - 0x40)));
            Brush accentBrush = new SolidColorBrush(Color.FromRgb(r, g, b));

            // Build per-note flag glyphs and enriched tooltip
            string boundaryGlyph = BuildBoundaryGlyph(noteFlags);
            string cadenceGlyph = BuildCadenceGlyph(noteFlags);
            string neumeGlyph = BuildNeumeGlyph(noteFlags);
            string contourGlyph = BuildContourGlyph(noteFlags);

            // Combine all flag glyphs into a single annotation line
            string flagAnnotation = string.Join(" ",
                new[] { boundaryGlyph, cadenceGlyph, neumeGlyph, contourGlyph }
                    .Where(s => !string.IsNullOrEmpty(s)));

            // Enriched tooltip with flag details
            string tooltip = BuildEnrichedTooltip(degree, accent, noteFlags, neumeContexts[i]);

            bool isHighlighted = _highlightEntryIndex == i;
            items.Add(new PitchDisplayItem(
                EntryIndex: i,
                NoteName: noteName,
                NoteBase: noteBase,
                OctaveSuffix: octaveSuffix,
                DegreeText: degreeText,
                NoteColor: noteColor,
                AccentBrush: accentBrush,
                FlagAnnotation: flagAnnotation,
                Tooltip: tooltip,
                BackgroundBrush: isHighlighted
                    ? new SolidColorBrush(Color.FromRgb(0x4A, 0x42, 0x00))
                    : new SolidColorBrush(Color.FromRgb(0x2D, 0x2D, 0x30)),
                BorderBrush: isHighlighted
                    ? Brushes.Yellow
                    : new SolidColorBrush(Color.FromRgb(0x3F, 0x3F, 0x46)),
                BorderThickness: isHighlighted ? new Thickness(2) : new Thickness(1)));
        }

        // ISS-075: a word's breath/cadence rest lives on the realized surface, not
        // in the schematic. Append one box per distinct trailing rest so the editor
        // shows the silence belonging to this word, after its pitches.
        foreach (var restChronons in _trailingRests)
            items.Add(BuildRestDisplayItem(restChronons));

        PitchListControl.ItemsSource = items;

        UpdateOriginBadge(schematic.Provenance);

        string pathway = schematic.CentoReference != null ? "Cento" : "Stochastic";
        string durationInfo = schematic.EstimatedChronons > 0
            ? $" \u2014 {schematic.EstimatedChronons} chronons ({schematic.EstimatedChronons / 64.0:F1} beats)"
            : "";
        string restInfo = _trailingRests.Count > 0
            ? $" + {_trailingRests.Count} rest{(_trailingRests.Count == 1 ? "" : "s")}"
            : "";
        PitchStatusLabel.Text = $"{schematic.Degrees.Length} notes{restInfo} \u2014 {pathway} \u2014 {schematic.SegmentKind.GetDisplayName()}{durationInfo}";
    }

    /// <summary>
    /// Paints the word-origin badge (Generated / Repeat / Contrafactum / User)
    /// from the displayed schematic's <see cref="ChantSchematic.Provenance"/>.
    /// The badge sits between the "Annotated Pitch List" header and the Re-gen
    /// button; each state has a distinct chip color so the origin is legible at
    /// a glance — User reuses the amber edit/stale theme, Repeat the tenor cyan,
    /// Contrafactum a violet, Generated a neutral gray.
    /// </summary>
    private void UpdateOriginBadge(WordProvenance provenance)
    {
        if (OriginBadge is null || OriginLabel is null)
            return;

        // (text, foreground, background)
        var (text, fg, bg) = provenance switch
        {
            WordProvenance.User =>
                ("User", Color.FromRgb(0xFF, 0xE0, 0xB0), Color.FromRgb(0x5A, 0x4A, 0x00)),
            WordProvenance.Repeat =>
                ("Repeat", Color.FromRgb(0x00, 0xBC, 0xD4), Color.FromRgb(0x06, 0x38, 0x4A)),
            WordProvenance.Contrafactum =>
                ("Contrafactum", Color.FromRgb(0xC7, 0x92, 0xEA), Color.FromRgb(0x3A, 0x2A, 0x4A)),
            _ =>
                ("Generated", Color.FromRgb(0xB0, 0xB0, 0xB0), Color.FromRgb(0x2D, 0x2D, 0x30)),
        };

        OriginLabel.Text = text;
        OriginLabel.Foreground = new SolidColorBrush(fg);
        OriginBadge.Background = new SolidColorBrush(bg);
        OriginBadge.Visibility = Visibility.Visible;
    }

    /// <summary>Boundary glyph: phrase §, word ‖, syllable |, neume ·</summary>
    private static string BuildBoundaryGlyph(ChantNoteFlags flags)
    {
        if ((flags & ChantNoteFlags.StartOfPhrase) != 0) return "\u00A7"; // §
        if ((flags & ChantNoteFlags.StartOfWord) != 0) return "\u2016";  // ‖
        if ((flags & ChantNoteFlags.StartOfSyllable) != 0) return "|";   // |
        if ((flags & ChantNoteFlags.StartOfNeume) != 0) return "\u00B7"; // ·
        return "";
    }

    /// <summary>Cadence glyph: final \u25C6, confinal \u25C7, internal \u25CB</summary>
    private static string BuildCadenceGlyph(ChantNoteFlags flags)
    {
        if ((flags & ChantNoteFlags.CadenceFinal) != 0) return "\u25C6";    // ◆
        if ((flags & ChantNoteFlags.CadenceConfinal) != 0) return "\u25C7"; // ◇
        if ((flags & ChantNoteFlags.CadenceInternal) != 0) return "\u25CB"; // ○
        return "";
    }

    /// <summary>Neume/performance glyph: liquescent ~, quilisma \u223C, oriscus \u25E0</summary>
    private static string BuildNeumeGlyph(ChantNoteFlags flags)
    {
        if ((flags & ChantNoteFlags.Quilisma) != 0) return "\u223C";   // ∼
        if ((flags & ChantNoteFlags.Oriscus) != 0) return "\u25E0";    // ◠
        if ((flags & ChantNoteFlags.Liquescent) != 0) return "~";      // ~
        return "";
    }

    /// <summary>
    /// Classifies the neume starting at <paramref name="startIndex"/> by examining
    /// the degree contour up to the next StartOfNeume or end of sequence.
    /// Mirrors <c>ChantCorpusHydrator.ClassifyNeume</c> but operates on degrees.
    /// </summary>
    private static ChantNeumeType ClassifyNeumeFromDegrees(
        ImmutableArray<int> degrees, ImmutableArray<ChantNoteFlags> flags, int startIndex)
    {
        int end = startIndex + 1;
        while (end < degrees.Length)
        {
            if ((flags[end] & ChantNoteFlags.StartOfNeume) != 0) break;
            end++;
        }

        int count = end - startIndex;
        if (count == 1) return ChantNeumeType.Punctum;

        if (count == 2)
        {
            int d0 = degrees[startIndex], d1 = degrees[startIndex + 1];
            if (d1 > d0) return ChantNeumeType.Podatus;
            if (d1 < d0) return ChantNeumeType.Clivis;
            return ChantNeumeType.Distropha;
        }

        if (count == 3)
        {
            int d0 = degrees[startIndex], d1 = degrees[startIndex + 1], d2 = degrees[startIndex + 2];
            bool up1 = d1 > d0, down1 = d1 < d0;
            bool up2 = d2 > d1, down2 = d2 < d1;

            if (d0 == d1 && d1 == d2) return ChantNeumeType.Tristropha;
            if (up1 && down2) return ChantNeumeType.Torculus;
            if (down1 && up2) return ChantNeumeType.Porrectus;
            if (up1 && up2) return ChantNeumeType.Scandicus;
            if (down1 && down2) return ChantNeumeType.Climacus;
            if (d0 == d1 && down2) return ChantNeumeType.Pressus;
            if (d0 == d1 && up2) return ChantNeumeType.Salicus;

            return ChantNeumeType.Compound;
        }

        return ChantNeumeType.Compound;
    }

    /// <summary>Contour glyph: peak \u25B2, valley \u25BC</summary>
    private static string BuildContourGlyph(ChantNoteFlags flags)
    {
        var parts = new List<string>(2);
        if ((flags & ChantNoteFlags.MelodyPeak) != 0) parts.Add("\u25B2");   // ▲
        if ((flags & ChantNoteFlags.MelodyValley) != 0) parts.Add("\u25BC"); // ▼
        return string.Join("", parts);
    }

    /// <summary>Builds a multi-line tooltip with degree, accent, and all active flags.</summary>
    private static string BuildEnrichedTooltip(int degree, double accent, ChantNoteFlags flags, string? neumeContext = null)
    {
        var lines = new List<string>
        {
            $"Degree {degree}, Accent {accent:P0}"
        };

        // Neume context (always shown when available)
        if (neumeContext != null)
            lines.Add("Neume: " + neumeContext);

        // Structural boundaries (only when actual boundary flags are set)
        var boundaries = new List<string>();
        if ((flags & ChantNoteFlags.StartOfPhrase) != 0) boundaries.Add("Phrase start");
        if ((flags & ChantNoteFlags.StartOfWord) != 0) boundaries.Add("Word start");
        if ((flags & ChantNoteFlags.StartOfSyllable) != 0) boundaries.Add("Syllable start");
        if ((flags & ChantNoteFlags.StartOfNeume) != 0) boundaries.Add("Neume start");
        if (boundaries.Count > 0)
            lines.Add("Boundaries: " + string.Join(", ", boundaries));

        // Accentuation
        var accents = new List<string>();
        if ((flags & ChantNoteFlags.AccentPhrase) != 0) accents.Add("Phrase");
        if ((flags & ChantNoteFlags.AccentWord) != 0) accents.Add("Word");
        if ((flags & ChantNoteFlags.AccentMelodic) != 0) accents.Add("Melodic");
        if (accents.Count > 0)
            lines.Add("Accent: " + string.Join(", ", accents));

        // Cadence
        if ((flags & ChantNoteFlags.CadenceFinal) != 0) lines.Add("Cadence: Final");
        else if ((flags & ChantNoteFlags.CadenceConfinal) != 0) lines.Add("Cadence: Confinal");
        else if ((flags & ChantNoteFlags.CadenceInternal) != 0) lines.Add("Cadence: Internal");

        // Neume/performance
        var neume = new List<string>();
        if ((flags & ChantNoteFlags.Liquescent) != 0) neume.Add("Liquescent");
        if ((flags & ChantNoteFlags.Quilisma) != 0) neume.Add("Quilisma");
        if ((flags & ChantNoteFlags.Oriscus) != 0) neume.Add("Oriscus");
        if (neume.Count > 0)
            lines.Add("Neume: " + string.Join(", ", neume));

        // Contour
        var contour = new List<string>();
        if ((flags & ChantNoteFlags.MelodyPeak) != 0) contour.Add("Peak");
        if ((flags & ChantNoteFlags.MelodyValley) != 0) contour.Add("Valley");
        if (contour.Count > 0)
            lines.Add("Contour: " + string.Join(", ", contour));

        return string.Join("\n", lines);
    }

    private static string DegreeToNoteName(int degree, string[] noteNames)
    {
        int octaveOffset = Math.DivRem(degree, 7, out int remainder);
        if (remainder < 0)
        {
            remainder += 7;
            octaveOffset--;
        }

        string baseName = noteNames[remainder];

        if (octaveOffset == 0)
            return baseName;
        if (octaveOffset > 0)
            return baseName + new string('\u2032', octaveOffset); // prime marks for octave up
        return baseName + new string('\u002C', -octaveOffset); // commas for octave down
    }

    /// <summary>
    /// Splits a degree into a base note name and an octave suffix (primes or commas).
    /// </summary>
    private static (string baseName, string octaveSuffix) DegreeToNoteNameParts(int degree, string[] noteNames)
    {
        int octaveOffset = Math.DivRem(degree, 7, out int remainder);
        if (remainder < 0)
        {
            remainder += 7;
            octaveOffset--;
        }

        string baseName = noteNames[remainder];

        if (octaveOffset == 0)
            return (baseName, "");
        if (octaveOffset > 0)
            return (baseName, new string('\u2032', octaveOffset));
        return (baseName, new string('\u002C', -octaveOffset));
    }

    private static string[] GetNoteNames(int mode) => mode switch
    {
        1 or 2 => ProtusNotes,
        3 or 4 => DeuterusNotes,
        5 or 6 => TritusNotes,
        7 or 8 => TetrardusNotes,
        _ => ProtusNotes
    };

    /// <summary>
    /// Resolves the effective mode for this word by walking up from the WordNode
    /// through the deep structure ancestors to find the nearest explicit Mode.
    /// Falls back to mode 1 if none found.
    /// </summary>
    private static int ResolveMode(WordNode wordNode, DeepStructureNode dsNode)
    {
        // Word-level override
        if (wordNode.Mode is int wordMode)
            return wordMode;

        // Walk up the deep structure tree to find the nearest ancestor with a source ChantUnitNode
        var current = dsNode.Parent;
        while (current != null)
        {
            if (current.SourceNode is ChantUnitNode unitNode && unitNode.Mode is int unitMode)
                return unitMode;
            if (current.SourceNode is ChantTimelineNode tn && tn.Mode is int tnMode)
                return tnMode;
            current = current.Parent;
        }

        return 1;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ApplyEditsToSourceNode();
        UpdateRegenerateButtonVisibility();
        WordEdited?.Invoke(this, System.EventArgs.Empty);
        // Stale state may have been cleared (in-place refresh) or set
        // (structural change) by the propagation layer; refresh the badge
        // to mirror whatever the layer just decided.
        UpdateRegenerateButtonVisibility();
    }

    private void Regenerate_Click(object sender, RoutedEventArgs e)
    {
        // Commit current control values first so any pending metadata edits
        // are part of the regeneration request.
        ApplyEditsToSourceNode();
        RegenerateRequested?.Invoke(this, System.EventArgs.Empty);
        UpdateRegenerateButtonVisibility();
    }

    /// <summary>
    /// Mirrors <see cref="WordNode.IsSurfaceStale"/> onto the Regenerate button
    /// so the user sees a single visible cue when the studio surface no longer
    /// reflects this word's cached schematic.
    /// </summary>
    private void UpdateRegenerateButtonVisibility()
    {
        if (RegenerateButton is null) return;
        RegenerateButton.Visibility = _sourceNode.IsSurfaceStale
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    /// <summary>
    /// Commits dialog control values back to the underlying <see cref="WordNode"/>.
    /// Used by the Save button (modeless dialog persists without closing) and is
    /// safe to call repeatedly.
    /// </summary>
    private void ApplyEditsToSourceNode()
    {
        if (MelodicSegmentCombo.SelectedItem is MelodicSegmentKind seg)
            _sourceNode.MelodicSegment = seg;

        _sourceNode.TextureState = TextureComboHelper.Read(TextureStateCombo);

        RealizationSlider.WriteTo(_sourceNode);

        _sourceNode.HasMoraVoci = MoraVociCheck.IsChecked == true;
        _sourceNode.IsLocked = LockCheck.IsChecked == true;

        // Plan A: Save commits only the word's PARAMETERS (segment, texture,
        // realization vector, mora voci, lock). It never writes a schematic or seed —
        // the realization is owned by the studio pipeline and only changes via Re-roll.
        // Changing a parameter here makes the surface stale; the user re-emits it (or
        // re-rolls) through the pipeline, which is the only producer of LastSchematic.

        // Sync node display name
        _node.Name = _sourceNode.Label;
    }

    /// <summary>
    /// Display model for a single pitch in the annotated pitch list.
    /// </summary>
    private sealed record PitchDisplayItem(
        int EntryIndex,
        string NoteName,
        string NoteBase,
        string OctaveSuffix,
        string DegreeText,
        Brush NoteColor,
        Brush AccentBrush,
        string FlagAnnotation,
        string Tooltip,
        Brush BackgroundBrush,
        Brush BorderBrush,
        Thickness BorderThickness);
}
