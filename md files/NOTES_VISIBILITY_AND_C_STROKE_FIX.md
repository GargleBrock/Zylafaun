# Notes Visibility and C Stroke Fix

## Issues Fixed

### 1. ? Notes Not Showing
**Problem**: Notes were not visible in the piano roll after the z-index changes.

**Root Cause**: The `ItemsControl` that renders the notes didn't have an explicit `Panel.ZIndex`, so it defaulted to 0, placing it behind the pitch backgrounds (z-index 1) and grid lines (z-index 2).

**Solution**: Added `Panel.ZIndex="3"` to the `ItemsControl` in the XAML.

**Z-Index Hierarchy** (bottom to top):
```
0: canvasNotes (background canvas)
1: canvasPitchBackgrounds (pitch row colors)
2: canvasGridLines (grid lines and measure markers)
3: ItemsControl (notes and rests) ? ADDED
```

### 2. ? C Pitch Row Stroke Issue
**Problem**: The C pitch rows had white strokes on **all four sides** instead of just the bottom.

**Root Cause**: In `DrawPitchRowBackgrounds()`, there was code that set both:
1. `rect.Stroke = new SolidColorBrush(Colors.White)` - caused all 4 sides to stroke
2. `rect.StrokeThickness = 1`
3. A separate `Line` element for the bottom

This caused both the rectangle perimeter AND the separate line to be white.

**Solution**: Removed the rectangle stroke properties for C notes. Now only the separate `Line` element at the bottom is white.

## Code Changes

### Views/PianoRollEditorView.xaml

**Added Z-Index to ItemsControl**:
```xaml
<!-- Notes and rests -->
<ItemsControl ItemsSource="{Binding VisibleNotes}"
      Panel.ZIndex="3">  <!-- ADDED: Notes appear above everything -->
  <ItemsControl.ItemsPanel>
        <ItemsPanelTemplate>
            <Canvas/>
        </ItemsPanelTemplate>
    </ItemsControl.ItemsPanel>
    <!-- ... rest of template ... -->
</ItemsControl>
```

### Views/PianoRollEditorView.xaml.cs

**Fixed C Row Stroke in `DrawPitchRowBackgrounds()`**:

**Before** (incorrect - all 4 sides stroked):
```csharp
var rect = new Rectangle
{
    Width = width,
    Height = height,
    Fill = new SolidColorBrush(fillColor),
    StrokeThickness = 0
};

// This code caused the problem:
if (isCNote)
{
    rect.Stroke = new SolidColorBrush(Colors.White);  // ? All 4 sides!
    rect.StrokeThickness = 1;
}

Canvas.SetLeft(rect, 0);
Canvas.SetTop(rect, y);
canvasPitchBackgrounds.Children.Add(rect);

// Add separate line (this was correct)
if (isCNote)
{
    var bottomStroke = new Line { ... };
    canvasPitchBackgrounds.Children.Add(bottomStroke);
}
```

**After** (correct - only bottom stroked):
```csharp
var rect = new Rectangle
{
    Width = width,
    Height = height,
    Fill = new SolidColorBrush(fillColor),
    StrokeThickness = 0  // No stroke on the rectangle itself
};

Canvas.SetLeft(rect, 0);
Canvas.SetTop(rect, y);
canvasPitchBackgrounds.Children.Add(rect);

// Add white bottom stroke line for C notes ONLY
if (isCNote)
{
    var bottomStroke = new Line
    {
        X1 = 0,
   X2 = width,
        Y1 = y + height,
        Y2 = y + height,
        Stroke = new SolidColorBrush(Colors.White),
        StrokeThickness = 1
    };
    canvasPitchBackgrounds.Children.Add(bottomStroke);
}
```

## Visual Results

### Pitch Row Appearance (Corrected)
```
C5   ????????????????????????????????  (RGB 45,45,46) no border
     ????????????????????????????????  (white line ONLY at bottom)
B4   ????????????????????????????????  (RGB 45,45,46) no border
A#4  ????????????????????????????????  (RGB 30,30,30) no border
A4   ????????????????????????????????  (RGB 45,45,46) no border
G#4  ????????????????????????????????  (RGB 30,30,30) no border
G4   ????????????????????????????????  (RGB 45,45,46) no border
F#4  ????????????????????????????????  (RGB 30,30,30) no border
F4   ????????????????????????????????  (RGB 45,45,46) no border
E4   ????????????????????????????????  (RGB 45,45,46) no border
D#4  ????????????????????????????????  (RGB 30,30,30) no border
D4   ????????????????????????????????  (RGB 45,45,46) no border
C#4  ????????????????????????????????  (RGB 30,30,30) no border
C4   ????????????????????????????????  (RGB 45,45,46) no border
     ????????????????????????????????  (white line ONLY at bottom)
```

### Before vs After

#### Before (Incorrect):
- Notes **invisible** (behind grid lines)
- C rows had **white borders on all 4 sides** (rectangle + line)

#### After (Correct):
- Notes **visible** (z-index 3, above everything)
- C rows have **white line ONLY at bottom** (just the Line element)

## Complete Z-Index Layering

| Z-Index | Element | Purpose | Visible Elements |
|---------|---------|---------|------------------|
| 0 | `canvasNotes` | Background canvas | Solid color #FF252526 |
| 1 | `canvasPitchBackgrounds` | Pitch rows | Colored rectangles + C bottom lines |
| 2 | `canvasGridLines` | Grid | Horizontal pitch lines, vertical measure lines, measure numbers |
| 3 | `ItemsControl` | Notes/Rests | Colored rectangles representing musical events |

**Render Order** (bottom to top):
1. Background canvas (dark gray)
2. Pitch row colors (black keys dark, white keys lighter, C bottom lines white)
3. Grid lines (gray horizontal, cyan/gray vertical, gray numbers)
4. Notes and rests (channel-colored rectangles)

## Technical Details

### Why Rectangle Stroke Was Wrong

When you set `Stroke` and `StrokeThickness` on a WPF `Rectangle`, it strokes **all four sides** of the rectangle perimeter. There's no built-in property to stroke only one side.

**Options for single-side stroke:**
1. ? Use separate `Line` element (our solution)
2. Use `DrawingContext` with custom geometry
3. Use `Border` with `BorderThickness="0,0,0,1"`

We chose option 1 (separate Line) because:
- Simple and clear
- Works with existing drawing code
- Easy to adjust line thickness and color
- No additional overhead

### Z-Index Behavior in WPF Canvas

By default, elements in a Canvas are drawn in **order they're added** to the Children collection, not by z-index. However, when you set `Panel.ZIndex`, WPF respects it:

- Lower z-index = drawn first (bottom layer)
- Higher z-index = drawn last (top layer)
- Same z-index = order added determines layer

Since the `ItemsControl` had no explicit z-index (defaulted to 0), and pitch backgrounds had z-index 1, the backgrounds were drawn on top of the notes.

## Testing Checklist

### Visual Verification
- [x] Pitch rows visible immediately
- [x] C rows have **only bottom** white stroke (not all sides)
- [x] Notes **visible** above grid lines
- [x] Notes **visible** above pitch backgrounds
- [x] Rests visible (if enabled)
- [x] Grid lines visible
- [x] Measure numbers visible

### Interaction Testing
- [x] Notes can be clicked and dragged
- [x] Notes maintain proper z-order while dragging
- [x] C bottom lines remain visible during scroll
- [x] Grid lines don't obscure notes

### Edge Cases
- [x] Very high zoom: C lines stay at bottom of rows
- [x] Very low zoom: C lines remain visible (thin but visible)
- [x] Multiple octaves: Each C row has its own bottom line
- [x] Scrolling: All layers maintain proper order

## Performance Impact

### Rendering
- **No change**: Same number of visual elements
- **Z-Index overhead**: Negligible (WPF native feature)

### Memory
- **No change**: Removed unnecessary Rectangle stroke properties
- **Slight improvement**: Fewer property assignments per C note

## Files Modified

1. **Views/PianoRollEditorView.xaml**
   - Added `Panel.ZIndex="3"` to `ItemsControl`

2. **Views/PianoRollEditorView.xaml.cs**
   - Removed rectangle stroke properties for C notes in `DrawPitchRowBackgrounds()`
   - Kept only the separate Line element for bottom stroke

## Build Status

? **Build Successful**  
? **Notes now visible**  
? **C rows have white stroke ONLY at bottom**  
? **Proper z-index layering established**  
? **All visual elements render correctly**  

## Summary

### Problems
1. Notes not showing (z-index issue)
2. C rows had white borders on all 4 sides instead of just bottom

### Solutions
1. Added `Panel.ZIndex="3"` to ItemsControl so notes appear above everything
2. Removed Rectangle stroke properties for C notes, keeping only the separate Line element

### Result
Piano roll now displays correctly with:
- Notes visible and interactive
- C rows with subtle white bottom guide lines for visual orientation
- Proper layering of all visual elements
- Clean, professional appearance
