# Cross-Measure Pitch Persistence Fix

## Problem Identified  
Rest in measure 4, channel 1 was at G#3 (pitch 56) when it should have used the pitch from preceding notes in earlier measures.

### Root Cause
The `lastNotePitch` variable was **declared inside the measure loop**, causing it to reset to `null` at the start of each measure. This meant:
- Measure 1 notes ? tracked locally
- **Measure 2-4 start with rest/gap** ? `lastNotePitch = null` (lost context from m.1)
- Falls back to look-ahead or tessitura ? **wrong placement**

## Solution
Move pitch tracking to **channel scope** instead of measure scope, so it persists across all measures in a channel.

### Code Changes

**OLD** (measure-scoped):
```csharp
foreach (var measure in Composition.Measures)
{
    // ... get channelBar
    
    int? lastNotePitch = null; // ? RESETS EVERY MEASURE
    
    foreach (var evt in allEvents)
    {
        if (evt is ZyNote note)
            lastNotePitch = note.Pitch;
    }
}
```

**NEW** (channel-scoped):
```csharp
foreach (var channelMeta in voiceChannels)
{
    // Track last note pitch across ALL measures in this channel
    int? channelLastNotePitch = null; // ? PERSISTS ACROSS MEASURES
    
    foreach (var measure in Composition.Measures)
    {
        // ... get channelBar
        
        foreach (var evt in allEvents)
        {
            if (evt is ZyNote note)
                channelLastNotePitch = note.Pitch; // ? UPDATES CHANNEL-WIDE
        }
    }
}
```

### Variable Rename
- `lastNotePitch` ? `channelLastNotePitch`
- Makes scope explicit and prevents confusion

## Updated Strategy

### Pitch Placement for Rests/Fillers
Now uses **true backward search** across measures:

**Priority 1 - Preceding Note (Cross-Measure)**:
- Uses `channelLastNotePitch` which tracks the last note across ALL previous measures
- If measure 3 had a note at C5, measure 4's leading rest uses C5
- ? **Solves the reported issue**

**Priority 2 - Following Note (Current Measure)**:
- If no preceding note exists in entire channel history
- Look ahead within current measure
- Uses `FindNextNotePitch()`

**Priority 3 - Tessitura Fallback**:
- If channel has no notes at all (before or after in current measure)
- Uses `GetTessitura()` for channel-specific default

## Example Scenarios

### Scenario 1: Rest in M.4 After Notes in M.1-3
```
Channel 1:
M.1: [Note(C4)][Note(D4)]
M.2: [Note(E4)]
M.3: [Note(F4)]
M.4: [Rest]---[Note(G4)]
      ?
      Uses F4's pitch (last note from M.3)
      channelLastNotePitch = 65 (F4)
```

**Before Fix**: Rest at G#3 (tessitura fallback)  
**After Fix**: Rest at F4 (last note in channel) ?

### Scenario 2: Gap at Start of M.2
```
Channel 2:
M.1: [Note(G3)][Note(A3)]
M.2: [Gap]---[Note(B3)]
      ?
      Uses A3's pitch (last note from M.1)
      channelLastNotePitch = 57 (A3)
```

### Scenario 3: Entire Channel Empty Until M.5
```
Channel 3:
M.1-4: [Empty/Fillers only]
M.5: [Note(D4)]

M.1-4 fillers:
- No preceding notes ? channelLastNotePitch = null
- Look ahead ? no notes in current measure
- Fall back ? GetTessitura() for channel 3
```

### Scenario 4: Notes Continue Across Measures
```
Channel 4:
M.1: [Note(C3)]
M.2: [Note(D3)]
M.3: [Rest]
M.4: [Rest]
M.5: [Note(E3)]

M.3 rest: uses D3 (from M.2)
M.4 rest: uses D3 (still persisted)
M.5 note: updates to E3
```

## Benefits

### Correct Behavior
- **Cross-measure continuity**: Rests/fillers remember pitch from previous measures
- **Musical coherence**: Visual placement reflects actual melodic context
- **No more tessitura fallback errors**: Only used when truly no notes exist

### Visual Improvement
- Gaps and rests appear at the last sounding pitch
- Clear visual line through measures
- Easier to see melodic structure

### Debugging
- Incomplete measures more obvious
- Missing notes stand out
- Channel activity visible even with gaps

## Implementation Details

### Scope Changes
- **Channel loop**: Declares `channelLastNotePitch`
- **Measure loop**: Uses (doesn't declare) `channelLastNotePitch`
- **Event processing**: Updates `channelLastNotePitch` when notes found

### Updated Locations (4 places)
1. **Gap fillers**: Use `channelLastNotePitch` for preceding check
2. **Notes**: Update `channelLastNotePitch` when encountered
3. **Rests**: Use `channelLastNotePitch` for preceding check
4. **End fillers**: Use `channelLastNotePitch` for preceding check

## Testing Recommendations
- [ ] Load composition with notes in M.1-3, rest in M.4 ? verify rest at M.3's last note pitch
- [ ] Channel with gaps between measures ? verify gaps use last note before gap
- [ ] Empty channel for several measures ? verify tessitura used
- [ ] Mixed scenario with notes, gaps, rests across many measures ? verify continuity

## Files Modified
- `ViewModels/PianoRollViewModel.cs`
  - Moved `lastNotePitch` declaration from measure to channel scope
  - Renamed to `channelLastNotePitch` for clarity
  - Updated all 4 references

Build successful ?

## Answer to Original Question
> "m.4 channel 1, The rest is at vertical G#3, why"

**Answer**: The rest was falling back to tessitura (G#3 for channel 1) because the pitch tracker was resetting at each measure. Now fixed - the rest will use the pitch of the last note from measures 1-3.
