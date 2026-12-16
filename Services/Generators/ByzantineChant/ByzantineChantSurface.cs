using System;
using System.Collections.Generic;
using Zylafaun.Models;

namespace Zylafaun.Services.Generators.ByzantineChant;

/// <summary>One note of a chant as it is written on the keyboard.</summary>
/// <param name="StartChronons">Start, in chronons from the chant's beginning.</param>
/// <param name="LengthChronons">Length in chronons (metric length).</param>
/// <param name="Key">The MIDI key the note is written on: a white key (Ni on middle C). Its
/// sounding pitch is set by the form's tuning (<see cref="ByzantineChantSurface.ScaleOf"/>),
/// not by the key's ordinary pitch.</param>
/// <param name="Source">The chant note this was made from.</param>
public readonly record struct ByzantineSurfaceNote(ulong StartChronons, ulong LengthChronons, int Key, ByzantineChantNote Source);

/// <summary>
/// Turns a built chant into notes on the keyboard: each scale step on its white key
/// (<see cref="ByzantineScale.KeyOfStep"/>), each beat (chronos) a quarter note unless
/// another length is given, a rest between phrases.
/// </summary>
public static class ByzantineChantSurface
{
    /// <summary>The scale the chant sounds in: the scale the library names for the form's
    /// document; where the library names none (<see cref="ScaleIsAssumed"/>) the diatonic
    /// scale is ASSUMED, which the library does not say.</summary>
    public static ByzantineScale ScaleOf(ByzantineModeForm form) => form.Scale ?? ByzantineScale.Diatonic;

    /// <summary>True when the library names no scale for the form's document.</summary>
    public static bool ScaleIsAssumed(ByzantineModeForm form) => form.Scale == null;

    /// <summary>The chant's notes on the keyboard, in order.</summary>
    /// <param name="chant">A built chant.</param>
    /// <param name="beatChronons">The length of one beat in chronons; 0 takes a quarter note.</param>
    /// <param name="restBeatsBetweenPhrases">Beats of silence after each phrase but the last.</param>
    public static IReadOnlyList<ByzantineSurfaceNote> ToNotes(
        ByzantineChant chant, ulong beatChronons = 0, int restBeatsBetweenPhrases = 1)
    {
        ArgumentNullException.ThrowIfNull(chant);
        if (beatChronons == 0) beatChronons = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        var notes = new List<ByzantineSurfaceNote>();
        ulong cursor = 0;
        int phrase = 0;
        foreach (var note in chant.Notes())
        {
            if (note.PhraseIndex != phrase)
            {
                cursor += beatChronons * (ulong)Math.Max(0, restBeatsBetweenPhrases);
                phrase = note.PhraseIndex;
            }
            ulong scaled = beatChronons * (ulong)note.Beats.Numerator;
            if (scaled % (ulong)note.Beats.Denominator != 0)
                throw new InvalidOperationException($"A note of {note.Beats} beats is not a whole number of chronons at this beat length.");
            ulong length = scaled / (ulong)note.Beats.Denominator;
            int key = ByzantineScale.KeyOfStep(chant.Form.FinalStepFromNi + note.Degree);
            notes.Add(new ByzantineSurfaceNote(cursor, length, key, note));
            cursor += length;
        }
        return notes;
    }
}
