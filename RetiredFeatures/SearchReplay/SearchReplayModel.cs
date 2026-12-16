using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // ─────────────────────────────────────────────────────────────────────────
    // Search Replay, stage 2: the replay state model. Pure and UI-free — it
    // turns a recorded trace into a scrubbable sequence of VISIBLE STEPS (the
    // ratified grain: one step = one visible change, a note appearing or a
    // note disappearing) and holds the set of provisionally placed notes at
    // the current position. Each step carries enough data to be applied in
    // BOTH directions, so seeking backward walks the same list in reverse —
    // no snapshots.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>One provisionally placed note in the replay's current state.</summary>
    public readonly record struct ReplayNote(
        int FreeSlot, int OnsetIndex, long StartChronons, long LengthChronons, int Pitch);

    /// <summary>
    /// One visible step, precomputed from the trace: the change itself plus
    /// the readout values current after it. <see cref="Decision"/> is the
    /// candidate-list preparation governing the step's (voice, onset) —
    /// its refusals plus the first <see cref="SonorityRefusalCount"/> entries
    /// of <see cref="SonorityRefusals"/> are the step's refusal marks.
    /// </summary>
    /// <param name="FigureName">C27 2b: the rhythm figure governing this
    /// step's note, where the search decided one (a florid voice's free given
    /// note); null for a note whose rhythm was statically given — a species
    /// voice's, a prescribed shape's, or a breath pre-statement's.</param>
    /// <param name="DeviceName">D124 Stage B: the placed note's
    /// dissonance-device identity ("suspension 4-3", "passing tone",
    /// "unlicensed dissonance", …), regenerated from the recorded enum byte;
    /// null when the note was judged consonant.</param>
    public sealed record ReplayStep(
        bool IsPlacement,
        int FreeSlot,
        string VoiceName,
        int OnsetIndex,
        long StartChronons,
        long LengthChronons,
        int Pitch,
        int MusicalPhraseIndex,
        double PhraseCostAfter,
        int SearchPhaseIndex,
        long PlacementsSoFar,
        DecisionPreparedTraceEvent? Decision,
        IReadOnlyList<CandidateRefusedTraceEvent> SonorityRefusals,
        int SonorityRefusalCount,
        string? FigureName = null,
        string? DeviceName = null);

    /// <summary>
    /// Replays a recorded search trace step by step. Position runs 0 (nothing
    /// placed yet) through <see cref="StepCount"/> (the search's last visible
    /// change applied).
    /// </summary>
    public sealed class SearchReplayModel
    {
        private readonly List<ReplayStep> _steps = new();
        private readonly List<PhaseStartedTraceEvent> _searchPhases = new();
        private readonly Dictionary<(int Slot, int Onset), ReplayNote> _placed = new();
        // Per step: the deepest musical phrase any placement of the CURRENT
        // search phase has reached (the engine's high-water reading, C9-10);
        // resets when a new search phase starts. -1 = nothing placed yet.
        private readonly List<int> _highWaterPhraseAfterStep = new();
        private readonly Dictionary<int, long> _phraseFirstChronons = new();

        public SearchReplayModel(IReadOnlyList<SearchTraceEvent> events)
        {
            if (events is null) throw new ArgumentNullException(nameof(events));
            BuildSteps(events);
        }

        /// <summary>Total visible steps (placements plus retractions).</summary>
        public int StepCount => _steps.Count;

        /// <summary>Current position: how many visible steps are applied.</summary>
        public int CurrentStep { get; private set; }

        /// <summary>The step most recently applied; null at position 0.</summary>
        public ReplayStep? CurrentStepInfo => CurrentStep == 0 ? null : _steps[CurrentStep - 1];

        /// <summary>The provisionally placed notes at the current position.</summary>
        public IReadOnlyCollection<ReplayNote> PlacedNotes => _placed.Values;

        /// <summary>How the run ended; null when the trace carries no ending.</summary>
        public RunEndedTraceEvent? Ending { get; private set; }

        /// <summary>The search phases (C9-9 creation order), for readouts.</summary>
        public IReadOnlyList<PhaseStartedTraceEvent> SearchPhases => _searchPhases;

        /// <summary>The fixed voices the search composed against, as recorded
        /// at the run's start — the given material a dead-end replay draws
        /// when no piece was assembled (ruling D39). Empty on a trace whose
        /// opening event was lost to the event cap.</summary>
        public IReadOnlyList<TracedFixedVoice> FixedVoices { get; private set; }
            = Array.Empty<TracedFixedVoice>();

        /// <summary>The deepest musical phrase reached by the current search
        /// phase at the current position (the seam floor's anchor, C9-10);
        /// null before any placement.</summary>
        public int? CurrentHighWaterPhraseIndex
        {
            get
            {
                if (CurrentStep == 0) return null;
                int p = _highWaterPhraseAfterStep[CurrentStep - 1];
                return p < 0 ? null : p;
            }
        }

        /// <summary>The earliest onset start the trace saw inside the given
        /// musical phrase; null for a phrase the search never touched.</summary>
        public long? FirstChrononOfPhrase(int phraseIndex)
            => _phraseFirstChronons.TryGetValue(phraseIndex, out long start) ? start : null;

        /// <summary>
        /// The refusal marks of the current step's (voice, onset): the
        /// enumeration-time refusals plus the sonority-test refusals recorded
        /// up to this position. Empty at position 0.
        /// </summary>
        public IReadOnlyList<RefusedPitch> CurrentRefusalMarks
        {
            get
            {
                var step = CurrentStepInfo;
                if (step is null) return Array.Empty<RefusedPitch>();
                var marks = new List<RefusedPitch>(
                    (step.Decision?.RefusedPitches.Count ?? 0) + step.SonorityRefusalCount);
                if (step.Decision is not null) marks.AddRange(step.Decision.RefusedPitches);
                for (int i = 0; i < step.SonorityRefusalCount; i++)
                    marks.Add(new RefusedPitch(
                        step.SonorityRefusals[i].Pitch, step.SonorityRefusals[i].Reason));
                return marks;
            }
        }

        /// <summary>Apply the next visible step. False at the end.</summary>
        public bool StepForward()
        {
            if (CurrentStep >= _steps.Count) return false;
            Apply(_steps[CurrentStep], forward: true);
            CurrentStep++;
            return true;
        }

        /// <summary>Take back the most recent visible step. False at position 0.</summary>
        public bool StepBackward()
        {
            if (CurrentStep == 0) return false;
            Apply(_steps[CurrentStep - 1], forward: false);
            CurrentStep--;
            return true;
        }

        /// <summary>Seek to an absolute position (clamped to the valid range).</summary>
        public void SeekTo(int step)
        {
            step = Math.Clamp(step, 0, _steps.Count);
            while (CurrentStep < step) StepForward();
            while (CurrentStep > step) StepBackward();
        }

        private void Apply(ReplayStep step, bool forward)
        {
            var key = (step.FreeSlot, step.OnsetIndex);
            // A placement applied forward and a retraction applied backward
            // both ADD the note; the two opposite cases remove it.
            if (step.IsPlacement == forward)
                _placed[key] = new ReplayNote(
                    step.FreeSlot, step.OnsetIndex,
                    step.StartChronons, step.LengthChronons, step.Pitch);
            else
                _placed.Remove(key);
        }

        /// <summary>The display wording of a recorded device byte — regenerated
        /// from the enum at read time (D124: the Detail sentence is never
        /// stored); null for a consonant placement, so the readout adds
        /// nothing.</summary>
        private static string? DeviceNameOf(byte deviceRole)
            => deviceRole == 0
                ? null
                : NoteRoles.DissonanceRoleMap.DisplayName(
                    (NoteRoles.DissonanceRole)deviceRole);

        private void BuildSteps(IReadOnlyList<SearchTraceEvent> events)
        {
            // Per (voice, onset): the governing decision and its accumulated
            // sonority-test refusals (the list is append-only; each step keeps
            // a count, so the step's marks are a stable prefix of it).
            var decisions = new Dictionary<(int Slot, int Onset),
                (DecisionPreparedTraceEvent? Decision, List<CandidateRefusedTraceEvent> Refusals)>();
            // Per (voice, onset): the live placement's data, so a retraction
            // step can be applied in reverse and can settle its phrase cost.
            var livePlacements = new Dictionary<(int Slot, int Onset), NotePlacedTraceEvent>();
            var phraseCosts = new Dictionary<int, double>();
            int searchPhase = -1;
            long placements = 0;
            int highWaterPhrase = -1;
            // C27 2b: the STANDING figure decisions per (voice, given note),
            // maintained while walking the trace, so each note step is
            // stamped with the figure governing it at the moment it happened.
            var standingFigures = new Dictionary<(int Slot, int Given), FigureDecidedTraceEvent>();

            string? FigureAt(int slot, int onset)
            {
                foreach (var f in standingFigures.Values)
                    if (f.FreeSlot == slot
                        && f.FirstAttackOnset <= onset && onset <= f.LastAttackOnset)
                        return f.Shape;
                return null;
            }

            // The phrase-start map is static per trace: the earliest onset
            // start seen per musical phrase, over decisions and placements.
            foreach (var e in events)
            {
                var (phrase, start) = e switch
                {
                    DecisionPreparedTraceEvent d => (d.PhraseIndex, d.StartChronons),
                    NotePlacedTraceEvent p => (p.PhraseIndex, p.StartChronons),
                    _ => (-1, 0L),
                };
                if (phrase >= 0
                    && (!_phraseFirstChronons.TryGetValue(phrase, out long known) || start < known))
                    _phraseFirstChronons[phrase] = start;
            }

            foreach (var e in events)
            {
                switch (e)
                {
                    case SearchStartedTraceEvent started:
                        FixedVoices = started.FixedVoices;
                        break;

                    case PhaseStartedTraceEvent phase:
                        _searchPhases.Add(phase);
                        searchPhase = _searchPhases.Count - 1;
                        highWaterPhrase = -1; // the engine's high water is per search phase
                        break;

                    case DecisionPreparedTraceEvent decision:
                        decisions[(decision.FreeSlot, decision.OnsetIndex)] =
                            (decision, new List<CandidateRefusedTraceEvent>());
                        break;

                    case CandidateRefusedTraceEvent refused:
                    {
                        var key = (refused.FreeSlot, refused.OnsetIndex);
                        if (!decisions.TryGetValue(key, out var entry))
                            decisions[key] = entry = (null, new List<CandidateRefusedTraceEvent>());
                        entry.Refusals.Add(refused);
                        break;
                    }

                    case NotePlacedTraceEvent placed:
                    {
                        var key = (placed.FreeSlot, placed.OnsetIndex);
                        livePlacements[key] = placed;
                        placements++;
                        double cost = phraseCosts.GetValueOrDefault(placed.PhraseIndex) + placed.SonorityCost;
                        phraseCosts[placed.PhraseIndex] = cost;
                        decisions.TryGetValue(key, out var entry);
                        if (placed.PhraseIndex > highWaterPhrase) highWaterPhrase = placed.PhraseIndex;
                        _steps.Add(new ReplayStep(
                            IsPlacement: true,
                            placed.FreeSlot, placed.VoiceName, placed.OnsetIndex,
                            placed.StartChronons, placed.LengthChronons, placed.Pitch,
                            placed.PhraseIndex, cost, searchPhase, placements,
                            entry.Decision,
                            entry.Refusals ?? (IReadOnlyList<CandidateRefusedTraceEvent>)Array.Empty<CandidateRefusedTraceEvent>(),
                            entry.Refusals?.Count ?? 0,
                            FigureAt(placed.FreeSlot, placed.OnsetIndex),
                            DeviceNameOf(placed.DeviceRole)));
                        _highWaterPhraseAfterStep.Add(highWaterPhrase);
                        break;
                    }

                    case FigureDecidedTraceEvent figure:
                        standingFigures[(figure.FreeSlot, figure.GivenIndex)] = figure;
                        break;

                    case FigureRetractedTraceEvent figureGone:
                        standingFigures.Remove((figureGone.FreeSlot, figureGone.GivenIndex));
                        break;

                    case NoteRetractedTraceEvent retracted:
                    {
                        var key = (retracted.FreeSlot, retracted.OnsetIndex);
                        if (!livePlacements.Remove(key, out var placed))
                            break; // an orphaned retraction: event-cap truncation
                        double cost = phraseCosts.GetValueOrDefault(placed.PhraseIndex) - placed.SonorityCost;
                        phraseCosts[placed.PhraseIndex] = cost;
                        decisions.TryGetValue(key, out var entry);
                        _steps.Add(new ReplayStep(
                            IsPlacement: false,
                            placed.FreeSlot, placed.VoiceName, placed.OnsetIndex,
                            placed.StartChronons, placed.LengthChronons, placed.Pitch,
                            placed.PhraseIndex, cost, searchPhase, placements,
                            entry.Decision,
                            entry.Refusals ?? (IReadOnlyList<CandidateRefusedTraceEvent>)Array.Empty<CandidateRefusedTraceEvent>(),
                            entry.Refusals?.Count ?? 0,
                            FigureAt(placed.FreeSlot, placed.OnsetIndex),
                            DeviceNameOf(placed.DeviceRole)));
                        _highWaterPhraseAfterStep.Add(highWaterPhrase);
                        break;
                    }

                    case RunEndedTraceEvent ended:
                        Ending = ended;
                        break;
                }
            }
        }
    }
}
