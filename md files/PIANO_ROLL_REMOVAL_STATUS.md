# Piano Roll Complete Removal - Action Items

## Status: PARTIALLY COMPLETE ??

### ? Completed
1. Removed PianoRollEditorView from MainWindow.xaml
2. Cleaned MainWindow.xaml.cs (removed all PianoRoll integration)
3. Added exclusion rules to Zylafaun.csproj

### ? Remaining Build Errors (15 errors)

#### Files That Need Manual Cleanup:

1. **Views/Explorer.xaml.cs**
   - Line 6: Remove `using Zylafaun.ViewModels;`
   - Line 45: Remove `private PianoRollViewModel? _pianoRollViewModel;`
   - Line 87: Remove `SetPianoRollViewModel()` method entirely
   - Lines 114, 120, 193, 196, 554, 556: Remove all `_pianoRollViewModel` references

2. **Views/GeneratorTestWindow.xaml.cs**
   - Line 7: Remove `using Zylafaun.ViewModels;`
   - Line 16: Remove `private PianoRollViewModel _viewModel;`
   - Line 41: Change `LoadCompositionEventArgs` parameter to `EventArgs` or remove event handler
   - Remove ALL references to `_viewModel` throughout the file
   - This file needs major refactoring as it was designed to test PianoRoll loading

3. **Services/GenerationCoordinator.cs**
   - Line 3: Remove `using Zylafaun.ViewModels;`
   - Line 52: Remove `PianoRollViewModel? viewModel = null` parameter
   - Line 180: Remove `UpdateViewModelAsync` method entirely
   - Remove all ViewModel update logic

## Recommended Approach

Since GeneratorTestWindow and GenerationCoordinator are tightly coupled to PianoRoll:

### Option A: Remove Generator Test Window Entirely
- Fastest solution
- Remove `Views/GeneratorTestWindow.xaml`
- Remove `Views/GeneratorTestWindow.xaml.cs`
- Remove menu item from MainWindow.xaml
- Remove `OnOpenGeneratorTest` from MainWindow.xaml.cs

### Option B: Stub Out Generator Test Window
- Keep the window but remove ViewModel dependencies
- Display generated compositions in Explorer only
- Remove timing displays that depend on ViewModel events

### Option C: Refactor Generator Test Window
- Create a new lightweight view model just for testing
- Don't integrate with any UI display
- Just show generation statistics in text

## My Recommendation: **Option A** - Remove It

The Generator Test Window was specifically designed to test PianoRoll loading performance. Without PianoRoll, it serves no purpose. Clean removal is better than a half-functional stub.

## Files to Delete (if choosing Option A):
- `Views/GeneratorTestWindow.xaml`
- `Views/GeneratorTestWindow.xaml.cs`
- All generator performance documentation in `md files/`

## After Cleanup, These Files Should Compile:
- ? Models/* (no dependencies)
- ? Services/SimpleMidiPlayer.cs
- ? Services/ICompositionGenerator.cs  
- ? Services/Generators/* (SimpleMelodyGenerator, DeepStructureGenerator)
- ?? Services/GenerationCoordinator.cs (needs ViewModel parameter removed)
- ? Views/MainWindow.xaml + .cs
- ?? Views/Explorer.xaml.cs (needs PianoRollViewModel references removed)
- ? Views/GeneratorTestWindow.xaml.cs (recommend deletion)

## Next Steps

Please confirm which option you prefer:
1. **DELETE Generator Test Window** (cleanest)
2. **STUB Generator Test Window** (keeps menu item but non-functional)
3. **REFACTOR Generator Test Window** (significant work)

I can then complete the removal properly.
