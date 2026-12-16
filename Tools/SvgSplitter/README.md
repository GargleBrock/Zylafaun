# SVG Splitter

Utility helpers to split an SVG sprite into per-icon SVG files.

Usage example in code:

```csharp
using Zylafaun.Tools.SvgSplitter;

SvgSplitOptions.Execute(
 SvgSplitOptions.BySymbolIds(
 input: "Assets/Icons/sprite.svg",
 output: "Assets/Icons/export",
 ids: new [] {"icon-note", "icon-clef"}
));

SvgSplitOptions.Execute(
 SvgSplitOptions.ByTopGroupIds(
 input: "Assets/Icons/sprite.svg",
 output: "Assets/Icons/export"
 // no ids: export all top-level <g>
));
```
