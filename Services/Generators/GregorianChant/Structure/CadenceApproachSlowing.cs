using System;
using System.Collections.Generic;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;

namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// The notes approaching a cadence never get shorter (ruling D434, his words 2026-11-04:
/// "The Arsis thesis influence should always slow the notes approaching the cadence").
/// Run on a word's note lengths after every rhythm has made them — Pseudo-metric, Free
/// Metric, Solesmes and Semiological alike.
///
/// <para>Where a note in the approach is shorter than the one before it, it is raised to
/// that note's length (D434 first amendment): the short note is lengthened, nothing before
/// it changes and nothing gets faster. Every value stays one the rhythm drew, so the grid
/// holds; the word grows by what the raised notes gain. A line that already rises is left
/// exactly as drawn.</para>
///
/// <para>The THESIS BROADENING (D434 first amendment, his "1b. Yes."): the phrase's
/// rhythmic arsis–thesis dial, leaning toward thesis, slows the approach further — more
/// strongly and over more notes the further it leans and the more weight it has. At
/// neutral, or leaning toward arsis, only the "never shorter" rule acts. The broadening
/// adds time, so a broadened phrase is longer. <see cref="Zylafaun.Models.SchematicProcessor"/>
/// applies the rule within each word; the emission strategies apply it across the words
/// of a phrase (<see cref="Zylafaun.Services.Generators.GregorianChant.PhraseCadenceApproach"/>).</para>
/// </summary>
public static class CadenceApproachSlowing
{
    /// <summary>
    /// The thesis amount in [0, 1] a rhythmic arsis–thesis dial asks for: its weight times
    /// its lean toward thesis. Neutral (weight 0, or lean 0) and every arsis lean give 0.
    /// </summary>
    public static double ThesisFrom(Obligation.Dial rhythmic)
        => Math.Clamp(rhythmic.Weight, 0.0, 1.0) * Math.Clamp(-rhythmic.Bias, 0.0, 1.0);

    /// <summary>
    /// The Thesis Ritardando amount in [0, 1] a resolved breath asks for (D443): the
    /// Rhythmic dial's weight times the Thesis Ritardando lean. A breath saved before D443
    /// reads its lean from the dial's bias, so it gives what <see cref="ThesisFrom(Obligation.Dial)"/> gave.
    /// </summary>
    public static double ThesisFromBreath(Obligation.ArsisThesisControls controls)
        => controls is null ? 0.0
            : Math.Clamp(controls.Rhythmic.Weight, 0.0, 1.0) * controls.ThesisRitardandoLean;

    /// <summary>
    /// The arsis URGENCY amount in [0, 1] a resolved breath asks for (D443 second
    /// amendment): the Rhythmic dial's weight times the Arsis Urgency.
    /// </summary>
    public static double ArsisFromBreath(Obligation.ArsisThesisControls controls)
        => controls is null ? 0.0
            : Math.Clamp(controls.Rhythmic.Weight, 0.0, 1.0) * controls.ArsisUrgencyLean;

    /// <summary>
    /// The arsis's settings beyond its urgency: how strongly it acts in a phrase that opens
    /// melodically, and on a melisma (D443 fifth amendment), each in [0, 1]; and its SHAPE —
    /// top speed, slow opening, and how many notes each change takes and how far it goes (sixth
    /// amendment). None is scaled by the Rhythmic dial's weight.
    /// </summary>
    public readonly record struct ArsisStrengths(double MelodicOpening, double Melisma)
    {
        /// <summary>The arsis's shape; never null once read (a default struct reads the default).</summary>
        public Obligation.ArsisShapeSettings Shape
        {
            get => _shape ?? Obligation.ArsisShapeSettings.Default;
            init => _shape = value;
        }
        private readonly Obligation.ArsisShapeSettings? _shape = Obligation.ArsisShapeSettings.Default;

        /// <summary>D443 seventh amendment: the ritardando's depth — at full thesis the cadence
        /// note is this many times the slowing's first note (×1–×4, ×2 when unset).</summary>
        public double RitardandoDepth
        {
            get => _ritardandoDepth ?? Obligation.ArsisThesisControls.DefaultRitardandoDepth;
            init => _ritardandoDepth = value;
        }
        private readonly double? _ritardandoDepth = Obligation.ArsisThesisControls.DefaultRitardandoDepth;

        /// <summary>The settings of a breath that sets none.</summary>
        public static ArsisStrengths Default => new(
            Obligation.ArsisThesisControls.DefaultArsisMelodicOpening,
            Obligation.ArsisThesisControls.DefaultArsisMelisma);
    }

    /// <summary>
    /// The arsis settings a resolved breath asks for (D443 fifth and sixth amendments): the
    /// Melodic Opening and Melisma sliders and the Arsis Shape drawer, not scaled by the weight.
    /// </summary>
    public static ArsisStrengths ArsisStrengthsFromBreath(Obligation.ArsisThesisControls controls)
        => controls is null ? ArsisStrengths.Default
            : new ArsisStrengths(controls.MelodicOpeningStrength, controls.MelismaStrength)
            {
                Shape = controls.Shape,
                RitardandoDepth = controls.RitardandoDepthValue,
            };

    /// <summary>
    /// A phrase opens into a recitation when its first recitation begins within this many notes
    /// and no note before it lies above the reciting pitch (an initium rising to it).
    /// </summary>
    public const int RecitationOpeningReach = 10;

    /// <summary>Notes shortened by <see cref="Arsis"/> on this thread (for probes; reset by the reader).</summary>
    [ThreadStatic] public static int NotesQuickened;

    /// <summary>Chronons removed by <see cref="Arsis"/> on this thread (for probes; reset by the reader).</summary>
    [ThreadStatic] public static long ChrononsRemoved;

    /// <summary>Notes lengthened by <see cref="Arsis"/> on this thread (for probes; reset by the reader).</summary>
    [ThreadStatic] public static int NotesSlowed;

    /// <summary>Chronons added by <see cref="Arsis"/> on this thread (for probes; reset by the reader).</summary>
    [ThreadStatic] public static long ChrononsAdded;

    /// <summary>Sounding notes inside an arsis on this thread (for probes; reset by the reader).</summary>
    [ThreadStatic] public static int ArsisNotes;

    /// <summary>Of <see cref="ArsisNotes"/>, those left alone as inside a cadence approach (for probes).</summary>
    [ThreadStatic] public static int ArsisNotesHeld;

    /// <summary>Phrases <see cref="Arsis"/> read, and of them those opening into a recitation (for probes).</summary>
    [ThreadStatic] public static int ArsisPhrases, PhrasesOpeningOnRecitation;

    /// <summary>Notes before an opening recitation, and of them those held by a cadence approach (for probes).</summary>
    [ThreadStatic] public static int SlowStartNotes, SlowStartNotesHeld;

    /// <summary>The amount's resolution: amounts are read in millionths.</summary>
    private const ulong Millionths = 1_000_000;

    /// <summary>
    /// The grid an approach's lengths are kept on, in chronons: an eighth for
    /// Pseudo-metric (and the strict path with no gradient), Free Metric's granularity (a 16th, 32nd or 64th, D441),
    /// 1 (none) for Solesmes, Semiological and the proportional pseudo-metric path.
    /// </summary>
    public static ulong GridFor(RhythmApproach approach, RhythmRealizationParameters pseudoMetric)
    {
        if (approach != RhythmApproach.PseudoMetric || !pseudoMetric.PseudoMetric)
            return 1;
        return pseudoMetric.EnableMeteredGradient && pseudoMetric.GradientRealization >= 0.5
            ? pseudoMetric.FreeMetricGrainChronons   // D441: Free Metric's granularity
            : ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
    }

    /// <summary>
    /// How many notes before the cadence note are held to rising lengths: eight, the
    /// cadence approach region of six notes before the three-note closing figure plus the
    /// figure's own two notes before its last (D294 twenty-seventh amendment). A word with
    /// fewer notes before its cadence is held from its first note.
    /// </summary>
    public const int NotesBeforeCadence = 8;

    private const ChantNoteFlags CadenceMask =
        ChantNoteFlags.CadenceFinal | ChantNoteFlags.CadenceConfinal
        | ChantNoteFlags.CadenceInternal | ChantNoteFlags.CadenceTenor;

    /// <summary>True when a note's flags carry a cadence mark (the marks the cadence approach holds to).</summary>
    public static bool IsCadenceMark(ChantNoteFlags flags) => (flags & CadenceMask) != 0;

    /// <summary>Every cadence mark the approach holds to, as one mask (D443 eighth amendment:
    /// cleared from an Initium's inner mark, which starts no thesis).</summary>
    public const ChantNoteFlags CadenceMarks = CadenceMask;

    /// <summary>
    /// Removes, in place, every shortening in the approach to each note flagged as a
    /// cadence: from <paramref name="notesBeforeCadence"/> notes before it (never past an
    /// earlier cadence note, never past the first note given) up to the cadence note
    /// itself, each note shorter than the one before it is raised to that note's length.
    /// The broadening below rounds to <paramref name="grid"/> (in chronons: an eighth for
    /// Pseudo-metric, a thirty-second for Free, 1 for the a-metric rhythms). The soundings that
    /// follow a repeated cadence note (its repercussion tail, which carries no cadence
    /// flag) are not touched. A note marked in <paramref name="approachStartsAfter"/> —
    /// the lengthened last sounding of a repercussion run (D278) — keeps its length, and
    /// an approach begins after it, as after an earlier cadence. <paramref name="thesis"/>
    /// in [0, 1] (<see cref="ThesisFrom"/>) then broadens each approach: the cadence note by
    /// thesis × (<paramref name="depth"/> − 1), reaching back thesis × the approach's notes,
    /// and the line from the slowing's first note is held at least to that much as sounded
    /// (D443 seventh amendment: at full thesis the cadence note is depth times that first note).
    /// Does nothing when the flags do not line up one to one with the durations.
    /// </summary>
    public static void Apply(ulong[] durations, IReadOnlyList<ChantNoteFlags> flags, ulong grid = 1,
        IReadOnlyList<bool>? approachStartsAfter = null, double thesis = 0.0,
        int notesBeforeCadence = NotesBeforeCadence,
        double depth = Obligation.ArsisThesisControls.DefaultRitardandoDepth)
    {
        depth = double.IsFinite(depth) ? Math.Clamp(depth, 1.0, Obligation.ArsisThesisControls.MaxRitardandoDepth)
            : Obligation.ArsisThesisControls.DefaultRitardandoDepth;
        if (durations is null || flags is null || flags.Count != durations.Length || notesBeforeCadence < 1)
            return;
        if (approachStartsAfter is not null && approachStartsAfter.Count != durations.Length)
            approachStartsAfter = null;
        thesis = double.IsFinite(thesis) ? Math.Clamp(thesis, 0.0, 1.0) : 0.0;

        int boundary = -1;
        for (int c = 0; c < durations.Length; c++)
        {
            if ((flags[c] & CadenceMask) != 0)
            {
                int start = Math.Max(boundary + 1, c - notesBeforeCadence);
                if (c > start)
                    MakeRising(durations, start, c);
                if (thesis > 0.0)
                    Broaden(durations, start, c, thesis, grid, depth);
                boundary = c;
            }
            else if (approachStartsAfter?[c] == true)
            {
                boundary = c;
            }
        }
    }

    /// <summary>
    /// True when some note from <paramref name="notesBeforeCadence"/> notes before a
    /// cadence note up to it is shorter than the note before it — the fault
    /// <see cref="Apply"/> removes. For checks and measurement.
    /// </summary>
    public static bool HasShorterApproachNote(IReadOnlyList<ulong> durations, IReadOnlyList<ChantNoteFlags> flags,
        IReadOnlyList<bool>? approachStartsAfter = null, int notesBeforeCadence = NotesBeforeCadence)
    {
        if (durations is null || flags is null || flags.Count != durations.Count)
            return false;
        if (approachStartsAfter is not null && approachStartsAfter.Count != durations.Count)
            approachStartsAfter = null;
        int boundary = -1;
        for (int c = 0; c < durations.Count; c++)
        {
            if ((flags[c] & CadenceMask) != 0)
            {
                int start = Math.Max(boundary + 1, c - notesBeforeCadence);
                for (int i = start + 1; i <= c; i++)
                    if (durations[i] < durations[i - 1])
                        return true;
                boundary = c;
            }
            else if (approachStartsAfter?[c] == true)
            {
                boundary = c;
            }
        }
        return false;
    }

    /// <summary>
    /// Raises each note of the approach that is shorter than the note before it to that
    /// note's length. Only shorter notes change, and only by lengthening; every value is one
    /// already drawn, so it sits on the rhythm's grid.
    /// </summary>
    private static void MakeRising(ulong[] d, int start, int end)
    {
        for (int i = start + 1; i <= end; i++)
            if (d[i] < d[i - 1])
                d[i] = d[i - 1];
    }

    /// <summary>
    /// The thesis broadening over one approach that already rises: the cadence note grows
    /// by thesis × (depth − 1); the reach is thesis × the approach's
    /// notes before the cadence (at least one); each note within it grows by a share that
    /// falls in a straight line to nothing just before the reach. Rounded to the grid, never
    /// shorter than drawn — a rising line times rising factors still rises.
    /// </summary>
    private static void Broaden(ulong[] d, int start, int cadence, double thesis, ulong grid,
        double depth = Obligation.ArsisThesisControls.DefaultRitardandoDepth)
    {
        int before = cadence - start;
        int reach = Math.Max(1, (int)Math.Round(thesis * before, MidpointRounding.AwayFromZero));
        reach = Math.Min(reach, before);
        ulong unit = Math.Max(1UL, grid);
        // D443 seventh amendment: the cadence note grows by thesis × (depth − 1) — at full
        // thesis and the depth ×2, to twice its length (it grew by half before).
        double full = depth - 1.0;
        for (int k = 0; k <= reach; k++)
        {
            int i = cadence - k;
            // The growth as a whole number of millionths, so the length itself never
            // passes through a floating-point number (D391).
            double growth = thesis * full * (reach + 1 - k) / (reach + 1);
            ulong growthMillionths = (ulong)Math.Round(growth * Millionths, MidpointRounding.AwayFromZero);
            ulong value = RoundToGrid(Scale(d[i], Millionths + growthMillionths), unit);
            if (value > d[i])
                d[i] = value;
        }

        // D443 seventh amendment, as sounded: from the slowing's first note to the cadence note
        // the lengths rise at least along 1 → 1 + thesis × (depth − 1) times that first note,
        // so at full thesis the cadence note is `depth` times the first note's length whatever
        // the rhythm drew. Only raised; a rising line raised to a rising floor still rises.
        int first = cadence - reach;
        ulong firstLength = d[first];
        for (int i = first + 1; i <= cadence; i++)
        {
            double s = (double)(i - first) / reach;
            ulong floorMillionths = (ulong)Math.Round((1.0 + thesis * full * s) * Millionths, MidpointRounding.AwayFromZero);
            ulong floor = RoundUpToGrid(Scale(firstLength, floorMillionths), unit);
            if (floor > d[i])
                d[i] = floor;
        }
    }

    /// <summary>
    /// The ARSIS over one phrase, read from the shape of its notes (D443 fifth amendment, his
    /// words 2026-11-06: "perhaps % is not the way to decide its extent. We may need to look at
    /// the configuration of notes. And that may affect the strength of the effect. It should be
    /// strongest the beginning of a chant when notes have an initium that moves up to the tenor
    /// and begins a recitation, or phrases that essentially begin with a recitation. It should be
    /// somewhat weaker In phrases that begin more melodically. And in melismas, there should be a
    /// general application of the quickening of the notes as they rise, with a bit of easing at
    /// the top when a voice rises over several notes and then slows back down as it descends. If
    /// the descent ends at a recitation, another quickening and consequent slowing should be
    /// applied"; and, on the recitation: "For our purposes, we're concerned with shape kind. A
    /// step away and back on to the recitation note should produce a slight slowing on the note
    /// a step away from the recitation and then recover within the first note or two of the
    /// repeated recitation").
    /// <list type="bullet">
    ///   <item>The amounts and reaches below are the phrase's <see cref="ArsisStrengths.Shape"/>
    ///         (D443 sixth amendment: "make the rate changes greater and over fewer notes ...
    ///         all these adjustments on knobs"); the defaults are the fifth amendment's values.</item>
    ///   <item>A RECITATION is found by its shape (<see cref="Recitations"/>): one pitch sounded
    ///         at least three times, twice in a row at least once, every other note a single
    ///         step away from it and back. It reaches full speed in
    ///         <see cref="Obligation.ArsisShapeSettings.RecitationOnset"/> notes (its first note
    ///         half, then even steps; all at once at 1); a note a step away gives up
    ///         <see cref="Obligation.ArsisShapeSettings.NeighbourSlowing"/> of the quickening it
    ///         interrupts, and the recitation is back at full speed
    ///         <see cref="Obligation.ArsisShapeSettings.NeighbourRecovery"/> notes later; its last
    ///         free note gives up <see cref="Obligation.ArsisShapeSettings.RecitationEaseOut"/> (the
    ///         "consequent slowing"). Every recitation in the phrase is shaped so, a recitation
    ///         reached by a descent too.</item>
    ///   <item>The phrase OPENS INTO A RECITATION when its first recitation begins within its
    ///         first <see cref="RecitationOpeningReach"/> notes and no note before it lies above
    ///         the reciting pitch; the notes before it are then a little slow (× (1 + urgency ×
    ///         <see cref="Obligation.ArsisShapeSettings.OpeningHold"/>)), and the phrase's
    ///         recitations act at full strength. Otherwise the phrase opens MELODICALLY: its
    ///         recitations act at <see cref="ArsisStrengths.MelodicOpening"/>, and so does its
    ///         first rise of two steps or more beginning within the reach, shaped as a melisma's
    ///         rise below.</item>
    ///   <item>In a MELISMA (the notes marked in <paramref name="melisma"/>, outside a recitation),
    ///         every rise of two steps or more quickens from nothing at its first note to the full
    ///         (over the whole rise, or within
    ///         <see cref="Obligation.ArsisShapeSettings.RiseOnset"/> notes); the top of a rise of
    ///         three steps or more gives up <see cref="Obligation.ArsisShapeSettings.TopEase"/>;
    ///         the descent after it slows back (over the whole descent, or within
    ///         <see cref="Obligation.ArsisShapeSettings.DescentReach"/> notes) to drawn length, or
    ///         past it by <see cref="Obligation.ArsisShapeSettings.DescentSlowing"/>. At
    ///         <see cref="ArsisStrengths.Melisma"/>.</item>
    ///   <item>A note's length is drawn × (1 − urgency ×
    ///         <see cref="Obligation.ArsisShapeSettings.Quickening"/> × strength × share), where a
    ///         share below 0 is slower than drawn: at full urgency, strength and share, the Top
    ///         Speed. Other notes run as drawn.</item>
    ///   <item>Every note inside the approach to a cadence — the eight notes before every cadence
    ///         mark, inside the phrase or at its end (D434; his "Yes" of 2026-11-06) — keeps its
    ///         length; a rest (a negative pitch) is not touched and breaks a recitation or a rise.
    ///         Rounded to <paramref name="grid"/>, never below one grid step: on the eighth grid of
    ///         Pseudo-metric an eighth cannot quicken.</item>
    /// </list>
    /// </summary>
    public static void Arsis(ulong[] durations, IReadOnlyList<int> pitches, IReadOnlyList<ChantNoteFlags> flags,
        IReadOnlyList<bool>? melisma, double urgency, ArsisStrengths strengths, ulong grid = 1,
        IReadOnlyList<bool>? approachStartsAfter = null, int notesBeforeCadence = NotesBeforeCadence)
    {
        if (durations is null || pitches is null || flags is null
            || pitches.Count != durations.Length || flags.Count != durations.Length)
            return;
        urgency = double.IsFinite(urgency) ? Math.Clamp(urgency, 0.0, 1.0) : 0.0;
        if (urgency <= 0.0 || durations.Length == 0)
            return;
        if (approachStartsAfter is not null && approachStartsAfter.Count != durations.Length)
            approachStartsAfter = null;
        if (melisma is not null && melisma.Count != durations.Length)
            melisma = null;
        double opening = double.IsFinite(strengths.MelodicOpening) ? Math.Clamp(strengths.MelodicOpening, 0.0, 1.0) : 0.0;
        double melismaStrength = double.IsFinite(strengths.Melisma) ? Math.Clamp(strengths.Melisma, 0.0, 1.0) : 0.0;
        var shape = strengths.Shape.Clamped();

        int n = durations.Length;
        var held = ApproachNotes(n, flags, approachStartsAfter, notesBeforeCadence);
        var share = new double[n];
        var strength = new double[n];
        var inRecitation = new bool[n];
        var slowStart = new bool[n];

        // The recitations, and how the phrase opens.
        var recitations = Recitations(pitches);
        bool opensOnRecitation = false;
        if (recitations.Count > 0 && recitations[0].First < RecitationOpeningReach)
        {
            int reciting = pitches[recitations[0].First];
            opensOnRecitation = true;
            for (int j = 0; j < recitations[0].First; j++)
                if (pitches[j] > reciting)
                    opensOnRecitation = false;
            if (opensOnRecitation)
                for (int j = 0; j < recitations[0].First; j++)
                    slowStart[j] = true;
        }
        double recitationStrength = opensOnRecitation ? 1.0 : opening;
        ArsisPhrases++;
        if (opensOnRecitation)
        {
            PhrasesOpeningOnRecitation++;
            for (int j = 0; j < n; j++)
                if (slowStart[j] && pitches[j] >= 0)
                {
                    SlowStartNotes++;
                    if (held[j]) SlowStartNotesHeld++;
                }
        }

        // D443 seventh amendment: each ACCELERANDO — a phrase's opening into a recitation (its
        // lead-in and the recitation), every other recitation, every rise shaped below — is
        // held to its own beginning as sounded, below.
        var accelerandos = new List<(int Start, int End)>();

        // A recitation reaches full speed in `onset` notes: all at once when the onset is one
        // note; after a lead-in (an opening's initium) its first note takes half, then even
        // steps; a recitation that begins its own accelerando starts at drawn speed (D443
        // seventh amendment), then even steps.
        int onset = shape.RecitationOnset;
        for (int r = 0; r < recitations.Count; r++)
        {
            var (first, last) = recitations[r];
            bool leadIn = r == 0 && opensOnRecitation && first > 0;
            accelerandos.Add((leadIn ? 0 : first, last));
            double entry = onset <= 1 ? 1.0 : leadIn ? 0.5 : 0.0;
            double onsetStep = onset <= 1 ? 0.0 : (1.0 - entry) / (onset - 1);
            int reciting = pitches[first];
            int lastFree = -1;
            for (int j = first; j <= last; j++)
                if (!held[j]) lastFree = j;
            double level = 0.0, step = onsetStep;
            for (int j = first; j <= last; j++)
            {
                inRecitation[j] = true;
                if (pitches[j] == reciting)
                    level = j == first ? entry : Math.Min(1.0, level + step);
                else
                {
                    // A step away and back: it gives up part of the quickening it interrupts
                    // (past drawn length above 1), and the recitation regains the full in
                    // NeighbourRecovery notes.
                    level *= 1.0 - shape.NeighbourSlowing;
                    step = (1.0 - level) / shape.NeighbourRecovery;
                }
                share[j] = level;
                strength[j] = recitationStrength;
            }
            if (lastFree > first)
                share[lastFree] = Math.Min(share[lastFree], 1.0 - shape.RecitationEaseOut);
        }

        // The melodic opening's first rise, then every rise of the melisma.
        if (!opensOnRecitation && opening > 0.0)
            ShapeRises(pitches, inRecitation, j => melisma?[j] != true, share, strength, opening, shape,
                onlyFirstWithin: RecitationOpeningReach, accelerandos);
        if (melisma is { } inMelisma && melismaStrength > 0.0)
            ShapeRises(pitches, inRecitation, j => inMelisma[j], share, strength, melismaStrength, shape,
                onlyFirstWithin: -1, accelerandos);

        ulong unit = Math.Max(1UL, grid);
        double slow = urgency * shape.OpeningHold;
        double quick = urgency * shape.Quickening;
        for (int j = 0; j < n; j++)
        {
            if (pitches[j] < 0)
                continue;
            ArsisNotes++;
            if (held[j])
            {
                ArsisNotesHeld++;
                continue;
            }
            double factor = slowStart[j] ? 1.0 + slow : 1.0 - quick * strength[j] * share[j];
            if (factor == 1.0)
                continue;
            ulong factorMillionths = (ulong)Math.Round(Math.Max(0.0, factor) * Millionths, MidpointRounding.AwayFromZero);
            ulong value = RoundToGrid(Scale(durations[j], factorMillionths), unit);
            if (value < durations[j])
            {
                NotesQuickened++;
                ChrononsRemoved += (long)(durations[j] - value);
            }
            else if (value > durations[j])
            {
                NotesSlowed++;
                ChrononsAdded += (long)(value - durations[j]);
            }
            durations[j] = value;
        }

        // D443 seventh amendment (his words 2026-11-11: "an accelerando at the beginning of a
        // word or fragment may have to lengthen its first notes in order for the notes at the
        // end of the accelerando (when it's set to its extreme) to be half the length of the
        // notes assigned to its beginning"): in each accelerando, E is the sounded length of its
        // fastest notes (its highest share, outside a cadence approach); every note before them
        // is lengthened, where it falls short, to its place on the line from E × the full
        // ratio at the beginning (share 0) down to E — at full Urgency and strength the first
        // note sounds Top Speed times the fastest (×2: twice). Only lengthened, never shortened.
        foreach (var (start, end) in accelerandos)
            HoldToBeginning(durations, pitches, held, slowStart, share, strength, quick, unit, start, end);
    }

    /// <summary>
    /// D443 seventh amendment: one accelerando from <paramref name="start"/> to
    /// <paramref name="end"/> held to its beginning as sounded (see <see cref="Arsis"/>). Its
    /// fastest notes are those at its highest share outside a cadence approach; nothing is done
    /// when it has none (all of them held, or no quickening).
    /// </summary>
    private static void HoldToBeginning(ulong[] durations, IReadOnlyList<int> pitches, bool[] held, bool[] slowStart,
        double[] share, double[] strength, double quick, ulong unit, int start, int end)
    {
        bool Counts(int j) => pitches[j] >= 0 && !held[j] && !slowStart[j];
        double top = 0.0;
        for (int j = start; j <= end; j++)
            if (Counts(j) && share[j] > top) top = share[j];
        int firstFastest = -1, count = 0;
        UInt128 sum = 0;
        if (top > 0.0)
        {
            for (int j = start; j <= end; j++)
                if (Counts(j) && share[j] >= top - 1e-9)
                {
                    if (firstFastest < 0) firstFastest = j;
                    sum += durations[j];
                    count++;
                }
        }
        else
        {
            // Its quickening falls inside a cadence approach, which keeps its lengths: the
            // accelerando ends at the approach's first note, and only the notes before the
            // approach are lengthened (so the approach still never gets shorter).
            for (int j = start + 1; j <= end && firstFastest < 0; j++)
                if (pitches[j] >= 0 && held[j] && !slowStart[j])
                {
                    firstFastest = j;
                    sum = durations[j];
                    count = 1;
                    top = share[j] > 0.0 ? share[j] : 1.0;
                }
        }
        if (count == 0)
            return;
        // The full quickening of this accelerando: at full Urgency and strength the Top Speed's.
        double q = quick * strength[firstFastest];
        if (q <= 0.0 || q >= 1.0)
            return;
        ulong fastest = (ulong)(sum / (UInt128)count);
        for (int j = start; j < firstFastest; j++)
        {
            if (pitches[j] < 0 || held[j])
                continue;
            // Its place between the beginning (0) and the fastest notes (1); the fastest notes
            // are held to the full ratio from the beginning even where the line never reaches
            // the full quickening (a short recitation, its last note easing back).
            double p = slowStart[j] ? 0.0 : Math.Clamp(share[j] / top, 0.0, 1.0);
            double ratio = (1.0 - q * p) / (1.0 - q);
            ulong ratioMillionths = (ulong)Math.Round(ratio * Millionths, MidpointRounding.AwayFromZero);
            ulong floor = RoundUpToGrid(Scale(fastest, ratioMillionths), unit);
            if (floor > durations[j])
            {
                NotesSlowed++;
                ChrononsAdded += (long)(floor - durations[j]);
                durations[j] = floor;
            }
        }
    }

    /// <summary>
    /// The RECITATIONS of a line, found by their shape (D443 fifth amendment, his "we're concerned
    /// with shape kind"): each a stretch that begins and ends on one pitch, sounds it at least
    /// three times and twice in a row at least once, and holds no other note but a single one a
    /// step (one or two semitones) away from it with that pitch on both sides. A rest (a negative
    /// pitch) ends a stretch. As first and last note indices, in order, not overlapping.
    /// </summary>
    public static List<(int First, int Last)> Recitations(IReadOnlyList<int> pitches)
    {
        var found = new List<(int, int)>();
        if (pitches is null)
            return found;
        int i = 0;
        while (i < pitches.Count)
        {
            int r = pitches[i];
            if (r < 0)
            {
                i++;
                continue;
            }
            int j = i, count = 1;
            bool repeated = false;
            while (true)
            {
                if (j + 1 < pitches.Count && pitches[j + 1] == r)
                {
                    j++;
                    count++;
                    repeated = true;
                    continue;
                }
                if (j + 2 < pitches.Count && pitches[j + 1] >= 0 && IsStep(pitches[j + 1] - r) && pitches[j + 2] == r)
                {
                    j += 2;
                    count++;
                    continue;
                }
                break;
            }
            if (count >= 3 && repeated)
            {
                found.Add((i, j));
                i = j + 1;
            }
            else
                i++;
        }
        return found;
    }

    private static bool IsStep(int semitones) => semitones is >= -2 and <= 2 and not 0;

    /// <summary>
    /// Shapes the rises of a line among the notes <paramref name="eligible"/> admits outside a
    /// recitation: each maximal rising run (a repeated note does not break it) of two steps up or
    /// more quickens from nothing at its first note to the full — over the whole rise to its top,
    /// or within the <paramref name="shape"/>'s Rise Onset notes; the top of a rise of three or
    /// more gives up the Top Ease; the descent after the top, among the same notes, slows back —
    /// over the whole descent to its foot, or within the Descent Reach notes — to drawn length, or
    /// past it by the Descent Slowing. Where two shapes meet on a note, the one that moves it
    /// further from drawn length keeps it. With <paramref name="onlyFirstWithin"/> ≥ 0 only the
    /// first such rise is shaped, and only if it begins before that note.
    /// </summary>
    private static void ShapeRises(IReadOnlyList<int> pitches, bool[] inRecitation, Func<int, bool> eligible,
        double[] share, double[] strength, double amount, Obligation.ArsisShapeSettings shape, int onlyFirstWithin,
        List<(int Start, int End)> accelerandos)
    {
        int n = pitches.Count;
        bool Ok(int j) => j >= 0 && j < n && pitches[j] >= 0 && !inRecitation[j] && eligible(j);
        void Set(int j, double s)
        {
            if (Math.Abs(s * amount) > Math.Abs(share[j] * strength[j]))
            {
                share[j] = s;
                strength[j] = amount;
            }
        }

        int i = 0;
        while (i + 1 < n)
        {
            if (!Ok(i) || !Ok(i + 1) || pitches[i + 1] <= pitches[i])
            {
                i++;
                continue;
            }
            int end = i, ups = 0;
            while (Ok(end + 1) && pitches[end + 1] >= pitches[end])
            {
                if (pitches[end + 1] > pitches[end]) ups++;
                end++;
            }
            int top = end;
            while (top > i && pitches[top - 1] == pitches[top]) top--;
            if (ups < 2)
            {
                i = end;
                continue;
            }
            if (onlyFirstWithin >= 0 && i >= onlyFirstWithin)
                return;

            int riseReach = shape.RiseOnset > 0 ? shape.RiseOnset : top - i;
            for (int j = i; j < top; j++)
                Set(j, Math.Min(1.0, (double)(j - i) / Math.Max(1, riseReach)));
            double atTop = ups >= 3 ? 1.0 - shape.TopEase : 1.0;
            for (int j = top; j <= end; j++)
                Set(j, atTop);
            // D443 seventh amendment: the rise is an accelerando, held to its beginning.
            accelerandos.Add((i, end));

            int foot = end;
            while (Ok(foot + 1) && pitches[foot + 1] <= pitches[foot])
                foot++;
            int descentReach = shape.DescentReach > 0 ? shape.DescentReach : foot - end;
            double atFoot = -shape.DescentSlowing;
            for (int j = end + 1; j <= foot; j++)
                Set(j, atTop + (atFoot - atTop) * Math.Min(1.0, (double)(j - end) / Math.Max(1, descentReach)));

            if (onlyFirstWithin >= 0)
                return;
            i = Math.Max(foot, end);
        }
    }

    /// <summary>
    /// Marks every note inside the approach to a cadence: from
    /// <paramref name="notesBeforeCadence"/> notes before each cadence note up to it, never
    /// past an earlier cadence note or a note marked in <paramref name="approachStartsAfter"/>,
    /// as <see cref="Apply"/> reckons it.
    /// </summary>
    private static bool[] ApproachNotes(int count, IReadOnlyList<ChantNoteFlags> flags,
        IReadOnlyList<bool>? approachStartsAfter, int notesBeforeCadence)
    {
        var held = new bool[count];
        int boundary = -1;
        for (int c = 0; c < count; c++)
        {
            if ((flags[c] & CadenceMask) != 0)
            {
                int start = Math.Max(boundary + 1, c - Math.Max(1, notesBeforeCadence));
                for (int i = start; i <= c; i++)
                    held[i] = true;
                boundary = c;
            }
            else if (approachStartsAfter?[c] == true)
            {
                boundary = c;
            }
        }
        return held;
    }

    /// <summary>A length times a whole number of millionths, in 128 bits (a chronon product never in 64).</summary>
    private static ulong Scale(ulong length, ulong millionths)
        => (ulong)((UInt128)length * millionths / Millionths);

    /// <summary>A length rounded UP to a whole grid step, at least one step (a floor is never missed).</summary>
    private static ulong RoundUpToGrid(ulong length, ulong unit)
        => Math.Max((length + unit - 1) / unit, 1UL) * unit;

    /// <summary>A length rounded to the nearest whole grid step (halves away from zero), at least one step.</summary>
    private static ulong RoundToGrid(ulong length, ulong unit)
    {
        ulong units = (length + unit / 2) / unit;
        return Math.Max(units, 1UL) * unit;
    }
}
