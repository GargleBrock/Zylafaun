# Piano Roll Zoom Performance Fix

## Problem
The piano roll zoom controls (horizontal and vertical sliders) were experiencing huge latency. When dragging the sliders, the UI would freeze and become unresponsive.

## Root Causes
1. **No Debouncing**: Every slider value change event triggered immediate expensive redraw operations
2. **Excessive Reloading**: `LoadComposition()` was called on every zoom change, recreating all note objects
3. **Dispatcher Queue Buildup**: `Dispatcher.InvokeAsync` calls created a backlog of pending render operations during slider dragging

## Solution

### 1. Added Debouncing (PianoRollEditorView.xaml.cs)
- Introduced two `DispatcherTimer` instances for horizontal and vertical zoom
- Debounce delay: 150ms
- Sliders now update the text display and ViewModel values immediately (smooth feedback)
- Expensive redraw operations are delayed until the slider stops moving

### 2. Optimized ViewModel Updates (PianoRollViewModel.cs)
- Changed `PixelsPerQuarterNote` and `PixelsPerSemitone` setters to call `UpdateNotePositions()` instead of `LoadComposition()`
- Added new `UpdateNotePositions()` method that only recalculates existing note positions without recreating objects
- Eliminated unnecessary object creation/destruction during zoom operations

### 3. Made PianoRollNote Observable
- Implemented `INotifyPropertyChanged` on `PianoRollNote` class
- Made `X`, `Y`, `Width`, and `Height` properties notify on change
- Ensures UI updates smoothly when note positions are recalculated

## Performance Benefits
- **Before**: Every slider movement triggered full composition reload + grid redraw
- **After**: 
  - Slider movements update values immediately (no lag in text display)
  - Redraw operations batched and executed only after 150ms of no slider activity
  - Notes update positions via property binding instead of being recreated
  - Grid lines redrawn only once after slider stops

## Files Modified
1. `Views/PianoRollEditorView.xaml.cs`
   - Added debounce timer fields and handlers
   - Modified zoom slider event handlers

2. `ViewModels/PianoRollViewModel.cs`
   - Updated zoom property setters to call `UpdateNotePositions()`
   - Added `UpdateNotePositions()` method
   - Made `PianoRollNote` implement `INotifyPropertyChanged`

## Testing
- Build successful
- No compilation errors
- Zoom controls should now be responsive and smooth
