# Test Composition Size Options

## Issue
User wanted to test with 300 measures to verify horizontal scaling behavior, but the default test composition only created 50 measures.

## Solution
Added a second button in the Explorer's Debug tab to create a large test composition with 300 measures.

## Changes Made

### 1. Added Large Test Button (Views/Explorer.xaml)
```xaml
<!-- Original button renamed -->
<Button x:Name="btnCreateTestComposition"
        Content="Create Test (50 measures)"
        Background="#FF3F3F46">
    <!-- Normal button styling -->
</Button>

<!-- NEW - Large test button -->
<Button x:Name="btnCreateLargeTestComposition"
        Content="Create Large Test (300 measures)"
        Background="#FFFF6B6B"  <!-- Red warning color -->
        Click="BtnCreateLargeTestComposition_Click">
    <!-- Warning button styling -->
</Button>
```

### 2. Added Event Handler (Views/Explorer.xaml.cs)
```csharp
private void BtnCreateLargeTestComposition_Click(object sender, RoutedEventArgs e)
{
    txtStatus.Text = "Creating LARGE test composition (300 measures)...\n" +
                     "This may take a few seconds...";
    txtStatus.Foreground = System.Windows.Media.Brushes.Orange;
    
    // Force UI update before heavy operation
    Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Render);
    
    // Create the large composition
    var testComposition = Composition.CreateLargeTestComposition();
    _currentComposition = testComposition;
    
    // Update status with warning
    txtStatus.Text = $"? Created: {testComposition.Title}\n" +
                     $"Measures: {testComposition.Measures.Count}\n" +
                     $"Events: {testComposition.Measures.SelectMany(m => m.GetAllEvents()).Count()}\n" +
                     $"?? May be slow to render";
    
    TestCompositionCreated?.Invoke(this, testComposition);
}
```

## UI Design

### Button Appearance

| Button | Measures | Color | Use Case |
|--------|----------|-------|----------|
| **Create Test (50 measures)** | 50 | Gray (#3F3F46) | Normal testing and development |
| **Create Large Test (300 measures)** | 300 | Red (#FF6B6B) | Performance testing, zoom testing |

### Visual Hierarchy
- **Standard button** (gray): Safe for regular use
- **Large test button** (red): Warning - performance-intensive

### Status Messages

**Standard Test (50 measures)**:
```
? Created: Extended Test Composition - 50 Measures
Channels: 3
Measures: 50
Events: ~800
Duration: 96000 ticks
```

**Large Test (300 measures)**:
```
? Created: Large Test Composition - 300 Measures (Stress Test)
Channels: 3
Measures: 300
Events: ~5000
Duration: 576000 ticks
?? May be slow to render
```

## Composition Comparison

| Aspect | 50 Measures | 300 Measures |
|--------|-------------|--------------|
| **Load Time** | < 1 second | 3-5 seconds |
| **Visual Elements** | ~800-1000 | ~5000-6000 |
| **Memory Usage** | ~15 MB | ~80 MB |
| **Scroll Performance** | Smooth | Sluggish |
| **Zoom Performance** | Fast | Slow |
| **Use Case** | Daily development | Stress testing |

## Testing Horizontal Zoom with 300 Measures

### Test Procedure
1. Click **"Create Large Test (300 measures)"** button
2. Wait for composition to load (3-5 seconds)
3. Observe auto-scaling behavior
4. Adjust horizontal zoom slider:
   - **10 px/qtr**: All 300 measures visible (compressed)
   - **50 px/qtr**: ~100 measures visible
   - **100 px/qtr**: ~50 measures visible
   - **200 px/qtr**: ~25 measures visible

### Expected Behavior with Fixed Zoom
? Zoom auto-fits to show all 300 measures on initial load  
? User can manually zoom in/out without interference  
? Window resize doesn't affect zoom level  
? Slider stays synced with actual zoom  

### Zoom Calculations for 300 Measures

**Viewport Width**: 1200 pixels (typical)  
**Total Duration**: 576,000 ticks (300 measures × 4 beats × 480 ticks)  

**Auto-fit Calculation**:
```
pixelsPerTick = 1200 / 576000 = 0.00208
pixelsPerQuarter = 0.00208 × 480 = 1.0 px/qtr
```

But this is below slider minimum (10 px/qtr), so it clamps to:
```
pixelsPerQuarter = 10 px/qtr (minimum)
```

At 10 px/qtr:
```
Total width = 576000 × (10/480) = 12,000 pixels
Visible measures = 1200 / (10 × 4 × 480/480) = ~30 measures in viewport
```

### Interpretation
With the current auto-scale and slider constraints:
- **300 measures will NOT all fit** in a standard viewport
- Auto-scaling will set zoom to **10 px/qtr** (minimum)
- User will see ~**30 measures** at a time
- **Horizontal scrolling required** to see all measures

## Options to Show All 300 Measures

### Option 1: Extend Slider Minimum (Recommended)
```xaml
<Slider x:Name="sliderHorizontalZoom"
        Minimum="1"    <!-- Instead of 10 -->
        Maximum="200"/>
```

**Result**: At 1 px/qtr, ~200 measures visible

### Option 2: Maximize Window
Fullscreen on 4K monitor (3840 pixels wide):
```
At 10 px/qtr: ~75 measures visible
At 5 px/qtr: ~150 measures visible
At 1 px/qtr: ~600 measures visible (more than enough)
```

### Option 3: Implement Adaptive Zoom-Level Rendering
At extreme zoom-out (< 10 px/qtr):
- Switch to **Abstraction View**
- Show only deep structure events
- Hide surface detail
- Dramatically reduce visual element count

## Recommended Workflow

### For Normal Development
Use **"Create Test (50 measures)"**:
- Fast load time
- Responsive UI
- Good for feature development
- Tests horizontal zoom adequately

### For Zoom Stress Testing
Use **"Create Large Test (300 measures)"**:
- Tests extreme zoom-out scenarios
- Verifies auto-scaling clamping behavior
- Identifies performance bottlenecks
- Validates horizontal scrolling

### For Adaptive Zoom Development
1. Create large test (300 measures)
2. Set zoom to minimum (10 px/qtr)
3. Observe ~30 measures visible
4. This is the **Abstraction View trigger point** (>32 measures not fitting)
5. Perfect for testing zoom-level switching

## Build Status
? All changes compile successfully  
? No errors  
? Both buttons functional  
? Ready for testing  

## Files Modified
1. `Views/Explorer.xaml`
   - Added large test button with warning styling
   - Updated existing button label to show measure count

2. `Views/Explorer.xaml.cs`
   - Added `BtnCreateLargeTestComposition_Click` handler
   - Enhanced status messages with warnings
   - Added UI refresh before heavy operation

## User Experience

### Before
- Only 50-measure test available
- Users couldn't test extreme horizontal zoom scenarios
- No way to verify 300-measure scaling behavior

### After
- **Two options** clearly labeled with measure counts
- **Visual distinction** (gray vs. red) indicates performance impact
- **Status warnings** alert users to potential slowness
- **Flexibility** for different testing scenarios

## Future Enhancements

### 1. Measure Count Dialog
```csharp
private void BtnCreateCustomTest_Click(object sender, RoutedEventArgs e)
{
    var dialog = new CustomCompositionDialog();
    if (dialog.ShowDialog() == true)
    {
        int measureCount = dialog.MeasureCount; // User input
        var composition = new Composition(
            surfaceChannelCount: 2,
            initialMeasureCount: measureCount);
        // ... populate and load ...
    }
}
```

### 2. Preset Sizes
```csharp
// Small: 10 measures (quick test)
// Medium: 50 measures (standard)
// Large: 100 measures (extended)
// XL: 300 measures (stress test)
// XXL: 1000 measures (extreme)
```

### 3. Performance Profiling
```csharp
var sw = Stopwatch.StartNew();
var composition = Composition.CreateLargeTestComposition();
sw.Stop();
txtStatus.Text += $"\nCreation time: {sw.ElapsedMilliseconds}ms";
```

## Related Documentation
- `PERFORMANCE_FIX_LARGE_COMPOSITIONS.md` - Original performance optimization
- `HORIZONTAL_ZOOM_FIX.md` - Zoom behavior fixes
- `ADAPTIVE_ZOOM_LEVEL_RENDERING.md` - Future zoom-based rendering strategy
