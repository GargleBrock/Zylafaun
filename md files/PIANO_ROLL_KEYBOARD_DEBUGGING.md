# Piano Roll Keyboard Debugging Guide

## Issue: Q, W, Y keys not responding, only vertical scroll works

## Changes Made to Fix

### 1. **Added PreviewKeyDown/PreviewKeyUp Handlers**
- Preview events fire BEFORE regular KeyDown/KeyUp events
- They catch keys before child controls can intercept them
- This ensures Q, W, Y keys are captured even if focus is on a child element

### 2. **Added Debug Output**
- All key presses/releases now write to Debug output
- Mouse wheel events show which modifier is active
- You can see exactly what's happening in the Output window

### 3. **Added Visual Feedback**
- Status bar now shows which keys are currently pressed: `[Q]`, `[W]`, `[Y]`
- When you hold Q, status shows: "Active: [Q] + Wheel"
- When no key is held: "Ready - Hold Q/W/Y + Scroll Wheel"

### 4. **Added E as Alternative for Y**
- Some keyboards have issues with Y key
- You can now use E key instead of Y for vertical scaling
- Both work identically

### 5. **Focus Management**
- Control now sets focus on load AND on mouse click
- This ensures keyboard input is always captured

## How to Test

### Step 1: Check Debug Output
1. Run the application in Debug mode
2. Open the **Output** window (View ? Output, or Ctrl+Alt+O)
3. Click on the Piano Roll view to ensure it has focus
4. Press and release Q, W, Y, or E keys
5. You should see messages like:
   ```
   PianoRollView: Focus set on load
   Q key PRESSED
   Q key RELEASED
   ```

### Step 2: Check Status Bar
1. Look at the bottom-left of the Piano Roll view
2. Press and HOLD the Q key
3. Status bar should change from "Ready..." to "Active: [Q] + Wheel"
4. Release Q key
5. Status should return to "Ready..."

### Step 3: Test Each Function

#### Test Q + Wheel (Horizontal Scroll):
1. Hold down Q key
2. Status bar shows: "Active: [Q] + Wheel"
3. Scroll mouse wheel up ? canvas scrolls RIGHT
4. Scroll mouse wheel down ? canvas scrolls LEFT
5. Debug output shows: "Q+Wheel: Scrolling horizontally by..."

#### Test W + Wheel (Horizontal Zoom):
1. Hold down W key
2. Status bar shows: "Active: [W] + Wheel"
3. Scroll mouse wheel up ? horizontal zoom IN (H-Zoom increases)
4. Scroll mouse wheel down ? horizontal zoom OUT (H-Zoom decreases)
5. Debug output shows: "W+Wheel: Scaling horizontally by..."

#### Test Y + Wheel (Vertical Zoom):
1. Hold down Y key (or E key as alternative)
2. Status bar shows: "Active: [Y] + Wheel"
3. Scroll mouse wheel up ? vertical zoom IN (V-Zoom increases, piano keys get taller)
4. Scroll mouse wheel down ? vertical zoom OUT (V-Zoom decreases, piano keys get shorter)
5. Debug output shows: "Y+Wheel: Scaling vertically by..."

## Troubleshooting

### Problem: Keys still don't respond

**Check 1: Is the control focused?**
- Click anywhere on the Piano Roll canvas
- Try again
- Debug output should show: "PianoRollView: Focus set on mouse down"

**Check 2: Is another control stealing focus?**
- Look at Debug output when you press keys
- If you don't see "Q key PRESSED", the control isn't receiving the events
- Try clicking directly on the gray canvas area

**Check 3: Parent window intercepting keys?**
- Some parent windows handle keyboard shortcuts
- Check if MainWindow or other containers have KeyDown handlers
- The PreviewKeyDown should catch keys before they reach parents

### Problem: Keys work but wheel doesn't do anything

**Check 1: Key state**
- Status bar must show "[Q]", "[W]", or "[Y]"
- If not, the key isn't being held down properly

**Check 2: Debug output**
- Should see: "MouseWheel: Delta=120, Q=True, W=False, Y=False"
- If Q/W/Y are all False, keys aren't being tracked

**Check 3: Zoom limits**
- H-Zoom and V-Zoom range from 30% to 500%
- If you're at the limit, wheel won't do anything more
- Try scrolling the opposite direction

### Problem: E key alternative doesn't work

**Symptom**: E key doesn't activate vertical zoom
**Solution**: Check if E is bound to something else in the application
**Workaround**: Use Y key instead

## Expected Debug Output Example

When working correctly, you should see output like this:

```
PianoRollView: Focus set on load
Q key PRESSED
MouseWheel: Delta=120, Q=True, W=False, Y=False
Q+Wheel: Scrolling horizontally by 50
MouseWheel: Delta=120, Q=True, W=False, Y=False
Q+Wheel: Scrolling horizontally by 50
Q key RELEASED
W key PRESSED
MouseWheel: Delta=120, Q=False, W=True, Y=False
W+Wheel: Scaling horizontally by 0.1
W key RELEASED
Y key PRESSED
MouseWheel: Delta=-120, Q=False, W=False, Y=True
Y+Wheel: Scaling vertically by -0.1
Y key RELEASED
```

## Key Features Now Active

1. ? **PreviewKeyDown** - Catches keys before bubbling
2. ? **PreviewKeyUp** - Catches key releases before bubbling
3. ? **Debug Logging** - Shows exactly what's happening
4. ? **Visual Feedback** - Status bar shows active keys
5. ? **E Alternative** - Use E instead of Y if needed
6. ? **Focus Management** - Auto-focus on load and click
7. ? **Mouse Wheel Logic** - Responds to Q/W/Y modifiers

## Next Steps If Still Not Working

If after following this guide the keys still don't work:

1. **Share the Debug Output**: Copy what appears in Output window
2. **Check for Conflicts**: Look for other keyboard shortcuts in the app
3. **Test in Isolation**: Create a minimal test window with just the Piano Roll
4. **Alternative Keys**: We can add more alternatives (R, T, U, etc.)
5. **Different Approach**: We could use Ctrl+Wheel, Alt+Wheel instead

## Success Indicators

You'll know it's working when:
- ? Status bar changes when you press Q/W/Y
- ? Debug output shows key presses and wheel events
- ? H-Zoom and V-Zoom percentages change
- ? Canvas actually scrolls/zooms as expected
- ? Piano keyboard resizes with vertical zoom
