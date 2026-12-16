using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Views.Controls;

/// <summary>
/// The "Walker" tab of the Mode &amp; Mode Framework pane (D229, 2026-08-24): every
/// knob of the stochastic walker in one place. Edits the SUITE-level record
/// (<see cref="ChantSuiteNode.WalkerParameters"/>) plus the two suite dials
/// (conjunct dominance, repercussion — the same values as the Chant Suite
/// Properties sliders). Per-unit and per-phrase overrides exist in the data chain
/// but are not edited here.
///
/// <para>Built in code from a descriptor table (one row per knob: label, ZySlider,
/// value readout) so the ~35 rows stay mechanical. Changing a slider immediately
/// rewrites the suite record; Reset All returns every knob to the historical
/// defaults. All of it is captured into the recipe on Save Asset.</para>
/// </summary>
public sealed class WalkerParametersEditorControl : UserControl
{
    private sealed record Knob(
        string Group,
        string Label,
        string Tip,
        double Min,
        double Max,
        bool IsInt,
        Func<WalkerParameters, double> Get,
        Func<WalkerParameters, double, WalkerParameters> Set);

    private readonly List<(Knob Knob, ZySlider Slider, TextBlock Readout)> _rows = new();
    private ZySlider? _conjunctSlider;
    private ZySlider? _repercussionSlider;
    private TextBlock? _conjunctReadout;
    private TextBlock? _repercussionReadout;
    private ChantSuiteNode? _target;
    private bool _refreshing;

    public WalkerParametersEditorControl()
    {
        Content = BuildUi();
    }

    /// <summary>
    /// The suite root whose record this tab edits. Set by the studio window at
    /// construction; null leaves the tab inert (sliders show defaults).
    /// </summary>
    public ChantSuiteNode? Target
    {
        get => _target;
        set
        {
            if (_target is not null)
                _target.PropertyChanged -= OnTargetPropertyChanged;
            _target = value;
            if (_target is not null)
                _target.PropertyChanged += OnTargetPropertyChanged;
            RefreshFromTarget();
        }
    }

    private void OnTargetPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ChantSuiteNode.WalkerParameters)
            or nameof(ChantSuiteNode.ConjunctDominanceDial)
            or nameof(ChantSuiteNode.RepercussionDial))
        {
            RefreshFromTarget();
        }
    }

    private WalkerParameters Record => _target?.WalkerParameters ?? WalkerParameters.Default;

    // ── Descriptor table: every knob, its group, its bounds, its accessors ──
    private static IReadOnlyList<Knob> Knobs { get; } = BuildKnobs();

    private static List<Knob> BuildKnobs()
    {
        var d = WalkerParameters.Default;
        var list = new List<Knob>
        {
            // Motion
            new("Motion", "Leap threshold", "Smallest interval counted as a leap, in scale degrees.",
                2, 5, true, p => p.Motion.LeapThreshold,
                (p, v) => p with { Motion = p.Motion with { LeapThreshold = (int)v } }),
            new("Motion", "Max leap", "Widest permitted interval, in scale degrees.",
                2, 7, true, p => p.Motion.MaxLeap,
                (p, v) => p with { Motion = p.Motion with { MaxLeap = (int)v } }),
            new("Motion", "Fifth leap debt", "Contrary conjunct degrees owed after a fifth.",
                0, 6, true, p => p.Motion.FifthLeapDebt,
                (p, v) => p with { Motion = p.Motion with { FifthLeapDebt = (int)v } }),
            new("Motion", "Fourth leap debt", "Contrary conjunct degrees owed after a fourth.",
                0, 6, true, p => p.Motion.FourthLeapDebt,
                (p, v) => p with { Motion = p.Motion with { FourthLeapDebt = (int)v } }),
            new("Motion", "Intonation discharge soundings", "Tenor soundings that clear the intonation fifth's debt.",
                1, 6, true, p => p.Motion.IntonationDischargeSoundings,
                (p, v) => p with { Motion = p.Motion with { IntonationDischargeSoundings = (int)v } }),
        };

        // The four conjunct regimes: window and budget each (budget −1 = no constraint).
        for (int r = 0; r < d.Motion.ConjunctRegimes.Length; r++)
        {
            int idx = r;
            list.Add(new("Motion", $"Regime {r + 1} window",
                "Interval-window length of this conjunct regime.",
                0, 8, true,
                p => RegimeAt(p, idx).Window,
                (p, v) => WithRegime(p, idx, win: (int)v)));
            list.Add(new("Motion", $"Regime {r + 1} budget",
                "Disjunct intervals allowed in that window; −1 = unconstrained.",
                -1, 6, true,
                p => RegimeAt(p, idx).Budget,
                (p, v) => WithRegime(p, idx, budget: (int)v)));
        }

        list.AddRange(new Knob[]
        {
            // Interval weights
            new("Interval weights", "Step", "Weight multiplier for stepwise motion.",
                0, 6, false, p => p.IntervalWeights.Step,
                (p, v) => p with { IntervalWeights = p.IntervalWeights with { Step = v } }),
            new("Interval weights", "Third", "Weight multiplier for a third.",
                0, 6, false, p => p.IntervalWeights.Third,
                (p, v) => p with { IntervalWeights = p.IntervalWeights with { Third = v } }),
            new("Interval weights", "Fourth", "Weight multiplier for a fourth.",
                0, 2, false, p => p.IntervalWeights.Fourth,
                (p, v) => p with { IntervalWeights = p.IntervalWeights with { Fourth = v } }),
            new("Interval weights", "Fifth", "Weight multiplier for a fifth.",
                0, 2, false, p => p.IntervalWeights.Fifth,
                (p, v) => p with { IntervalWeights = p.IntervalWeights with { Fifth = v } }),
            new("Interval weights", "Leap compensation step", "Bonus for the contrary step right after a leap.",
                1, 6, false, p => p.IntervalWeights.LeapCompensationStep,
                (p, v) => p with { IntervalWeights = p.IntervalWeights with { LeapCompensationStep = v } }),
            new("Interval weights", "Bounce third, off top", "Damping of an immediate return after rising a third.",
                0, 1, false, p => p.IntervalWeights.BounceThirdOffTop,
                (p, v) => p with { IntervalWeights = p.IntervalWeights with { BounceThirdOffTop = v } }),
            new("Interval weights", "Bounce third, off bottom", "Damping of an immediate return after falling a third.",
                0, 1, false, p => p.IntervalWeights.BounceThirdOffBottom,
                (p, v) => p with { IntervalWeights = p.IntervalWeights with { BounceThirdOffBottom = v } }),
            new("Interval weights", "Bounce fourth, off top", "Damping of an immediate return after rising a fourth.",
                0, 1, false, p => p.IntervalWeights.BounceFourthOffTop,
                (p, v) => p with { IntervalWeights = p.IntervalWeights with { BounceFourthOffTop = v } }),
            new("Interval weights", "Bounce fourth, off bottom", "Damping of an immediate return after falling a fourth.",
                0, 1, false, p => p.IntervalWeights.BounceFourthOffBottom,
                (p, v) => p with { IntervalWeights = p.IntervalWeights with { BounceFourthOffBottom = v } }),
            new("Interval weights", "Bounce fifth+, off top", "Damping of an immediate return after rising a fifth.",
                0, 1, false, p => p.IntervalWeights.BounceWideOffTop,
                (p, v) => p with { IntervalWeights = p.IntervalWeights with { BounceWideOffTop = v } }),
            new("Interval weights", "Bounce fifth+, off bottom", "Damping of an immediate return after falling a fifth.",
                0, 1, false, p => p.IntervalWeights.BounceWideOffBottom,
                (p, v) => p with { IntervalWeights = p.IntervalWeights with { BounceWideOffBottom = v } }),
            new("Interval weights", "F and B as in the antiphons", "1 = in modes 3, 4, 7 and 8 an F and a B a tritone apart with one note between them (F A B, B G F) are kept rare, as in the real antiphons; 0 = no rule about them, as before (D574).",
                0, 1, true, p => p.IntervalWeights.FAndBAsInTheAntiphons ? 1 : 0,
                (p, v) => p with { IntervalWeights = p.IntervalWeights with { FAndBAsInTheAntiphons = v >= 0.5 } }),

            // Recitation
            new("Recitation", "Run cap", "Longest reciting-tone run at intermediate repercussion dials.",
                1, 12, true, p => p.Recitation.RunMax,
                (p, v) => p with { Recitation = p.Recitation with { RunMax = (int)v } }),
            new("Recitation", "Weight scale", "Overall multiplier on the repeat-the-tenor candidate.",
                0, 6, false, p => p.Recitation.WeightScale,
                (p, v) => p with { Recitation = p.Recitation with { WeightScale = v } }),
            new("Recitation", "Weight base", "Dial-independent part of the repercussion weight.",
                0, 2, false, p => p.Recitation.WeightBase,
                (p, v) => p with { Recitation = p.Recitation with { WeightBase = v } }),
            new("Recitation", "Weight dial scale", "How strongly the repercussion dial raises that weight.",
                0, 4, false, p => p.Recitation.WeightDialScale,
                (p, v) => p with { Recitation = p.Recitation with { WeightDialScale = v } }),
            new("Recitation", "Upper neighbor at tenor", "Damping of the step from the tenor upward (non-recitation words).",
                0, 1, false, p => p.Recitation.UpperNeighborAtTenorFactor,
                (p, v) => p with { Recitation = p.Recitation with { UpperNeighborAtTenorFactor = v } }),
            new("Recitation", "Ornament depart: step", "Weight of leaving the tenor upward by one step (D279, calibrated 0.32: departure rate fits the corpus's 15% with a 55% step share).",
                0, 2, false, p => p.Recitation.OrnamentDepartStepWeight,
                (p, v) => p with { Recitation = p.Recitation with { OrnamentDepartStepWeight = v } }),
            new("Recitation", "Ornament depart: third", "Weight of leaving the tenor upward by a third (D279, calibrated 1.4 so the output share fits the corpus's 34%).",
                0, 4, false, p => p.Recitation.OrnamentDepartThirdWeight,
                (p, v) => p with { Recitation = p.Recitation with { OrnamentDepartThirdWeight = v } }),
            new("Recitation", "Ornament depart: wider", "Weight of leaving the tenor upward by a fourth or more (D279, calibrated 5.4 so the output share fits the corpus's 11% - the large value offsets the leap damping).",
                0, 12, false, p => p.Recitation.OrnamentDepartWideWeight,
                (p, v) => p with { Recitation = p.Recitation with { OrnamentDepartWideWeight = v } }),
            new("Recitation", "Ornament: return to tenor", "Above the tenor: weight of the candidate landing back on it (D279, calibrated 1.3 so the output share fits the corpus's 57%).",
                0, 8, false, p => p.Recitation.OrnamentReturnToTenorWeight,
                (p, v) => p with { Recitation = p.Recitation with { OrnamentReturnToTenorWeight = v } }),
            new("Recitation", "Ornament: stay above", "Above the tenor: weight of candidates staying above it (D279, calibrated 0.15 so the output share fits the corpus's 31%).",
                0, 2, false, p => p.Recitation.OrnamentStayAboveWeight,
                (p, v) => p with { Recitation = p.Recitation with { OrnamentStayAboveWeight = v } }),
            new("Recitation", "Ornament: pass below", "Above the tenor: weight of candidates passing below it (D279, calibrated 1.55 so the output share fits the corpus's 12% - the class is also leap-suppressed).",
                0, 4, false, p => p.Recitation.OrnamentBelowTenorWeight,
                (p, v) => p with { Recitation = p.Recitation with { OrnamentBelowTenorWeight = v } }),
            new("Recitation", "Ornament: cycling cap", "Deepest two-pitch alternation licensed in a recitation word, counted in collapsed soundings (5 = A-G-A-G-A). Binds the walker's candidates AND corpus-supplied material at the acceptance gate. Corpus ceiling 5 - depth 6 never occurs. 0 = uncapped, the pre-knob behavior every old recipe keeps.",
                0, 12, true, p => p.Recitation.OrnamentAlternationDepthCap,
                (p, v) => p with { Recitation = p.Recitation with { OrnamentAlternationDepthCap = (int)v } }),

            // Register
            new("Register", "Trespass decay", "Per-degree decay above a word's register ceiling.",
                0, 1, false, p => p.Register.TrespassDecay,
                (p, v) => p with { Register = p.Register with { TrespassDecay = v } }),
            new("Register", "Subfinal homing decay", "Per-degree decay below the final in authentic recitation.",
                0, 1, false, p => p.Register.SubfinalHomingDecay,
                (p, v) => p with { Register = p.Register with { SubfinalHomingDecay = v } }),
            new("Register", "Mutable-B scarcity", "Damping of candidates landing on the mutable B step.",
                0, 1, false, p => p.Register.MutableDegreeScarcityFactor,
                (p, v) => p with { Register = p.Register with { MutableDegreeScarcityFactor = v } }),
            new("Register", "Above tenor: return", "Bonus for returning to or below the tenor.",
                1, 4, false, p => p.Register.AboveTenorReturnFactor,
                (p, v) => p with { Register = p.Register with { AboveTenorReturnFactor = v } }),
            new("Register", "Above tenor: descent", "Bonus for any downward move while above the tenor.",
                1, 4, false, p => p.Register.AboveTenorDescentFactor,
                (p, v) => p with { Register = p.Register with { AboveTenorDescentFactor = v } }),

            // Gravity
            new("Gravity", "Ascent bias strength", "How strongly the segment's directional bias weights motion.",
                0, 2, false, p => p.Gravity.AscentBiasStrength,
                (p, v) => p with { Gravity = p.Gravity with { AscentBiasStrength = v } }),
            new("Gravity", "Registral crest reach", "How far the Registral Bias moves each phrase's highest note: at 1 as far as the antiphons' phrases range, at 0 not at all.",
                0, 2, false, p => p.Gravity.RegistralCrestReach,
                (p, v) => p with { Gravity = p.Gravity with { RegistralCrestReach = v } }),
            new("Gravity", "Registral hold", "Under a Registral Bias below 0, the weight of each step above the height the phrase is held under.",
                0, 1, false, p => p.Gravity.RegistralHoldDecay,
                (p, v) => p with { Gravity = p.Gravity with { RegistralHoldDecay = v } }),
            new("Gravity", "Crest word notes", "The most notes a phrase's apex word is given to climb to its highest note and return.",
                3, 12, true, p => p.Gravity.RegistralCrestWordMaxNotes,
                (p, v) => p with { Gravity = p.Gravity with { RegistralCrestWordMaxNotes = (int)v } }),
            new("Gravity", "Target gravity slope", "Pull toward the target as the word progresses.",
                0, 1, false, p => p.Gravity.TargetGravitySlope,
                (p, v) => p with { Gravity = p.Gravity with { TargetGravitySlope = v } }),
            new("Gravity", "Target gravity floor", "Smallest surviving weight under target gravity.",
                0, 1, false, p => p.Gravity.TargetGravityFloor,
                (p, v) => p with { Gravity = p.Gravity with { TargetGravityFloor = v } }),
            new("Gravity", "Final-note gravity slope", "Pull of the last note toward the target.",
                0, 1, false, p => p.Gravity.FinalNoteGravitySlope,
                (p, v) => p with { Gravity = p.Gravity with { FinalNoteGravitySlope = v } }),
            new("Gravity", "Final-note gravity floor", "Smallest surviving weight on the last note.",
                0, 1, false, p => p.Gravity.FinalNoteGravityFloor,
                (p, v) => p with { Gravity = p.Gravity with { FinalNoteGravityFloor = v } }),

            // Opening
            new("Opening", "Start on final, weight", "Draw weight for opening on the final.",
                0, 20, true, p => p.Opening.FinalisStartWeight,
                (p, v) => p with { Opening = p.Opening with { FinalisStartWeight = (int)v } }),
            new("Opening", "Start on mediant, weight", "Draw weight for opening on the mediant.",
                0, 20, true, p => p.Opening.MediantStartWeight,
                (p, v) => p with { Opening = p.Opening with { MediantStartWeight = (int)v } }),
            new("Opening", "Start on subfinal, weight", "Draw weight for opening on the subfinal, where permitted.",
                0, 20, true, p => p.Opening.SubfinalStartWeight,
                (p, v) => p with { Opening = p.Opening with { SubfinalStartWeight = (int)v } }),
            new("Opening", "Budget: max of two draws", "1 = longer openings favored (two draws); 0 = one draw.",
                0, 1, true, p => p.Opening.DrawBudgetAsMaxOfTwoUniforms ? 1 : 0,
                (p, v) => p with { Opening = p.Opening with { DrawBudgetAsMaxOfTwoUniforms = v >= 0.5 } }),
            new("Opening", "Note count from the corpus", "1 = the antiphon's opening word's note count is drawn from the corpus's opening words of its mode (one to ten notes); while \"Opening word reaches the reciting tone\" is 1, a one-note opening is its drawn last note and a two-note one starts on a first note drawn from the corpus's two-note openings that end on it; 0 = two to four notes, and a two-note opening the final, then the reciting tone, as before (D435 second amendment).",
                0, 1, true, p => p.Opening.NoteCountFromCorpus ? 1 : 0,
                (p, v) => p with { Opening = p.Opening with { NoteCountFromCorpus = v >= 0.5 } }),
            new("Opening", "Length by the next word", "1 = the antiphon's opening word takes its note count from the corpus's opening words of its mode before the same kind of word as the one after it (a closing word, a medial cadence word, any other), with no upper limit, and whether one of four notes or more must sound the reciting tone is drawn apart for four to ten notes and for eleven or more. Acts only while \"Note count from the corpus\" is 1. 0 = one to ten notes, longer ones drawn and held as ten, as before (D435 eighth amendment).",
                0, 1, true, p => p.Opening.LengthByNextWord ? 1 : 0,
                (p, v) => p with { Opening = p.Opening with { LengthByNextWord = v >= 0.5 } }),
            new("Opening", "Three-note opening from the corpus", "1 = a three-note opening word is one of the corpus's three-note opening words of its mode, as written, before the same kind of word as the one after it (a closing word, a medial cadence word, any other); where the corpus has fewer than twenty such words it is walked. Acts only while \"Note count from the corpus\" and \"Opening word reaches the reciting tone\" are 1. 0 = walked, as before (D435 fourth amendment).",
                0, 1, true, p => p.Opening.ThreeNoteOpeningFromCorpus ? 1 : 0,
                (p, v) => p with { Opening = p.Opening with { ThreeNoteOpeningFromCorpus = v >= 0.5 } }),
            new("Opening", "First note from the corpus", "1 = an opening word of four notes or more starts on a first note drawn from the corpus's opening words of its mode, before the same kind of word, that sound the reciting tone, or that never do, as its draw says; a corpus initium figure that does not begin there is drawn again or left out. Acts only while \"Opening word reaches the reciting tone\" is 1. 0 = the start roll or the phrase type's entry window places it, as before (D435 fifth amendment).",
                0, 1, true, p => p.Opening.FirstNoteFromCorpus ? 1 : 0,
                (p, v) => p with { Opening = p.Opening with { FirstNoteFromCorpus = v >= 0.5 } }),
            new("Opening", "Highest note from the corpus", "1 = an opening word of four notes or more takes its first, highest and last notes together from one of the corpus's opening words of its mode, before the same kind of word, that sound the reciting tone, or that never do, as its draw says; the walk never goes above that highest note, must reach it, and has three times the tries; where the corpus has fewer than twenty such words, the first and last notes are drawn apart. Acts only while \"First note from the corpus\" and \"Opening last note by whether it reaches\" are 1. 0 = as before (D435 sixth amendment).",
                0, 1, true, p => p.Opening.HighestNoteFromCorpus ? 1 : 0,
                (p, v) => p with { Opening = p.Opening with { HighestNoteFromCorpus = v >= 0.5 } }),
            new("Opening", "Repeated note: long runs", "1 = inside an opening word one pitch may sound four times or more in a row, up to the run cap below (the corpus's long opening words do so in about one in eleven); 0 = three at most, as before (D435 sixth amendment).",
                0, 1, true, p => p.Opening.LongRuns ? 1 : 0,
                (p, v) => p with { Opening = p.Opening with { LongRuns = v >= 0.5 } }),
            new("Opening", "Repeated note: weight", "Weight of a note repeating the one before it inside an opening word of three notes or more, the second and last notes apart (D435 fifth amendment; fitted again in the seventh so the opening words repeat as the corpus's do). 0 = a repeated note is refused, as before.",
                0, 8, false, p => p.Opening.RepeatWeight,
                (p, v) => p with { Opening = p.Opening with { RepeatWeight = v } }),
            new("Opening", "Repeated note: second note", "Weight of an opening word's second note repeating its first, an opening that starts by reciting on one pitch (D435 seventh amendment, fitted: the corpus's long opening words do so 43% of the time). Set it equal to \"Repeated note: weight\" for the one weight, as before; 0 = refused there.",
                0, 16, false, p => p.Opening.SecondNoteRepeatWeight,
                (p, v) => p with { Opening = p.Opening with { SecondNoteRepeatWeight = v } }),
            new("Opening", "Repeated note: last note", "Weight of an opening word's last note repeating the one before it (D435 fifth amendment; fitted again in the seventh). 0 = refused, as before.",
                0, 16, false, p => p.Opening.LastNoteRepeatWeight,
                (p, v) => p with { Opening = p.Opening with { LastNoteRepeatWeight = v } }),
            new("Opening", "Repeated note: run cap", "Most soundings of one pitch in a row inside an opening word (D435 fifth amendment); above three only while \"Repeated note: long runs\" is 1 (sixth amendment: 12).",
                2, 16, true, p => p.Opening.RepeatRunMax,
                (p, v) => p with { Opening = p.Opening with { RepeatRunMax = (int)v } }),
            new("Opening", "Corpus initium figures", "1 = openings draw from the corpus figure table (D248); 0 = the roll above alone.",
                0, 1, true, p => p.Opening.UseCorpusInitiumFigures ? 1 : 0,
                (p, v) => p with { Opening = p.Opening with { UseCorpusInitiumFigures = v >= 0.5 } }),
            new("Opening", "Initium figure length", "Notes drawn per corpus initium figure.",
                2, 6, true, p => p.Opening.InitiumFigureLength,
                (p, v) => p with { Opening = p.Opening with { InitiumFigureLength = (int)v } }),
            new("Opening", "Initium figure min count", "A figure needs this many corpus melodies to enter its table.",
                1, 20, true, p => p.Opening.InitiumFigureMinCount,
                (p, v) => p with { Opening = p.Opening with { InitiumFigureMinCount = (int)v } }),
            new("Opening", "Initium mode sample floor", "A mode with fewer corpus melodies uses the global figure table.",
                0, 200, true, p => p.Opening.InitiumFigureMinMelodiesPerMode,
                (p, v) => p with { Opening = p.Opening with { InitiumFigureMinMelodiesPerMode = (int)v } }),

            // Ordinary words (D524)
            new("Ordinary words", "Note count from the corpus", "1 = an ordinary (Body) word's note count is drawn from the corpus's ordinary words of its mode (one to ten notes, 3.3 on average); 0 = the old even draw, three to six (D524).",
                0, 1, true, p => p.OrdinaryWords.NoteCountFromCorpus ? 1 : 0,
                (p, v) => p with { OrdinaryWords = p.OrdinaryWords with { NoteCountFromCorpus = v >= 0.5 } }),
            new("Ordinary words", "Phrase opening from the corpus", "1 = an ordinary word that opens a phrase starts on a note drawn from the corpus's phrase openings of its mode, and the phrase type's opening window does not move it; 0 = it starts on the mediant, moved into that window (D525).",
                0, 1, true, p => p.OrdinaryWords.OpeningNoteFromCorpus ? 1 : 0,
                (p, v) => p with { OrdinaryWords = p.OrdinaryWords with { OpeningNoteFromCorpus = v >= 0.5 } }),
            new("Ordinary words", "Land on the drawn last note", "1 = an ordinary word must end on the last note it drew from the corpus (redrawn until it does; if every try misses, the walk ending nearest it is kept); 0 = the drawn note is only aimed at (D526).",
                0, 1, true, p => p.OrdinaryWords.LandOnDrawnLastNote ? 1 : 0,
                (p, v) => p with { OrdinaryWords = p.OrdinaryWords with { LandOnDrawnLastNote = v >= 0.5 } }),
            new("Ordinary words", "Repeated note: weight", "Weight of a note repeating the one before it inside an ordinary word, the last note apart (D524, calibrated so the generated words fit the corpus). 0 = a repeated note is refused.",
                0, 4, false, p => p.OrdinaryWords.RepeatWeight,
                (p, v) => p with { OrdinaryWords = p.OrdinaryWords with { RepeatWeight = v } }),
            new("Ordinary words", "Repeated note: last note", "Weight of an ordinary word's last note repeating the one before it; the corpus repeats the last note more than any other (D524, calibrated). 0 = refused.",
                0, 8, false, p => p.OrdinaryWords.LastNoteRepeatWeight,
                (p, v) => p with { OrdinaryWords = p.OrdinaryWords with { LastNoteRepeatWeight = v } }),
            new("Ordinary words", "Repeated note: run cap", "Most soundings of one pitch in a row inside an ordinary word (corpus: four or more in 0.6% of its runs).",
                2, 6, true, p => p.OrdinaryWords.RepeatRunMax,
                (p, v) => p with { OrdinaryWords = p.OrdinaryWords with { RepeatRunMax = (int)v } }),

            // Closing words (D529)
            new("Closing words", "Note count from the corpus", "1 = a closing word's whole note count is drawn from the corpus's closing words of its mode and place (one to ten notes, 4.1 on average; a one-note word is the final alone); 0 = three walked notes before the cadence figure, as before (D529).",
                0, 1, true, p => p.ClosingWords.NoteCountFromCorpus ? 1 : 0,
                (p, v) => p with { ClosingWords = p.ClosingWords with { NoteCountFromCorpus = v >= 0.5 } }),
            new("Closing words", "Drawn by the note before", "1 = a closing word is drawn from the corpus's closing words of its mode and place that follow the same note the word before it ends on: a word of one to three notes as the corpus wrote it, a longer word its note count and first note, the cadence figure after; where the corpus has fewer than twenty such words, as at 0. Acts only while \"Note count from the corpus\" is 1. 0 = as D529 was first built (D529 first amendment).",
                0, 1, true, p => p.ClosingWords.DrawnByTheNoteBefore ? 1 : 0,
                (p, v) => p with { ClosingWords = p.ClosingWords with { DrawnByTheNoteBefore = v >= 0.5 } }),

            // Medial cadence words (D530)
            new("Medial cadence words", "Note count from the corpus", "1 = a medial cadence word's whole note count (the cadence inside a chant that lands on the reciting tone) is drawn from the corpus's medial cadence words of its mode (one to ten notes, 4.0 on average; a one-note word is the reciting tone alone); 0 = three walked notes before the cadence figure, as before (D530).",
                0, 1, true, p => p.MedialCadenceWords.NoteCountFromCorpus ? 1 : 0,
                (p, v) => p with { MedialCadenceWords = p.MedialCadenceWords with { NoteCountFromCorpus = v >= 0.5 } }),

            // Word endings (D532)
            new("Word endings", "Last note by the next word", "1 = an ordinary word's last note is drawn from the corpus's ordinary words before the same kind of word as the one after it (a closing word, a medial cadence word, any other); 0 = drawn from every ordinary word alike, as before (D532).",
                0, 1, true, p => p.WordEndings.LastNoteByNextWord ? 1 : 0,
                (p, v) => p with { WordEndings = p.WordEndings with { LastNoteByNextWord = v >= 0.5 } }),
            new("Word endings", "Steer to the cadence figure", "1 = a word before a cadence word is steered to end one step from the cadence figure's first note, as before; 0 = it ends on its own drawn note and the cadence word makes the join (D532).",
                0, 1, true, p => p.WordEndings.SteerToCadenceFigure ? 1 : 0,
                (p, v) => p with { WordEndings = p.WordEndings with { SteerToCadenceFigure = v >= 0.5 } }),
            new("Word endings", "Pull phrase end into window", "1 = a phrase's last note is pulled into its phrase type's target window, as before; 0 = it keeps the note it was drawn or walked to (D532).",
                0, 1, true, p => p.WordEndings.PullPhraseEndIntoWindow ? 1 : 0,
                (p, v) => p with { WordEndings = p.WordEndings with { PullPhraseEndIntoWindow = v >= 0.5 } }),
            new("Word endings", "Opening word reaches the reciting tone", "1 = the antiphon's opening word must sound the reciting tone at least once and ends on a last note drawn from the corpus's opening words by the kind of word after it; 0 = the opening word of a rising phrase ends on the reciting tone, as D435 was first built (D435 first amendment).",
                0, 1, true, p => p.WordEndings.OpeningWordReachesRecitingTone ? 1 : 0,
                (p, v) => p with { WordEndings = p.WordEndings with { OpeningWordReachesRecitingTone = v >= 0.5 } }),
            new("Word endings", "Opening word reaches it as often as the corpus", "1 = an opening word of three notes or more must sound the reciting tone only as often as the corpus's opening words do, by its mode, its length and the kind of word after it (before an ordinary word nearly always, before a closing word about one time in three, in mode 1 about one in nine); when it need not, it only ends on its drawn last note. Acts only while \"Opening word reaches the reciting tone\" is 1. 0 = every such opening word must sound it, as the D435 first amendment was built (D435 third amendment).",
                0, 1, true, p => p.WordEndings.OpeningWordReachesItAsOftenAsTheCorpus ? 1 : 0,
                (p, v) => p with { WordEndings = p.WordEndings with { OpeningWordReachesItAsOftenAsTheCorpus = v >= 0.5 } }),
            new("Word endings", "Opening last note by whether it reaches", "1 = an opening word that need not sound the reciting tone does not sound it (a walk that does is drawn again), and one of four notes or more takes its last note from the corpus's opening words that sound the reciting tone, or that never do, as its draw says. Acts only while \"Opening word reaches it as often as the corpus\" is 1. 0 = an opening word that need not sound it may still, and its last note is drawn from every opening word alike (D435 fourth amendment).",
                0, 1, true, p => p.WordEndings.OpeningLastNoteByWhetherItReaches ? 1 : 0,
                (p, v) => p with { WordEndings = p.WordEndings with { OpeningLastNoteByWhetherItReaches = v >= 0.5 } }),

            // Engine
            new("Engine", "Max retries", "Whole-word attempts before the single-note fallback.",
                1, 40, true, p => p.Engine.MaxRetries,
                (p, v) => p with { Engine = p.Engine with { MaxRetries = (int)v } }),
        });
        return list;
    }

    private static ConjunctRegime RegimeAt(WalkerParameters p, int idx) =>
        idx < p.Motion.ConjunctRegimes.Length ? p.Motion.ConjunctRegimes[idx] : new ConjunctRegime(0, -1);

    private static WalkerParameters WithRegime(WalkerParameters p, int idx, int? win = null, int? budget = null)
    {
        var regimes = p.Motion.ConjunctRegimes;
        if (idx >= regimes.Length) return p;
        var old = regimes[idx];
        var next = regimes.SetItem(idx, new ConjunctRegime(win ?? old.Window, budget ?? old.Budget));
        return p with { Motion = p.Motion with { ConjunctRegimes = next } };
    }

    // ── UI construction ──

    private static readonly Brush LabelBrush = Brushes.White;
    private static readonly Brush HeaderBrush = new SolidColorBrush(Color.FromRgb(0x5E, 0xFC, 0xFF));
    private static readonly Brush ReadoutBrush = new SolidColorBrush(Color.FromRgb(0xB0, 0xB0, 0xB0));

    private FrameworkElement BuildUi()
    {
        var stack = new StackPanel { Margin = new Thickness(10, 6, 10, 10) };

        // The two suite dials, shown here so every walker input is in one place.
        stack.Children.Add(GroupHeader("Dials (suite defaults)"));
        (_conjunctSlider, _conjunctReadout) = AddRow(stack,
            "Conjunct dominance", 0, 1, false,
            "Resistance to thirds and larger; 1 = most stepwise.",
            v => { if (_target != null && !_refreshing) _target.ConjunctDominanceDial = v; });
        (_repercussionSlider, _repercussionReadout) = AddRow(stack,
            "Repercussion", 0, 1, false,
            "Tenor fraction of a recitation word; 0 = none, 1 = drone.",
            v => { if (_target != null && !_refreshing) _target.RepercussionDial = v; });

        string? group = null;
        foreach (var knob in Knobs)
        {
            if (knob.Group != group)
            {
                group = knob.Group;
                stack.Children.Add(GroupHeader(group));
            }
            var local = knob;
            var (slider, readout) = AddRow(stack, knob.Label, knob.Min, knob.Max, knob.IsInt, knob.Tip,
                v =>
                {
                    if (_target == null || _refreshing) return;
                    _target.WalkerParameters = local.Set(_target.WalkerParameters, v);
                    UpdateReadouts();
                });
            _rows.Add((knob, slider, readout));
        }

        var reset = new Button
        {
            Content = "Reset All to Defaults",
            Margin = new Thickness(0, 12, 0, 0),
            Padding = new Thickness(10, 3, 10, 3),
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = Brushes.Black,
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x5A, 0x5A, 0x5A)),
            ToolTip = "Returns every knob above, including both dials, to its default."
        };
        reset.Click += (_, _) =>
        {
            if (_target == null) return;
            _target.WalkerParameters = WalkerParameters.Default;
            _target.ConjunctDominanceDial = 1.0;
            _target.RepercussionDial = RepercussionParameters.Default;
            RefreshFromTarget();
        };
        stack.Children.Add(reset);

        // D554: the house dark scroll bars.
        if (TryFindResource("DarkHalfWidthScrollBar") is Style darkScrollBar)
            Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] =
                new Style(typeof(System.Windows.Controls.Primitives.ScrollBar), darkScrollBar);

        var scroll = new ScrollViewer
        {
            Content = stack,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            MaxHeight = 420
        };
        Loaded += (_, _) => RefreshFromTarget();
        return scroll;
    }

    private static TextBlock GroupHeader(string text) => new()
    {
        Text = text,
        Foreground = HeaderBrush,
        FontSize = 12,
        FontWeight = FontWeights.SemiBold,
        Margin = new Thickness(0, 10, 0, 4)
    };

    private static (ZySlider Slider, TextBlock Readout) AddRowStatic(
        Panel host, string label, double min, double max, bool isInt, string tip, Action<double> onChanged)
    {
        var row = new Grid { Margin = new Thickness(0, 1, 0, 1) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(215) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) });

        var text = new TextBlock
        {
            Text = label + ":",
            Foreground = LabelBrush,
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = tip
        };
        Grid.SetColumn(text, 0);
        row.Children.Add(text);

        var slider = new ZySlider
        {
            Minimum = min,
            Maximum = max,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
            ToolTip = tip
        };
        if (isInt)
        {
            slider.TickFrequency = 1;
            slider.IsSnapToTickEnabled = true;
        }
        Grid.SetColumn(slider, 1);
        row.Children.Add(slider);

        var readout = new TextBlock
        {
            Foreground = ReadoutBrush,
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(readout, 2);
        row.Children.Add(readout);

        slider.ValueChanged += (_, e) =>
        {
            readout.Text = isInt ? ((int)e.NewValue).ToString() : e.NewValue.ToString("0.00");
            onChanged(e.NewValue);
        };

        host.Children.Add(row);
        return (slider, readout);
    }

    private (ZySlider, TextBlock) AddRow(
        Panel host, string label, double min, double max, bool isInt, string tip, Action<double> onChanged)
        => AddRowStatic(host, label, min, max, isInt, tip, onChanged);

    private void RefreshFromTarget()
    {
        _refreshing = true;
        try
        {
            var p = Record;
            foreach (var (knob, slider, readout) in _rows)
            {
                double v = knob.Get(p);
                slider.Value = v;
                readout.Text = knob.IsInt ? ((int)v).ToString() : v.ToString("0.00");
            }
            if (_conjunctSlider != null && _conjunctReadout != null)
            {
                double v = _target?.ConjunctDominanceDial ?? 1.0;
                _conjunctSlider.Value = v;
                _conjunctReadout.Text = v.ToString("0.00");
            }
            if (_repercussionSlider != null && _repercussionReadout != null)
            {
                double v = _target?.RepercussionDial ?? RepercussionParameters.Default;
                _repercussionSlider.Value = v;
                _repercussionReadout.Text = v.ToString("0.00");
            }
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void UpdateReadouts()
    {
        var p = Record;
        foreach (var (knob, _, readout) in _rows)
        {
            double v = knob.Get(p);
            readout.Text = knob.IsInt ? ((int)v).ToString() : v.ToString("0.00");
        }
    }
}
