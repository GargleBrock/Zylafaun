using Zylafaun.Models;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Unit strategy for the standard projector pipeline: walks phrase/word children,
/// creates <see cref="ChantWordProjector"/> instances, and orchestrates each phrase
/// via <see cref="ChantPhraseOrchestrator"/>.
/// Applies when the unit has phrase children (α or β dominate, or no realization vector is set).
/// </summary>
public sealed class ProjectorPipelineUnitStrategy : IUnitStrategy
{
    /// <inheritdoc/>
    public ChantMelodyGenerator.ChantUnitResult? Generate(
        ChantUnitStrategyRequest req,
        CancellationToken cancellationToken = default)
    {
        int mode = req.UnitNode.Mode ?? 1;
        int finalisMidi = ChantMelodyGenerator.DefaultFinalisMidi(mode);

        var contract = ModalContract.Get(mode);

        // D489 first amendment: the chant counts its recitations as its words are made, so
        // the reciting tone is recited on more often than any participating tone.
        var recitationTally = new Grammar.RecitationTally();

        var unitChildren = req.UnitNode.Children.ToList();
        int phraseCount = 0;
        foreach (var child in unitChildren)
        {
            if (child is PhraseNode)
                phraseCount++;
        }

        if (phraseCount == 0)
            return null;

        var chantSectionState = new ChantSectionObligationState(contract, phraseCount);
        var schematics = new List<ChantMelodyGenerator.WordSchematic>();
        var phraseStartIndices = new List<int>();
        // Parallel to phraseStartIndices: the declared identity of each phrase,
        // consumed by the detect-only phrase-conformance audit (ISS-044).
        var phraseTypes = new List<Navigation.PhraseTypeKind?>();
        // Parallel again: each phrase's thesis amount from its resolved rhythmic
        // arsis–thesis dial (D434 first amendment), which broadens its cadence approaches.
        var phraseThesis = new List<double>();
        // And each phrase's arsis urgency amount (D443 second amendment).
        var phraseArsis = new List<double>();
        // And each phrase's arsis strengths (D443 fifth amendment): on a melodic opening, and
        // on a melisma.
        var phraseArsisStrengths = new List<Structure.CadenceApproachSlowing.ArsisStrengths>();

        // Resolve differentia target degree for psalm tone / gloria patri units.
        int? differentiaTargetDegree = null;
        if (req.UnitNode.DifferentiaId is { } diffId
            && req.UnitNode.ChantLevelKind is ChantLevelKind.PsalmTone or ChantLevelKind.GloriaPatri)
        {
            var diffEntry = DifferentiaLibrary.GetById(diffId);
            if (diffEntry is { } de)
            {
                string? pitchName = de.EndingPitch;
                int ordinal = DifferentiaLibrary.PitchNameToOrdinal(pitchName);
                string? finalisPitchName = DifferentiaLibrary.DegreeToPitchName(0, mode);
                int finalisOrdinal = finalisPitchName is not null
                    ? DifferentiaLibrary.PitchNameToOrdinal(finalisPitchName) : -1;
                if (ordinal >= 0 && finalisOrdinal >= 0)
                    differentiaTargetDegree = ordinal - finalisOrdinal;
            }
        }

        // The last phrase of the unit owns the FINAL cadence (terminatio); every other
        // phrase that cadences is a MEDIAL cadence (mediatio). Used below to resolve the
        // per-phrase triad-outline suppression strength (ISS-061).
        var lastPhrase = unitChildren.OfType<PhraseNode>().LastOrDefault();

        // Leap-debt carried ACROSS phrase boundaries within this unit (ISS-060).
        // The phrase orchestrator is per-phrase and used to drop any leap-debt
        // outstanding at a phrase's tail, so a fifth landing on a phrase's last
        // note was never answered. Threading FinalLeapDebt into the next phrase's
        // ProjectPhrase makes that next phrase open with the contrary compensation.
        // Resets here per unit (a fresh chant owes nothing inherited).
        int carriedLeapDebt = 0;

        // D294 ninety-fifth amendment: the last note sounded so far in this unit, handed to
        // each phrase's first word for the profile's join (the orchestrator's previous-tail
        // signal is phrase-scoped). Carried across rests; reset per unit.
        int? lastSoundedDegree = null;
        // D512 second amendment: the kind of the word that sounded it.
        MelodicSegmentKind? lastSoundedKind = null;

        foreach (var phraseChild in unitChildren)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (phraseChild is not PhraseNode phraseNode)
                continue;

            // A hole phrase (user-emptied) has no words to realize: it holds its place
            // and sounds as a rest of its own duration until refilled. Emit one rest
            // "word" spanning the phrase and move on.
            if (phraseNode.IsHole)
            {
                phraseStartIndices.Add(schematics.Count);
                phraseTypes.Add(phraseNode.PhraseTypeKind);
                phraseThesis.Add(0.0);
                phraseArsis.Add(0.0);
                phraseArsisStrengths.Add(Structure.CadenceApproachSlowing.ArsisStrengths.Default);
                schematics.Add(ChantMelodyGenerator.WordSchematic.Rest(
                    phraseNode.Label,
                    DurationToChronons(phraseNode.Duration),
                    mode, finalisMidi,
                    phraseNode.Id.ToString("N")));
                continue;
            }

            // Seed-tree mode (ISS-033): derive this phrase's seed from the unit's
            // effective seed; per-word seeds derive from it inside the helper, and
            // the phrase-scoped cell layer is seeded from it so cell-bearing
            // cadences are reproducible at phrase granularity.
            int? phraseSeed = req.UnitSeed is int unitSeed
                ? req.UnitNode.EffectiveSeedForChild(unitSeed, phraseNode)
                : (int?)null;

            // Per-phrase pitch-contour overrides: apply this phrase's overridden
            // contour dials (stepwise dominance / repercussion / obligation bias)
            // for the duration of its generation, restoring the global values when
            // the iteration ends. A phrase with no override snapshots and restores
            // identical values — a no-op — so it generates byte-identically.
            using var contourScope = PhraseContourScope.Begin(phraseNode.ContourOverrides);

            // Triad-outline suppression (ISS-061): resolve this phrase's opening and
            // cadence strengths from its override (else the global defaults), routing the
            // cadence strength to the FINAL default for the last phrase and the MEDIATIO
            // default for medial phrases. The gate reads these active strengths.
            var triadOv = phraseNode.ContourOverrides?.TriadSuppression;
            double effBeginning = triadOv?.Beginning ?? TriadOutlineParameters.DefaultBeginning;
            double effMediatio = triadOv?.Mediatio ?? TriadOutlineParameters.DefaultMediatio;
            double effFinal = triadOv?.Final ?? TriadOutlineParameters.DefaultFinal;
            double effCadence = ReferenceEquals(phraseNode, lastPhrase) ? effFinal : effMediatio;
            using var triadScope = TriadOutlineParameters.BeginScope(effBeginning, effCadence);

            var pairs = CreateProjectorsForPhrase(
                phraseNode, mode, finalisMidi, req.FragmentPicker, req.Rng,
                req.RealizationAlpha, req.RealizationBeta, req.RealizationGamma,
                req.FormulaMemory, req.UnitNode, req.ContrafactumIntraUnit, phraseSeed,
                req.ArsisThesisSuiteDefault, req.Profile,
                isUnitFinalPhrase: ReferenceEquals(phraseNode, lastPhrase),
                recitationTally: recitationTally);

            // Hole words inside this phrase carry no projector (skipped above) but must
            // still sound as rests at their position. Skip the phrase only when it has
            // nothing at all to contribute — no projectable words AND no hole words.
            var phraseWords = phraseNode.Children.OfType<WordNode>().ToList();
            bool hasHoleWords = phraseWords.Any(w => w.IsHole);
            if (pairs.Count == 0 && !hasHoleWords)
                continue;

            phraseStartIndices.Add(schematics.Count);
            phraseTypes.Add(phraseNode.PhraseTypeKind);
            var phraseBreath = ResolvePhraseBreath(req.ArsisThesisSuiteDefault, req.UnitNode, phraseNode);
            phraseThesis.Add(Structure.CadenceApproachSlowing.ThesisFromBreath(phraseBreath));
            phraseArsis.Add(Structure.CadenceApproachSlowing.ArsisFromBreath(phraseBreath));
            phraseArsisStrengths.Add(Structure.CadenceApproachSlowing.ArsisStrengthsFromBreath(phraseBreath));

            var cwds = pairs.Select(p => p.Cwd).ToList();

            // Inject differentia target degree into the final phrase's last ConjunctiveClosure
            // projector, steering the psalm-tone termination to the differentia's landing pitch.
            if (differentiaTargetDegree.HasValue && phraseChild == unitChildren[^1])
            {
                for (int i = cwds.Count - 1; i >= 0; i--)
                {
                    if (cwds[i].SegmentKind == MelodicSegmentKind.ConjunctiveClosure)
                    {
                        cwds[i].EndAnchorDegree = differentiaTargetDegree;
                        break;
                    }
                }
            }

            // Cell-variant selection must draw from a SEEDED stream. Seed-tree mode
            // derives a per-phrase rng; the legacy path threads the shared seeded
            // stream (req.Rng) instead of leaving cellRng null — passing null lets the
            // orchestrator fall back to an unseeded `new Random()`, which breaks
            // determinism (intermittent cadential-cell choice, e.g. β=1.0 tritones).
            // Only run the orchestrator when there are real (non-hole) words to project.
            if (cwds.Count > 0)
            {
                cwds[0].ProfileEntryPreviousNote = lastSoundedDegree;
                cwds[0].ProfileEntryPreviousKind = lastSoundedKind;
                var phraseResult = ChantPhraseOrchestrator.ProjectPhrase(
                    cwds, mode, chantSectionState, cancellationToken,
                    cellPlanner: null,
                    cellRng: phraseSeed is int ps ? new Random(ps) : req.Rng,
                    initialLeapDebt: carriedLeapDebt,
                    isUnitFinalPhrase: ReferenceEquals(phraseNode, lastPhrase),
                    // D532: the next phrase's first word, for this phrase's last word.
                    nextPhraseFirstKind: unitChildren
                        .Skip(unitChildren.IndexOf(phraseChild) + 1).OfType<PhraseNode>()
                        .SelectMany(p => p.Children.OfType<WordNode>().Where(w => !w.IsHole))
                        .FirstOrDefault()?.MelodicSegment);
                carriedLeapDebt = phraseResult.FinalLeapDebt;
            }

            // Walk the phrase's words in their authored order, interleaving rests for
            // holes with the projected output of the real words (pairs is in the same
            // child order, minus the holes).
            int pairCursor = 0;
            foreach (var word in phraseWords)
            {
                if (word.IsHole)
                {
                    schematics.Add(ChantMelodyGenerator.WordSchematic.Rest(
                        word.Label,
                        DurationToChronons(word.Duration),
                        mode, finalisMidi,
                        word.Id.ToString("N")));
                    continue;
                }

                if (pairCursor >= pairs.Count)
                    continue;
                var (wordNode, cwd) = pairs[pairCursor++];

                // Spine-lock enforcement (ISS-034, generalizing ISS-033): an explicit
                // lock on a node freezes its WHOLE subtree's content down to the surface.
                // So a word keeps its EXISTING schematic when it OR any ancestor — its
                // phrase, its unit, or the suite root — is locked; that ancestor chain is
                // the word's full downward spine in the chant timeline. Locking only
                // protects the path upward, so a deep-locked word does NOT freeze its
                // siblings (their phrase isn't itself locked). Manual pitch edits live in
                // LastSchematic (MainWindow.TryBackPropagateSelectedNotePitch), so a
                // hand-edited word on a locked spine is preserved too. The projector still
                // ran in ProjectPhrase above so unlocked neighbors get correct cell
                // context; we simply discard the preserved word's freshly-rolled output.
                bool onLockedSpine = wordNode.IsLocked
                    || phraseNode.IsLocked
                    || req.UnitNode.IsLocked
                    || req.SuiteRootLocked;
                var output = onLockedSpine && wordNode.LastSchematic is { } preserved
                    ? preserved
                    : cwd.Output;

                if (output is { } o)
                {
                    if (o.EstimatedChronons > 0)
                        wordNode.Duration = (double)o.EstimatedChronons / ChrononTime.CHRONONS_PER_QUARTER_NOTE;
                    else if (o.Degrees.Length > 0)
                        wordNode.Duration = o.Degrees.Length;

                    // The setter stamps SourceWordId/PhraseComponent; read it back so
                    // the emitted schematic carries provenance (as the original did).
                    wordNode.LastSchematic = o;
                    var stampedOutput = wordNode.LastSchematic ?? o;

                    schematics.Add(new ChantMelodyGenerator.WordSchematic(
                        cwd.SegmentKind,
                        cwd.Name,
                        stampedOutput));
                    if (!stampedOutput.Degrees.IsDefaultOrEmpty)
                    {
                        lastSoundedDegree = stampedOutput.Degrees[^1];
                        lastSoundedKind = cwd.SegmentKind;
                    }
                }
            }
        }

        return new ChantMelodyGenerator.ChantUnitResult(
            req.UnitNode.ChantLevelKind,
            req.UnitNode.Label,
            mode,
            schematics,
            null,
            phraseStartIndices,
            PhraseTypes: phraseTypes,
            PhraseThesis: phraseThesis,
            PhraseArsis: phraseArsis,
            PhraseArsisStrengths: phraseArsisStrengths);
    }

    /// <summary>
    /// The phrase's resolved breath: the suite-default arsis/thesis dials cascaded with the
    /// unit and phrase override bags, as the registral breath is. Its Rhythmic dial's weight
    /// times the Thesis Ritardando lean is the phrase's thesis amount (D434 first amendment,
    /// D443), times the Arsis Urgency lean its arsis amount (D443). Both 0 at neutral.
    /// </summary>
    private static Obligation.ArsisThesisControls ResolvePhraseBreath(
        Obligation.ArsisThesisControls? suiteDefault, ChantUnitNode unitNode, PhraseNode phraseNode)
        => Obligation.ArsisThesisControls.Cascade(
            suiteDefault ?? Obligation.ArsisThesisControls.Neutral,
            unitNode.ArsisThesisDialOverrides,
            phraseNode.ArsisThesisDialOverrides);

    // ──────────── Projector creation helpers ────────────

    private static List<(WordNode Word, ChantWordProjector Cwd)> CreateProjectorsForPhrase(
        PhraseNode phraseNode,
        int chantSectionMode,
        int chantSectionFinalisMidi,
        CentoFragmentPicker? fragmentPicker,
        Random rng,
        double realizationAlpha,
        double realizationBeta,
        double realizationGamma,
        FormulaMemory formulaMemory,
        ChantUnitNode unitNode,
        double contrafactumIntraUnit,
        int? phraseSeed = null,
        Obligation.ArsisThesisControls? arsisThesisSuiteDefault = null,
        Structure.Morphology.Profile.ProfileWordSource? profile = null,
        bool isUnitFinalPhrase = false,
        Grammar.RecitationTally? recitationTally = null)
    {
        var pairs = new List<(WordNode, ChantWordProjector)>();

        // ISS-071 Stage 1: project over the phrase's CONTENT words with each word's
        // position in the phrase known, so it can carry the phrase type's resolved
        // contour contract (entry binds the first word, target the last). Hole words
        // carry no content — they are emitted as rests by the caller — so they are
        // filtered out here exactly as the prior per-child guards did.
        var contentWords = phraseNode.Children.OfType<WordNode>()
            .Where(w => !w.IsHole).ToList();
        for (int wordIndex = 0; wordIndex < contentWords.Count; wordIndex++)
        {
            var wordNode = contentWords[wordIndex];

            // Mode inheritance: word-level override takes precedence
            int effectiveMode = wordNode.Mode ?? chantSectionMode;
            int effectiveFinalis = wordNode.Mode.HasValue
                ? ChantMelodyGenerator.DefaultFinalisMidi(effectiveMode)
                : chantSectionFinalisMidi;

            string? formulaRoleId = ResolveFormulaRoleId(wordNode.MelodicSegment, unitNode);

            // Seed-tree mode: each word draws from its own (stored or derived) seed,
            // so regenerating one word is independent of its siblings. Legacy mode
            // shares the single threaded stream.
            Random wordRng = phraseSeed is int ps
                ? new Random(phraseNode.EffectiveSeedForChild(ps, wordNode))
                : rng;

            var cwd = new ChantWordProjector
            {
                Id = $"cwp-{wordNode.Id:N}",
                Name = wordNode.Label,
                Offset = 0,
                Length = 1,
                SegmentKind = wordNode.MelodicSegment,
                Texture = wordNode.TextureState ?? Zylafaun.Views.Controls.StructuralTimeline.TextureState.SemiOrnate,
                // D375: the most specific Realization Vector slider that is set wins —
                // the word's, else its phrase's, else its unit's, else the suite's.
                Hint = wordNode.RealizationHint == RealizationHint.Any
                    ? ChantSuiteNode.RealizationHintFor(
                        (realizationAlpha, realizationBeta, realizationGamma),
                        unitNode, phraseNode, wordNode, wordRng)
                    : wordNode.RealizationHint,
                EndsUnit = isUnitFinalPhrase && wordIndex == contentWords.Count - 1,
                CentoReference = wordNode.CentoReference,
                Mode = effectiveMode,
                FinalisMidi = effectiveFinalis,
                FragmentPicker = fragmentPicker,
                Rng = wordRng,
                FormulaMemory = formulaMemory,
                // D489 first amendment: the unit's one recitation count.
                RecitationTally = recitationTally,
                FormulaRoleId = formulaRoleId,
                // D294 ninety-fifth amendment: the profile's request, when the suite's
                // words are the profile's, asked with the word's kind when it is made (the
                // profile draws its note count; the length read below is the walker's).
                ProfileRequestFor = profile is null
                    ? null
                    : kind => profile.RequestFor(kind, phraseNode, unitNode, effectiveMode),
                // D462 fourth amendment: the suite's syllable model, for the words the profile
                // does not make (a stored word, the walker's): their marks laid on their notes.
                SyllableModel = profile?.SyllableModel,
                // D524: an ordinary (Body) word may be a single note, as one in five of the
                // corpus's are; every other kind keeps two at least. D435 second amendment:
                // so may the opening word (Initium) while its note count is the corpus's
                // (1.7% of the corpus's opening words are one note). D435 eighth amendment: the
                // opening word is no longer held to ten notes while its length is drawn by the next
                // word (22% of the corpus's opening words are longer). D294 hundred-and-sixth
                // amendment: the count is the word's own notes', not its timeline length.
                TargetDegreeCount = Math.Clamp(
                    NoteCountToMake(wordNode),
                    wordNode.MelodicSegment == MelodicSegmentKind.Body
                        || (wordNode.MelodicSegment == MelodicSegmentKind.Initium
                            && WalkerParameters.Current.Opening.NoteCountFromCorpus) ? 1 : 2,
                    wordNode.MelodicSegment == MelodicSegmentKind.Initium
                        && WalkerParameters.Current.Opening.NoteCountFromCorpus
                        && WalkerParameters.Current.Opening.LengthByNextWord ? int.MaxValue : 10),
                ContrafactumIntraUnit = contrafactumIntraUnit,
                // Register licensing (2026-06-11): the phrase type declares who
                // owns the high register; recitation/cadential phrases are homed
                // to the tenor's neighborhood, climactic/melismatic stay free.
                RegisterCeilingDegree = PhraseTypeRegisterPolicy.CeilingFor(
                    phraseNode.PhraseTypeKind, effectiveMode),
                // ISS-071 Stage 1: the fine phrase type's resolved contour contract,
                // tagged with this word's position in the phrase. Inert until Stages
                // 2/3 consume it; null when the phrase carries no type.
                PhraseContract = PhraseRealizationContract.For(
                    phraseNode.PhraseTypeKind,
                    ModalContract.Get(effectiveMode),
                    contentWords.Count == 1 ? PhraseWordPosition.Sole
                        : wordIndex == 0 ? PhraseWordPosition.First
                        : wordIndex == contentWords.Count - 1 ? PhraseWordPosition.Last
                        : PhraseWordPosition.Interior),
                // ISS-070 Stage 6: the phrase's resolved Registral breath (the cascade
                // suite→unit→phrase, derived from the Registral dial). Couriered to the
                // walker, which consumes it only when the contour gate is on. Null when
                // inert, so the walk is byte-identical by default.
                RegistralBreath = ResolveRegistralBreath(arsisThesisSuiteDefault, unitNode, phraseNode)
            };

            pairs.Add((wordNode, cwd));
        }

        // D443 twenty-first amendment: the registral breath's crest (nothing at a lean of 0).
        ApplyRegistralCrest(pairs, chantSectionMode, phraseSeed, rng,
            Obligation.ArsisThesisControls.Cascade(
                arsisThesisSuiteDefault ?? Obligation.ArsisThesisControls.Neutral,
                unitNode.ArsisThesisDialOverrides,
                phraseNode.ArsisThesisDialOverrides).ApexPosition);

        return pairs;
    }

    /// <summary>Makes the crest's own random stream from the phrase's seed.</summary>
    private const int RegistralCrestSeedMask = 0x43524553;

    /// <summary>
    /// D443 twenty-first amendment (the registral breath's second half,
    /// <see cref="Modal.RegistralCrest"/>): gives the phrase's words their crest. A rising
    /// breath (lean above 0): ONE ordinary (Body) word — a walked one where the phrase has one,
    /// the nearest to the apex position — is made the phrase's apex word and told the crest it
    /// must climb to, lean × span × reach steps above the reciting tone. A settling breath (lean
    /// below 0): every word is told the height the phrase is held under, the reciting tone +
    /// (1 + lean) × span × reach steps. A fraction of a step is decided by chance, from a
    /// stream of the phrase's own, so the words' own draws are the same with and without it.
    /// A lean of 0, or the Walker's "Registral crest reach" at 0, changes nothing.
    /// </summary>
    internal static void ApplyRegistralCrest(
        List<(WordNode Word, ChantWordProjector Cwd)> pairs, int mode, int? phraseSeed, Random rng, double? apexPosition)
    {
        if (pairs.Count == 0 || pairs[0].Cwd.RegistralBreath is not { } drive) return;
        double lean = drive.AscentBiasDelta;
        double reach = WalkerParameters.Current.Gravity.RegistralCrestReach;
        if (lean == 0.0 || !(reach > 0) || !ModalContract.IsValidMode(mode)) return;

        int tenor = ModalContract.Get(mode).TenorDegree;
        double span = Modal.RegistralCrest.SpanFor(mode) * reach;
        var crestRng = phraseSeed is int ps ? new Random(ps ^ RegistralCrestSeedMask) : rng;

        if (lean > 0)
        {
            int lift = Modal.RegistralCrest.WholeSteps(lean * span, crestRng);
            if (lift <= 0) return;
            var able = Enumerable.Range(0, pairs.Count)
                .Where(i => pairs[i].Cwd.SegmentKind == MelodicSegmentKind.Body)
                .ToList();
            var walked = able.Where(i => pairs[i].Cwd.Hint is RealizationHint.Stochastic or RealizationHint.Any).ToList();
            if (walked.Count > 0) able = walked;
            if (able.Count == 0) return;
            double at = Math.Clamp(apexPosition ?? Modal.RegistralCrest.DefaultApexPosition, 0.0, 1.0) * (pairs.Count - 1);
            int apex = able.OrderBy(i => Math.Abs(i - at)).First();
            pairs[apex].Cwd.RegistralBreath = drive with { CrestDegree = tenor + lift };
        }
        else
        {
            int room = Modal.RegistralCrest.WholeSteps((1 + lean) * span, crestRng);
            foreach (var (_, cwd) in pairs)
                cwd.RegistralBreath = drive with { CrestCeiling = tenor + room };
        }
    }

    /// <summary>
    /// Resolves the phrase's effective Registral breath (ISS-070 Stage 6): cascades the
    /// suite-default arsis/thesis dials with the unit and phrase override bags, then derives
    /// the registral drive from the resolved Registral dial. Returns null when the drive is
    /// inert (an unbiased or weight-0 Registral dial), so the walker stays byte-identical.
    /// </summary>
    private static Modal.RegistralBreathDrive? ResolveRegistralBreath(
        Obligation.ArsisThesisControls? suiteDefault, ChantUnitNode unitNode, PhraseNode phraseNode)
    {
        var resolved = Obligation.ArsisThesisControls.Cascade(
            suiteDefault ?? Obligation.ArsisThesisControls.Neutral,
            unitNode.ArsisThesisDialOverrides,
            phraseNode.ArsisThesisDialOverrides);
        var drive = Modal.RegistralBreathDrive.FromDial(resolved.Registral);
        return drive.IsNeutral ? null : drive;
    }

    /// <summary>
    /// The number of notes the walker is asked to make a word with (D294 hundred-and-sixth
    /// amendment, extending the ninetieth's "the generator stops reading a word's timeline
    /// length as its note count" to the walker's words; ISS-111): the count of the word's own
    /// notes when it has them - the tree's draft's, or the last generation's, or a hand edit's -
    /// and its timeline length only when it has none. A generation writes the word's length back
    /// as its rhythm's length in crotchets, which is not its note count, so reading the length
    /// made every further generation of the same tree shorter.
    /// </summary>
    internal static int NoteCountToMake(WordNode wordNode)
        => wordNode.LastSchematic is { Degrees.IsDefaultOrEmpty: false } notes
            ? notes.Degrees.Length
            : (int)Math.Round(wordNode.Duration);

    /// <summary>
    /// Converts a tree node's <see cref="ChantTimelineNode.Duration"/> (quarter-note
    /// units) into chronons for a hole's rest span, with a one-chronon floor so a hole
    /// always occupies time.
    /// </summary>
    private static ulong DurationToChronons(double quarterNoteDuration)
    {
        double q = quarterNoteDuration > 0 ? quarterNoteDuration : 1.0;
        return (ulong)System.Math.Max(1.0, System.Math.Round(q * ChrononTime.CHRONONS_PER_QUARTER_NOTE));
    }

    private static string? ResolveFormulaRoleId(MelodicSegmentKind kind, ChantUnitNode unitNode)
    {
        if (!FormulaMemory.RecurringKinds.Contains(kind))
            return null;

        // Differentia identity must align with DifferentiaLibrary so the same
        // antiphon → psalm-tone conjunction reuses the same realized differentia
        // across the run. Fall back to the unit id when no differentia has been stamped yet.
        if (kind == MelodicSegmentKind.ConjunctiveClosure)
        {
            return unitNode.DifferentiaId is { Length: > 0 } id
                ? $"differentia:{id}"
                : $"differentia:unit:{unitNode.Id:N}";
        }

        return $"{kind}:unit:{unitNode.Id:N}";
    }
}
