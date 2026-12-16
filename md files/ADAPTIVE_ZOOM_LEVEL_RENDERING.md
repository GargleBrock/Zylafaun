# Adaptive Zoom-Level Rendering for Piano Roll

## Overview
Automatically switches between surface detail and deep structure abstractions based on visible measure count.

## Zoom Level Definitions

### Level 1: Detail View
- **Trigger**: < 8 measures visible in viewport
- **Display**: All surface events (notes, rests, fillers)
- **Purpose**: Note-level editing and detailed composition work
- **Performance**: ~800-1600 visual elements for 8 measures

### Level 2: Pattern View
- **Trigger**: 8-32 measures visible
- **Display**: Surface events with simplification
  - Notes aggregated by beat
  - Rests shown as measure blocks
  - Fillers hidden or simplified
- **Purpose**: Phrase-level editing, pattern recognition
- **Performance**: ~500-2000 visual elements

### Level 3: Abstraction View
- **Trigger**: 32+ measures visible
- **Display**: Deep structure channels only
  - Foundation channel events (global structure)
  - Phrase-level abstractions
  - Motif boundaries
  - Harmonic progression blocks
  - **Span filtering**: Only show events with MinimumDuration > threshold
- **Purpose**: Compositional architecture, large-scale structure
- **Performance**: ~100-500 visual elements

## Architecture

### 1. Zoom Level Calculator

```csharp
public enum ZoomLevel
{
    Detail,      // < 8 measures
    Pattern,     // 8-32 measures
    Abstraction  // 32+ measures
}

public class ZoomLevelCalculator
{
    public static ZoomLevel CalculateZoomLevel(
        double viewportWidth,
        double pixelsPerQuarterNote,
        int ticksPerQuarterNote,
        Composition composition)
    {
        // Calculate how many measures fit in viewport
        long ticksPerMeasure = ticksPerQuarterNote * 4; // Assuming 4/4 time
        double pixelsPerMeasure = (ticksPerMeasure * pixelsPerQuarterNote) / ticksPerQuarterNote;
        
        if (pixelsPerMeasure <= 0) return ZoomLevel.Detail;
        
        double visibleMeasures = viewportWidth / pixelsPerMeasure;
        
        if (visibleMeasures < 8)
            return ZoomLevel.Detail;
        else if (visibleMeasures < 32)
            return ZoomLevel.Pattern;
        else
            return ZoomLevel.Abstraction;
    }
}
```

### 2. Enhanced ViewModel with Zoom Level

```csharp
public class PianoRollViewModel : INotifyPropertyChanged
{
    private ZoomLevel _currentZoomLevel = ZoomLevel.Detail;
    private double _viewportWidth;
    
    public ZoomLevel CurrentZoomLevel
    {
        get => _currentZoomLevel;
        private set
        {
            if (SetProperty(ref _currentZoomLevel, value))
            {
                OnZoomLevelChanged();
            }
        }
    }
    
    public double ViewportWidth
    {
        get => _viewportWidth;
        set
        {
            if (SetProperty(ref _viewportWidth, value))
            {
                UpdateZoomLevel();
            }
        }
    }
    
    private void UpdateZoomLevel()
    {
        if (Composition == null) return;
        
        var newLevel = ZoomLevelCalculator.CalculateZoomLevel(
            ViewportWidth,
            PixelsPerQuarterNote,
            Composition.TicksPerQuarterNote,
            Composition);
        
        CurrentZoomLevel = newLevel;
    }
    
    private void OnZoomLevelChanged()
    {
        System.Diagnostics.Debug.WriteLine($"Zoom level changed to: {CurrentZoomLevel}");
        
        // Reload composition with new rendering strategy
        LoadComposition();
        
        // Log to Explorer
        Explorer?.LogPianoRollEvent(
            $"Zoom level changed: {CurrentZoomLevel}",
            PianoRollEventCategory.ViewOperation);
    }
}
```

### 3. Adaptive LoadComposition Method

```csharp
public void LoadComposition()
{
    VisibleNotes.Clear();
    
    if (Composition == null) return;
    
    switch (CurrentZoomLevel)
    {
        case ZoomLevel.Detail:
            LoadComposition_DetailView();
            break;
            
        case ZoomLevel.Pattern:
            LoadComposition_PatternView();
            break;
            
        case ZoomLevel.Abstraction:
            LoadComposition_AbstractionView();
            break;
    }
    
    OnPropertyChanged(nameof(CanvasWidth));
    OnPropertyChanged(nameof(CanvasHeight));
}

private void LoadComposition_DetailView()
{
    // Current implementation - show all surface events
    // (existing code)
}

private void LoadComposition_PatternView()
{
    // Show surface events with simplification
    var voiceChannels = Composition.GetSurfaceChannelsByScoreOrder().ToList();
    var notesToAdd = new List<PianoRollNote>();
    
    foreach (var channelMeta in voiceChannels)
    {
        var color = GetChannelColor(channelMeta.ChannelIndex);
        
        foreach (var measure in Composition.Measures)
        {
            var channelBar = measure.GetChannelBar(channelMeta.ChannelIndex);
            if (channelBar is not ChannelBar_Voice voiceBar) continue;
            
            // Aggregate notes by beat
            var notesByBeat = voiceBar.Notes
                .GroupBy(n => Math.Floor(n.BeatPosition))
                .Select(g => new
                {
                    BeatPosition = g.Key,
                    MinPitch = g.Min(n => n.Pitch),
                    MaxPitch = g.Max(n => n.Pitch),
                    StartTime = g.Min(n => n.AbsoluteStartTime),
                    EndTime = g.Max(n => n.EndTime ?? n.AbsoluteStartTime)
                });
            
            foreach (var beatGroup in notesByBeat)
            {
                // Render as vertical bar showing pitch range
                notesToAdd.Add(new PianoRollNote
                {
                    Pitch = (beatGroup.MinPitch + beatGroup.MaxPitch) / 2,
                    X = beatGroup.StartTime * PixelsPerTick,
                    Y = (MaxPitch - beatGroup.MaxPitch) * PixelsPerSemitone,
                    Width = (beatGroup.EndTime - beatGroup.StartTime) * PixelsPerTick,
                    Height = (beatGroup.MaxPitch - beatGroup.MinPitch + 1) * PixelsPerSemitone,
                    Fill = new SolidColorBrush(color) { Opacity = 0.7 },
                    Stroke = new SolidColorBrush(color),
                    StrokeThickness = 1,
                    IsRest = false,
                    ChannelName = $"{channelMeta.Name} (pattern)"
                });
            }
        }
    }
    
    foreach (var note in notesToAdd)
        VisibleNotes.Add(note);
}

private void LoadComposition_AbstractionView()
{
    // Show ONLY deep structure channels
    var deepChannels = Composition.GetChannelsByHierarchy()
        .Where(c => !c.IsSurface)
        .ToList();
    
    var notesToAdd = new List<PianoRollNote>();
    int colorIndex = 0;
    var abstractionColors = new[]
    {
        Colors.Gold,          // Foundation
        Colors.Coral,         // Phrase level
        Colors.MediumPurple,  // Motif level
        Colors.LightSeaGreen  // Other abstractions
    };
    
    foreach (var channelMeta in deepChannels)
    {
        var color = abstractionColors[colorIndex % abstractionColors.Length];
        colorIndex++;
        
        // Get all channel bars for this deep channel
        var channelBars = Composition.GetChannel(channelMeta.ChannelIndex);
        
        foreach (var channelBar in channelBars)
        {
            // Get events and filter by Span.MinimumDuration
            var events = channelBar.Events
                .Where(e => e.Duration.HasValue && e.Duration.Value > GetMinimumSpanDuration())
                .OrderBy(e => e.AbsoluteStartTime);
            
            foreach (var evt in events)
            {
                // Determine vertical position based on abstraction type
                int displayPitch = GetAbstractionDisplayPitch(evt, channelMeta);
                
                notesToAdd.Add(new PianoRollNote
                {
                    Event = evt,
                    Pitch = displayPitch,
                    X = evt.AbsoluteStartTime * PixelsPerTick,
                    Y = (MaxPitch - displayPitch) * PixelsPerSemitone,
                    Width = (evt.Duration ?? 480) * PixelsPerTick,
                    Height = PixelsPerSemitone * 4, // Larger height for visibility
                    Fill = new SolidColorBrush(color) { Opacity = 0.6 },
                    Stroke = new SolidColorBrush(Colors.White),
                    StrokeThickness = 2,
                    IsRest = false,
                    ChannelName = $"{channelMeta.Name} - {evt.EventType}"
                });
            }
        }
    }
    
    foreach (var note in notesToAdd)
        VisibleNotes.Add(note);
    
    Explorer?.LogPianoRollEvent(
        $"Abstraction view: Rendering {notesToAdd.Count} deep structure events",
        PianoRollEventCategory.ViewOperation);
}

private long GetMinimumSpanDuration()
{
    // Only show events longer than 1 measure at abstraction level
    return Composition?.TicksPerQuarterNote * 4 ?? 1920;
}

private int GetAbstractionDisplayPitch(ChannelEvent evt, ChannelMetadata channelMeta)
{
    // Distribute abstractions vertically based on hierarchy level
    // Higher level abstractions appear higher in the view
    
    int baselinePitch = MinPitch + 20; // Start 20 semitones from bottom
    int pitchOffset = (MaxHierarchyLevel - channelMeta.HierarchyLevel) * 12; // 1 octave per level
    
    return Math.Clamp(baselinePitch + pitchOffset, MinPitch, MaxPitch);
}
```

### 4. Viewport Width Tracking

```csharp
// In PianoRollEditorView.xaml.cs

private void ScrollViewerPianoRoll_SizeChanged(object sender, SizeChangedEventArgs e)
{
    if (ViewModel != null && scrollViewerPianoRoll != null)
    {
        ViewModel.ViewportWidth = scrollViewerPianoRoll.ViewportWidth;
    }
}

// Hook up in constructor
private void PianoRollEditorView_Loaded(object sender, RoutedEventArgs e)
{
    // Existing code...
    
    // Track viewport size changes for zoom level calculation
    scrollViewerPianoRoll.SizeChanged += ScrollViewerPianoRoll_SizeChanged;
    
    // Initial viewport size
    if (ViewModel != null && scrollViewerPianoRoll != null)
    {
        ViewModel.ViewportWidth = scrollViewerPianoRoll.ActualWidth;
    }
}
```

### 5. Span-Based Filtering

```csharp
// Extension methods for working with Span
public static class SpanExtensions
{
    /// <summary>
    /// Filters events to only those meeting minimum span duration
    /// </summary>
    public static IEnumerable<ChannelEvent> FilterBySpan(
        this IEnumerable<ChannelEvent> events,
        long minimumDuration)
    {
        return events.Where(e => 
            e.Duration.HasValue && 
            e.Duration.Value >= minimumDuration);
    }
    
    /// <summary>
    /// Gets events that span multiple measures
    /// </summary>
    public static IEnumerable<ChannelEvent> GetMultiMeasureEvents(
        this IEnumerable<ChannelEvent> events,
        int ticksPerQuarterNote,
        int beatsPerMeasure = 4)
    {
        long measureDuration = ticksPerQuarterNote * beatsPerMeasure;
        return events.FilterBySpan(measureDuration);
    }
}
```

## UI Indicators

### Zoom Level Badge
```xaml
<!-- Add to PianoRollEditorView.xaml toolbar -->
<Border Background="#FF3E3E42" 
        CornerRadius="3" 
        Padding="8,3"
        Margin="10,0">
    <StackPanel Orientation="Horizontal">
        <TextBlock Text="View:" 
                   Foreground="Gray" 
                   FontSize="10"
                   VerticalAlignment="Center"
                   Margin="0,0,5,0"/>
        <TextBlock Text="{Binding CurrentZoomLevel}" 
                   Foreground="White" 
                   FontWeight="Bold"
                   FontSize="10"
                   VerticalAlignment="Center"/>
    </StackPanel>
</Border>
```

### Color-Coded Display Mode
- **Detail View**: Blue tint background
- **Pattern View**: Green tint background
- **Abstraction View**: Purple tint background

## Performance Benefits

| Zoom Level | Measure Count | Visual Elements | Load Time |
|------------|---------------|-----------------|-----------|
| Detail     | 1-8          | ~800-1600       | < 1s      |
| Pattern    | 8-32         | ~500-2000       | < 1s      |
| Abstraction| 32+          | ~100-500        | < 500ms   |

## User Experience

### Smooth Transitions
- Debounce zoom level changes (300ms)
- Fade animation between levels
- Preserve scroll position

### Manual Override
```csharp
// User can force a specific zoom level
public bool ForceZoomLevel(ZoomLevel level)
{
    _forcedZoomLevel = level;
    LoadComposition();
    return true;
}
```

## Future Enhancements

### 1. Multi-Level Overlay
Show both surface and abstraction simultaneously with opacity

### 2. Intelligent Span Selection
Automatically select which abstractions to show based on:
- Harmonic importance
- Structural boundaries
- User-defined tags

### 3. Smooth LOD Transitions
Gradually fade between levels instead of hard switch

### 4. Span Hierarchy Navigation
Click on abstraction to "zoom in" to its constituent surface events

## Testing Strategy

```csharp
[Test]
public void ZoomLevel_8Measures_ShouldBeDetail()
{
    var level = ZoomLevelCalculator.CalculateZoomLevel(
        viewportWidth: 800,
        pixelsPerQuarterNote: 100,
        ticksPerQuarterNote: 480,
        composition: testComposition);
    
    Assert.AreEqual(ZoomLevel.Detail, level);
}

[Test]
public void ZoomLevel_50Measures_ShouldBeAbstraction()
{
    var level = ZoomLevelCalculator.CalculateZoomLevel(
        viewportWidth: 800,
        pixelsPerQuarterNote: 16,
        ticksPerQuarterNote: 480,
        composition: testComposition);
    
    Assert.AreEqual(ZoomLevel.Abstraction, level);
}
```

## Migration Path

1. ? Add `ZoomLevel` enum and calculator
2. ? Add `ViewportWidth` tracking to ViewModel
3. ? Implement `LoadComposition_PatternView()` (simplified surface)
4. ? Implement `LoadComposition_AbstractionView()` (deep structure)
5. Add UI indicators for current zoom level
6. Add smooth transitions
7. Add user override controls
8. Test with large compositions (300+ measures)

## Related Features

- **Span.MinimumDuration**: Filter events by time span
- **Deep Structure Channels**: Foundation, phrase, motif levels
- **MeasuresCompressed**: Current flag for measure-level operations
- **Auto-scroll**: Different behavior at each zoom level
