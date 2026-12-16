using System.Windows;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Models.Theory;

namespace Zylafaun.Views
{
    /// <summary>
    /// Modal window host for <see cref="Controls.SurfaceChannelInitializationControl"/>.
    /// The channel entry itself — name, clef, range, transposition, MIDI, color —
    /// lives in that control; this window only supplies the modal frame and maps the
    /// control's Committed/Cancelled events onto DialogResult.
    /// </summary>
    public partial class SurfaceChannelInitializationDialog : Window
    {
        public string ChannelName => InitControl.ChannelName;
        public ClefType SelectedClefType => InitControl.SelectedClefType;
        public int LowestPitch => InitControl.LowestPitch;
        public int HighestPitch => InitControl.HighestPitch;
        public int OctaveOffset => InitControl.OctaveOffset;
        public int SemitoneOffset => InitControl.SemitoneOffset;
        public bool IsPercussion => InitControl.IsPercussion;
        public bool UseDrumMap => InitControl.UseDrumMap;
        public int MidiChannel => InitControl.MidiChannel;
        public int MidiProgram => InitControl.MidiProgram;
        public Color DisplayColor => InitControl.DisplayColor;

        public SurfaceChannelInitializationDialog(ClefType clefType)
        {
            InitializeComponent();
            WireControl();
            InitControl.Open(clefType);
        }

        public SurfaceChannelInitializationDialog(SurfaceChannelData existingData)
        {
            InitializeComponent();
            WireControl();
            InitControl.Open(existingData);
        }

        private void WireControl()
        {
            InitControl.Committed += (_, _) =>
            {
                DialogResult = true;
                Close();
            };
            InitControl.Cancelled += (_, _) =>
            {
                DialogResult = false;
                Close();
            };
        }
    }
}
