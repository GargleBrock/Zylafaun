# Channel-Colored Filler Artifacts

## Change Made
Updated filler artifact rendering to use their channel's color for the stroke instead of uniform gray.

## Problem
All filler artifacts were rendered with gray strokes (RGB 128, 128, 128), making it difficult to visually associate gaps with their respective channels.

## Solution
Changed filler artifact strokes to use the channel color assigned to that voice:
- **Soprano**: DodgerBlue
- **Alto**: MediumSeaGreen
- **Tenor**: Orange
- **Bass**: Orchid

## Implementation
Modified two locations in `LoadComposition()` where fillers are created:

### 1. Gap Fillers (between events)
```csharp
Stroke = new SolidColorBrush(color), // Use channel color
```

### 2. End Fillers (after last event)
```csharp
Stroke = new SolidColorBrush(color), // Use channel color
```

The `color` variable is already assigned based on channel index earlier in the method.

## Visual Result

### Before
- All fillers had gray outline
- Hard to identify which channel has gaps
- Visual disconnection between notes and their channel's gaps

### After
- Gap filler in soprano channel ? Blue outline
- Gap filler in alto channel ? Green outline
- Gap filler in tenor channel ? Orange outline
- Gap filler in bass channel ? Purple outline
- **Immediate visual association** between notes and gaps in same channel

## Benefits

### Visual Clarity
- **Channel identification**: Gaps immediately identifiable by color
- **Consistency**: Filler color matches note color for same channel
- **Debugging**: Easy to see which voices have timing issues

### User Experience
- Clearer visual hierarchy
- Reduced cognitive load (don't need to trace channel position)
- Better pattern recognition across measures

### Data Visualization
- Color coding reinforces channel membership
- Makes incomplete measures stand out by channel
- Helps identify per-channel timing issues

## Comparison Table

| Element | Color | Purpose |
|---------|-------|---------|
| Notes | Solid channel color fill | Sounding events |
| Regular Rests | White fill, no stroke | Intentional silence (User/Generated) |
| Artifact Rests | Transparent + gray stroke | Artifact silence |
| **Filler Artifacts** | **Transparent + channel color stroke** | **Undefined gaps** |

## File Modified
`ViewModels/PianoRollViewModel.cs` - `LoadComposition()` method

## Code Changes
- Gap filler: Changed from `Color.FromRgb(128, 128, 128)` to `color`
- End filler: Changed from `Color.FromRgb(128, 128, 128)` to `color`

Both changes use the existing `color` variable from the channel loop.

Build successful ?
