using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// D508 third and fourth amendments (2026-11-15): writes onto a composed piece's tree
    /// what the engine used in writing it — the plan on the CANTUS, which every voice's
    /// phrases grow from by way of its sections (D597 and its first amendment), one
    /// <see cref="PlanSectionRecord"/> per section, and on each voice's PHRASE node that
    /// voice's own <see cref="VoicePhraseRecord"/> (his principle: information used in
    /// constructing a child node belongs in the parent node). Reads the plans the composer
    /// already holds; writes the tree's fields and nothing else.
    /// <para>D508 seventh amendment (2026-12-22, his "It needs to do that"): whether a voice's
    /// planned entry or planned close was given up is recorded too. It is read from the tags
    /// the search wrote on the voice's own notes, so it says what the notes hold: an entry
    /// whose notes carry the state "abandoned", and a close none of whose planned notes carries
    /// the voice's part in it.</para>
    /// <para>D508 eighth amendment (2026-12-22, his "Yes, implement that"): an entry that stands
    /// with some planned note not at its planned pitch (its notes carry the state "unrealized"),
    /// and how many of a close's planned notes were written at their planned pitch.</para>
    /// </summary>
    public static class GenerationRecordWriter
    {
        /// <summary>Test tap (D508 seventh and eighth amendments): each voice's part in a close
        /// as it is recorded, with its number of planned notes and how many of them were
        /// written at their planned pitch; −1 for the first when a new piece's records begin.
        /// Null in the program.</summary>
        public static Action<int, int>? ProbeCloseJudged;

        /// <param name="root">The tree, as <see cref="TwoSidedTreeBuilder"/> built it.</param>
        /// <param name="phrases">The plan's sections in time order, as chronon spans.</param>
        /// <param name="given">The given line the plans were made on (their given-note
        /// indexes count into it).</param>
        /// <param name="slotOfVoice">Each composed voice's name (as its branch
        /// is named) to its free-slot number in the plans.</param>
        /// <param name="source">The Cantus the soggetti were taken from; null leaves the
        /// phrase each came from unrecorded.</param>
        public static void Record(
            DeepStructureNode root,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            IReadOnlyList<VoiceEvent> given,
            IReadOnlyList<ImitationPlanEntry>? imitation,
            IReadOnlyList<CadencePlanEntry>? cadences,
            IReadOnlyDictionary<string, int> slotOfVoice,
            bool givenStatesSoggettoFirst,
            SoggettoSourceLine? source = null)
        {
            if (root is null || phrases is null || phrases.Count == 0) return;
            ProbeCloseJudged?.Invoke(-1, 0);

            // ── The Cantus, which every voice grows from: the plan ──
            var sections = new List<PlanSectionRecord>(phrases.Count);
            var firstStatementPitch = new int?[phrases.Count];
            for (int k = 0; k < phrases.Count; k++)
            {
                var record = new PlanSectionRecord
                {
                    Number = k + 1,
                    Start = phrases[k].Start,
                    Length = phrases[k].End - phrases[k].Start,
                    GivenMelodyStatesSoggettoFirst = givenStatesSoggettoFirst,
                    SoggettoSource = "the given line's notes at the head of the section",
                };
                var point = imitation?.FirstOrDefault(p => p.Phrase == k);
                if (point is not null && point.Entries.Count > 0)
                {
                    // The soggetto as first stated: the given line's own notes where it
                    // states it first, else the earliest entry's statement tones.
                    var earliest = point.Entries.OrderBy(e => e.EntryGivenIndex).First();
                    var tones = earliest.Pins
                        .OrderBy(p => p.GivenIndex).ThenBy(p => p.AttackOrdinal < 0 ? int.MaxValue : p.AttackOrdinal)
                        .ToList();
                    if (givenStatesSoggettoFirst && point.FirstGivenIndex >= 0 && point.FirstGivenIndex < given.Count)
                    {
                        int count = Math.Max(1, tones.Count);
                        for (int g = point.FirstGivenIndex; g < given.Count && record.SoggettoPitches.Count < count
                             && (ulong)given[g].StartChronons < phrases[k].End; g++)
                            record.SoggettoPitches.Add(given[g].Pitch);
                    }
                    else
                        record.SoggettoPitches.AddRange(tones.Select(p => p.Pitch));
                    if (record.SoggettoPitches.Count > 0) firstStatementPitch[k] = record.SoggettoPitches[0];
                    record.SoggettoPhrase = source?.PhraseOfTheSoggetto(k, point.FirstGivenIndex, record.SoggettoPitches.Count);
                }
                else if (source?.Plan is not null)
                {
                    // The plan gives every section a soggetto; here no voice enters with it.
                    record.SoggettoPhrase = source.PhraseOfTheSoggetto(k, firstGivenIndex: -1, tonesStated: 0);
                    record.NoVoiceEntersWithSoggetto = record.SoggettoPhrase is not null;
                }
                var cadence = cadences?.FirstOrDefault(c => c.Phrase == k);
                if (cadence is not null) record.ClosingTone = cadence.ClosingTone;
                else
                {
                    foreach (var e in given)
                        if ((ulong)Math.Max(0L, e.StartChronons) >= phrases[k].Start
                            && (ulong)Math.Max(0L, e.StartChronons) < phrases[k].End)
                            record.ClosingTone = e.Pitch;   // the last one in the section stands
                }
                sections.Add(record);
            }
            (CantusTrunk.Of(root) ?? root).PlanSections = sections;

            // ── Each voice's phrase nodes: that voice's own part ──
            foreach (var voice in CantusTrunk.VoicesOf(root))
            {
                if (!voice.IsMadeFromTheCantus) continue;
                // The Cantus itself, sounding: nothing was planned for it, so it has no part
                // to record.
                if (voice.Role == VoiceBranchNames.CantusVoice) continue;
                if (!slotOfVoice.TryGetValue(voice.Name ?? string.Empty, out int slot)) slot = -1;
                var notes = NotesOf(voice);
                foreach (var phrase in voice.PhraseNodes)
                {
                    // The phrase's section: the one its first note starts in.
                    if (phrase.Children.FirstOrDefault(c => c.SourceNode is VoiceEvent)?.SourceNode is not VoiceEvent first)
                        continue;
                    ulong at = (ulong)Math.Max(0L, first.StartChronons);
                    int k = -1;
                    for (int i = 0; i < phrases.Count; i++)
                        if (at >= phrases[i].Start && at < phrases[i].End) { k = i; break; }
                    if (k < 0) continue;

                    var record = new VoicePhraseRecord { Section = k + 1 };
                    var point = slot < 0 ? null : imitation?.FirstOrDefault(p => p.Phrase == k);
                    var entry = point?.Entries.FirstOrDefault(e => e.Slot == slot);
                    if (entry is not null)
                    {
                        record.EntersWithSoggetto = true;
                        var state = EntryStateOf(notes, point!, entry, given);
                        record.EntryDropped = state == ImitationEntryState.Abandoned;
                        record.EntryNotAllAtPlannedPitch = state == ImitationEntryState.Unrealized;
                        if (entry.EntryGivenIndex >= 0 && entry.EntryGivenIndex < given.Count)
                            record.EntryStart = (ulong)Math.Max(0L, given[entry.EntryGivenIndex].StartChronons);
                        var firstTone = entry.Pins
                            .OrderBy(p => p.GivenIndex).ThenBy(p => p.AttackOrdinal < 0 ? int.MaxValue : p.AttackOrdinal)
                            .Select(p => (int?)p.Pitch).FirstOrDefault();
                        if (firstTone is int tone && firstStatementPitch[k] is int soggettoStart)
                            record.EntryIntervalSemitones = tone - soggettoStart;
                    }
                    var part = slot < 0 ? null
                        : cadences?.FirstOrDefault(c => c.Phrase == k)?.Voices.FirstOrDefault(v => v.Slot == slot);
                    if (part is not null)
                    {
                        record.PartInClose = part.Role.ToString();
                        (record.CloseNotesPlanned, record.CloseNotesAtPlannedPitch) = CloseNotesOf(notes, part, given);
                        ProbeCloseJudged?.Invoke(record.CloseNotesPlanned, record.CloseNotesAtPlannedPitch);
                    }
                    phrase.PhraseRecord = record;
                }
            }
        }

        /// <summary>
        /// D508 tenth amendment (2026-12-22, his "Yes, build it with that placement"): the mode
        /// the piece was composed in, on the ROOT, the Cantus's parent: the Cantus itself was
        /// composed in it.
        /// </summary>
        /// <param name="mode">The mode's name, a plagal mode under its Hypo- name.</param>
        /// <param name="final">The mode's final, by its note name.</param>
        public static void RecordMode(DeepStructureNode? root, string mode, string final)
        {
            if (root is not null) root.PieceMode = new PieceModeRecord { Mode = mode, Final = final };
        }

        /// <summary>
        /// D583 sixth amendment (2026-12-25, his "A generated piece should store all the
        /// parameters necessary to reproduce the style it generated so that the user can go back
        /// and apply the same generator over the same passage with different seeds"): on the ROOT,
        /// beside the mode, the generator the piece was composed by. The agent whole; its style,
        /// never a collection's name; every value of that style standing changed from the value
        /// the program ships; the seed; the melody.
        /// </summary>
        /// <param name="melody">The melody the voices were composed on; null where none is known.</param>
        /// <param name="commissioned">True where the generator commissioned it from the seed.</param>
        public static void RecordGenerator(DeepStructureNode? root, CounterpointStyleAgentDefinition agent, long seed,
            Models.Resources.Melodies.MelodyAsset? melody, bool commissioned)
        {
            if (root is null || agent is null) return;
            string style = AgentStyleRule.StyleOf(agent) ?? string.Empty;
            // An agent saved with no style still reads the writing technique's values, which
            // are Palestrina's (ByLengthPitchTogetherWritingSettings.For).
            string valuesOf = StoredStyleValues.StyleReadBy(agent);
            var invariant = System.Globalization.CultureInfo.InvariantCulture;
            string programFile = typeof(GenerationRecordWriter).Assembly.Location;
            root.Generator = new GeneratorRecord
            {
                Kind = "Counterpoint agent",
                AgentName = agent.Name ?? string.Empty,
                Style = style,
                Seed = seed,
                Agent = CounterpointStyleAgentDto.FromDefinition(agent),
                StyleValuesChanged = Styles.StyleLibrary.Current.ValuesChangedFromShipped(valuesOf)
                    .Select(v => new StyleValueRecord { Path = v.Path, Value = Styles.StyleLibrary.TextOf(v.Value) }).ToList(),
                StyleValueCount = Styles.StyleLibrary.Current.ValueCount(valuesOf),
                // Seventh amendment: every value as it stood in force (inside a scope of stored
                // values, those), so the style can be put in force again as it was.
                StyleValues = Styles.StyleLibrary.Current.ValuesInForce(valuesOf)
                    .ToDictionary(v => v.Path, v => Styles.StyleLibrary.TextOf(v.Value), StringComparer.Ordinal),
                EnteredFigures = Styles.StyleLibrary.Current.FiguresUsedBy(valuesOf) is { Count: > 0 } used ? used.ToList() : null,
                GivenMelody = melody?.ResourceNameId ?? string.Empty,
                GivenMelodyCommissionedFromTheSeed = commissioned,
                ProgramBuilt = programFile.Length > 0 && System.IO.File.Exists(programFile)
                    ? System.IO.File.GetLastWriteTimeUtc(programFile).ToString("yyyy-MM-dd HH:mm", invariant) + " UTC" : string.Empty,
                ComposedUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", invariant) + " UTC",
            };
        }

        /// <summary>
        /// D583 sixth amendment: where the agent was applied over a passage of a score, the
        /// passage in the score's time, the staves its voices were written on, and the staff of
        /// the melody. Added to the root's generator record; nothing where the tree has none.
        /// </summary>
        public static void RecordPassage(DeepStructureNode? root, ChrononSpan span, IReadOnlyList<int>? stavesWritten, int? melodyStaff)
        {
            if (root?.Generator is not { } generator) return;
            generator.PassageStart = span.Start;
            generator.PassageLength = span.Duration;
            generator.StavesWritten = stavesWritten?.ToList();
            generator.MelodyStaff = melodyStaff;
        }

        /// <summary>
        /// D583 sixth amendment, his "A generated piece should store its agent's style": a piece
        /// the generator composed whole, which holds no style of its own, takes the agent's style
        /// as its one style (D599: each of a composition's IDs holds one idiom and one style of
        /// it), so the Sketch names it and whatever asks the score for its style is answered. A
        /// piece that holds a style already is left as it is, and so is one whose agent names no
        /// style, or a style of an idiom the generator does not know to install.
        /// </summary>
        /// <param name="pitchClasses">The mode's notes, as pitch classes: the idiom's collection.</param>
        public static void GiveTheAgentsStyle(Composition? piece, CounterpointStyleAgentDefinition agent,
            System.Collections.Immutable.ImmutableArray<int> pitchClasses)
        {
            if (piece is null || agent is null) return;
            if (Models.Sketch.SketchStyles.Starting(piece.Idioms) is not null) return;
            if (AgentStyleRule.StyleOf(agent) is not { } style) return;
            if (Styles.StyleLibrary.Current.Entry(style)?.Idiom != Styles.StyleLibrary.DiatonicModality) return;
            var record = piece.Idioms[0];
            record.Name = style;
            record.StyleName = style;
            record.Idiom = Models.Pitch.IdiomDefaults.Create(
                pitchClasses.IsDefaultOrEmpty ? System.Collections.Immutable.ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11) : pitchClasses.Sort(),
                Models.Pitch.IdiomOrigin.UserSpecified("Counterpoint agent"), Models.Pitch.Syntax.DiatonicModalTempered);
            record.Weight = 1.0;
            record.CreatedAt = DateTime.UtcNow;
            piece.Idioms.RecalculateOrders();
        }

        /// <summary>
        /// D508 ninth and tenth amendments (2026-12-22, his "If it's information that all voices
        /// share, it should be in a node whose time domain is the entire composition"), and D597
        /// first amendment: on the CANTUS the preferences the voices' notes were chosen by, the
        /// order the voices were composed in, and, in each voice's record, its range and its
        /// place among the voices, which says which of the preferences are its.
        /// </summary>
        /// <param name="slotOfVoice">Each composed voice's name (as the tree names it) to its
        /// free-slot number.</param>
        /// <param name="ranges">Each free slot's range, as the search held the voice to it.</param>
        /// <param name="composed">How the search took the voices; null leaves the order and the
        /// places unrecorded.</param>
        /// <param name="settings">The settings the voices were composed under; null where they
        /// were composed by the first writing technique, which has no preferences by voice.</param>
        internal static void RecordVoices(
            DeepStructureNode root,
            IReadOnlyDictionary<string, int> slotOfVoice,
            IReadOnlyList<Ambitus> ranges,
            Generators.Counterpoint.JointVoiceSearch.VoicesAsComposed? composed,
            ByLengthPitchTogetherWritingSettings? settings)
        {
            if (root is null || composed is null) return;
            var cantus = CantusTrunk.Of(root) ?? root;
            cantus.VoicePreferences = PreferencesOf(settings);

            var branchOfSlot = new Dictionary<int, int>();
            foreach (var voice in CantusTrunk.VoicesOf(root))
            {
                if (!voice.IsMadeFromTheCantus) continue;
                if (!slotOfVoice.TryGetValue(voice.Name ?? string.Empty, out int slot)) continue;
                if (slot >= ranges.Count || slot >= composed.PlaceFromTheTopOfSlot.Count) continue;
                branchOfSlot[slot] = voice.BranchIndex;
                int place = composed.PlaceFromTheTopOfSlot[slot];
                voice.RangeAndPlace = new VoiceRangeAndPlaceRecord
                {
                    LowestPitch = ranges[slot].Lowest,
                    HighestPitch = ranges[slot].Highest,
                    NumberFromTheTop = place + 1,
                    // As the search picks the set for a voice: the top voice's, else the bottom
                    // voice's, else the inner voices'.
                    Place = place == 0 ? VoicePlace.Top : place == composed.LowestPlace ? VoicePlace.Bottom : VoicePlace.Inner,
                };
            }
            cantus.VoicesInTheOrderComposed = composed.SlotsInTheOrderFinished
                .Select(together => together.Where(branchOfSlot.ContainsKey).Select(slot => branchOfSlot[slot])
                    .OrderBy(branch => branch).ToList())
                .Where(together => together.Count > 0).ToList();
        }

        /// <summary>The three sets, for the top voice, the inner voices and the bottom voice, as
        /// the search reads them: each length's factor by voice, and each move's price for every
        /// voice with its price by voice added.</summary>
        private static List<VoicePreferencesRecord>? PreferencesOf(ByLengthPitchTogetherWritingSettings? settings)
        {
            if (settings is null) return null;
            var sets = new List<VoicePreferencesRecord>();
            foreach (var place in new[] { VoicePlace.Top, VoicePlace.Inner, VoicePlace.Bottom })
            {
                double[] lengths = settings.NoteLengthFactorsByVoice[(int)place], moves = settings.MovePricesByVoice[(int)place];
                if (lengths.Length != 6 || moves.Length != 4) return null;
                sets.Add(new VoicePreferencesRecord
                {
                    Place = place,
                    CrotchetFactor = lengths[0],
                    MinimFactor = lengths[1],
                    DottedMinimFactor = lengths[2],
                    SemibreveFactor = lengths[3],
                    DottedSemibreveFactor = lengths[4],
                    BreveFactor = lengths[5],
                    SameNotePrice = settings.MovePrices.Same + moves[0],
                    StepPrice = settings.MovePrices.Step + moves[1],
                    ThirdPrice = settings.MovePrices.Third + moves[2],
                    LargerLeapPrice = settings.MovePrices.Leap + moves[3],
                });
            }
            return sets;
        }

        /// <summary>Every note of a voice, in time order.</summary>
        private static List<VoiceEvent> NotesOf(TreeVoice voice) =>
            voice.Nodes.Select(n => n.SourceNode).OfType<VoiceEvent>().OrderBy(n => n.StartChronons).ToList();

        /// <summary>
        /// What became of the voice's planned entry, as the search tagged it: the state the
        /// first of the voice's notes carries, from where the entry was to begin (its first
        /// tone in the breath before the point, or else the given note it enters on), that
        /// belongs to this entry. Every note of an entry carries the same state: "abandoned"
        /// where it was given up, "unrealized" where it stands but some planned note was not
        /// written at its planned pitch, "realized" where every one was. Null where no note
        /// of the entry is found.
        /// </summary>
        private static ImitationEntryState? EntryStateOf(
            IReadOnlyList<VoiceEvent> notes, ImitationPlanEntry point, ImitationEntry entry, IReadOnlyList<VoiceEvent> given)
        {
            // The tag holds the point's number up to 31 and the entry's place up to 7.
            int pointNumber = Math.Min(point.Phrase + 1, 31);
            int ordinal = 0;
            while (ordinal < point.Entries.Count && !ReferenceEquals(point.Entries[ordinal], entry)) ordinal++;
            ordinal = Math.Min(ordinal, 7);

            long from = long.MaxValue;
            foreach (var tone in entry.BreathTones) from = Math.Min(from, tone.StartChronons);
            if (entry.EntryGivenIndex >= 0 && entry.EntryGivenIndex < given.Count)
                from = Math.Min(from, given[entry.EntryGivenIndex].StartChronons);
            if (from == long.MaxValue) from = 0;

            foreach (var note in notes)
            {
                if (note.StartChronons < from) continue;
                if (CounterpointNoteRole.Read(note.Role)?.Entry is { } tag
                    && tag.Point == pointNumber && tag.Ordinal == ordinal)
                    return tag.State;
            }
            return null;
        }

        /// <summary>
        /// The voice's planned notes of the close, and how many of them were written at their
        /// planned pitch: the notes of the voice starting in the given notes its close was
        /// planned on that carry its part in the close. The search tags a planned note of a
        /// close only where it wrote it at its planned pitch, and tags none where it gave the
        /// close up. A voice planned no notes there (one planned silent at the close) reads
        /// (0, 0) and has nothing to give up.
        /// </summary>
        private static (int Planned, int AtPlannedPitch) CloseNotesOf(
            IReadOnlyList<VoiceEvent> notes, CadenceVoicePlan part, IReadOnlyList<VoiceEvent> given)
        {
            long from = long.MaxValue, to = long.MinValue;
            int planned = 0;
            foreach (var pin in part.Pins)
            {
                if (pin.GivenIndex < 0 || pin.GivenIndex >= given.Count) continue;
                planned++;
                var at = given[pin.GivenIndex];
                from = Math.Min(from, at.StartChronons);
                to = Math.Max(to, at.StartChronons + at.LengthChronons);
            }
            if (from >= to) return (0, 0);
            int written = 0;
            foreach (var note in notes)
                if (note.StartChronons >= from && note.StartChronons < to
                    && CounterpointNoteRole.Read(note.Role)?.Cadence == part.Role)
                    written++;
            return (planned, Math.Min(written, planned));
        }
    }
}
