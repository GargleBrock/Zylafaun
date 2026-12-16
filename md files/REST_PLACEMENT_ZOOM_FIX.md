# Rest Placement Fix: Zoom Persistence

## Problem Identified
Rest and artifact placement was being **reset to Middle C (pitch 60)** during zoom operations, overriding the intelligent three-tier placement calculated during `LoadComposition()`.

### Root Cause
The `UpdateNotePositions()` method (called during zoom) had hardcoded rest placement:

```csharp
// OLD CODE - BROKEN
if (note.IsRest)
{
    note.Y = (MaxPitch - 60) * PixelsPerSemitone + 1; // Always Middle C!
}
```

This ignored the intelligent pitch placement (preceding ? following ? tessitura) that was calculated when rests and fillers were first created.

## Solution
Added a `Pitch` property to `PianoRollNote` to persist the calculated pitch across zoom operations.

### 1. Added `Pitch` Property

```csharp
public class PianoRollNote : INotifyPropertyChanged
{
    /// <summary>
    /// The pitch used for vertical placement (MIDI pitch value).
    /// For notes: actual note pitch. 
    /// For rests/fillers: calculated using 3-tier strategy.
    /// </summary>
    public int Pitch { get; set; }
    
    // ... other properties
}
```

### 2. Updated All PianoRollNote Creation

**Notes**:
```csharp
Pitch = note.Pitch, // Store actual note pitch
```

**Rests** (User/Generated and Artifact):
```csharp
Pitch = restPitch, // Store calculated pitch (3-tier strategy result)
```

**Gap Fillers**:
```csharp
Pitch = fillerPitch, // Store pitch (3-tier strategy result)
```

**End Fillers**:
```csharp
Pitch = fillerPitch, // Store pitch (2-tier strategy result)
```

### 3. Simplified UpdateNotePositions()

**OLD** (complex, buggy):
```csharp
if (note.IsRest)
{
    note.Y = (MaxPitch - 60) * PixelsPerSemitone + 1; // Wrong!
}
else if (note.Event is ZyNote zyNote)
{
    note.Y = (MaxPitch - zyNote.Pitch) * PixelsPerSemitone + 1;
}
```

**NEW** (simple, correct):
```csharp
// Update Y position using stored pitch (preserves intelligent placement)
note.Y = (MaxPitch - note.Pitch) * PixelsPerSemitone + 1;
```

### 4. Unified Zoom Behavior

Now ALL visual elements (notes, rests, fillers) use the same logic during zoom:
- Read the stored `Pitch` value
- Calculate Y position based on that pitch
- No special cases needed

## Benefits

### Persistence
- Intelligent pitch calculations survive zoom operations
- Rests stay where they were intelligently placed
- Fillers maintain contextual positioning

### Simplification
- `UpdateNotePositions()` is now simpler
- Single code path for all element types
- Less branching, fewer bugs

### Correctness
- Rests at preceding note pitch ? stay there during zoom ?
- Rests using look-ahead ? stay at following note pitch ?
- Fillers at tessitura ? stay in channel section ?

### Performance
- Pitch calculation happens once (during LoadComposition)
- Zoom just uses the cached value
- Faster zoom operations

## Example Scenarios

### Scenario 1: Rest After Note with Zoom
```
Initial Load:
  [Note(D5)]---[Rest]
   Pitch=74    Pitch=74 (uses preceding)
   
After Vertical Zoom:
  [Note(D5)]---[Rest]
   Pitch=74    Pitch=74 ? (preserved)
```

### Scenario 2: Filler with Look-Ahead with Zoom
```
Initial Load:
  [Gap]---[Note(C4)]
   Pitch=60  Pitch=60 (look-ahead)
   
After Horizontal Zoom:
  [Gap(wider)]---[Note(C4)]
   Pitch=60       Pitch=60 ? (preserved)
```

### Scenario 3: Empty Measure Filler with Zoom
```
Initial Load:
  Soprano: [Filler at pitch ~84] (tessitura)
  Bass:    [Filler at pitch ~36] (tessitura)
  
After Both Zooms:
  Soprano: [Filler at pitch ~84] ? (preserved)
  Bass:    [Filler at pitch ~36] ? (preserved)
```

## Files Modified
- `ViewModels/PianoRollViewModel.cs`
  - Added `Pitch` property to `PianoRollNote` class
  - Updated all `PianoRollNote` creation points (4 locations)
  - Simplified `UpdateNotePositions()` method

## Code Changes Summary
1. **PianoRollNote class**: Added `public int Pitch { get; set; }`
2. **Note creation**: Set `Pitch = note.Pitch`
3. **Rest creation**: Set `Pitch = restPitch` (calculated via 3-tier)
4. **Gap filler creation**: Set `Pitch = fillerPitch` (calculated via 3-tier)
5. **End filler creation**: Set `Pitch = fillerPitch` (calculated via 2-tier)
6. **UpdateNotePositions()**: Use `note.Pitch` for all elements

## Testing Checklist
- [ ] Load composition ? verify rests at correct pitch
- [ ] Zoom horizontally ? verify rests stay at same pitch
- [ ] Zoom vertically ? verify rests stay at same pitch  
- [ ] Rest after note ? should be at note's pitch
- [ ] Rest before note ? should be at following note's pitch
- [ ] Rest in empty measure ? should be at tessitura
- [ ] All fillers ? should maintain intelligent placement during zoom

Build successful ?
