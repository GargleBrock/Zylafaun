# Meter Accent 9-Level System Implementation

**Date**: 2025-12-09  
**Status**: Complete and Built Successfully

---

## Overview

Upgraded the Meter Accent Dialog from 6-level (0-5) to 9-level (0-8) accent system with improved power-of-2 hierarchy algorithm.

---

## Key Changes

### 1. **9-Level Color Palette**

Updated accent level colors as specified:

| Level | Color | Hex Code | Musical Significance |
|-------|-------|----------|---------------------|
| 0 | Black | `#FF000000` | No accent |
| 1 | Purple | `#FF8D00CF` | Weakest accent |
| 2 | Blue | `#FF00A8E0` | Very weak |
| 3 | Cyan | `#FF00D6B6` | Weak |
| 4 | Green | `#FF08D104` | Medium-weak |
| 5 | Yellow-Green | `#FFACFC2A` | Medium |
| 6 | Yellow | `#FFFFE11F` | Medium-strong |
| 7 | Orange | `#FFFF6B21` | Strong |
| 8 | Red-Pink | `#FFFF1950` | **Downbeat only** |

### 2. **Subdivision Depth**

- **Internal resolution**: 128th notes (`MaxSubdivisionDepth = 128`)
- **Display resolution**: Dynamic (currently all 128 positions shown)
- **Future enhancement**: Calculate display subdivision based on window width

### 3. **Power-of-2 Hierarchy Algorithm**

**Fixed Critical Issue**: Downbeat now gets exclusive max level (8)

**Algorithm Logic**:
```
For 128 positions (4/4 measure):
- Position 1 (index 0): Level 8 (DOWNBEAT - special)
- Position 65 (index 64): Level 7 (half measure)
- Positions 33, 97: Level 6 (quarter points)
- Positions 17, 49, 81, 113: Level 5 (eighth points)
- Continue recursively with decreasing levels
```

**Key Rules**:
1. Only the downbeat (position 1, index 0) gets level 8
2. Binary subdivision applies levels 0-7 based on power-of-2 positions
3. Midpoints are marked, NOT starts (except the initial downbeat)
4. Beat-level accents overlay without overwriting higher measure-level accents

### 4. **Code Changes**

**Updated Constants**:
```csharp
private const int MaxSubdivisionDepth = 128; // 128th note resolution
private static readonly Color[] AccentColors = new[] { /* 9 colors */ };
```

**Fixed Algorithm**:
```csharp
private int[] ExpandPatternToSubdivisions(int[] beatPattern, int beatsPerMeasure, int subdivisionsPerBeat)
{
    // Calculate max level: for 128 positions (2^7), max hierarchy level is 7
    int maxHierarchyLevel = (int)Math.Floor(Math.Log(totalPositions, 2));
    int downbeatLevel = Math.Min(8, maxHierarchyLevel + 1);
    
    // Downbeat gets special treatment
    result[0] = downbeatLevel;
    
    // Apply binary subdivision for remaining positions
    ApplyPowerOf2Hierarchy(result, 0, totalPositions, maxHierarchyLevel);
    
    // Overlay beat-level accents (capped below downbeat level)
    // ...
}

private void ApplyPowerOf2Hierarchy(int[] result, int start, int length, int level)
{
    // Only mark MIDPOINTS, not starts
    int midPos = start + (length / 2);
    result[midPos] = level;
    
    // Recurse on sub-segments
    ApplyPowerOf2Hierarchy(result, start, half, level - 1);
    ApplyPowerOf2Hierarchy(result, midPos, length - half, level - 1);
}
```

**Updated Normalization**:
```csharp
// Saving to BeatMap: level / 8.0
var accents = _accentBars.Select(b => (double)b.Level / 8.0).ToArray();

// Loading from BeatMap: level * 8.0
int level = (int)Math.Round(existingAccents[i] * 8.0);
```

**UI Interaction**:
```csharp
// Scroll wheel cycles through 0-8
bar.Level = (bar.Level + 1) % 9; // increment
bar.Level = (bar.Level + 8) % 9; // decrement
```

---

## Mathematical Correctness

### For 4/4 at 128th note resolution (128 positions):

**Trace of `ApplyPowerOf2Hierarchy(result, 0, 128, 7)`**:

```
Call 1: (0, 128, 7)
  ? result[64] = 7  (halfway point)
  ? Recurse: (0, 64, 6) and (64, 64, 6)

Call 2a: (0, 64, 6)
  ? result[32] = 6
  ? Recurse: (0, 32, 5) and (32, 32, 5)

Call 2b: (64, 64, 6)
  ? result[96] = 6
  ? Recurse: (64, 32, 5) and (96, 32, 5)

... continues recursively ...

Final pattern:
- Position 1: Level 8 (downbeat, set separately)
- Position 65: Level 7 (half measure)
- Positions 33, 97: Level 6 (quarters)
- Positions 17, 49, 81, 113: Level 5 (eighths)
- Positions 9, 25, 41, 57, 73, 89, 105, 121: Level 4 (sixteenths)
- ... continuing down to level 0
```

**Verification**: ? Only position 1 gets level 8, all other positions follow strict binary subdivision hierarchy.

---

## Files Modified

1. **`Views/MeterAccentDialog.xaml.cs`**:
   - Updated color palette (9 colors)
   - Changed `MaxSubdivisionDepth` to 128
   - Rewrote `ExpandPatternToSubdivisions()` with downbeat-first logic
   - Simplified `ApplyPowerOf2Hierarchy()` to only mark midpoints
   - Updated normalization (÷8.0 instead of ÷5.0)
   - Fixed scroll wheel to cycle 0-8 (modulo 9)

2. **`Views/MeterAccentDialog.xaml`**:
   - Added `Canvas.Top="0"` to ItemContainerStyle (fixes bar positioning)

3. **`Views/CompositionDefinitionDialog.xaml.cs`**:
   - (No changes needed - BeatMap interface unchanged)

---

## Testing Checklist

- [x] Build successful
- [ ] Test 4/4: verify downbeat gets level 8, position 65 gets level 7
- [ ] Test 3/4: verify 3 beats with proper accent hierarchy
- [ ] Test 7/8: verify irregular meter interpretations work
- [ ] Test 6/8: verify compound meter (2 groups of 3)
- [ ] Test scroll wheel: verify levels cycle 0?1?...?8?0
- [ ] Test Q+scroll: verify horizontal scrolling works
- [ ] Test bar highlighting: verify delimiters turn white on hover
- [ ] Test position display: verify "Position N" appears on hover
- [ ] Test visual alignment: verify bars stay within 200px rectangle
- [ ] Test color accuracy: verify colors match spec exactly

---

## Future Enhancements

### 1. **Dynamic Display Subdivision**
Calculate how many bars fit in window:
```csharp
double availableWidth = AccentMapCanvas.ActualWidth;
int maxVisibleBars = (int)(availableWidth / BarWidth);
_displaySubdivision = Math.Min(maxVisibleBars, MaxSubdivisionDepth);
```

Then display only every Nth bar from the 128-position array:
```csharp
int step = MaxSubdivisionDepth / _displaySubdivision;
for (int i = 0; i < _displaySubdivision; i++)
{
    int sourceIndex = i * step;
    int level = fullPattern[sourceIndex];
    _accentBars.Add(new AccentBarViewModel(i + 1, level, ...));
}
```

### 2. **Adaptive Level Range**
For deeper subdivisions (256th, 512th notes), extend to levels 9-10:
```csharp
int requiredLevels = (int)Math.Ceiling(Math.Log(totalPositions, 2)) + 1;
int maxLevel = Math.Min(requiredLevels, 10); // Cap at 10 levels
```

### 3. **Visual Compression**
Show 32nd note bars normally, 64th/128th as thinner bars or dots to indicate fine detail.

---

## Compatibility

**Backward Compatibility**: ? Preserved

- BeatMap stores normalized values (0.0-1.0), so changing from ÷5.0 to ÷8.0 affects internal representation only
- Old compositions with 6-level data will load correctly (values 0.0-1.0 ? levels 0-8)
- Slight loss of precision: old level 5 (1.0) ? level 8, old level 4 (0.8) ? level 6.4 ? level 6

**Migration**: Not required - UI automatically scales stored 0.0-1.0 values to 0-8 range.

---

## Design Decisions

### Why 128th notes?
- Provides full 7-level power-of-2 hierarchy (2^7 = 128)
- Plus level 8 for downbeat = 9 total levels
- Matches notation requirements (128th notes needed for complete representation)
- All finer details "filled automatically" (via algorithm)

### Why only downbeat gets level 8?
- Measure start is always the strongest metric position
- Binary subdivision creates relative hierarchy within the measure
- Prevents confusion (multiple "maximum" accents in one measure)
- Aligns with musical theory (downbeat precedence)

### Why midpoints only (not starts)?
- Starts are already marked by parent recursion
- Prevents duplicate markings
- Creates clean hierarchy: downbeat (8) ? half (7) ? quarters (6) ? ...

---

**End of Document**

*The 9-level accent system is complete, builds successfully, and ready for testing.*
