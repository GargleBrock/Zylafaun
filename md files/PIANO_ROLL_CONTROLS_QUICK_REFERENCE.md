# Piano Roll Controls - Quick Reference

## ?? Keyboard + Mouse Wheel Controls

| Action | Keys | Effect |
|--------|------|--------|
| **Horizontal Scroll** | `Q` + Mouse Wheel | Scroll left/right through composition |
| **Horizontal Zoom** | `W` + Mouse Wheel | Zoom in/out on time axis |
| **Vertical Zoom** | `Y` + Mouse Wheel | Zoom in/out on pitch axis |
| **Normal Scroll** | Mouse Wheel (no key) | Vertical scrolling |

## ??? Mouse Wheel Directions

- **Scroll UP** (away from you):
  - With `Q`: Scroll RIGHT
  - With `W`: Zoom IN horizontally
  - With `Y`: Zoom IN vertically
  
- **Scroll DOWN** (toward you):
  - With `Q`: Scroll LEFT
  - With `W`: Zoom OUT horizontally
  - With `Y`: Zoom OUT vertically

## ?? Zoom Information

- **Range**: 30% to 500%
- **Default**: 100%
- **Increment**: 10% per wheel notch
- **Display**: Shows "H-Zoom" and "V-Zoom" percentages in status bar

## ?? Tips

1. **Hold the key while scrolling the wheel** - Don't just tap
2. **Zoom in/out smoothly** - Spin wheel faster for quicker changes
3. **Position is preserved** - Scroll position ratio maintained when zooming
4. **Piano keyboard syncs** - Automatically adjusts with vertical zoom

## ?? Common Workflows

### Detailed Editing
```
1. Hold Y + scroll up (zoom in vertically to 200-300%)
2. Hold W + scroll up (zoom in horizontally to 200-300%)
3. Hold Q + scroll to navigate precisely
```

### Overview Mode
```
1. Hold Y + scroll down (zoom out vertically to 50-70%)
2. Hold W + scroll down (zoom out horizontally to 50-70%)
3. Use normal wheel scrolling for quick navigation
```

### Navigation Mode
```
1. Keep zoom at 100%
2. Hold Q + scroll rapidly to move through composition
3. Use normal wheel for vertical scrolling between sections
```

## ?? Technical Specs

- **Scroll Increment**: 50 pixels per notch
- **Base Canvas**: 5000px wide × 2640px tall
- **Piano Keys**: 88 keys (A0 to C8)
- **Key Height**: 30px at 100% zoom
- **Grid Spacing**: 100px at 100% zoom

## ?? Important Notes

- Control must have focus to receive keyboard input (auto-focuses on load)
- All three keys (Q, W, Y) can be used independently
- Zoom changes redraw piano keyboard and grid lines automatically
- Default mouse wheel behavior (vertical scroll) works when no key is held
