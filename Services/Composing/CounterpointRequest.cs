using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// Ruling C224 stage 2 (2027-01-01, his words: "an agent may be applied over a long span. That
    /// span might include areas where different numbers of voices are engaged at different times
    /// within the span, so it must be able to adapt on the fly", and before: the user holds a voice
    /// silent "by placing rests in the voices they want to hold silent and artifacts in the voices
    /// they want written"). One stretch in which one generated voice stays silent: the voice by its
    /// side of the melody and its place on that side (as <c>GeneratedVoice</c> and the composer's
    /// free voices name it), and the stretch from <paramref name="Start"/> to <paramref name="End"/>
    /// in chronons from the span's start. It holds whole measures of the score.
    /// </summary>
    public sealed record VoiceSilence(bool Above, int StackIndex, long Start, long End);

    /// <summary>
    /// The ONE request the counterpoint deployment takes (ruling C126, 2026-11-09): what the
    /// agent is to write, gathered by whoever calls it. Two callers build it — the Counterpoint
    /// Agent Studio's Audit (the TEST shape: a seed, the mode asked for whole, a chant picked
    /// from the store or commissioned from the chant generator, D473 second amendment) and the
    /// score (the AGENT shape, D473: a span of the score whose sketch names the idiom and its
    /// mode, the material standing in the span, the channels to write into — the fields of that
    /// shape are added as they are honoured, in the steps after this one). The engine never
    /// learns which caller it served, so the test mode stays reachable by pressing Audit.
    /// </summary>
    /// <param name="Agent">The style agent to deploy.</param>
    /// <param name="Seed">The run's seed; the same request and seed write the same piece.</param>
    /// <param name="Mode">The mode asked for — its final, the mode, authentic or plagal (the
    /// sketch's mode attribute, D473 first amendment). Null = the default modal home, D Dorian,
    /// until every caller supplies one.</param>
    /// <param name="GivenMelody">The melody given to the agent: under the Cantus firmus
    /// approach the chant that sounds as it stands; under Chant paraphrase the source of the
    /// soggetti. Null = commissioned from <paramref name="Commissioner"/>.</param>
    /// <param name="Commissioner">Supplies a chant in the requested mode when none is given —
    /// the test shape's chant generator. Null = a request with no melody fails.</param>
    /// <param name="CountsOverride">The composition system's free-voice count authority
    /// (ISS-089); null lets the texture unit's user-set counts govern.</param>
    /// <param name="SonorityAnalyzer">Ruling C9-15: a specific analyzer for the whole-sonority
    /// arbiter; null = the system's Default analyzer asset.</param>
    /// <param name="TraceRecorder">Search Replay: a caller-owned recorder of the engine's
    /// search; pure observation.</param>
    /// <param name="TimeGovernor">Ruling C43: the run's wall-clock allotment; null = ungoverned
    /// (tests, sweeps, every headless caller).</param>
    /// <param name="CaptureAnnotations">Ruling C50: whether emission builds the full per-note
    /// annotation record.</param>
    /// <param name="GivenToneChanges">The hot-spot advisor (C118): the changes to the given line
    /// the user has accepted at earlier dead ends of this seed.</param>
    /// <param name="ContinueAfterChange">Ruling C123: the music kept from the dead end where the
    /// last change was accepted; null = the whole piece is written.</param>
    /// <param name="Span">The agent shape (C126 step 3): the span of the score the agent is
    /// applied to, in the score's chronons. Its length is the piece's extent — under Chant
    /// paraphrase the form planner fits its points inside it (C37.2); under Cantus firmus the
    /// melody standing in it is the cantus. Null = the test shape, the melody's own length.</param>
    /// <param name="MelodyPhrases">The phrases of a <paramref name="GivenMelody"/> that carries no
    /// generator recipe (a melody read from the score), relative to the melody's start. Null = the
    /// melody's recipe supplies them.</param>
    /// <param name="StandingMaterial">The agent shape: the notes already standing in the span on
    /// the channels the agent does not write — heard and judged by every voice, never changed,
    /// relative to the span's start. Null or empty = nothing stands there.</param>
    public sealed record CounterpointRequest(
        CounterpointStyleAgentDefinition Agent,
        long Seed,
        // Ruling C170 (2026-12-04): one of the six modes the agent writes in (the four of the
        // chant idiom, Aeolian and Ionian), authentic or plagal. A chant's mode converts to it.
        PolyphonyModeSignature? Mode = null,
        MelodyAsset? GivenMelody = null,
        ICantusFirmusCommissioner? Commissioner = null,
        ChrononSpan? Span = null,
        IReadOnlyList<ChrononSpan>? MelodyPhrases = null,
        IReadOnlyList<Generators.Counterpoint.JointVoiceSearch.FixedVoiceSpec>? StandingMaterial = null,
        (int Above, int Below)? CountsOverride = null,
        Analysis.Harmony.DissonanceProfile? SonorityAnalyzer = null,
        Generators.Counterpoint.JointVoiceSearch.SearchTraceRecorder? TraceRecorder = null,
        Generators.Counterpoint.JointVoiceSearch.SearchTimeGovernor? TimeGovernor = null,
        bool CaptureAnnotations = true,
        IReadOnlyList<CantusToneSuggestion>? GivenToneChanges = null,
        Generators.Counterpoint.JointVoiceSearch.ContinueAfterChange? ContinueAfterChange = null,
        // Ruling C147 (2026-11-20): whether the deployment itself puts a piece whose last
        // chord breaks one of the style's rules for it to the user (LastChordNegotiation).
        // False where the caller asks for itself: the seed trial, whose seeds run at once
        // and only the one that would be written is put.
        bool AskAboutLastChord = true,
        // Ruling C168 (2026-12-04): the agent shape under the writing technique By length
        // pitch together. True = the given melody STANDS IN THE SCORE the agent is applied
        // over, so it sounds and every generated voice is judged against it, whatever the
        // agent's Soggetto source and the style value "Chant sounds under note by note" say
        // (the notes standing in a span stay and are heard, C126 third amendment); the
        // request's standing material is the notes on the span's other staves, heard the
        // same way. False = the Audit's shape.
        bool GivenMelodyStandsInTheScore = false,
        // C168: the scouting of the passage (C165) done once, by whoever built the request,
        // so that the same request deployed again (another seed, many seeds at once) does
        // not scout again and puts no question about a rest a second time. Null = the
        // technique scouts the given melody when it deploys.
        PassageScouting? Scouting = null,
        // Ruling C169 first amendment (2026-12-05): the phrases the melody opens in long even
        // notes at which the user chose a chordal block in the place of the point of imitation,
        // each named by the time its melody's first note is struck, in the technique's search
        // time (PhraseOpeningInLongEvenNotes.MelodyStart, as
        // ByLengthPitchTogetherWriting.PhraseOpeningsOf reports it). Null or empty = none.
        IReadOnlyList<long>? ChordalBlockOpenings = null,
        // Ruling C190 (2026-12-16): music sounds in the score in the bar before the span, so the
        // passage is no opening and the style's rules for one are not applied.
        bool FollowsOtherMusic = false,
        // Ruling C224 stage 2 (2027-01-01): the stretches of the span in which a generated voice
        // is to stay silent, because the user set rests there in the staff chosen for it. Null
        // or empty = every voice is written over the whole span.
        IReadOnlyList<VoiceSilence>? VoicesSilent = null)
    {
        /// <summary>The default modal home, D Dorian on D4, asked for when no caller names a mode.</summary>
        public static ModeContext DefaultModalHome { get; } = new(
            Finalis: 62,
            PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11),
            AllowFicta: true);

        /// <summary>The engine's reading of the requested mode: the final as a MIDI pitch in the
        /// fourth octave and the mode's diatonic collection; the default home when none is named.</summary>
        public ModeContext ModeContextOrDefault => Mode is null ? DefaultModalHome : ModeContextOf(Mode);

        /// <summary>
        /// The engine's mode context for a mode signature: the collection is the diatonic
        /// set in which the final stands on the mode's degree (Dorian the second, Phrygian the
        /// third, Lydian the fourth, Mixolydian the fifth, and by ruling C170 Aeolian the sixth
        /// and Ionian the first), the final placed in the fourth octave
        /// (C4 to B4), as D Dorian's D4 of the default home. Authentic or plagal does not change
        /// the collection; it tells where the voices lie against the final (D473 first
        /// amendment), which the part-range draw reads.
        /// </summary>
        public static ModeContext ModeContextOf(PolyphonyModeSignature mode)
        {
            if (mode is null) throw new ArgumentNullException(nameof(mode));
            int[] majorSteps = { 0, 2, 4, 5, 7, 9, 11 };
            int degree = PolyphonyModeSignature.MajorScaleDegreeOf(mode.Mode);
            int finalPc = mode.Key.TonicPitchClass;
            int tonicPc = ((finalPc - majorSteps[degree]) % 12 + 12) % 12;
            var pcs = majorSteps.Select(s => (tonicPc + s) % 12).OrderBy(x => x).ToImmutableArray();
            return new ModeContext(Finalis: 60 + finalPc, PitchClasses: pcs, AllowFicta: true);
        }
    }
}
