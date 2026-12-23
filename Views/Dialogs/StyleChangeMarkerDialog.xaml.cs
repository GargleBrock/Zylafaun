using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Editing;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>
    /// The value dialog of a style change (<see cref="ZyStyleChange"/>), opened by the marker lane's
    /// Edit button (D599 first amendment). It touches nothing itself: the caller reads
    /// <see cref="Result"/> after a true dialog result and writes it with
    /// <see cref="StyleChanges.ChangeTo"/>.
    /// </summary>
    public partial class StyleChangeMarkerDialog : DialogLiteWindow
    {
        /// <summary>The ID of the style picked.</summary>
        public int? Result { get; private set; }

        public StyleChangeMarkerDialog(Composition composition, ZyStyleChange change)
        {
            InitializeComponent();
            HelpButtonToolTipText =
                "Gives this change of style another style, up to the next change of style. Where several " +
                "staves change style together, all of them take it.";
            var choices = ScoreStyles.Choices(composition.Idioms);
            StyleList.ItemsSource = choices;
            StyleList.Width = StyleList.WidthFor(choices.Select(c => c.Name));
            StyleList.SelectedIndex = choices.FindIndex(c => c.Id == change.StyleId);
        }

        protected override void Accept()
        {
            Result = (StyleList.SelectedItem as StyleChoice)?.Id;
            base.Accept();
        }
    }
}
