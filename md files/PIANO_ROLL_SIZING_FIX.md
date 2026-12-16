# Piano Roll Rectangle Sizing and Filler Artifact Fix

## Issues Fixed

### 1. Rectangles Larger Than Notes
**Problem**: Note and rest rectangles filled the entire semitone height, making them appear too large and touching adjacent pitch lines.

**Solution**: Added 2-pixel padding (1px top, 1px bottom) to all rectangles:
- `Y` position: `+ 1` pixel from top
- `Height`: `PixelsPerSemitone - 2` (removes 2 pixels total)

This creates visual separation between notes on adjacent pitches and makes the piano roll cleaner.

### 2. Filler Artifacts Not Showing
**Problem**: Undefined time gaps (incomplete measures) were only logged to Explorer but not visually rendered.

**Solution**: Added visual rendering of filler artifacts when undefined space is detected:
- Creates a `PianoRollNote` for the gap with:
  - Transparent fill
  - 1-pixel gray outline
  - Width based on the undefined duration
  - Positioned at Middle C (like other rests)
  - Only rendered when `ShowRests` is enabled

The filler appears after all notes and rests in the measure, filling the gap to the measure boundary.

## Changes Made

### Files Modified
- `ViewModels/PianoRollViewModel.cs`

### Specific Updates

1. **Note rendering** (LoadComposition):
   - Y: `(MaxPitch - note.Pitch) * PixelsPerSemitone + 1`
   - Height: `PixelsPerSemitone - 2`

2. **Rest rendering** (LoadComposition):
   - Y: `(MaxPitch - 60) * PixelsPerSemitone + 1`
   - Height: `PixelsPerSemitone - 2`

3. **Filler artifact rendering** (new):
   - Detects undefined space: `measureDuration - totalDuration`
   - Creates visual rectangle: transparent + 1px gray stroke
   - Positioned after all events in the measure
   - Only visible when `ShowRests` is enabled

4. **UpdateNotePositions** (zoom handler):
   - Updated to apply same padding during zoom changes
   - Added null safety for filler artifacts (Event can be null)

## Visual Result

**Before**:
- Rectangles filled entire pitch height (overlapping grid lines)
- Undefined gaps were invisible (only logged)

**After**:
- Rectangles have 1px clearance top and bottom (clean appearance)
- Filler artifacts visible as subtle gray outlines showing measure gaps
- Better visual hierarchy: notes > rests > fillers

Build successful ?
