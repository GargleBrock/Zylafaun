using System;
using System.Collections.Generic;
using System.Globalization;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.NoteRoles;

/// <summary>
/// D483 (2026-11-10, his "annotations to notes … explanations of why/how a note was chosen,
/// its source, such as cadential cell note, mediation cell note"): the plain-words account of
/// one generated chant note, read at display time from what the note carries — its chant role
/// record (origin, cadential standing, place in a cell or figure) and its progenitor link (the
/// kind of word and phrase it was made in, and the word's source tag). Nothing textual is
/// stored (D124): the wording is regenerated here every time.
/// <para>Two parts: <see cref="Source"/>, a short phrase naming where the note came from
/// ("mediatio cell, note 2"), and <see cref="Why"/>, a few short lines saying what the note does
/// in the music (D483 first amendment). The lines are short because the Annotations tab never
/// wraps (D429).</para>
/// </summary>
public static class ChantNoteExplanation
{
    /// <summary>The short phrase naming where the note came from.</summary>
    public static string Source(ChantNoteRole role, ProgenitorLink? link)
    {
        var cell = CellTag.Parse(link?.SourceTag);
        // ", Mediatio word" — or nothing on a note written before the link existed.
        string word = link is { } l ? $", {l.SegmentKind.GetDisplayName()} word" : "";
        int k = role.FormulaPosition;
        string text = role.Origin switch
        {
            ChantNoteOrigin.AuthoredCell => cell is { } c
                ? $"{c.FunctionName} cell, note {k}"
                : $"authored cell, note {k}",
            ChantNoteOrigin.ElaborationInserted => cell is { } c
                ? $"ornament added to the {c.FunctionName} cell"
                : "ornament added to an authored cell",
            ChantNoteOrigin.CanonicalCadenceDescent => cell is { } c
                ? $"stepwise approach to the {c.FunctionName} cell"
                : "stepwise approach to the cadence",
            ChantNoteOrigin.StochasticWalker => cell is { } c && k == 0
                ? $"walked approach to the {c.FunctionName} cell"
                : $"stochastic walk{word}",
            ChantNoteOrigin.CorpusWordQuery => $"stored chant word{word}",
            ChantNoteOrigin.WordProfile => k > 0
                ? $"closing figure of a profile word, note {k}"
                : $"word profile{word}",
            ChantNoteOrigin.CorpusFragment => $"corpus fragment{word}",
            ChantNoteOrigin.FormulaMemoryReplay => $"repeated formula{word}",
            ChantNoteOrigin.FinalisBridge => "step to the final, added after the word",
            ChantNoteOrigin.CorpusClosingWord => $"closing word of a real antiphon{word}",
            _ => "not recorded",
        };
        return role.IsRepercussionRepetition ? text + " (a repeated stroke)" : text;
    }

    /// <summary>
    /// The short lines saying what the note DOES in the music — D483 first amendment (his
    /// "In the 'Why Chosen' section, the text below is all that was useful: It is the arrival
    /// note of the terminatio, the phrase's final cadence. … use that as the example of the kind
    /// of information"): the cadence it arrives at, leads into, approaches or ornaments; what it
    /// is in the mode (the final, the reciting tone); the accent it carries; the opening it
    /// begins; the final it steps on to; the note it repeats. How the engine made it (the walk,
    /// the store, the profile tables) is not said here. Empty when the note has no such function.
    /// </summary>
    public static IReadOnlyList<string> Why(ChantNoteRole role, ProgenitorLink? link)
    {
        var lines = new List<string>();
        var cell = CellTag.Parse(link?.SourceTag);
        int k = role.FormulaPosition;

        // The cadence: arriving, leading in, approaching, ornamenting.
        if (role.CadentialRole is { } cadence)
            lines.Add(cadence switch
            {
                CadentialEventRole.Mediatio => "It is the arrival note of the mediatio, the cadence in the middle of the phrase.",
                CadentialEventRole.Terminatio => "It is the arrival note of the terminatio, the phrase's final cadence.",
                _ => "It is the arrival note of a cadence inside the phrase.",
            });
        else if (role.Origin == ChantNoteOrigin.AuthoredCell && cell is { } c && k > 0)
            lines.Add($"It leads into the arrival of {c.CadenceName}: note {k} of the {c.FunctionName} cell.");
        else if (role.Origin == ChantNoteOrigin.CanonicalCadenceDescent && cell is { } cd)
            lines.Add($"It steps down from the reciting tone toward {cd.CadenceName}.");
        else if (role.Origin == ChantNoteOrigin.StochasticWalker && cell is { } cw && k == 0)
            lines.Add($"It approaches {cw.CadenceName}.");
        else if (role.Origin == ChantNoteOrigin.WordProfile && k > 0)
            lines.Add($"It belongs to the closing figure that leads into the cadence: note {k} of it.");

        if (role.Origin == ChantNoteOrigin.ElaborationInserted)
            lines.Add(cell is { } ce
                ? $"It ornaments {ce.CadenceName}: a note added between two notes of the {ce.FunctionName} cell."
                : "It ornaments the cadence: a note added between two notes of its cell.");

        // What it is in the mode.
        if (link is { Degree: int d, Mode: >= 1 } placed)
        {
            var contract = Modal.ModalContract.Get(placed.Mode);
            string mode = $"mode {placed.Mode} ({contract.Name.Split(' ')[0]})";
            int tenor = contract.TenorDegree;
            bool said = false;
            // D488: a recitation is read from the pitch the word recites on, which need not be
            // the mode's reciting tone; an ornament is a step or a third from THAT pitch.
            if (placed.RecitedDegree is int recited)
            {
                if (placed.SegmentKind == MelodicSegmentKind.Flexa && d == recited - 1 && role.CadentialRole is not null)
                    lines.Add("It is the flex: the recitation dips a step below its recitation tone.");
                else if (d == recited)
                    lines.Add(recited == tenor
                        ? $"It recites on the reciting tone of {mode}."
                        // D489: off the reciting tone a recitation is on a participating tone.
                        : Modal.ModeParticipatingTones.For(placed.Mode).Contains(recited)
                            ? $"It recites on the participating tone of {mode}, {Relation(recited - tenor)} its reciting tone."
                            : $"It recites on the word's recitation tone, {Relation(recited - tenor)} the reciting tone of {mode}.");
                else if (Math.Abs(d - recited) == 1)
                    lines.Add("It decorates the recitation, a step from the recitation tone.");
                // D488 first amendment: an ornament may lie a third from the recitation tone.
                else if (Math.Abs(d - recited) == 2)
                    lines.Add("It decorates the recitation, a third from the recitation tone.");
                said = d == recited || Math.Abs(d - recited) <= 2;
            }
            if (!said)
            {
                if (d == 0)
                    lines.Add($"It is the final of {mode}, the note the mode comes to rest on.");
                else if (d == 7 || d == -7)
                    lines.Add($"It is the final of {mode}, an octave {(d > 0 ? "above" : "below")}.");
                else if (d == tenor)
                    lines.Add($"It is the reciting tone of {mode}.");
            }
        }

        if ((role.NoteFlags & DataAnalytics.Tonal.ChantNoteFlags.AccentWord) != 0)
            lines.Add("It carries the word's accent.");

        if (link is { EntryIndex: 0, SegmentKind: MelodicSegmentKind.Initium or MelodicSegmentKind.HighOpening }
            && !role.IsRepercussionRepetition)
            lines.Add("It begins the phrase's opening.");

        if (role.Origin == ChantNoteOrigin.FinalisBridge)
            lines.Add("It steps on to the final, so that the word ends there.");

        if (role.IsRepercussionRepetition)
            lines.Add("It strikes the note before again (a repercussion), not a new pitch.");

        return lines;
    }

    /// <summary>How far, in steps, one degree lies from another: "a step below", "a third above".</summary>
    private static string Relation(int steps)
    {
        string where = steps < 0 ? "below" : "above";
        return Math.Abs(steps) switch
        {
            1 => $"a step {where}",
            2 => $"a third {where}",
            3 => $"a fourth {where}",
            4 => $"a fifth {where}",
            int n => $"{n} steps {where}",
        };
    }

    /// <summary>A cell word's tag, <c>cell:{Function}/{TargetRole}@m{Mode}</c>.</summary>
    private readonly record struct CellTag(string Function, string Target, int Mode)
    {
        public static CellTag? Parse(string? tag)
        {
            if (tag is null || !tag.StartsWith("cell:", StringComparison.Ordinal)) return null;
            int slash = tag.IndexOf('/'), at = tag.IndexOf("@m", StringComparison.Ordinal);
            if (slash < 0 || at < slash) return null;
            if (!int.TryParse(tag.AsSpan(at + 2), NumberStyles.Integer, CultureInfo.InvariantCulture, out int mode))
                return null;
            return new CellTag(tag[5..slash], tag[(slash + 1)..at], mode);
        }

        public string FunctionName => Function switch
        {
            "Mediatio" => "mediatio",
            "PhraseFinal" => "phrase-final",
            "Preparatio" => "preparatio",
            _ => "authored",
        };

        /// <summary>The cadence the cell makes, as the Why lines name it.</summary>
        public string CadenceName => Function switch
        {
            "Mediatio" => "the mediatio",
            "PhraseFinal" => "the phrase's final cadence",
            _ => "the cadence",
        };
    }
}
