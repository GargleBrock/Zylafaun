using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services
{
 public interface IUndoableAction
 {
 string? Description { get; }
 void Undo();
 void Redo();
 }

 public sealed class UndoRedoManager
 {
 private readonly Stack<IUndoableAction> _undoStack = new();
 private readonly Stack<IUndoableAction> _redoStack = new();

 /// <summary>
 /// The application-wide stack the piano roll's note edits record into
 /// (ISS-147). A surface with a history of its own — the sketch (D199) —
 /// constructs its own manager instead, so its Ctrl+Z can never pop
 /// another surface's edit.
 /// </summary>
 public static UndoRedoManager Instance { get; } = new UndoRedoManager();

 public UndoRedoManager() { }

 public bool CanUndo => _undoStack.Count >0;
 public bool CanRedo => _redoStack.Count >0;

 public void Clear()
 {
 _undoStack.Clear();
 _redoStack.Clear();
 }

 /// <summary>Takes every step out, and gives back what puts them in again in place of whatever was recorded since.</summary>
 internal Action SetAside()
 {
 var undo = _undoStack.Reverse().ToList();
 var redo = _redoStack.Reverse().ToList();
 Clear();
 return () =>
 {
 Clear();
 foreach (var step in undo) _undoStack.Push(step);
 foreach (var step in redo) _redoStack.Push(step);
 };
 }

 /// <summary>The step the next undo takes back, or null when there is none.</summary>
 public IUndoableAction? NextUndo => _undoStack.Count >0 ? _undoStack.Peek() : null;

 /// <summary>The step the next redo puts back, or null when there is none.</summary>
 public IUndoableAction? NextRedo => _redoStack.Count >0 ? _redoStack.Peek() : null;

 /// <summary>True while <paramref name="step"/> stands in the history, to be undone or redone.</summary>
 public bool Holds(IUndoableAction step) => _undoStack.Contains(step) || _redoStack.Contains(step);

 /// <summary>Records a step and returns it, so that the caller can later ask whether it is
 /// still the next one to be undone (<see cref="NextUndo"/>).</summary>
 public IUndoableAction Push(string description, Action undo, Action redo)
 {
 if (undo == null) throw new ArgumentNullException(nameof(undo));
 if (redo == null) throw new ArgumentNullException(nameof(redo));
 var step = new DelegateAction(description, undo, redo);
 _undoStack.Push(step);
 _redoStack.Clear();
 return step;
 }

 public void Undo()
 {
 if (!CanUndo) return;
 var action = _undoStack.Pop();
 try { action.Undo(); }
 finally { _redoStack.Push(action); }
 }

 public void Redo()
 {
 if (!CanRedo) return;
 var action = _redoStack.Pop();
 try { action.Redo(); }
 finally { _undoStack.Push(action); }
 }

 private sealed class DelegateAction : IUndoableAction
 {
 private readonly Action _undo;
 private readonly Action _redo;
 public string? Description { get; }

 public DelegateAction(string? description, Action undo, Action redo)
 {
 Description = description;
 _undo = undo;
 _redo = redo;
 }

 public void Undo() => _undo();
 public void Redo() => _redo();
 }
 }
}
