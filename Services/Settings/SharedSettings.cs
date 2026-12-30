using System.Collections.Generic;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Services.Settings
{
    /// <summary>
    /// A MessageBoxLite informational notice the user has suppressed via
    /// "don't show again". <see cref="Title"/> is kept so a future restore UI can
    /// present a human-readable list without a separate key→label registry.
    /// </summary>
    public sealed class SuppressedInfoDialog
    {
        public string Key { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
    }

    public sealed class SharedSettings
    {
        public string? DefaultSoundfontPath { get; set; }

        public int DefaultProgram { get; set; } = 0;

        public int DefaultVelocity { get; set; } = 80;

        /// <summary>
        /// The velocity ceiling handed to a NEWLY CREATED composition (ruling D136
        /// first amendment). A note carrying an aftertouch curve is struck at its
        /// composition's ceiling and the curve pulls the level down from there, so
        /// the ceiling is both the top of the curve's range and the room it has to
        /// rise: 100 gives 4.1 dB above the note's own level, 80 gives 8.0, 64 gives
        /// 11.9.
        ///
        /// <para>Changing this does NOT reach a composition that already exists —
        /// each one carries its own value, saved and reloaded with it.</para>
        /// </summary>
        public int NewCompositionVelocityCeiling { get; set; } = 100;

        public int ChantBasePitch { get; set; } = 60;

        public int ChantNoteDurationMs { get; set; } = 500;

        public string? ChantSoundfontPath { get; set; }

        public int ChantProgram { get; set; } = 52;

        public PlaybackBackend PlaybackBackend { get; set; } = PlaybackBackend.Auto;

        // ── MIDI devices (ruling D281, 2026-09-04) ──
        // Stored by NAME, not index — the device list shifts as hardware plugs and
        // unplugs, and a name that is absent at startup simply leaves that side
        // closed. Null (every settings.json written before 2026-09-04) means no
        // device chosen. These are application preferences — machine-local — while
        // the two output TOGGLES are composition data (D281 item 1). Chosen in the
        // Audio/MIDI dialog; applied at startup and on that dialog's OK.

        private List<string?> _midiOutputDeviceNames = new();

        /// <summary>
        /// The MIDI output devices, one name for each of the three output ports (D281
        /// fourth and seventh amendments). The entry at index 0 is the device of MIDI
        /// out port 1, which carries the staves with MIDI numbers 1 to 16; index 1 is
        /// port 2 (17 to 32); index 2 is port 3 (33 to 48). A null entry, or a list too
        /// short to hold the port's entry, means that port has no device. Read one port
        /// with <see cref="MidiOutputDeviceNameOf"/> and write one with
        /// <see cref="SetMidiOutputDeviceName"/>.
        ///
        /// <para>A settings.json that holds no such key, or holds null for it, loads as
        /// an empty list: no port has a device. The single name written before
        /// 2026-12-01 under the key "MidiOutputDeviceName" is not read (ruling
        /// D537).</para>
        /// </summary>
        public List<string?> MidiOutputDeviceNames
        {
            get => _midiOutputDeviceNames;
            set => _midiOutputDeviceNames = value ?? new List<string?>();
        }

        /// <summary>
        /// The device name saved for MIDI out <paramref name="port"/> (0 to 2, where 0
        /// is the port shown as "MIDI out port 1"), or null when that port has no
        /// device: the port is outside 0 to 2, the list is too short to hold its
        /// entry, or the entry is null or blank.
        /// </summary>
        public string? MidiOutputDeviceNameOf(int port)
        {
            if (port < 0 || port >= Midi.MidiChannelRouting.PortCount || port >= MidiOutputDeviceNames.Count)
                return null;
            var name = MidiOutputDeviceNames[port];
            return string.IsNullOrWhiteSpace(name) ? null : name;
        }

        /// <summary>
        /// Saves <paramref name="name"/> as the device of MIDI out
        /// <paramref name="port"/> (0 to 2); null or blank saves that the port has no
        /// device. The list is first lengthened to one entry per port, so the other
        /// ports keep the names they have. A port outside 0 to 2 changes nothing.
        /// </summary>
        public void SetMidiOutputDeviceName(int port, string? name)
        {
            if (port < 0 || port >= Midi.MidiChannelRouting.PortCount)
                return;
            while (MidiOutputDeviceNames.Count < Midi.MidiChannelRouting.PortCount)
                MidiOutputDeviceNames.Add(null);
            MidiOutputDeviceNames[port] = string.IsNullOrWhiteSpace(name) ? null : name;
        }

        /// <summary>The MIDI input device listened to. What arrives is logged and surfaced only (ISS-223).</summary>
        public string? MidiInputDeviceName { get; set; }

        /// <summary>
        /// How loud the recording click is, in steps of 0 (silent) to 10 (ruling D337);
        /// 5 is the level the click was built at. Set from the Softer and Louder keys
        /// of the keypad's MIDI page. A settings.json written before 2026-10-06
        /// carries no such key and takes the default 5.
        /// </summary>
        public int RecordClickLevel { get; set; } = 5;

        /// <summary>
        /// Which of the Audio/MIDI dialog's two drop bars was open when the
        /// dialog last closed: "Audio", "MIDI", or "None" (the user closed the
        /// open one, leaving both shut). Null — every settings.json from before
        /// the bars existed — means the dialog has never been configured and
        /// opens with the Audio bar open, the D281 second amendment's first-time
        /// state. Written on every close of the dialog, OK or not: it is window
        /// configuration, like the transport's saved position.
        /// </summary>
        public string? AudioMidiDialogOpenBar { get; set; }

        /// <summary>
        /// The plugin preset file chosen in the Plugin Patch Picker (Settings menu),
        /// an absolute path to a file in the plugin's native preset format — for
        /// Surge XT an .fxp. Null means no choice has been made and plugin renders
        /// use the plugin's startup patch. An application preference, not
        /// composition data (his ruling 2026-08-25, the plan's option 1c).
        /// </summary>
        public string? PluginPatchPath { get; set; }

        /// <summary>
        /// The plugin instrument of the Plugin playback output (ruling D611): the full path
        /// of a VST3 plugin on this computer, chosen in the Audio/MIDI dialog's "Plugin
        /// instrument" list. Null means none is chosen. An application preference, never
        /// composition data: another user may not have the plugin. A composition holds only
        /// whether it plays through the plugin (its Plugin output toggle).
        /// </summary>
        public string? PluginInstrumentPath { get; set; }

        // ── Sounding stops (his ruling of 2026-08-10) ──
        // Three sample sets, a closed set: the 8' Diapason, the 4' Diapason, and a
        // piano. Each turns on and off on its own, and they normally sound TOGETHER.
        // The 8' is the REFERENCE and deliberately has no level field — the other two
        // are balanced against it, which is why only they carry one. Levels are plain
        // multipliers in 0.0-1.0, where 1.0 is the soundfont's own natural level.
        //
        // These are application preferences, not composition data: a saved composition
        // does not record which stops were drawn, and opens with whatever is set here.
        //
        // The 8' stop's file is DefaultSoundfontPath when that is set, so the existing
        // path box still points the base stop at any soundfont; the 4' resolves the
        // shipped file by name. Settings files written before 2026-08-10 carry none of
        // these keys and take the defaults below: the 8' and 4' on, the piano off.
        public bool Diapason8Enabled { get; set; } = true;

        public bool Diapason4Enabled { get; set; } = true;

        // 0.90 is measured, not guessed. Rendering both fonts through FluidSynth at
        // the app's own synth.gain of 0.5: on one note the 8' is 0.1480 RMS and the
        // 4' 0.1582, and on a six-note chord 0.5853 against 0.6458 — so the level
        // that makes them equally loud is 0.935 on the note and 0.906 on the chord.
        // 0.90 sits at that measured match.
        //
        // RMS is the basis, NOT peak amplitude: the 4' has the brighter attack, so
        // its peak runs well above the 8's (0.5353 against 0.4060 on one note) while
        // its sustained loudness is barely 7% higher. Matching peaks would have put
        // the 4' far too quiet.
        //
        // Whether a 4' should in fact sit BELOW the 8' in a chorus is the user's ear
        // to decide; this default only starts the two at equal measured loudness.
        public double Diapason4Level { get; set; } = 0.90;

        /// <summary>
        /// How loud the stops are AFTER being added together — the height of the whole
        /// mix, and the only level that governs the 8' Diapason, which has no level of
        /// its own. Added 2026-08-10 on his report that "the distortion is awful".
        ///
        /// <para>Why it is needed, and why 0.30. Each stop is generated at a level
        /// suited to ONE note, so several notes sounding at once add up past what the
        /// sound card can carry. Measured on the 8' and 4' sounding together at
        /// velocity 100, the summed peak is 0.616 for one voice, 0.955 for two, 1.245
        /// for three, 1.635 for four, 2.556 for six and 3.003 for eight — so the level
        /// that just fits is 1.62, 1.05, 0.80, 0.61, 0.39 and 0.33 respectively.
        ///
        /// 0.30 is clean through EIGHT voices at velocity 100 (the D136 ceiling a new
        /// composition is struck at) and through six voices at the full 127. The one
        /// measured case still over is eight voices at 127, which reaches 1.12; the
        /// output clamp catches that, and the slider is there for anyone who wants
        /// headroom for it.</para>
        ///
        /// <para>This was NOT introduced by the 8'+4' registration: the 8' alone at six
        /// voices already peaked at 1.589, well past full scale (ISS-145). Adding the
        /// 4' made an existing problem plainly audible.</para>
        /// </summary>
        public double MasterLevel { get; set; } = 0.30;

        public bool PianoEnabled { get; set; } = false;

        public double PianoLevel { get; set; } = 1.0;

        /// <summary>
        /// Full path to the piano soundfont. Null until the user picks one, which is
        /// why <see cref="PianoEnabled"/> defaults to false: there is nothing to sound.
        /// </summary>
        public string? PianoSoundfontPath { get; set; }

        // ── Reverb ──
        // Backend-agnostic perceptual axes (see Services.Playback.ReverbSettings /
        // IReverbController). Today they drive FluidSynth's built-in reverb; the
        // same fields can drive a convolution reverb later. Defaults are a roomy
        // "stone church" fit for organ/chant. Existing settings.json files missing
        // these keys deserialize to these defaults.
        public bool ReverbEnabled { get; set; } = true;
        public double ReverbSize { get; set; } = 0.6;
        public double ReverbDamping { get; set; } = 0.3;
        public double ReverbWidth { get; set; } = 1.0;
        public double ReverbLevel { get; set; } = 0.7;

        // Convolution reverb room: full path to an impulse-response WAV in an
        // ImpulseResponses\ folder, the literal "synthetic" for the built-in
        // stone-room, or null/empty to auto-pick the first available IR. Ignored
        // by reverb backends that aren't convolution-based.
        public string? ReverbImpulseResponse { get; set; }

        public double CantusModeInferenceConfidenceThreshold { get; set; } = 0.70;

        public int DefaultCompositionTempo { get; set; } = 66;

        // ── Last-used chant Dynamics dialog settings ──
        // Nullable so a missing value falls back to the factory default in
        // ChantDynamicsDefaults. Saved whenever the Dynamics dialog is accepted;
        // seeded onto a new chant suite at session start and on studio reset.
        public int? DynamicsIntensityMin { get; set; }
        public int? DynamicsIntensityBase { get; set; }
        public int? DynamicsIntensityMax { get; set; }
        public double? DynamicsArsisThesisStrength { get; set; }
        public double? DynamicsSemiologicalStrength { get; set; }
        public double? DynamicsPitchContourPercent { get; set; }
        public int? DynamicsMaxDeltaBetweenNotes { get; set; }
        public bool? DynamicsArsisThesisVariabilityByPhrase { get; set; }

        // ── Default arsis/thesis breath (ISS-070 Stage 4, ArsisThesis_DimensionalDials.md §11) ──
        // The per-dimension dial baseline — weight (the folded "depth"/amplitude), bias,
        // phase — plus the breath apex that a new or reset chant suite starts from. This is
        // what "depth defaults are settings" refers to. Persisted as a whole
        // ArsisThesisControls snapshot (cf. SolesmesRhythm) rather than flat fields; null
        // falls back to ArsisThesisControls.Neutral, which is byte-identical to the
        // pre-setting default. Applied via ChantArsisThesisDefaults.ApplyTo.
        public ArsisThesisControls? ChantArsisThesisDefault { get; set; }

        // ── Last-used graded rest lengths (ISS-073) ──
        // The four-level breathing hierarchy the Rest Length dialog edits, persisted
        // as a whole RestLengthControls snapshot (cf. ChantArsisThesisDefault) rather
        // than four flat fields. Saved whenever the dialog is accepted in suite mode;
        // seeded onto a new or reset chant suite. Null falls back to
        // RestLengthControls.Default, which is byte-identical to the pre-setting
        // default. Applied via ChantRestLengthDefaults.ApplyTo.
        // D458 third amendment (2026-11-06): counted in today's whole note and saved
        // under a name of its own, so a build counting in the former whole note keeps
        // reading its own value (FormerChantRestLengthDefault) and never this one.
        [System.Text.Json.Serialization.JsonPropertyName("ChantRestLengthDefaultChronons20261106")]
        public RestLengthControls? ChantRestLengthDefault { get; set; }

        // The value as a build from before 2026-11-06 saved it, in the former whole note:
        // read once and rescaled into ChantRestLengthDefault when that is absent
        // (SharedSettingsStore.Load), and otherwise kept exactly as read.
        [System.Text.Json.Serialization.JsonPropertyName("ChantRestLengthDefault")]
        public RestLengthControls? FormerChantRestLengthDefault { get; set; }

        // ── Suppressed informational dialogs ──
        // Keys (with a friendly title) of MessageBoxLite notifications the user
        // checked "don't show again" on. Persisted so suppression survives restarts;
        // a future settings screen can list these and restore (un-suppress) any.
        public List<SuppressedInfoDialog> SuppressedInfoDialogs { get; set; } = new();

        /// <summary>Frames-per-second used by playback time displays (24, 30, or 100).</summary>
        public int PlaybackFramesPerSecond { get; set; } = 30;

        public double NotePropertiesDialogLeft { get; set; } = double.NaN;

        public double NotePropertiesDialogTop { get; set; } = double.NaN;

        /// <summary>D138 second amendment (2026-12-15): the Event Data window opens on its
        /// Annotations tab, that being the tab last chosen by hand.</summary>
        public bool EventDataShowsAnnotations { get; set; }

        // D511 third amendment (2026-12-15): the transport's place and its pin are kept for the
        // run only, never here; every start opens it unpinned beside the main menu.

        // ── Last-used pseudo-metric rhythm tuning ──
        // Nullable so that missing values fall back to PlaygroundDefault.

        public double? RhythmParameterizationBlend { get; set; }

        public double? RhythmShortToNormalRatio { get; set; }

        public double? RhythmLongToNormalRatio { get; set; }

        /// <summary>Strict (true) or Free; stored under <see cref="RhythmStrictMensural"/>.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public bool? RhythmPseudoMetric { get => RhythmStrictMensural; set => RhythmStrictMensural = value; }

        /// <summary>The STORED name of <see cref="RhythmPseudoMetric"/> (D441), kept in the
        /// settings file every copy of the program shares.</summary>
        public bool? RhythmStrictMensural { get; set; }

        public int? RhythmClusterWindowSize { get; set; }

        public double? RhythmClusterDensityThreshold { get; set; }

        public double? RhythmClusterThinningStrength { get; set; }

        public double? RhythmClusterRedistributionStrength { get; set; }

        // Metered agogic gradient (the "compromise with Solesmes").
        public bool? RhythmEnableMeteredGradient { get; set; }

        public double? RhythmGradientRealization { get; set; }

        /// <summary>Free Metric granularity (D441): 16, 32 or 64; null = 32.</summary>
        public int? RhythmFreeMetricGranularity { get; set; }

        /// <summary>The Pseudo-metric page's Arsis / Thesis tempo switch (D443 sixteenth
        /// amendment); null = on.</summary>
        public bool? RhythmArsisThesisShapesTempo { get; set; }

        /// <summary>The rhythm page's Breathing places switch (D462 second amendment);
        /// null = off.</summary>
        public bool? RhythmBreathingPlaces { get; set; }

        // Duration Rates — per-length usage weights (Latin: Primum=16th … Sedecuplum=whole).
        public double? RhythmUsageWeightPrimum { get; set; }

        public double? RhythmUsageWeightDuplex { get; set; }

        public double? RhythmUsageWeightQuadruplex { get; set; }

        public double? RhythmUsageWeightOctuplum { get; set; }

        public double? RhythmUsageWeightSedecuplum { get; set; }

        public int? RhythmMinSixteenthSpacing { get; set; }

        // D443 nineteenth amendment: the cadence's last note (Pseudo-metric page).
        public double? RhythmCadenceFinalMedialRatio { get; set; }

        public double? RhythmCadenceFinalClosingRatio { get; set; }

        public double? RhythmCadenceFinalChantEndRatio { get; set; }

        public double? RhythmCadenceFinalSpreadWeight { get; set; }

        public double? RhythmCadenceFinalNearSlope { get; set; }

        public double? RhythmCadenceFinalLookBackBars { get; set; }

        // ── Last-used Solesmes rhythm tuning ──
        // The Solesmes dialog (SolesmesRhythmTuningDialog) exposes its own
        // bespoke control set (the four-dimension taxonomy: Subdivision /
        // Aggregation / Duration / Pacing) and shares no sliders with the
        // PseudoMetric dialog. Persisted as a whole snapshot rather than ~28 flat
        // fields; null falls back to SolesmesParameters.Default. Non-exposed
        // knobs (ParameterizationBlend, Short/LongToNormalRatio, Cluster*) are
        // intentionally carried at their defaults — they are not in the Solesmes
        // rhythm path.
        public SolesmesParameters? SolesmesRhythm { get; set; }

        // ── Last-used Semiological rhythm tuning (D479 first amendment) ──
        // Written by the Semiological page (SemiologicalRhythmTuningDialog) as a whole
        // snapshot, as the Solesmes one is; null falls back to SemiologicalParameters.Default.
        public SemiologicalParameters? SemiologicalRhythm { get; set; }

        // ── Last-used chant crotchet reference (D479) ──
        // How long a crotchet lasts, in milliseconds, set at the top of every rhythm tuning
        // page; restored when the Diatonic Modal Monophony Studio opens. Null → 400.
        public double? ChantCrotchetMilliseconds { get; set; }

        /// <summary>
        /// The unit a tempo is shown in (D501, 2026-11-13), as the name of a
        /// <see cref="Settings.TempoUnit"/> value: "BeatsPerMinute" or "MillisecondsPerCrotchet".
        /// Chosen in the Settings window's "Tempo shown as" column. Null, every settings file
        /// from before that day, reads as beats per minute (<see cref="TempoUnitSetting.Read"/>).
        /// </summary>
        public string? TempoUnit { get; set; }

        /// <summary>
        /// When true (default), drag-to-move on a monophonic channel always prompts the user
        /// with Write / Shift Right. When false, the editor just writes (overwrites any
        /// collisions). Pure rests/artifacts in the drop span are unaffected either way.
        /// </summary>
        public bool MonophonicMoveAlwaysPrompt { get; set; } = true;

        /// <summary>
        /// D440 third amendment (his order 2026-11-05): when a composition is saved, the bar
        /// where its last note ends is always rest-filled to its bar line; this says whether the
        /// empty bars AFTER it are kept. False (the default, as his D440 first amendment had it:
        /// "any remaining bars should be truncated") removes them; true keeps them as they stand.
        /// Read by <see cref="Services.Editing.CompositionEndTidy"/> through the save.
        /// </summary>
        public bool KeepEmptyBarsAfterLastNoteOnSave { get; set; } = false;

        /// <summary>
        /// Windows ▸ Save Layout With Composition (D482 fourth amendment, his order
        /// 2026-11-10): when true, every save of a composition writes the main window's layout,
        /// the Blackboard's place included, into the composition's file. False, the default,
        /// writes none.
        /// </summary>
        public bool SaveLayoutWithComposition { get; set; }

        /// <summary>
        /// What a note that GROWS does to the events after it: false writes over them,
        /// true pushes them right. Set from the button in the keypad's bottom lane, and
        /// it governs both ways a note's length is changed — the keypad's duration keys
        /// on a selected note, and dragging a note's edge.
        ///
        /// <para>False, writing over, is the default because that is what an unmodified
        /// drag has always done (D106 amendment). Holding Shift during a DRAG still
        /// selects the other behaviour for that one drag, whichever way this is set;
        /// the keypad has no modifier, so for the keypad this setting is the whole
        /// answer.</para>
        ///
        /// <para>It only matters when a note grows. A note that SHRINKS leaves a span
        /// behind, and what fills that is not a choice — D107 hands it to artifacts
        /// either way.</para>
        /// </summary>
        public bool LengthenPushesFollowingRight { get; set; }

        /// <summary>
        /// What a LENGTHENED note does to what stands in its way, as the name of a
        /// <see cref="LengthenMode"/> value: "Overwrite", "Push" or "PushAll"
        /// (ruling D269, 2026-08-30 — the keypad lane's two-state button became
        /// three mutually exclusive buttons; renamed 2026-10-08, and a file still
        /// holding the earlier names "WriteOver", "PushRight", "PushAllRight" reads
        /// as the same three modes).
        /// <para>It SUPERSEDES <see cref="LengthenPushesFollowingRight"/>, which is
        /// kept and written in step so nothing reading the old bool can see a stale
        /// answer. A settings file written before D269 has no value here, and
        /// <see cref="LengthenModeSetting.Read"/> derives the mode from the old bool
        /// instead — so nothing has to be migrated.</para>
        /// </summary>
        public string? KeypadLengthenMode { get; set; }

        /// <summary>
        /// The ROW keypad's stream mode (D390 fifth amendment, 2026-10-22): the entry of
        /// the drop list at the row pad's foot, as <see cref="RowStreamMode"/> names it —
        /// "Insert", "InsertAll", "Resize", "ResizeAll", "Overwrite". Null in a file
        /// from before that day, where <see cref="RowStreamModeSetting.Read"/> answers
        /// from <see cref="KeypadLengthenMode"/> instead, the row pad having shown the
        /// piano roll's lane until then.
        /// </summary>
        public string? RowStreamMode { get; set; }

        /// <summary>
        /// The PIANO ROLL keypad's stream mode (D439, 2026-11-04): the entry of the drop
        /// list that replaced its three lane buttons — the row pad's six terms, named as
        /// <see cref="RowStreamMode"/> names them, kept apart from the row pad's own pick.
        /// Null in a file from before that day, where
        /// <see cref="PianoRollStreamModeSetting.Read"/> answers from
        /// <see cref="KeypadLengthenMode"/>, the three buttons' setting.
        /// </summary>
        public string? PianoRollStreamMode { get; set; }

        /// <summary>
        /// Opacity percentage for piano-roll beat lines (0-100).
        /// </summary>
        public double BeatLineOpacityPercent { get; set; } = 35.0;

        /// <summary>
        /// Opacity percentage for the Meter dialog's accent-level reference lines (0-100).
        /// </summary>
        public double AccentLevelLineOpacityPercent { get; set; } = 35.0;

        // ── Piano-roll lane-delineating lines (his order 2026-09-04) ──
        // The note lanes carry exactly two horizontal boundary lines: B/C and E/F,
        // the two places where white lanes are adjacent. Brightness is percent of
        // white, 0-100, and the two default to the SAME value at his word. The
        // dimming percent is how much of that brightness the lines lose at the
        // minimum lane height (0 none, 100 all); 55 reproduces the dimming the
        // lines had before the sliders existed. A settings.json written before
        // 2026-09-04 carries none of these keys and takes the defaults. Applied at
        // startup and on Settings OK to the statics of the same names on
        // Views.Controls.NoteChannelLane.
        public double BCBoundaryLineBrightnessPercent { get; set; } = 78.0;

        public double EFBoundaryLineBrightnessPercent { get; set; } = 78.0;

        public double BoundaryLineShortLaneDimmingPercent { get; set; } = 55.0;

        /// <summary>
        /// Brightness percentage (0-100 of white) of the notation-window engraving font — notes,
        /// text, barlines, bar numbers — when the window is on its black ground. Staff lines are
        /// deliberately excluded and keep their fixed gray. On the white ground the same value is
        /// the ground's own lightness. 78 since 2026-12-05 (his order "Default gray at 78%",
        /// D568); 70 before.
        /// </summary>
        public double NotationDarkFontGrayPercent { get; set; } = 78.0;

        /// <summary>
        /// How often a bar number is shown in the Notation's span lane, chosen in the Settings
        /// window's "Bar numbers" list (D568). Kept in the file by name. A settings.json written
        /// before 2026-12-05 carries no such key and numbers every bar.
        /// </summary>
        [System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
        public BarNumberInterval BarNumberInterval { get; set; } = BarNumberInterval.EveryBar;

        /// <summary>
        /// True when the piano roll's bar-number lane follows <see cref="BarNumberInterval"/> too
        /// (the Settings window's "Also in the piano roll" box, D568). False: the roll numbers
        /// every bar, as it always has.
        /// </summary>
        public bool BarNumbersInPianoRoll { get; set; }

        /// <summary>
        /// True when a part named for the alto voice opens in the alto clef on the Notation,
        /// the Settings window's box "Alto voices in the alto clef" (D552 sixth amendment).
        /// False, as shipped: the alto opens in the treble clef or the treble clef an octave
        /// down, whichever its range needs.
        /// </summary>
        public bool AltoVoiceInAltoClef { get; set; }

        /// <summary>
        /// True, as shipped, when the Notation tints the part of the score covered by a node
        /// clicked in the Navigator's tree: the Settings window's box "Highlight clicked tree
        /// node" (D515 fifth amendment).
        /// </summary>
        public bool HighlightClickedTreeNode { get; set; } = true;

        /// <summary>
        /// How the Notation moves on during playback (D564, ISS-231), chosen in the Advance
        /// list of the Notation's control lane: <see cref="Settings.NotationAdvance.PageTurn"/>
        /// (D299: a still page, then the next page) or <see cref="Settings.NotationAdvance.Zip"/>
        /// (every line of the score moves up by one as the cursor goes on to the next line). Kept
        /// in the file by name. A settings.json written before 2026-12-04 carries no such key and
        /// takes the page turn.
        /// </summary>
        [System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
        public NotationAdvance NotationAdvance { get; set; } = NotationAdvance.PageTurn;

        /// <summary>
        /// Last-used piano roll note row height in pixels. Null means use the built-in opening behavior.
        /// </summary>
        public double? PianoRollNoteRowHeightPx { get; set; }

        /// <summary>
        /// The fill color the piano roll paints an asset-mode (input workspace) note
        /// with, as a "#AARRGGBB" string. Chosen in Settings ▸ Asset Mode Note Colour.
        /// Null — which is every settings.json written before 2026-08-07 — falls back
        /// to <see cref="Zylafaun.Views.Controls.NoteChannelColors.DefaultAssetModeNoteFill"/>,
        /// channel 0's color. These notes were drawn white until white became the
        /// selection highlight, at which point a highlighted note and an ordinary one
        /// would have been the same color.
        /// </summary>
        public string? AssetModeNoteColor { get; set; }

        /// <summary>
        /// State of the piano-roll αⁿₓ toggle that gates the on-hover note-info label
        /// (name / accidental / octave shown when the cursor rests on a note). Persisted
        /// so the choice survives restarts. Default false matches the attached-property
        /// default (<see cref="Zylafaun.Views.Controls.NoteChannelLane.HoverNoteInfoEnabledProperty"/>):
        /// the label is off until the user switches it on.
        /// </summary>
        public bool HoverNoteInfoEnabled { get; set; } = false;

        /// <summary>
        /// State of the piano-roll chord-at-the-cursor toggle (the toolbar button that
        /// opens the small gray chord window). Persisted so the toggle — and with it
        /// the window — opens the way it was last left (D250, 2026-08-27). Written on
        /// every user toggle, including the double-click that closes the window; NOT
        /// written when the window is closed by the application shutting down, so an
        /// exit with the window open restores it open. Default false matches the
        /// pre-D250 behavior: the window is closed until the user opens it.
        /// </summary>
        public bool CursorChordWindowOpen { get; set; } = false;

        /// <summary>
        /// Where the chord-at-the-cursor window was last dragged to, so it reopens there,
        /// on this run and the next (D250 second amendment, his order 2026-10-28).
        /// Written only when he drags the window, never when code places it (the Edit
        /// Chord placement beside a chord, D381). NaN — every settings.json written
        /// before then — opens it at the default place, clear of the piano roll's
        /// top-right corner.
        /// </summary>
        public double CursorChordWindowLeft { get; set; } = double.NaN;

        public double CursorChordWindowTop { get; set; } = double.NaN;

        /// <summary>
        /// The dialogs whose help cards (D95) the user has turned off, by
        /// window type name. Written by the ⊝ button that sits immediately right of the
        /// "?" in every DialogLite's top-left corner, and persisted so each dialog opens
        /// the way he last left it (his ruling D123, 2026-08-08). The setting is PER
        /// DIALOG: a name in this list silences the cards inside that one dialog and its
        /// drawers, nothing else. Absent or empty — every settings.json written before
        /// 2026-08-08 — means every dialog shows its cards, which is the default.
        /// The JSON name keeps the pre-rename spelling (D292 renamed the cards from
        /// "explanation tip" to "help card" on 2026-09-06) so no user's saved
        /// per-dialog choices are dropped by the rename.
        /// </summary>
        [System.Text.Json.Serialization.JsonPropertyName("DialogsWithTipCardsHidden")]
        public List<string>? DialogsWithHelpCardsHidden { get; set; }

        /// <summary>
        /// Runtime feature flag for the new Ductus chant generation pipeline (Phase 1 parallel rebuild).
        /// When false (default), the legacy formula-based chant pipeline is used. When true, callers
        /// that have a Ductus-aware code path must route through it. Existing settings.json files
        /// missing this key deserialize to the default false, preserving prior behavior.
        /// </summary>
        public bool UseDuctusPipeline { get; set; } = false;

        /// <summary>
        /// Minimum rendered width in pixels for a section block on the sketch form
        /// timeline. The timeline lays sections out at absolute widths
        /// (RelativeWeight × zoom scale) rather than stretching to fill the strip;
        /// this floor keeps low-weight sections readable and clickable at any zoom.
        /// </summary>
        public double SketchMinSectionWidthPx { get; set; } = 48.0;

        /// <summary>
        /// Legacy key bridge: settings.json files written before the 2026-07-13
        /// section/division terminology ruling carry the old name. A set-only
        /// property deserializes the old key into the renamed setting and is
        /// never written back.
        /// </summary>
        public double SketchMinComponentWidthPx { set => SketchMinSectionWidthPx = value; }

        /// <summary>
        /// Percentage chance that an otherwise permitted Ductus third remains exposed.
        /// </summary>
        public double DuctusThirdLeapFrequencyPercent { get; set; } = 65.0;

        /// <summary>
        /// Percentage chance that an otherwise permitted Ductus fourth remains exposed.
        /// </summary>
        public double DuctusFourthLeapFrequencyPercent { get; set; } = 20.0;

        /// <summary>
        /// Number of opposite-direction steps required after an exposed Ductus leap before
        /// another leap may be exposed.
        /// </summary>
        public int DuctusPostLeapOppositeStepsRequired { get; set; } = 3;

        /// <summary>
        /// Whether a composition file also stores the DERIVED annotations on the annotation
        /// channel (ruling D137, 2026-08-10; renamed from metadata by D139, 2026-08-11). An
        /// annotation is a ChronLine, and every ChronLine is either authored — placed or
        /// imported by hand — or derived, regenerated from its source at projection. Authored
        /// annotations are always written and are removed only by the user. This switch
        /// governs the derived ones alone: false, the default and the behaviour of every
        /// build before D137, writes none of them (ruling A22.1); true additionally writes
        /// them, so a file opened without running its projection still shows the annotations
        /// it was saved with.
        ///
        /// This is an application preference and not composition data: it decides what the
        /// next save writes, travels with the application rather than with any piece, and
        /// is set from the Inspector. A settings.json written before 2026-08-10 carries no
        /// such key and takes the default false, which keeps the old behaviour exactly.
        ///
        /// A restored derived annotation is not permanent: the next projection clears the
        /// derived annotations and regenerates them from their sources, which is what makes
        /// storing them safe — a stored copy can never outlive a disagreement with its source.
        /// </summary>
        public bool StoreDerivedAnnotations { get; set; } = false;

        /// <summary>
        /// Ruling D600 (2026-12-24, his "Put that on a switch in the inspector"): whether the
        /// program runs on speeded-up code, which .NET optimizes as it makes it. Off by
        /// default. Set in the Inspector; it takes effect at the next start
        /// (<see cref="Infrastructure.SpeededUpCode"/>). Nothing composed depends on it.
        /// </summary>
        public bool SpeededUpCode { get; set; } = false;

        /// <summary>
        /// Ruling D503 (2026-11-14, his "set it up so it can be optional if we want to turn
        /// it off later, for specific saves"): whether a save writes the composition's
        /// generative tree into the file. On by default; a save may also decide for itself
        /// (CompositionFileService.Save's storeGenerativeTree).
        /// </summary>
        public bool StoreGenerativeTree { get; set; } = true;

        // A set-only bridge from the one-day name "StoreDerivedMetadataTags" stood here
        // between rulings D137 and D139. Removed the same day, on evidence rather than
        // assumption: the only settings.json in play was checked and already carries
        // StoreDerivedAnnotations with no trace of the old key, so the bridge had nothing
        // left to carry. Restore it if a settings file predating 2026-08-11 ever turns up.

        /// <summary>
        /// Whether the notification guard ASKS BEFORE a system process modifies
        /// or removes the user's events — events created by the user
        /// (SourceKind User) or altered by the user (AlteredByUser), ruling
        /// D141 second through fifth amendments ("the system should check
        /// first and confirm... not after the fact"). True, the default: a
        /// confirmation dialog is raised before the change and the change
        /// waits on the answer. False turns the guard's ACTION off — the
        /// change proceeds without asking; the Inspector log line is written
        /// either way, so the record stays visible. Set in Settings ▸ Other.
        /// A settings.json written before 2026-08-11 carries no such key and
        /// takes the default true.
        /// </summary>
        public bool ConfirmBeforeSystemModifiesUserEvents { get; set; } = true;

        /// <summary>
        /// Legacy key bridge: for the hours of 2026-08-11 the setting above was
        /// named for the guard's first, notify-after form. A set-only property
        /// deserializes the old key into the renamed setting and is never
        /// written back.
        /// </summary>
        public bool NotifyWhenSystemModifiesUserEvents
        {
            set => ConfirmBeforeSystemModifiesUserEvents = value;
        }

        /// <summary>
        /// Whether a counterpoint audit's emission builds the FULL per-note
        /// annotation record — the whole decision context (what bound the
        /// pitch, the rhythm shape drawn, the given note written against,
        /// the sonority tension at admission, every treatment-grammar
        /// charge) — stored on each generated note and saved with the
        /// composition (ruling C50 and amendments, 2026-08-16). True, the
        /// default: the debugging regime, on his word that file size is no
        /// concern and the capture is the user's choice to turn off. False
        /// composes the identical piece with no records — the score never
        /// differs. Set in Settings ▸ Other. A settings.json written before
        /// 2026-08-16 carries no such key and takes the default true.
        /// </summary>
        public bool CaptureFullNoteAnnotations { get; set; } = true;

        /// <summary>
        /// Ruling C147 (2026-11-20): whether the user is ASKED, when a counterpoint
        /// agent's piece could only be closed with one of the style's rules for its last
        /// chord lifted (a minor third or another tone there, or a major third in a voice
        /// the cadence plan did not give it), whether to keep the piece or reject the
        /// seed. True, the default: a question with Keep and Reject, Keep the default
        /// button. False: the piece is kept without asking. The Inspector line is written
        /// either way. Set in Settings ▸ Other, under Notifications. A settings.json written
        /// before 2026-11-20 carries no such key and takes the default true.
        /// </summary>
        public bool AskWhenLastChordBreaksStyleRule { get; set; } = true;

        /// <summary>
        /// Ruling C169 first amendment (2026-12-05): whether the user is OFFERED, when an
        /// agent writing By length pitch together is applied to a span whose melody opens a
        /// phrase in long even notes, a chordal block with the melody there in the place of the
        /// point of imitation. True, the default: a question for each such phrase, with a
        /// checkbox that turns this off. False: every such phrase takes the point of imitation
        /// without asking. Set in Settings ▸ Other, under Notifications. A settings.json written
        /// before 2026-12-05 carries no such key and takes the default true.
        /// </summary>
        public bool OfferChordalBlockAtPhraseOpenings { get; set; } = true;
    }

    public enum PlaybackBackend
    {
        Auto = 0,
        Soundfont = 1
    }

    /// <summary>How the Notation moves on during playback (D564): the Advance list's two
    /// entries, "Page turn" and "Zip".</summary>
    public enum NotationAdvance
    {
        PageTurn = 0,
        Zip = 1
    }
}
