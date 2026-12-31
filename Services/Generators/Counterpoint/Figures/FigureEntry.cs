using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint.Figures;

/// <summary>
/// The notes of a figure while the user writes it (ruling C204, twenty-second amendment): each with its place on a treble
/// staff and its length, the last one the note the figure leads to. What a click, a key or the keypad does is an operation
/// here; the figure window shows the notes and calls them.
/// </summary>
public sealed class FigureEntry
{
    /// <summary>A note: its place in half spaces above the staff's bottom line (0: E4), and its length in semiquavers.</summary>
    public sealed record Note(int Place, int Semiquavers);

    /// <summary>The places the staff takes, three ledger lines below it and above it, and how many notes it holds: a few more than a figure may
    /// have, so that notes can be written before others are taken out.</summary>
    public const int LowestPlace = -7, HighestPlace = 15, MostNotesOnTheStaff = 18;

    /// <summary>The middle line of the staff.</summary>
    public const int MiddlePlace = 4;

    private sealed record State(IReadOnlyList<Note> Notes, int? Highlighted);

    private readonly Stack<State> _undo = new(), _redo = new();
    private State _state = new(Array.Empty<Note>(), null);
    private State? _beforeMove;
    private int _nextLength = 1;
    private bool _nextDotted;

    /// <summary>Raised after the notes, the highlighted note or the next note's length have changed.</summary>
    public event EventHandler? Changed;

    public IReadOnlyList<Note> Notes => _state.Notes;

    /// <summary>The note the arrow keys, the keypad and Delete act on; null where none is highlighted.</summary>
    public int? Highlighted => _state.Highlighted;

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    /// <summary>The length, in semiquavers, of the highlighted note, or of the note written next where none is highlighted; without its dot.</summary>
    public int LengthWithoutDot => Undotted(Length);

    /// <summary>Whether that length has a dot.</summary>
    public bool Dotted => Length % 3 == 0;

    private int Length => Highlighted is { } at ? Notes[at].Semiquavers : NextLength;

    /// <summary>The length of the note written next.</summary>
    public int NextLength => _nextDotted ? _nextLength * 3 / 2 : _nextLength;

    /// <summary>The notes of a figure of the list, set about the middle of the staff; its last note a crotchet.</summary>
    public static FigureEntry Of(EnteredFigure? figure)
    {
        var entry = new FigureEntry();
        if (figure is not null) entry._state = new State(NotesOf(figure), null);
        return entry;
    }

    /// <summary>A figure's notes about the middle of the staff, the last one a crotchet.</summary>
    public static IReadOnlyList<Note> NotesOf(EnteredFigure figure)
    {
        var places = new List<int> { 0 };
        foreach (int move in figure.Moves) places.Add(places[^1] + move);
        int shift = MiddlePlace - (int)Math.Floor((places.Min() + places.Max()) / 2.0);
        return places.Select((p, i) => new Note(p + shift, i < figure.Lengths.Length ? figure.Lengths[i] : 4)).ToList();
    }

    /// <summary>The figure these notes make. The last note's length is left out.</summary>
    public EnteredFigure ToFigure(string name) => new(name.Trim(),
        Notes.SkipLast(1).Select(n => n.Semiquavers).ToArray(),
        Notes.Skip(1).Select((n, i) => n.Place - Notes[i].Place).ToArray());

    /// <summary>In which semiquaver of a crotchet the first note begins, so that the last one stands on a crotchet's place.</summary>
    public static int OffsetOf(IReadOnlyList<Note> notes) => (4 - notes.SkipLast(1).Sum(n => n.Semiquavers) % 4) % 4;

    /// <summary>Writes a note of the next length before the note <paramref name="at"/> (the number of notes: after the last) and highlights none.
    /// False where the staff is full.</summary>
    public bool Write(int at, int place)
    {
        if (Notes.Count >= MostNotesOnTheStaff) return false;
        var notes = Notes.ToList();
        notes.Insert(Math.Clamp(at, 0, notes.Count), new Note(Within(place), NextLength));
        Do(notes, null);
        return true;
    }

    /// <summary>Highlights a note, or none.</summary>
    public void Highlight(int? at)
    {
        if (at is { } i && (i < 0 || i >= Notes.Count) || at == Highlighted) return;
        _state = _state with { Highlighted = at };
        Tell();
    }

    /// <summary>Moves a note to a place of the staff. The moves of one drag are one step for <see cref="Undo"/>: it ends with <see cref="EndMove"/>.</summary>
    public void MoveTo(int at, int place)
    {
        place = Within(place);
        if (at < 0 || at >= Notes.Count || Notes[at].Place == place) return;
        _beforeMove ??= _state;
        var notes = Notes.ToList();
        notes[at] = notes[at] with { Place = place };
        _state = _state with { Notes = notes };
        Tell();
    }

    public void EndMove()
    {
        if (_beforeMove is not { } before) return;
        _beforeMove = null;
        if (before.Notes.SequenceEqual(_state.Notes)) return;
        _undo.Push(before);
        _redo.Clear();
        Tell();
    }

    /// <summary>Moves the highlighted note by steps. False where none is highlighted.</summary>
    public bool Step(int steps)
    {
        if (Highlighted is not { } at) return false;
        MoveTo(at, Notes[at].Place + steps);
        EndMove();
        return true;
    }

    /// <summary>Takes the highlighted note out; the one after it, or the last one, is highlighted then. False where none is highlighted.</summary>
    public bool Delete()
    {
        if (Highlighted is not { } at) return false;
        var notes = Notes.ToList();
        notes.RemoveAt(at);
        Do(notes, notes.Count == 0 ? null : Math.Min(at, notes.Count - 1));
        return true;
    }

    /// <summary>Gives the highlighted note that length without a dot, or, where none is highlighted, the notes written next.</summary>
    public void SetLength(int semiquavers) => SetLength(semiquavers, dotted: false);

    /// <summary>Puts a dot after that length or takes it away. A semiquaver takes none: nothing here is shorter than a semiquaver.</summary>
    public void ToggleDot()
    {
        if (LengthWithoutDot > 1) SetLength(LengthWithoutDot, !Dotted);
    }

    private void SetLength(int semiquavers, bool dotted)
    {
        if (semiquavers is not (1 or 2 or 4 or 8)) throw new ArgumentOutOfRangeException(nameof(semiquavers));
        if (Highlighted is { } at)
        {
            int length = dotted ? semiquavers * 3 / 2 : semiquavers;
            if (Notes[at].Semiquavers == length) return;
            var notes = Notes.ToList();
            notes[at] = notes[at] with { Semiquavers = length };
            Do(notes, at);
            return;
        }
        (_nextLength, _nextDotted) = (semiquavers, dotted);
        Tell();
    }

    public void Undo() => Back(_undo, _redo);
    public void Redo() => Back(_redo, _undo);

    private void Back(Stack<State> from, Stack<State> to)
    {
        EndMove();
        if (from.Count == 0) return;
        to.Push(_state);
        _state = from.Pop();
        Tell();
    }

    private void Do(IReadOnlyList<Note> notes, int? highlighted)
    {
        EndMove();
        _undo.Push(_state);
        _redo.Clear();
        _state = new State(notes, highlighted);
        Tell();
    }

    private void Tell() => Changed?.Invoke(this, EventArgs.Empty);

    private static int Within(int place) => Math.Clamp(place, LowestPlace, HighestPlace);

    private static int Undotted(int semiquavers) => semiquavers % 3 == 0 ? semiquavers * 2 / 3 : semiquavers;
}
