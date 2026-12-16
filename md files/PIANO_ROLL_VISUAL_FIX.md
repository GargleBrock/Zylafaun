# Piano Roll Visual Improvements

## Changes Made

### 1. Removed Note Strokes
**Issue**: Note rectangles had black outlines that made them visually heavy.

**Solution**: 
- Changed `Stroke` from `Colors.Black` to `Colors.Transparent`
- Changed `StrokeThickness` from `1` to `0`
- Notes now appear as clean, solid color rectangles without borders

### 2. Fixed Filler Artifact Horizontal Scaling
**Issue**: Filler artifacts (undefined time gaps) weren't scaling properly when zooming horizontally because they had no `ChannelEvent` to reference for position updates.

**Solution**: Added dedicated tracking fields to `PianoRollNote`:
- `IsFiller` - boolean flag to identify filler artifacts
- `FillerStartTime` - stores the absolute start time in ticks
- `FillerDuration` - stores the duration in ticks
- `Event` property changed to nullable (`ChannelEvent?`)

Updated `UpdateNotePositions()` to handle fillers separately:
```csharp
if (note.IsFiller)
{
    note.X = note.FillerStartTime * PixelsPerTick;
    note.Width = note.FillerDuration * PixelsPerTick;
}
```

This ensures filler artifacts scale correctly when the horizontal zoom changes.

## Files Modified
- `ViewModels/PianoRollViewModel.cs`

## Specific Changes

### PianoRollNote Class
- Added `IsFiller` property
- Added `FillerStartTime` property
- Added `FillerDuration` property
- Changed `Event` to nullable (`ChannelEvent?`)

### Note Rendering
- Stroke: `Colors.Black` ? `Colors.Transparent`
- StrokeThickness: `1` ? `0`

### Filler Creation
- Sets `IsFiller = true`
- Stores `FillerStartTime` and `FillerDuration` for zoom calculations
- Sets `Event = null` (nullable)

### UpdateNotePositions Method
- Checks `IsFiller` first
- Uses stored `FillerStartTime` and `FillerDuration` for horizontal position/width
- Falls back to `Event` properties for regular notes/rests

## Visual Result
- **Notes**: Clean solid colors without borders (more modern look)
- **Fillers**: Now scale correctly with horizontal zoom changes
- **Consistency**: All visual elements respond properly to both zoom axes

Build successful ?
