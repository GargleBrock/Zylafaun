using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zylafaun.Services.Generators.Counterpoint
{
    /// <summary>
    /// On-disk schema for one texture unit's entry — SHARED by the agent library
    /// and the studio's retained-session snapshot so the two files can never
    /// drift apart (a per-unit parameter added to one and forgotten in the other
    /// would silently drop that setting on restore). Per-unit parameters are
    /// additive-nullable (still schema v1): older files simply have no such
    /// properties and load as null = "inherit the agent's".
    /// </summary>
    public sealed record TextureUnitEntryDto(
        string TextureKey, double Weight,
        string? IdiomId = null, string? DissonanceMethodId = null,
        Dictionary<string, double>? RuleWeightValues = null,
        int? FreeVoicesAbove = null, int? FreeVoicesBelow = null,
        string? DroneExtent = null, int? DronePercent = null,
        int? DroneOctave = null, bool? DroneRestsAtStructuralBreaks = null,
        ulong? DroneHeadStartChronons = null, ulong? DroneInternalRestChronons = null,
        string? DroneSegmentBreakLevel = null, int? DroneSegmentBreakCount = null,
        int? DroneSegmentBreakPercent = null,
        string? DroneSoloBreakLevel = null, int? DroneSoloBreakCount = null,
        int? DroneSoloBreakPercent = null,
        ulong? DroneReintroChronons = null, double? DroneReintroPercent = null,
        bool? DroneEndWithDrone = null,
        // Additive-nullable (2026-08-01, RULINGS C10-13): the Fux species per
        // free voice, index = stack index − 1 on each side; null elements =
        // never-touched picks (deploy the style's assignment).
        List<string?>? FuxSpeciesAbove = null,
        List<string?>? FuxSpeciesBelow = null)
    {
        /// <summary>Runtime entry → storage row (rule weights ordered by key so
        /// the written file stays deterministic).</summary>
        public static TextureUnitEntryDto FromEntry(TextureUnitEntry t) => new(
            t.TextureKey, t.Weight,
            t.IdiomId, t.DissonanceMethodId,
            t.RuleWeightValues?
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .ToDictionary(kv => kv.Key, kv => kv.Value),
            t.FreeVoicesAbove, t.FreeVoicesBelow,
            t.DroneExtent, t.DronePercent, t.DroneOctave,
            t.DroneRestsAtStructuralBreaks,
            t.DroneHeadStartChronons, t.DroneInternalRestChronons,
            t.DroneSegmentBreakLevel, t.DroneSegmentBreakCount,
            t.DroneSegmentBreakPercent,
            t.DroneSoloBreakLevel, t.DroneSoloBreakCount,
            t.DroneSoloBreakPercent,
            t.DroneReintroChronons, t.DroneReintroPercent,
            t.DroneEndWithDrone,
            t.FuxSpeciesAbove?.ToList(), t.FuxSpeciesBelow?.ToList());

        /// <summary>Storage row → runtime entry.</summary>
        public TextureUnitEntry ToEntry() => new(
            TextureKey, Weight,
            IdiomId, DissonanceMethodId, RuleWeightValues,
            FreeVoicesAbove, FreeVoicesBelow,
            DroneExtent, DronePercent, DroneOctave,
            DroneRestsAtStructuralBreaks,
            DroneHeadStartChronons, DroneInternalRestChronons,
            DroneSegmentBreakLevel, DroneSegmentBreakCount,
            DroneSegmentBreakPercent,
            DroneSoloBreakLevel, DroneSoloBreakCount,
            DroneSoloBreakPercent,
            DroneReintroChronons, DroneReintroPercent,
            DroneEndWithDrone,
            FuxSpeciesAbove, FuxSpeciesBelow);
    }

    /// <summary>
    /// On-disk schema for the agent's plan settings (ruling C67, 2026-08-26:
    /// the Cadence &amp; Imitation Plans drawer's values are part of the agent
    /// and persist with it). A flat row of the whole
    /// <see cref="CounterpointPlanSettings.Values"/> record, kept explicit —
    /// like every other row here — so the runtime records can grow without
    /// silently changing the file format.
    /// </summary>
    public sealed record CounterpointPlanSettingsDto(
        bool PlanCadences, bool PieceFinalIsFull, bool SuspensionsAtFullGrades,
        bool PlanImitation, bool PreImitation, int SoggettoToneCount,
        int EntryDelayGivenNotes, int MinPhraseGivenNotes, bool EveryPhrase,
        // Ruling C125 (2026-11-09): the C24 adherence value is no longer a
        // setting. Files from the dial era carry it; it is read ONLY to
        // derive SoggettoSource when that field is absent, and never written.
        int? CantusAdherence, int VoiceWindowReachSemitones, int FormPointCount,
        // Ruling C68 (2026-08-26): the fill-leap limit is a DIATONIC INTERVAL
        // ordinal. Files written in the brief C67 window carry the old
        // semitone field instead; ToValues converts it. Both nullable so
        // either generation of file loads.
        int? FillLeapLimitInterval = null,
        int? FillLeapLimitSemitones = null,
        // Ruling C73 (2026-08-28): the soggetto-source approach, stored by
        // enum name. Files from the freedom-dial era carry none; ToValues
        // derives it from the stored adherence (0 = the free-fabric mode →
        // ChantParaphrase; anything else was a degree of chant-holding →
        // CantusFirmus). Nullable so either generation of file loads.
        string? SoggettoSource = null,
        // Ruling C140 first amendment (2026-11-17): the priority list for a
        // figure that does not fit, in the order shown, and whether every
        // checked row had a number. Absent in every older file → the fresh list.
        // Since C140's fifth amendment (2026-11-18) every checked row has a
        // number, so the second is no longer written and never read back.
        List<PriorityItem>? FigureMisfit = null,
        bool? FigureMisfitDone = null,
        // Ruling C154 (2026-11-23): the writing technique, stored by its name
        // (ByRhythmFigureFirst, ByLengthPitchTogether). Absent in every older file = ByRhythmFigureFirst.
        string? WritingTechnique = null,
        // Ruling C208 first amendment (2026-12-31): true = "Soggetto tones" stands at "Set by the
        // program". Absent in every older file = false: such an agent keeps the number it holds.
        bool? SoggettoTonesSetByTheProgram = null)
    {
        /// <summary>Runtime record → storage row.</summary>
        public static CounterpointPlanSettingsDto FromValues(CounterpointPlanSettings.Values v) => new(
            v.Cadence.PlanCadences, v.Cadence.PieceFinalIsFull,
            v.Cadence.SuspensionsAtFullGrades,
            v.Imitation.PlanImitation, v.Imitation.PreImitation,
            v.Imitation.SoggettoToneCount, v.Imitation.EntryDelayGivenNotes,
            v.Imitation.MinPhraseGivenNotes, v.Imitation.EveryPhrase,
            null, v.VoiceWindowReachSemitones, v.FormPointCount,
            FillLeapLimitInterval: v.Cadence.FillLeapLimitInterval,
            SoggettoSource: v.SoggettoSource.ToString(),
            FigureMisfit: v.FigureMisfit?.Items.ToList(),
            FigureMisfitDone: null,
            WritingTechnique: v.WritingTechnique.ToString(),
            SoggettoTonesSetByTheProgram: v.Imitation.SoggettoTonesSetByTheProgram);

        /// <summary>Storage row → runtime record. The C68 interval wins; a
        /// C67-window file's semitone value converts (0→1, 1-2→2, 3-4→3,
        /// 5-6→4, 7→5, 8-9→6, 10-11→7, 12→8); neither = the default fifth.</summary>
        public CounterpointPlanSettings.Values ToValues() => new(
            new Cadences.CadencePlannerOptions(
                PlanCadences, PieceFinalIsFull, SuspensionsAtFullGrades,
                FillLeapLimitInterval
                    ?? (FillLeapLimitSemitones is int s ? OrdinalFromSemitones(s) : 5)),
            new Imitation.ImitationPlannerOptions(
                PlanImitation, PreImitation, SoggettoToneCount,
                EntryDelayGivenNotes, MinPhraseGivenNotes, EveryPhrase)
                { SoggettoTonesSetByTheProgram = SoggettoTonesSetByTheProgram ?? false },
            VoiceWindowReachSemitones, FormPointCount,
            SoggettoSource is not null
                && Enum.TryParse<SoggettoSourceApproach>(SoggettoSource, out var storedSource)
                ? storedSource
                : (CantusAdherence ?? 0) <= 0
                    ? SoggettoSourceApproach.ChantParaphrase
                    : SoggettoSourceApproach.CantusFirmus)
        {
            FigureMisfit = FigureMisfit is null
                ? null
                : PriorityOrder.Restore(FigureMisfitPriority.Keys, FigureMisfit),
            WritingTechnique = WritingTechnique is not null
                && Enum.TryParse<Zylafaun.Services.Generators.Counterpoint.WritingTechnique>(
                    WritingTechnique, out var storedTechnique)
                && Enum.IsDefined(storedTechnique)
                ? storedTechnique
                : Zylafaun.Services.Generators.Counterpoint.WritingTechnique.ByRhythmFigureFirst,
        };

        private static int OrdinalFromSemitones(int semitones) =>
            Math.Clamp(semitones, 0, 12) switch
            {
                0 => 1, 1 or 2 => 2, 3 or 4 => 3, 5 or 6 => 4,
                7 => 5, 8 or 9 => 6, 10 or 11 => 7, _ => 8,
            };
    }

    /// <summary>
    /// On-disk schema for one whole style agent — SHARED by the agent library
    /// (the <c>CounterpointStyleAgents.json</c> file) and any other store that
    /// embeds a frozen copy of an agent, so the two can never drift apart. The
    /// most important such other store is the Asset Testing lane: each recorded
    /// audit carries its producing agent as one of these, so a reloaded audit can
    /// bring the exact agent that made it back for examination — including an
    /// unsaved transient agent, and a copy that stays correct even after the saved
    /// agent is later edited or deleted.
    ///
    /// The property names match the library's former private on-disk shape
    /// exactly, so pre-existing <c>CounterpointStyleAgents.json</c> files load
    /// unchanged. The style-selection trio (base idiom, style label, wheel year)
    /// is additive-nullable: older files load them as null.
    /// </summary>
    public sealed record CounterpointStyleAgentDto(
        Guid AgentId, string Name, string IdiomId,
        // Ruling C149 (2026-11-20): the agent names its dissonance method and
        // the interval table that method reads. One name everywhere: the file
        // holds the names the code and the screen use.
        string DissonanceMethodId, string IntervalTableId,
        Dictionary<string, double> RuleWeightValues, List<TextureUnitEntryDto> TextureSection,
        string? BaseIdiomName = null, string? StyleLabel = null, int? StyleYear = null,
        // A "SeamCrossings" number sits in every file saved before ruling
        // C43's first amendment (2026-08-12) removed the count mechanism;
        // with no property here it is skipped on load, harmlessly.
        // Additive-nullable (2026-07-27): true = RuleWeightValues are DEVIATIONS
        // from the StyleSettingsPresets baseline of (StyleLabel, StyleYear) and
        // deployment applies the preset's deploy-time effects. Absent in every
        // older file → null → the legacy absolute-bag reading, byte-identical.
        bool? UsesStylePresets = null,
        // Additive-nullable (2026-08-01, RULINGS C10-5/11/13): the realization
        // manner ("Fux" | "StyleApproximation"). Absent in every older file →
        // null → the pre-C10 realization, byte-identical. The Fux species is
        // per voice on each texture unit row, not here.
        string? RealizationManner = null,
        // Additive-nullable (2026-08-26, ruling C67): the agent's plan
        // settings — the Cadence & Imitation Plans drawer's values. Absent in
        // every older file → null → deployment reads the live session record,
        // byte-identical.
        CounterpointPlanSettingsDto? PlanSettings = null,
        // D583 third amendment (2026-12-15): the seed of the last finished
        // audit made before the save; absent where there was none.
        long? Seed = null,
        // Rulings C218 and D605 (2026-12-29): the agent's own drone and organum, and
        // whether it is Audax; absent where it has neither.
        DroneAndOrganumSettings? DroneAndOrganum = null,
        bool? Audax = null)
    {
        /// <summary>Runtime definition → storage row (rule weights ordered by key,
        /// textures via <see cref="TextureUnitEntryDto.FromEntry"/>, so the written
        /// bytes stay deterministic — the same rule the library's writer used).</summary>
        public static CounterpointStyleAgentDto FromDefinition(CounterpointStyleAgentDefinition a) => new(
            a.AgentId, a.Name, a.IdiomId, a.DissonanceMethodId, a.IntervalTableId,
            a.RuleWeightValues
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .ToDictionary(kv => kv.Key, kv => kv.Value),
            a.TextureSection.Select(TextureUnitEntryDto.FromEntry).ToList(),
            a.BaseIdiomName, a.StyleLabel, a.StyleYear,
            a.UsesStylePresets, a.RealizationManner,
            a.PlanSettings is null ? null : CounterpointPlanSettingsDto.FromValues(a.PlanSettings),
            a.Seed,
            a.DroneAndOrganum,
            a.Audax ? true : null);

        /// <summary>Storage row → runtime definition.</summary>
        public CounterpointStyleAgentDefinition ToDefinition() => new(
            AgentId, Name, IdiomId, DissonanceMethodId, IntervalTableId,
            RuleWeightValues,
            TextureSection.Select(t => t.ToEntry()).ToList(),
            BaseIdiomName, StyleLabel, StyleYear,
            UsesStylePresets, RealizationManner,
            PlanSettings?.ToValues(),
            Seed,
            DroneAndOrganum,
            Audax == true);
    }

    /// <summary>
    /// The Counterpoint Agent Studio's full control state at the moment an Audit
    /// ran — saved with each Asset Testing record for debugging (ruling D71,
    /// 2026-07-31: "We need to save the counterpoint agent studio information
    /// with each generation at this time, just for debugging purposes"). Loading
    /// the record restores the studio exactly as it stood, INCLUDING what the
    /// Style combo showed (which can differ from the style that deployed on
    /// pre-D69 records), the wheel year, the remembered last style pick, and the
    /// touched flags. Additive-nullable on the record: older records load null
    /// and fall back to the embedded-agent restore.
    /// </summary>
    public sealed record CounterpointStudioStateDto(
        string AgentNameText,
        string? BaseIdiomName,
        string? StyleComboSelection,
        string? LastStyleLabel,
        double WheelYear,
        string DissonanceMethodId,
        // Ruling C149 (2026-11-20): the interval table the refinement drawer showed.
        string IntervalTableId,
        Dictionary<string, double> RefinementValues, // the drawer AS DISPLAYED (absolute values)
        bool RefinementTouched,
        List<TextureUnitEntryDto> TextureSection,
        bool TextureTouched,
        // Two seam-limit fields lived here until ruling C43's first amendment
        // (2026-08-12); records saved before then carry them, skipped on load.
        bool StyleTouched,
        string SeedText,
        string? CantusFirmusSelection,
        // Additive-nullable (2026-08-01, C10-5/11): the refinement drawer's
        // realization-manner combo as displayed. Absent in older records →
        // the restore shows the drawer's default, untouched. The per-voice
        // species picks ride inside TextureSection (C10-13).
        string? RealizationManner = null,
        bool RealizationTouched = false);

    /// <summary>
    /// The library of named counterpoint style agents (ISS-088): holds
    /// <see cref="CounterpointStyleAgentDefinition"/>s and persists them to
    /// user-local storage (LocalApplicationData/Zylafaun/CounterpointAgents),
    /// following the MelodyAssetManager precedent. This is what the blackboard
    /// reads when it picks an agent for its current goal.
    ///
    /// The file carries a version envelope so definitions survive later schema
    /// growth (per-unit parameters arrive with the parameter dialog). Writing is
    /// deterministic: agents ordered by id, rule weights by key.
    /// </summary>
    public sealed class CounterpointAgentLibrary
    {
        /// <summary>Storage schema version written by this build.</summary>
        public const int CurrentVersion = 1;

        private static readonly string DefaultStorageDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zylafaun",
            "CounterpointAgents");

        private const string FileName = "CounterpointStyleAgents.json";

        /// <summary>The file the app-wide library reads and writes.</summary>
        public static string DefaultFilePath =>
            Serialization.ChrononScaleMigration.CurrentScalePath(Path.Combine(DefaultStorageDirectory, FileName));

        /// <summary>
        /// True when the library's file was saved under names this build no
        /// longer reads (Serialization.OlderSavedNames; his rule, 2026-11-20).
        /// Such a file is not read as if it were today's, so the library stands
        /// empty; and it is never written over, so no save reaches the disk
        /// until the file has been rewritten at his word.
        /// </summary>
        public bool HoldsOlderNames { get; private set; }

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        private static readonly object _instanceLock = new();
        private static CounterpointAgentLibrary? _instance;

        /// <summary>The app-wide library at the default storage location.</summary>
        public static CounterpointAgentLibrary Instance
        {
            get
            {
                lock (_instanceLock)
                    return _instance ??= new CounterpointAgentLibrary(DefaultStorageDirectory);
            }
        }

        private readonly string _filePath;
        private readonly string _formerFilePath;
        private readonly object _sync = new();
        private readonly List<CounterpointStyleAgentDefinition> _agents = new();

        /// <summary>
        /// A library over an explicit storage directory (tests point this at a
        /// temporary directory; the app uses <see cref="Instance"/>).
        /// </summary>
        public CounterpointAgentLibrary(string storageDirectory)
        {
            // D458 third amendment: saves go to the file named for today's whole note;
            // the former file is read, its drone lengths rescaled, while that one does
            // not exist yet, and is left untouched itself.
            _formerFilePath = Path.Combine(storageDirectory, FileName);
            _filePath = Serialization.ChrononScaleMigration.CurrentScalePath(_formerFilePath);
            Load();
        }

        /// <summary>Raised after any change to the agent set (save/delete).</summary>
        public event EventHandler? AgentsChanged;

        /// <summary>Snapshot of every agent, ordered by name for display.</summary>
        public IReadOnlyList<CounterpointStyleAgentDefinition> All
        {
            get
            {
                lock (_sync)
                    return _agents.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList();
            }
        }

        /// <summary>Look an agent up by its stable id; null when unknown.</summary>
        public CounterpointStyleAgentDefinition? ById(Guid agentId)
        {
            lock (_sync)
                return _agents.FirstOrDefault(a => a.AgentId == agentId);
        }

        /// <summary>
        /// Add the definition, or replace the existing one with the same
        /// <see cref="CounterpointStyleAgentDefinition.AgentId"/>, and persist.
        /// </summary>
        public void Save(CounterpointStyleAgentDefinition definition)
        {
            lock (_sync)
            {
                _agents.RemoveAll(a => a.AgentId == definition.AgentId);
                _agents.Add(definition);
                Persist();
            }
            AgentsChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Remove the agent with this id and persist; false when absent.</summary>
        public bool Delete(Guid agentId)
        {
            bool removed;
            lock (_sync)
            {
                removed = _agents.RemoveAll(a => a.AgentId == agentId) > 0;
                if (removed) Persist();
            }
            if (removed) AgentsChanged?.Invoke(this, EventArgs.Empty);
            return removed;
        }

        // ───────────────────── Persistence ─────────────────────

        // Storage envelope: the version wrapper around the shared per-agent DTO
        // (CounterpointStyleAgentDto), decoupled from the runtime record so the
        // record can grow without silently changing the file format.
        private sealed record LibraryDto(int Version, List<CounterpointStyleAgentDto> Agents);

        private void Load()
        {
            lock (_sync)
            {
                string? readPath = Serialization.ChrononScaleMigration.PathToRead(_formerFilePath, out bool rescale);
                if (readPath is null) return;
                try
                {
                    string json = File.ReadAllText(readPath);
                    if (Serialization.OlderSavedNames.Holds(json))
                    {
                        // Saved under names this build no longer reads: not read as
                        // today's. Where it is the very file a save would replace,
                        // no save reaches the disk until it is rewritten.
                        HoldsOlderNames = string.Equals(readPath, _filePath, StringComparison.OrdinalIgnoreCase);
                        Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("CounterpointAgents",
                            $"The agent library ({Path.GetFileName(readPath)}) was saved under older names and was not read"
                            + (HoldsOlderNames ? "; nothing is saved to that file until it is rewritten (the box at the program's start offers that)." : "."));
                        return;
                    }
                    var dto = JsonSerializer.Deserialize<LibraryDto>(json, SerializerOptions);
                    if (dto is null || dto.Version > CurrentVersion)
                    {
                        // Unreadable or from a newer build: leave the file alone and
                        // start empty; keep a copy so a later save can't destroy it.
                        BackUpUnreadableFile(readPath);
                        return;
                    }

                    _agents.Clear();
                    foreach (var a in dto.Agents)
                    {
                        if (rescale) Serialization.ChrononScaleMigration.Rescale(a.TextureSection);
                        _agents.Add(a.ToDefinition());
                    }
                    if (rescale)
                    {
                        Persist();
                        Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("Chronons",
                            $"Counterpoint agents rescaled to the 2026-11-06 whole note: {_agents.Count} agent(s), saved as {Path.GetFileName(_filePath)}.");
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[CounterpointAgentLibrary] Failed to load {readPath}: {ex.Message}");
                    BackUpUnreadableFile(readPath);
                }
            }
        }

        private static void BackUpUnreadableFile(string path)
        {
            try { File.Copy(path, path + ".unreadable-backup", overwrite: true); }
            catch { /* best effort */ }
        }

        private void Persist()
        {
            // Caller holds _sync.
            if (HoldsOlderNames)
            {
                // The file on disk holds agents this build did not read: writing
                // now would lose them.
                Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("CounterpointAgents",
                    "Not saved: the agent library on disk was saved under older names and has not been rewritten.");
                return;
            }
            try
            {
                var directory = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                    Directory.CreateDirectory(directory);

                var dto = new LibraryDto(
                    CurrentVersion,
                    _agents
                        .OrderBy(a => a.AgentId)
                        .Select(CounterpointStyleAgentDto.FromDefinition)
                        .ToList());

                File.WriteAllText(_filePath, JsonSerializer.Serialize(dto, SerializerOptions));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[CounterpointAgentLibrary] Failed to save {_filePath}: {ex.Message}");
            }
        }
    }
}
