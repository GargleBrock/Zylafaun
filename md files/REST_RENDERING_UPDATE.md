# Rest Rendering Update

## Changes Made

Updated the piano roll rendering of rest events to distinguish between regular rests and artifact rests (undefined time fillers).

### Visual Appearance

1. **Regular Rests** (User/Generated source)
   - **Fill**: White
   - **Stroke**: Transparent (no outline)
   - **Stroke Thickness**: 0

2. **Artifact Rests** (Undefined time fillers)
   - **Fill**: Transparent
   - **Stroke**: Gray
   - **Stroke Thickness**: 1 pixel (single pixel outline)

### Implementation Details

The rendering logic in `PianoRollViewModel.LoadComposition()` now checks the `rest.SourceKind` property:
- `EventSourceKind.Artifact` ? Transparent fill with 1px gray outline
- `EventSourceKind.User` or `EventSourceKind.Generated` ? White fill with no outline

### File Modified
- `ViewModels/PianoRollViewModel.cs`
  - Updated rest rendering logic in `LoadComposition()` method
  - Changed from uniform gray stroked rests to differentiated rendering based on source kind

### Result
- Regular musical rests appear as solid white rectangles (clearly visible)
- Undefined time/filler artifacts appear as subtle gray outlines (minimal visual weight)
- Better visual distinction between intentional rests and structural artifacts

Build successful.
