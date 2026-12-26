using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Generators.Counterpoint.Texture
{
    // ─────────────────────────────────────────────────────────────────────────
    // The texture planner's SEAM HALF (ruling C34 item 1; plan in
    // Design, etc/SEAM_TEXTURE_PLAN.md; defaults ratified by the C34 second
    // amendment, all settable data per C20.6).
    //
    // The absence it corrects: every phrase boundary was a full stop — all
    // voices arriving together, one semibreve of total silence, a fresh
    // start. The corpus's seams are the opposite (§8.3: full ensemble 72.9%,
    // the resting voice rotates 73%; §2.7: 58% of cadential preparations do
    // not complete).
    //
    // The planner is a PURE function of (given voice, phrases, free slots,
    // cadence plans, imitation plans, options, seed) — no search state, no
    // UI (ruling D78). Its draws are hash-based and deterministic: same
    // inputs, same plan, forever.
    //
    // LATTICE RULE (FREE_FABRIC_MODE_PLAN §4): entries key on boundary
    // indices and given-note indices only. The seam's LOCATION in time is
    // the engine's to read from the phrase spans — in the chant-clocked
    // mode that is the C12 breath; in the free-fabric mode it will be
    // whatever the form plan put there.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>How a planned cadence is evaded instead of completing
    /// (corpus §2.7's four built kinds). Drawn here; REALIZED by the cadence
    /// planner (item 1 piece C). Values may be persisted later: append-only.</summary>
    public enum EvasionKind
    {
        /// <summary>The cantizans' resolution deflects off the expected
        /// close.</summary>
        Deflected = 0,
        /// <summary>The bass-role voice rests at the resolution moment.</summary>
        RestsAtResolution = 1,
        /// <summary>The lowest planned voice steps up into the arrival
        /// instead of the licensed leap.</summary>
        StepsUp = 2,
        /// <summary>The arrival tone is struck again as the next point's
        /// first entry — the elision case.</summary>
        Restruck = 3,
    }

    /// <summary>The evasion drawn for one boundary's cadence: which SLOT
    /// evades, and how.</summary>
    public sealed record CadenceEvasion(int Slot, EvasionKind Kind);

    /// <summary>One planned bridge: <paramref name="Slot"/> sounds through
    /// the seam on <paramref name="Pitch"/> — its own planned cadence close
    /// carried across the gap. The closes of one arrival are mutually
    /// consonant, so bridges never clash with each other; nothing else
    /// sounds in the gap except imitation pre-statements, which the engine's
    /// treatment grammar judges as always.</summary>
    public sealed record SeamBridge(int Slot, int Pitch);

    /// <summary>One boundary's seam plan (between phrase
    /// <paramref name="Boundary"/> and <paramref name="Boundary"/> + 1).
    /// <paramref name="RestingSlots"/> voices are planned OUT through the
    /// seam region: their opening given notes in the next phrase — from
    /// <paramref name="RestFromGivenIndex"/> up to (exclusive)
    /// <paramref name="RestEntryGivenIndex"/>, both absolute given indices —
    /// are removed, so the rest is real planned silence, rotated seam to
    /// seam.
    /// <para><paramref name="GapStartChronons"/>/<paramref name="GapEndChronons"/>
    /// carry the seam's LOCATION — the silence between the boundary phrase's
    /// last sounding given note and the next phrase's first (the lattice
    /// rule: the plan carries the location, never assumes the breath). The
    /// FORM TREE's phrase spans tile the timeline (breaths absorb into leaf
    /// edges), so the spans alone cannot name the gap. Equal values = no
    /// gap, nothing to bridge.</para>
    /// <para><paramref name="RestEndsAtBarMiddle"/> (ruling C177 third amendment,
    /// 2026-12-10, an experiment): the rest ends at the middle of its last given note,
    /// <paramref name="RestEntryGivenIndex"/> - 1: the search removes the given notes before
    /// that one and gives the resting voice a minim of rest and a note there (the bar
    /// rhythm <c>RestThenNote</c>), so the rest is a minim shorter and the voice enters at
    /// a bar's middle. The planners still read the whole span as the voice's rest and keep
    /// clear of it.</para></summary>
    public sealed record SeamPlanEntry(
        int Boundary,
        IReadOnlyList<SeamBridge> Bridges,
        IReadOnlyList<int> RestingSlots,
        int RestFromGivenIndex,
        int RestEntryGivenIndex,
        long GapStartChronons,
        long GapEndChronons,
        CadenceEvasion? Evasion,
        bool RestEndsAtBarMiddle = false);

    /// <summary>The seam planner's user-facing values (C20.6, the playground
    /// philosophy: values are data). Defaults per the C34 second amendment,
    /// from the measured corpus.</summary>
    public sealed record SeamPlannerOptions(
        bool PlanSeams = true,
        // §2.7: 58% of cadential preparations do not complete. Ruling C156
        // (2026-11-25): the share is the style's (CadenceProfile.EvasionRate);
        // null = the profile's own default, Palestrina's 58%. Until C156 this
        // record held its own copy of the same 58%. The piece's FINAL phrase
        // never evades (§2.8; structural — the last boundary precedes it, so
        // the final cadence is simply never drawn on).
        CadenceProfile? Cadence = null,
        // The mix of the four built kinds of evasion is the style's too (ruling C202:
        // CadenceProfile.EvadedBy…Weight).
        // The share of the seams at which a voice rests, and the share of those rests that go
        // to another voice than the one before. Ruling C202: the style's (TextureProfile: a
        // resting voice at the share of time in which not every voice is active, his
        // 1 - 0.808; SubsetRotationShare, his 0.838), handed in by the composer through
        // <see cref="Of"/>; the defaults are Palestrina's.
        double RestRate = 0.192,
        double RestRotationRate = 0.838,
        // How far into the next phrase the resting voice stays out, in
        // given notes past the phrase's first (reduced sections median 12
        // quarters ≈ 3 semibreves). [DESIGNER] within the measured band. C202: the style's
        // (TextureProfile.RestIntoTheNextPhraseGivenNotes).
        int RestExtensionGivenNotes = 3,
        // Bridges per seam. Ruling C107 (2026-11-03): EVERY voice with a
        // planned close carries across (int.MaxValue), save the seam's planned
        // rester and the next point's pre-stating leader — the corpus's voices
        // rest in turn, not together (four-voice movements: one voice alone
        // 1.8% of the time, a general pause 0.6% of resolved arrivals), and
        // the breath with one or two bridges left the leader alone. 2 = the
        // C34 [DESIGNER] even draw between one and two bridges.
        int MaxBridges = int.MaxValue,
        // Ruling C177 third amendment (2026-12-10, an experiment of the technique By
        // length pitch together, 0 as shipped): the share of the planned rests that end
        // at the middle of their last bar (the voice enters there, the rest a minim
        // shorter). Palestrina's rests of a semibreve or more inside a voice end at a
        // bar's middle at 61.5%; the program's rests at a seam, none.
        double RestEndsAtBarMiddleShare = 0,
        // Ruling C182 (2026-12-12, an experiment of the technique By length pitch together,
        // off as shipped): the plan's line holds full stops (a closing note two bars long,
        // then one silent bar: ChantLedPlanBuilder.IsFullStop). At such a boundary no voice
        // carries its closing tone across the silent bar, the cadence is never evaded, and
        // no voice is planned out of the next section's first bars (every voice has just
        // rested).
        bool FullStops = false,
        // Ruling C203 first amendment (2026-12-25): the share of the style's statements of a
        // soggetto that the voice comes to from a rest (ImitationProfile.StatementsAfterARestShare).
        // At that share of the joins before a section in which a soggetto is stated no voice is
        // rested here: the voices rest before their statements, and a rest at the join as well
        // only began another phrase without the soggetto.
        double RestsStandBeforeStatementsShare = 0)
    {
        public static SeamPlannerOptions PracticeDefault { get; } = new();

        /// <summary>Ruling C202: the options with a style's figures; a profile the style does
        /// not state is Palestrina's.</summary>
        public static SeamPlannerOptions Of(TextureProfile? texture, CadenceProfile? cadence)
        {
            texture ??= PalestrinaCorpusProfiles.Texture;
            return PracticeDefault with
            {
                Cadence = cadence,
                RestRate = Math.Round(1 - texture.FullEnsembleTimeShare, 9),
                RestRotationRate = texture.SubsetRotationShare,
                RestExtensionGivenNotes = texture.RestIntoTheNextPhraseGivenNotes,
            };
        }
    }

    /// <summary>Builds the per-boundary seam plans (deterministic).</summary>
    public static class SeamPlanner
    {
        public static IReadOnlyList<SeamPlanEntry> Plan(
            IReadOnlyList<VoiceEvent> cf,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            IReadOnlyList<FreeVoiceSlotSpec> freeSlots,
            IReadOnlyList<Cadences.CadencePlanEntry>? cadencePlans,
            IReadOnlyList<Imitation.ImitationPlanEntry>? imitationPlans,
            SeamPlannerOptions options,
            long seed)
        {
            if (cf is null) throw new ArgumentNullException(nameof(cf));
            if (phrases is null) throw new ArgumentNullException(nameof(phrases));
            if (freeSlots is null) throw new ArgumentNullException(nameof(freeSlots));
            if (!options.PlanSeams || phrases.Count < 2 || cf.Count == 0)
                return Array.Empty<SeamPlanEntry>();

            // Florid slots only — bridges and planned rests are realized
            // through the florid machinery (injected gap columns, removed
            // opening slots); a species voice keeps its contract untouched
            // (the C10-11 discipline, as the imitation planner holds it).
            var floridSlots = Enumerable.Range(0, freeSlots.Count)
                .Where(i => freeSlots[i].Species == SpeciesLevel.Florid)
                .ToList();
            if (floridSlots.Count == 0) return Array.Empty<SeamPlanEntry>();

            // Given-note indices per phrase — the imitation planner's reading.
            int PhraseOf(long start)
            {
                int p = 0;
                for (int i = 0; i < phrases.Count; i++)
                    if (phrases[i].Start <= (ulong)start) p = i; else break;
                return p;
            }
            var firstOf = new int[phrases.Count];
            var lastOf = new int[phrases.Count];
            for (int p = 0; p < phrases.Count; p++) { firstOf[p] = -1; lastOf[p] = -1; }
            for (int g = 0; g < cf.Count; g++)
            {
                int p = PhraseOf(cf[g].StartChronons);
                if (firstOf[p] < 0) firstOf[p] = g;
                lastOf[p] = g;
            }

            // Each phrase's planned closes: (slot → close pitch), from the
            // cadence plan's last pin per voice — the bridge material.
            var closesByPhrase = new Dictionary<int, List<(int Slot, int Pitch)>>();
            if (cadencePlans is not null)
                foreach (var entry in cadencePlans)
                {
                    var closes = new List<(int, int)>();
                    foreach (var vp in entry.Voices)
                        if (vp.Pins.Count > 0)
                            closes.Add((vp.Slot, vp.Pins[^1].Pitch));
                    if (closes.Count > 0) closesByPhrase[entry.Phrase] = closes;
                }

            // The next phrase's first planned entrant must not be rested out.
            // A Form B leader pre-stating in the breath is never a bridge
            // either (C107): its breath tones fill the gap, and a bridge pinned
            // there wrote the old close over its first pre-statement tone.
            var leaderOfPhrase = new Dictionary<int, int>();
            var preStatersOfPhrase = new Dictionary<int, HashSet<int>>();
            if (imitationPlans is not null)
                foreach (var point in imitationPlans)
                {
                    var firstEntry = point.Entries
                        .OrderBy(e => e.EntryGivenIndex)
                        .FirstOrDefault();
                    if (firstEntry is not null)
                        leaderOfPhrase[point.Phrase] = firstEntry.Slot;
                    foreach (var entry in point.Entries)
                        if (entry.BreathTones.Count > 0)
                            (preStatersOfPhrase.TryGetValue(point.Phrase, out var set)
                                ? set : preStatersOfPhrase[point.Phrase] = new HashSet<int>()).Add(entry.Slot);
                }

            // Ruling C109: a point's entries run on past the cadences inside
            // it, so a voice may be stating the soggetto across a boundary, or
            // entering just after it — such a voice is never the planned
            // rest there. Its statement tones and entry, per slot.
            var statedGiven = new Dictionary<int, HashSet<int>>();
            if (imitationPlans is not null)
                foreach (var point in imitationPlans)
                    foreach (var entry in point.Entries)
                    {
                        if (!statedGiven.TryGetValue(entry.Slot, out var set))
                            statedGiven[entry.Slot] = set = new HashSet<int>();
                        set.Add(entry.EntryGivenIndex);
                        foreach (var pin in entry.Pins) set.Add(pin.GivenIndex);
                    }

            var plans = new List<SeamPlanEntry>(phrases.Count - 1);
            int previousRester = -1;
            for (int b = 0; b + 1 < phrases.Count; b++)
            {
                if (firstOf[b] < 0 || firstOf[b + 1] < 0) continue;

                // The seam's location, from the GIVEN NOTES (never the
                // phrase spans — the form tree tiles those): the silence
                // between phrase b's last sounding tone and phrase b+1's
                // first. A phrase-final tone is never breath-shortened
                // (C15), so this is exactly the inter-phrase gap.
                var lastGiven = cf[lastOf[b]];
                long gapStart = lastGiven.StartChronons + lastGiven.LengthChronons;
                long gapEnd = cf[firstOf[b + 1]].StartChronons;
                bool hasGap = gapEnd > gapStart;
                // Ruling C139 first amendment: a long rest in the chant ends a
                // larger division. There every voice closes and none carries
                // its closing tone across, and the cadence is never evaded.
                // C182: a full stop of the plan's line is treated as a division's end here.
                bool fullStop = options.FullStops
                    && Cadences.ChantDivisions.EndsWithAFullStop(lastGiven, cf[firstOf[b + 1]]);
                bool endsDivision = fullStop || Cadences.ChantDivisions.EndsDivision(lastGiven, cf[firstOf[b + 1]]);
                // Ruling C139: a close planned Full is never evaded.
                bool closesFully = cadencePlans?.FirstOrDefault(e => e.Phrase == b)?.Grade
                    == Cadences.CadenceGrade.Full && !ProbeEvadeFullCloses;

                // The rest runs into the next phrase, never into its cadence
                // zone (the cadence plan owns the last three given notes).
                int nextFirst = firstOf[b + 1];
                int nextCadenceStart = lastOf[b + 1] - 2;
                int restEntry = Math.Min(
                    nextFirst + Math.Max(1, options.RestExtensionGivenNotes),
                    Math.Max(nextFirst, nextCadenceStart - 1));

                // ── The planned rest (rotated) ──
                var restCandidates = floridSlots
                    .Where(s => !(leaderOfPhrase.TryGetValue(b + 1, out int lead) && lead == s))
                    .Where(s => !(statedGiven.TryGetValue(s, out var stated)
                        && Enumerable.Range(nextFirst, Math.Max(0, restEntry - nextFirst)).Any(stated.Contains)))
                    .ToList();
                int rester = -1;
                bool restsStandBeforeStatements = options.RestsStandBeforeStatementsShare > 0
                    && statedGiven.Values.Any(stated => stated.Any(g => g >= nextFirst && g <= lastOf[b + 1]))
                    && Draw(seed, b, salt: 9) < options.RestsStandBeforeStatementsShare;
                if (restCandidates.Count > 1 && !fullStop && !restsStandBeforeStatements
                    && Draw(seed, b, salt: 1) < options.RestRate)
                {
                    // §8.3 weighting: the treble rests least. Weight 1 for
                    // the highest above voice, 2 for every other candidate.
                    int treble = floridSlots
                        .Where(s => freeSlots[s].Above)
                        .OrderBy(s => freeSlots[s].StackIndex)
                        .DefaultIfEmpty(-1).First();
                    var rotated = previousRester >= 0
                        && Draw(seed, b, salt: 2) < options.RestRotationRate
                        ? restCandidates.Where(s => s != previousRester).ToList()
                        : restCandidates;
                    if (rotated.Count == 0) rotated = restCandidates;
                    double total = rotated.Sum(s => s == treble ? 1.0 : 2.0);
                    double roll = Draw(seed, b, salt: 3) * total;
                    foreach (int s in rotated)
                    {
                        roll -= s == treble ? 1.0 : 2.0;
                        if (roll <= 0) { rester = s; break; }
                    }
                    if (rester < 0) rester = rotated[^1];
                }
                previousRester = rester >= 0 ? rester : previousRester;

                // ── The bridges: planned closes carried across the gap ──
                var bridges = new List<SeamBridge>();
                if (hasGap && !endsDivision && closesByPhrase.TryGetValue(b, out var closes))
                {
                    int want = options.MaxBridges > 2
                        ? options.MaxBridges
                        : 1 + (options.MaxBridges > 1
                            && Draw(seed, b, salt: 4) < 0.5 ? 1 : 0);
                    preStatersOfPhrase.TryGetValue(b + 1, out var preStaters);
                    // The bridge may legitimately run PAST the barline to the
                    // voice's own next attack, sounding against the next
                    // phrase's opening — so it must be consonant with that
                    // phrase's first chant tone (the tone the opening entries
                    // derive from). Measured 2026-08-10: without this filter
                    // the four-voice gate lost two seeds to seams thrashing
                    // at the overlap.
                    int nextHead = cf[firstOf[b + 1]].Pitch;
                    foreach (var (slot, pitch) in closes)
                    {
                        if (bridges.Count >= want) break;
                        if (slot == rester) continue;
                        if (preStaters?.Contains(slot) == true) continue;
                        if (!floridSlots.Contains(slot)) continue;
                        int iv = Math.Abs(pitch - nextHead) % 12;
                        if (iv is not (0 or 3 or 4 or 7 or 8 or 9)) continue;
                        bridges.Add(new SeamBridge(slot, pitch));
                    }
                }

                // ── The evasion draw ──
                // The kind names its voice through the cadence plan's roles
                // (the analyzer's categories are the suspension pair's
                // behaviors): Deflected is the CANTIZANS' evasion; the other
                // three are the BASIZANS'. A phrase whose plan lacks the
                // named role draws no evasion — never a fabricated slot.
                CadenceEvasion? evasion = null;
                if (cadencePlans is not null && !endsDivision && !closesFully
                    && Draw(seed, b, salt: 5) < (options.Cadence ?? PalestrinaCorpusProfiles.Cadence).EvasionRate)
                {
                    var planEntry = cadencePlans.FirstOrDefault(e => e.Phrase == b);
                    var kinds = options.Cadence ?? PalestrinaCorpusProfiles.Cadence;
                    int wDef = Math.Max(0, kinds.EvadedByTheRisingVoiceWeight);
                    int wRest = Math.Max(0, kinds.EvadedByTheLowerVoiceRestingWeight);
                    int wStep = Math.Max(0, kinds.EvadedByTheLowerVoiceSteppingUpWeight);
                    int wRestk = Math.Max(0, kinds.EvadedByStrikingAgainWeight);
                    double sum = wDef + wRest + wStep + wRestk;
                    if (planEntry is not null && sum > 0)
                    {
                        double roll = Draw(seed, b, salt: 6) * sum;
                        EvasionKind kind =
                            (roll -= wDef) < 0 ? EvasionKind.Deflected
                            : (roll -= wRest) < 0 ? EvasionKind.RestsAtResolution
                            : (roll -= wStep) < 0 ? EvasionKind.StepsUp
                            : EvasionKind.Restruck;
                        var role = kind == EvasionKind.Deflected
                            ? Cadences.CadenceRole.Cantizans
                            : Cadences.CadenceRole.Basizans;
                        var voice = planEntry.Voices
                            .FirstOrDefault(v => v.Role == role && v.Pins.Count > 0);
                        if (voice is not null)
                            evasion = new CadenceEvasion(voice.Slot, kind);
                    }
                }

                // C177 third amendment (an experiment, 0 as shipped): the rest ends at the
                // middle of its last bar, a given note of one whole semibreve on a bar's start.
                long semibreve = checked((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE);
                bool endsAtBarMiddle = rester >= 0 && options.RestEndsAtBarMiddleShare > 0
                    && restEntry > nextFirst && restEntry <= cf.Count
                    && cf[restEntry - 1].LengthChronons == semibreve
                    && cf[restEntry - 1].StartChronons % semibreve == 0
                    && Draw(seed, b, salt: 7) < options.RestEndsAtBarMiddleShare;

                plans.Add(new SeamPlanEntry(b, bridges,
                    rester >= 0 ? new[] { rester } : Array.Empty<int>(),
                    nextFirst, restEntry, gapStart, gapEnd, evasion, endsAtBarMiddle));
            }
            return plans;
        }

        /// <summary>Test switch (C139 measurement): true = a close planned Full may still
        /// be drawn for an evasion, as before C139.</summary>
        internal static bool ProbeEvadeFullCloses;

        /// <summary>A deterministic draw in [0, 1) from (seed, boundary,
        /// salt) — SplitMix64 finalization; no framework RNG, so the value
        /// can never drift between runtimes.</summary>
        private static double Draw(long seed, int boundary, int salt)
        {
            ulong z = (ulong)seed + 0x9E3779B97F4A7C15UL * (ulong)(boundary * 8 + salt + 1);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return (z >> 11) * (1.0 / (1UL << 53));
        }
    }
}
