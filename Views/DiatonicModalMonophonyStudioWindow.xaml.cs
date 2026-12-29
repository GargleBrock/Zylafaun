using System.Collections.Immutable;
using System.Linq;
using System.Windows;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views
{
    public partial class DiatonicModalMonophonyStudioWindow : DialogLiteWindow
    {
        private Composition? _composition;
        private readonly SoundfontPlayer? _soundfontPlayer;

        // Singleton: only one Diatonic Modal Monophony Studio may be parked in the
        // vertical parking lane at a time.
        private static DiatonicModalMonophonyStudioWindow? _instance;
        public static DiatonicModalMonophonyStudioWindow? Instance => _instance;

        /// <summary>Single-instance: it carries a corner minus button and parks in the lane.</summary>
        protected override bool IsSingleInstance => true;

        /// <summary>
        /// Returns the live singleton Diatonic Modal Monophony Studio, creating and showing it
        /// (modeless) if necessary. If it already exists, refreshes its composition
        /// reference and activates it. Always safe to call from any caller.
        /// </summary>
        public static DiatonicModalMonophonyStudioWindow ShowOrActivate(
            Window? owner,
            Composition? composition = null,
            SoundfontPlayer? soundfontPlayer = null)
        {
            if (_instance == null)
            {
                _instance = new DiatonicModalMonophonyStudioWindow(composition, soundfontPlayer)
                {
                    Owner = owner
                };
                _instance.Closed += (_, __) => _instance = null;
            }
            else
            {
                _instance.UpdateComposition(composition);
            }

            // If the studio is currently parked in the MinimizedDialogsLane, route through
            // the manager so the lane entry is removed and the dialog is shown/activated
            // in a consistent state. Otherwise fall back to a plain Show/Activate.
            if (MinimizedDialogManager.IsMinimized(_instance))
            {
                MinimizedDialogManager.Restore(_instance);
            }
            else if (!_instance.IsVisible)
            {
                _instance.Show();
            }
            else
            {
                _instance.Activate();
            }

            return _instance;
        }

        // The Test Generation status / audition playback bar was removed from the
        // studio (auditioning happens in the piano roll instead). The seed value
        // it used to surface is still required by generation and recipe rehydration,
        // and is now re-surfaced through ChantResourceStorageControl's Seed /
        // RandomizeSeedCommand dependency properties (set up in the constructor).
        private int _currentSeed = new Random().Next(1, int.MaxValue);

        // Audit 2001 (2026-09-04): true while ApplyRecipe restores a recipe's seed
        // programmatically, so the seed-changed handler can tell a USER seed change
        // (a fresh generation is coming — rehydrated per-recipe parameters must not
        // leak into it) from the recipe restore itself.
        private bool _restoringRecipeSeed;

        // ── Eager "completion = generated measures" draft (ISS-054) ──
        // Whenever the Chant Suite becomes fully built, the studio eagerly runs the
        // full generation→emission→merge pipeline (RunMelodyPipeline draftOnly:true)
        // and stashes the resulting floating bar list here as a live, in-memory
        // MelodyAsset. Save Asset then persists THIS product. This is what makes the
        // Navigator word widths final at completion time instead of "redistributing"
        // when the user saves: the eager build realigns the widths up front, and
        // because generation is deterministic the later Save reproduces them exactly.
        //
        // NOTE on Save: Save deliberately REGENERATES (deterministically, from the
        // live form state) rather than re-registering this exact object. The result is
        // byte-identical to the draft (same seed ⇒ same bars), so the user still sees
        // no width jump, but Save can never persist a draft gone stale behind an
        // emission-affecting input change (time signature / rhythm approach / dynamics)
        // that does not raise StructureChanged. _draftMelodyAsset is kept current after
        // every build purely as the live in-memory product (see CurrentDraftAsset).
        private Models.Resources.Melodies.MelodyAsset? _draftMelodyAsset;
        // True when a structural change has invalidated the draft and a rebuild is owed.
        private bool _draftDirty = true;
        // Coalesces the burst of StructureChanged events (e.g. autocomplete building a
        // whole subtree) into a single dispatcher-deferred rebuild.
        private bool _draftRebuildScheduled;
        // Fingerprint of the build inputs (tree Version + emission-shaping form inputs)
        // the pipeline last built _draftMelodyAsset from — see DraftInputsStamp().
        // A scheduled rebuild that finds the stamp unchanged skips regeneration:
        // the pipeline is seed-deterministic, so it would reproduce the identical draft.
        private string? _draftBuiltStamp;
        // CRITICAL re-entrancy guard: set while a (re)build is mutating the tree so the
        // StructureChanged it raises (word-duration realignment) does NOT schedule yet
        // another rebuild and recurse. Restored in RunMelodyPipeline's finally.
        private bool _rebuildingDraft;
        // C215: an antiphon has just been laid out and has not yet been given the length in the
        // Msrs box. Read by the next run of the pipeline, before anything is made of the layout.
        private bool _antiphonAwaitsItsLength;
        // Stand-in name for a draft built before the user has typed a Configuration
        // Name. The name never affects generated pitches/durations (the seed does),
        // so a placeholder draft has the same widths as the eventual named Save.
        private const string DraftPlaceholderName = "(unsaved draft)";

        /// <summary>
        /// The live, in-memory melody product the studio has eagerly built for the
        /// current fully-built Chant Suite (the "floating list of measures"). Null while
        /// the suite is incomplete. This is the same content a Save would persist.
        /// </summary>
        public Models.Resources.Melodies.MelodyAsset? CurrentDraftAsset => _draftMelodyAsset;

        /// <summary>
        /// Raised after the pipeline successfully registers one or more melody assets.
        /// The <see cref="AssetExplorer"/> subscribes to this to refresh its composition pane.
        /// </summary>
        public event EventHandler? AssetSaved;

        /// <summary>
        /// Raised after the studio's Reset/Clear completes. MainWindow subscribes to
        /// clear the piano-roll workspace content (without closing the studio).
        /// </summary>
        public event EventHandler? ContentReset;

        /// <summary>
        /// Raised when the word editor's Regenerate button is clicked from the timeline.
        /// Carries the word ID (Guid "N" form). MainWindow subscribes and runs the
        /// regeneration pipeline (same path as the Navigator's WordRegenerateRequested).
        /// </summary>
        public event Action<string>? TimelineWordRegenerateRequested;

        /// <summary>
        /// ResourceNameId of the most recently generated/saved chant melody. Used by
        /// MainWindow to decide whether opening a melody for edit in the piano roll
        /// should also wire this studio as the asset's owning generator window
        /// (so clearing the workspace closes the studio).
        /// </summary>
        public string? LastGeneratedAssetId { get; private set; }

        /// <summary>
        /// ResourceNameId of the asset whose recipe is currently loaded into this
        /// studio's tree, regardless of whether that recipe came from a fresh
        /// generation (Save Asset) or from opening an existing asset for edit.
        /// Null when no recipe has been applied.
        /// <para>This differs from <see cref="LastGeneratedAssetId"/> in that the
        /// "last generated" value is set only by the save/export path, whereas this
        /// also tracks recipes hydrated via <see cref="ApplyRecipe(Models.Resources.Melodies.MelodyAsset)"/>.
        /// Used by the asset-deletion bridge so the studio is correctly closed even
        /// when the user opened (rather than saved) the asset being deleted.</para>
        /// </summary>
        private string? _currentRecipeAssetId;
        public string? CurrentRecipeAssetId
        {
            get => _currentRecipeAssetId;
            private set
            {
                if (string.Equals(_currentRecipeAssetId, value, System.StringComparison.Ordinal))
                    return;
                _currentRecipeAssetId = value;
                // The Save button's mode follows the binding (ISS-054): the moment this
                // chant is bound to a persisted originator, the button forks numbered
                // surface variants instead of performing a first Save.
                ResourceStorageControl.IsVariantMode = !string.IsNullOrEmpty(value);
            }
        }

        public ChantFormControl FormControl => ChantFormControl;
        public ChantResourceStorageControl ResourceStorage => ResourceStorageControl;

        /// <summary>
        /// Reveals and selects the timeline node corresponding to a node the user
        /// clicked in the 3D Navigator. Routes through the form control to the
        /// structural timeline, which drills to the node's level if needed. Wired
        /// from <see cref="MainWindow"/> via the navigator's NodeSelected event.
        /// </summary>
        public void RevealTimelineNodeFromNavigator(ChantTimelineNode? node)
        {
            ChantFormControl?.StructuralTimeline?.RevealAndSelectNode(node);
        }
        public ResourceStorageScope ResourceStorageScope => ResourceStorageControl.SelectedScope;
        public Controls.ModeProfileEditorControl ModeProfileEditor => WindowModeProfileEditor;

        public DiatonicModalMonophonyStudioWindow(Composition? composition = null, SoundfontPlayer? soundfontPlayer = null)
        {
            _composition = composition;
            _soundfontPlayer = soundfontPlayer;

            // D479: the crotchet reference last accepted on a rhythm tuning page.
            Services.Settings.ChantTempoSettings.RestoreOnce();

            InitializeComponent();

            // Move the Mode & Mode Framework content grid into the DropdownBar's drawer.
            // It is declared as a sibling in XAML (not inside the bar) because WPF
            // forbids x:Name inside a UserControl instance (MC3093), and this grid
            // is full of names the code-behind reaches. Pinning the window's name
            // scope on the grid keeps its ElementName bindings resolving after the
            // reparent (the bar's own scope would otherwise shadow them).
            NameScope.SetNameScope(ModeFeaturesContent, NameScope.GetNameScope(this));
            ((System.Windows.Controls.Panel)ModeFeaturesContent.Parent).Children.Remove(ModeFeaturesContent);
            ModeFeaturesBar.DrawerContent = ModeFeaturesContent;
            // The bar's "?" help is declared in the XAML (HelpTopic attribute).

            // The Mode/Rhythm lane (mode-tools button, Mode, Rhythm, time signature)
            // belongs to ChantFormControl but is shown in this bar's top lane (his
            // order 2026-08-23): detach it from the Form drawer and host it here.
            ModeRhythmLaneHost.Child = ChantFormControl.DetachModeRhythmLane();

            // This bar alone opens rolled OPEN with the studio (his order 2026-08-23,
            // a named exception to D7(b)); the Form and Extrema bars open rolled up.
            ModeFeaturesBar.IsOpen = true;

            // Height is now driven by AutoFitContentHeight="True" on the
            // window so the dialog grows/shrinks to fit its content. Top is
            // reapplied in Loaded so the dialog sits with a 10-pixel margin
            // below the work area's top edge regardless of measured height
            // (WindowStartupLocation="CenterOwner" otherwise overrides Top
            // during the initial show).
            const double VerticalMargin = 10.0;
            Loaded += (_, _) =>
            {
                var wa = SystemParameters.WorkArea;
                Top = wa.Top + VerticalMargin;

                // With no composition loaded there is no Local (composition-specific)
                // target, so default the save scope to System (global). Done here, in
                // Loaded, so the Asset Storage radio buttons are realized and re-sync.
                ApplyDefaultStorageScopeForComposition();
            };

            DialogTitle = "Diatonic Modal Monophony Studio";

            // Pass Composition to the structural timeline for deep structure projection
            ChantFormControl.Composition = _composition;

            // Seed the structural timeline with the studio's current seed value.
            // The audition/status bar that used to broadcast SeedChanged is gone,
            // so this is a one-shot sync at construction.
            var timelineVm = ChantFormControl.StructuralTimeline?.TimelineViewModel;
            if (timelineVm != null)
            {
                timelineVm.Seed = _currentSeed;
                timelineVm.AntiphonDrawn += (_, _) => _antiphonAwaitsItsLength = true;
            }

            // D229: the Walker tab edits the suite root's walker parameter record.
            WindowModeProfileEditor.SetWalkerTarget(timelineVm?.ChantSuiteRoot);

            // Re-surface the RNG seed on the resource storage control. The XAML
            // bindings target the control's own Seed / RandomizeSeedCommand DPs
            // via RelativeSource AncestorType=UserControl, so the studio window
            // pushes the initial value and listens for user edits to keep
            // _currentSeed and the timeline VM in sync.
            ResourceStorageControl.Seed = _currentSeed;
            ResourceStorageControl.RandomizeSeedCommand = new ViewModels.RelayCommand(_ =>
            {
                int next = new Random().Next(1, int.MaxValue);
                _currentSeed = next;
                ResourceStorageControl.Seed = next;
                if (timelineVm != null) timelineVm.Seed = next;
            });
            var seedDescriptor = System.ComponentModel.DependencyPropertyDescriptor
                .FromProperty(ChantResourceStorageControl.SeedProperty, typeof(ChantResourceStorageControl));
            seedDescriptor?.AddValueChanged(ResourceStorageControl, (_, _) =>
            {
                _currentSeed = ResourceStorageControl.Seed;
                if (timelineVm != null) timelineVm.Seed = _currentSeed;

                // Audit 2001 (2026-09-04): a USER seed change announces a fresh
                // generation, so the repercussion-articulation record rehydrated by
                // a loaded recipe (which a pre-D278 recipe restores with the
                // final-sounding extension at its no-op 0) must stop governing.
                // Reset to the fresh default; ApplyRecipe's own programmatic seed
                // restore is excluded so regenerating a loaded asset still
                // reproduces its stored output byte-identically.
                if (!_restoringRecipeSeed)
                {
                    Services.Generators.GregorianChant.Structure
                        .RepercussionArticulationParameters.Current =
                        Services.Generators.GregorianChant.Structure
                            .RepercussionArticulationParameters.Default;
                }
            });

            // Wire the Asset Storage title to the timeline's CompositionNameId
            ResourceStorageControl.ResourceTitleChanged += (_, _) =>
            {
                ChantFormControl.CompositionNameId = ResourceStorageControl.ResourceTitle;
                RefreshAssetActionAvailability();
            };

            // When the timeline requests NameID focus, delegate to the Asset Storage field
            ChantFormControl.FocusNameIdRequested += (_, _) =>
            {
                ResourceStorageControl.FocusResourceTitle();
            };

            // When the dialog updates the title, sync it back to the Asset Storage field
            ChantFormControl.CompositionNameIdUpdated += (_, _) =>
            {
                ResourceStorageControl.ResourceTitle = ChantFormControl.CompositionNameId;
            };

            // When the studio is reset, clear the Asset Storage ResourceTitle field
            ChantFormControl.StudioReset += (_, _) =>
            {
                ResourceStorageControl.ResourceTitle = string.Empty;
                // A studio reset starts an unbound chant: the next Save is a first Save
                // ("Save Asset"), not a variant (ISS-054).
                CurrentRecipeAssetId = null;
                RefreshAssetActionAvailability();
            };

            ChantFormControl.StructuralTimeline.StructureChanged += (_, _) => RefreshAssetActionAvailability();

            ChantFormControl.StructuralTimeline.WordRegenerateRequested += wordNode =>
                TimelineWordRegenerateRequested?.Invoke(wordNode.Id.ToString("N"));

            // Two-way synchronization between the Form drawer's mode combo and the
            // Mode/Framework tab's mode combo (Basic Properties). The Mode/Framework
            // control is also used stand-alone elsewhere, so the binding is wired
            // here at the studio level rather than inside either control.
            WireModeComboSynchronization();

            // Save Asset: run the full generation → processing → emission → registration pipeline
            ResourceStorageControl.SaveRequested += OnSaveAssetRequested;

            // Export Melody As Asset: same pipeline
            ResourceStorageControl.ExportRequested += OnExportAssetRequested;

            // Reset/Clear: surface a DialogLite three-choice prompt
            // (Save & Clear / Clear without save / Cancel) and route the result.
            ResourceStorageControl.ResetRequested += OnResetRequested;

            // Defense-in-depth backstop for asset deletions that bypass the
            // AssetExplorer's pre-delete prompt (e.g. programmatic Remove calls
            // from migration / cleanup code). The AssetExplorer-mediated path
            // is already covered by MainWindow's MelodyAssetsDeleted bridge; this
            // subscription catches the bypass case so the studio never sits
            // bound to an asset that no longer exists in the registry.
            // See feedback memory for the design rationale (two-layer safety:
            // AssetExplorer gates with a prompt, studio self-subscribes silently).
            MelodyAssetManager.Instance.AssetsChanged += OnMelodyAssetsChanged;

            RefreshAssetActionAvailability();
        }

        /// <summary>
        /// Handler for <see cref="MelodyAssetManager.AssetsChanged"/>. When the
        /// asset currently loaded into this studio (tracked on
        /// <see cref="CurrentRecipeAssetId"/>) is no longer present in the
        /// registry, close the studio so it cannot remain in a phantom-bound
        /// state. No user prompt — the AssetExplorer-mediated path already
        /// prompted upfront, and the programmatic-bypass path has no UI
        /// context in which to prompt sensibly.
        /// </summary>
        private void OnMelodyAssetsChanged(object? sender, EventArgs e)
        {
            var bound = CurrentRecipeAssetId;
            if (string.IsNullOrEmpty(bound)) return;
            if (MelodyAssetManager.Instance.Get(bound) != null) return;

            // The bound asset is gone. Close defensively on the UI thread —
            // AssetsChanged may be raised from any thread.
            Dispatcher.Invoke(() =>
            {
                if (MinimizedDialogManager.IsMinimized(this))
                    MinimizedDialogManager.Restore(this);
                try { Close(); } catch { }
            });
        }

        // Guard to prevent feedback loops when one combo's change pushes into the other.
        private bool _suppressModeSync;

        /// <summary>
        /// Keeps the Form drawer's Mode combo box in sync with the Mode/Framework
        /// (Basic Properties) Mode combo box. Selecting a mode in either updates the
        /// other so the user always sees a single, consistent mode selection in the
        /// Diatonic Modal Monophony Studio.
        /// </summary>
        private void WireModeComboSynchronization()
        {
            ChantFormControl.FormModePresetChanged += (_, _) =>
            {
                if (_suppressModeSync) return;
                if (WindowModeProfileEditor == null) return;
                var formPreset = ChantFormControl.SelectedFormModePreset;
                if (ReferenceEquals(WindowModeProfileEditor.SelectedModePreset, formPreset)) return;
                _suppressModeSync = true;
                try
                {
                    WindowModeProfileEditor.SelectedModePreset = formPreset;
                }
                finally
                {
                    _suppressModeSync = false;
                }
            };

            WindowModeProfileEditor.ModePresetChanged += (_, _) =>
            {
                if (_suppressModeSync) return;
                var editorPreset = WindowModeProfileEditor.SelectedModePreset;
                if (ReferenceEquals(ChantFormControl.SelectedFormModePreset, editorPreset)) return;
                _suppressModeSync = true;
                try
                {
                    ChantFormControl.SelectedFormModePreset = editorPreset;
                }
                finally
                {
                    _suppressModeSync = false;
                }
            };
        }

        private void RefreshAssetActionAvailability()
        {
            bool fullyBuilt = IsChantSuiteFullyBuilt();
            ResourceStorageControl.AreAssetActionsAllowed = fullyBuilt;

            // CRITICAL: ignore our OWN tree mutations. RebuildDraftMelodyAsset →
            // RunMelodyPipeline realigns word durations, which raises StructureChanged
            // and re-enters here; scheduling another rebuild then would recurse.
            if (_rebuildingDraft)
                return;

            // Ignore pure NAVIGATION (ISS-065). Selecting a node in the 3D Navigator reveals
            // it in the timeline, which drills via NavigateToNode → Nodes.Clear/Append →
            // StructureChanged — but no content changed. Re-running the (seed-deterministic)
            // generation pipeline for a view change is pure waste and reads to the user as
            // "the whole tree regenerates on every click." The draft is already current from
            // the last genuine edit, so skip the rebuild while a navigator reveal is drilling.
            if (ChantFormControl?.StructuralTimeline?.IsRevealingFromNavigator == true)
                return;

            // "Anytime the tree is fully built" (user directive): eagerly produce and
            // stash the floating measure list so the Navigator widths are final the
            // moment completion happens — not when the user later saves.
            if (fullyBuilt)
                ScheduleDraftRebuild();
            else
                InvalidateDraft();
        }

        /// <summary>
        /// Marks the live draft stale and schedules a single deferred rebuild. Many
        /// StructureChanged events can fire in a burst (autocomplete building a whole
        /// subtree, a multi-node edit); the dispatcher-deferred, coalesced rebuild runs
        /// the heavy generation pipeline only ONCE, after the burst settles.
        /// </summary>
        private void ScheduleDraftRebuild()
        {
            _draftDirty = true;
            if (_draftRebuildScheduled)
                return;
            _draftRebuildScheduled = true;
            Dispatcher.BeginInvoke(
                new Action(RebuildDraftMelodyAsset),
                System.Windows.Threading.DispatcherPriority.Background);
        }

        /// <summary>
        /// Eagerly produces the floating measure list the moment the suite is fully
        /// built and stores it as the live in-memory <see cref="_draftMelodyAsset"/>.
        /// Runs the SAME deterministic pipeline a real Save runs (draftOnly), so the
        /// widths it realigns are exactly the widths a later Save will persist — no
        /// redistribution is ever visible at save time. Silent and crash-safe: a
        /// background build must never interrupt the user with a dialog.
        /// </summary>
        private void RebuildDraftMelodyAsset()
        {
            _draftRebuildScheduled = false;
            if (!_draftDirty)
                return;
            if (!IsChantSuiteFullyBuilt())
            {
                InvalidateDraft();
                return;
            }

            // A StructureChanged can be re-raised without any committed content change
            // (a view-level raise landing after a save, for example). The draft is
            // stale only if an input the build actually reads has moved; with the same
            // stamp, the seed-deterministic pipeline would reproduce the identical
            // draft, so the whole generation pass is skipped.
            if (_draftMelodyAsset != null && _draftBuiltStamp != null
                && _draftBuiltStamp == DraftInputsStamp())
            {
                _draftDirty = false;
                Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                    "Timing", "Draft rebuild skipped — no build input changed since the last run");
                return;
            }

            // The label is intentionally NOT "Save Asset" so the recipe / name-collision
            // / persistence branches stay inert; draftOnly stashes _draftMelodyAsset and
            // returns before any of them. RunMelodyPipeline is self-guarding (try/catch),
            // but wrap defensively so a background failure can never crash the studio.
            try
            {
                RunMelodyPipeline("(draft)", regenTarget: null, draftOnly: true);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Draft rebuild] failed: {ex.Message}");
            }
        }

        /// <summary>Shows a seed the program itself set, and keeps every other setting: a seed the
        /// user sets ends the settings a loaded recipe brought with it, this one does not.</summary>
        private void ShowSeed(int seed)
        {
            bool restoring = _restoringRecipeSeed;
            _restoringRecipeSeed = true;
            try
            {
                _currentSeed = seed;
                ResourceStorageControl.Seed = seed;
            }
            finally
            {
                _restoringRecipeSeed = restoring;
            }
        }

        /// <summary>Drops the live draft when the suite is no longer fully built.</summary>
        private void InvalidateDraft()
        {
            _draftMelodyAsset = null;
            _draftDirty = true;
            _draftBuiltStamp = null;
            // The suite has units not laid out yet: it is more than one antiphon.
            _antiphonAwaitsItsLength = false;
        }

        /// <summary>
        /// Compact fingerprint of every input the generation pipeline reads when it
        /// builds the draft: the tree's committed-change counter
        /// (<see cref="ViewModels.ChantStudio.TimelineList.Version"/>) plus the two
        /// emission-shaping form inputs that live outside the tree (rhythm approach
        /// and time signature). Seed mints are always followed immediately by a
        /// pipeline run that re-stamps, so seeds need no separate term.
        /// </summary>
        private string? DraftInputsStamp()
        {
            var nodes = ChantFormControl.StructuralTimeline?.TimelineViewModel?.Nodes;
            if (nodes == null) return null;
            var ts = ChantFormControl.SelectedTimeSignature;
            return $"{nodes.Version}|{ChantFormControl.SelectedRhythmApproach}|{ts.Numerator}/{ts.Denominator}";
        }

        private bool IsChantSuiteFullyBuilt()
        {
            var suiteNode = ChantFormControl.StructuralTimeline?.TimelineViewModel?.ChantSuiteRoot;
            if (suiteNode == null || suiteNode.Children.Count == 0)
            {
                return false;
            }

            var chantUnits = suiteNode.Children.OfType<ChantUnitNode>().ToList();
            if (chantUnits.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < chantUnits.Count; i++)
            {
                if (!IsChantUnitFullyBuilt(chantUnits[i], chantUnits, i))
                {
                    return false;
                }
            }

            return true;
        }

        // A unit with no phrases is unbuilt. (A corpus-fitting suite once counted it as
        // built; corpus fitting went with the three-point mixer, D375.)
        private static bool IsChantUnitFullyBuilt(
            ChantUnitNode unitNode,
            IReadOnlyList<ChantUnitNode> siblingUnits,
            int unitIndex)
        {
            if (unitNode.IsReprise)
            {
                int sourceIndex = unitNode.RepriseSourceIndex;
                return sourceIndex >= 0
                    && sourceIndex < siblingUnits.Count
                    && sourceIndex != unitIndex
                    && !siblingUnits[sourceIndex].IsReprise
                    && IsChantUnitFullyBuilt(siblingUnits[sourceIndex], siblingUnits, sourceIndex);
            }

            if (unitNode.Children.Count == 0)
            {
                return false;
            }

            var phrases = unitNode.Children.OfType<PhraseNode>().ToList();
            return phrases.Count == unitNode.Children.Count && phrases.All(IsPhraseFullyBuilt);
        }

        private static bool IsPhraseFullyBuilt(PhraseNode phraseNode)
        {
            // A HOLE is intentional, renderable incompleteness: it sounds as a rest of
            // its duration, so it must NOT block render/save. (Genuinely unbuilt empty
            // structure still does.) See [[tree-general-multivoice-and-incomplete-saveable]].
            if (phraseNode.IsHole)
            {
                return true;
            }

            if (phraseNode.Children.Count == 0)
            {
                return false;
            }

            var words = phraseNode.Children.OfType<WordNode>().ToList();
            return words.Count == phraseNode.Children.Count;
        }

        /// <summary>
        /// Updates the composition for deep structure projection.
        /// Call when a composition is created after the studio window is already open.
        /// </summary>
        public void UpdateComposition(Composition? composition)
        {
            _composition = composition;
            ChantFormControl.Composition = _composition;

            // Re-evaluate the default save scope: re-activating the singleton with no
            // composition should still land on System (global).
            ApplyDefaultStorageScopeForComposition();
        }

        /// <summary>
        /// When no composition is loaded, the Local/Both (composition-specific) save
        /// scopes have no target, so select System (global) automatically. With a
        /// composition present the current selection is left untouched.
        /// </summary>
        private void ApplyDefaultStorageScopeForComposition()
        {
            if (_composition == null)
                ResourceStorageControl.SelectedScope = ViewModels.ChantStudio.ResourceStorageScope.System;
        }

        // Override for modeless usage - just close without setting DialogResult
        protected override void Accept()
        {
            Close();
        }

        protected override void Cancel()
        {
            Close();
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            // Unsubscribe from the registry-deletion backstop so a closed
            // studio doesn't keep itself reachable via the static AssetsChanged
            // event. Safe to call unconditionally; subscription happens once
            // in the constructor.
            MelodyAssetManager.Instance.AssetsChanged -= OnMelodyAssetsChanged;

            // Release the Navigator tree so it doesn't remain orphaned
            ChantFormControl.ReleaseNavigatorTree();
            base.OnClosing(e);
        }


        /// <summary>
        /// Shows the Mode/Framework pane in the "Mode &amp; Mode Framework" drawer,
        /// beneath the Mode/Rhythm lane, and rolls that drawer open if it is closed.
        /// Called by the mode-tools menu's Customize Octoechos (ChantFormControl).
        /// The pane-selector toggles that used to show the panes were deleted
        /// 2026-08-23 at his order; the Cells editor is now a tab of this pane, and
        /// the Stochastics pane is set aside — nothing shows it (ISS-184).
        /// </summary>
        public void ShowModeFrameworkPane()
        {
            StochasticGenerator.Visibility = Visibility.Collapsed;
            WindowModeProfileEditor.Visibility = Visibility.Visible;
            ModeFeaturesBar.IsOpen = true;
        }

        private void OnSaveAssetRequested(object sender, RoutedEventArgs e)
        {
            // The explicit Save is the only thing that clears the unsaved-changes state.
            if (PerformSaveOrVariant())
                ClearStructuralEditUnsaved();
        }

        /// <summary>
        /// The Save button's action, branching on whether this chant is already bound to
        /// a persisted originator (ISS-054):
        /// <list type="bullet">
        ///   <item><b>First save</b> (not yet bound): persist the in-memory draft as a
        ///         new asset under the typed Configuration Name.</item>
        ///   <item><b>Save Variant</b> (already bound): re-roll the surface and auto-save
        ///         the result under the next numbered name — see <see cref="SaveVariant"/>.</item>
        /// </list>
        /// Returns true on a successful write.
        /// </summary>
        private bool PerformSaveOrVariant()
            => CurrentRecipeAssetId != null
                ? SaveVariant()
                : RunMelodyPipeline("Save Asset");

        /// <summary>
        /// Save Variant (ISS-054): the Save button's second-and-later action, once the
        /// chant is bound to a persisted originator. Re-rolls the SURFACE only — mints a
        /// fresh seed on every unlocked word so pitches/rhythm change while the structure
        /// (and any locked spine) stays fixed — then AUTO-SAVES the result under the next
        /// numbered name. Each click banks another comparable sibling in the asset list
        /// (the trial history), which is why no separate audition step is needed: the
        /// only way to "go back and examine previous trials" is to have persisted them.
        /// Returns true on a successful write.
        /// </summary>
        private bool SaveVariant()
        {
            var root = ChantFormControl.StructuralTimeline?.TimelineViewModel?.ChantSuiteRoot;
            if (root == null) return false;

            var scope = ResourceStorageControl.SelectedScope;
            string baseName = CurrentRecipeAssetId ?? ResourceStorageControl.ResourceTitle;
            if (string.IsNullOrWhiteSpace(baseName)) return false;

            // The next free "-N" sibling. NextAvailableSequencedName strips any existing
            // "-N" back to the stem and skips taken names, so variants fan out as
            // Chant-2, Chant-3, … off one originator regardless of which one is bound.
            string variantName = NextAvailableSequencedName(baseName, scope);

            // Surface re-roll: a NEW seed on each UNLOCKED word (a locked word — or any
            // word sitting on a locked spine — keeps its realization). The structure and
            // all structural seeds are untouched, so nothing deeper than the surface moves.
            int rerolled = 0;
            foreach (var word in CollectWords(root))
            {
                if (HasLockedAncestorOrSelf(root, word)) continue;
                word.NodeSeed = Services.ChantStudio.ChantSeedDerivation.MintNewSeed();
                rerolled++;
            }

            if (rerolled == 0)
            {
                MessageBoxLite.Show(
                    "Every word is locked, so there is nothing to vary. Unlock at least one word to make a variant.",
                    "Save Variant", this);
                return false;
            }

            // Auto-save under the incremented name. Passing a RegenerateTarget routes the
            // pipeline to that name+scope (no collision prompt, no scope chatter) and, on
            // success, rebinds CurrentRecipeAssetId to the new variant — so the next click
            // forks the next sibling and the visible name follows what was just saved.
            if (!RunMelodyPipeline("Save Asset", new RegenerateTarget(variantName, scope)))
                return false;

            ResourceStorageControl.ResourceTitle = variantName;
            return true;
        }

        /// <summary>Depth-first enumeration of every <see cref="WordNode"/> under a node.</summary>
        private static IEnumerable<WordNode> CollectWords(ChantTimelineNode node)
        {
            if (node is WordNode word)
                yield return word;
            foreach (var child in node.Children)
                foreach (var descendant in CollectWords(child))
                    yield return descendant;
        }

        private void OnExportAssetRequested(object sender, RoutedEventArgs e)
            => RunMelodyPipeline("Export Melody");

        /// <summary>
        /// Asset Storage's Reset/Clear button. Shows the DialogLite-themed
        /// three-choice prompt (Save &amp; Clear / Clear without save / Cancel)
        /// and routes the chosen action. The clear itself is delegated to
        /// <see cref="ChantFormControl.RequestResetClear"/>.
        /// </summary>
        private void OnResetRequested(object? sender, RoutedEventArgs e)
        {
            var choice = SaveClearConfirmDialog.Show(this);
            switch (choice)
            {
                case SaveClearChoice.SaveAndClear:
                    if (PerformSaveOrVariant())
                    {
                        ChantFormControl.RequestResetClear();
                        ContentReset?.Invoke(this, EventArgs.Empty);
                        ClearStructuralEditUnsaved();
                        // Starting a fresh chant: drop the binding so the next Save is a
                        // first Save again ("Save Asset"), not a variant (ISS-054).
                        CurrentRecipeAssetId = null;
                    }
                    break;
                case SaveClearChoice.ClearWithoutSave:
                    ChantFormControl.RequestResetClear();
                    ContentReset?.Invoke(this, EventArgs.Empty);
                    // Clearing discards any unsaved structural edits by design.
                    ClearStructuralEditUnsaved();
                    CurrentRecipeAssetId = null;
                    break;
                case SaveClearChoice.Cancel:
                default:
                    break;
            }
        }

        /// <summary>
        /// Shared pipeline for both Save Asset and Export Melody As Asset.
        /// Runs: GenerateMelodies → ProcessAndEmitAll → RegisterMelodyAsset.
        /// Per copilot-instructions: generators do NOT write directly to composition surface
        /// channels.  The emission is registered as a <see cref="Models.Resources.Melodies.MelodyAsset"/>
        /// in the composition's <see cref="Models.Resources.ResourceRegistry"/>.
        ///
        /// When the storage scope is <see cref="ResourceStorageScope.System"/> (or Both),
        /// the pipeline runs without requiring a loaded composition. The rhythm approach
        /// is read from the form control's combo box rather than the composition.
        /// </summary>
        /// <param name="operationLabel">Label for user-facing messages (e.g. "Save Asset").</param>
        /// <returns>true on successful registration, false on any early-out or failure.</returns>
        /// <summary>
        /// Identifies an existing asset that a regenerate should re-save IN PLACE
        /// (ISS-034 item 6) instead of reading the studio form's live Configuration
        /// Name + scope. <see cref="NameId"/> is the loaded asset's
        /// <see cref="Models.Resources.Melodies.MelodyAsset.ResourceNameId"/>;
        /// <see cref="Scope"/> is the registry it came from (System for piano-roll
        /// assets, which load through <see cref="MelodyAssetManager"/>).
        /// </summary>
        public readonly record struct RegenerateTarget(
            string NameId,
            ViewModels.ChantStudio.ResourceStorageScope Scope);

        private bool RunMelodyPipeline(string operationLabel, RegenerateTarget? regenTarget = null, bool draftOnly = false)
        {
            // draftOnly = the eager "complete ⇒ generate the floating measures" path.
            // It runs the IDENTICAL generation→emission→merge as a real Save but
            // performs NO persistence and surfaces NO dialogs: it only refreshes the
            // live in-memory draft (_draftMelodyAsset) and realigns the Navigator word
            // widths. Because generation is deterministic (same seed ⇒ identical bars),
            // the later explicit Save reproduces these exact widths — so the user never
            // sees a width "redistribution" at save time. Every user-facing MessageBox
            // below is therefore gated on !draftOnly, and the method returns early
            // (before persistence) once the draft has been stashed.
            if (!IsChantSuiteFullyBuilt())
            {
                if (!draftOnly)
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show("Complete the Chant Suite before exporting or saving the asset.",
                        operationLabel, MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            // Regenerate re-saves IN PLACE to the loaded asset's own identity
            // (ISS-034 item 6): use the supplied target name instead of the studio
            // form's live Configuration Name, so a per-word/subtree re-roll overwrites
            // the asset showing in the piano roll rather than forking a new one under
            // whatever the form currently holds.
            var resourceTitle = regenTarget?.NameId ?? ResourceStorageControl.ResourceTitle;
            if (string.IsNullOrWhiteSpace(resourceTitle))
            {
                // A draft can exist before the user has named the asset; fall back to
                // a placeholder rather than nagging. The name does not influence the
                // generated surface, so the draft's widths match the named Save.
                if (draftOnly)
                    resourceTitle = DraftPlaceholderName;
                else
                {
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show("Enter a Configuration Name ID before saving.",
                        operationLabel, MessageBoxButton.OK, MessageBoxImage.Warning);
                    return false;
                }
            }

            var vm = ChantFormControl.StructuralTimeline?.TimelineViewModel;
            var suiteNode = vm?.ChantSuiteRoot;
            if (suiteNode == null)
            {
                if (!draftOnly)
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show("No Chant Suite is configured. Use Begin Creation first.",
                        operationLabel, MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            // Likewise re-save to the asset's own scope (System for piano-roll assets),
            // not the studio form's current scope selection.
            var scope = regenTarget?.Scope ?? ResourceStorageControl.SelectedScope;

            // Name-collision guard. Only for an explicit, fresh Save Asset — NOT an
            // in-place regenerate (regenTarget set) or a deliberate re-save of the
            // currently-loaded chant (name == CurrentRecipeAssetId). When the typed name
            // already belongs to a DIFFERENT asset, prompt instead of silently clobbering.
            if (regenTarget == null
                && string.Equals(operationLabel, "Save Asset", System.StringComparison.Ordinal)
                && !string.Equals(resourceTitle, CurrentRecipeAssetId, System.StringComparison.Ordinal)
                && AssetNameExists(resourceTitle, scope))
            {
                string suggested = NextAvailableSequencedName(resourceTitle, scope);
                switch (Dialogs.AssetNameCollisionDialog.Show(this, resourceTitle, suggested))
                {
                    case Dialogs.AssetNameCollisionChoice.Overwrite:
                        break; // keep resourceTitle, fall through to overwrite
                    case Dialogs.AssetNameCollisionChoice.SaveSequenced:
                        resourceTitle = suggested;
                        ResourceStorageControl.ResourceTitle = suggested;
                        ChantFormControl.CompositionNameId = suggested;
                        break;
                    case Dialogs.AssetNameCollisionChoice.Cancel:
                    default:
                        return false; // user will rename
                }
            }

            // Declared before the try so the finally can restore it (see the guard
            // assignment immediately inside the try).
            bool prevRebuildGuard = _rebuildingDraft;
            // ISS-066: a draftOnly pass re-projects every word (overwriting
            // WordNode.LastSchematic) WITHOUT emitting that surface to the roll. Mark
            // the pass so the LastSchematic setter does NOT capture it as the word's
            // RealizedSchematic — the Word Editor reads RealizedSchematic and must stay
            // pinned to the last REAL emission. Disposed in the finally.
            IDisposable? draftScope = null;
            try
            {
                // CRITICAL: suppress eager-rebuild re-entrancy. The generation below
                // mutates the tree (word-duration realignment → StructureChanged),
                // which would otherwise schedule another draft rebuild and recurse.
                // Restored in the finally at the end of this method.
                _rebuildingDraft = true;

                // C215: an antiphon just laid out takes the length in the Msrs box. Where none of
                // that length can be made, this asks him, in a draft build too.
                if (_antiphonAwaitsItsLength)
                {
                    var settings = () => BuildRecipe(suiteNode, suiteNode.NodeSeed ?? _currentSeed,
                        ChantFormControl.SelectedRhythmApproach, scope, resourceTitle);
                    if (ChantFormControl.GiveAntiphonItsLength(settings) is int foundSeed)
                        ShowSeed(foundSeed);
                    _antiphonAwaitsItsLength = false;
                }

                if (draftOnly)
                    draftScope = Services.ChantStudio.ChantDraftScope.Enter();

                // Stage timing (user request 2026-07-19): one Inspector line per pipeline
                // run showing where the wall time goes, so speed work targets the real
                // bottleneck instead of a guessed one.
                var swTotal = System.Diagnostics.Stopwatch.StartNew();
                var swStage = System.Diagnostics.Stopwatch.StartNew();
                long msGenerate = 0, msEmit = 0, msMerge = 0, msDynamics = 0, msRecipe = 0;
                long msPersist = -1, msAssetsPanel = -1;
                void LogTiming(string label) =>
                    Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                        "Timing",
                        $"{label}: total {swTotal.ElapsedMilliseconds} ms — generate {msGenerate}, emit {msEmit}, " +
                        $"merge {msMerge}, dynamics {msDynamics}, recipe {msRecipe}" +
                        (msPersist >= 0 ? $", persist {msPersist}, assets-panel {msAssetsPanel}" : ""));

                // Anchor the seed tree (ISS-033): the suite root's stored seed is the
                // root of per-node seed derivation. On first generation it adopts the
                // user-visible seed; thereafter regeneration mints new seeds on the
                // targeted nodes only, so the root (and untouched subtrees) reproduce
                // identically. GenerateMelodies/ProcessAndEmitAll read root.NodeSeed and
                // derive per-unit/per-word seeds from it; the generationRng/emissionRng
                // below remain as the legacy fallback for any non-seed-tree path.
                suiteNode.NodeSeed ??= _currentSeed;
                int seed = suiteNode.NodeSeed.Value;
                var generationRng = new Random(seed);
                var emissionRng = new Random(unchecked(seed * 397 ^ 0x5A5A5A5A));

                var coordinator = new ChantGenerationCoordinator();
                var unitResults = coordinator.GenerateMelodies(
                    suiteNode,
                    fragmentPicker: Zylafaun.Services.Generators.GregorianChant.Centonization.CentoFragmentPickerProvider.Instance,
                    rng: generationRng);
                msGenerate = swStage.ElapsedMilliseconds; swStage.Restart();
                if (unitResults.Count == 0)
                {
                    if (!draftOnly)
                        Zylafaun.Views.Dialogs.HouseMessageBox.Show("Generation produced no results. Ensure the Chant Suite has phrases and words.",
                            operationLabel, MessageBoxButton.OK, MessageBoxImage.Information);
                    return false;
                }

                var approach = ChantFormControl.SelectedRhythmApproach;
                // The form's time-signature picker feeds the bar grid for ALL chant
                // rhythms: derive the bar width and apply it around emission so every
                // emitter slices/guides on the chosen meter (default 4/4 = one whole note).
                var timeSignature = ChantFormControl.SelectedTimeSignature;
                ulong barWidthChronons = Services.Generators.GregorianChant.SchematicSurfaceEmitter
                    .BarWidthForSignature(timeSignature.Numerator, timeSignature.Denominator);
                // Pass suiteNode so word durations get realigned to the actual
                // emitted chronon footprint — keeps the Navigator timeline in
                // sync with audio playback (see ChantMelodyGenerator.ProcessAndEmitAll).
                List<Services.Generators.GregorianChant.SurfaceEmission> emissions;
                using (Services.Generators.GregorianChant.SchematicSurfaceEmitter.WithBarWidth(barWidthChronons,
                    Services.Generators.GregorianChant.SchematicSurfaceEmitter.BeatForSignature(timeSignature.Numerator, timeSignature.Denominator)))
                {
                    emissions = coordinator.ProcessAndEmitAll(
                        unitResults, approach, resourceTitle, emissionRng, suiteNode);
                }

                // The realignment above updated WordNode.Duration values, but
                // only fired PropertyChanged on Duration — not StructureChanged.
                // The DSN tree projection that drives playback's word-slot
                // mapping only rebuilds on StructureChanged, so without an
                // explicit rebuild here the DSN tree retains the pre-realignment
                // (stale) Length values and the piano-roll → Navigator highlight
                // sync uses wrong slot proportions. Re-run the projection now
                // so DSN.Length matches the realigned durations.
                ChantFormControl.StructuralTimeline?.TimelineViewModel?.NotifyTreeRehydrated();
                msEmit = swStage.ElapsedMilliseconds; swStage.Restart();
                if (emissions.Count == 0)
                {
                    if (!draftOnly)
                        Zylafaun.Views.Dialogs.HouseMessageBox.Show("Processing produced no surface emissions.",
                            operationLabel, MessageBoxButton.OK, MessageBoxImage.Information);
                    return false;
                }


                var assetManager = MelodyAssetManager.Instance;

                // ── Merge all emissions into a single continuous absolute timeline ──
                // Each emission's events are rebased to absolute chronon positions.
                // Between consecutive emissions, a gap of exactly InterChantBreakChronons
                // (dotted half note) separates the last note of the preceding chant from
                // the first note of the next.  All bars are uniform width = the selected
                // time signature (the same grid the emitter used); the inter-chant gap is
                // implicit in the absolute event positions and filled with rests by the
                // load pipeline's gap-fill step.
                SurfaceBarKind barKind = emissions[0].BarKind;
                ulong barWidth = barWidthChronons;
                ulong interChantRest = suiteNode.InterChantRestChronons;

                // Pass 1: compute absolute offsets per emission and collect all events.
                var absoluteNotes = new List<(ulong absStart, ulong duration, ChannelEvent source)>();
                // D443 tenth amendment: each note's tempo speed (1 unless Pseudo-metric shaped it).
                var tempoNotes = new List<(ulong Start, ulong Length, double Speed)>();
                // HOLE spans (deleted slots) rebased to the absolute merged timeline. Carried
                // onto the saved asset so the load gap-fill renders them as ZyArtifact, not rest.
                var mergedHoleSpans = ImmutableArray.CreateBuilder<ChrononSpan>();
                // Per-emission realized content span [start, last note end) on the merged
                // timeline, parallel to `emissions` — feeds the responsorial sections (A22).
                var emissionContentSpans = new List<(ulong Start, ulong End)>();
                ulong cursor = 0; // running absolute chronon position

                for (int emissionIndex = 0; emissionIndex < emissions.Count; emissionIndex++)
                {
                    var emission = emissions[emissionIndex];
                    bool isLastEmission = emissionIndex == emissions.Count - 1;

                    // This emission's origin on the absolute timeline (cursor is advanced to
                    // the next emission's origin at the end of the iteration). Hole spans are
                    // emission-local, so rebase them by the origin to match the merged notes.
                    ulong emissionStartCursor = cursor;
                    foreach (var hs in emission.HoleSpans)
                        mergedHoleSpans.Add(new ChrononSpan(emissionStartCursor + hs.Start, hs.Duration));

                    // Each emission's bars are uniform whole-note width.  Events carry
                    // bar-local StartTime; convert to absolute by adding the bar's origin.
                    for (int barIndex = 0; barIndex < emission.Bars.Length; barIndex++)
                    {
                        ulong barOrigin = cursor + (ulong)barIndex * barWidth;
                        var sourceBar = emission.Bars[barIndex];

                        foreach (var evt in sourceBar.Events.ToList())
                        {
                            // Only collect note events; skip rests and artifacts.
                            // The load pipeline regenerates rests via gap-fill.
                            if (evt is not (ZyNote or ZyAMNote))
                                continue;

                            ulong absStart = barOrigin + evt.StartTime;
                            ulong dur = evt.MetricChronons ?? 0UL;
                            absoluteNotes.Add((absStart, dur, evt));
                            tempoNotes.Add((absStart, dur,
                                Services.Generators.GregorianChant.Structure.ChantTempoCurve.SpeedOf(emission, evt)));
                        }
                    }

                    // Advance cursor past this emission's bars.
                    cursor += (ulong)emission.Bars.Length * barWidth;

                    // Find the absolute end of the last note in this emission. Used for the
                    // exact inter-emission gap below AND recorded as the emission's content
                    // span for the responsorial sections.
                    ulong contentEnd = 0;
                    {
                        ulong emissionOrigin = cursor - (ulong)emission.Bars.Length * barWidth;
                        for (int barIndex = 0; barIndex < emission.Bars.Length; barIndex++)
                        {
                            ulong barOrigin = emissionOrigin + (ulong)barIndex * barWidth;
                            foreach (var evt in emission.Bars[barIndex].Events.ToList())
                            {
                                if (evt is ZyNote or ZyAMNote)
                                {
                                    ulong end = barOrigin + evt.StartTime + (evt.MetricChronons ?? 0UL);
                                    if (end > contentEnd)
                                        contentEnd = end;
                                }
                            }
                        }
                    }
                    emissionContentSpans.Add((emissionStartCursor, contentEnd));

                    // After each non-last emission, place the next emission exactly
                    // InterChantBreakChronons after the content end.  If this falls within
                    // the existing bar grid, the gap is naturally covered by rests on the
                    // load side.  If the content end + gap extends beyond the current cursor,
                    // advance the cursor to the next whole-bar boundary so bars stay uniform.
                    if (!isLastEmission)
                    {
                        // The gap is EXACT (user ruling, 2026-07-10): the verse-end rest
                        // on the surface IS the configured length — no rounding up to the
                        // next barline (that padding made the half-note rest land as
                        // varying 5/8–1 1/8-whole gaps and was ruled a bug). Later units
                        // may therefore begin mid-bar; Pass 2 places notes whole (no
                        // re-slicing), so per-emission tie metadata survives and a note
                        // may overhang its merged bar — playback and the piano roll read
                        // absolute times. ISS-073: use this emission's per-unit resolved
                        // Chant Unit rest, falling back to the suite-level value.
                        // D441 (2026-11-04) amends this for FREE METRIC only: there the
                        // emission's rest arrives already lengthened to a beat or bar line
                        // (ChantMelodyGenerator.ProcessAndEmitAll tracks these positions);
                        // it is still placed exactly as given here.
                        ulong gapRest = emission.InterUnitRestChronons > 0
                            ? emission.InterUnitRestChronons
                            : interChantRest;
                        cursor = contentEnd + gapRest;
                    }
                    else if (contentEnd > 0)
                    {
                        // 2026-11-11 (found with the D443 eighth amendment): the piece ends with
                        // its last note's bar. A last unit that begins mid-bar has its own bars
                        // counted from there, so its last own bar overhangs the merged grid;
                        // sizing by it added an empty bar.
                        cursor = contentEnd;
                    }
                }

                // Pass 2: quantize absolute events into uniform whole-note bars.
                ulong totalAbsoluteSpan = cursor;
                // Find the absolute end of the last note event for the final bar.
                ulong lastNoteEnd = 0;
                foreach (var (absStart, dur, _) in absoluteNotes)
                {
                    ulong end = absStart + dur;
                    if (end > lastNoteEnd)
                        lastNoteEnd = end;
                }
                // Total bars: enough to cover all note content.
                int totalBarCount = (int)((Math.Max(lastNoteEnd, totalAbsoluteSpan) + barWidth - 1) / barWidth);
                if (totalBarCount < 1) totalBarCount = 1;

                // C215: only some of the antiphon's measures make the piece.
                var measureSelection = barKind == SurfaceBarKind.Ametric
                    ? null
                    : Services.ChantStudio.MeasureSelection.Of(suiteNode, totalBarCount, barWidth);
                if (measureSelection is not null)
                {
                    totalBarCount = measureSelection.Count;
                    tempoNotes = measureSelection.Tempos(tempoNotes);
                    lastNoteEnd = 0;
                    var takenHoles = mergedHoleSpans
                        .SelectMany(h => measureSelection.Taken(h.Start, h.Duration))
                        .Select(h => new ChrononSpan(h.Start, h.Length)).ToList();
                    mergedHoleSpans.Clear();
                    mergedHoleSpans.AddRange(takenHoles);
                }

                // The Extrema Map from the piece itself, placed as this merge places it
                // (his answer 2026-11-08: bar numbers, unit and phrase lines).
                ChantFormControl.SyncExtremaMapFromPiece(unitResults, emissions, barWidthChronons,
                    interChantRest, measureSelection);

                var mergedBars = ImmutableArray.CreateBuilder<ChannelBar>();
                var mergedEvents = ImmutableArray.CreateBuilder<ChannelEvent>();

                if (barKind != SurfaceBarKind.Ametric)
                {
                    // Metric path: the per-emission ties were split against each
                    // unit's PRIVATE bar grid, and the exact inter-unit gaps place
                    // units mid-bar on this merged grid — so those splits land at
                    // positions that are barlines of nothing (an eighth tied to an
                    // eighth inside one measure where a plain quarter belongs).
                    // Fuse each tie chain back into its logical note and re-derive
                    // the splitting against the MERGED grid: extension values keep
                    // their ruled base|tail form (ISS-105), notes split at real
                    // barlines only, and a within-bar span with no single written
                    // form splits into single-glyph tied values.
                    var metricBars = new ChannelBar_Voice[totalBarCount];
                    for (int b = 0; b < totalBarCount; b++)
                        metricBars[b] = new ChannelBar_Voice(channelIndex: 0, measureNumber: b + 1);

                    var fusedNotes = Services.Generators.GregorianChant.SchematicSurfaceEmitter
                        .FuseTiedNoteChains(absoluteNotes);
                    if (measureSelection is not null) fusedNotes = measureSelection.Notes(fusedNotes);
                    foreach (var (absStart, dur, source) in fusedNotes)
                    {
                        if (source is not (ZyNote or ZyAMNote))
                            continue;

                        foreach (var piece in Services.Generators.GregorianChant.SchematicSurfaceEmitter
                                     .ComposeBarGridPieces(absStart, dur, barWidth))
                        {
                            int targetBar = (int)(piece.AbsStart / barWidth);
                            if (targetBar >= totalBarCount)
                                targetBar = totalBarCount - 1;
                            ulong localStart = piece.AbsStart - (ulong)targetBar * barWidth;

                            ZyNote placed;
                            if (source is ZyNote srcNote)
                            {
                                // Clone carries velocity, role, links and spelling;
                                // duration and tie are this piece's own.
                                placed = (ZyNote)srcNote.Clone();
                                placed.StartTime = localStart;
                                placed.Channel = 0;
                            }
                            else
                            {
                                var srcAM = (ZyAMNote)source;
                                placed = new ZyNote(
                                    startTime: localStart,
                                    duration: piece.Duration,
                                    pitch: srcAM.MidiNoteNum,
                                    velocity: srcAM.Velocity,
                                    channel: 0,
                                    sourceKind: EventSourceKind.Generated);
                                placed.ProgenitorLink = srcAM.ProgenitorLink;
                                placed.Role = srcAM.Role;
                            }
                            placed.AbsoluteStartTime = piece.AbsStart;
                            placed.MetricChronons = piece.Duration;
                            placed.IsExtensionValue = piece.IsExtensionValue;
                            Services.Generators.GregorianChant.SchematicSurfaceEmitter
                                .ApplyTie(placed, piece.Tie);

                            metricBars[targetBar].AddEventDirect(placed);
                            mergedEvents.Add(placed);
                        }
                    }

                    foreach (var bar in metricBars)
                        mergedBars.Add(bar);
                }
                else
                {
                    // Ametric path: place events directly without bar-boundary splitting.
                    for (int b = 0; b < totalBarCount; b++)
                        mergedBars.Add(new ChannelBar_AMetricVoice(channelIndex: 0, measureNumber: b + 1));

                    foreach (var (absStart, dur, source) in absoluteNotes)
                    {
                        int targetBar = (int)(absStart / barWidth);
                        if (targetBar >= totalBarCount)
                            targetBar = totalBarCount - 1;
                        ulong localStart = absStart - (ulong)targetBar * barWidth;

                        ChannelEvent placed;
                        if (source is ZyNote srcNote)
                        {
                            var clone = (ZyNote)srcNote.Clone();
                            clone.StartTime = localStart;
                            clone.Channel = 0;
                            clone.AbsoluteStartTime = absStart;
                            placed = clone;
                        }
                        else if (source is ZyAMNote srcAM)
                        {
                            placed = new ZyAMNote(
                                startTime: localStart,
                                duration: dur,
                                pitch: srcAM.MidiNoteNum,
                                velocity: srcAM.Velocity,
                                offVelocity: srcAM.OffVelocity,
                                channel: 0)
                            {
                                SourceKind = srcAM.SourceKind,
                                ProgenitorLink = srcAM.ProgenitorLink
                            };
                            placed.AbsoluteStartTime = absStart;
                        }
                        else
                        {
                            continue;
                        }

                        mergedBars[targetBar].AddEventDirect(placed);
                        mergedEvents.Add(placed);
                    }
                }

                // Total = full bars up to the last NOTE-BEARING bar + its content
                // span (ISS-112: measuring the last bar of the ARRAY overshot by a
                // full bar when the merge left a trailing empty bar). Content spans
                // include a note's overhang past its start bar, so this reaches the
                // true last note end; the guard below is a belt for the degenerate
                // no-bars case.
                ulong mergedChronons = Services.ChantStudio.MergedBarTotals.TotalChronons(mergedBars, barWidth);
                if (lastNoteEnd > mergedChronons) mergedChronons = lastNoteEnd;

                // ── A-metric fill ──
                // An a-metric channel must be filled with only a-metric events.
                // The merge above collected note events only (rests were stripped);
                // breaths / inter-chant pauses survive as gaps between notes. Re-
                // materialize every gap as a ZyAMRest and cap the tail with a
                // ZyAMArtifact so the channel is contiguous a-metric coverage —
                // symmetric to the metric path's ZyRest/ZyArtifact fill.
                if (barKind == SurfaceBarKind.Ametric && mergedBars.Count > 0)
                {
                    void PlaceAmetricFill(ChannelEvent fill, ulong absStart, ulong duration)
                    {
                        if (duration == 0) return;
                        int targetBar = (int)(absStart / barWidth);
                        if (targetBar >= mergedBars.Count) targetBar = mergedBars.Count - 1;
                        if (targetBar < 0) return;
                        fill.StartTime = absStart - (ulong)targetBar * barWidth;
                        fill.Channel = 0;
                        fill.AbsoluteStartTime = absStart;
                        mergedBars[targetBar].AddEventDirect(fill);
                        mergedEvents.Add(fill);
                    }

                    var amCoverage = mergedEvents
                        .Where(e => e is ZyAMNote or ZyNote)
                        .OrderBy(e => e.AbsoluteStartTime)
                        .ToList();

                    ulong fillCursor = 0;
                    ChannelEvent? prevCoverageNote = null;
                    foreach (var n in amCoverage)
                    {
                        ulong nStart = n.AbsoluteStartTime;
                        ulong nEnd = nStart + (n.MetricChronons ?? 0UL);
                        if (nStart > fillCursor)
                        {
                            // ISS-076: the breath belongs to the word that just sounded.
                            // Stamp the gap-fill rest with the preceding note's provenance
                            // (ForTrailingRest marks EntryIndex -1) so "rests are parts of
                            // words" survives the merge — and the inter-unit (verse-end) gap
                            // becomes owned by the prior unit's terminal word.
                            var gapRest = new ZyAMRest(0UL, nStart - fillCursor, 0)
                            {
                                SourceKind = EventSourceKind.Generated,
                                ProgenitorLink = ProgenitorLink.ForTrailingRest(prevCoverageNote?.ProgenitorLink)
                            };
                            PlaceAmetricFill(gapRest, fillCursor, nStart - fillCursor);
                        }
                        if (nEnd > fillCursor) fillCursor = nEnd;
                        prevCoverageNote = n;
                    }
                    if (fillCursor < mergedChronons)
                        PlaceAmetricFill(new ZyAMArtifact("trail", 0UL, mergedChronons - fillCursor, 0), fillCursor, mergedChronons - fillCursor);
                }

                int mode = unitResults.Count > 0 ? unitResults[0].Mode : 1;
                int finalisMidi = ChantMelodyGenerator.DefaultFinalisMidi(mode);

                var mergedEmission = new SurfaceEmission
                {
                    Bars = mergedBars.ToImmutable(),
                    Events = mergedEvents.ToImmutable(),
                    BarKind = barKind,
                    RhythmApproach = approach,
                    ResourceNameId = resourceTitle,
                    TotalChronons = mergedChronons,
                    ChannelIndex = 0
                };

                // Bake the suite's dynamics (Min/Mid/Max envelope + arsis-thesis
                // arch + pitch-contour blend + semiological offset + max-delta slew)
                // onto the merged notes so the saved asset carries correct
                // velocities. Ruling D104: the composer writes the result onto the
                // notes themselves (ZyNote.Velocity / ZyAMNote.Velocity), so the
                // asset's bars carry the dynamics with no separate envelope.
                // Composition is deterministic (no RNG) so it does not affect the
                // studio's seed-reproducibility contract.
                // Pass the raw events (not OfType<ZyNote>): the composer also
                // constrains a-metric ZyAMNote chant (Solesmes / Semiological) to
                // [Min,Max]; without this they kept the post-pass's baked velocity
                // and escaped the suite's dynamics.
                msMerge = swStage.ElapsedMilliseconds; swStage.Restart();
                Services.ChantStudio.VelocityEnvelopeComposer.ComposeInto(
                    suiteNode,
                    mergedEmission.Events);
                msDynamics = swStage.ElapsedMilliseconds; swStage.Restart();

                // ── Responsorial sections (A22) on the merged asset timeline ──
                // One span per suite unit that sits on a performing side (the template's
                // per-unit override first, then the kind table), emitted only when both
                // groups are present. Units pair with emissions positionally — valid
                // because a fully built suite emits one emission per unit in order; when
                // the counts disagree (a unit failed to emit) the helper returns empty
                // rather than guessing.
                var responsorialSections = Services.Generators.GregorianChant.ResponsorialSectionDerivation
                    .ComputeAssetSections(
                        suiteNode.Children.OfType<ViewModels.ChantStudio.ChantUnitNode>().ToList(),
                        emissionContentSpans);

                var melodyResource = new Models.Resources.Melodies.MelodyAsset
                {
                    Bars = mergedEmission.Bars,
                    BarKind = mergedEmission.BarKind,
                    RhythmApproach = mergedEmission.RhythmApproach,
                    ChannelKey = 0,
                    ResourceNameId = resourceTitle,
                    Mode = mode,
                    FinalisMidi = finalisMidi,
                    // D479: the crotchet reference set at the top of the rhythm tuning pages.
                    // D519 second amendment: held at the Tempo lane's top where the piece is
                    // written at twice its drawn length (Pseudo-metric).
                    DefaultTempoBpm = Services.Generators.GregorianChant.Structure.ChantTempoCurve.WrittenTempoBpm(
                        Services.Generators.GregorianChant.Structure.ChantTempoCurve.LengthFactorOf(emissions)),
                    TimeSignature = timeSignature,
                    TotalChronons = mergedEmission.TotalChronons,
                    // D443 tenth amendment: Pseudo-metric's arsis and thesis, as the tempo.
                    FunctionCurves = Services.Generators.GregorianChant.Structure.ChantTempoCurve.Build(
                            tempoNotes, mergedEmission.TotalChronons,
                            Services.Generators.GregorianChant.ChantTempo.WrittenTempoBpm)
                        is { } tempoCurve
                        ? System.Collections.Immutable.ImmutableArray.Create(tempoCurve)
                        : System.Collections.Immutable.ImmutableArray<Models.Resources.Melodies.MelodyFunctionCurve>.Empty,
                    GeneratedUtc = System.DateTime.UtcNow,
                    // Generator-type provenance: stamped on every Gregorian melody (draft,
                    // saved, or exported) so the piano roll recognizes a chant regardless of
                    // save state. Independent of Recipe (which is save-only / re-editable).
                    GeneratorProvenance = Models.Resources.Melodies.MelodyAsset.GeneratorGregorian,
                    // Hole (deleted-slot) spans on the metric channel, so the load gap-fill
                    // renders each as a ZyArtifact rather than a ZyRest. Set on the live draft
                    // too (the draft return is below) so the studio preview matches a reload.
                    HoleSpans = mergedHoleSpans.ToImmutable(),
                    ResponsorialSections = responsorialSections,
                    // Only Save Asset persists the generator parameters (recipe).
                    // Export Melody emits a plain MIDI-style asset detached from the generator.
                    Recipe = string.Equals(operationLabel, "Save Asset", System.StringComparison.Ordinal)
                        ? BuildRecipe(suiteNode, seed, approach, scope, resourceTitle)
                        : null
                };

                // ── Live in-memory draft (the eager-build product) ──
                // Stash the freshly built asset so it IS the canonical in-memory melody
                // object. The eager (draftOnly) path stops HERE: no scope fallback, no
                // registration, no dialogs, no AssetSaved — it has already realigned the
                // Navigator widths (inside ProcessAndEmitAll above), which was its sole
                // purpose. A real Save continues past this point to persist the asset.
                _draftMelodyAsset = melodyResource;
                _draftDirty = false;
                // Record what this draft was built from, AFTER the realignment above
                // has finished bumping the tree Version — see RebuildDraftMelodyAsset.
                _draftBuiltStamp = DraftInputsStamp();
                msRecipe = swStage.ElapsedMilliseconds; swStage.Restart();
                if (draftOnly)
                {
                    // operationLabel is already "(draft)" on this path.
                    LogTiming(operationLabel);
                    return true;
                }

                // When the user requested Local but no composition is loaded,
                // gracefully fall back to System scope so the work is still
                // preserved — and inform the user via the custom message box
                // why the asset was registered as a system asset instead.
                bool localFellBackToSystem = false;
                if (scope == ResourceStorageScope.Local && _composition == null)
                {
                    scope = ResourceStorageScope.System;
                    localFellBackToSystem = true;
                }

                if (scope is ResourceStorageScope.System or ResourceStorageScope.Both)
                {
                    assetManager.Register(melodyResource);
                }

                if (scope is ResourceStorageScope.Local or ResourceStorageScope.Both)
                {
                    if (_composition != null)
                    {
                        // D583: the asset itself, so that its generator goes with it.
                        _composition.RegisterMelodyAsset(melodyResource);
                    }
                    else if (regenTarget == null)
                    {
                        // scope == Both with no composition loaded: the System
                        // half above already saved it; surface an informational
                        // notice that the Local half was skipped. Suppressed during
                        // an in-place regenerate (ISS-034 item 6) — that path targets
                        // a System asset and must not pop scope chatter.
                        MessageBoxLite.Show(
                            "No composition is loaded, so the Local half of the Both scope was skipped.\n" +
                            $"'{resourceTitle}' has been saved as a system asset.",
                            operationLabel,
                            this);
                    }
                }

                if (localFellBackToSystem && regenTarget == null)
                {
                    MessageBoxLite.Show(
                        "No composition is loaded, so the Local scope cannot be used.\n" +
                        $"'{resourceTitle}' has been saved as a system asset instead.",
                        operationLabel,
                        this);
                }

                msPersist = swStage.ElapsedMilliseconds; swStage.Restart();

                System.Diagnostics.Debug.WriteLine(
                    $"[{operationLabel}] Saved melody asset '{resourceTitle}' " +
                    $"({mergedEmission.Bars.Length} bars, {mergedEmission.Events.Length} events, scope={scope})");

                LastGeneratedAssetId = resourceTitle;
                // The studio is now bound to the saved asset for the purpose of
                // deletion-driven cleanup. Mirrors ApplyRecipe(MelodyAsset).
                CurrentRecipeAssetId = resourceTitle;

                AssetSaved?.Invoke(this, EventArgs.Empty);
                msAssetsPanel = swStage.ElapsedMilliseconds;
                LogTiming(operationLabel);
                return true;
            }
            catch (Exception ex)
            {
                // The silent eager path must never interrupt the user with a dialog.
                if (draftOnly)
                    System.Diagnostics.Debug.WriteLine($"[Draft build] failed: {ex.Message}");
                else
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show($"{operationLabel} failed: {ex.Message}",
                        operationLabel, MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            finally
            {
                // Always lift the re-entrancy guard, even on the early draftOnly return
                // or an exception, so subsequent structural edits can schedule rebuilds.
                draftScope?.Dispose();
                _rebuildingDraft = prevRebuildGuard;
            }
        }

        /// <summary>
        /// Regenerates the chant surface for the given word ids (ISS-033). Each target
        /// node has a NEW seed minted and stored on it (a storeable state change), then
        /// the full generation + emission pipeline re-runs and re-registers the asset.
        /// Returns true on success. Requires the studio open — it reads the live form
        /// controls. Nodes are resolved against this studio's own live suite tree, so
        /// callers pass ids (the Guid "N" form used by piano-roll provenance), not node
        /// instances from another window.
        /// </summary>
        public bool RegenerateWordsById(IEnumerable<string> wordIds, RegenerateTarget? target = null)
        {
            if (wordIds is null) return false;

            var vm = ChantFormControl.StructuralTimeline?.TimelineViewModel;
            var root = vm?.ChantSuiteRoot;
            if (root == null) return false;

            bool any = false;
            foreach (var id in wordIds)
            {
                var node = FindNodeById(root, id);
                if (node == null) continue;
                // Minting a NEW seed (not reusing the old one) is what makes regenerate
                // meaningful: it advances the stored state to a new deterministic point.
                node.NodeSeed = Services.ChantStudio.ChantSeedDerivation.MintNewSeed();
                any = true;
            }

            if (!any) return false;

            // "Save Asset" is the operation label that re-persists the recipe (with the
            // updated seed tree) so regenerate-from-recipe reproduces the new result.
            // The target (when supplied) makes it re-save in place to the loaded asset.
            if (!RunMelodyPipeline("Save Asset", target))
                return false;

            // Regenerated words are a structural edit the user must deliberately Save.
            MarkStructuralEditUnsaved();
            return true;
        }

        /// <summary>
        /// "Regeneration" (navigator node menu): mints a NEW seed on the node itself,
        /// prunes its children, and rebuilds the subtree structure from the new seed so
        /// the segmentation re-rolls and the child count may change. FinishTree only
        /// fills empty slots, so the prune is what allows re-segmentation;
        /// CompleteSubtreePreservingLayout then keeps the node's own duration.
        /// <para>
        /// Spine-lock model: a lock freezes the locked node's whole vertical spine — its
        /// ancestor chain up to the root AND its subtree down to the surface — while
        /// leaving other paths free. So regenerating this node is blocked when it sits on
        /// a locked spine: either a <b>locked ancestor-or-self</b> (this node is part of
        /// some lock's downward spine) or a <b>lock inside its subtree</b>. In that case
        /// it prompts (DialogLite confirm) so the user can cancel or explicitly override
        /// every affected lock. Boundary-aware joining around pinned nodes is the unbuilt
        /// ISS-034 work.
        /// </para>
        /// </summary>
        public bool RegenerateSubtreeFromNode(string nodeId, RegenerateTarget? target = null)
        {
            var vm = ChantFormControl.StructuralTimeline?.TimelineViewModel;
            var root = vm?.ChantSuiteRoot;
            if (root == null) return false;

            // Operate on the authoritative tree: drill the timeline up to the root first
            // (like delete does) so this is never blocked by the drill-path guard.
            vm!.DrillToRoot();

            var node = FindNodeById(root, nodeId);
            if (node == null) return false;

            // Re-rolling rewrites this node's subtree, so it must clear the drill-path
            // guard and (since the whole subtree changes) the spine-lock guard.
            if (!PassesRegenerateGuards(vm, root, node, checkLocks: true))
                return false;

            node.NodeSeed = Services.ChantStudio.ChantSeedDerivation.MintNewSeed();
            node.Children.Clear();
            vm.CompleteSubtreePreservingLayout(node, includeUserDefined: true);

            if (!RunMelodyPipeline("Save Asset", target))
                return false;

            // A regenerated subtree is a structural edit that the user must deliberately
            // Save (red Save Asset), same as a delete.
            MarkStructuralEditUnsaved();
            return true;
        }

        /// <summary>
        /// "Generate Missing": walks the subtree beneath <paramref name="nodeId"/> and
        /// completes everything that is missing or incomplete — empty/unbuilt branches
        /// AND deliberate holes (user-emptied phrase/word slots that were sounding as
        /// rests) — <em>except</em> locked spines, which are left frozen. Nothing that
        /// already has content is re-rolled (every existing node keeps its seed), so no
        /// lock-override prompt is needed. Holes are un-marked first so the completion
        /// pass (which otherwise skips holes) fills them back with generated material.
        /// Returns false with no change when there was nothing missing to complete.
        /// </summary>
        public bool GenerateMissingFromNode(string nodeId, RegenerateTarget? target = null)
        {
            var vm = ChantFormControl.StructuralTimeline?.TimelineViewModel;
            var root = vm?.ChantSuiteRoot;
            if (root == null) return false;

            // Operate on the authoritative tree: drill to root first so this isn't
            // blocked by the drill-path guard.
            vm!.DrillToRoot();

            var node = FindNodeById(root, nodeId);
            if (node == null) return false;

            // Drill-path guard only: completing empty branches still mutates Children,
            // but it never re-rolls existing (possibly locked) nodes — so no lock check.
            if (!PassesRegenerateGuards(vm, root, node, checkLocks: false))
                return false;

            // Un-mark holes so completion will fill them, but never on a locked spine
            // (a locked node freezes its whole subtree — its holes stay holes).
            int holesCleared = ClearHolesForGeneration(root, node);

            // Complete missing/incomplete structure, skipping locked spines entirely.
            int created = vm.CompleteSubtreePreservingLayout(node, includeUserDefined: true, skipLocked: true);

            if (created == 0 && holesCleared == 0)
            {
                MessageBoxLite.Show(
                    "Nothing to generate — this branch is already complete.",
                    "Generate Missing", this);
                return false;
            }

            if (!RunMelodyPipeline("Save Asset", target))
                return false;

            MarkStructuralEditUnsaved();
            return true;
        }

        /// <summary>
        /// Clears <see cref="ChantTimelineNode.IsHole"/> on every node in the subtree
        /// rooted at <paramref name="subtreeRoot"/> that is NOT on a locked spine, so a
        /// subsequent completion pass refills those holes. Holes under (or at) a lock are
        /// left intact. Returns the number of holes cleared.
        /// </summary>
        private static int ClearHolesForGeneration(ChantTimelineNode root, ChantTimelineNode subtreeRoot)
        {
            int cleared = 0;
            Walk(subtreeRoot);
            return cleared;

            void Walk(ChantTimelineNode n)
            {
                if (n.IsHole && !HasLockedAncestorOrSelf(root, n))
                {
                    n.IsHole = false;
                    cleared++;
                }
                foreach (var child in n.Children)
                    Walk(child);
            }
        }

        /// <summary>
        /// "Generate Children": (re)generates ONLY the node's immediate next level — its
        /// direct children's names/identities — and nothing deeper. A unit gets its
        /// phrases (but not their words); a phrase gets its words; the suite gets its
        /// chant units (but not their phrases). Mints a fresh seed on the node so the
        /// level re-rolls, drops any existing children, and rebuilds exactly one level
        /// (<c>maxDepth: 1</c>). Use Generate Missing or Regenerate (Entire Subtree) to
        /// fill the deeper levels afterward.
        /// </summary>
        public bool GenerateChildrenFromNode(string nodeId, RegenerateTarget? target = null)
        {
            var vm = ChantFormControl.StructuralTimeline?.TimelineViewModel;
            var root = vm?.ChantSuiteRoot;
            if (root == null) return false;

            // Operate on the authoritative tree: drill to root first so this isn't
            // blocked by the drill-path guard.
            vm!.DrillToRoot();

            var node = FindNodeById(root, nodeId);
            if (node == null) return false;

            // Words have no child level to generate.
            if (node is WordNode) return false;

            // Re-rolling this level changes content within the node's subtree, so the
            // same spine-lock rule as a full subtree re-roll applies.
            if (!PassesRegenerateGuards(vm, root, node, checkLocks: true))
                return false;

            // Fresh seed so the level genuinely re-rolls (rather than reproducing the
            // same children deterministically), then rebuild exactly one level deep.
            node.NodeSeed = Services.ChantStudio.ChantSeedDerivation.MintNewSeed();
            node.Children.Clear();
            vm.CompleteSubtreePreservingLayout(node, includeUserDefined: true, maxDepth: 1);

            // Structure-only edit: this deliberately leaves the new level's children
            // empty, so the suite is intentionally incomplete and must NOT be run
            // through the melody pipeline (its full-build gate would reject it). The
            // Navigator/timeline refresh shows the new level; the user fills it deeper
            // (Generate Missing / Generate Children) and saves when ready — same
            // structure-only treatment as a delete.
            MarkStructuralEditUnsaved();
            return true;
        }

        /// <summary>
        /// Shared pre-flight for the regenerate variants: refuses while the node is open
        /// in the Studio's drill path (mutating its Children would desync the live edit
        /// buffer), and — when <paramref name="checkLocks"/> is set — prompts for an
        /// explicit override when the node lies on a locked spine. Returns true to proceed.
        /// </summary>
        private bool PassesRegenerateGuards(
            StructuralTimelineViewModel vm,
            ChantTimelineNode root,
            ChantTimelineNode node,
            bool checkLocks)
        {
            // Re-rolling/completing rewrites node.Children. If the studio is currently
            // drilled into this node (or an ancestor) in the structural timeline, the
            // live edit buffer shadows that Children list — mutating it directly would
            // desync the view or orphan the user's edits. Refuse until they navigate up.
            if (vm.IsNodeOnActiveDrillPath(node))
            {
                MessageBoxLite.Show(
                    "This node is currently open in the Studio's structural timeline. " +
                    "Navigate back up to the Chant Suite (top) level before re-rolling its structure.",
                    "Regenerate", this);
                return false;
            }

            // Spine-lock check: a re-roll alters this node's subtree, so it must not touch
            // a locked spine. That is violated when a lock sits at-or-above this node (it
            // lies on that lock's frozen downward spine) or anywhere within its subtree.
            if (checkLocks && (HasLockedAncestorOrSelf(root, node) || DescendantsContainLock(node)))
            {
                bool overrideLocks = MessageBoxLite.ShowConfirmOverride(
                    "This node lies on a locked path. A lock freezes that node's whole spine — " +
                    "from the root down to the surface — and regenerating here would re-roll part " +
                    "of it.\n\n" +
                    "Cancel to leave the locks intact, or override to discard every lock on this " +
                    "node's path and regenerate the subtree from scratch.",
                    "Regenerate — locked path",
                    this,
                    overrideButtonText: "Override Locks & Regenerate",
                    cancelButtonText: "Cancel");

                if (!overrideLocks)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Deletes a structural node (and its subtree) addressed by its Navigator id.
        /// This is a structure edit only — it deliberately does NOT re-run the melody
        /// pipeline, which would reject the (now intentionally incomplete) suite via
        /// its full-build gate. The piano-roll surface regenerates on the next
        /// explicit Generate/Save; the Navigator and timeline update immediately.
        /// </summary>
        public bool DeleteTimelineNode(string nodeId)
        {
            var timeline = ChantFormControl.StructuralTimeline;
            if (timeline?.TimelineViewModel == null)
                return false;

            if (!timeline.DeleteNodeById(nodeId))
                return false;

            MarkStructuralEditUnsaved();
            return true;
        }

        /// <summary>
        /// Clears a structural node's children (the node itself stays) addressed by its
        /// Navigator id. Structure-only, with the same rationale as
        /// <see cref="DeleteTimelineNode"/>.
        /// </summary>
        public bool DeleteTimelineNodeChildren(string nodeId)
        {
            var timeline = ChantFormControl.StructuralTimeline;
            if (timeline?.TimelineViewModel == null)
                return false;

            if (!timeline.DeleteNodeChildrenById(nodeId))
                return false;

            MarkStructuralEditUnsaved();
            return true;
        }

        /// <summary>
        /// True while in-memory structural edits (e.g. a Navigator delete) have not been
        /// written back to the asset. Drives the red Save Asset highlight and the
        /// close-time warning. Set on a structural edit; cleared on a successful save
        /// (<see cref="RunMelodyPipeline"/>) or a Reset/Clear.
        /// </summary>
        public bool HasUnsavedStructuralChanges { get; private set; }

        /// <summary>
        /// Raised when the unsaved-structural-changes state flips. MainWindow subscribes
        /// to drive the red highlight on the piano-roll Save button.
        /// </summary>
        public event Action<bool>? StructuralDirtyChanged;

        private void MarkStructuralEditUnsaved()
        {
            if (HasUnsavedStructuralChanges)
                return;
            HasUnsavedStructuralChanges = true;
            StructuralDirtyChanged?.Invoke(true);
        }

        private void ClearStructuralEditUnsaved()
        {
            if (!HasUnsavedStructuralChanges)
                return;
            HasUnsavedStructuralChanges = false;
            StructuralDirtyChanged?.Invoke(false);
        }

        /// <summary>
        /// Commits pending in-memory structural edits (deletes / regenerations) by running
        /// the save pipeline and clearing the dirty state. Invoked by the piano-roll Save
        /// button. <paramref name="target"/> re-saves in place to the loaded asset.
        /// Returns true on a successful write.
        /// </summary>
        public bool SaveStructuralChanges(RegenerateTarget? target)
        {
            if (!RunMelodyPipeline("Save Asset", target))
                return false;
            ClearStructuralEditUnsaved();
            return true;
        }

        /// <summary>
        /// True when an asset with <paramref name="name"/> already exists in the registry
        /// the save would target. Covers the System library (the common case, including
        /// the Local→System fallback used when no composition is loaded).
        /// </summary>
        private bool AssetNameExists(string name, ResourceStorageScope scope)
        {
            if (string.IsNullOrWhiteSpace(name))
                return false;
            bool targetsSystem = scope is ResourceStorageScope.System or ResourceStorageScope.Both
                || (scope == ResourceStorageScope.Local && _composition == null);
            return targetsSystem && MelodyAssetManager.Instance.Get(name) != null;
        }

        /// <summary>
        /// The next free sequenced name for a colliding name: if <paramref name="name"/>
        /// already ends in "-N", continues from N+1; otherwise begins at "-2". Skips any
        /// names already taken in the target registry.
        /// </summary>
        private string NextAvailableSequencedName(string name, ResourceStorageScope scope)
        {
            string stem = name;
            int n = 2;
            var m = System.Text.RegularExpressions.Regex.Match(name, @"^(.*?)-(\d+)$");
            if (m.Success)
            {
                stem = m.Groups[1].Value;
                n = int.Parse(m.Groups[2].Value) + 1;
            }
            while (AssetNameExists($"{stem}-{n}", scope))
                n++;
            return $"{stem}-{n}";
        }

        /// <summary>
        /// True when any node strictly below <paramref name="node"/> is locked — i.e.
        /// a lock lives inside its subtree, which a structural re-roll would destroy.
        /// </summary>
        private static bool DescendantsContainLock(ChantTimelineNode node)
        {
            foreach (var child in node.Children)
                if (child.IsLocked || DescendantsContainLock(child))
                    return true;
            return false;
        }

        /// <summary>
        /// True when <paramref name="target"/> is itself locked or has a locked ancestor
        /// — i.e. it sits on the frozen downward spine of some lock at-or-above it.
        /// <see cref="ChantTimelineNode"/> has no parent pointer, so this walks down from
        /// <paramref name="root"/> carrying whether a lock was seen above.
        /// </summary>
        private static bool HasLockedAncestorOrSelf(ChantTimelineNode root, ChantTimelineNode target)
        {
            return Visit(root, lockedAbove: false);

            bool Visit(ChantTimelineNode n, bool lockedAbove)
            {
                bool lockedHere = lockedAbove || n.IsLocked;
                if (ReferenceEquals(n, target)) return lockedHere;
                foreach (var child in n.Children)
                    if (Visit(child, lockedHere)) return true;
                return false;
            }
        }

        /// <summary>
        /// Depth-first search of the live suite tree for a node whose <see cref="ChantTimelineNode.Id"/>
        /// matches the given Guid "N" string (the piano-roll provenance key).
        /// </summary>
        private static ChantTimelineNode? FindNodeById(ChantTimelineNode node, string? idN)
        {
            if (node == null || string.IsNullOrEmpty(idN)) return null;
            if (string.Equals(node.Id.ToString("N"), idN, System.StringComparison.OrdinalIgnoreCase))
                return node;
            foreach (var child in node.Children)
            {
                var found = FindNodeById(child, idN);
                if (found != null) return found;
            }
            return null;
        }

        private Models.Resources.Melodies.ChantGenerationRecipe BuildRecipe(
            ChantSuiteNode suiteNode,
            int seed,
            Services.Generators.GregorianChant.Structure.RhythmApproach approach,
            ViewModels.ChantStudio.ResourceStorageScope scope,
            string resourceTitle)
        {
            // Prefer the Form drawer's mode selection (the primary user-facing
            // combo). Fall back to the Mode/Framework editor's selection if the
            // user only changed the mode there.
            var formPreset = ChantFormControl?.SelectedFormModePreset
                as Services.Infrastructure.StochasticChant.UI.ModePresetCatalog.ModePresetItem;
            var editorPreset = WindowModeProfileEditor?.SelectedModePreset
                as Services.Infrastructure.StochasticChant.UI.ModePresetCatalog.ModePresetItem;
            string? presetName = (formPreset ?? editorPreset)?.DisplayName;

            var ts = ChantFormControl?.SelectedTimeSignature ?? new Models.TimeSignature(4, 4);
            return Services.ChantStudio.ChantGenerationRecipeService.Build(
                suiteNode,
                seed,
                approach,
                scope.ToString(),
                resourceTitle,
                presetName,
                StochasticGenerator?.CurrentConfig,
                ts.Numerator,
                ts.Denominator);
        }

        /// <summary>
        /// Hydrates the studio from an existing <see cref="Models.Resources.Melodies.MelodyAsset"/>
        /// by applying its recipe and recording the asset's
        /// <see cref="Models.Resources.Melodies.MelodyAsset.ResourceNameId"/> on
        /// <see cref="CurrentRecipeAssetId"/>. Used by the asset-editor entry path
        /// so the deletion bridge can close this studio when the loaded asset is
        /// removed from the system.
        /// </summary>
        public void ApplyRecipe(Models.Resources.Melodies.MelodyAsset asset)
        {
            if (asset?.Recipe == null) return;
            CurrentRecipeAssetId = asset.ResourceNameId;
            ApplyRecipe(asset.Recipe);
        }

        /// <summary>
        /// Rehydrates this studio window from a previously persisted recipe.
        /// Restores the cycle tree, seed, rhythm approach, mode preset, and
        /// stochastic generator configuration.
        /// <para>Recipe-only overload for paths that don't have the originating
        /// <see cref="Models.Resources.Melodies.MelodyAsset"/> in hand. Callers
        /// that DO have the asset should use <see cref="ApplyRecipe(Models.Resources.Melodies.MelodyAsset)"/>
        /// so <see cref="CurrentRecipeAssetId"/> is captured.</para>
        /// </summary>
        public void ApplyRecipe(Models.Resources.Melodies.ChantGenerationRecipe recipe)
        {
            if (recipe == null) return;

            ResourceStorageControl.ResourceTitle = recipe.CompositionNameId ?? string.Empty;
            ChantFormControl.CompositionNameId = recipe.CompositionNameId ?? string.Empty;

            // Restore the rhythm-allocator tuning captured at generation so that
            // regenerating from this recipe reproduces identical rhythm, even if
            // the global Solesmes/PseudoMetric tuning has since been changed via the
            // tuning dialogs. The allocators read these process-global statics.
            // Null on older recipes → keep whatever tuning is currently active.
            //
            // This must precede SelectedRhythmApproach below: the strict-vs-free
            // pseudo-metric dropdown reads the restored gradient realization to pick which
            // of the two pseudo-metric items to show, so the tuning has to be in place first.
            if (recipe.SolesmesRhythm != null)
            {
                Services.Generators.GregorianChant.Structure.SolesmesRhythmAllocator.Parameters = recipe.SolesmesRhythm;
                Dialogs.SolesmesRhythmTuningDialog.SuppressSessionRestore();
            }
            if (recipe.PseudoMetricRhythm != null)
            {
                Services.Generators.GregorianChant.Structure.PseudoMetricRhythmAllocator.Parameters = recipe.PseudoMetricRhythm;
                Dialogs.RhythmTuningDialog.SuppressSessionRestore();
            }
            if (recipe.SemiologicalRhythm != null)
            {
                Services.Generators.GregorianChant.Structure.SemiologicalRhythmAllocator.Parameters = recipe.SemiologicalRhythm;
                Dialogs.SemiologicalRhythmTuningDialog.SuppressSessionRestore();
            }
            // Repercussion (strophic) articulation — part of the seed-reproducibility
            // contract; null on legacy recipes → keep the current default.
            if (recipe.RepercussionArticulation != null)
            {
                Services.Generators.GregorianChant.Structure.RepercussionArticulationParameters.Current = recipe.RepercussionArticulation;
            }
            // D479: the crotchet reference; null on recipes saved before it → keep the current one.
            if (recipe.CrotchetMilliseconds is double crotchetMilliseconds)
            {
                Services.Generators.GregorianChant.ChantTempo.CrotchetMilliseconds = crotchetMilliseconds;
            }

            ChantFormControl.SelectedRhythmApproach = recipe.RhythmApproach;

            // Restore the meter so regeneration reproduces the same bar grid.
            if (recipe.TimeSignatureNumerator is int tsNum && recipe.TimeSignatureDenominator is int tsDen)
                ChantFormControl.SetTimeSignature(tsNum, tsDen);

            // The conjunct-dominance and repercussion dials are now suite-level
            // settings restored onto the suite node by ApplyToSuite below (with any
            // per-unit overrides), so there is no form-level dial to set here.

            var vm = ChantFormControl.StructuralTimeline?.TimelineViewModel;
            if (vm?.ChantSuiteRoot != null)
            {
                Services.ChantStudio.ChantGenerationRecipeService.ApplyToSuite(vm.ChantSuiteRoot, recipe);
                vm.Seed = recipe.Seed;
                // The recipe rehydration mutates the cycle's Children directly
                // (bypassing TimelineList), so the deep-structure projection
                // never sees a StructureChanged event. Force a projection refresh
                // so the navigator/tree shows the full restored hierarchy.
                vm.NotifyTreeRehydrated();
            }
            ShowSeed(recipe.Seed);
            ChantFormControl.ShowMeasuresAskedFor(recipe.WantedMeasures);
            _antiphonAwaitsItsLength = false;

            // Mode preset (best-effort). Newer recipes carry the preset display
            // name; older recipes may not, so fall back to the first Mode int
            // found anywhere in the snapshot tree; mode N maps directly to
            // ModePresetCatalog.All index N - 1.
            var preset = Services.ChantStudio.ChantGenerationRecipeService.ResolveModePreset(recipe.ModePresetName);
            if (preset == null)
            {
                int? modeNumber = FindFirstModeInSnapshot(recipe.Suite);
                if (modeNumber >= 1 && modeNumber <= Services.Infrastructure.StochasticChant.UI.ModePresetCatalog.All.Count)
                {
                    preset = Services.Infrastructure.StochasticChant.UI.ModePresetCatalog.All[modeNumber.Value - 1];
                }
            }
            if (preset != null)
            {
                ChantFormControl.SelectedFormModePreset = preset;
                if (WindowModeProfileEditor != null)
                    WindowModeProfileEditor.SelectedModePreset = preset;
            }

            // Stochastic config
            if (recipe.Stochastic != null && StochasticGenerator != null)
            {
                StochasticGenerator.ApplyConfig(recipe.Stochastic);
            }

            // D489 first amendment: the generator version carries its participating tones;
            // restored whole (a recipe saved before them has none), and the pane shows them.
            Services.Generators.GregorianChant.Modal.ModeParticipatingTones.Restore(recipe.ParticipatingTones);
            WindowModeProfileEditor?.ShowParticipatingTones();

            RefreshAssetActionAvailability();
        }

        /// <summary>
        /// Walks a snapshot tree depth-first and returns the first non-null
        /// <c>Mode</c> integer encountered (the cycle root, or any descendant
        /// chant unit / phrase / word). Used as a fallback when a recipe was
        /// saved without an explicit ModePresetName.
        /// </summary>
        private static int? FindFirstModeInSnapshot(
            Models.Resources.Melodies.ChantTimelineNodeSnapshot? snap)
        {
            if (snap == null) return null;
            if (snap.Mode.HasValue) return snap.Mode;
            foreach (var child in snap.Children)
            {
                var m = FindFirstModeInSnapshot(child);
                if (m.HasValue) return m;
            }
            return null;
        }
    }
}
