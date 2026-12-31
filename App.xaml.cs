using System.Configuration;
using System.Data;
using System.Windows;
using Zylafaun.Diagnostics;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.GregorianChant.Ductus;
using Zylafaun.Services.Infrastructure;
using Zylafaun.Services.Native;
using Zylafaun.Services.Settings;
using Zylafaun.Views;
using Zylafaun.Views.Assets;
using Zylafaun.Views.Dialogs;

namespace Zylafaun
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        /// <summary>
        /// True for a TEST COPY: a copy of the program that a Claude session starts to check
        /// its own work, given <c>--test-copy</c> on its command line (D417, his order
        /// 2026-10-30). A test copy never takes the keyboard — its main window opens without
        /// being activated and never brings itself to the front — so his typing in another
        /// program carries on while it runs. Its windows still open where they would.
        /// </summary>
        public static bool IsTestCopy { get; private set; }

        /// <summary>
        /// A composition or MIDI file a test copy opens once its main window has loaded,
        /// given as <c>--open "path"</c> (D417), so a check can run on a piece without
        /// anything typed into the Open dialog. Ignored without <c>--test-copy</c>.
        /// </summary>
        public static string? TestCopyOpenPath { get; private set; }

        /// <summary>
        /// A file named on the command line by itself, as Windows names the file when a
        /// composition is opened by a double click (D510). Opened once the main window has
        /// loaded; in a later copy under the one-copy rule, handed to the running copy instead.
        /// </summary>
        public static string? LaunchFilePath { get; private set; }

        /// <summary>
        /// D510: this copy's claim to be the only one running, while the one-copy rule applies;
        /// null otherwise. Its <see cref="SingleCopyGuard.Summoned"/> is answered by the main
        /// window.
        /// </summary>
        public static SingleCopyGuard? OneCopyClaim { get; private set; }

        /// <summary>
        /// D510: the one-copy rule applies to the released build always. A development build
        /// (Debug) lets as many copies run as he starts — one per branch, and the test copies —
        /// unless the environment variable <c>ZYLAFAUN_ONE_COPY</c> is <c>1</c>, which is how
        /// the rule is checked here.
        /// </summary>
        private static bool OneCopyRuleApplies()
        {
#if DEBUG
            return Environment.GetEnvironmentVariable("ZYLAFAUN_ONE_COPY") == "1";
#else
            return true;
#endif
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            StartupLogger.Log("App.OnStartup entered");

            for (int i = 0; i < e.Args.Length; i++)
            {
                if (string.Equals(e.Args[i], "--test-copy", StringComparison.OrdinalIgnoreCase))
                    IsTestCopy = true;
                else if (string.Equals(e.Args[i], "--open", StringComparison.OrdinalIgnoreCase) && i + 1 < e.Args.Length)
                    TestCopyOpenPath = e.Args[++i];
                else if (!e.Args[i].StartsWith("--", StringComparison.Ordinal) && LaunchFilePath == null)
                    LaunchFilePath = e.Args[i];
            }
            if (!IsTestCopy) TestCopyOpenPath = null;
            if (LaunchFilePath != null)
            {
                try { LaunchFilePath = System.IO.Path.GetFullPath(LaunchFilePath); } catch { }
            }

            // D600: speeded-up code, set in the Inspector. Where the program file does not
            // agree with the setting it is set, and the program started once more; this copy
            // ends here, before anything else is set up.
            if (SpeededUpCode.StartAgainIfNeeded(
                () => new SharedSettingsStore().Load().SpeededUpCode, IsTestCopy, e.Args, StartupLogger.Log))
            {
                Environment.Exit(0);
                return;
            }

            // D510: one copy at a time. A later copy hands the running one its file, if it
            // was given one, and ends here, before anything else is set up.
            if (OneCopyRuleApplies())
            {
                string name = SingleCopyGuard.NameForThisAccount();
                OneCopyClaim = SingleCopyGuard.TryClaim(name);
                if (OneCopyClaim == null)
                {
                    bool handed = SingleCopyGuard.HandToRunningCopy(name, TestCopyOpenPath ?? LaunchFilePath);
                    StartupLogger.Log($"One-copy rule (D510): a copy is already running; handed it {(TestCopyOpenPath ?? LaunchFilePath) ?? "nothing"} ({(handed ? "reached" : "NOT reached")}); this copy ends.");
                    Environment.Exit(0);
                    return;
                }
                StartupLogger.Log("One-copy rule (D510): this copy is the one running.");
            }

            // D490: menus drop from their heading's left side and submenus open on the
            // right, whatever Windows' right-handed menu setting says.
            MenusOpenRightward.Install();
            if (IsTestCopy)
            {
                StartupLogger.Log($"Test copy (D417): never takes the keyboard; open at start: {TestCopyOpenPath ?? "nothing"}");
                TestCopyKeyboardGuard.Start();
            }

#if DEBUG
            // Surface WPF binding failures as exceptions. Binding errors are
            // silent at runtime by default (e.g. an unbound {Binding Seed}
            // simply leaves a TextBox empty), which lets removed DataContexts
            // or renamed properties orphan a control without anyone noticing.
            // A throwing listener turns any such failure into an immediate,
            // debuggable crash. Debug build only.
            System.Diagnostics.PresentationTraceSources.Refresh();
            System.Diagnostics.PresentationTraceSources.DataBindingSource.Listeners.Add(
                new ThrowOnBindingErrorTraceListener());
            System.Diagnostics.PresentationTraceSources.DataBindingSource.Switch.Level =
                System.Diagnostics.SourceLevels.Warning;
#endif

            // D175: the `k` key opens the keypad on every surface that can use one. One
            // class handler on Window covers the main window and every dialog alike; what
            // decides whether a press does anything is whether a keypad host is reachable
            // from where the keyboard is, not a list of windows.
            Views.Controls.KeypadShortcut.Register();

            // D579: Space and Ctrl answered by what is under the pointer, whichever window has
            // the keyboard.
            Views.Controls.PointerPlaceKeys.Register();
            // D384 ninth amendment: Ctrl+C and Ctrl+V in the piano roll, heard the same way.
            Views.Controls.RollCopyKeys.Register();
            // D603: Z turns the help cards off and on for what is under the pointer.
            Views.Controls.HelpCardsKey.Register();
            // First amendment: the pointer brought back over the lanes or the score takes the
            // keyboard back from another program; a test copy never takes it (D417).
            if (!IsTestCopy) Views.Controls.PointerTakesKeyboard.Register(this);

            AppDomain.CurrentDomain.UnhandledException += (_, args) =>
                StartupLogger.Log("AppDomain.UnhandledException: " + args.ExceptionObject);

            DispatcherUnhandledException += (_, args) =>
            {
                // WPF's tooltip service asking a closed window where the pointer is (D482 first
                // amendment, met when a view moves between windows with a tooltip of its open):
                // the tooltip is dismissed, which ends the fault, and the program carries on.
                if (Views.ToolTipDismissal.IsStaleSafeAreaFault(args.Exception))
                {
                    StartupLogger.Log("Recovered from WPF's tooltip fault (Invalid window handle in the tooltip safe area); the tooltip was dismissed: " + args.Exception.Message);
                    Views.ToolTipDismissal.DismissAll();
                    args.Handled = true;
                    return;
                }
                StartupLogger.Log("DispatcherUnhandledException: " + args.Exception);
                // TEMPORARY (2026-10-30): the docking arrangement at the crash (DockingActionTrace).
                (MainWindow as Views.MainWindow)?.TraceDockingState("AT THE CRASH");
            };

            System.Windows.Forms.Application.ThreadException += (_, args) =>
                StartupLogger.Log("WinForms ThreadException: " + args.Exception);

            AppDomain.CurrentDomain.ProcessExit += (_, __) =>
                StartupLogger.Log("ProcessExit event");

            try
            {
                FluidsynthNativeBootstrapper.Initialize();
                StartupLogger.Log("FluidSynth bootstrap completed");
            }
            catch (Exception ex)
            {
                StartupLogger.Log("FluidSynth bootstrap failed: " + ex);
                CopyableErrorDialog.Show(owner: null, title: "FluidSynth initialization failed", exception: ex);
            }

            // Seed the Ductus pipeline runtime switch from persisted settings.
            // The dialog also writes through to DuctusPipelineSwitch.Active on save,
            // so toggling the checkbox takes effect without an app restart.
            try
            {
                DuctusPipelineSwitch.InitializeFrom(new SharedSettingsStore().Load());
                StartupLogger.Log($"DuctusPipelineSwitch.Active = {DuctusPipelineSwitch.Active}");
            }
            catch (Exception ex)
            {
                StartupLogger.Log("DuctusPipelineSwitch initialization failed: " + ex);
            }

            RegisterAssetEditors();

            // Files saved under names the program no longer uses (his rule, 2026-11-20;
            // Services/Serialization/OlderSavedNames). Before any store reads them: a box
            // says what was found and how many saved things it touches, and rewrites them
            // at his word. He answers before the program goes on, since a copy that
            // started without them would show an empty library. A test copy never asks
            // (D417); its stores do not read such a file and do not write over it.
            if (!IsTestCopy && !ContinueWithOlderSavedNames())
            {
                StartupLogger.Log("Closing at his word: files saved under older names were not rewritten.");
                Shutdown();
                return;
            }

            // The System palettes saved while a palette could hold assets (D252 sixteenth
            // amendment, 2026-12-13): their rhythms and cells become attributes, once,
            // before any store reads the file. A test copy leaves his files alone (D417).
            if (!IsTestCopy) ConvertPalettesHoldingAssets();

            // The style library (ruling C155, 2026-11-24): the values he changed in
            // his styles are read from their file before anything composes, so that
            // every piece is written with the values in force. A test copy reads the
            // file and never writes it (D417). A file that cannot be read is left as
            // it is; the Style Library window says so.
            // The user's own figures before them: the styles hold their weights by name.
            Services.Styles.EnteredFigureLibrary.Current.LoadFrom(
                Services.Styles.EnteredFigureLibrary.DefaultFilePath, mayWrite: !IsTestCopy);
            if (Services.Styles.EnteredFigureLibrary.Current.FileNotRead is { } figuresNotRead)
                StartupLogger.Log("Entered figures: the file could not be read and is left as it is: " + figuresNotRead);
            Services.Styles.StyleLibrary.Current.LoadFrom(
                Services.Styles.StyleLibrary.DefaultFilePath, mayWrite: !IsTestCopy);
            StartupLogger.Log(
                Services.Styles.StyleLibrary.Current.FileNotRead is { } notRead
                    ? "Style library: the file could not be read and is left as it is: " + notRead
                    : $"Style library: read; values this copy could not read: {Services.Styles.StyleLibrary.Current.UnreadCount}.");

            base.OnStartup(e);
            StartupLogger.Log("base.OnStartup returned");

            // Hang catcher (Diagnostics/HangWatchdog.cs): writes a process dump if the
            // UI thread wedges, so a freeze leaves a diagnosable fingerprint instead of
            // a silent log. DISCONNECTED 2026-07-04 — the piano-roll play/stop hang
            // (ChannelSetHost chronon-width scaling, fixed 2026-07-04) is believed
            // gone for good. To reconnect, uncomment the next line.
            // HangWatchdog.Start(Dispatcher);
        }

        /// <summary>
        /// Makes attributes of the assets his saved System palettes still hold
        /// (<see cref="Services.Palettes.SavedPaletteConversion"/>). A failure is logged and
        /// the program goes on; the copies made first hold what was there.
        /// </summary>
        private static void ConvertPalettesHoldingAssets()
        {
            try
            {
                var outcome = Services.Palettes.SavedPaletteConversion.ConvertFile(
                    Services.PaletteAssetRegistry.AssetsFilePath,
                    Services.SystemAttributeLibrary.LibraryFilePath,
                    Services.SystemAttributeLibrary.Instance,
                    Services.AssetAttributes.TryFind);
                if (outcome is null) return;

                StartupLogger.Log($"Palettes holding assets: {outcome.Buttons} button(s) on {outcome.Palettes} "
                    + "System palette(s) now stand for attributes; both files were copied first."
                    + (outcome.NotFound.Count > 0 ? " Not found: " + string.Join("; ", outcome.NotFound) : ""));
            }
            catch (Exception ex)
            {
                StartupLogger.Log("Palettes holding assets: not converted: " + ex);
            }
        }

        /// <summary>
        /// His rule of 2026-11-20: the program is not kept compatible with files he
        /// saved under names it no longer uses; it warns him what he is about to do,
        /// with a count of the files and saved things touched. Where the files the
        /// program reads at its start hold older names, a box lists them with their
        /// counts and offers two answers: rewrite them under today's names, or close
        /// this copy and leave them as they are. Returns false when the program is to
        /// close. With nothing found it asks nothing.
        /// </summary>
        private bool ContinueWithOlderSavedNames()
        {
            IReadOnlyList<Services.Serialization.OlderSavedNames.AffectedFile> affected;
            try
            {
                affected = Services.Serialization.OlderSavedNames.Scan(
                    Services.Serialization.OlderSavedNames.LiveFiles());
            }
            catch (Exception ex)
            {
                StartupLogger.Log("Older saved names: the files could not be looked at: " + ex);
                return true;
            }
            if (affected.Count == 0) return true;

            StartupLogger.Log("Older saved names found: "
                + string.Join("; ", affected.Select(f => $"{f.Count} {f.What} in {f.Path}")));

            // A box shown before the main window is the program's only window; its
            // closing would otherwise end the program whichever answer was given.
            var shutdownMode = ShutdownMode;
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                bool rewrite = MessageBoxLite.ShowConfirmOverride(
                    Services.Serialization.OlderSavedNames.Describe(affected),
                    "Saved under older names", owner: null,
                    overrideButtonText: "Rewrite them", cancelButtonText: "Close Zylafaun");
                if (!rewrite) return false;

                int done = Services.Serialization.OlderSavedNames.RewriteFiles(affected, out var failures);
                StartupLogger.Log($"Older saved names: {done} of {affected.Count} file(s) rewritten at his word.");
                if (failures.Count == 0) return true;

                StartupLogger.Log("Older saved names: not rewritten: " + string.Join("; ", failures));
                MessageBoxLite.Show(
                    "These files could not be rewritten and stay as they were:" + Environment.NewLine + Environment.NewLine
                    + string.Join(Environment.NewLine, failures) + Environment.NewLine + Environment.NewLine
                    + "Zylafaun closes.",
                    "Saved under older names", owner: null);
                return false;
            }
            finally
            {
                ShutdownMode = shutdownMode;
            }
        }

        /// <summary>
        /// Wires asset EditorKey tokens to concrete editor factories. Keeps
        /// model classes free of any WPF / dialog references.
        /// </summary>
        private static void RegisterAssetEditors()
        {
            AssetEditorRegistry.Register("Meter", (owner, asset) =>
            {
                if (asset is not ZyMeter meter) return false;
                var dialog = new MeterAccentDialog(
                    existing: meter.Signature,
                    existingBeatMap: meter.BeatMap,
                    meterId: meter.Id,
                    meterLabel: meter.Label)
                {
                    Owner = owner
                };
                return dialog.ShowDialog() == true;
            });

            AssetEditorRegistry.Register("Melody", (owner, asset) =>
            {
                if (asset is not MelodyAsset melody) return false;

                // A chant of the Byzantine studio (D580): its notes in the piano roll, and the
                // studio opened on it and put in the lane at the roll's right, as below.
                if (melody.ByzantineRecipe != null && owner is MainWindow mainWindow)
                {
                    var byzantine = mainWindow.OpenByzantineChantStudio();
                    if (byzantine?.OpenAsset(melody) == true)
                        MinimizedDialogManager.Minimize(byzantine, byzantine.DialogTitle);
                    AssetExplorer.RaiseMelodyEditRequest(melody);
                    mainWindow.RevealGeneratedAssetTree();   // D582: its tree, linked to the roll's notes
                    return true;
                }

                // Parameterized melody (carries a ChantGenerationRecipe): open the
                // Diatonic Modal Monophony Studio and rehydrate it from the recipe so the user
                // can tweak inputs and re-save deterministically.
                if (melody.Recipe != null)
                {
                    var studio = DiatonicModalMonophonyStudioWindow.ShowOrActivate(owner);
                    // Pass the asset (not just its recipe) so the studio captures
                    // CurrentRecipeAssetId — this is what the asset-deletion
                    // bridge in MainWindow uses to recognize that this studio
                    // session is bound to the asset and should be closed when
                    // that asset is deleted.
                    studio.ApplyRecipe(melody);

                    // Load the already-generated melody into the piano roll so
                    // the user sees the existing notes.
                    AssetExplorer.RaiseMelodyEditRequest(melody);

                    // Open the Navigator on the asset's structural tree and light
                    // the piano roll's tree button so the tree shows its
                    // relationship to the piano-roll notes. (Reads the tree the
                    // studio just built from the recipe; the studio is still
                    // alive after parking below, so this resolves fine.)
                    (owner as MainWindow)?.RevealGeneratedAssetTree();

                    // Rather than leave the generator popped up as a dialog, park
                    // it in the piano roll's vertical lane (the "Diatonic Modal Monophony
                    // Studio" label). Clicking that label brings it forward.
                    MinimizedDialogManager.Minimize(studio, studio.DialogTitle);
                    return true;
                }

                // Plain melody "edit" is "open in piano roll" — dispatched via the
                // AssetExplorer's static request hook so any live explorer
                // forwards it to its AssetViewRequested event.
                AssetExplorer.RaiseMelodyEditRequest(melody);
                return true;
            });

            AssetEditorRegistry.Register("Rhythm", (owner, asset) =>
            {
                if (asset is not Zylafaun.Models.Resources.Rhythms.RhythmAsset rhythm) return false;
                var studio = RhythmStudioWindow.ShowOrActivate(owner);
                studio.LoadAsset(rhythm);
                return true;
            });

            AssetEditorRegistry.Register("HarmonicAnalyzer", (owner, asset) =>
            {
                if (asset is not Zylafaun.Services.Analysis.Harmony.DissonanceProfile analyzer) return false;
                var studio = new Zylafaun.Views.Dialogs.HarmonicAnalyzerStudioWindow(analyzer) { Owner = owner };
                studio.ShowDialog();
                return true;
            });

            // A palette listed in the Assets panel reopens in the Palette Creation
            // Studio (D252), which edits a copy and writes the saved palette back
            // only on Save. A Local palette resolves in the open composition, which
            // the main window knows; the owner is normally that window, and the
            // application's main window stands in when the panel is floating.
            AssetEditorRegistry.Register(Zylafaun.Models.Palettes.PaletteDefinition.PaletteEditorKey, (owner, asset) =>
            {
                if (asset is not Zylafaun.Models.Palettes.PaletteDefinition palette) return false;
                var main = owner as Zylafaun.Views.MainWindow
                    ?? Application.Current?.MainWindow as Zylafaun.Views.MainWindow;
                return Zylafaun.Views.Dialogs.PaletteCreationStudioDialog.OpenForEditing(
                    owner, () => main?.OpenComposition, palette);
            });
        }

        protected override void OnExit(ExitEventArgs e)
        {
            StartupLogger.Log($"App.OnExit: {e.ApplicationExitCode}");
            try { OneCopyClaim?.Dispose(); } catch { }   // D510: the next copy may start
            // Close the MIDI devices (D281) so the driver handles are released and
            // no callback thread outlives the app (cf. the ISS-194 signature).
            try { Services.Midi.MidiInputService.Instance.Close(); } catch { }
            try { Services.Midi.MidiOutputService.Instance.Close(); } catch { }
            // Close the plugin instrument (D611) while the program still runs, so its own
            // threads end before the process does.
            try { Services.Playback.PluginInstrumentOutput.Instance.Unload(); } catch { }
            base.OnExit(e);
        }
    }

#if DEBUG
    /// <summary>
    /// Trace listener that turns WPF data-binding warnings/errors into
    /// thrown exceptions so silent binding failures (e.g. an orphaned
    /// {Binding Foo} resolving to nothing) become immediate, debuggable
    /// crashes instead of invisible UI degradation. Debug build only.
    /// </summary>
    internal sealed class ThrowOnBindingErrorTraceListener : System.Diagnostics.TraceListener
    {
        public override void Write(string? message) { }

        public override void WriteLine(string? message)
        {
            // PresentationTraceSources emits a single multi-line WriteLine
            // per binding failure. Persist to the startup log first so the
            // failure is recoverable even if the app exits before a human
            // can read the debugger break, then throw so the debugger
            // breaks at the failing UI element with the full WPF
            // diagnostic intact.
            try { StartupLogger.Log("WPF binding failure: " + message); } catch { }

            // Filter out the "Cannot find governing FrameworkElement" family.
            // These come from Freezable targets (e.g., GeometryDrawing.Brush)
            // inside third-party themes/resource dictionaries (AvalonDock,
            // etc.) where a Freezable has no DataContext to inherit. They
            // are harmless at runtime and impossible to fix without forking
            // the offending theme. We still log them above for forensics,
            // but we do not throw, since they swamp legitimate path/source
            // errors that this listener exists to catch.
            if (message != null && message.Contains(
                    "Cannot find governing FrameworkElement",
                    StringComparison.Ordinal))
            {
                return;
            }

            // MenuItem-in-popup noise: the default MenuItem style binds
            // HorizontalContentAlignment / VerticalContentAlignment via
            // RelativeSource FindAncestor to its ItemsControl. When a
            // MenuItem lives in a Popup/ContextMenu the visual tree is
            // detached and the ancestor lookup fails. Harmless WPF
            // framework noise — emitted by any ContextMenu (e.g.
            // AvalonDock's document-pane overflow menu, which was tearing
            // the app down on click).
            if (message != null
                && message.Contains("RelativeSource FindAncestor", StringComparison.Ordinal)
                && message.Contains("ItemsControl", StringComparison.Ordinal)
                && (message.Contains("HorizontalContentAlignment", StringComparison.Ordinal)
                    || message.Contains("VerticalContentAlignment", StringComparison.Ordinal)))
            {
                return;
            }

            throw new InvalidOperationException(
                "WPF binding failure (debug-only throwing listener):\n" + message);
        }
    }
#endif
}
