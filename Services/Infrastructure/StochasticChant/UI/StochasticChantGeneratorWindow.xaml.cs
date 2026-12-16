using System.Windows;
using Zylafaun.Models;
using Zylafaun.Services;

namespace Zylafaun.Views
{
    public partial class StochasticChantGeneratorWindow : Window
    {
        private readonly StochasticChantGenerator _generatorControl;

        public StochasticChantGeneratorWindow(Composition? composition = null, SoundfontPlayer? sharedSoundfontPlayer = null)
        {
            InitializeComponent();
            _generatorControl = new StochasticChantGenerator(composition, sharedSoundfontPlayer);
            Content = _generatorControl;
        }
    }
}
