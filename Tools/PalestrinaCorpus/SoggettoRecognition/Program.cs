using System.Globalization;
using System.Text;
using PalestrinaAnalysis;

// ─────────────────────────────────────────────────────────────────────────────
// SOGGETTO RECOGNITION — his commission 2026-09-07 ("Run the analysis. And find
// out what's real"), from the C92 design discussion. His phenomenology of the
// saliently framed soggetto: first hearing installs it; at the second, "we
// don't recognize it until a little more into it" — the "Ah, this is that"
// moment; by the third "you know it... it seems inevitable"; and "the third
// time closes it" is, his words, a commonplace in music. This probe measures
// whether the corpus's own information structure carries that trajectory.
//
// RECOGNITION POINT of an entry: listening causally, the smallest number of
// melodic intervals from the entry's start at which the fragment heard so far
// matches, anywhere in the piece heard before this entry began, ONLY prior
// statements of its own point of imitation — the moment the fragment stops
// being generic and can only be "that". Reported in notes (intervals + 1).
//
// INEVITABILITY: once recognized, the share of the entry's remaining measured
// intervals over which memory keeps agreeing — "you know its shape."
//
// Substrate, all from the established batteries (knobs, fixed before the run):
//   - Phrases at the semiminim rest threshold (the corpus analyzer's chosen
//     GAP). An entry = a phrase start of >= 5 notes (the imitation battery).
//   - Interval match tolerance = the imitation battery's modal-answer rule:
//     equal direction, sizes within one semitone.
//   - Points of imitation = the battery's clustering (first 4 intervals under
//     the tolerance, 8-breve window). Occurrence number = 1 + the count of
//     same-cluster entries that BEGAN strictly earlier.
//   - Prefixes measured to 12 intervals (13 notes). Rhythm is not matched
//     (stated in the limits).
// Measure only; deterministic; no random draw.
// ─────────────────────────────────────────────────────────────────────────────

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

string root;
try { root = CorpusPaths.ResolveCorpusRoot(args); }
catch (DirectoryNotFoundException ex) { Console.Error.WriteLine(ex.Message); return 1; }
Directory.CreateDirectory(CorpusPaths.ResultsDir);

const int PrefixCap = 12;                 // intervals measured per entry (13 notes)

var movs = CorpusLoader.LoadAll(root);
Console.WriteLine($"corpus: {movs.Count} movements");

var all = new List<RichEntry>();
var clusterSizes = new List<int>();
var tissueClasses = new Dictionary<string, long>();

foreach (var mov in movs)
{
    foreach (var v in mov.Voices) v.BuildPhrases(NoteValue.Semiminim);

    // Per-voice interval streams: delta, the arriving note's onset, and the
    // phrase id (an interval never spans a phrase-ending rest).
    var streams = new List<Ivl[]>();
    var phraseRange = new Dictionary<(int Voice, int Phrase), (int First, int Last)>();
    for (int vi = 0; vi < mov.Voices.Count; vi++)
    {
        var v = mov.Voices[vi];
        var list = new List<Ivl>();
        for (int pi = 0; pi < v.Phrases.Count; pi++)
        {
            var ph = v.Phrases[pi];
            int first = list.Count;
            for (int i = ph.StartIndex + 1; i <= ph.EndIndex; i++)
                list.Add(new Ivl(v.Notes[i].Pitch - v.Notes[i - 1].Pitch, v.Notes[i].OnTick, pi));
            if (list.Count > first) phraseRange[(vi, pi)] = (first, list.Count - 1);
        }
        streams.Add(list.ToArray());
        foreach (var iv in list)
        {
            string c = OpenClass(iv.Delta);
            tissueClasses[c] = tissueClasses.GetValueOrDefault(c) + 1;
        }
    }

    // Entries, rich and battery-shaped in step, then the battery's clustering.
    var rich = new List<RichEntry>();
    var imit = new List<ImitationEntry>();
    for (int vi = 0; vi < mov.Voices.Count; vi++)
    {
        var v = mov.Voices[vi];
        for (int pi = 0; pi < v.Phrases.Count; pi++)
        {
            var ph = v.Phrases[pi];
            if (ph.NoteCount < 5) continue;
            var notes = v.Notes.GetRange(ph.StartIndex, ph.NoteCount);
            var (first, last) = phraseRange[(vi, pi)];
            rich.Add(new RichEntry
            {
                VoiceIdx = vi, Tick = notes[0].OnTick,
                FirstIvl = first, LastIvl = last,
                PrefixLen = Math.Min(PrefixCap, last - first + 1),
                OpeningDelta = notes[1].Pitch - notes[0].Pitch,
                File = mov.RelPath, VoiceName = v.Name,
                Measure = mov.Locate(notes[0].OnTick).Measure,
            });
            imit.Add(new ImitationEntry
            {
                File = mov.RelPath, Voice = v.Name, Rank = v.Rank,
                Tick = notes[0].OnTick, Pitch = notes[0].Pitch,
                Head = Enumerable.Range(1, Math.Min(6, notes.Count - 1))
                    .Select(i => notes[i].Pitch - notes[i - 1].Pitch).ToArray(),
                HeadDurs = notes.Take(4).Select(n => n.Dur / 192.0).ToArray(),
            });
        }
    }
    var order = Enumerable.Range(0, rich.Count).OrderBy(i => rich[i].Tick).ToArray();
    rich = order.Select(i => rich[i]).ToList();
    imit = order.Select(i => imit[i]).ToList();
    ImitationAnalyzer.Cluster(imit);
    for (int i = 0; i < rich.Count; i++) rich[i].Cluster = imit[i].Cluster;

    foreach (var group in rich.GroupBy(e => e.Cluster))
    {
        var members = group.OrderBy(e => e.Tick).ToList();
        if (members.Count >= 2) clusterSizes.Add(members.Count);
        var founder = members[0];
        foreach (var e in members)
        {
            e.ClusterSize = members.Count;
            var priors = members.Where(p => p.Tick < e.Tick).ToList();
            e.Occurrence = priors.Count + 1;
            if (priors.Count == 0) { e.Result = Outcome.Installation; continue; }
            MeasureEntry(e, priors, streams[e.VoiceIdx], streams);

            // Control 2: positional conformity with the FOUNDER alone —
            // head-aligned, element-wise under the same tolerance. Free of
            // both the growing-memory and the growing-containment effects.
            var es = streams[e.VoiceIdx]; var fs = streams[founder.VoiceIdx];
            int cap = Math.Min(e.PrefixLen, founder.PrefixLen), d = 0;
            while (d < cap && Tol(es[e.FirstIvl + d].Delta, fs[founder.FirstIvl + d].Delta)) d++;
            e.FounderDepth = d; e.FounderCap = cap;
        }
        all.AddRange(members);
    }
}

// ── the measurement of one entry against the piece heard so far ─────────────
void MeasureEntry(RichEntry e, List<RichEntry> priors, Ivl[] own, List<Ivl[]> streams)
{
    long T = e.Tick;
    // Candidate match positions: (voice, start index), grown one interval at a
    // time. A position survives extension when the next interval exists, sits
    // in the same phrase, arrived before the entry began, and matches under
    // the battery tolerance.
    var matches = new List<(int V, int J)>();
    for (int v = 0; v < streams.Count; v++)
    {
        var s = streams[v];
        for (int j = 0; j < s.Length; j++)
            if (s[j].ArriveTick < T && Tol(s[j].Delta, own[e.FirstIvl].Delta))
                matches.Add((v, j));
    }

    for (int n = 1; n <= e.PrefixLen; n++)
    {
        if (n > 1)
        {
            int want = own[e.FirstIvl + n - 1].Delta;
            matches = matches.Where(m =>
            {
                var s = streams[m.V];
                int idx = m.J + n - 1;
                return idx < s.Length
                    && s[idx].Phrase == s[m.J].Phrase
                    && s[idx].ArriveTick < T
                    && Tol(s[idx].Delta, want);
            }).ToList();
        }
        if (matches.Count == 0) { e.Result = Outcome.DivergesFirst; e.RecogNotes = n + 1; return; }

        bool allInPriors = matches.All(m =>
            priors.Any(p => p.VoiceIdx == m.V && m.J >= p.FirstIvl && m.J + n - 1 <= p.LastIvl));
        if (allInPriors)
        {
            e.Result = Outcome.Recognized;
            e.RecogNotes = n + 1;

            // Inevitability: how far memory keeps agreeing past recognition.
            int remaining = e.PrefixLen - n, depth = 0;
            var m2 = matches;
            for (int k = n; k < e.PrefixLen && m2.Count > 0; k++)
            {
                int want = own[e.FirstIvl + k].Delta;
                m2 = m2.Where(m =>
                {
                    var s = streams[m.V];
                    int idx = m.J + k;
                    return idx < s.Length && s[idx].Phrase == s[m.J].Phrase
                        && s[idx].ArriveTick < T && Tol(s[idx].Delta, want);
                }).ToList();
                if (m2.Count == 0) break;
                depth++;
            }
            if (remaining > 0) e.Inevitability = depth / (double)remaining;
            e.HasInevitability = remaining > 0;
            return;
        }
    }
    e.Result = Outcome.NeverDistinctive;
}

static bool Tol(int a, int b)
    => Math.Sign(a) == Math.Sign(b) && Math.Abs(Math.Abs(a) - Math.Abs(b)) <= 1;

// Interval classes for the opening-interval salience section. Sizes in
// semitones; "step" = 1-2, "third" = 3-4, "fourth" = 5, "tritone" = 6,
// "fifth" = 7, "sixth" = 8-9, "larger" = 10 and beyond.
static string OpenClass(int d)
{
    int a = Math.Abs(d);
    if (a == 0) return "repeated note";
    string size = a <= 2 ? "step" : a <= 4 ? "third" : a == 5 ? "fourth"
                : a == 6 ? "tritone" : a == 7 ? "fifth" : a <= 9 ? "sixth" : "larger";
    return $"{size} {(d > 0 ? "up" : "down")}";
}

// ── the report ──────────────────────────────────────────────────────────────
var md = new StringBuilder();
void L(string s = "") { Console.WriteLine(s); md.AppendLine(s); }

int measured = all.Count(e => e.Result != Outcome.Installation);
L("# Palestrina corpus — soggetto recognition points (the third-time commonplace, measured)");
L();
L($"Generated by `Tools\\PalestrinaCorpus\\SoggettoRecognition` over {movs.Count} movements, " +
  $"{DateTime.Now:yyyy-MM-dd}. His commission 2026-09-07 from the C92 design discussion: his " +
  "account of hearing a saliently framed soggetto — installed at the first hearing, recognized " +
  "mid-course at the second (\"Ah, this is that\"), known and seemingly inevitable by the third " +
  "— with \"the third time closes it\" named a commonplace. This probe measures whether the " +
  "corpus's information structure carries that trajectory. Measure only.");
L();
L("## 0. Definitions and knobs (fixed before the run)");
L();
L("- **Entry**: a phrase start of >= 5 notes, phrases cut at the semiminim rest threshold " +
  "(both from the standing batteries). **Point of imitation**: the imitation battery's " +
  "clustering — first 4 intervals agreeing in direction and within one semitone (the " +
  "modal-answer tolerance), entries within an 8-breve window.");
L("- **Occurrence number**: 1 + the count of same-cluster entries that began strictly " +
  "earlier. Simultaneous entries each count the other not at all.");
L("- **Recognition point**: the smallest prefix (in intervals, reported as notes = " +
  "intervals + 1) whose matches in everything heard before the entry began lie ONLY " +
  "inside prior same-cluster entries' phrases. Matching uses the same tolerance; an " +
  "interval never spans a phrase-ending rest; a memory note counts once it has begun.");
L("- **Diverged as new**: the prefix stopped matching anything heard — the entry is a " +
  "varied continuation, new material grown from known material; the note at which that " +
  "happened is reported in the recognition-point columns for these entries.");
L("- **Never distinctive**: to the 12-interval cap the prefix still matched material " +
  "outside its own point of imitation — generic tissue throughout.");
L("- **Inevitability**: after recognition, the share of the entry's remaining measured " +
  "intervals over which memory keeps agreeing.");
L("- Rhythm is not matched; prefixes are capped at 12 intervals (13 notes).");
L();

L("## 1. Census");
L();
L($"- Entries: {all.Count:N0}; first statements (installation): " +
  $"{all.Count(e => e.Result == Outcome.Installation):N0}; measured later occurrences: {measured:N0}.");
L($"- Points of imitation with >= 2 entries: {clusterSizes.Count:N0}; sizes: " +
  string.Join(", ", clusterSizes.GroupBy(s => Math.Min(s, 8)).OrderBy(g => g.Key)
      .Select(g => $"{(g.Key < 8 ? g.Key.ToString() : "8+")} voices/entries x {g.Count():N0}")) + ".");
L();

L("## 2. Recognition by occurrence number — the commonplace test");
L();
L("| occurrence | entries | recognized | median recog. note | mean recog. note | diverged as new | never distinctive | mean inevitability |");
L("|---|---|---|---|---|---|---|---|");
foreach (var g in all.Where(e => e.Result != Outcome.Installation)
         .GroupBy(e => Math.Min(e.Occurrence, 6)).OrderBy(g => g.Key))
{
    var recog = g.Where(e => e.Result == Outcome.Recognized).ToList();
    var recogNotes = recog.Select(e => (double)e.RecogNotes).ToList();
    var inev = recog.Where(e => e.HasInevitability).ToList();
    L($"| {(g.Key < 6 ? g.Key.ToString() : "6+")} | {g.Count():N0} " +
      $"| {100.0 * recog.Count / g.Count():0.0}% " +
      $"| {(recogNotes.Count > 0 ? Median(recogNotes).ToString("0.0") : "—")} " +
      $"| {(recogNotes.Count > 0 ? recogNotes.Average().ToString("0.00") : "—")} " +
      $"| {100.0 * g.Count(e => e.Result == Outcome.DivergesFirst) / g.Count():0.0}% " +
      $"| {100.0 * g.Count(e => e.Result == Outcome.NeverDistinctive) / g.Count():0.0}% " +
      $"| {(inev.Count > 0 ? (100.0 * inev.Average(e => e.Inevitability)).ToString("0.0") + "%" : "—")} |");
}
L();
L("Reading rule: the commonplace predicts the recognition note FALLING from occurrence 2 " +
  "to 3 and flooring there, and inevitability RISING to a ceiling by 3. Whatever the " +
  "table says against that prediction is what is real.");
L();

// ── §2 controls (his request 2026-09-07: "I want to believe that, so I guess
//    I need sources") — the three ways the table above could lie, each with
//    its control ────────────────────────────────────────────────────────────
L("### Control 1 — composition bias: the same table inside clusters of ONE size");
L();
L("Occurrence 4 exists only in clusters of >= 4 entries, so the pooled table mixes " +
  "cluster sizes: if larger points of imitation are simply tighter, the climb could be " +
  "theirs, not the occurrences'. Here the trajectory within fixed-size clusters — any " +
  "climb here is a real per-family trajectory.");
L();
foreach (int size in new[] { 4, 6 })
{
    L($"Clusters of exactly {size} entries:");
    L();
    L("| occurrence | entries | recognized | diverged as new | mean inevitability |");
    L("|---|---|---|---|---|");
    foreach (var g in all.Where(e => e.ClusterSize == size && e.Result != Outcome.Installation)
             .GroupBy(e => e.Occurrence).OrderBy(g => g.Key))
    {
        var recog = g.Where(e => e.Result == Outcome.Recognized).ToList();
        var inev = recog.Where(e => e.HasInevitability).ToList();
        L($"| {g.Key} | {g.Count():N0} | {100.0 * recog.Count / g.Count():0.0}% " +
          $"| {100.0 * g.Count(e => e.Result == Outcome.DivergesFirst) / g.Count():0.0}% " +
          $"| {(inev.Count > 0 ? (100.0 * inev.Average(e => e.Inevitability)).ToString("0.0") + "%" : "—")} |");
    }
    L();
}

L("### Control 2 — mechanical ease: conformity with the FOUNDER alone");
L();
L("Recognition's containment test gets easier as prior statements multiply, and matching " +
  "anything gets easier as memory grows — both could fake a climb. This control uses " +
  "neither: each entry is laid head-to-head against its cluster's FIRST statement only, " +
  "element by element under the same tolerance, and the depth of agreement is counted. " +
  "No memory, no containment — only the two statements. If conformity still climbs from " +
  "occurrence 2 to 3 and floors, the stabilization is real.");
L();
L("| occurrence | entries | mean depth (intervals) | median depth | agrees >= 4 | agrees >= 8 |");
L("|---|---|---|---|---|---|");
foreach (var g in all.Where(e => e.FounderDepth >= 0)
         .GroupBy(e => Math.Min(e.Occurrence, 6)).OrderBy(g => g.Key))
{
    var cap4 = g.Where(e => e.FounderCap >= 4).ToList();
    var cap8 = g.Where(e => e.FounderCap >= 8).ToList();
    L($"| {(g.Key < 6 ? g.Key.ToString() : "6+")} | {g.Count():N0} " +
      $"| {g.Average(e => (double)e.FounderDepth):0.00} " +
      $"| {Median(g.Select(e => (double)e.FounderDepth).ToList()):0.0} " +
      $"| {(cap4.Count > 0 ? (100.0 * cap4.Count(e => e.FounderDepth >= 4) / cap4.Count).ToString("0.0") + "%" : "—")} " +
      $"| {(cap8.Count > 0 ? (100.0 * cap8.Count(e => e.FounderDepth >= 8) / cap8.Count).ToString("0.0") + "%" : "—")} |");
}
L();

L("## 3. Exhibits — the passages themselves");
L();
L("Chosen by fixed rule, not by hand: the first eight points of imitation (by file path, " +
  "then position) with >= 4 entries whose SECOND entry diverged as new and whose THIRD " +
  "was recognized by note 5 — the pooled table's central claim, in the flesh. Measure " +
  "numbers are the corpus source's own bars. Open the file and read the entries.");
L();
int shown = 0;
foreach (var cl in all.GroupBy(e => (e.File, e.Cluster))
         .OrderBy(g => g.Key.File, StringComparer.Ordinal).ThenBy(g => g.Min(e => e.Tick)))
{
    var mem = cl.OrderBy(e => e.Tick).ToList();
    if (mem.Count < 4) continue;
    var k2 = mem.FirstOrDefault(e => e.Occurrence == 2);
    var k3 = mem.FirstOrDefault(e => e.Occurrence == 3);
    if (k2?.Result != Outcome.DivergesFirst) continue;
    if (k3?.Result != Outcome.Recognized || k3.RecogNotes > 5) continue;
    L($"- `{cl.Key.File}`: " + string.Join("; ", mem.Take(5).Select(e =>
        $"entry {e.Occurrence} m. {e.Measure} {e.VoiceName} — " + e.Result switch
        {
            Outcome.Installation => "states it",
            Outcome.Recognized => $"recognized at note {e.RecogNotes}",
            Outcome.DivergesFirst => $"tracks it, then diverges as new at note {e.RecogNotes}",
            _ => "never distinctive",
        })) + (mem.Count > 5 ? $"; and {mem.Count - 5} more entries" : "") + ".");
    if (++shown >= 8) break;
}
L();

// ── §4: the opening interval (his note 2026-09-07: "an upward leap of a
//        fifth has great salience in most cultures") ───────────────────────
L("## 4. The opening interval — intervallic salience");
L();
L("His note, same day: \"an upward leap of a fifth has great salience in most cultures.\" " +
  "Two tests. First, CHOICE: how entry heads open against how the tissue moves — a class " +
  "over-represented at heads is one the style reaches for to open a statement. Second, " +
  "EFFECT: recognition outcomes by the measured entry's opening interval.");
L();
string[] classOrder =
{
    "fifth up", "fourth up", "sixth up", "larger up", "third up", "step up",
    "repeated note",
    "step down", "third down", "fourth down", "fifth down", "sixth down",
    "larger down", "tritone up", "tritone down",
};
L("| opening | share of entry heads | share of all tissue intervals | head/tissue |");
L("|---|---|---|---|");
long tissueTotal = Math.Max(1, tissueClasses.Values.Sum());
var headClasses = all.GroupBy(e => OpenClass(e.OpeningDelta))
    .ToDictionary(g => g.Key, g => (long)g.Count());
long headTotal = Math.Max(1, headClasses.Values.Sum());
foreach (var c in classOrder)
{
    long h = headClasses.GetValueOrDefault(c), t = tissueClasses.GetValueOrDefault(c);
    if (h == 0 && t == 0) continue;
    double hs = 100.0 * h / headTotal, ts = 100.0 * t / tissueTotal;
    L($"| {c} | {hs:0.0}% | {ts:0.0}% | {(ts > 0 ? (hs / ts).ToString("0.00") : "—")} |");
}
L();
L("| opening | measured entries | recognized | median recog. note | diverged as new | mean inevitability |");
L("|---|---|---|---|---|---|");
foreach (var c in classOrder)
{
    var set = all.Where(e => e.Result != Outcome.Installation && OpenClass(e.OpeningDelta) == c).ToList();
    if (set.Count == 0) continue;
    var recog = set.Where(e => e.Result == Outcome.Recognized).ToList();
    var inev = recog.Where(e => e.HasInevitability).ToList();
    L($"| {c} | {set.Count:N0} | {100.0 * recog.Count / set.Count:0.0}% " +
      $"| {(recog.Count > 0 ? Median(recog.Select(e => (double)e.RecogNotes).ToList()).ToString("0.0") : "—")} " +
      $"| {100.0 * set.Count(e => e.Result == Outcome.DivergesFirst) / set.Count:0.0}% " +
      $"| {(inev.Count > 0 ? (100.0 * inev.Average(e => e.Inevitability)).ToString("0.0") + "%" : "—")} |");
}
L();

L("## 5. Honest limits");
L();
L("- Occurrences are successive entries within one point of imitation (the battery's " +
  "8-breve window); a distant return of the same soggetto founds a NEW cluster and is " +
  "not chained to the first — his across-the-piece re-hearing is wider than this probe.");
L("- Rhythm is not matched, so identity here is interval shape alone; a rhythm-inclusive " +
  "match would make prefixes more distinctive and recognition read earlier against " +
  "generic tissue, later against rhythmically varied answers.");
L("- The formal memory is exact and unlimited; a listener's is neither. The probe " +
  "measures what the music's structure AFFORDS a listener, not what a listener does.");
L("- Salience (register, textural exposure) is not yet weighted; every entry counts " +
  "equally. The round-two detector adds the framing.");
L();

File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "SOGGETTO_RECOGNITION.md"), md.ToString());
Console.WriteLine("wrote SOGGETTO_RECOGNITION.md");
CorpusPaths.PrintReportReminder();
return 0;

static double Median(List<double> xs)
{
    var l = xs.OrderBy(x => x).ToList();
    return l.Count == 0 ? double.NaN
         : l.Count % 2 == 1 ? l[l.Count / 2] : (l[l.Count / 2 - 1] + l[l.Count / 2]) / 2.0;
}

readonly record struct Ivl(int Delta, long ArriveTick, int Phrase);

enum Outcome { Installation, Recognized, DivergesFirst, NeverDistinctive }

sealed class RichEntry
{
    public int VoiceIdx; public long Tick;
    public int FirstIvl, LastIvl, PrefixLen;
    public int Cluster; public int Occurrence;
    public int OpeningDelta;
    public Outcome Result = Outcome.Installation;
    public int RecogNotes;
    public double Inevitability; public bool HasInevitability;
    public string File = ""; public string VoiceName = ""; public int Measure;
    public int ClusterSize;
    public int FounderDepth = -1; public int FounderCap;
}
