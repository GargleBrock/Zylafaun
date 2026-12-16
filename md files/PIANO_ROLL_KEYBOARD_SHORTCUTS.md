# Piano Roll Keyboard Shortcuts - UPDATED

## Overview
The Piano Roll View uses keyboard modifiers combined with the mouse wheel for efficient scrolling and scaling operations.

## Keyboard Shortcuts

### Q + Mouse Wheel - Horizontal Scrolling
- **Keys**: Hold `Q` + Scroll Mouse Wheel
- **Action**: Scrolls the note canvas horizontally
- **Scroll Up (away)**: Scrolls RIGHT (forward in time)
- **Scroll Down (toward)**: Scrolls LEFT (backward in time)
- **Increment**: 50 pixels per wheel notch
- **Usage**: Hold down `Q` key, then scroll mouse wheel to navigate through the composition

### W + Mouse Wheel - Horizontal Scaling (Zoom)
- **Keys**: Hold `W` + Scroll Mouse Wheel
- **Action**: Scales the note canvas horizontally (time axis zoom)
- **Scroll Up (away)**: Zoom IN (increase scale by 10%)
- **Scroll Down (toward)**: Zoom OUT (decrease scale by 10%)
- **Range**: 30% to 500% zoom
- **Effect**: 
  - Changes the width of the canvas
  - Adjusts vertical grid line spacing proportionally
  - Maintains current scroll position ratio
- **Usage**: Hold down `W` key, then scroll mouse wheel to zoom in/out horizontally

### Y + Mouse Wheel - Vertical Scaling (Zoom)
- **Keys**: Hold `Y` + Scroll Mouse Wheel
- **Action**: Scales the note canvas vertically (pitch axis zoom)
- **Scroll Up (away)**: Zoom IN (increase scale by 10%)
- **Scroll Down (toward)**: Zoom OUT (decrease scale by 10%)
- **Range**: 30% to 500% zoom
- **Effect**:
- Changes the height of piano keys
  - Adjusts note row height
  - Automatically redraws piano keyboard with scaled keys
  - Maintains current scroll position ratio
- **Usage**: Hold down `Y` key, then scroll mouse wheel to zoom in/out vertically

### No Modifier + Mouse Wheel
- **Action**: Default vertical scrolling of the canvas
- **Effect**: Scrolls the note canvas and piano keyboard vertically together

## Status Bar Display

The status bar shows real-time zoom indicators:
- **H-Zoom**: Current horizontal zoom percentage (100% = default)
- **V-Zoom**: Current vertical zoom percentage (100% = default)

### Status Bar Layout:
```
[Ready - MVVM Piano Roll | Q+Wheel=Scroll H, W+Wheel=Scale H, Y+Wheel=Scale V] | [H-Zoom: 100%] [V-Zoom: 100%] [Notes: 0]
```

## Technical Details

### Key State Tracking
The system tracks the pressed state of Q, W, and Y keys:
- `KeyDown` event sets the modifier flag to `true`
- `KeyUp` event sets the modifier flag to `false`
- `MouseWheel` event checks which modifier is active and performs the corresponding action

### Mouse Wheel Normalization
- Wheel delta is normalized by dividing by 120 (standard notch value)
- Positive delta = wheel scrolled up (away from user)
- Negative delta = wheel scrolled down (toward user)
- Each notch applies: `delta * increment` to the operation

### Scale Ranges
- **Minimum Scale**: 30% (0.3x)
- **Maximum Scale**: 500% (5.0x)
- **Default Scale**: 100% (1.0x)
- **Scale Increment**: 10% (0.1) per wheel notch

### Base Dimensions
- **Canvas Width**: 5000px (horizontal)
- **Canvas Height**: 2640px (88 notes × 30px per note)

### Scaling Behavior

#### Horizontal Scaling (W + Wheel):
1. Multiplies canvas width by scale factor
2. Adjusts grid line spacing: `100px × horizontal_scale`
3. Preserves scroll position ratio
4. Updates all note display areas

#### Vertical Scaling (Y + Wheel):
1. Multiplies canvas height by scale factor
2. Adjusts piano key height: `30px × vertical_scale`
3. Redraws all 88 piano keys with new dimensions
4. Updates note labels visibility (hidden if key height < 15px)
5. Preserves scroll position ratio

### Focus Management
The Piano Roll control automatically receives keyboard focus when loaded, ensuring modifiers work immediately without clicking.

## Implementation Details

### Key Event Handlers:
1. **UserControl_KeyDown** - Sets modifier flags when Q/W/Y pressed
2. **UserControl_KeyUp** - Clears modifier flags when Q/W/Y released
3. **UserControl_MouseWheel** - Checks modifier flags and performs action

### Methods:
- `ScrollHorizontally(double)` - Scrolls canvas horizontally by offset
- `ScaleHorizontally(double)` - Scales canvas width by factor
- `ScaleVertically(double)` - Scales canvas height by factor
- `UpdateZoomDisplay()` - Updates status bar zoom indicators

## User Tips

### Best Practices:
1. **Hold, Don't Tap**: Hold the modifier key (Q/W/Y) while scrolling the mouse wheel
2. **Zoom First**: Adjust zoom levels before scrolling for better precision
3. **Vertical Zoom**: Use `Y + wheel` to zoom in on specific note ranges
4. **Horizontal Zoom**: Use `W + wheel` to see more measures or focus on timing details
5. **Multi-axis Zoom**: Adjust both axes independently for optimal viewing

### Typical Workflow:
```
1. Hold Y and scroll up to zoom in vertically (see notes more clearly)
2. Hold W and scroll up to zoom in horizontally (see timing details)
3. Hold Q and scroll to navigate through your composition
4. Hold Y and scroll down when you want to see more notes at once
5. Hold W and scroll down to see more measures at once
```

### Why Mouse Wheel?
- **Smooth and Natural**: Wheel provides gradual, continuous control
- **Precision**: Each notch = 10% zoom or 50px scroll
- **Speed**: Can zoom/scroll quickly by spinning wheel rapidly
- **Ergonomic**: Hand stays on mouse in natural editing position
- **Industry Standard**: Common in DAWs and graphics applications

## Comparison to Previous Version

### OLD (Direct Key Press):
- Press `Q` ? scroll right once
- Press `W` ? zoom in once
- Press `Y` ? zoom in once
- Required many key presses for significant changes

### NEW (Key + Mouse Wheel):
- Hold `Q` + Wheel ? smooth scrolling, any distance
- Hold `W` + Wheel ? smooth horizontal zoom, precise control
- Hold `Y` + Wheel ? smooth vertical zoom, precise control
- Natural, continuous control like modern DAWs

## Future Enhancements (Optional)
- Smooth animated zooming transitions
- Zoom presets (25%, 50%, 100%, 200%, 400%)
- Pan tool (hold spacebar + drag mouse)
- Fit-to-window command
- Remember last zoom settings per composition
- Ctrl+Wheel as alternative horizontal zoom
- Alt+Wheel as alternative vertical zoom
