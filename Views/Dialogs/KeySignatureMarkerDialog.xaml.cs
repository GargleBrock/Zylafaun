using System;
using Zylafaun.Models;
using Zylafaun.Services.Analysis.Harmony;
using Zylafaun.Services.Notation;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>
    /// The per-kind value dialog for a key-signature marker (<see cref="ZyKeySignature"/>):
    /// sets the tonic by its NOTE NAME (D404: each black key offered both ways, C♯ and D♭,
    /// and C♭ for the key of seven flats) and the mode (the analyzer's seven-tone diatonic mode symbols, Major through
    /// PhrygianDominant, then Atonal), and for a mode drawn as a letter whether it is authentic
    /// or plagal (D408, D414). The mode chosen decides the kind of idiom signature the marker
    /// holds (<see cref="IdiomSignature.FromKey"/>). Opened by the marker lane's Edit button. The DialogLite chrome's
    /// green check accepts; the red X cancels; the marker itself is not touched here —
    /// the caller reads <see cref="Result"/> after a true dialog result.
    /// </summary>
    public partial class KeySignatureMarkerDialog : DialogLiteWindow
    {
        // The tonic names offered, in pitch order, as (letter 0 = C … 6 = B, alteration):
        // C C♯ D♭ D D♯ E♭ E F F♯ G♭ G G♯ A♭ A A♯ B♭ B C♭ (D404). The MIDI import's voices
        // window offers the same names for an instrument's key (D412 first amendment).
        internal static readonly (int Letter, int Alteration)[] TonicNames =
        {
            (0, 0), (0, 1), (1, -1), (1, 0), (1, 1), (2, -1), (2, 0), (3, 0), (3, 1),
            (4, -1), (4, 0), (4, 1), (5, -1), (5, 0), (5, 1), (6, -1), (6, 0), (0, -1),
        };

        /// <summary>The Mode list's entry for the atonal marker (D414 eleventh amendment).</summary>
        internal const string AtonalEntry = "Atonal";

        /// <summary>The chosen signature, valid after the dialog returns true.</summary>
        public IdiomSignature Result { get; private set; }

        public KeySignatureMarkerDialog(IdiomSignature current)
        {
            InitializeComponent();

            HelpButtonToolTipText =
                "Sets this key-signature marker's value, which governs the music from the " +
                "marker's position to the next key-signature marker on the same channel. A " +
                "major or minor key draws its sharps and flats, and the chord readout and other " +
                "key-aware displays read and spell in it. Dorian, Phrygian, Lydian and Mixolydian " +
                "are the chant modes (the eight Gregorian modes); Aeolian and Ionian are modes " +
                "of polyphony. Each must be authentic or plagal, and the notation draws the " +
                "mode's letter with a subscript A or P in place of the sharps and flats. Atonal " +
                "draws nothing, and every note shows its own accidental. Locrian and Phrygian " +
                "dominant draw their sharps and flats and belong to no idiom yet.";

            var currentKey = current.ImpliedKey ?? new KeySignature(0, "Major");
            foreach (var (letter, alteration) in TonicNames)
                TonicCombo.Items.Add(new KeySignature(letter, alteration, "Major").TonicName);
            int named = Array.FindIndex(TonicNames,
                t => t.Letter == currentKey.TonicLetter && t.Alteration == currentKey.TonicAlteration);
            if (named < 0)   // a name the list does not offer (E♯, a double accidental): its pitch class's usual name
            {
                var usual = new KeySignature(currentKey.TonicPitchClass, currentKey.Mode);
                named = Array.FindIndex(TonicNames,
                    t => t.Letter == usual.TonicLetter && t.Alteration == usual.TonicAlteration);
            }
            TonicCombo.SelectedIndex = Math.Max(0, named);

            // The analyzer's seven-tone diatonic modes — the same list the Harmonic
            // Analyzer Studio's mode combo offers — and the atonal marker last (D414).
            foreach (Symbol mode in Enum.GetValues<Symbol>())
                if (mode >= Symbol.Major && mode <= Symbol.PhrygianDominant)
                    ModeCombo.Items.Add(mode);
            ModeCombo.Items.Add(AtonalEntry);
            ModeCombo.SelectedItem = current is AtonalSignature
                ? AtonalEntry
                : Enum.TryParse(currentKey.Mode, ignoreCase: true, out Symbol m)
                  && m >= Symbol.Major && m <= Symbol.PhrygianDominant
                    ? m
                    : Symbol.Major;

            // D408 and D414 twelfth amendment: a mode drawn as a letter is always authentic or
            // plagal; the choice is offered for the four chant modes, Aeolian and Ionian.
            AmbitusCombo.Items.Add("Authentic (subscript A)");
            AmbitusCombo.Items.Add("Plagal (subscript P)");
            AmbitusCombo.SelectedIndex = current is LetteredModeSignature { Ambitus: ModeAmbitus.Plagal } ? 1 : 0;
            ModeCombo.SelectionChanged += (_, _) => UpdateEnabled();
            UpdateEnabled();

            Result = current;
        }

        private void UpdateEnabled()
        {
            AmbitusCombo.IsEnabled = ModeCombo.SelectedItem is Symbol s && IdiomSignature.IsLetteredMode(s.ToString());
            TonicCombo.IsEnabled = !Equals(ModeCombo.SelectedItem, AtonalEntry);
        }

        protected override void Accept()
        {
            if (Equals(ModeCombo.SelectedItem, AtonalEntry))
            {
                Result = new AtonalSignature();
            }
            else
            {
                var (letter, alteration) = TonicNames[Math.Clamp(TonicCombo.SelectedIndex, 0, TonicNames.Length - 1)];
                Symbol mode = ModeCombo.SelectedItem is Symbol s ? s : Symbol.Major;
                var ambitus = AmbitusCombo.SelectedIndex == 1 ? ModeAmbitus.Plagal : ModeAmbitus.Authentic;
                Result = IdiomSignature.FromKey(new KeySignature(letter, alteration, mode.ToString()), ambitus);
            }
            base.Accept();
        }

        /// <summary>A key as display text, e.g. "E♭ Dorian" — used by the bar-signatures
        /// window's summary and the cursor-chord window's log lines.</summary>
        public static string DisplayText(KeySignature key) => $"{key.TonicName} {key.Mode}";

        /// <summary>A marker's signature as display text: "E♭ Major", "D Hypodorian (plagal)",
        /// "Atonal" — used by the marker info lane.</summary>
        public static string DisplayText(IdiomSignature signature) => signature.LaneName;
    }
}
