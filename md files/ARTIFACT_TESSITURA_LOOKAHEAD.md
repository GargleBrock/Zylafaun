# Artifact Tessitura and Look-Ahead Placement

## Overview
Implemented intelligent pitch placement for artifacts using a three-tier strategy: preceding note ? following note ? tessitura fallback.

## Implementation

### 1. Priority System for Artifact Placement

**First Priority - Preceding Note**:
- If a note exists before the artifact in the measure, use its pitch
- Provides natural visual continuation
- Most common case

**Second Priority - Following Note (Look-Ahead)**:
- If no preceding note exists, look ahead for the next note
- Use the pitch of the first following note in the measure
- Anticipates where the melody is heading

**Third Priority - GetTessitura() Fallback**:
- If no notes exist in the entire channel bar (neither before nor after)
- Use channel-specific tessitura calculation
- Distributes channels vertically across the visible range

### 2. Added `FindNextNotePitch()` Method

```csharp
private int? FindNextNotePitch(List<ChannelEvent> events, int currentIndex)
{
    for (int i = currentIndex; i < events.Count; i++)
    {
        if (events[i] is ZyNote note)
        {
            return note.Pitch;
        }
    }
    return null;
}
```

**Purpose**: Searches forward from current position to find first note  
**Returns**: Pitch of next note, or null if no notes follow  
**Usage**: Called when artifact has no preceding note

###3. Renamed Method: `GetTessitura()`

Previously `GetDefaultFillerPitch()`, renamed to reflect musical terminology:
- **Tessitura**: The range within which most notes of a vocal part fall
- More accurate term for channel-specific pitch placement

**Algorithm** (unchanged):
```csharp
private int GetTessitura(int channelIndex, int totalChannels)
{
    int visibleRange = MaxPitch - MinPitch;
    int sectionHeight = visibleRange / totalChannels;
    int sectionMidpoint = MaxPitch - (channelIndex * sectionHeight) - (sectionHeight / 2);
    return Math.Clamp(sectionMidpoint, MinPitch, MaxPitch);
}
```

### 4. Updated Placement Logic

**Gap Fillers** (between events):
```csharp
int fillerPitch;
if (lastNotePitch.HasValue)
{
    fillerPitch = lastNotePitch.Value;  // Use preceding note
}
else
{
    int? nextNotePitch = FindNextNotePitch(allEvents, eventIndex);
    fillerPitch = nextNotePitch ?? GetTessitura(channelMeta.ChannelIndex, voiceChannels.Count);
}
```

**Rests** (same three-tier logic):
- Both regular (User/Generated) and artifact rests use the three-tier system
- **Priority 1**: Use preceding note pitch if available
- **Priority 2**: Look ahead for following note if no preceding note
- **Priority 3**: Fall back to GetTessitura() if no notes exist
- Ensures consistent vertical placement with filler artifacts

**End Fillers** (after last event):
- Only uses preceding note or tessitura
- No look-ahead needed (already at end of measure)

### 5. Event Index Tracking

Added `eventIndex` counter to enable look-ahead:
```csharp
int eventIndex = 0;
foreach (var evt in allEvents)
{
    // ... use eventIndex for FindNextNotePitch()
    eventIndex++; // Increment after each event
}
```

## Scenarios

### Scenario 1: Normal Case (Preceding Note Exists)
```
Measure: [Note(D5)]---[Gap]---[Note(E5)]
          ?           ?
          Updates     Uses D5's pitch (74)
          lastNotePitch
```

### Scenario 2: Gap at Measure Start (Look-Ahead)
```
Measure: [Gap]---[Note(C4)]---[Note(D4)]
          ?       ?
          Looks   Finds C4
          ahead   
          ? Gap uses C4's pitch (60)
```

### Scenario 3: No Notes in Measure (Tessitura)
```
Measure: [Gap fill_entire_measure_____________________]
          ?
          No notes before or after
          ? Uses GetTessitura()
             Soprano Ch: ~84 (high section)
             Bass Ch: ~36 (low section)
```

### Scenario 4: End Filler
```
Measure: [Note(A4)]---[Gap at end]
          ?           ?
          Updates     Uses A4's pitch (69)
          lastNotePitch
          (no look-ahead needed)
```

## Benefits

### Contextual Awareness
- Artifacts "know" where they fit melodically
- Uses available musical context intelligently
- Gracefully degrades when no context exists

### Visual Continuity
- **Preceding note**: Natural continuation of melody
- **Following note**: Anticipates upcoming pitch
- **Tessitura**: Maintains channel separation

### Musical Intelligence
- Reflects actual melodic movement
- Makes incomplete measures easier to analyze
- Helps identify missing vs. misplaced events

### User Experience
- Gaps appear where notes "should be"
- Empty measures still show channel identity
- Clear visual distinction between channels

## Implementation Details

### Modified Functions
1. `LoadComposition()`:
   - Added `eventIndex` tracking
   - Updated gap filler creation (3-tier logic)
   - Updated rest rendering (3-tier logic)
   - End filler uses 2-tier logic (no look-ahead)

2. `FindNextNotePitch()`:
   - New helper method
   - Linear search forward through events
   - Returns first note pitch or null

3. `GetTessitura()`:
   - Renamed from `GetDefaultFillerPitch()`
   - Functionality unchanged
   - Better reflects purpose

## Files Modified
- `ViewModels/PianoRollViewModel.cs`

## Changes Summary
- Added `FindNextNotePitch()` method for look-ahead
- Renamed `GetDefaultFillerPitch()` to `GetTessitura()`
- Implemented 3-tier placement: preceding ? following ? tessitura
- Added `eventIndex` tracking for look-ahead context
- Updated all artifact/rest placement logic

Build successful ?
