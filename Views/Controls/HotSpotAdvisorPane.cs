using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Views.Controls
{
    /// <summary>What the user chose at a hot-spot stop (RULINGS C118, the Notation
    /// window's step 1, 2026-11-06).</summary>
    public enum HotSpotChoice
    {
        /// <summary>End the Audit; the incomplete piece stays where it is.</summary>
        Stop = 0,
        /// <summary>Take the suggested change to the given line and continue the
        /// same seed from the bar before the changed note, the music before that
        /// kept (C123).</summary>
        AcceptSuggestion = 1,
        /// <summary>Compose the next seed.</summary>
        NewSeed = 2,
        /// <summary>The stop could not be shown in the Notation tab; the Studio
        /// falls back to its dialog.</summary>
        NotShown = 3,
        /// <summary>Ruling C124: the stretch written since the last change is
        /// approved — the music so far is fixed and the search goes on from
        /// where it stopped.</summary>
        Approve = 4,
        /// <summary>Ruling C124: continue with the changes the user made by hand
        /// to the cantus staff in the score (read back from the composition);
        /// the next stretch is written from the bar before the first changed
        /// note.</summary>
        ContinueWithEdits = 5,
    }

    /// <summary>
    /// One hot-spot stop: the Counterpoint Agent Studio's Audit has dead-ended, its
    /// incomplete piece is in the piano roll, and the Notation tab shows where the
    /// search was stuck, with this advisor pane beside the score. The Studio awaits
    /// <see cref="Choice"/>; the pane's buttons complete it.
    /// </summary>
    public sealed class HotSpotStop
    {
        public HotSpotStop(Composition composition, HotSpotAccount? account,
            CantusToneSuggestion? suggestion, long seed, long nextSeed, string agentName)
        {
            Composition = composition;
            Account = account;
            Suggestion = suggestion;
            Seed = seed;
            NextSeed = nextSeed;
            AgentName = agentName;
        }

        /// <summary>The incomplete piece as loaded into the piano roll.</summary>
        public Composition Composition { get; }

        /// <summary>The engine's voice names ("Free voice 1 (above)", "Cantus") to the
        /// names of the staves they stand on in the score ("Alto"), so the pane names
        /// what the user sees (his report 2026-11-06: the staves read Soprano, Alto,
        /// Tenor, Bass). Set by the Studio; empty leaves the engine's names.</summary>
        public IReadOnlyDictionary<string, string> StaffNames { get; init; } =
            new Dictionary<string, string>();

        /// <summary>The staff name for an engine voice name, or the name itself.</summary>
        public string Staff(string engineName)
            => StaffNames.TryGetValue(engineName, out var staff) ? staff : engineName;
        public HotSpotAccount? Account { get; }
        public CantusToneSuggestion? Suggestion { get; }
        public long Seed { get; }
        public long NextSeed { get; }
        public string AgentName { get; }

        /// <summary>Ruling C124: non-null = this is not a dead end but a STRETCH
        /// written for approval — the free voices end at this chronon (the start
        /// of the first bar not written). The band marks the last written bar.</summary>
        public long? PreviewUntilChronons { get; init; }

        /// <summary>C124: the start of the bar the last change was made in (the
        /// bars from here to the stop are the ones to judge); null when unknown.</summary>
        public long? ChangedNoteStart { get; init; }

        /// <summary>True for a stretch awaiting approval, false for a dead end.</summary>
        public bool IsPreview => PreviewUntilChronons is not null;

        /// <summary>C124 fourth amendment: the notes he set by hand, each judged by the
        /// style's rules in the piece as it now stands; null or empty when none.</summary>
        public IReadOnlyList<UserNoteVerdict>? UserNoteVerdicts { get; init; }

        /// <summary>C124 fourth amendment: the style the verdicts judge by, as the Studio
        /// names it ("Late Renaissance polyphony 1580").</summary>
        public string StyleName { get; init; } = "the style";

        /// <summary>Where the band stands: the stuck column's start, or the last
        /// written bar's start for a stretch. Null when nothing can be marked.</summary>
        public long? BandStartChronons => Account?.StartChronons
            ?? (PreviewUntilChronons is long u ? Math.Max(0, u - (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE) : null);

        /// <summary>The band's length in chronons: the stuck note's value, or one bar.</summary>
        public long BandLengthChronons => Account?.LengthChronons ?? (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        private readonly TaskCompletionSource<HotSpotChoice> _choice =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Completed once, by the pane or by whatever closes the stop.</summary>
        public Task<HotSpotChoice> Choice => _choice.Task;

        /// <summary>True once a choice has been made.</summary>
        public bool IsDecided => _choice.Task.IsCompleted;

        /// <summary>Makes the choice; later calls change nothing.</summary>
        public void Decide(HotSpotChoice choice) => _choice.TrySetResult(choice);
    }

    /// <summary>
    /// The advisor pane (HOT_SPOT_ADVISOR_PLAN.md §4.3, step 1): beside the score
    /// in the Notation tab, it says in plain words where the search was stuck,
    /// what refused the notes there and against whose note, whether the user's
    /// given line is among the obstacles, and — when the engine has one — the
    /// change to the given line it suggests, which is made only at the user's
    /// word. Its buttons answer the Studio's waiting Audit.
    /// </summary>
    public sealed class HotSpotAdvisorPane : UserControl
    {
        private static readonly Brush Ground = new SolidColorBrush(Color.FromRgb(0x2D, 0x2D, 0x30));
        private static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(0xE6, 0xE6, 0xE6));
        private static readonly Brush Dim = new SolidColorBrush(Color.FromRgb(0xB4, 0xB4, 0xB4));
        private static readonly Brush Amber = new SolidColorBrush(Color.FromRgb(0xFF, 0xB0, 0x30));
        private static readonly Brush Rule = new SolidColorBrush(Color.FromRgb(0x3E, 0x3E, 0x42));

        public HotSpotAdvisorPane(HotSpotStop stop)
        {
            Width = 330;
            Background = Ground;
            BorderBrush = Rule;
            BorderThickness = new Thickness(1, 0, 0, 0);

            var panel = new StackPanel { Margin = new Thickness(12, 10, 12, 12) };
            Content = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = panel,
            };

            long whole = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            if (stop.PreviewUntilChronons is long until)
            {
                // Ruling C124: a stretch written after a change, stopped for his
                // approval before the search goes on.
                long lastBar = Math.Max(1, until / whole);
                long firstBar = stop.ChangedNoteStart is long cs ? Math.Max(1, cs / whole) : lastBar;
                panel.Children.Add(Text($"Written to the end of bar {lastBar}", 15, Amber, FontWeights.SemiBold, bottom: 6));
                panel.Children.Add(Text($"{stop.AgentName}, seed {stop.Seed}. The band in the score marks the last bar written.",
                    12, Dim, bottom: 10));
                panel.Children.Add(Text(
                    (firstBar < lastBar
                        ? $"Bars {firstBar} to {lastBar} were written after your change; the music before them is as it was. "
                        : $"Bar {lastBar} was written after your change; the music before it is as it was. ")
                    + "Listen to them and decide.", 13, Ink, bottom: 10));
                AddVerdicts(panel, stop);
                panel.Children.Add(Text(
                    "Approve: the music written so far stays as it is, and the search goes on from the next bar "
                    + "to the end of the piece or to the next place it gets stuck.", 13, Ink, bottom: 8));
                panel.Children.Add(ChoiceButton("Approve and continue", stop, HotSpotChoice.Approve));
                panel.Children.Add(Text(
                    "Or change notes yourself, here or in the piano roll: drag a note up or down; double-click a rest "
                    + "to make it a note, then drag it. A note you set stays as you set it; only you can change it again. "
                    + "Then press (Approve reads your changes too):",
                    13, Ink, top: 6, bottom: 6));
                panel.Children.Add(ChoiceButton("Continue with my change", stop, HotSpotChoice.ContinueWithEdits));
                panel.Children.Add(ChoiceButton($"Try a new seed ({stop.NextSeed})", stop, HotSpotChoice.NewSeed));
                panel.Children.Add(ChoiceButton("Stop here (what is written stays)", stop, HotSpotChoice.Stop));
                panel.Children.Add(Text("The unfinished piece can be looked at and played, but not saved. "
                    + "Closing this window does not end the wait: open the Notation again to come back here.",
                    12, Dim, top: 6));
                return;
            }

            panel.Children.Add(Text("The search is stuck", 15, Amber, FontWeights.SemiBold, bottom: 6));
            panel.Children.Add(Text($"{stop.AgentName}, seed {stop.Seed}. The band in the score marks the place.",
                12, Dim, bottom: 10));

            // C124 fourth amendment: the notes he changed before this stop, judged.
            AddVerdicts(panel, stop);

            if (stop.Account is { } a)
            {
                panel.Children.Add(Text(
                    $"{stop.Staff(a.VoiceName)} could find no note at bar {a.Bar}, beat {a.Beat:0.##} ({a.ValueName}), "
                    + $"phrase {a.Phrase + 1}. The search came back to that place {a.EmptyArrivals} times "
                    + "and found nothing it could write there.", 13, Ink, bottom: 10));

                var shown = a.Refusals.Where(r => r.Reason != "mode-ban").Take(8).ToList();
                if (shown.Count > 0)
                {
                    panel.Children.Add(Text("What refused the notes there:", 13, Ink, FontWeights.SemiBold, bottom: 4));
                    foreach (var r in shown)
                    {
                        string against = r.PartnerName is null ? ""
                            : r.PartnerFixed ? $", against {stop.Staff(r.PartnerName)} (your given line)"
                            : $", against {stop.Staff(r.PartnerName)}";
                        string pitches = string.Join(" ", r.Pitches.Take(8).Select(HotSpotAccount.PitchName))
                            + (r.Pitches.Count > 8 ? " …" : "");
                        panel.Children.Add(Text(
                            $"• {HotSpotAccount.PlainReason(r.Reason)}{against}. Refused {r.Count} times: {pitches}.",
                            12.5, Ink, bottom: 4, left: 4));
                    }
                }
                panel.Children.Add(Text(a.InvolvesFixedVoice
                        ? "Your given line is among the obstacles."
                        : "Your given line is not among the obstacles: they are the engine's own voices and rules.",
                    13, Ink, FontWeights.SemiBold, top: 6, bottom: 12));
            }
            else
            {
                panel.Children.Add(Text("The search recorded no single place where it was stuck.", 13, Ink, bottom: 12));
            }

            if (stop.Suggestion is { } s)
            {
                long bar = s.StartChronons / (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE + 1;
                var box = new Border
                {
                    BorderBrush = Amber,
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(8),
                    Margin = new Thickness(0, 0, 0, 12),
                };
                var inner = new StackPanel();
                inner.Children.Add(Text("Suggestion", 13, Amber, FontWeights.SemiBold, bottom: 4));
                inner.Children.Add(Text(
                    $"Change note {s.NoteNumber} of the cantus (bar {bar}) from {HotSpotAccount.PitchName(s.FromPitch)} "
                    + $"to {HotSpotAccount.PitchName(s.ToPitch)}. The music before bar {Math.Max(1, bar - 1)} is kept; "
                    + "the search writes that bar and two more, then stops for you to approve them before it goes on. "
                    + "Your given line is changed only at your word.", 13, Ink, bottom: 8));
                inner.Children.Add(ChoiceButton($"Change it to {HotSpotAccount.PitchName(s.ToPitch)} and continue",
                    stop, HotSpotChoice.AcceptSuggestion));
                box.Child = inner;
                panel.Children.Add(box);
            }

            // Ruling C124 and its first amendment: his own change — any note dragged
            // in the score; a note he sets is fixed from then on.
            panel.Children.Add(Text(
                "Or change notes yourself, here or in the piano roll: drag a note up or down; double-click a rest "
                + "to make it a note, then drag it. A note you set stays as you set it; only you can change it again. "
                + "Then press:",
                13, Ink, bottom: 6));
            panel.Children.Add(ChoiceButton("Continue with my change", stop, HotSpotChoice.ContinueWithEdits));
            panel.Children.Add(ChoiceButton($"Try a new seed ({stop.NextSeed})", stop, HotSpotChoice.NewSeed));
            panel.Children.Add(ChoiceButton("Stop here (the incomplete piece stays)", stop, HotSpotChoice.Stop));
            panel.Children.Add(Text("The incomplete piece can be looked at and played, but not saved. "
                + "Closing this window does not end the wait: open the Notation again to come back here.",
                12, Dim, top: 6));
        }

        /// <summary>
        /// Ruling C124 fourth amendment (2026-11-08, his "Have the analysis sidebar give me an
        /// analysis of my correction in terms of its deviations from the selected style"):
        /// each note he set by hand, by its staff, bar and pitch, with every rule of the
        /// style it breaks in the piece as it now stands — in the help's words — or that it
        /// breaks none. Nothing when he has changed nothing.
        /// </summary>
        private static void AddVerdicts(StackPanel panel, HotSpotStop stop)
        {
            if (stop.UserNoteVerdicts is not { Count: > 0 } verdicts) return;
            var box = new Border
            {
                BorderBrush = Rule,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8),
                Margin = new Thickness(0, 0, 0, 12),
            };
            var inner = new StackPanel();
            int broken = verdicts.Count(v => v.Refusals.Count > 0);
            inner.Children.Add(Text($"Your changes, judged by {stop.StyleName}", 13, Amber, FontWeights.SemiBold, bottom: 4));
            inner.Children.Add(Text(broken == 0
                    ? $"None of your {verdicts.Count} note(s) breaks a rule of the style."
                    : $"{broken} of your {verdicts.Count} note(s) break a rule of the style:",
                12.5, Ink, bottom: 4));
            long whole = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            foreach (var v in verdicts)
            {
                long bar = v.Start / whole + 1;
                double beat = (v.Start % whole) / (double)(whole / 4) + 1;
                string where = $"{stop.Staff(v.VoiceName)}, bar {bar}" + (beat > 1.01 ? $" beat {beat:0.##}" : "")
                    + $", {HotSpotAccount.PitchName(v.Pitch)}";
                string what = v.Refusals.Count == 0
                    ? "within the style."
                    : string.Join("; ", v.Refusals.Select(PlainVerdict)) + ".";
                inner.Children.Add(Text($"• {where}: {what}", 12.5, v.Refusals.Count == 0 ? Dim : Ink, bottom: 3, left: 4));
            }
            inner.Children.Add(Text("These are the rules the search itself may never break; the style's softer "
                + "preferences are not judged here.", 11.5, Dim, top: 4));
            box.Child = inner;
            panel.Children.Add(box);
        }

        /// <summary>A rule's name in plain words; a refusal found at another voice's attack
        /// while the note is held is said so.</summary>
        private static string PlainVerdict(string key)
        {
            if (key == "pair-spanned")
                return "while it is held, a note struck under it makes a dissonance no device of the style licenses";
            const string spanned = "-spanned";
            return key.EndsWith(spanned, StringComparison.Ordinal)
                ? HotSpotAccount.PlainReason(key[..^spanned.Length]) + " (where another voice moves while it is held)"
                : HotSpotAccount.PlainReason(key);
        }

        private static Button ChoiceButton(string text, HotSpotStop stop, HotSpotChoice choice)
        {
            var b = new Button
            {
                Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
                Margin = new Thickness(0, 0, 0, 6),
                Padding = new Thickness(10, 4, 10, 4),
                MinHeight = 28,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
            };
            b.Click += (_, _) => stop.Decide(choice);
            return b;
        }

        private static TextBlock Text(string text, double size, Brush brush,
            FontWeight? weight = null, double top = 0, double bottom = 0, double left = 0)
            => new()
            {
                Text = text,
                FontSize = size,
                Foreground = brush,
                FontWeight = weight ?? FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(left, top, 0, bottom),
            };
    }
}
