# Meter Accent Dialog - Minimum Level Filtering Feature

**Date**: 2025-12-09  
**Status**: Implemented - Build Pending (app currently running)

---

## Overview

Added ability to filter accent bars by minimum accent level, with bars collapsing to remove gaps. Users can adjust the filter with Ctrl+scroll wheel, and must now press Shift+scroll wheel to adjust individual bar accent levels.

---

## Features Implemented

### 1. **Minimum Accent Level Filter**

- **Range**: 0-8 (matches 9-level accent system)
- **Default**: 0 (show all bars)
- **Behavior**: Bars below the minimum level are hidden and remaining bars collapse to remove gaps
- **Visual Indicator**: Header label shows current filter level

### 2. **Keyboard/Mouse Controls**

| Control | Action |
|---------|--------|
| **Ctrl + Scroll Wheel** | Adjust minimum accent level filter (0-8) |
| **Shift + Scroll Wheel** | Adjust accent level of individual bar (0-8) |
| **Q + Scroll Wheel** | Horizontal scrolling (unchanged) |

### 3. **Data Integrity**

- **Display**: Shows only filtered bars (collapsed layout)
- **Storage**: `GetBeatMap()` returns complete 256-position pattern
- **Editing**: Changes to visible bars update the underlying full pattern

---

## Implementation Details

### New Fields

```csharp
private readonly List<AccentBarViewModel> _allBars = new(); // Complete pattern (256 bars)
private int _minAccentLevelDisplayed = 0; // Filter level (0-8)
```

### Key Methods

#### `ApplyAccentFilter()`
Filters `_allBars` into `_accentBars` based on `_minAccentLevelDisplayed`:

```csharp
private void ApplyAccentFilter()
{
    _accentBars.Clear();
    int displayIndex = 0;
    
    for (int i = 0; i < _allBars.Count; i++)
    {
        var bar = _allBars[i];
        
        if (bar.Level >= _minAccentLevelDisplayed)
        {
            bar.CanvasLeft = displayIndex * BarWidth + _scrollOffset; // Collapse gaps
            _accentBars.Add(bar);
            displayIndex++;
        }
    }
    
    if (_accentBars.Count > 0)
    {
        _accentBars[_accentBars.Count - 1].IsLastBar = true;
    }
}
```

**Key Points**:
- `displayIndex` increments only for visible bars ? collapses gaps
- Canvas positions recalculated for contiguous layout
- Last visible bar flagged for delimiter highlighting

#### `RebuildAccentBars()`
Populates `_allBars` with complete 256-bar pattern, then calls `ApplyAccentFilter()`:

```csharp
private void RebuildAccentBars()
{
    int subdivisionsPerBeat = MaxSubdivisionDepth / Numerator;
    int totalPositions = MaxSubdivisionDepth; // Always 256
    
    _allBars.Clear();
    _accentBars.Clear();
    
    // Build complete pattern
    if (_selectedInterpretation != null)
    {
        var pattern = _selectedInterpretation.BeatPattern;
        var expandedPattern = ExpandPatternToSubdivisions(pattern, Numerator, subdivisionsPerBeat);
        
        for (int i = 0; i < totalPositions; i++)
        {
            int level = i < expandedPattern.Length ? expandedPattern[i] : 0;
            var bar = new AccentBarViewModel(i + 1, level, 0);
            bar.IsLastBar = (i == totalPositions - 1);
            _allBars.Add(bar);
        }
    }
    
    ApplyAccentFilter(); // Show filtered view
    // ...
}
```

#### `OnBarMouseWheel()`
Handles three modes based on modifier keys:

```csharp
private void OnBarMouseWheel(object sender, MouseWheelEventArgs e)
{
    // Ctrl+scroll: adjust minimum accent level filter
    if (Keyboard.Modifiers == ModifierKeys.Control)
    {
        int delta = e.Delta > 0 ? 1 : -1;
        int newMin = Math.Clamp(_minAccentLevelDisplayed + delta, 0, 8);
        
        if (newMin != _minAccentLevelDisplayed)
        {
            _minAccentLevelDisplayed = newMin;
            ApplyAccentFilter();
            UpdateMinAccentFilterLabel();
        }
        
        e.Handled = true;
        return;
    }
    
    // Q key: horizontal scrolling mode
    if (Keyboard.IsKeyDown(Key.Q))
    {
        _scrollOffset += e.Delta > 0 ? 20 : -20;
        UpdateBarPositions();
        e.Handled = true;
        return;
    }
    
    // Shift+scroll: adjust accent level of individual bar
    if (Keyboard.Modifiers == ModifierKeys.Shift)
    {
        if (sender is FrameworkElement element && element.DataContext is AccentBarViewModel bar)
        {
            if (e.Delta > 0)
                bar.Level = (bar.Level + 1) % 9;
            else
                bar.Level = (bar.Level + 8) % 9;

            e.Handled = true;
        }
    }
}
```

**Priority Order**:
1. Ctrl (filter adjustment) - highest priority
2. Q (horizontal scroll)
3. Shift (bar level adjustment)
4. No modifier - no action (prevents accidental changes)

#### `GetBeatMap()`
Returns complete pattern from `_allBars`:

```csharp
public BeatMap GetBeatMap()
{
    var sig = GetTimeSignature();
    var beatMap = new BeatMap(sig);
    
    // Return complete pattern from _allBars (not filtered _accentBars)
    var accents = _allBars.Select(b => (double)b.Level / 8.0).ToArray();
    beatMap.SetAccents(MaxSubdivisionDepth, accents);
    
    return beatMap;
}
```

**Critical**: Uses `_allBars` to preserve hidden bars when saving.

#### `UpdateMinAccentFilterLabel()`
Updates header label to show current filter:

```csharp
private void UpdateMinAccentFilterLabel()
{
    if (FindName("MinAccentFilterLabel") is TextBlock label)
    {
        label.Text = $"Filter: Min Level {_minAccentLevelDisplayed} (Ctrl+Scroll)";
    }
}
```

### XAML Changes

Added filter indicator to header:

```xaml
<StackPanel Grid.Row="0" Orientation="Horizontal" Margin="0,0,0,8" Height="24">
    <TextBlock Text="Accent Map" FontWeight="SemiBold" VerticalAlignment="Center" />
    <TextBlock x:Name="ActiveBarPositionLabel" ... Visibility="Collapsed" />
    <TextBlock x:Name="NoteSymbolLabel" ... Visibility="Collapsed" />
    <TextBlock x:Name="MinAccentFilterLabel" Margin="24,0,0,0"
               Foreground="#FFAAAAAA" FontSize="11" VerticalAlignment="Center"
               Text="Filter: Min Level 0 (Ctrl+Scroll)" />
</StackPanel>
```

---

## Usage Examples

### Example 1: Filter to Show Only Strong Accents

1. Load a 4/4 meter with full 256-bar pattern
2. Hold **Ctrl** and **scroll up** several times
3. Label updates: "Filter: Min Level 5"
4. Only bars with accent level ? 5 are shown (collapsed layout)
5. Count of visible bars: ~8-16 (downbeat + strong metric positions)

### Example 2: Edit Visible Bars

1. Set filter to "Min Level 3" (Ctrl+scroll)
2. Hover over a visible bar
3. Hold **Shift** and **scroll up** to increase its accent level
4. Bar color changes to reflect new level
5. Save dialog ? complete 256-bar pattern saved (including hidden bars)

### Example 3: View Progression

**Filter Level 0** (all bars):
- 256 bars visible
- Continuous metric hierarchy: levels 0-8

**Filter Level 3** (medium filter):
- ~32 bars visible (collapsed)
- Shows eighth-note grid + stronger accents

**Filter Level 6** (strong filter):
- ~4 bars visible (collapsed)
- Shows only quarter-note + downbeat accents

---

## Benefits

### 1. **Simplified Viewing**
- At full resolution (256 bars), screen gets cluttered
- Filtering to level 4-6 shows clear metric skeleton
- Easier to see phrase structure and primary accents

### 2. **Non-Destructive Editing**
- Hidden bars retain their accent levels
- Can toggle filter back to 0 to see all detail
- Edit workflow: filter ? adjust visible bars ? unfilter to verify

### 3. **Flexible Workflow**
- Quick overview: Filter to level 5-6
- Detailed editing: Filter to level 0-2
- Proof-checking: Toggle between filtered/unfiltered

### 4. **Performance**
- WPF only renders visible bars
- Reduced visual complexity ? smoother scrolling
- Large time signatures (7/4, 11/8) remain manageable

---

## Files Modified

1. **`Views/MeterAccentDialog.xaml.cs`**:
   - Added `_allBars` and `_minAccentLevelDisplayed` fields
   - Added `ApplyAccentFilter()` method
   - Updated `RebuildAccentBars()` to populate `_allBars`
   - Updated `OnBarMouseWheel()` for Ctrl/Shift key handling
   - Updated `GetBeatMap()` to use `_allBars`
   - Updated `InitializeFromExisting()` for filtering
   - Added `UpdateMinAccentFilterLabel()` method
   - Added `using System.Windows.Controls;`

2. **`Views/MeterAccentDialog.xaml`**:
   - Added `MinAccentFilterLabel` TextBlock to header

---

## Testing Checklist

- [ ] Build successful (currently blocked by running app)
- [ ] Ctrl+scroll wheel adjusts filter level (0-8)
- [ ] Filter label updates to show current level
- [ ] Bars below filter threshold are hidden
- [ ] Visible bars collapse (no gaps)
- [ ] Shift+scroll wheel adjusts individual bar level
- [ ] Q+scroll wheel still performs horizontal scrolling
- [ ] Scroll wheel with no modifier does nothing
- [ ] `GetBeatMap()` returns complete 256-bar pattern
- [ ] Loading existing composition preserves hidden bars
- [ ] Filter works with all time signatures (4/4, 3/4, 7/8, etc.)
- [ ] Last visible bar shows white delimiter
- [ ] Position display shows correct 1-indexed position
- [ ] Reset button rebuilds pattern and respects filter

---

## Design Decisions

### Why Collapse vs. Hide?

**Collapse (Implemented)**:
- Visible bars are contiguous
- Easier to scroll through filtered view
- Clearer visual structure

**Hide (Not Implemented)**:
- Would maintain original spacing
- Hard to see relationships between widely-spaced bars
- Defeats purpose of filtering

### Why Ctrl for Filter, Shift for Edit?

**Rationale**:
- **Ctrl** = view-level operation (doesn't change data)
- **Shift** = data-level operation (modifies accent values)
- Prevents accidental edits when scrolling
- Standard convention: Shift enhances primary action

### Why Not Button UI for Filter?

**Advantages of Scroll Wheel**:
- Fast, smooth adjustment (0-8 in ~2 seconds)
- Non-modal (doesn't interrupt workflow)
- Consistent with other scroll-based controls

**Disadvantages**:
- Less discoverable than buttons
- Requires label to indicate feature

**Solution**: Added prominent label showing shortcut

---

## Future Enhancements

### 1. **Filter Presets**
Add buttons for common filter levels:
- "All" ? Level 0
- "Skeleton" ? Level 5
- "Primary" ? Level 7

### 2. **Visual Filter Indicator**
Show color gradient or bar chart representing which levels are visible.

### 3. **Filter by Range**
Allow filtering to show only bars within a range (e.g., levels 3-6).

### 4. **Zoom to Fit**
Auto-adjust BarWidth when filtered view has few bars (spread them out for easier editing).

### 5. **Filter Persistence**
Remember last filter level per time signature or per composition.

---

**End of Document**

*Filtering feature complete. Builds pending (close running application and rebuild).*
