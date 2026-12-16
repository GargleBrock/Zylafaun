# Rest and Artifact Unified Placement Strategy

## Confirmation
Rest vertical placement **already follows** the same three-tier rules as filler artifacts. This was implemented in the previous update.

## Implementation

### All Non-Note Events Use Same Logic

Both **rests** (User/Generated and Artifact) and **filler artifacts** (ZyFiller) use identical three-tier placement:

```csharp
// Determine pitch using three-tier strategy
int pitch;
if (lastNotePitch.HasValue)
{
    pitch = lastNotePitch.Value;  // Priority 1: Preceding note
}
else
{
    int? nextNotePitch = FindNextNotePitch(allEvents, eventIndex);
    pitch = nextNotePitch ?? GetTessitura(channelMeta.ChannelIndex, voiceChannels.Count);
    // Priority 2: Following note
    // Priority 3: Tessitura fallback
}
```

### Applied To

1. **Gap Fillers (ZyFiller)** - between events
2. **End Fillers (ZyFiller)** - after last event  
3. **Regular Rests** - User/Generated source
4. **Artifact Rests** - Artifact source

### Visual Result

All non-note events in a channel bar appear at contextually appropriate pitches:

| Event Type | Visual Style | Pitch Placement |
|------------|--------------|-----------------|
| Note | Solid color fill, no stroke | Actual pitch |
| Regular Rest | White fill, no stroke | 3-tier: preceding ? following ? tessitura |
| Artifact Rest | Transparent + channel color stroke | 3-tier: preceding ? following ? tessitura |
| Gap Filler | Transparent + channel color stroke | 3-tier: preceding ? following ? tessitura |
| End Filler | Transparent + channel color stroke | 2-tier: preceding ? tessitura |

### Benefits of Unified Strategy

#### Consistency
- All non-note events use same placement logic
- No special cases to remember
- Predictable vertical positioning

#### Visual Continuity
- Rests appear where notes "were" or "will be"
- Gaps show expected melodic position
- Natural flow through time

#### Musical Intelligence
- Reflects actual melodic context
- Both silence (rests) and undefined time (fillers) relate to pitch content
- Easy to identify melodic gaps vs. intentional rests

#### Debugging
- Incomplete measures obvious (fillers at note pitch)
- Missing rests obvious (gap where rest should be)
- Clear distinction between intentional (rest) and structural (filler) silence

## Code Location

**File**: `ViewModels/PianoRollViewModel.cs`  
**Method**: `LoadComposition()`  
**Lines**: ~295-305 (rest placement), ~235-252 (gap filler placement), ~350-358 (end filler placement)

## Examples

### Regular Rest After Note
```
Measure: [Note(G4)]---[Rest(User)]---[Note(A4)]
          Pitch=67     Pitch=67         Pitch=69
                       ?
                       Uses preceding note (G4)
```

### Artifact Rest with Look-Ahead
```
Measure: [ArtifactRest]---[Note(C5)]---[Note(D5)]
          ?                Pitch=72      Pitch=74
          No preceding note
          ? Looks ahead, finds C5
          ? Uses C5's pitch (72)
```

### Gap Filler in Empty Measure
```
Measure: [Gap/Filler (entire measure)]
          ?
          No notes before or after
          ? Uses GetTessitura()
             Soprano: ~84
             Bass: ~36
```

### Mixed Scenario
```
Measure: [Note(D4)]---[Rest]---[Gap]---[Note(E4)]
          Pitch=62     P=62     P=62     Pitch=64
          ?            ?        ?
          Sets         Uses     Uses
          lastNotePitch preceding preceding
```

## Status

? **Already Implemented**  
? **Rests use three-tier placement**  
? **Artifacts use three-tier placement**  
? **Unified strategy across all non-note events**  
? **Build successful**

No code changes needed - this is a documentation update confirming existing behavior.
