using System.Windows.Controls;
using Zylafaun.Models;

namespace Zylafaun
{
 // Minimal stub to avoid compile-time coupling with deprecated editor view logic.
 // Current app uses PianoRollView; this stub keeps the old type available without behavior.
 public partial class PianoRollEditorView : UserControl
 {
 public PianoRollEditorView()
 {
 // Intentionally no InitializeComponent; this view is not used in the current UI flow.
 }

 public void SetExplorer(object explorer) { }
 public void Clear() { }
 public void LoadComposition(Composition composition) { }
 }
}
