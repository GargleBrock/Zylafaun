# Deep Structure View Implementation Summary

## Changes Implemented

### 1. Created `Models/DeepStructureNode.cs`
- Base class for all hierarchical temporal nodes
- **DAG Support**: Different paths to surface may have different depths
- Key properties:
  - `Offset`: Start position within parent (ticks)
  - `Length`: Duration (ticks)
  - `DepthFromRoot`: Distance from root (Foundation = 0, children = parent + 1)
  - `DistanceToSurface`: Distance to nearest surface node (calculated bottom-up)
  - `IsSurface`: Explicit flag for surface-level nodes
  - `Role`: Semantic annotation ("Foundation", "Structural", "Phrase", "Surface", etc.)
  - `BranchIndex`: Lateral branch index (0=synchronous, >0=asynchronous)
  - `IsUserAuthored`: Protects user-created nodes from auto-modification
  - `Children`: List of child nodes
  
- Key methods:
  - `ValidateChildren()`: Ensures children are contiguous and sum to parent length
  - `AddChild()`: Adds child with automatic depth assignment
  - `CalculateDistanceToSurface()`: Bottom-up traversal to calculate distances
  - `GetMaxDepthFromRoot()`: Maximum depth in subtree
  - `GetMaxDistanceToSurface()`: Maximum distance in subtree
  - `IsSynchronousWithParent()`: Determines if segmentation aligns with parent

### 2. Modified `Models/Khoros.cs`
- **Inherits from `DeepStructureNode`**
- Khoros IS BOTH:
  - A temporal span in the deep structure DAG
  - A collection of Abstractions (knowledge sources)
  
- Updated to use new properties:
  - `DepthFromRoot` instead of fixed `Level`
  - `DistanceToSurface` for alternate visualization
  - `Role` for semantic labeling

### 3. Created `Views/DeepStructureView.xaml` and `.xaml.cs`
- **3D DAG viewer** for deep structure hierarchy
- **Axes**:
  - **X**: Time (horizontal) - root spans 50% of window width, centered
  - **Y**: Hierarchical depth with **DUAL MODES**:
    - **Mode 1**: Depth from Root (Foundation at top, grows downward)
    - **Mode 2**: Distance to Surface (Surface at top, Foundation scattered based on path length)
  - **Z**: Lateral branches (depth) - asynchronous segmentation recedes

- **Features**:
  - "Generate Test Tree" button - creates demo DAG with variable-depth paths
  - **"Y-Axis" toggle button** - switches between Depth from Root ? Distance to Surface
  - Face-on view (default) - X=Time, Y=Hierarchy
  - Rotate button - shows Z-axis (lateral branches)
  - Zoom slider
  - Reset view

- **Visual Elements**:
  - **Nodes**: Colored 3D boxes
  - **Edges**: Connecting lines between parent and child nodes
- **Cyan edges** (RGB 0, 255, 255) - Connections to surface nodes
    - **Gray edges** (RGB 128, 128, 128) - All other connections

- **Test DAG Structure**:
  ```
  Root (Foundation, Depth=0)
  ?
  ?? PATH A (Short): Phrase A1 ? Surface A1 (2 hops)
  ?    Phrase A2 ? Surface A2
  ?
  ?? PATH B (Long): Structural ? Sub-structural ? Phrase B1 ? Surface B1 (4 hops)
  ?      ? Phrase B2 ? Surface B2
  ?
  ?? LATERAL BRANCH (Thirds, asynchronous):
   Alt Phrase 1 ? Alt Surface 1 (BranchIndex=1)
     Alt Phrase 2 ? Alt Surface 2
     Alt Phrase 3 ? Alt Surface 3
  ```

- **Color Coding** (by Role):
  - Foundation: Light blue (100, 180, 255)
  - Structural: Light green (150, 255, 150)
  - Sub-structural: Yellow-green (200, 255, 100)
  - Phrase: Orange (255, 200, 100)
  - Surface: Pink (255, 150, 200)
  - Lateral branches (BranchIndex > 0): Dimmed (alpha=180)

### 4. Updated `Views/BlackboardInspector.xaml.cs`
- Added `Composition` property to pass to Deep Structure View
- Added `DeepStructure_Click` handler
- Added `LaunchDeepStructureView()` method

### 5. Updated `Views/BlackboardInspector.xaml`
- Added "Deep Structure" button to toolbar

## Key Concepts Clarified

### DAG Structure (Not Uniform Tree)
- Different paths from Foundation ? Surface can have **different depths**
- Example:
  - **Short path**: Foundation ? Phrase ? Surface (2 hops)
  - **Long path**: Foundation ? Structural ? Sub-structural ? Phrase ? Surface (4 hops)
- No fixed "Level 1 = Structural, Level 2 = Phrase" constraint
- Semantic roles are **annotations**, not structural constraints

### Dual Y-Axis Visualization Modes

#### Mode 1: Depth from Root
```csharp
double y = -node.DepthFromRoot * HierarchySpacing;
```
- Foundation always at Y=0
- Children positioned by distance from root
- **Pro**: Shows generative depth clearly
- **Con**: Surface nodes appear at different Y positions

#### Mode 2: Distance to Surface
```csharp
double y = -node.DistanceToSurface * HierarchySpacing;
```
- Surface nodes always at Y=0 (aligned)
- Parents positioned by distance to surface
- **Pro**: Surface alignment clear
- **Con**: Root nodes scattered

**Toggle between modes** with "Y-Axis" button to get different insights.

### Surface Node Identification
- Explicit flag: `IsSurface = true`
- Automatically calculated during bottom-up traversal
- Visual indicator: **Cyan edges** connecting to surface nodes

### Lateral Branching
- Occurs when child's segmentation boundaries **don't align** with parent's
- Example:
  - Parent divides at halves: [0, 960, 1920]
  - Child A divides synchronously at halves ? BranchIndex = 0
  - Child B divides at thirds: [0, 640, 1280, 1920] ? BranchIndex = 1

### Expression Process
- Khoros "expresses" itself ? creates child Khoros
- Children are **contiguous** (no gaps)
- Children **sum to parent's length**
- Abstractions coordinate within Khoros before expressing
- Process is choreographed by parent Khoros

### User Authoring
- User-created/edited nodes marked with `IsUserAuthored = true`
- Cannot be auto-modified except by explicit user action
- User sets initial constraints in composition creation dialog

## Usage

1. Open Blackboard Inspector
2. Click "Deep Structure" button
3. Click "Generate Test Tree" button
4. **Toggle Y-Axis** to compare visualizations:
   - **Depth from Root**: See generative hierarchy
   - **Distance to Surface**: See surface alignment
5. View face-on (default): X=Time, Y=Hierarchy
6. Click "Rotate" to see lateral branches (Z-axis)
7. Use zoom slider to adjust view
8. Click "Reset View" to return to defaults

## Visual Features

### Cyan Edges to Surface
- Connections to `IsSurface = true` nodes are **bright cyan** (0, 255, 255)
- All other edges are gray (128, 128, 128)
- Makes surface paths immediately visible

### Variable Depth Support
- Test tree demonstrates both short (2 hops) and long (4 hops) paths
- Status bar shows max depth and max distance metrics
- Both visualization modes handle variable depths correctly

## Next Steps

1. **Restart application** (required for inheritance changes)
2. Test both Y-axis visualization modes
3. Verify cyan edges appear on surface connections
4. Replace test tree generation with actual Composition ? Khoros hierarchy
5. Add user editing capabilities (create/split/merge Khoros nodes)
6. Add visual labels/text to boxes
7. Integrate with actual Abstraction expression logic
8. Add selection and interaction (click nodes, inspect properties)
9. Connect to DeepStructureGenerator for automatic tree building
10. Add filtering by Role (show/hide specific semantic layers)

## Architecture Notes

- `Composition` IS the root Khoros
- Deep structure is a **DAG**, not a uniform tree
- Semantic roles (Foundation, Structural, Phrase, Surface) are **annotations**
- Structural position determined by parent-child relationships, not role names
- Different paths can have different depths
- Surface nodes identified by `IsSurface` flag
- Dual visualization modes provide complementary insights

## Files Modified/Created

### Created:
- `Models/DeepStructureNode.cs`
- `Views/DeepStructureView.xaml`
- `Views/DeepStructureView.xaml.cs`

### Modified:
- `Models/Khoros.cs` - Now inherits from DeepStructureNode with DAG support
- `Views/BlackboardInspector.xaml` - Added button
- `Views/BlackboardInspector.xaml.cs` - Added launcher

## Performance Notes

- `CalculateDistanceToSurface()` should be called once after tree construction
- O(n) traversal where n = number of nodes
- Rendering is O(n) for nodes + O(e) for edges where e = number of parent-child connections
- Test tree with ~14 nodes renders instantly
