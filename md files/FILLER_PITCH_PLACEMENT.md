# Filler Artifact Pitch Placement and Stroke Width

## Changes Made

### 1. Single-Pixel Strokes
Changed all filler artifact stroke thickness from variable to exactly **1 pixel**:
```csharp
StrokeThickness = 1, // 1 pixel stroke
```

Applies to:
- Gap fillers (between events)
- End fillers (after last event)
- Artifact rests

### 2. Pitch Placement: Match Preceding Note
Implemented intelligent vertical placement for fillers and rests:

**Primary Rule**: Match the immediately preceding note's pitch
- Fillers now appear at the same vertical position as the last note in the channel bar
- Provides visual continuity and makes gaps easy to spot

**Implementation**:
- Track `lastNotePitch` variable as events are processed chronologically
- When a note is encountered, update `lastNotePitch = note.Pitch`
- When creating a filler or rest, use `lastNotePitch` for Y position

### 3. Fallback Method: `GetDefaultFillerPitch()`
When no notes exist in the channel bar (measure starts with gap/rest):

**Algorithm**:
```csharp
private int GetDefaultFillerPitch(int channelIndex, int totalChannels)
{
    // Divide visible range into sections for each channel
    int visibleRange = MaxPitch - MinPitch;
    int sectionHeight = visibleRange / Math.Max(totalChannels, 1);
    
    // Place each channel in its own section from top
    // channelIndex 0 (Soprano) -> highest section
    // channelIndex 3 (Bass) -> lowest section
    int sectionMidpoint = MaxPitch - (channelIndex * sectionHeight) - (sectionHeight / 2);
    
    return Math.Clamp(sectionMidpoint, MinPitch, MaxPitch);
}
```

**Vertical Distribution**:
- Soprano (Ch 0): Top section
- Alto (Ch 1): Upper-middle section
- Tenor (Ch 2): Lower-middle section  
- Bass (Ch 3): Bottom section

Provides clear vertical separation when no notes exist to establish context.

## Visual Result

### Before
- All fillers/rests at Middle C (pitch 60)
- No visual continuity with notes
- Hard to associate gaps with note sequences

### After
- **With preceding note**: Filler appears at same pitch ? clear continuation
- **Without preceding note**: Filler in channel's designated vertical section ? still clear
- **1px stroke**: Minimal visual weight, easier to distinguish from notes

## Examples

### Scenario 1: Gap After Note
```
Measure: [Note(C5)]---[Gap]---[Note(D5)]
          Pitch=72     Pitch=72  Pitch=74
                       ?
                       Uses C5's pitch (72)
```

### Scenario 2: Measure Starts with Gap
```
Measure: [Gap]---[Note(E4)]
          Soprano Ch ? Uses calculated pitch ~84 (high section)
          Bass Ch    ? Uses calculated pitch ~36 (low section)
```

### Scenario 3: Rests Follow Notes
```
Measure: [Note(G4)]---[Rest]---[Note(A4)]
          Pitch=67     Pitch=67  Pitch=69
                       ?
                       Rest also uses G4's pitch (67)
```

## Code Changes

### Tracking Last Note Pitch
```csharp
int? lastNotePitch = null; // Track the last note's pitch for filler placement

foreach (var evt in allEvents)
{
    // When processing a note, update the tracker
    if (evt is ZyNote note)
    {
        lastNotePitch = note.Pitch;
        // ... add note visual
    }
    
    // When creating fillers/rests, use the pitch
    int fillerPitch = lastNotePitch ?? GetDefaultFillerPitch(channelMeta.ChannelIndex, voiceChannels.Count);
}
```

### Applied To
1. **Gap fillers** (before events)
2. **End fillers** (after last event)
3. **Rests** (both regular and artifact)

## Benefits

### Visual Continuity
- Fillers maintain pitch flow of note sequences
- Easy to see where notes "should be" but are missing
- Natural visual progression through time

### Channel Identification
- When no notes exist, channels still visually separated
- Color + vertical position = double encoding
- No overlap between empty channel bars

### Debugging
- Gaps immediately visible at note height
- Missing notes obvious (gap at expected pitch)
- Channel timing issues easy to spot

### User Experience
- Less visual clutter (1px stroke)
- Clear gap identification
- Intuitive vertical placement

## Files Modified
`ViewModels/PianoRollViewModel.cs`:
- Added `lastNotePitch` tracking in `LoadComposition()`
- Updated gap filler creation (3 locations)
- Updated rest rendering to use pitch tracking
- Added `GetDefaultFillerPitch()` helper method
- Changed all artifact stroke thickness to 1

Build successful ?
