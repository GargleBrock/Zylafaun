# Automatic Display Mode Switching Based on Zoom Level

## Core Concept

As horizontal zoom decreases (showing more measures), there's a **critical threshold** where displaying individual notes becomes meaningless. At this point, the piano roll must **automatically switch** from:

**Piano Roll Mode** (Detail View)  
?  
**Structure View Mode** (Abstraction View)

This is not just a rendering optimization—it's a **fundamental mode change** with different:
- Data displayed (surface ? deep structure)
- Selection behavior (note-level ? measure/section-level)
- Interaction model (editing notes ? navigating structure)
- UI controls (note tools ? structure tools)

## Zoom Threshold Definitions

### Zone 1: Detail View (> 30 px/qtr)
**Measures Visible**: 1-10  
**Display**: All surface channel data (individual notes, rests)  
**Selection**: Individual notes  
**Editing**: Full note-level manipulation  
**Mode**: Piano Roll Mode  

### Zone 2: Pattern View (10-30 px/qtr)
**Measures Visible**: 10-30  
**Display**: Surface data, aggregated by beat  
**Selection**: Groups of notes, beats  
**Editing**: Pattern-level operations  
**Mode**: Piano Roll Mode (compressed)  

### Zone 3: Overview (5-10 px/qtr)
**Measures Visible**: 30-60  
**Display**: Measure-level summaries  
**Selection**: Measures  
**Editing**: Limited  
**Mode**: Transitional  

### Zone 4: Structure View (< 5 px/qtr) ?? CRITICAL THRESHOLD
**Measures Visible**: 60-300+  
**Display**: **Deep structure channels ONLY**  
**Selection**: Sections, phrases, spans  
**Editing**: Structural navigation  
**Mode**: **Structure View Mode** (NOT Piano Roll!)  

## The Critical Threshold

### When to Switch Modes?

**Primary Trigger**: `PixelsPerQuarterNote < 5`

**Secondary Checks**:
- Visible measure count > 50
- Average pixels per measure < 20
- Canvas width / viewport width > 50

**Logic**:
```csharp
public bool ShouldEnterStructureMode()
{
    if (ViewModel.PixelsPerQuarterNote < 5)
        return true;
        
    double visibleMeasures = CalculateVisibleMeasureCount();
    if (visibleMeasures > 50)
        return true;
        
    return false;
}
```

## What Changes in Structure Mode?

### 1. Data Layer Switch

#### Hide Surface Channels
```csharp
// Stop rendering surface voice channels
var surfaceChannels = Composition.GetSurfaceChannelsByScoreOrder();
// Don't iterate through these in LoadComposition()
```

#### Show Deep Structure Channels
```csharp
// Render ONLY deep structure channels
var deepChannels = Composition.GetChannelsByHierarchy()
    .Where(c => !c.IsSurface);
    
foreach (var channel in deepChannels)
{
    // Render foundation, phrase, motif levels
}
```

#### Apply Span Filtering
```csharp
// Only show events with significant duration
var structuralEvents = deepChannel.Events
    .Where(e => e.Duration.HasValue && 
                e.Duration.Value >= MinimumStructuralSpan)
    .ToList();

// MinimumStructuralSpan = 1 measure (1920 ticks at 480 PPQ)
```

### 2. Visual Representation

#### Structure Blocks (Not Notes)
```csharp
// Render as colored blocks spanning multiple measures
var block = new Rectangle
{
    Width = event.Duration * PixelsPerTick,
    Height = 40, // Fixed height, not pitch-dependent
    Fill = GetStructuralEventColor(event),
    Stroke = Brushes.White,
    StrokeThickness = 2,
    Opacity = 0.7
};

// Position based on hierarchy level, not pitch
Canvas.SetTop(block, GetHierarchyY(event.HierarchyLevel));
```

#### Measure Groupings
```csharp
// Show measure groups (4-measure, 8-measure sections)
foreach (var section in GetMeasureSections())
{
    DrawSectionBoundary(section);
    DrawSectionLabel(section);
}
```

### 3. Selection Behavior

#### Measure-Level Selection (Not Note-Level)
```csharp
private void Canvas_MouseDown(object sender, MouseButtonEventArgs e)
{
    if (CurrentMode == DisplayMode.StructureView)
    {
        // Click selects entire measure or section
        int measureNumber = GetMeasureAtPosition(e.GetPosition(canvas).X);
        SelectMeasure(measureNumber);
    }
    else
    {
        // Click selects individual note
        var note = GetNoteAtPosition(e.GetPosition(canvas));
        SelectNote(note);
    }
}
```

#### Multi-Measure Selection
```csharp
// Drag to select measure ranges
if (CurrentMode == DisplayMode.StructureView)
{
    int startMeasure = GetMeasureAtPosition(dragStartPoint.X);
    int endMeasure = GetMeasureAtPosition(currentPoint.X);
    SelectMeasureRange(startMeasure, endMeasure);
}
```

### 4. UI Control Changes

#### Piano Roll Toolbar (Detail Mode)
```xaml
<StackPanel Orientation="Horizontal" Visibility="{Binding IsDetailMode}">
    <Button Content="Add Note" />
    <Button Content="Delete Note" />
    <ComboBox Items="Note Duration" />
</StackPanel>
```

#### Structure View Toolbar
```xaml
<StackPanel Orientation="Horizontal" Visibility="{Binding IsStructureMode}">
    <Button Content="Navigate to Section" />
    <Button Content="Zoom to Measures" />
    <ComboBox Items="Hierarchy Level Filter" />
</StackPanel>
```

## Implementation Architecture

### 1. Display Mode Enum

```csharp
public enum DisplayMode
{
    Detail,      // > 30 px/qtr: Full note editing
    Pattern,     // 10-30 px/qtr: Aggregated notes
    Overview,    // 5-10 px/qtr: Measure summaries
    Structure    // < 5 px/qtr: Deep structure only
}
```

### 2. Mode Detection Service

```csharp
public class DisplayModeDetector
{
    private const double STRUCTURE_THRESHOLD = 5.0;   // px/qtr
    private const double OVERVIEW_THRESHOLD = 10.0;
    private const double PATTERN_THRESHOLD = 30.0;
    
    public DisplayMode DetermineMode(
        double pixelsPerQuarterNote,
        double viewportWidth,
        Composition composition)
    {
        if (pixelsPerQuarterNote < STRUCTURE_THRESHOLD)
            return DisplayMode.Structure;
            
        if (pixelsPerQuarterNote < OVERVIEW_THRESHOLD)
            return DisplayMode.Overview;
            
        if (pixelsPerQuarterNote < PATTERN_THRESHOLD)
            return DisplayMode.Pattern;
            
        return DisplayMode.Detail;
    }
}
```

### 3. Mode-Aware ViewModel

```csharp
public class PianoRollViewModel : INotifyPropertyChanged
{
    private DisplayMode _currentMode = DisplayMode.Detail;
    
    public DisplayMode CurrentMode
    {
        get => _currentMode;
        set
        {
            if (SetProperty(ref _currentMode, value))
            {
                OnModeChanged();
            }
        }
    }
    
    private void OnModeChanged()
    {
        // Clear current rendering
        VisibleNotes.Clear();
        
        // Load appropriate data for new mode
        switch (CurrentMode)
        {
            case DisplayMode.Structure:
                LoadStructureView();
                break;
            case DisplayMode.Overview:
                LoadOverviewView();
                break;
            case DisplayMode.Pattern:
                LoadPatternView();
                break;
            case DisplayMode.Detail:
                LoadDetailView();
                break;
        }
        
        // Update UI bindings
        OnPropertyChanged(nameof(IsDetailMode));
        OnPropertyChanged(nameof(IsStructureMode));
        
        // Log mode change
        Explorer?.LogPianoRollEvent(
            $"Display mode changed: {CurrentMode}",
            PianoRollEventCategory.ViewOperation);
    }
    
    public bool IsDetailMode => CurrentMode == DisplayMode.Detail;
    public bool IsStructureMode => CurrentMode == DisplayMode.Structure;
}
```

### 4. Structure View Loader

```csharp
private void LoadStructureView()
{
    if (Composition == null) return;
    
    var notesToAdd = new List<PianoRollNote>();
    
    // Get ONLY deep structure channels
    var deepChannels = Composition.GetChannelsByHierarchy()
        .Where(c => !c.IsSurface)
        .ToList();
    
    System.Diagnostics.Debug.WriteLine(
        $"Structure View: Rendering {deepChannels.Count} deep channels");
    
    foreach (var channelMeta in deepChannels)
    {
        var color = GetHierarchyColor(channelMeta.HierarchyLevel);
        
        // Get channel events
        var channelBars = Composition.GetChannel(channelMeta.ChannelIndex);
        
        foreach (var bar in channelBars)
        {
            // Filter by Span.MinimumDuration
            var structuralEvents = bar.Events
                .Where(e => e.Duration.HasValue && 
                           e.Duration.Value >= GetMinimumStructuralSpan())
                .OrderBy(e => e.AbsoluteStartTime);
            
            foreach (var evt in structuralEvents)
            {
                // Render as structural block
                notesToAdd.Add(new PianoRollNote
                {
                    Event = evt,
                    X = evt.AbsoluteStartTime * PixelsPerTick,
                    Y = GetHierarchyY(channelMeta.HierarchyLevel),
                    Width = (evt.Duration ?? 0) * PixelsPerTick,
                    Height = 40, // Fixed height for structural elements
                    Fill = new SolidColorBrush(color) { Opacity = 0.7 },
                    Stroke = new SolidColorBrush(Colors.White),
                    StrokeThickness = 2,
                    ChannelName = $"{channelMeta.Name}: {evt.EventType}"
                });
            }
        }
    }
    
    // Batch add
    foreach (var note in notesToAdd)
        VisibleNotes.Add(note);
    
    System.Diagnostics.Debug.WriteLine(
        $"Structure View: Rendered {notesToAdd.Count} structural elements");
}

private long GetMinimumStructuralSpan()
{
    // Only show events spanning at least 1 measure
    return Composition?.TicksPerQuarterNote * 4 ?? 1920;
}

private double GetHierarchyY(int hierarchyLevel)
{
    // Distribute vertically based on hierarchy
    // Foundation (0) at top, surface (max) at bottom
    double sectionHeight = CanvasHeight / (MaxHierarchyLevel + 1);
    return hierarchyLevel * sectionHeight + 20;
}

private Color GetHierarchyColor(int hierarchyLevel)
{
    var colors = new[]
    {
        Colors.Gold,          // Foundation (0)
        Colors.Coral,         // Level 1
        Colors.MediumPurple,  // Level 2
        Colors.LightSeaGreen  // Level 3+
    };
    
    return colors[Math.Min(hierarchyLevel, colors.Length - 1)];
}
```

## User Experience Flow

### Zooming Out (Detail ? Structure)

**At 30 px/qtr**: Normal piano roll, all notes visible  
?  
**At 10 px/qtr**: Notes start to compress, still readable  
?  
**At 5 px/qtr**: ?? **THRESHOLD CROSSED**  
?  
**MODE SWITCH ANIMATION**:
1. Fade out surface channel notes (500ms)
2. Show transition message: "Entering Structure View"
3. Fade in deep structure blocks (500ms)
4. Update toolbar buttons
5. Change cursor to section-select cursor

**At 1 px/qtr**: Full structure view, 300 measures visible

### Zooming In (Structure ? Detail)

**At 1 px/qtr**: Structure view active  
?  
**At 5 px/qtr**: ?? **THRESHOLD CROSSED**  
?  
**MODE SWITCH ANIMATION**:
1. Fade out structure blocks (500ms)
2. Show transition message: "Entering Detail View"
3. Fade in surface notes (500ms)
4. Restore note editing tools
5. Change cursor to note-select cursor

**At 30 px/qtr**: Full detail view restored

## Visual Indicators

### Mode Badge
```xaml
<Border Background="{Binding ModeBadgeColor}" 
        CornerRadius="3" 
        Padding="8,3"
        HorizontalAlignment="Right">
    <TextBlock Text="{Binding CurrentMode}" 
               Foreground="White" 
               FontWeight="Bold"/>
</Border>
```

**Colors**:
- Detail: Blue (#007ACC)
- Pattern: Green (#00B294)
- Overview: Orange (#FF8C00)
- Structure: Purple (#9B59B6)

### Zoom Threshold Indicator
```xaml
<!-- On zoom slider -->
<Rectangle Width="2" 
           Height="20" 
           Fill="Red" 
           Canvas.Left="{Binding StructureThresholdPosition}"
           ToolTip="Structure Mode Threshold (5 px/qtr)"/>
```

## Selection Behavior Matrix

| Mode | Click Action | Drag Action | Delete Action |
|------|-------------|-------------|---------------|
| **Detail** | Select note | Multi-select notes | Delete selected notes |
| **Pattern** | Select beat group | Select beat range | Delete beat content |
| **Overview** | Select measure | Select measure range | Clear measure |
| **Structure** | Select section | Select section range | Navigate to section |

## Benefits

### Performance
- **Detail View**: 5000+ visual elements (slow)
- **Structure View**: 50-100 structural elements (fast!)

### Usability
- No meaningless microscopic notes
- Clear structural overview at extreme zoom
- Appropriate selection granularity for context

### Correctness
- Prevents user from trying to edit invisible notes
- Makes Span.MinimumDuration filtering meaningful
- Uses deep structure channels for their intended purpose

## Implementation Priority

1. ? **Phase 1**: Mode detection logic (DisplayMode enum, threshold detection)
2. ? **Phase 2**: LoadStructureView() implementation
3. ? **Phase 3**: Mode switching animation
4. ? **Phase 4**: Selection behavior adaptation
5. ? **Phase 5**: UI control visibility binding
6. ? **Phase 6**: Span filtering integration

## Testing Strategy

```csharp
[Test]
public void ZoomLevel_Below5_ShouldEnterStructureMode()
{
    ViewModel.PixelsPerQuarterNote = 4;
    Assert.AreEqual(DisplayMode.Structure, ViewModel.CurrentMode);
}

[Test]
public void StructureMode_ShouldOnlyShowDeepChannels()
{
    ViewModel.CurrentMode = DisplayMode.Structure;
    ViewModel.LoadComposition();
    
    // Should only have deep structure events
    Assert.IsTrue(ViewModel.VisibleNotes.All(n => 
        n.Event?.Channel == 0)); // Foundation channel
}

[Test]
public void StructureMode_ShouldFilterBySpan()
{
    ViewModel.CurrentMode = DisplayMode.Structure;
    ViewModel.LoadComposition();
    
    // All events should meet minimum span
    Assert.IsTrue(ViewModel.VisibleNotes.All(n => 
        n.Event?.Duration >= 1920)); // >= 1 measure
}
```

## Key Insight

**This is not just rendering optimization—it's a fundamental recognition that:**

> "At extreme zoom-out, the piano roll is no longer a piano roll.  
> It becomes a structure navigator.  
> The data displayed, interaction model, and user intent are fundamentally different."

The automatic mode switch respects this reality and provides the appropriate tools for each context.
