using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Help;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// The box the piano roll's cursor lane opens at Apply agent ▸ Counterpoint agent (ruling
/// D212 sixth amendment, 2026-11-12: agents are applied from the piano roll, not from the
/// Counterpoint Agent Studio): the saved agent, the seed (blank = a new one), where the
/// soggetti come from (the span's own melody, or a melody asset — C126 second amendment),
/// and the staff each voice the agent generates is written into (ruling D560, his "1",
/// 2026-12-04).
/// <para>Ruling C172 (2026-12-05, his words: "Once I've applied a counterpoint agent, if I
/// don't like the results of that seed, doing it again with the same settings but another
/// seed or agent involves a number of steps. Let's eliminate that. The Apply counterpoint
/// agent should remain visible with everything disabled except the Cancel and Apply buttons
/// lane, Seed Lane, and Agent Lane"): the box does not block the main window and stays open
/// after Apply. The main window runs the agent (<see cref="Run"/>); once voices have been
/// generated only the Agent list, the Seed box, Cancel and Apply can be used, and the next
/// Apply takes the voices generated last out of the score before it generates again
/// (<see cref="CounterpointAgentApplication.TakeOut"/>).</para>
/// </summary>
public partial class ApplyCounterpointAgentDialog : DialogLiteWindow
{
    /// <summary>The first entry of the Soggetti list.</summary>
    public const string SpanMelody = "The span's own melody";

    // The last choices, offered again the next time the box opens (this run of the program).
    private static Guid? _lastAgentId;
    private static string _lastSeedText = "";
    // The seed the agent held when it was last applied (D583 fifth amendment): an agent
    // saved since with another seed opens the box on that seed, not on the last text.
    private static long? _lastAgentSeed;
    private static string _lastSoggetti = SpanMelody;
    // D560: the staves last chosen, offered again only for the same score and the same span
    // (so another seed over that span goes into the same staves), by voice name.
    private static WeakReference<Composition>? _lastScore;
    private static ChrononSpan? _lastSpan;
    private static Dictionary<string, int> _lastStaffByVoice = new();

    private readonly IReadOnlyList<CounterpointStyleAgentDefinition> _agents;
    private readonly Composition? _score;
    private readonly ChrononSpan? _span;
    private readonly Func<bool>? _saveScore;
    // Null when there is no score or no span to offer staves from; the run then refuses
    // with what is missing, as before. Read again from the score at each Apply (C172: the
    // box no longer blocks the main window, so the score can change while it is open).
    private IReadOnlyList<CounterpointAgentApplication.StaffOffer>? _staves;
    private IReadOnlyList<CounterpointAgentApplication.GeneratedVoice> _voices =
        Array.Empty<CounterpointAgentApplication.GeneratedVoice>();
    private readonly List<DropList> _staffLists = new();
    private readonly List<TextBlock> _staffNames = new();
    // C172 first amendment: the melody's own row among the voices' rows, where the melody
    // sounds as it stands; null where the agent generates a voice in the melody's place.
    private DropList? _melodyList;
    private TextBlock? _melodyName;

    /// <summary>C172 first amendment: what the melody row's list says.</summary>
    public const string FixedMelody = "The fixed melody";

    // C172: the box's state. _running while the agent works (everything is disabled);
    // _hasApplied once voices have been generated into the score from this box (only the
    // Agent list, the Seed box, Cancel and Apply can then be used); _applied is what that
    // application recorded, null where it was not recorded; _appliedVoiceNames are the
    // voices it generated; _writeOverAgreed are the staves he has answered Write Over for,
    // as the score stood before the application now in it.
    private bool _running;
    private bool _hasApplied;
    private bool _ready;
    private CounterpointAgentApplication.RecordedApplication? _applied;
    private IReadOnlyList<string> _appliedVoiceNames = Array.Empty<string>();
    private readonly HashSet<int> _writeOverAgreed = new();

    /// <summary>The chosen agent; set when Apply has read the choices.</summary>
    public CounterpointStyleAgentDefinition? Agent { get; private set; }

    /// <summary>The seed to compose from; set when Apply has read the choices.</summary>
    public long Seed { get; private set; }

    /// <summary>The melody asset that is the source of the soggetti, or null for the span's
    /// own melody; set when Apply has read the choices.</summary>
    public MelodyAsset? SoggettoAsset { get; private set; }

    /// <summary>D560: the staff chosen for each voice the agent generates; set when Apply has
    /// read the choices and the box had staves to offer, else null.</summary>
    public IReadOnlyList<CounterpointAgentApplication.VoiceStaff>? VoiceStaves { get; private set; }

    /// <summary>The composition the box was opened for, or null.</summary>
    public Composition? Score => _score;

    /// <summary>
    /// C172: the run behind the Apply button, set by the window that opens the box. It
    /// applies the choices read (<see cref="Agent"/>, <see cref="Seed"/>,
    /// <see cref="SoggettoAsset"/>, <see cref="VoiceStaves"/>) and answers what was generated
    /// into the score, or null when nothing was. With none set, Apply reads the choices and
    /// closes the box.
    /// </summary>
    public Func<ApplyCounterpointAgentDialog, System.Threading.Tasks.Task<CounterpointAgentApplication.Outcome?>>? Run { get; set; }

    /// <summary>
    /// C172: the composition the piano roll shows now (null in Asset mode or with none
    /// open), set by the window that opens the box. Apply generates nothing when it is no
    /// longer the composition the box was opened for, or the edit span is no longer the
    /// span it was opened for.
    /// </summary>
    public Func<Composition?>? ShownScore { get; set; }

    /// <summary>True while the agent works from this box.</summary>
    public bool IsRunning => _running;

    /// <summary>
    /// C172: the choices he made at the phrases the melody opens in long even notes (C169
    /// first amendment) when voices were last generated from this box, or null. The run hands
    /// them in again, so that another seed or agent "with the same settings" asks nothing
    /// again; they stand while the melody's openings are the same.
    /// </summary>
    public IReadOnlyList<ChordalBlockOpeningChoice>? BlockOpeningAnswers { get; private set; }

    /// <summary>The box for <paramref name="score"/> (the composition the roll shows, or
    /// null) and <paramref name="span"/> (the edit span, or null while it is not marked);
    /// <paramref name="saveScore"/> saves the composition (Save &amp; Write Over).</summary>
    public ApplyCounterpointAgentDialog(Composition? score, ChrononSpan? span, Func<bool>? saveScore)
        : this(CounterpointAgentLibrary.Instance.All, MelodyNames(), score, span, saveScore)
    {
    }

    /// <summary>For tests: the agents and the melody asset names given.</summary>
    internal ApplyCounterpointAgentDialog(
        IReadOnlyList<CounterpointStyleAgentDefinition> agents, IReadOnlyList<string> melodyNames,
        Composition? score = null, ChrononSpan? span = null, Func<bool>? saveScore = null)
    {
        InitializeComponent();
        // D583 sixth amendment (2026-12-25, his "so that the user can go back and apply the
        // same generator over the same passage with different seeds"): the agent the piece
        // was generated by, as the piece itself holds it, stands first in the Agent list, with
        // the seed it was generated from; it is the agent as it was then, whatever has become
        // of the saved one since.
        var names = agents.Select(a => a.Name).ToList();
        // Seventh amendment: that agent composes with the style values the piece holds.
        if (StoredStyleValues.AgentOf(score?.GenerativeTree?.Generator) is { } piecesOwn)
        {
            agents = new[] { piecesOwn }.Concat(agents).ToList();
            names.Insert(0, StoredInThisPiece(piecesOwn.Name));
            PiecesOwnAgentListed = true;
        }
        CandidateList.SelectionChanged += (_, _) => CandidateChosen();
        _agents = agents;
        _score = score;
        _span = span;
        _saveScore = saveScore;
        _staves = score is not null && span is { Duration: > 0 } s
            ? CounterpointAgentApplication.StavesOf(score, s)
            : null;

        AgentList.ItemsSource = names;
        int last = _lastAgentId is Guid id ? agents.ToList().FindIndex(a => a.AgentId == id) : -1;
        AgentList.SelectedIndex = agents.Count == 0 ? -1 : Math.Max(0, last);
        AgentList.SelectionChanged += (_, _) =>
        {
            BuildStaffRows();
            FillInAgentsSeed();
        };
        // The styles can be changed in the score while the box is open: the line under the
        // staves, and Apply, are set again when the user comes back to it.
        Activated += (_, _) => { if (!_running) UpdateStavesNote(); };

        var soggetti = new List<string> { SpanMelody };
        soggetti.AddRange(melodyNames);
        SoggettiList.ItemsSource = soggetti;
        SoggettiList.SelectedIndex = Math.Max(0, soggetti.IndexOf(_lastSoggetti));

        SeedBox.Text = _lastSeedText;
        // The agent applied last, its seed unchanged since: the seed last typed stays.
        // Otherwise the agent shown gives its own.
        if (last < 0 || agents[last].Seed != _lastAgentSeed) FillInAgentsSeed();
        else if (agents[last].Seed is long held && SeedBox.Text == Text(held)) _seedFilledIn = SeedBox.Text;
        SeedBox.PreviewKeyDown += (_, e) => { if (e.Key is Key.Enter or Key.Return) e.Handled = true; };

        BuildStaffRows();
    }

    /// <summary>D583 sixth amendment: the Agent list's entry for the agent the piece holds.</summary>
    internal static string StoredInThisPiece(string agentName) => $"{agentName} (as stored in this piece)";

    /// <summary>True when the Agent list's first entry is the agent the piece was generated by.</summary>
    internal bool PiecesOwnAgentListed { get; }

    /// <summary>For tests: the Agent list's entries.</summary>
    internal IReadOnlyList<string> AgentNamesListed => ((IEnumerable<string>)AgentList.ItemsSource).ToList();

    // ── The piece's own passage and staves (D583 eighth amendment) ───────────────────────

    /// <summary>
    /// D583 eighth amendment (2026-12-25, his "yes, build that command"): the staff the piece
    /// holds for a voice of its own agent, by the voice's row (highest first). Where the agent
    /// was applied over a passage, the staff the voice was written on then. For a piece
    /// composed whole, which names no staves: the score's staves from the top down, the
    /// melody's left out, where the score has exactly one staff for each voice (and one for
    /// the melody where it sounds as it stands). Null where the piece names none that the
    /// score still has.
    /// </summary>
    private int? StoredStaff(int voiceIndex, bool melodyRow)
    {
        if (_staves is null || _score?.GenerativeTree?.Generator is not { } generator) return null;
        if (generator.StavesWritten is { Count: > 0 } written)
            return voiceIndex < written.Count && _staves.Any(s => s.Channel == written[voiceIndex])
                ? written[voiceIndex] : null;
        // Applied over a passage with no staves named: the piece names none.
        if (generator.PassageLength is > 0) return null;
        int melodyAt = _voices.Count(v => v.Above);
        if (melodyRow && _staves.Count == _voices.Count + 1)
            return _staves[voiceIndex < melodyAt ? voiceIndex : voiceIndex + 1].Channel;
        if (!melodyRow && _staves.Count == _voices.Count) return _staves[voiceIndex].Channel;
        return null;
    }

    /// <summary>
    /// D583 eighth amendment: the box set for generating the piece's passage again: the agent
    /// the piece holds chosen, its seed in the Seed box, each voice on the staff the piece
    /// holds for it. Called by the window that opens the box from "Generate this passage
    /// again". False, with nothing changed, where the piece holds no agent.
    /// </summary>
    public bool ChooseThePiecesOwnAgent()
    {
        if (!PiecesOwnAgentListed) return false;
        // The staves of the piece, not those chosen last in this run of the program.
        _lastScore = null;
        if (AgentList.SelectedIndex != 0) AgentList.SelectedIndex = 0;
        else BuildStaffRows();
        FillInAgentsSeed();
        return true;
    }

    // ── The candidates (D583 seventh amendment) ──────────────────────────────────────────

    /// <summary>
    /// D583 seventh amendment (2026-12-25, his words: "When the user applies the values to the
    /// same passage with a different seed, we need to temporarily store each tree, and then,
    /// when the user is finished generating candidates we provide a list of the generated
    /// candidates for the user to choose from"): one version generated from this box, with what
    /// it left in the score and its tree (<see cref="CounterpointAgentApplication.RecordedApplication"/>
    /// holds both), kept while the box is open.
    /// </summary>
    private sealed record Candidate(string Label, CounterpointAgentApplication.RecordedApplication Recorded,
        IReadOnlyList<string> VoiceNames);

    private readonly List<Candidate> _candidates = new();
    private bool _showingCandidates;

    /// <summary>For tests: the Candidates list's entries, the one chosen, and a choice made.</summary>
    internal IReadOnlyList<string> CandidateLabels => _candidates.Select(c => c.Label).ToList();
    internal int CandidateChosenIndex => CandidateList.SelectedIndex;
    internal bool CandidatesShown => CandidatesRow.Visibility == Visibility.Visible;
    internal void ChooseCandidate(int index) => CandidateList.SelectedIndex = index;

    /// <summary>The version just generated joins the candidates and is the one chosen: it
    /// stands in the score.</summary>
    private void AddCandidate(CounterpointAgentApplication.RecordedApplication recorded)
    {
        bool stored = PiecesOwnAgentListed && Agent is not null && ReferenceEquals(Agent, _agents[0]);
        string label = $"{_candidates.Count + 1}. Seed {Text(Seed)}, {Agent?.Name}{(stored ? ", as stored" : "")}";
        _candidates.Add(new Candidate(label, recorded, _voices.Select(v => v.Name).ToList()));
        ShowCandidates(_candidates.Count - 1);
    }

    private void ShowCandidates(int chosen)
    {
        _showingCandidates = true;
        try
        {
            CandidateList.ItemsSource = _candidates.Select(c => c.Label).ToList();
            CandidateList.SelectedIndex = chosen;
            CandidatesRow.Visibility = _candidates.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        finally { _showingCandidates = false; }
    }

    /// <summary>
    /// A candidate chosen in the list takes the place of the one standing in the score: that
    /// one is taken out (<see cref="CounterpointAgentApplication.TakeOut"/>) and the chosen
    /// one put back with its tree (<see cref="CounterpointAgentApplication.PutBack"/>). Where
    /// the score no longer stands as the candidate in it left it (he changed something since,
    /// or undid it), nothing is changed and the box says why: putting another candidate in
    /// would discard what he did (D212 fifth amendment).
    /// </summary>
    private void CandidateChosen()
    {
        if (_showingCandidates || _running) return;
        int index = CandidateList.SelectedIndex;
        if (index < 0 || index >= _candidates.Count) return;
        var chosen = _candidates[index];
        if (ReferenceEquals(chosen.Recorded, _applied)) return;
        if (_applied is not null && !CounterpointAgentApplication.TakeOut(_applied))
        {
            ShowCandidates(_candidates.FindIndex(c => ReferenceEquals(c.Recorded, _applied)));
            MessageBoxLite.Show(
                "The candidate was not changed. The score no longer stands as the candidate in it left it "
                + "(notes were changed since, or it was undone), and putting another candidate in its place "
                + "would discard that.",
                "Apply a counterpoint agent", this,
                mode: MessageBoxLiteMode.Informational);
            return;
        }
        CounterpointAgentApplication.PutBack(chosen.Recorded);
        _applied = chosen.Recorded;
        _appliedVoiceNames = chosen.VoiceNames;
        ShowState();
    }

    // The text the last agent chosen put in the Seed box, or null when none did.
    private string? _seedFilledIn;

    private static string Text(long seed) => seed.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// D583 fifth amendment (2026-12-17, his "yes, fill in the agent's saved seed there
    /// too"): the agent shown in the Agent list puts the seed it was saved with in the Seed
    /// box. An agent saved with none leaves what he typed, and takes out a seed another
    /// agent put there (the session's choice: that seed is not this agent's).
    /// </summary>
    private void FillInAgentsSeed()
    {
        int index = AgentList.SelectedIndex;
        if (index < 0 || index >= _agents.Count) return;
        if (_agents[index].Seed is long seed)
        {
            SeedBox.Text = Text(seed);
            _seedFilledIn = SeedBox.Text;
        }
        else
        {
            if (_seedFilledIn is not null && SeedBox.Text == _seedFilledIn) SeedBox.Text = "";
            _seedFilledIn = null;
        }
    }

    /// <summary>The melody assets the piece pipeline can take soggetti from, by name — the
    /// list the Studio's Cantus firmus row shows (<see cref="ContrapuntalStylesWindow.UsableMelodyNames"/>).</summary>
    private static IReadOnlyList<string> MelodyNames() => ContrapuntalStylesWindow.UsableMelodyNames();

    /// <summary>For tests: the voices listed and each list's entries and choice.</summary>
    internal IReadOnlyList<CounterpointAgentApplication.GeneratedVoice> VoicesListed => _voices;
    internal IReadOnlyList<DropList> StaffLists => _staffLists;
    internal string StavesNoteText => StavesNote.Visibility == Visibility.Visible ? StavesNote.Text : "";
    internal bool ApplyEnabled => ApplyButton.IsEnabled;

    /// <summary>
    /// D560: one row for each voice the chosen agent generates, highest first: the voice's
    /// name and a list of the score's staves, top first. Each list starts on the staff
    /// chosen last time for that voice when the score and the span are the same, else on
    /// the staves without notes in the span, from the top down (the session's choice).
    /// <para>Ruling C172 first amendment (his words 2026-12-05: "Place the Melody in its
    /// proper place and just have its drop list say that it's the fixed melody, and have it
    /// disabled with that. We may add other options to that drop list later"): where the
    /// melody standing in the span sounds as it stands
    /// (<see cref="CounterpointAgentApplication.MelodyStandsAmongTheVoices"/>), a row
    /// "Melody" stands among the voices' rows in the melody's place, under the voices
    /// generated above it and over those generated below it; its list holds one entry,
    /// <see cref="FixedMelody"/>, and is disabled.</para>
    /// </summary>
    private void BuildStaffRows()
    {
        StavesGrid.Children.Clear();
        StavesGrid.RowDefinitions.Clear();
        _staffLists.Clear();
        _staffNames.Clear();
        _melodyList = null;
        _melodyName = null;
        int index = AgentList.SelectedIndex;
        var agent = index >= 0 && index < _agents.Count ? _agents[index] : null;
        _voices = agent is not null
            ? CounterpointAgentApplication.GeneratedVoicesOf(agent)
            : Array.Empty<CounterpointAgentApplication.GeneratedVoice>();
        if (_staves is null)
        {
            UpdateStavesNote();
            return;
        }

        var defaults = CounterpointAgentApplication.DefaultStaves(_voices, _staves,
            agent is null ? null : staff => StyleRefusal(agent, new[] { staff }) is null);
        bool sameScoreAndSpan = _lastScore is not null && _lastScore.TryGetTarget(out var lastScore)
            && ReferenceEquals(lastScore, _score) && _lastSpan == _span;
        var labels = _staves.Select(s => s.Label).ToList();
        bool melodyRow = agent is not null && CounterpointAgentApplication.MelodyStandsAmongTheVoices(agent);
        int melodyAt = _voices.Count(v => v.Above);
        for (int r = 0; r < _voices.Count + (melodyRow ? 1 : 0); r++)
            StavesGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        if (melodyRow)
        {
            var melodyName = new TextBlock { Text = "Melody" };
            melodyName.SetResourceReference(StyleProperty, "LineText");
            SetCard(melodyName, "Melody", "Melody");
            Grid.SetRow(melodyName, melodyAt);
            Grid.SetColumn(melodyName, 0);
            StavesGrid.Children.Add(melodyName);
            _melodyName = melodyName;

            var melodyList = new DropList
            {
                Height = 22,
                Margin = new Thickness(0, 3, 0, 3),
                IsEnabled = false,
            };
            SetCard(melodyList, "Melody", "Melody");
            Grid.SetRow(melodyList, melodyAt);
            Grid.SetColumn(melodyList, 1);
            StavesGrid.Children.Add(melodyList);
            _melodyList = melodyList;
        }
        for (int i = 0; i < _voices.Count; i++)
        {
            var voice = _voices[i];
            // D583 eighth amendment: for the agent the piece holds, the staff the piece holds
            // for the voice comes before the staves without notes.
            int? channel = sameScoreAndSpan && _lastStaffByVoice.TryGetValue(voice.Name, out int lastChannel)
                           && _staves.Any(s => s.Channel == lastChannel)
                ? lastChannel
                : PiecesOwnAgentListed && index == 0 && StoredStaff(i, melodyRow) is int stored
                    ? stored
                    : defaults[i];

            // The melody's row stands between the voices above it and those below it.
            int row = i + (melodyRow && i >= melodyAt ? 1 : 0);
            var name = new TextBlock { Text = voice.Name };
            name.SetResourceReference(StyleProperty, "LineText");
            Grid.SetRow(name, row);
            Grid.SetColumn(name, 0);
            StavesGrid.Children.Add(name);
            _staffNames.Add(name);

            var list = new DropList
            {
                Height = 22,
                Margin = new Thickness(0, 3, 0, 3),
                ItemsSource = labels,
                SelectedIndex = channel is int c ? _staves.ToList().FindIndex(s => s.Channel == c) : -1,
            };
            SetCard(list, $"Staff for {voice.Name}", "VoiceStaff");
            list.SelectionChanged += (_, _) => UpdateStavesNote();
            Grid.SetRow(list, row);
            Grid.SetColumn(list, 1);
            StavesGrid.Children.Add(list);
            _staffLists.Add(list);
        }
        UpdateStavesNote();
    }

    /// <summary>A card whose words stand in the help page apply-counterpoint-agent-cards.md under
    /// <paramref name="key"/>, so that they can be edited on the card.</summary>
    private static void SetCard(FrameworkElement control, string title, string key)
    {
        HelpCard.SetTitle(control, title);
        HelpCard.SetSuppressionKey(control, "ApplyCounterpointAgent." + key);
        HelpCard.SetParts(control, () => new[] { HelpPageCardWords.Part("apply-counterpoint-agent-cards.md", key) });
    }

    /// <summary>D599 first amendment: why the agent cannot write on the staves over the span, their
    /// style being another than its own; null when it can.</summary>
    private string? StyleRefusal(CounterpointStyleAgentDefinition agent, IReadOnlyList<int> staves) =>
        _score is not null && _span is { Duration: > 0 } span ? AgentStyleRule.Refusal(_score, span, agent, staves) : null;

    /// <summary>The same for the staves chosen so far; with none chosen, only when no staff of
    /// the score is in the agent's style.</summary>
    private string? StyleRefusal()
    {
        int index = AgentList.SelectedIndex;
        if (index < 0 || index >= _agents.Count || _staves is not { Count: > 0 }) return null;
        var chosen = Chosen().Where(s => s is not null).Select(s => s!.Channel).Distinct().ToList();
        if (chosen.Count > 0) return StyleRefusal(_agents[index], chosen);
        var each = _staves.Select(s => StyleRefusal(_agents[index], new[] { s.Channel })).ToList();
        return each.Contains(null) ? null : StyleRefusal(_agents[index], _staves.Select(s => s.Channel).ToList());
    }

    /// <summary>The staves chosen in the lists, voice by voice; null where a list has no
    /// choice.</summary>
    private IReadOnlyList<CounterpointAgentApplication.StaffOffer?> Chosen()
        => _staffLists
            .Select(l => _staves is not null && l.SelectedIndex >= 0 && l.SelectedIndex < _staves.Count
                ? _staves[l.SelectedIndex] : null)
            .ToList();

    /// <summary>
    /// D560: the line under the lists, and whether Apply can be pressed. The score may have
    /// fewer staves than the agent generates voices (the third point D560 left open; the
    /// session's choice: nothing is written and the line says how to add a staff); a list
    /// may have no choice; two voices may share a staff; a staff may stand in another style than
    /// the agent's (D599 first amendment). A staff with notes in the span is
    /// said here and asked about at Apply.
    /// </summary>
    private void UpdateStavesNote()
    {
        string note = "";
        bool ready = _agents.Count > 0;
        if (_staves is null)
        {
            note = "The staves are listed here when a composition is open in the piano roll and both ends of "
                + "the edit span are marked.";
        }
        else if (_staves.Count < _voices.Count)
        {
            note = $"This agent generates {_voices.Count} voices and the score has {_staves.Count} "
                + $"staff{(_staves.Count == 1 ? "" : "s")}. Add a staff first: the View menu at the top of the main "
                + "window, Add Surface Channel.";
            ready = false;
        }
        else if (StyleRefusal() is { } otherStyle)
        {
            note = otherStyle;
            ready = false;
        }
        else
        {
            var chosen = Chosen();
            var twice = chosen.Where(s => s is not null).GroupBy(s => s!.Channel).FirstOrDefault(g => g.Count() > 1);
            var withNotes = chosen.Where(s => s is { HoldsNotesInSpan: true }).Distinct().ToList();
            if (chosen.Any(s => s is null))
            {
                // His report 2026-12-05: on a score whose every staff held notes in the span
                // (a file saved with voices generated into it) the lists stood blank and the
                // line did not say why.
                int free = _staves.Count(s => !s.HoldsNotesInSpan);
                note = free >= _voices.Count
                    ? "Choose a staff for every voice."
                    : (free == 0
                            ? "Every staff of the score has notes in the span, so no staff is chosen yet. "
                            : $"Only {free} of the score's {_staves.Count} staves {(free == 1 ? "is" : "are")} without notes in the span. ")
                        + "Choose a staff for every voice; Apply asks before a voice is generated over a staff's notes.";
                ready = false;
            }
            else if (twice is not null)
            {
                note = $"Two voices have the same staff, '{twice.First()!.Name}'. Give each voice a staff of its own.";
                ready = false;
            }
            else if (withNotes.Count > 0)
            {
                note = (withNotes.Count == 1
                        ? $"The staff '{withNotes[0]!.Name}' has notes in the span. "
                        : $"The staves {string.Join(", ", withNotes.Select(s => $"'{s!.Name}'"))} have notes in the span. ")
                    + "Apply asks before a voice is written over them.";
            }
        }
        StavesNote.Text = note;
        StavesNote.Visibility = note.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _ready = ready;
        ShowMelodyStaff();
        ShowState();
    }

    /// <summary>
    /// C172 first amendment: the melody row's one entry: <see cref="FixedMelody"/>, then the
    /// melody's staff by its number from the top where one staff other than those chosen
    /// for the generated voices has notes in the span; "asked at Apply" where several have
    /// (Apply asks which one is the melody); "none in the span" where none has.
    /// </summary>
    private void ShowMelodyStaff()
    {
        if (_melodyList is null || _staves is null) return;
        var candidates = CounterpointAgentApplication.MelodyStaffCandidates(
            _staves, Chosen().Where(s => s is not null).Select(s => s!.Channel));
        string entry = candidates.Count switch
        {
            1 => $"{FixedMelody}, staff {candidates[0].Position}",
            0 => $"{FixedMelody}, none in the span",
            _ => $"{FixedMelody}, asked at Apply",
        };
        if (_melodyList.SelectedItem as string == entry) return;
        _melodyList.ItemsSource = new[] { entry };
        _melodyList.SelectedIndex = 0;
    }

    /// <summary>
    /// C172: which controls can be used. While the agent works, none. Once voices have been
    /// generated from this box: the Agent list, the Seed box, Cancel and Apply; the Soggetti
    /// from list and the staff lists keep their choices and are disabled, so that another
    /// seed or agent goes over the same span with the same settings. The staff lists are
    /// usable again only while the agent chosen generates other voices than the agent
    /// applied (the session's choice: each of its voices needs a staff, and the choices made
    /// do not name them). Before anything has been generated: everything.
    /// </summary>
    private void ShowState()
    {
        bool free = !_running;
        bool stavesFree = free && (!_hasApplied || !_voices.Select(v => v.Name).SequenceEqual(_appliedVoiceNames));
        AgentList.IsEnabled = free;
        AgentLabel.Opacity = free ? 1.0 : DisabledLabelOpacity;
        SeedBox.IsEnabled = free;
        SeedLabel.Opacity = free ? 1.0 : DisabledLabelOpacity;
        SoggettiList.IsEnabled = free && !_hasApplied;
        SoggettiLabel.Opacity = SoggettiList.IsEnabled ? 1.0 : DisabledLabelOpacity;
        foreach (var list in _staffLists) list.IsEnabled = stavesFree;
        foreach (var name in _staffNames) name.Opacity = stavesFree ? 1.0 : DisabledLabelOpacity;
        // The melody's list is always disabled; its name is dimmed with the other rows' names.
        if (_melodyName is not null) _melodyName.Opacity = stavesFree ? 1.0 : DisabledLabelOpacity;
        StavesHeading.Opacity = stavesFree ? 1.0 : DisabledLabelOpacity;
        CandidateList.IsEnabled = free && _candidates.Count > 1;
        CandidatesLabel.Opacity = CandidateList.IsEnabled ? 1.0 : DisabledLabelOpacity;
        CancelButton.IsEnabled = free;
        CancelButton.ToolTip = _candidates.Count > 1
            ? "Closes this box. The candidate chosen stays in the score; the others are discarded."
            : _hasApplied
                ? "Closes this box. The voices generated stay in the score."
                : "Closes this box; nothing is generated.";
        ApplyButton.IsEnabled = free && _ready;
    }

    /// <summary>A disabled lane's label is dimmed as its list is (the DropList's own 0.5).</summary>
    private const double DisabledLabelOpacity = 0.5;

    /// <summary>
    /// C172: the staves read again from the score as it stands now, each list keeping the
    /// staff chosen in it. Called at Apply: the box does not block the main window, so
    /// notes may have been entered or taken out since the lists were filled.
    /// </summary>
    private void RefreshStaves()
    {
        if (_staves is null || _score is null || _span is not { Duration: > 0 } span) return;
        var chosen = Chosen().Select(s => s?.Channel).ToList();
        _staves = CounterpointAgentApplication.StavesOf(_score, span);
        var labels = _staves.Select(s => s.Label).ToList();
        var channels = _staves.Select(s => s.Channel).ToList();
        for (int i = 0; i < _staffLists.Count; i++)
        {
            _staffLists[i].ItemsSource = labels;
            _staffLists[i].SelectedIndex = chosen[i] is int c ? channels.IndexOf(c) : -1;
        }
        UpdateStavesNote();
    }

    /// <summary>For tests: an agent chosen in the Agent list, nothing else touched.</summary>
    internal void ChooseAgent(int agentIndex) => AgentList.SelectedIndex = agentIndex;

    internal void SetChoices(int agentIndex, string seedText, int soggettiIndex)
    {
        AgentList.SelectedIndex = agentIndex;
        SeedBox.Text = seedText;
        SoggettiList.SelectedIndex = soggettiIndex;
    }

    /// <summary>For tests: which of the box's controls can be used.</summary>
    internal bool AgentListEnabled => AgentList.IsEnabled;
    internal bool SeedBoxEnabled => SeedBox.IsEnabled;

    /// <summary>For tests: what the Seed box holds.</summary>
    internal string SeedBoxText => SeedBox.Text;
    internal bool SoggettiListEnabled => SoggettiList.IsEnabled;
    internal bool CancelEnabled => CancelButton.IsEnabled;

    /// <summary>For tests: the melody row: what its list says (null where there is no such
    /// row), whether the list can be used, and the row it stands in, counted from 0.</summary>
    internal string? MelodyRowText => _melodyList?.SelectedItem as string;
    internal bool MelodyRowEnabled => _melodyList?.IsEnabled ?? false;
    internal int MelodyRowIndex => _melodyList is null ? -1 : Grid.GetRow(_melodyList);

    /// <summary>
    /// Reads the choices; false (with nothing set) when no agent is chosen, the melody asset
    /// named is no longer in the store, the staves are not one for each voice, or he
    /// cancels the question about writing over notes in the span (D212 fifth amendment:
    /// nothing of his is taken away without asking). <paramref name="askWriteOver"/> stands
    /// in for that question in tests. C172: with <paramref name="previousTakenOut"/> (the
    /// voices generated last from this box have just been taken out, so the score stands as
    /// it did before them) a staff he has already answered Write Over for is not asked
    /// about again: its notes are the ones he answered for.
    /// </summary>
    internal bool TryAccept(
        Func<string, MelodyAsset?>? melodyByName = null,
        Func<string, SaveClearChoice>? askWriteOver = null,
        bool previousTakenOut = false)
    {
        int index = AgentList.SelectedIndex;
        if (index < 0 || index >= _agents.Count) return false;

        MelodyAsset? soggetto = null;
        string soggetti = SoggettiList.SelectedItem as string ?? SpanMelody;
        if (soggetti != SpanMelody)
        {
            soggetto = (melodyByName ?? MelodyAssetManager.Instance.Get)(soggetti);
            if (soggetto is null)
            {
                MessageBoxLite.Show(
                    $"The melody asset '{soggetti}' is no longer in the library. Choose another, "
                    + "or the span's own melody.",
                    "Apply a counterpoint agent", this,
                    mode: MessageBoxLiteMode.Informational);
                return false;
            }
        }

        IReadOnlyList<CounterpointAgentApplication.VoiceStaff>? voiceStaves = null;
        if (_staves is not null)
        {
            var chosen = Chosen();
            if (chosen.Count != _voices.Count || chosen.Any(s => s is null)
                || chosen.Select(s => s!.Channel).Distinct().Count() != chosen.Count)
                return false;
            voiceStaves = _voices.Select((v, i) => new CounterpointAgentApplication.VoiceStaff(v, chosen[i]!.Channel)).ToList();

            if (!previousTakenOut) _writeOverAgreed.Clear();
            var withNotes = chosen
                .Where(s => s!.HoldsNotesInSpan && !_writeOverAgreed.Contains(s.Channel))
                .Select(s => s!).ToList();
            if (withNotes.Count > 0)
            {
                string staves = withNotes.Count == 1
                    ? $"The staff '{withNotes[0].Name}' has"
                    : $"The staves {string.Join(", ", withNotes.Select(s => $"'{s.Name}'"))} have";
                string question = $"{staves} notes in the span. The agent's voices will be written over them: "
                    + "inside the span those notes are taken out; outside it nothing changes.";
                var answer = askWriteOver is not null
                    ? askWriteOver(question)
                    : SaveClearConfirmDialog.Show(this, question, "Apply a counterpoint agent",
                        saveLabel: "Save & Write Over", discardLabel: "Write Over",
                        saveToolTip: "Saves the composition, then writes the voices over those notes.",
                        discardToolTip: "Writes the voices over those notes without saving first.",
                        cancelToolTip: "Writes nothing; the box stays open.");
                if (answer == SaveClearChoice.Cancel) return false;
                if (answer == SaveClearChoice.SaveAndClear && (_saveScore is null || !_saveScore())) return false;
                _writeOverAgreed.UnionWith(withNotes.Select(s => s.Channel));
            }
        }

        var resolved = SeedText.Resolve(SeedBox.Text);
        Agent = _agents[index];
        Seed = resolved.IsEmpty ? NewSeed() : resolved.Seed;
        SoggettoAsset = soggetto;
        VoiceStaves = voiceStaves;

        _lastAgentId = Agent.AgentId;
        _lastAgentSeed = Agent.Seed;
        _lastSeedText = SeedBox.Text.Trim();
        _lastSoggetti = soggetti;
        if (voiceStaves is not null && _score is not null)
        {
            _lastScore = new WeakReference<Composition>(_score);
            _lastSpan = _span;
            _lastStaffByVoice = voiceStaves.ToDictionary(v => v.Voice.Name, v => v.Channel);
        }
        return true;
    }

    /// <summary>A new seed for a blank box: small enough to read aloud and type again.</summary>
    private static long NewSeed() => Random.Shared.Next(1, 1_000_000);

    private async void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        try { await PressApplyAsync(); }
        catch (Exception ex)
        {
            Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                "CounterpointAgents", $"Apply agent failed: {ex.Message}");
        }
    }

    /// <summary>
    /// C172: the Apply button's press. In order: (1) nothing is generated when the piano
    /// roll no longer shows the composition and the span the box was opened for; (2) the
    /// voices generated last from this box are taken out of the score, where it still
    /// stands as they left it (<see cref="CounterpointAgentApplication.TakeOut"/>); (3) the
    /// staves are read again and the choices read (<see cref="TryAccept"/>, which asks
    /// before a voice goes over notes); (4) the agent runs (<see cref="Run"/>), the whole
    /// box disabled meanwhile; (5) when voices were generated the box shows the state
    /// after an application; when nothing was, what step (2) took out is put back.
    /// The two functions stand in for the melody store and the write-over question in tests.
    /// </summary>
    internal async System.Threading.Tasks.Task PressApplyAsync(
        Func<string, MelodyAsset?>? melodyByName = null,
        Func<string, SaveClearChoice>? askWriteOver = null)
    {
        if (_running) return;
        if (ShownScore is not null
            && (!ReferenceEquals(ShownScore(), _score)
                || CounterpointAgentApplication.SpanOf(Zylafaun.Models.Spans.MarkedSpans.EditSpan, out _) != _span))
        {
            MessageBoxLite.Show(
                "Nothing was generated. The piano roll no longer shows the composition and the edit span this "
                + "box was opened for.\n\nClose this box and open it again from the span: right-click the span in "
                + "the piano roll's cursor lane, Apply agent, Counterpoint agent.",
                "Apply a counterpoint agent", this,
                mode: MessageBoxLiteMode.Informational);
            return;
        }

        var previous = _applied;
        bool takenOut = previous is not null && CounterpointAgentApplication.TakeOut(previous);
        RefreshStaves();
        if (!TryAccept(melodyByName, askWriteOver, previousTakenOut: takenOut))
        {
            if (takenOut) CounterpointAgentApplication.PutBack(previous!);
            return;
        }
        if (Run is null)
        {
            TrySetDialogResult(true);
            Close();
            return;
        }

        _running = true;
        ShowState();
        CounterpointAgentApplication.Outcome? outcome = null;
        try
        {
            outcome = await Run(this);
        }
        finally
        {
            _running = false;
            if (outcome is { Success: true })
            {
                _hasApplied = true;
                _applied = outcome.Recorded;
                _appliedVoiceNames = _voices.Select(v => v.Name).ToList();
                // D583 seventh amendment: the version joins the candidates. Where the version
                // before it could not be taken out (the score was changed since), the earlier
                // candidates belong to a score that no longer stands, and are let go.
                if (previous is not null && !takenOut) _candidates.Clear();
                if (outcome.Recorded is { } recorded) AddCandidate(recorded);
                else
                {
                    // An application that was not recorded cannot be put back: no candidates.
                    _candidates.Clear();
                    ShowCandidates(-1);
                }
                if (outcome.BlockOpeningAnswers is { Count: > 0 } answers) BlockOpeningAnswers = answers;
            }
            else if (takenOut)
            {
                CounterpointAgentApplication.PutBack(previous!);
            }
            ShowState();
        }
    }

    /// <summary>The corner tick and the context menu's Accept press Apply (C172: they closed
    /// the box with nothing read before).</summary>
    protected override async void Accept()
    {
        if (!IsVisible || !ApplyButton.IsEnabled) return;
        try { await PressApplyAsync(); }
        catch (Exception ex)
        {
            Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                "CounterpointAgents", $"Apply agent failed: {ex.Message}");
        }
    }

    /// <summary>The box is not closed while the agent works from it.</summary>
    protected override void Cancel()
    {
        if (_running) return;
        base.Cancel();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => Cancel();
}
