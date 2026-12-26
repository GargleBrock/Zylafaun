using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Settings;

namespace Zylafaun.Services.Composing
{
    /// <summary>One phrase the melody opens in long even notes, as the question about it names
    /// it (ruling C169 first amendment).</summary>
    /// <param name="MelodyName">The melody's name (its staff's).</param>
    /// <param name="PlaceInTheScore">Where the melody's first note of the phrase stands in the
    /// score, as "measure M, beat B".</param>
    /// <param name="Notes">How many long even notes open the phrase.</param>
    /// <param name="NoteName">Their length's name ("half note", "whole note", ...).</param>
    /// <param name="Measures">How many measures the block would take.</param>
    /// <param name="BlockFrom">The block's first measure in the score, as "measure M".</param>
    /// <param name="Number">This opening's number among the melody's openings so offered.</param>
    /// <param name="Of">How many openings the melody has so offered.</param>
    public sealed record ChordalBlockOpeningQuestion(
        string MelodyName, string PlaceInTheScore, int Notes, string NoteName, int Measures, string BlockFrom,
        int Number, int Of);

    /// <summary>The answer: <paramref name="Block"/> true = a chordal block with the melody at
    /// that opening, false = the point of imitation there, as before;
    /// <paramref name="KeepOffering"/> false = the choice is not offered again (the Settings
    /// switch is turned off) and every later such opening takes the point of imitation.</summary>
    public sealed record ChordalBlockOpeningAnswer(bool Block, bool KeepOffering);

    /// <summary>Ruling C172: the choice made at one opening, kept so that the agent applied
    /// again from the open Apply box asks nothing again: the opening (its melody's first note
    /// in the technique's search time) and whether a chordal block was chosen there.</summary>
    public sealed record ChordalBlockOpeningChoice(long MelodyStart, bool Block);

    /// <summary>
    /// Ruling C169 first amendment (2026-12-05, his answer "3" to C169's question: "the use of
    /// blocks should be at the discretion of the user. When a melody opens a phrase in long,
    /// even notes, notify the user of that option with a checkbox for whether or not to
    /// continue to have that choice"). When an agent writing By length pitch together is
    /// applied to a span of a score and the melody standing there opens a phrase in long even
    /// notes, the user is asked, phrase by phrase, before the agent runs: a chordal block with
    /// the melody there, in the place of the point of imitation, or the point of imitation as
    /// before. A checkbox in the question keeps the choice offered or turns it off; the Settings
    /// window (the menu Settings, item Other, section Notifications) turns it on and off too. The same hook pattern as
    /// <see cref="LastChordNegotiation"/>.
    /// </summary>
    public static class ChordalBlockOpeningOffer
    {
        /// <summary>Asks the user about one opening. Assigned once by the view layer at
        /// startup; null = no one can be asked, and every opening takes the point of imitation.
        /// Called on the thread that applies the agent.</summary>
        public static Func<ChordalBlockOpeningQuestion, ChordalBlockOpeningAnswer>? Asker { get; set; }

        /// <summary>Test seam for the Settings switch. Null, the normal state, reads the shared
        /// settings store.</summary>
        internal static Func<bool>? OfferSettingOverride { get; set; }

        /// <summary>Test seam: where the switch is turned off from the question. Null, the
        /// normal state, writes the shared settings store.</summary>
        internal static Action<bool>? SaveSettingOverride { get; set; }

        /// <summary>
        /// The phrases of <paramref name="request"/>'s melody at which the user chose a chordal
        /// block, each named by its melody's first note in the technique's search time (what
        /// <see cref="CounterpointRequest.ChordalBlockOpenings"/> carries). Empty where the
        /// melody opens no phrase in long even notes, the choice is turned off, or no one can be
        /// asked. <paramref name="placeOf"/> names a time counted from the span's start as
        /// "measure M, beat B" of the score.
        /// </summary>
        public static IReadOnlyList<long> Ask(CounterpointRequest request, Func<long, string> placeOf)
            => Ask(request, placeOf, null, out _);

        /// <summary>
        /// <see cref="Ask(CounterpointRequest, Func{long, string})"/>, with the choices made
        /// before (ruling C172, the Apply box kept open: "doing it again with the same
        /// settings"). Where <paramref name="answeredBefore"/> names exactly the openings the
        /// melody has now, those choices stand and nothing is asked; otherwise (none given, or
        /// the melody's openings are no longer the same) he is asked as before.
        /// <paramref name="answers"/> is the choice at every opening as it now stands: empty
        /// where nothing was asked and nothing stood.
        /// </summary>
        public static IReadOnlyList<long> Ask(
            CounterpointRequest request, Func<long, string> placeOf,
            IReadOnlyList<ChordalBlockOpeningChoice>? answeredBefore,
            out IReadOnlyList<ChordalBlockOpeningChoice> answers)
        {
            if (request is null) throw new ArgumentNullException(nameof(request));
            if (placeOf is null) throw new ArgumentNullException(nameof(placeOf));
            answers = Array.Empty<ChordalBlockOpeningChoice>();
            var openings = ByLengthPitchTogetherWriting.PhraseOpeningsOf(request);
            if (openings.Count == 0) return Array.Empty<long>();
            string where = string.Join(", ", openings.Select(o => placeOf(o.MelodyOnThePage)));
            if (answeredBefore is { Count: > 0 }
                && answeredBefore.Select(a => a.MelodyStart).SequenceEqual(openings.Select(o => o.Opening.MelodyStart)))
            {
                answers = answeredBefore;
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"C172: the melody opens {openings.Count} phrase(s) in long even notes ({where}); the choices made "
                    + "when the agent was applied from this box before stand, not asked again ("
                    + string.Join(", ", answeredBefore.Select(a => a.Block ? "block" : "point of imitation")) + ").");
                return answeredBefore.Where(a => a.Block).Select(a => a.MelodyStart).ToList();
            }
            bool offer = OfferSettingOverride?.Invoke() ?? new SharedSettingsStore().Load().OfferChordalBlockAtPhraseOpenings;
            var asker = Asker;
            if (!offer || asker is null)
            {
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"C169 first amendment: the melody opens {openings.Count} phrase(s) in long even notes ({where}); "
                    + $"each takes the point of imitation, not asked ({(offer ? "no window to ask through" : "the Settings switch is off")}).");
                return Array.Empty<long>();
            }
            var chosen = new List<long>();
            var given = new List<ChordalBlockOpeningChoice>();
            string melodyName = request.GivenMelody?.ResourceNameId ?? "Melody";
            for (int i = 0; i < openings.Count; i++)
            {
                var (opening, melodyOnThePage, blockOnThePage) = openings[i];
                var answer = asker(new ChordalBlockOpeningQuestion(
                    melodyName, placeOf(melodyOnThePage), opening.Notes, NoteName(opening.NoteLength),
                    opening.Measures, MeasureOf(placeOf(blockOnThePage)), i + 1, openings.Count));
                if (answer.Block) chosen.Add(opening.MelodyStart);
                given.Add(new ChordalBlockOpeningChoice(opening.MelodyStart, answer.Block));
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"C169 first amendment: the phrase the melody opens at {placeOf(melodyOnThePage)} in {opening.Notes} "
                    + $"{NoteName(opening.NoteLength)}s: you chose {(answer.Block ? $"a chordal block over {opening.Measures} measure(s)" : "the point of imitation")}"
                    + (answer.KeepOffering ? "." : "; you turned the choice off (the menu Settings, item Other, section Notifications)."));
                if (!answer.KeepOffering)
                {
                    TurnOff();
                    // The openings after this one take the point of imitation, not asked.
                    for (int j = i + 1; j < openings.Count; j++)
                        given.Add(new ChordalBlockOpeningChoice(openings[j].Opening.MelodyStart, false));
                    break;
                }
            }
            answers = given;
            return chosen;
        }

        /// <summary>The box's caption.</summary>
        public const string Caption = "Counterpoint agent: a phrase opened in long even notes";

        /// <summary>The box's two buttons: the block first, then the point of imitation.</summary>
        public static readonly IReadOnlyList<string> Choices =
            new[] { "A chordal block with the melody here", "The point of imitation here" };

        /// <summary>The box's checkbox, ticked at first.</summary>
        public const string CheckText = "Offer me this choice at each such phrase";

        /// <summary>The button that closes the box: the point of imitation.</summary>
        public const string CloseText = "Close (the point of imitation here)";

        /// <summary>The box's text for one opening.</summary>
        public static string QuestionText(ChordalBlockOpeningQuestion question)
            => $"The melody '{question.MelodyName}' opens a phrase at {question.PlaceInTheScore} of the score in "
               + $"{question.Notes} {question.NoteName}s"
               + (question.Of > 1 ? $" (phrase {question.Number} of {question.Of} so opened)." : ".")
               + "\n\nThe generated voices can sing a chordal block there with the melody: from "
               + $"{question.BlockFrom}, for {question.Measures} measures, every generated voice strikes with the "
               + "melody's notes, in its rhythm, and the point of imitation that would open the phrase is not "
               + "written (no soggetto is stated there). Or the point of imitation opens the phrase, as the agent "
               + "writes it otherwise.\n\n"
               + "With 'Offer me this choice' not ticked, the button you click holds for this phrase, and every "
               + "later such phrase takes the point of imitation without this box, also when you apply an agent "
               + "again. To have the choice again: the menu Settings, item Other, section Notifications, 'Offer a chordal "
               + "block where the melody of a span opens a phrase in long even notes'.";

        private static void TurnOff()
        {
            if (SaveSettingOverride is { } save) { save(false); return; }
            try
            {
                var store = new SharedSettingsStore();
                var settings = store.Load();
                settings.OfferChordalBlockAtPhraseOpenings = false;
                store.Save(settings);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"C169 first amendment: the choice could not be turned off in the settings ({ex.Message}).");
            }
        }

        /// <summary>"measure M" out of "measure M, beat B".</summary>
        private static string MeasureOf(string place)
        {
            int comma = place.IndexOf(',');
            return comma > 0 ? place[..comma] : place;
        }

        /// <summary>The name of a note length, in whole notes and their halves.</summary>
        internal static string NoteName(long chronons)
        {
            long whole = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            if (chronons == whole / 2) return "half note";
            if (chronons == whole) return "whole note";
            if (chronons == 2 * whole) return "breve";
            if (chronons == whole * 3 / 4) return "dotted half note";
            if (chronons == whole * 3 / 2) return "dotted whole note";
            return $"note of {chronons / (double)(whole / 4):0.##} quarter notes";
        }
    }
}
